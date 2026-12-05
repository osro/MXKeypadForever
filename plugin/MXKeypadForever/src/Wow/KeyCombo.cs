namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;

    // Turns a WoW binding string such as "ALT-CTRL-SHIFT-F1" into the
    // key + modifiers that ClientApplication.SendKeyboardShortcut takes.
    // Supports the same keys the addon accepts: F1-F24, A-Z, 0-9, NUMPAD0-9.
    internal readonly struct KeyCombo
    {
        public KeyCombo(VirtualKeyCode key, ModifierKey modifiers, String text)
        {
            this.Key = key;
            this.Modifiers = modifiers;
            this.Text = text;
        }

        public VirtualKeyCode Key { get; }

        public ModifierKey Modifiers { get; }

        public String Text { get; }

        public static Boolean TryParse(String text, out KeyCombo combo)
        {
            combo = default;
            if (String.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var parts = text.Trim().ToUpperInvariant().Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return false;
            }

            var modifiers = ModifierKey.None;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i])
                {
                    // Guess: on macOS ModifierKey.Alt is sent as Option, which WoW reads as ALT,
                    // and ModifierKey.Control as the Control key (WoW's CTRL), not Command.
                    case "ALT": modifiers |= ModifierKey.Alt; break;
                    case "CTRL": modifiers |= ModifierKey.Control; break;
                    case "SHIFT": modifiers |= ModifierKey.Shift; break;
                    default: return false; // META/CMD etc. not supported
                }
            }

            if (!TryParseKey(parts[parts.Length - 1], out var key))
            {
                return false;
            }

            combo = new KeyCombo(key, modifiers, text.Trim().ToUpperInvariant());
            return true;
        }

        private static Boolean TryParseKey(String name, out VirtualKeyCode key)
        {
            key = VirtualKeyCode.None;
            if (name.Length >= 2 && name[0] == 'F' && Int32.TryParse(name.Substring(1), out var f) && f >= 1 && f <= 24)
            {
                return Enum.TryParse("F" + f, out key);
            }
            if (name.StartsWith("NUMPAD", StringComparison.Ordinal) && name.Length == 7 && Char.IsDigit(name[6]))
            {
                return Enum.TryParse("NumPad" + name[6], out key);
            }
            if (name.Length == 1 && (Char.IsDigit(name[0]) || (name[0] >= 'A' && name[0] <= 'Z')))
            {
                return Enum.TryParse("Key" + name, out key);
            }
            return false;
        }
    }
}
