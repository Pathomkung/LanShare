using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LanShare;

internal sealed class ShareServer : IAsyncDisposable
{
    private const string LanguageCookie = "LanShareLanguage";
    private readonly SharedFolder _folder;
    private readonly WebApplication _app;
    private readonly string _linkRoot;
    private readonly CancellationTokenSource _shutdown = new();
    private volatile DisplayLanguage _language;
    private int _active;
    internal int Active => Volatile.Read(ref _active);
    internal LanAddress Network { get; }
    internal string Link { get; }
    internal DisplayLanguage Language { get => _language; set => _language = value; }

    private ShareServer(SharedFolder folder, LanAddress network, int port, DisplayLanguage language)
    {
        _folder = folder;
        _language = language;
        Network = network;
        _linkRoot = "/" + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16)) + "/";
        Link = $"http://{network.Address}:{port}{_linkRoot}";
        // No appsettings, launch profile or ASPNETCORE_URLS can add extra listeners.
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ShareServer).Assembly.GetName().Name,
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseKestrelCore().UseSockets().ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxConcurrentConnections = 64;
            options.Limits.MaxRequestBodySize = 0;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(12);
            options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(25);
            options.Limits.MaxRequestLineSize = 32768;
            options.Listen(network.Address, port, endpoint => endpoint.Protocols = HttpProtocols.Http1);
        });
        builder.Logging.ClearProviders();
        builder.Services.AddRoutingCore();
        _app = builder.Build();
        _app.Run(HandleAsync);
    }

    internal static async Task<ShareServer> StartAsync(string folderPath, LanAddress network, int port,
        DisplayLanguage? language = null)
    {
        var folder = new SharedFolder(folderPath);
        ShareServer? server = null;
        try
        {
            server = new ShareServer(folder, network, port, language ?? DisplayLanguage.Thai);
            await server._app.StartAsync().ConfigureAwait(false);
            return server;
        }
        catch
        {
            if (server != null) await server.DisposeAsync().ConfigureAwait(false);
            else folder.Dispose();
            throw;
        }
    }

    private async Task HandleAsync(HttpContext context)
    {
        using var onStop = _shutdown.Token.Register(context.Abort);
        var request = context.Request;
        var response = context.Response;
        var headers = response.Headers;
        headers.CacheControl = "private, no-store";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-Frame-Options"] = "DENY";
        headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; img-src data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        if (!Network.Includes(context.Connection.RemoteIpAddress) ||
            !string.Equals(request.Host.Host, Network.Address.ToString(), StringComparison.Ordinal) ||
            (request.Host.Port ?? 80) != context.Connection.LocalPort)
        {
            response.StatusCode = 403;
            return;
        }
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            headers.Allow = "GET, HEAD";
            response.StatusCode = 405;
            return;
        }

        try
        {
            var raw = context.Features.Get<IHttpRequestFeature>()?.RawTarget?.Split('?', 2)[0] ?? "";
            if (raw == _linkRoot[..^1]) raw += "/";
            if (!raw.StartsWith(_linkRoot, StringComparison.Ordinal)) throw new FileNotFoundException();
            string encoded = raw[_linkRoot.Length..];
            bool trailingSlash = raw.EndsWith('/');
            if (encoded.Length != 0 && trailingSlash) encoded = encoded[..^1];
            string[] parts = encoded.Length == 0 ? Array.Empty<string>() :
                encoded.Split('/').Select(Uri.UnescapeDataString).ToArray();
            var (path, directory) = _folder.Resolve(parts);
            if (directory)
            {
                var chosenLanguage = DisplayLanguage.FromCode(request.Query[DownloadPage.ChangeLanguageParameter].ToString());
                if (chosenLanguage is not null && HttpMethods.IsGet(request.Method))
                {
                    response.Cookies.Append(LanguageCookie, chosenLanguage.Code, new CookieOptions
                    {
                        Path = _linkRoot,
                        MaxAge = TimeSpan.FromDays(365),
                        HttpOnly = true,
                        SameSite = SameSiteMode.Lax
                    });
                    response.Redirect($"?{DownloadPage.LanguageParameter}={chosenLanguage.Code}");
                    return;
                }

                var selectedLanguage = DisplayLanguage.FromCode(request.Query[DownloadPage.LanguageParameter].ToString());
                var savedLanguage = DisplayLanguage.FromCode(request.Cookies[LanguageCookie]);
                var language = selectedLanguage ?? savedLanguage ?? Language;
                bool keepLanguage = selectedLanguage is not null && selectedLanguage != savedLanguage;
                string page = _folder.List(path, parts, _linkRoot, language, keepLanguage, context.RequestAborted);
                response.ContentType = "text/html; charset=utf-8";
                headers.ContentLanguage = language.Code;
                response.ContentLength = Encoding.UTF8.GetByteCount(page);
                if (HttpMethods.IsGet(request.Method)) await response.WriteAsync(page, context.RequestAborted);
                return;
            }
            if (trailingSlash) throw new FileNotFoundException();
            await using var file = _folder.OpenFile(path);
            Interlocked.Increment(ref _active);
            try
            {
                await Results.File(file, "application/octet-stream", parts[^1],
                    lastModified: File.GetLastWriteTimeUtc(file.SafeFileHandle), enableRangeProcessing: true)
                    .ExecuteAsync(context);
            }
            finally { Interlocked.Decrement(ref _active); }
        }
        catch (OperationCanceledException) { context.Abort(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or UriFormatException)
        {
            if (response.HasStarted) context.Abort();
            else response.StatusCode = 404;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            _shutdown.Cancel();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try { await _app.StopAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        finally
        {
            try { await _app.DisposeAsync().ConfigureAwait(false); }
            finally
            {
                _folder.Dispose();
                _shutdown.Dispose();
            }
        }
    }
}
