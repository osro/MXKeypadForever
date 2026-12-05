namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Globalization;
    using System.Text;

    // Draws a key image as SVG (rendered by BitmapImage.FromSvg; Svg.Skia ships
    // with the Logi Plugin Service), on a 100x100 canvas scaled to `px`:
    //   - with an icon: the real WoW icon filling the key, a thin frame and the
    //     slot label on a small dark chip in the top-left corner;
    //   - without one (empty slot, icon still loading, offline, not found): a
    //     plain dark tile with the same label, plus three small dots while a
    //     download is in flight.
    // No name text: Options+ prints the action's display name under the key.
    // `label` is the slot number on page 1 ("3") and page·slot later ("2·3").
    internal static class KeyArt
    {
        public static String Svg(String label, Byte[] png, Boolean loading, Int32 px)
        {
            var sb = new StringBuilder();
            sb.Append(Invariant($"<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' width='{px}' height='{px}' viewBox='0 0 100 100'>"));
            sb.Append("<rect width='100' height='100' fill='#000'/>");
            if (png != null)
            {
                // WoW icons have a ~5/64 dark rim; drawing at 112 units with -6 offset trims it.
                var data = Convert.ToBase64String(png);
                sb.Append("<defs><clipPath id='k'><rect x='2' y='2' width='96' height='96' rx='11'/></clipPath></defs>");
                sb.Append(Invariant($"<g clip-path='url(#k)'><image x='-6' y='-6' width='112' height='112' preserveAspectRatio='none' href='data:image/png;base64,{data}' xlink:href='data:image/png;base64,{data}'/></g>"));
                sb.Append("<rect x='2' y='2' width='96' height='96' rx='11' fill='none' stroke='#000' stroke-opacity='0.85' stroke-width='2.5'/>");
                sb.Append("<rect x='3.6' y='3.6' width='92.8' height='92.8' rx='9.5' fill='none' stroke='#c8b27a' stroke-opacity='0.55' stroke-width='1'/>");
            }
            else
            {
                sb.Append("<rect x='2' y='2' width='96' height='96' rx='11' fill='#101318'/>");
                sb.Append("<rect x='3.6' y='3.6' width='92.8' height='92.8' rx='9.5' fill='none' stroke='#ffffff' stroke-opacity='0.10' stroke-width='1'/>");
                if (loading)
                {
                    sb.Append("<g fill='#9aa1ad' fill-opacity='0.6'><circle cx='38' cy='54' r='3.5'/><circle cx='50' cy='54' r='3.5'/><circle cx='62' cy='54' r='3.5'/></g>");
                }
            }
            var chipW = label.Length <= 1 ? 19 : 11 + (8 * label.Length);
            sb.Append(Invariant($"<rect x='7' y='7' width='{chipW}' height='19' rx='4' fill='#000' fill-opacity='0.72'/>"));
            sb.Append(Invariant($"<text x='{7 + (chipW / 2.0)}' y='21.5' text-anchor='middle' font-family='Helvetica, Arial, sans-serif' font-weight='bold' font-size='14' fill='#f1f3f6'>{label}</text>"));
            sb.Append("</svg>");
            return sb.ToString();
        }

        private static String Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    }
}
