namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;

    // One MX Keypad key = one slot. Nine separate commands (Slot 1..Slot 9)
    // rather than one command with nine parameters, so each shows up as its own
    // action in Options+ and can be dragged straight onto a key.
    public abstract class SlotCommand : PluginDynamicCommand
    {
        private readonly Int32 _index;

        protected SlotCommand(Int32 slot)
            : base($"Slot {slot}", $"Press the WoW key combo of MX Keypad Forever slot {slot} and show its spell name.", "WoW Forever")
        {
            this._index = slot - 1;
        }

        private SlotStore Store => (this.Plugin as MXKeypadForeverPlugin)?.Store;

        private IconCache Icons => (this.Plugin as MXKeypadForeverPlugin)?.Icons;

        protected override Boolean OnLoad()
        {
            if (this.Store != null)
            {
                this.Store.Changed += this.OnStoreChanged;
            }
            if (this.Icons != null)
            {
                this.Icons.IconReady += this.OnIconReady;
            }
            return true;
        }

        protected override Boolean OnUnload()
        {
            if (this.Store != null)
            {
                this.Store.Changed -= this.OnStoreChanged;
            }
            if (this.Icons != null)
            {
                this.Icons.IconReady -= this.OnIconReady;
            }
            return true;
        }

        private void OnStoreChanged(Object sender, EventArgs e) => this.ActionImageChanged();

        private void OnIconReady(Object sender, Int64 fileId)
        {
            if (this.Store?.GetSlot(this._index)?.Icon == fileId)
            {
                PluginLog.Info($"Slot {this._index + 1}: icon {fileId} arrived, redrawing the key");
                this.ActionImageChanged();
            }
        }

        protected override void RunCommand(String actionParameter)
        {
            var keyText = this.Store?.GetKey(this._index);
            if (!KeyCombo.TryParse(keyText, out var combo))
            {
                PluginLog.Warning($"Slot {this._index + 1}: can't send key '{keyText}'");
                return;
            }
            // Guess: SendKeyboardShortcut delivers the combo to the frontmost app (WoW).
            // If it doesn't, assign the same combo to the key as a plain keyboard
            // shortcut in Options+ and keep this action only for its label (see README).
            this.Plugin.ClientApplication.SendKeyboardShortcut(combo.Key, combo.Modifiers);
        }

        // Options+ prints this under the key image, so the spell name lives here only.
        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize)
        {
            var slot = this.Store?.GetSlot(this._index);
            return String.IsNullOrEmpty(slot?.Name) ? $"Slot {this._index + 1}" : slot.Name;
        }

        // The key image: the real spell icon when it is cached, otherwise (still
        // loading, offline, web icons off, unknown icon) the drawn glyph. No text
        // besides the slot number (see KeyArt).
        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            Int32 px;
            using (var probe = new BitmapBuilder(imageSize))
            {
                px = probe.Width;
            }
            var slot = this.Store?.GetSlot(this._index);
            var png = slot != null ? this.Icons?.TryGetPng(slot.Icon) : null;
            return BitmapImage.FromSvg(png != null
                ? KeyArt.IconSvg(this._index, png, px)
                : KeyArt.Svg(this._index, slot, px));
        }
    }

    public sealed class Slot1Command : SlotCommand { public Slot1Command() : base(1) { } }

    public sealed class Slot2Command : SlotCommand { public Slot2Command() : base(2) { } }

    public sealed class Slot3Command : SlotCommand { public Slot3Command() : base(3) { } }

    public sealed class Slot4Command : SlotCommand { public Slot4Command() : base(4) { } }

    public sealed class Slot5Command : SlotCommand { public Slot5Command() : base(5) { } }

    public sealed class Slot6Command : SlotCommand { public Slot6Command() : base(6) { } }

    public sealed class Slot7Command : SlotCommand { public Slot7Command() : base(7) { } }

    public sealed class Slot8Command : SlotCommand { public Slot8Command() : base(8) { } }

    public sealed class Slot9Command : SlotCommand { public Slot9Command() : base(9) { } }
}
