using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;

namespace LanShare;

internal sealed record ListingEntry(string Name, bool IsDirectory, long Size, DateTime Modified, string Url);

internal static class DownloadPage
{
    internal const string LanguageParameter = "lang";
    internal const string ChangeLanguageParameter = "set-lang";

    internal static string Render(IReadOnlyList<(string Name, string Url)> breadcrumbs,
        IReadOnlyList<ListingEntry> entries, DisplayLanguage language, bool keepLanguage)
    {
        var (name, currentUrl) = breadcrumbs[^1];
        var current = Encode(name);
        var switchUrl = Encode($"{currentUrl}?{ChangeLanguageParameter}={language.Other.Code}");
        var switchHint = Encode(language.SwitchHint);
        int folders = 0;
        foreach (var entry in entries)
            if (entry.IsDirectory) folders++;
        int files = entries.Count - folders;
        string folderLabel = language.Text("โฟลเดอร์", folders == 1 ? "folder" : "folders");
        string fileLabel = language.Text("ไฟล์", files == 1 ? "file" : "files");

        var page = new StringBuilder();
        page.Append($$"""
            <!doctype html>
            <html lang="{{language.Code}}">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width,initial-scale=1">
              <meta name="referrer" content="no-referrer">
              <meta name="robots" content="noindex,nofollow">
              <link rel="icon" href="data:,">
              <title>{{current}} · LAN Share</title>
              <style>{{Styles}}</style>
            </head>
            <body>
              <header>
                <div class="wrap top">
                  <div class="brand"><span class="mark">{{Icon(Share)}}</span>LAN Share</div>
                  <div class="header-actions">
                    <span class="mode">{{Icon(Lock)}}{{language.Text("ดาวน์โหลดเท่านั้น", "Download only")}}</span>
                    <a class="language-switch" href="{{switchUrl}}" hreflang="{{language.Other.Code}}"
                       title="{{switchHint}}" aria-label="{{language.ShortCode}} · {{switchHint}}">
                      {{Icon(Globe)}}<span>{{language.ShortCode}}</span>
                    </a>
                  </div>
                </div>
              </header>
              <main class="wrap">
            """);
        if (breadcrumbs.Count > 1)
        {
            page.Append($"<nav aria-label=\"{language.Text("เส้นทางโฟลเดอร์", "Folder path")}\">");
            for (int i = 0; i < breadcrumbs.Count - 1; i++)
            {
                var crumb = breadcrumbs[i];
                var url = keepLanguage ? LanguageUrl(crumb.Url, language) : crumb.Url;
                page.Append($"<a href=\"{Encode(url)}\"><bdi>{Encode(crumb.Name)}</bdi></a>");
                page.Append(Icon(Next));
            }
            page.Append("</nav>");
        }
        page.Append($$"""
                <div class="summary">
                  <h1><bdi>{{current}}</bdi></h1>
                  <span>{{folders.ToString("N0", language.Culture)}} {{folderLabel}} <i>·</i> {{files.ToString("N0", language.Culture)}} {{fileLabel}}</span>
                </div>
                <section aria-label="{{language.Text("ไฟล์ที่แชร์", "Shared files")}}">
            """);
        if (entries.Count == 0)
        {
            page.Append($"<div class=\"empty\">{Icon(Folder)}<p>{language.Text("โฟลเดอร์นี้ว่างอยู่", "This folder is empty.")}</p></div>");
        }
        else
        {
            page.Append($$"""
                <div class="row labels" aria-hidden="true">
                  <span>{{language.Text("ชื่อ", "Name")}}</span>
                  <span>{{language.Text("แก้ไขล่าสุด", "Last modified")}}</span>
                  <span>{{language.Text("ขนาด", "Size")}}</span>
                </div>
                <ul>
                """);
            foreach (var entry in entries)
                AddRow(page, entry, language, keepLanguage);
            page.Append("</ul>");
        }
        page.Append($$"""
                </section>
                <footer>{{language.Text("ลิงก์นี้ใช้ได้ขณะที่เครื่องต้นทางเปิดแชร์อยู่",
                    "This link works while the source device is sharing.")}}</footer>
              </main>
            </body>
            </html>
            """);
        return page.ToString();
    }

    private static void AddRow(StringBuilder page, ListingEntry entry, DisplayLanguage language, bool keepLanguage)
    {
        var (tone, symbol) = entry.IsDirectory ? ("blue", Folder) : FileIcon(entry.Name);
        var action = entry.IsDirectory ? language.Text("เปิดโฟลเดอร์", "Open folder") : language.Text("ดาวน์โหลด", "Download");
        var url = entry.IsDirectory && keepLanguage ? LanguageUrl(entry.Url, language) : entry.Url;
        var name = Encode(entry.Name);
        var modified = entry.Modified.ToLocalTime();
        var dateFormat = language.Text("d MMM yyyy HH:mm", "MMM d, yyyy HH:mm");
        page.Append($$"""
            <li>
              <a class="row" href="{{Encode(url)}}"{{(entry.IsDirectory ? "" : " download")}}>
                <span class="symbol {{tone}}">{{Icon(symbol)}}</span>
                <bdi>{{name}}</bdi>
                <time datetime="{{modified.ToString("s", CultureInfo.InvariantCulture)}}">{{modified.ToString(dateFormat, language.Culture)}}</time>
            """);
        if (entry.IsDirectory)
            page.Append("<span class=\"size dash\">—</span>");
        else
            page.Append($"<span class=\"size\" title=\"{ByteCount(entry.Size, language)}\">{Size(entry.Size, language)}</span>");
        page.Append($$"""
                <span class="action{{(entry.IsDirectory ? " open" : "")}}">
                  {{Icon(entry.IsDirectory ? Next : Download)}}<span>{{action}}</span>
                </span>
              </a>
            </li>
            """);
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string LanguageUrl(string url, DisplayLanguage language) => $"{url}?{LanguageParameter}={language.Code}";

    private static string ByteCount(long bytes, DisplayLanguage language) =>
        bytes.ToString("N0", language.Culture) + language.Text(" ไบต์", bytes == 1 ? " byte" : " bytes");

    private static string Size(long bytes, DisplayLanguage language)
    {
        if (bytes < 1024) return ByteCount(bytes, language);
        string[] units = { "KB", "MB", "GB", "TB", "PB", "EB" };
        int unit = 0;
        double size = bytes / 1024d;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }
        return size.ToString("0.##", language.Culture) + " " + units[unit];
    }

    private static (string, string) FileIcon(string name) =>
        System.IO.Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".jpeg" or ".jpg" or ".png" or ".gif" or ".webp" or ".svg" or ".heic" or ".avif" => ("green", Picture),
            ".zip" or ".7z" or ".rar" or ".gz" or ".tar" => ("amber", Archive),
            ".mp4" or ".mov" or ".mp3" or ".m4a" or ".wav" or ".mkv" or ".webm" => ("purple", Media),
            ".pdf" => ("red", Document),
            _ => ("", Document)
        };

    private static string Icon(string path) =>
        $"<svg aria-hidden=\"true\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"{path}\"/></svg>";

    private const string Folder = "M2 6a2 2 0 0 1 2-2h5l2.5 2.5H20a2 2 0 0 1 2 2V18a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2Z";
    private const string Share = Folder + " M8.5 13h7m-3-3 3 3-3 3";
    private const string Document = "M6 2h8l5 5v14H5V2Z M14 2v6h5 M9 12h6m-6 4h4";
    private const string Picture = "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2Z M3 17l5-5 4 4 5-6 4 4 M10 8a1.5 1.5 0 1 1-3 0 1.5 1.5 0 1 1 3 0";
    private const string Archive = "M3 4h18v4H3Z M5 8v12h14V8 M10 12h4";
    private const string Media = "M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0 M10 8l6 4-6 4Z";
    private const string Lock = "M5 10h14v11H5Z M8 10V7a4 4 0 0 1 8 0v3 M12 15v1";
    private const string Globe = "M2 12a10 10 0 1 0 20 0 10 10 0 1 0-20 0ZM2 12h20M12 2c-6 5-6 15 0 20m0-20c6 5 6 15 0 20";
    private const string Next = "M9 6l6 6-6 6";
    private const string Download = "M12 3v12 M7 10l5 5 5-5 M4 15v5h16v-5";

    private const string Styles = """
        *{box-sizing:border-box}
        body{margin:0;background:#f5f7fb;color:#192945;font:15px/1.55 "Segoe UI","Leelawadee UI",Tahoma,sans-serif;--accent:#2457d6;--line:#e0e6f0;--muted:#586981}
        svg{width:20px;height:20px;flex:none;display:block}
        .wrap{width:min(960px,92%);margin:auto}
        header{background:white;border-bottom:1px solid var(--line)}
        .top,.brand,.header-actions,.mode,.language-switch,.summary,nav,.action{display:flex;align-items:center}
        .top,.summary{justify-content:space-between}
        .top{height:76px;gap:12px}
        .brand{gap:11px;font-size:21px;letter-spacing:-.6px;font-weight:700;white-space:nowrap}
        .mark,.symbol{display:grid;place-items:center;width:38px;height:38px;border-radius:11px}
        .mark{background:var(--accent);color:white}
        .mark svg{width:25px;height:25px}
        .mode{gap:6px;color:var(--muted);font-size:14px}
        .mode svg,nav svg{width:16px;height:16px}
        .header-actions{gap:14px}
        .language-switch{justify-content:center;flex:none;gap:5px;min-width:62px;min-height:44px;padding:0 9px;background:white;border:1px solid #c5d1e2;border-radius:9px;font-size:13px;font-weight:600}
        .language-switch svg{width:16px;height:16px}
        .language-switch:hover{border-color:#819bd0}
        .language-switch:active{background:#d8e5ff}
        .language-switch:focus-visible{outline-offset:2px}
        main{padding:40px 0}
        a{color:var(--accent);text-decoration:none}
        a:focus-visible{outline:3px solid var(--accent);outline-offset:-3px}
        nav{gap:4px;flex-wrap:wrap;margin-bottom:6px;color:#7b899d;font-size:14px}
        nav a{min-width:0;padding:4px 0}
        nav a:hover{text-decoration:underline}
        bdi{overflow-wrap:anywhere;white-space:pre-wrap}
        .summary{gap:16px;margin-bottom:22px}
        h1{margin:0;font-size:clamp(23px,3.3vw,32px);line-height:1.4;min-width:0}
        .summary span{color:var(--muted);white-space:nowrap}
        i{margin:0 4px;font-style:normal}
        section{border-radius:16px;background:white;border:1px solid var(--line);overflow:hidden;box-shadow:0 4px 12px #15294a06}
        ul{margin:0;padding:0;list-style:none}
        .row{display:grid;grid-template-columns:38px minmax(0,1fr) 158px 98px 134px;gap:12px;align-items:center;padding:14px 22px}
        .labels{background:#f9faff;color:var(--muted);font-size:14px;font-weight:600;padding-block:13px}
        .labels :first-child{grid-column:span 2}
        .labels :last-child,.size{text-align:right}
        a.row{border-top:1px solid #e9edf4;color:inherit;min-height:76px}
        a.row:hover,a.row:focus-visible{background:#f7faff}
        .symbol{background:#f0f3f8;color:#5b6f8c}
        .blue{background:#ebf1ff;color:var(--accent)}
        .blue svg{fill:#d7e4ff}
        .green{background:#e5f7f0;color:#05715b}
        .amber{background:#fff4de;color:#985d08}
        .purple{background:#f3edff;color:#7241bc}
        .red{background:#fff0f0;color:#ba3d44}
        .row bdi{font-size:16px;font-weight:600}
        time,.size{color:var(--muted);font-size:14px;font-variant-numeric:tabular-nums}
        .action{gap:7px;justify-self:end;justify-content:center;color:var(--accent);background:#edf3ff;border-radius:9px;font-size:14px;font-weight:600;min-height:40px;padding:7px 13px}
        .action svg{width:18px;height:18px}
        .open{background:transparent;flex-direction:row-reverse;padding-right:2px}
        .row:hover .action:not(.open){background:#dfeaff}
        .empty{padding:56px 0;text-align:center;color:var(--muted)}
        .empty svg{color:var(--accent);width:42px;height:42px;margin:auto}
        .empty p{margin:14px 0 0}
        footer{text-align:center;margin-top:26px;color:var(--muted);font-size:14px}
        @media(max-width:800px){
          .top{height:66px}.brand{font-size:19px;gap:8px}.mode{font-size:13px}
          .mark,.symbol{width:34px;height:34px;border-radius:9px}
          main{padding:26px 0}.summary{flex-direction:column;align-items:start;gap:4px;margin-bottom:16px}
          .summary span{font-size:14px}.labels{display:none}
          li:first-child .row{border-top:0}
          .row{grid-template-columns:34px minmax(0,1fr) auto;gap:3px 11px;padding:15px}
          .symbol{grid-row:1/3}.row bdi{grid-column:2;font-size:15px}
          .action{grid-column:3;grid-row:1/3;align-self:center}
          time{display:none}.size{text-align:left;font-size:13px}.dash{display:none}
          .row:has(.open) bdi{grid-row:1/3}
        }
        @media(max-width:540px){
          .header-actions{gap:8px}
          .action{padding:0;width:42px;min-height:42px}.action svg{width:21px;height:21px}
          .action span{position:absolute;clip-path:inset(50%);width:1px;height:1px;overflow:hidden}
        }
        @media(max-width:360px){
          .mode svg{display:none}.mode{font-size:12px}.row{padding:12px;column-gap:8px}
        }
        """;
}
