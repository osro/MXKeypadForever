namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;

    // Shared behaviour of one keypad key bound to one addon slot, by flat slot
    // index (0-based: (page - 1) * 9 + slot - 1). Used by the page 1 actions
    // (Slot 1..9) and the actions for pages 2 and later (PageSlotCommand).
    internal static class SlotKeys
    {
        public static void Run(MXKeypadForeverPlugin plugin, Int32 index)
        {
            var keyText = plugin?.Store.GetKey(index);
            if (!KeyCombo.TryParse(keyText, out var combo))
            {
                PluginLog.Warning($"{Label(index)}: can't send key '{keyText}'");
                return;
            }
            // Guess: SendKeyboardShortcut delivers the combo to the frontmost app (WoW).
            // If it doesn't, assign the same combo to the key as a plain keyboard
            // shortcut in Options+ and keep this action only for its label (see README).
            plugin.ClientApplication.SendKeyboardShortcut(combo.Key, combo.Modifiers);
        }

        // Options+ prints this under the key image, so the spell name lives here only.
        public static String DisplayName(MXKeypadForeverPlugin plugin, Int32 index)
        {
            var slot = plugin?.Store.GetSlot(index);
            return String.IsNullOrEmpty(slot?.Name) ? Label(index) : slot.Name;
        }

        // The real spell icon when it is cached, otherwise (still loading,
        // offline, web icons off, unknown icon) the drawn glyph. No text besides
        // the slot number chip (see KeyArt).
        public static BitmapImage Image(MXKeypadForeverPlugin plugin, Int32 index, PluginImageSize imageSize)
        {
            Int32 px;
            using (var probe = new BitmapBuilder(imageSize))
            {
                px = probe.Width;
            }
            var slot = plugin?.Store.GetSlot(index);
            var png = slot != null ? plugin.Icons.TryGetPng(slot.Icon) : null;
            var chip = ChipLabel(index);
            return BitmapImage.FromSvg(png != null ? KeyArt.IconSvg(chip, png, px) : KeyArt.Svg(chip, slot, px));
        }

        // "Slot 3" on page 1, "Page 2 · Slot 3" later.
        public static String Label(Int32 index)
        {
            var page = (index / SlotStore.SlotCount) + 1;
            var slot = (index % SlotStore.SlotCount) + 1;
            return page == 1 ? $"Slot {slot}" : $"Page {page} · Slot {slot}";
        }

        private static String ChipLabel(Int32 index)
        {
            var page = (index / SlotStore.SlotCount) + 1;
            var slot = (index % SlotStore.SlotCount) + 1;
            return page == 1 ? $"{slot}" : $"{page}·{slot}";
        }
    }
}
