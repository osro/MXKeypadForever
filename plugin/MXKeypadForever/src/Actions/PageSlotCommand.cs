namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Globalization;

    // Keys for pages 2 and later: one command whose parameters are the slots,
    // "2:1" .. "5:9", grouped per page ("Page 2", "Page 3", ...) in Options+.
    // Only the pages the addon uses (MXKeypadForeverDB.pages) are offered; the
    // list is rebuilt when that number changes. Page 1 stays on the separate
    // Slot 1..9 actions (SlotCommand).
    public sealed class PageSlotCommand : PluginDynamicCommand
    {
        private Int32 _pagesShown;

        public PageSlotCommand()
            : base()
        {
            this.DisplayName = "More pages";
            this.Description = "Keys for MX Keypad Forever pages 2 and later: each presses that slot's WoW key combo and shows its spell.";
            this.GroupName = "WoW Forever";
        }

        private MXKeypadForeverPlugin Owner => this.Plugin as MXKeypadForeverPlugin;

        protected override Boolean OnLoad()
        {
            var plugin = this.Owner;
            if (plugin != null)
            {
                plugin.Store.Changed += this.OnStoreChanged;
                plugin.Icons.IconReady += this.OnIconReady;
            }
            this.UpdateParameters();
            return true;
        }

        protected override Boolean OnUnload()
        {
            var plugin = this.Owner;
            if (plugin != null)
            {
                plugin.Store.Changed -= this.OnStoreChanged;
                plugin.Icons.IconReady -= this.OnIconReady;
            }
            return true;
        }

        // Parameter "p:s" -> flat 0-based slot index, or -1.
        internal static Int32 IndexOf(String parameter)
        {
            var parts = (parameter ?? "").Split(':');
            if (parts.Length == 2
                && Int32.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var page)
                && Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
                && page >= 2 && page <= SlotStore.MaxPages && slot >= 1 && slot <= SlotStore.SlotCount)
            {
                return ((page - 1) * SlotStore.SlotCount) + slot - 1;
            }
            return -1;
        }

        private void UpdateParameters()
        {
            // Until the addon's file has been read (or when it can't be found, e.g. a
            // WoW folder in a non-default place) offer the addon's default pages, so
            // Options+ never shows an empty list.
            var store = this.Owner?.Store;
            var pages = store == null || store.SourceFile == null ? SlotStore.DefaultPages : store.PageCount;
            if (pages == this._pagesShown)
            {
                return;
            }
            this._pagesShown = pages;
            this.RemoveAllParameters();
            for (var page = 2; page <= pages; page++)
            {
                for (var slot = 1; slot <= SlotStore.SlotCount; slot++)
                {
                    this.AddParameter($"{page}:{slot}", $"Page {page} · Slot {slot}", $"Page {page}");
                }
            }
            this.ParametersChanged();
            PluginLog.Info($"Offering keys for {pages} page(s)");
        }

        private void OnStoreChanged(Object sender, EventArgs e)
        {
            this.UpdateParameters();
            this.ActionImageChanged();
        }

        private void OnIconReady(Object sender, Int64 fileId)
        {
            var store = this.Owner?.Store;
            if (store == null)
            {
                return;
            }
            var used = false;
            for (var page = 2; page <= store.PageCount; page++)
            {
                for (var slot = 1; slot <= SlotStore.SlotCount; slot++)
                {
                    var parameter = $"{page}:{slot}";
                    if (store.GetSlot(IndexOf(parameter))?.Icon == fileId)
                    {
                        PluginLog.Info($"Page {page} slot {slot}: icon {fileId} download finished, redrawing the key");
                        this.ActionImageChanged(parameter);
                        used = true;
                    }
                }
            }
            if (used)
            {
                // The per-parameter notice alone didn't refresh the key in the
                // Options+ editor (seen 2026-12-05); refresh all of them too.
                this.ActionImageChanged();
            }
        }

        protected override void RunCommand(String actionParameter)
        {
            var index = IndexOf(actionParameter);
            if (index >= 0)
            {
                SlotKeys.Run(this.Owner, index);
            }
        }

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize)
        {
            var index = IndexOf(actionParameter);
            return index >= 0 ? SlotKeys.DisplayName(this.Owner, index) : this.DisplayName;
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            var index = IndexOf(actionParameter);
            return index >= 0 ? SlotKeys.Image(this.Owner, index, imageSize) : null;
        }
    }
}
