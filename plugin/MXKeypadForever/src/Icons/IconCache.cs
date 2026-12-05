namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    // Icon PNGs by WoW icon file ID, cached on disk as <dir>/<fileId>.png.
    // A cached icon is never fetched or decoded again. A missing one is fetched
    // in the background from the providers in order (at most two requests at
    // once, one request per icon; a failed ID is not asked again for ten minutes,
    // or until the addon's file changes and Prefetch asks for it again); IconReady fires when it arrives so the key can redraw.
    internal sealed class IconCache : IDisposable
    {
        private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(10);

        private readonly Func<String> _dirSource;
        private String _dirValue;
        private readonly IReadOnlyList<IIconProvider> _providers;
        private readonly ConcurrentDictionary<Int64, Byte[]> _memory = new ConcurrentDictionary<Int64, Byte[]>();
        private readonly ConcurrentDictionary<Int64, DateTime> _blockedUntil = new ConcurrentDictionary<Int64, DateTime>();
        private readonly ConcurrentDictionary<Int64, Boolean> _pending = new ConcurrentDictionary<Int64, Boolean>();
        private readonly SemaphoreSlim _slots = new SemaphoreSlim(2, 2);
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();

        // The directory is asked for on first use (the plugin data directory isn't
        // known yet when the plugin object is constructed).
        public IconCache(Func<String> dir, IReadOnlyList<IIconProvider> providers)
        {
            this._dirSource = dir;
            this._providers = providers;
        }

        // Raised when a download ends, whether the icon arrived or not.
        public event EventHandler<Int64> IconReady;

        private String Dir => this._dirValue ??= this._dirSource();

        public String Directory => this.Dir;

        // The icon as PNG, or null (then a fetch is started if possible).
        public Byte[] TryGetPng(Int64 fileId)
        {
            if (fileId <= 0)
            {
                return null;
            }
            if (this._memory.TryGetValue(fileId, out var png))
            {
                return png;
            }
            var path = this.PathFor(fileId);
            try
            {
                if (File.Exists(path))
                {
                    png = File.ReadAllBytes(path);
                    if (Png.LooksLikePng(png))
                    {
                        this._memory[fileId] = png;
                        return png;
                    }
                }
            }
            catch (IOException e)
            {
                PluginLog.Warning(e, $"Icon cache: can't read {path}");
            }
            this.StartFetch(fileId);
            return null;
        }

        // True while a download for this icon is queued or running.
        public Boolean IsLoading(Int64 fileId) => this._pending.ContainsKey(fileId);

        // Start downloads for icons not cached yet (called when the addon's file
        // is re-read), so keys have their icons before Options+ asks for them.
        // Clears earlier failures for these IDs so they're tried again.
        public void Prefetch(IEnumerable<Int64> fileIds)
        {
            foreach (var fileId in fileIds)
            {
                this._blockedUntil.TryRemove(fileId, out _);
                this.TryGetPng(fileId);
            }
        }

        private String PathFor(Int64 fileId) => Path.Combine(this.Dir, fileId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png");

        private void StartFetch(Int64 fileId)
        {
            if (this._blockedUntil.TryGetValue(fileId, out var until) && DateTime.UtcNow < until)
            {
                return;
            }
            if (!this._pending.TryAdd(fileId, true))
            {
                return;
            }
            Task.Run(() => this.FetchAsync(fileId));
        }

        private async Task FetchAsync(Int64 fileId)
        {
            var cancel = this._stop.Token;
            try
            {
                await this._slots.WaitAsync(cancel).ConfigureAwait(false);
                try
                {
                    foreach (var provider in this._providers)
                    {
                        if (!provider.Enabled)
                        {
                            continue;
                        }
                        Byte[] blp;
                        try
                        {
                            blp = await provider.GetBlpAsync(fileId, cancel).ConfigureAwait(false);
                        }
                        catch (Exception e) when (!(e is OperationCanceledException && cancel.IsCancellationRequested))
                        {
                            PluginLog.Warning($"Icon {fileId}: {provider.Name} failed: {e.Message}");
                            continue;
                        }
                        if (blp == null)
                        {
                            continue;
                        }
                        var image = Blp.Decode(blp);
                        var png = Png.Encode(image.Width, image.Height, image.Rgba);
                        System.IO.Directory.CreateDirectory(this.Dir);
                        var path = this.PathFor(fileId);
                        var tmp = path + ".tmp";
                        File.WriteAllBytes(tmp, png);
                        File.Move(tmp, path, overwrite: true);
                        this._memory[fileId] = png;
                        PluginLog.Info($"Icon {fileId}: cached from {provider.Name} ({image.Width}x{image.Height})");
                        return;
                    }
                    // No provider had it (or all are off/failing): don't ask again for a while.
                    PluginLog.Info($"Icon {fileId}: not available, trying again in {RetryAfterFailure.TotalMinutes:0} minutes");
                    this._blockedUntil[fileId] = DateTime.UtcNow + RetryAfterFailure;
                }
                finally
                {
                    this._slots.Release();
                }
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
            }
            catch (Exception e)
            {
                PluginLog.Warning(e, $"Icon {fileId}: can't cache it");
                this._blockedUntil[fileId] = DateTime.UtcNow + RetryAfterFailure;
            }
            finally
            {
                this._pending.TryRemove(fileId, out _);
                // Arrived or gave up: either way the key should redraw (icon, or
                // the plain tile without loading dots).
                if (!cancel.IsCancellationRequested)
                {
                    this.IconReady?.Invoke(this, fileId);
                }
            }
        }

        public void Dispose()
        {
            this._stop.Cancel();
        }
    }
}
