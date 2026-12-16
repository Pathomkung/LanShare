using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace LanShare;

// Keep the selected directory open without FILE_SHARE_DELETE for the duration
// of this session. Compare opened handles against their expected Windows paths.
internal sealed class SharedFolder : IDisposable
{
    private const FileAttributes Omit = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint;
    private static readonly char[] Invalid = Path.GetInvalidFileNameChars();
    private static readonly StringComparer Order = StringComparer.Create(CultureInfo.GetCultureInfo("th-TH"), true);
    private readonly SafeFileHandle _root;
    private readonly string _rootPath;
    private readonly string _displayName;

    internal SharedFolder(string selected)
    {
        if (!Path.IsPathFullyQualified(selected) || selected.StartsWith(@"\\.\", StringComparison.Ordinal) ||
            selected.StartsWith(@"\\?\", StringComparison.Ordinal)) throw new DirectoryNotFoundException();
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(selected));
        _root = OpenDirectory(full);
        try
        {
            _rootPath = Path.TrimEndingDirectorySeparator(FinalPath(_root));
            _displayName = new DirectoryInfo(full).Name;
            // Fail early if the selected directory cannot be listed.
            using var items = Directory.EnumerateFileSystemEntries(_rootPath).GetEnumerator();
            items.MoveNext();
        }
        catch
        {
            _root.Dispose();
            throw;
        }
    }

    internal static bool IsNameAllowed(string name)
    {
        if (string.IsNullOrEmpty(name) || name[0] == '.' || name[^1] is '.' or ' ' ||
            name.Length > 255 || name.IndexOfAny(Invalid) >= 0) return false;
        var stem = name.Split('.', 2)[0].TrimEnd().ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") &&
               !(stem.Length == 4 && (stem.StartsWith("LPT", StringComparison.Ordinal) ||
                 stem.StartsWith("COM", StringComparison.Ordinal)) && "0123456789¹²³".Contains(stem[3]));
    }

    internal (string Path, bool Directory) Resolve(string[] parts)
    {
        string path = _rootPath;
        for (int i = 0; i < parts.Length; i++)
        {
            if (!IsNameAllowed(parts[i])) throw new FileNotFoundException();
            path = Path.Combine(path, parts[i]);
            var attr = File.GetAttributes(path);
            if ((attr & Omit) != 0) throw new FileNotFoundException();
            if (!attr.HasFlag(FileAttributes.Directory))
            {
                if (i != parts.Length - 1) throw new FileNotFoundException();
                return (path, false);
            }
        }
        return (path, true);
    }

    internal FileStream OpenFile(string path)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        try
        {
            EnsurePath(file.SafeFileHandle, path);
            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    internal string List(string path, string[] parts, string linkRoot, DisplayLanguage language, bool keepLanguage,
        System.Threading.CancellationToken cancellation)
    {
        using var directory = OpenDirectory(path);
        EnsurePath(directory, path);
        var rootName = _displayName.EndsWith('\\') ? language.Text("ไฟล์ที่แชร์", "Shared files") : _displayName;
        var crumbs = new List<(string, string)> { (rootName, linkRoot) };
        string prefix = linkRoot;
        foreach (var part in parts)
        {
            prefix += Uri.EscapeDataString(part) + "/";
            crumbs.Add((part, prefix));
        }

        var entries = new List<ListingEntry>();
        var options = new EnumerationOptions { AttributesToSkip = Omit, IgnoreInaccessible = false };
        foreach (var child in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!IsNameAllowed(child.Name) || (child.Attributes & Omit) != 0) continue;
            bool folder = child is DirectoryInfo;
            var link = prefix + Uri.EscapeDataString(child.Name) + (folder ? "/" : "");
            entries.Add(new(child.Name, folder, child is FileInfo f ? f.Length : 0, child.LastWriteTime, link));
        }
        var sorted = entries.OrderByDescending(e => e.IsDirectory).ThenBy(e => e.Name, Order).ToList();
        return DownloadPage.Render(crumbs, sorted, language, keepLanguage);
    }

    public void Dispose() => _root.Dispose();

    private static void EnsurePath(SafeFileHandle handle, string expected)
    {
        // The UI always produces links with the original, case-preserving names.
        if (!Path.TrimEndingDirectorySeparator(FinalPath(handle)).Equals(expected, StringComparison.Ordinal))
            throw new FileNotFoundException();
    }

    private static string FinalPath(SafeFileHandle handle)
    {
        var result = new StringBuilder(32768);
        uint length = GetFinalPathNameByHandleW(handle, result, (uint)result.Capacity, 0);
        if (length == 0 || length >= result.Capacity) throw new IOException();
        return result.ToString();
    }

    private static SafeFileHandle OpenDirectory(string path)
    {
        const uint readAttributes = 0x80, openExisting = 3, backupSemantics = 0x02000000;
        var dir = CreateFileW(path, readAttributes, FileShare.ReadWrite, IntPtr.Zero,
            openExisting, backupSemantics, IntPtr.Zero);
        if (!dir.IsInvalid) return dir;
        dir.Dispose();
        throw new DirectoryNotFoundException();
    }

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, IntPtr security,
        uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder result, uint length, uint flags);
}
