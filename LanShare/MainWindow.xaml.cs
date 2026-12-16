using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using QRCoder;

namespace LanShare;

public partial class MainWindow : Window
{
    private enum ShareTransition { None, Starting, Stopping }

    private readonly string _preferencesKey;
    private WindowText _text;
    private Func<WindowText, string>? _warning;
    private ShareServer? _server;
    private ShareTransition _transition;
    private bool _closeRequested, _networkDirty;
    private readonly DispatcherTimer _monitor = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly DispatcherTimer _copyTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Geometry _play;
    private readonly Brush _startColor;

    public MainWindow() : this(@"Software\LanShare") { }

    internal MainWindow(string preferencesKey)
    {
        _preferencesKey = preferencesKey;
        _text = new WindowText(LoadLanguage());
        InitializeComponent();
        MaxHeight = Math.Max(320, SystemParameters.WorkArea.Height - 16);
        _play = ToggleIcon.Data;
        _startColor = Toggle.Background;
        _monitor.Tick += Monitor;
        _copyTimer.Tick += (_, _) => { _copyTimer.Stop(); CopyCaption.Text = _text.CopyLink; };
        ApplyLanguage();
        NetworkChange.NetworkAddressChanged += AddressChanged;
        RefreshNetworks();
        _monitor.Start();
    }

    private bool IsBusy => _transition != ShareTransition.None;

    private DisplayLanguage LoadLanguage()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(_preferencesKey);
            return DisplayLanguage.FromCode(key?.GetValue("Language") as string) ?? DisplayLanguage.Thai;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return DisplayLanguage.Thai;
        }
    }

    private void SwitchLanguage(object sender, RoutedEventArgs e)
    {
        var language = _text.Language.Other;
        _text = new WindowText(language);
        ApplyLanguage();
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(_preferencesKey);
            key?.SetValue("Language", language.Code, RegistryValueKind.String);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { }
    }

    private void ApplyLanguage()
    {
        Language = XmlLanguage.GetLanguage(_text.Language.Culture.Name);
        DataContext = _text;
        if (_server is not null) _server.Language = _text.Language;
        UpdateStateText();
        Warn(_warning);
    }

    private void AddressChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => _networkDirty = true);

    private void RefreshNetworks()
    {
        var previous = Networks.SelectedItem as LanAddress;
        var items = GetNetworks();
        Networks.ItemsSource = items;
        Networks.SelectedItem = items.FirstOrDefault(n => n == previous) ?? items.FirstOrDefault();
        NoNetwork.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static List<LanAddress> GetNetworks()
    {
        try { return LanAddress.GetAvailable(); }
        catch (NetworkInformationException) { return new(); }
    }

    private async void Monitor(object? sender, EventArgs args)
    {
        if (IsBusy) return;
        if (_networkDirty)
        {
            _networkDirty = false;
            if (_server is null) RefreshNetworks();
            else if (!GetNetworks().Any(item => item.Address.Equals(_server.Network.Address) &&
                item.Name == _server.Network.Name && item.PrefixLength == _server.Network.PrefixLength))
            {
                await ChangeStateAsync();
                Warn(text => text.NetworkChanged);
                return;
            }
        }
        if (_server is not null) UpdateStatus(sharing: true);
    }

    private void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog
        {
            Title = _text.Folder,
            Multiselect = false
        };
        if (Directory.Exists(SelectedFolder)) picker.InitialDirectory = SelectedFolder;
        if (picker.ShowDialog(this) == true) SetFolder(picker.FolderName);
    }

    private string SelectedFolder => FolderPath.Text.Trim().Trim('"');

    private void SetFolder(string name)
    {
        FolderPath.Text = name;
        FolderPath.CaretIndex = name.Length;
        // Show the selected folder name even when the path exceeds the text box.
        _ = Dispatcher.InvokeAsync(() => FolderPath.ScrollToHorizontalOffset(FolderPath.ExtentWidth),
            DispatcherPriority.Loaded);
    }

    private void FolderChanged(object sender, TextChangedEventArgs e)
    {
        if (Warning is not null) Warn(null);
    }

    private void FolderDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = _server is null && !IsBusy ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void FolderDropped(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Handled = true;
        if (_server is not null || IsBusy) return;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files && Directory.Exists(files[0]))
            SetFolder(files[0]);
        else Warn(text => text.DropOneFolder);
    }

    private void Warn(Func<WindowText, string>? message)
    {
        _warning = message;
        Warning.Text = message?.Invoke(_text);
        Warning.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void ToggleClicked(object sender, RoutedEventArgs e) => await ChangeStateAsync();

    private async Task ChangeStateAsync()
    {
        if (IsBusy) return;
        _transition = _server is null ? ShareTransition.Starting : ShareTransition.Stopping;
        Toggle.IsEnabled = false;
        Settings.IsEnabled = false;
        Warn(null);
        UpdateStateText();
        try
        {
            if (_server is null)
            {
                var path = SelectedFolder;
                if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
                {
                    Warn(text => text.FolderRequired);
                    return;
                }
                if (!int.TryParse(Port.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int port)
                    || port is < 1 or > 65535)
                {
                    Warn(text => text.InvalidPort);
                    return;
                }
                if (Networks.SelectedItem is not LanAddress network)
                {
                    RefreshNetworks();
                    Warn(text => text.NetworkRequired);
                    return;
                }
                try
                {
                    var language = _text.Language;
                    var server = await Task.Run(() => ShareServer.StartAsync(path, network, port, language));
                    server.Language = _text.Language;
                    _server = server;
                    Url.Text = server.Link;
                    QrImage.Source = MakeQr(server.Link);
                    SetFolder(path);
                }
                catch (Exception ex)
                {
                    if (_server is not null) await StopAsync();
                    Warn(DescribeError(ex, port));
                }
            }
            else await StopAsync();
        }
        finally
        {
            _transition = ShareTransition.None;
            ShowState();
            if (_closeRequested) _ = Dispatcher.InvokeAsync(Close);
        }
    }

    private static Func<WindowText, string> DescribeError(Exception ex, int port)
    {
        if (ex.GetBaseException() is SocketException socket)
            return socket.SocketErrorCode switch
            {
                SocketError.AddressNotAvailable => text => text.AddressUnavailable,
                _ => text => text.PortUnavailable(port)
            };
        if (ex is DirectoryNotFoundException or UnauthorizedAccessException or IOException or ArgumentException
            or NotSupportedException)
            return text => text.FolderUnavailable;
        return text => text.StartFailed;
    }

    private async Task StopAsync()
    {
        var running = _server;
        _server = null;
        if (running != null) await running.DisposeAsync();
        Url.Clear();
        QrImage.Source = null;
        _copyTimer.Stop();
        RefreshNetworks();
    }

    private void ShowState()
    {
        bool on = _server is not null;
        Toggle.IsEnabled = true;
        Settings.IsEnabled = !on;
        IdleBox.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        RunningBox.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        StatusBadge.Background = new SolidColorBrush(on ? Color.FromRgb(218, 246, 236) : Color.FromRgb(231, 236, 243));
        StatusDot.Fill = new SolidColorBrush(on ? Color.FromRgb(5, 148, 102) : Color.FromRgb(116, 134, 160));
        Status.Foreground = new SolidColorBrush(on ? Color.FromRgb(4, 109, 78) : Color.FromRgb(80, 98, 125));
        ToggleIcon.Data = on ? new RectangleGeometry(new Rect(0, 0, 14, 14), 2, 2) : _play;
        Toggle.Background = on ? new SolidColorBrush(Color.FromRgb(194, 49, 66)) : _startColor;
        UpdateStateText();
    }

    private void UpdateStateText()
    {
        bool sharing = _server is not null || _transition == ShareTransition.Stopping;
        UpdateStatus(sharing);
        ToggleCaption.Text = _transition switch
        {
            ShareTransition.Starting => _text.Starting,
            ShareTransition.Stopping => _text.Stopping,
            _ => sharing ? _text.Stop : _text.Start
        };
        CopyCaption.Text = _copyTimer.IsEnabled ? _text.Copied : _text.CopyLink;
        Footnote.Text = sharing ? _text.SharingFootnote : _text.IdleFootnote;
    }

    private void UpdateStatus(bool sharing)
    {
        int count = _server?.Active ?? 0;
        Status.Text = count > 0 ? _text.Transferring(count) : sharing ? _text.Sharing : _text.Idle;
    }

    private static BitmapImage MakeQr(string value)
    {
        using var generator = new QRCodeGenerator();
        using var code = generator.CreateQrCode(value, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(code);
        using var buffer = new MemoryStream(png.GetGraphic(10));
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = buffer;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void CopyLink(object sender, RoutedEventArgs e)
    {
        if (_server is null) return;
        try
        {
            Clipboard.SetText(_server.Link);
            Warn(null);
            CopyCaption.Text = _text.Copied;
            _copyTimer.Stop();
            _copyTimer.Start();
        }
        catch (ExternalException) { Url.Focus(); Url.SelectAll(); Warn(text => text.CopyFailed); }
    }

    private void OpenLink(object sender, RoutedEventArgs e)
    {
        if (_server is null) return;
        try { Process.Start(new ProcessStartInfo(_server.Link) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        { Warn(text => text.BrowserFailed); }
    }

    private void WindowClosing(object? sender, CancelEventArgs args)
    {
        if (!IsBusy && _server is null)
        {
            NetworkChange.NetworkAddressChanged -= AddressChanged;
            _monitor.Stop();
            _copyTimer.Stop();
            return;
        }
        args.Cancel = true;
        _closeRequested = true;
        if (!IsBusy) _ = ChangeStateAsync();
    }
}
