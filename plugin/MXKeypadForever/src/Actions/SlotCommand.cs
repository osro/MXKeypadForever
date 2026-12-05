namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;

    // Page 1: one MX Keypad key = one slot. Nine separate commands (Slot 1..Slot 9)
    // rather than one command with nine parameters, so each shows up as its own
    // action in Options+ and can be dragged straight onto a key. (Kept as they
    // were before pages existed, so keys already placed in Options+ keep working.)
    // Pages 2 and later: PageSlotCommand.
    public abstract class SlotCommand : PluginDynamicCommand
    {
        private readonly Int32 _index;

        protected SlotCommand(Int32 slot)
            : base($"Slot {slot}", $"Press the WoW key combo of MX Keypad Forever slot {slot} (page 1) and show its spell.", "WoW Forever")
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
                PluginLog.Info($"Slot {this._index + 1}: icon {fileId} download finished, redrawing the key");
                this.ActionImageChanged();
            }
        }

        protected override void RunCommand(String actionParameter) => SlotKeys.Run(this.Plugin as MXKeypadForeverPlugin, this._index);

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) =>
            SlotKeys.DisplayName(this.Plugin as MXKeypadForeverPlugin, this._index);

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            SlotKeys.Image(this.Plugin as MXKeypadForeverPlugin, this._index, imageSize);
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
