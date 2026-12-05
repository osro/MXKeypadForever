namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    // Fetches icon files from wago.tools, a free community site that serves files
    // from Blizzard's CDN by file ID, for WoW Forever builds too (product "wowf"):
    //   https://wago.tools/api/casc/{fileId}?product=wowf  ->  the BLP file
    // No key or account. One request per icon ever: the cache keeps the result.
    // wago.tools publishes no rate limits or terms; its robots.txt allows /api/
    // and its llms.txt asks automated clients to use the API (checked 2026-12-05).
    internal sealed class WagoIconProvider : IIconProvider
    {
        private const String UrlFormat = "https://wago.tools/api/casc/{0}?product=wowf";
        private static readonly TimeSpan[] Backoff = { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8) };

        private static readonly HttpClient Http = CreateClient();

        private readonly Func<Boolean> _enabled;

        public WagoIconProvider(Func<Boolean> enabled)
        {
            this._enabled = enabled;
        }

        public String Name => "wago.tools";

        public Boolean Enabled => this._enabled();

        public async Task<Byte[]> GetBlpAsync(Int64 fileId, CancellationToken cancel)
        {
            var url = String.Format(System.Globalization.CultureInfo.InvariantCulture, UrlFormat, fileId);
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    using var response = await Http.GetAsync(url, cancel).ConfigureAwait(false);
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        return null;
                    }
                    if (IsTransient(response.StatusCode) && attempt < Backoff.Length)
                    {
                        await Task.Delay(Backoff[attempt], cancel).ConfigureAwait(false);
                        continue;
                    }
                    response.EnsureSuccessStatusCode();
                    var bytes = await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
                    if (bytes.Length < 4 || bytes[0] != (Byte)'B' || bytes[1] != (Byte)'L' || bytes[2] != (Byte)'P')
                    {
                        // Something else (an HTML error page, a non-icon file): treat as missing.
                        return null;
                    }
                    return bytes;
                }
                catch (Exception e) when ((e is HttpRequestException || e is TaskCanceledException) && !cancel.IsCancellationRequested && attempt < Backoff.Length)
                {
                    await Task.Delay(Backoff[attempt], cancel).ConfigureAwait(false);
                }
            }
        }

        private static Boolean IsTransient(HttpStatusCode code) =>
            code == HttpStatusCode.TooManyRequests || (Int32)code >= 500;

        private static HttpClient CreateClient()
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            // Generic and descriptive; nothing about the user.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MXKeypadForever-LogiPlugin/1.0 (WoW icon cache; one request per icon)");
            return http;
        }
    }
}
