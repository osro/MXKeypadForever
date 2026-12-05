namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.IO;

    // Decoder for BLP2, the texture format of WoW's icons (interface/icons/*.blp).
    // Only the first (largest) mip level is decoded, to straight RGBA (8 bits each).
    //
    // Header (148 bytes, little-endian):
    //   "BLP2", uint32 type (1), uint8 encoding (1 palette, 2 DXT, 3 BGRA),
    //   uint8 alphaDepth (0/1/4/8), uint8 alphaType (DXT: 0 DXT1, 1 DXT3, 7 DXT5),
    //   uint8 hasMips, uint32 width, uint32 height, uint32 mipOffsets[16],
    //   uint32 mipSizes[16]; then a 256-entry BGRA palette (1024 bytes).
    internal static class Blp
    {
        internal sealed class Image
        {
            public Image(Int32 width, Int32 height, Byte[] rgba)
            {
                this.Width = width;
                this.Height = height;
                this.Rgba = rgba;
            }

            public Int32 Width { get; }

            public Int32 Height { get; }

            public Byte[] Rgba { get; }
        }

        private const Int32 PaletteOffset = 148;

        public static Image Decode(ReadOnlySpan<Byte> blp)
        {
            if (blp.Length < PaletteOffset || blp[0] != (Byte)'B' || blp[1] != (Byte)'L' || blp[2] != (Byte)'P' || blp[3] != (Byte)'2')
            {
                throw new InvalidDataException("Not a BLP2 file");
            }
            var encoding = blp[8];
            var alphaDepth = blp[9];
            var alphaType = blp[10];
            var width = (Int32)U32(blp, 12);
            var height = (Int32)U32(blp, 16);
            var offset = (Int32)U32(blp, 20);
            var size = (Int32)U32(blp, 84);
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
            {
                throw new InvalidDataException($"Bad BLP size {width}x{height}");
            }
            if (offset <= 0 || size <= 0 || (Int64)offset + size > blp.Length)
            {
                throw new InvalidDataException("BLP mip 0 is outside the file");
            }
            var data = blp.Slice(offset, size);
            switch (encoding)
            {
                case 1:
                    return new Image(width, height, Palette(blp, data, width, height, alphaDepth));
                case 2:
                    return new Image(width, height, Dxt(data, width, height, alphaDepth, alphaType));
                case 3:
                    return new Image(width, height, Bgra(data, width, height));
                default:
                    throw new InvalidDataException($"Unknown BLP encoding {encoding}");
            }
        }

        // 8-bit palette indices, then a separate alpha plane of alphaDepth bits per pixel.
        private static Byte[] Palette(ReadOnlySpan<Byte> blp, ReadOnlySpan<Byte> data, Int32 w, Int32 h, Int32 alphaDepth)
        {
            if (blp.Length < PaletteOffset + 1024)
            {
                throw new InvalidDataException("BLP palette missing");
            }
            var n = w * h;
            var alphaBytes = (n * alphaDepth + 7) / 8;
            if (data.Length < n + alphaBytes)
            {
                throw new InvalidDataException("BLP palette data too short");
            }
            var palette = blp.Slice(PaletteOffset, 1024);
            var rgba = new Byte[n * 4];
            for (var i = 0; i < n; i++)
            {
                var p = data[i] * 4;
                rgba[i * 4] = palette[p + 2];
                rgba[i * 4 + 1] = palette[p + 1];
                rgba[i * 4 + 2] = palette[p];
                rgba[i * 4 + 3] = alphaDepth switch
                {
                    0 => 255,
                    1 => (Byte)(((data[n + i / 8] >> (i % 8)) & 1) * 255),
                    4 => (Byte)(((data[n + i / 2] >> ((i % 2) * 4)) & 0x0F) * 17),
                    8 => data[n + i],
                    _ => throw new InvalidDataException($"Unknown BLP alpha depth {alphaDepth}"),
                };
            }
            return rgba;
        }

        private static Byte[] Bgra(ReadOnlySpan<Byte> data, Int32 w, Int32 h)
        {
            var n = w * h;
            if (data.Length < n * 4)
            {
                throw new InvalidDataException("BLP BGRA data too short");
            }
            var rgba = new Byte[n * 4];
            for (var i = 0; i < n; i++)
            {
                rgba[i * 4] = data[i * 4 + 2];
                rgba[i * 4 + 1] = data[i * 4 + 1];
                rgba[i * 4 + 2] = data[i * 4];
                rgba[i * 4 + 3] = data[i * 4 + 3];
            }
            return rgba;
        }

        // DXT1 (8 bytes per 4x4 block), DXT3 and DXT5 (16 bytes: alpha block + colour block).
        private static Byte[] Dxt(ReadOnlySpan<Byte> data, Int32 w, Int32 h, Int32 alphaDepth, Int32 alphaType)
        {
            var format = alphaDepth <= 1 ? 1 : alphaType == 7 ? 5 : 3;
            var blockSize = format == 1 ? 8 : 16;
            var bw = (w + 3) / 4;
            var bh = (h + 3) / 4;
            if (data.Length < bw * bh * blockSize)
            {
                throw new InvalidDataException("BLP DXT data too short");
            }
            var rgba = new Byte[w * h * 4];
            Span<Byte> colours = stackalloc Byte[16];
            Span<Byte> alphas = stackalloc Byte[16];
            Span<Byte> palette8 = stackalloc Byte[8];
            for (var by = 0; by < bh; by++)
            {
                for (var bx = 0; bx < bw; bx++)
                {
                    var block = data.Slice((by * bw + bx) * blockSize, blockSize);
                    var colourBlock = format == 1 ? block : block.Slice(8);
                    var c0 = (UInt16)(colourBlock[0] | (colourBlock[1] << 8));
                    var c1 = (UInt16)(colourBlock[2] | (colourBlock[3] << 8));
                    Rgb565(c0, colours, 0);
                    Rgb565(c1, colours, 4);
                    // DXT1 with c0 <= c1 has 3 colours + transparent black; DXT3/5 always use 4 colours.
                    var fourColour = format != 1 || c0 > c1;
                    for (var k = 0; k < 3; k++)
                    {
                        if (fourColour)
                        {
                            colours[8 + k] = (Byte)((2 * colours[k] + colours[4 + k]) / 3);
                            colours[12 + k] = (Byte)((colours[k] + 2 * colours[4 + k]) / 3);
                        }
                        else
                        {
                            colours[8 + k] = (Byte)((colours[k] + colours[4 + k]) / 2);
                            colours[12 + k] = 0;
                        }
                    }
                    colours[3] = colours[7] = colours[11] = 255;
                    colours[15] = (Byte)(fourColour ? 255 : 0);
                    var indices = U32(colourBlock, 4);

                    if (format == 5)
                    {
                        palette8[0] = block[0];
                        palette8[1] = block[1];
                        for (var k = 2; k < 8; k++)
                        {
                            palette8[k] = block[0] > block[1]
                                ? (Byte)(((8 - k) * block[0] + (k - 1) * block[1]) / 7)
                                : k < 6 ? (Byte)(((6 - k) * block[0] + (k - 1) * block[1]) / 5) : (Byte)(k == 6 ? 0 : 255);
                        }
                        UInt64 bits = 0;
                        for (var k = 0; k < 6; k++)
                        {
                            bits |= (UInt64)block[2 + k] << (8 * k);
                        }
                        for (var p = 0; p < 16; p++)
                        {
                            alphas[p] = palette8[(Int32)((bits >> (3 * p)) & 7)];
                        }
                    }
                    else if (format == 3)
                    {
                        for (var p = 0; p < 16; p++)
                        {
                            alphas[p] = (Byte)(((block[p / 2] >> ((p % 2) * 4)) & 0x0F) * 17);
                        }
                    }

                    for (var p = 0; p < 16; p++)
                    {
                        var x = bx * 4 + p % 4;
                        var y = by * 4 + p / 4;
                        if (x >= w || y >= h)
                        {
                            continue;
                        }
                        var ci = (Int32)((indices >> (2 * p)) & 3) * 4;
                        var o = (y * w + x) * 4;
                        rgba[o] = colours[ci];
                        rgba[o + 1] = colours[ci + 1];
                        rgba[o + 2] = colours[ci + 2];
                        rgba[o + 3] = format == 1 ? (alphaDepth == 0 ? (Byte)255 : colours[ci + 3]) : alphas[p];
                    }
                }
            }
            return rgba;
        }

        private static void Rgb565(UInt16 c, Span<Byte> into, Int32 at)
        {
            var r = (c >> 11) & 0x1F;
            var g = (c >> 5) & 0x3F;
            var b = c & 0x1F;
            into[at] = (Byte)((r << 3) | (r >> 2));
            into[at + 1] = (Byte)((g << 2) | (g >> 4));
            into[at + 2] = (Byte)((b << 3) | (b >> 2));
        }

        private static UInt32 U32(ReadOnlySpan<Byte> d, Int32 o) =>
            (UInt32)(d[o] | (d[o + 1] << 8) | (d[o + 2] << 16) | (d[o + 3] << 24));
    }
}
