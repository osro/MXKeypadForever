namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.IO;
    using System.IO.Compression;

    // Minimal PNG writer for 8-bit RGBA (colour type 6, no filtering), so a
    // decoded icon can be cached on disk and embedded in the key's SVG.
    internal static class Png
    {
        private static readonly UInt32[] CrcTable = BuildCrcTable();

        public static Byte[] Encode(Int32 width, Int32 height, Byte[] rgba)
        {
            if (rgba.Length != width * height * 4)
            {
                throw new ArgumentException("RGBA size does not match width x height");
            }
            using var png = new MemoryStream();
            png.Write(new Byte[] { 0x89, (Byte)'P', (Byte)'N', (Byte)'G', 0x0D, 0x0A, 0x1A, 0x0A });

            var ihdr = new Byte[13];
            BE(ihdr, 0, (UInt32)width);
            BE(ihdr, 4, (UInt32)height);
            ihdr[8] = 8;  // bit depth
            ihdr[9] = 6;  // RGBA
            Chunk(png, "IHDR", ihdr);

            using (var raw = new MemoryStream())
            {
                using (var z = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
                {
                    for (var y = 0; y < height; y++)
                    {
                        z.WriteByte(0); // filter: none
                        z.Write(rgba, y * width * 4, width * 4);
                    }
                }
                Chunk(png, "IDAT", raw.ToArray());
            }
            Chunk(png, "IEND", Array.Empty<Byte>());
            return png.ToArray();
        }

        public static Boolean LooksLikePng(Byte[] data) =>
            data != null && data.Length > 8 && data[0] == 0x89 && data[1] == (Byte)'P' && data[2] == (Byte)'N' && data[3] == (Byte)'G';

        private static void Chunk(Stream s, String type, Byte[] data)
        {
            var head = new Byte[8];
            BE(head, 0, (UInt32)data.Length);
            for (var i = 0; i < 4; i++)
            {
                head[4 + i] = (Byte)type[i];
            }
            s.Write(head);
            s.Write(data);
            var crc = 0xFFFFFFFFu;
            crc = Crc(crc, head.AsSpan(4, 4));
            crc = Crc(crc, data) ^ 0xFFFFFFFFu;
            var tail = new Byte[4];
            BE(tail, 0, crc);
            s.Write(tail);
        }

        private static UInt32 Crc(UInt32 crc, ReadOnlySpan<Byte> data)
        {
            foreach (var b in data)
            {
                crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
            }
            return crc;
        }

        private static UInt32[] BuildCrcTable()
        {
            var table = new UInt32[256];
            for (UInt32 n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }
                table[n] = c;
            }
            return table;
        }

        private static void BE(Byte[] b, Int32 o, UInt32 v)
        {
            b[o] = (Byte)(v >> 24);
            b[o + 1] = (Byte)(v >> 16);
            b[o + 2] = (Byte)(v >> 8);
            b[o + 3] = (Byte)v;
        }
    }
}
