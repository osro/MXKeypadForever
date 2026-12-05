namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.RegularExpressions;

    // Draws a key image for a slot: a WoW-style "spell icon" made from a glyph
    // and a colour chosen from the spell name (nature = green leaf, fire =
    // orange flame, ...). The real game icons live in WoW's CASC archives, which
    // a plugin can't read without a CASC reader (see README), so we draw our own.
    //
    // The image has no spell name in it: Options+ prints the action's display
    // name (GetCommandDisplayName) under the image itself, so drawing the name
    // too showed it twice. The lower part of the image is kept dark and plain so
    // that caption stays readable if Options+ draws it over the image.
    //
    // Rendered as SVG through BitmapImage.FromSvg (Svg.Skia ships with the
    // Logi Plugin Service).
    internal static class KeyArt
    {
        internal readonly struct Style
        {
            public Style(String glyph, String colour)
            {
                this.Glyph = glyph;
                this.Colour = colour;
            }

            public String Glyph { get; }

            public String Colour { get; }
        }

        // Ordered: first match wins. Names are the English client's spell names.
        private static readonly (Regex pattern, Style style)[] Rules =
        {
            // Druid heals get different glyphs so neighbouring keys don't look the same.
            (R("regrowth|wild growth|lifebloom|living seed|efflorescence"), new Style("sprout", "#7be36a")),
            (R("healing touch|nourish|swiftmend|tranquil|healing wave|healing surge|chain heal"), new Style("cross", "#4fd88a")),
            (R("rejuv|mark of the wild|thorns|innervate|entangl|nature|earth|barkskin"), new Style("leaf", "#5fd35f")),
            (R("fire|flame|pyro|scorch|immolat|incinerat|conflag|combust|hellfire|meteor|living bomb|lava|searing"), new Style("flame", "#ff8a2a")),
            (R("frost|ice|blizzard|cold|chill|freez|glacial|hypotherm"), new Style("snow", "#62c1ff")),
            (R("arcane|missile|polymorph|blink|evocat|mana|counterspell|starfire|starsurge|moonkin"), new Style("star", "#b56cff")),
            (R("lightning|shock|thunder|storm|chain|wrath|static"), new Style("bolt", "#ffe25a")),
            (R("shadow|curse|corrupt|drain|fear|void|death coil|mind|siphon|agony|haunt|moonfire|sunfire|insect"), new Style("moon", "#9a7bff")),
            (R("holy|light|smite|bless|divine|heal|renew|prayer|mend|resurrect|rebirth|revive|redemption|consecrat|judgement|exorcism|seal"), new Style("sun", "#ffc848")),
            (R("water|tide|wave|riptide|purif|cleans|remove|cure|abolish"), new Style("drop", "#4fd8d0")),
            (R("bear|cat|claw|maul|rake|rip|shred|swipe|mangle|ferocious|growl|prowl|dash|roar|bash|pounce|feral|travel|aquatic|form"), new Style("paw", "#e0a45a")),
            (R("shield|protect|barkskin|wall|block|defen|armor|ward|guard|survival"), new Style("shield", "#9fb7c8")),
            (R("strike|slam|cleave|shot|stab|attack|execute|rend|backstab|sinister|eviscerat|mortal|blade|charge|hamstring|kick|pummel"), new Style("sword", "#ff5a5a")),
        };

        private static readonly String[] FallbackColours = { "#5fd35f", "#ff8a2a", "#62c1ff", "#b56cff", "#ffe25a", "#4fd8d0", "#ffc848", "#e0a45a", "#ff5a5a" };

        private static Regex R(String pattern) => new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        public static Style StyleFor(SlotInfo slot)
        {
            if (slot == null)
            {
                return new Style("empty", "#6b7280");
            }
            if (slot.Type == "item")
            {
                return new Style("bag", "#f2b24c");
            }
            if (slot.Type == "macro")
            {
                return new Style("gear", "#9db4d6");
            }
            var name = slot.Name ?? "";
            foreach (var (pattern, style) in Rules)
            {
                if (pattern.IsMatch(name))
                {
                    return style;
                }
            }
            // Unknown: a stable colour from the name (or icon ID), with a gem glyph.
            var hash = slot.Icon != 0 ? slot.Icon : StableHash(name);
            return new Style("gem", FallbackColours[(Int32)((UInt32)hash % FallbackColours.Length)]);
        }

        private static Int64 StableHash(String s)
        {
            unchecked
            {
                UInt32 h = 2166136261;
                foreach (var c in s)
                {
                    h = (h ^ c) * 16777619;
                }
                return h;
            }
        }

        // SVG on a 100x100 canvas, scaled to `px`.
        public static String Svg(Int32 index, SlotInfo slot, Int32 px) => Svg((index + 1).ToString(CultureInfo.InvariantCulture), slot, px);

        public static String Svg(String label, SlotInfo slot, Int32 px)
        {
            var style = StyleFor(slot);
            var c = style.Colour;
            var empty = slot == null;
            var sb = new StringBuilder();
            sb.Append(Invariant($"<svg xmlns='http://www.w3.org/2000/svg' width='{px}' height='{px}' viewBox='0 0 100 100'>"));
            sb.Append("<defs>");
            sb.Append(Invariant($"<radialGradient id='bg' cx='50%' cy='36%' r='70%'><stop offset='0' stop-color='{c}' stop-opacity='{(empty ? 0.10 : 0.55)}'/><stop offset='0.55' stop-color='{c}' stop-opacity='{(empty ? 0.03 : 0.16)}'/><stop offset='1' stop-color='#000' stop-opacity='0'/></radialGradient>"));
            sb.Append(Invariant($"<linearGradient id='gl' x1='0' y1='0' x2='0' y2='1'><stop offset='0' stop-color='#fff'/><stop offset='1' stop-color='{c}'/></linearGradient>"));
            sb.Append("<filter id='glow' x='-50%' y='-50%' width='200%' height='200%'><feGaussianBlur stdDeviation='3.2'/></filter>");
            sb.Append("</defs>");

            // Background: near-black with a coloured light behind the glyph.
            sb.Append("<rect width='100' height='100' fill='#0b0d12'/>");
            sb.Append("<rect width='100' height='100' fill='url(#bg)'/>");
            // Thin frame in the spell colour, like an action-button border.
            sb.Append(Invariant($"<rect x='3' y='3' width='94' height='94' rx='12' fill='none' stroke='{c}' stroke-opacity='{(empty ? 0.35 : 0.85)}' stroke-width='2.2'/>"));

            // Glyph centred in the upper part (y 10..70), glow first.
            var path = GlyphPath(style.Glyph);
            if (path != null)
            {
                sb.Append(Invariant($"<g transform='translate(50 40)'>"));
                if (!empty)
                {
                    sb.Append(Invariant($"<g filter='url(#glow)' opacity='0.9'>{path.Replace("FILL", c, StringComparison.Ordinal)}</g>"));
                }
                sb.Append(path.Replace("FILL", empty ? "#4b5563" : "url(#gl)", StringComparison.Ordinal));
                sb.Append("</g>");
            }

            // Slot number, small, top-left.
            sb.Append(Invariant($"<text x='10' y='20' font-family='Helvetica, Arial, sans-serif' font-weight='bold' font-size='15' fill='#c9ced8' fill-opacity='0.85'>{label}</text>"));
            if (empty)
            {
                sb.Append("<text x='50' y='86' text-anchor='middle' font-family='Helvetica, Arial, sans-serif' font-size='13' fill='#9aa1ad'>empty</text>");
            }
            sb.Append("</svg>");
            return sb.ToString();
        }

        // The real game icon filling the key (its own dark border cropped off,
        // corners rounded), a thin frame, and the slot number on a dark chip in
        // the top-left corner. No name: Options+ prints it under the key.
        public static String IconSvg(Int32 index, Byte[] png, Int32 px) => IconSvg((index + 1).ToString(CultureInfo.InvariantCulture), png, px);

        // `label` goes on the chip: "3" on page 1, "2·3" on page 2 and later.
        public static String IconSvg(String label, Byte[] png, Int32 px)
        {
            var sb = new StringBuilder();
            sb.Append(Invariant($"<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='{px}' height='{px}' viewBox='0 0 100 100'>"));
            sb.Append("<defs><clipPath id='k'><rect x='2' y='2' width='96' height='96' rx='11'/></clipPath></defs>");
            sb.Append("<rect width='100' height='100' fill='#000'/>");
            // WoW icons have a ~5/64 dark rim; drawing at 112 units with -6 offset trims it.
            var data = Convert.ToBase64String(png);
            sb.Append(Invariant($"<g clip-path='url(#k)'><image x='-6' y='-6' width='112' height='112' preserveAspectRatio='none' href='data:image/png;base64,{data}' xlink:href='data:image/png;base64,{data}'/></g>"));
            sb.Append("<rect x='2' y='2' width='96' height='96' rx='11' fill='none' stroke='#000' stroke-opacity='0.85' stroke-width='2.5'/>");
            sb.Append("<rect x='3.6' y='3.6' width='92.8' height='92.8' rx='9.5' fill='none' stroke='#c8b27a' stroke-opacity='0.55' stroke-width='1'/>");
            var chipW = label.Length <= 1 ? 19 : 11 + 8 * label.Length;
            sb.Append(Invariant($"<rect x='7' y='7' width='{chipW}' height='19' rx='4' fill='#000' fill-opacity='0.72'/>"));
            sb.Append(Invariant($"<text x='{7 + chipW / 2.0}' y='21.5' text-anchor='middle' font-family='Helvetica, Arial, sans-serif' font-weight='bold' font-size='14' fill='#f1f3f6'>{label}</text>"));
            sb.Append("</svg>");
            return sb.ToString();
        }

        private static String Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

        // Glyphs centred on (0,0), about 56 units across. "FILL" is replaced by the fill paint.
        private static String GlyphPath(String glyph) => glyph switch
        {
            "leaf" => "<path fill='FILL' d='M-20 22 C-26 -6 -6 -26 24 -26 C24 6 6 26 -20 22 Z'/><path d='M-18 20 L16 -16' stroke='#0b0d12' stroke-width='3' stroke-linecap='round' opacity='0.7'/>",
            "sprout" => "<g fill='FILL'><path d='M-2 28 C-4 14 -2 4 2 -4 L6 -2 C2 6 0 16 3 28 Z'/><path d='M2 -2 C-2 -18 -18 -24 -26 -20 C-22 -6 -10 0 2 -2 Z'/><path d='M4 -6 C8 -22 22 -28 28 -22 C24 -10 14 -4 4 -6 Z'/></g>",
            "cross" => "<path fill='FILL' d='M-8 -26 H8 V-8 H26 V8 H8 V26 H-8 V8 H-26 V-8 H-8 Z'/>",
            "flame" => "<path fill='FILL' d='M0 -28 C10 -14 22 -6 20 8 C18 22 8 28 0 28 C-8 28 -20 22 -20 8 C-20 -2 -12 -6 -10 -14 C-6 -8 -4 -6 -2 -4 C-4 -14 -2 -22 0 -28 Z'/><path fill='#0b0d12' opacity='0.35' d='M0 6 C5 11 7 16 5 21 C3 25 -3 25 -5 21 C-7 16 -4 12 0 6 Z'/>",
            "snow" => "<g stroke='FILL' stroke-width='5' stroke-linecap='round' fill='none'><path d='M0 -27 V27 M-23.4 -13.5 L23.4 13.5 M-23.4 13.5 L23.4 -13.5'/><path d='M-7 -21 L0 -14 L7 -21 M-7 21 L0 14 L7 21'/></g>",
            "star" => "<path fill='FILL' d='M0 -28 L7 -9 L27 -9 L11 3 L17 23 L0 11 L-17 23 L-11 3 L-27 -9 L-7 -9 Z'/>",
            "bolt" => "<path fill='FILL' d='M6 -29 L-16 4 L-2 4 L-8 29 L16 -6 L2 -6 Z'/>",
            "moon" => "<path fill='FILL' d='M8 -26 A26 26 0 1 0 26 8 A20 20 0 1 1 8 -26 Z'/>",
            "sun" => "<g fill='FILL'><circle r='12'/><g stroke='FILL' stroke-width='5' stroke-linecap='round'><path d='M0 -27 V-18 M0 18 V27 M-27 0 H-18 M18 0 H27 M-19 -19 L-13 -13 M13 13 L19 19 M-19 19 L-13 13 M13 -13 L19 -19'/></g></g>",
            "drop" => "<path fill='FILL' d='M0 -28 C8 -14 20 -2 20 10 C20 21 11 28 0 28 C-11 28 -20 21 -20 10 C-20 -2 -8 -14 0 -28 Z'/>",
            "paw" => "<g fill='FILL'><ellipse cx='0' cy='12' rx='14' ry='12'/><ellipse cx='-17' cy='-6' rx='6' ry='8'/><ellipse cx='-6' cy='-18' rx='6' ry='8'/><ellipse cx='6' cy='-18' rx='6' ry='8'/><ellipse cx='17' cy='-6' rx='6' ry='8'/></g>",
            "shield" => "<path fill='FILL' d='M0 -28 L22 -20 C22 4 14 20 0 28 C-14 20 -22 4 -22 -20 Z'/><path d='M0 -20 V20' stroke='#0b0d12' stroke-width='3' opacity='0.45'/>",
            "sword" => "<g fill='FILL'><path d='M-3 -29 L3 -29 L3 10 L-3 10 Z'/><path d='M-14 10 H14 V15 H-14 Z'/><path d='M-3 15 H3 V25 H-3 Z'/><circle cy='27' r='3.5'/></g>",
            "bag" => "<g fill='FILL'><path d='M-20 -6 C-20 -14 20 -14 20 -6 L24 22 C24 27 -24 27 -24 22 Z'/><path d='M-8 -14 C-8 -26 8 -26 8 -14' fill='none' stroke='FILL' stroke-width='4'/></g>",
            "gear" => "<g fill='FILL'><circle r='15'/><g stroke='FILL' stroke-width='8'><path d='M0 -26 V26 M-26 0 H26 M-18 -18 L18 18 M-18 18 L18 -18'/></g></g><circle r='6' fill='#0b0d12'/>",
            "gem" => "<path fill='FILL' d='M0 -26 L22 -6 L0 26 L-22 -6 Z'/><path fill='#fff' opacity='0.35' d='M0 -26 L10 -6 L-10 -6 Z'/>",
            "empty" => "<rect x='-20' y='-20' width='40' height='40' rx='8' fill='none' stroke='FILL' stroke-width='3' stroke-dasharray='6 5'/>",
            _ => null,
        };
    }
}
