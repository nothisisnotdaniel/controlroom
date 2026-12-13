using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace ControlRoom.Server.Tests;

/// <summary>A small PNG decoder for the icon tests: reads IHDR, inflates the concatenated IDAT chunks and undoes the
/// five filter types. It decodes only 8-bit RGB (colour type 2), not interlaced; anything else throws.</summary>
internal sealed class PngPixels
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly byte[] rgb;

    private PngPixels(int width, int height, byte[] rgb)
    {
        Width = width;
        Height = height;
        this.rgb = rgb;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The colour of the pixel at column <paramref name="x"/>, row <paramref name="y"/>.</summary>
    public (int R, int G, int B) At(int x, int y)
    {
        int i = (y * Width + x) * 3;
        return (rgb[i], rgb[i + 1], rgb[i + 2]);
    }

    public static PngPixels Decode(byte[] png)
    {
        if (png.Length < 33 || !png.AsSpan(0, 8).SequenceEqual(Signature))
        {
            throw new InvalidDataException("not a PNG");
        }

        int width = 0;
        int height = 0;
        using MemoryStream idat = new();
        int offset = 8;
        while (offset + 12 <= png.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            string type = Encoding.ASCII.GetString(png, offset + 4, 4);
            ReadOnlySpan<byte> data = png.AsSpan(offset + 8, length);
            if (type == "IHDR")
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data[..4]);
                height = BinaryPrimitives.ReadInt32BigEndian(data.Slice(4, 4));
                if (data[8] != 8 || data[9] != 2 || data[12] != 0)
                {
                    throw new InvalidDataException("only 8-bit RGB, not interlaced");
                }
            }
            else if (type == "IDAT")
            {
                idat.Write(data);
            }
            else if (type == "IEND")
            {
                break;
            }

            offset += 12 + length;
        }

        idat.Position = 0;
        using ZLibStream inflate = new(idat, CompressionMode.Decompress);
        using MemoryStream raw = new();
        inflate.CopyTo(raw);
        return new PngPixels(width, height, Unfilter(raw.ToArray(), width, height));
    }

    private static byte[] Unfilter(byte[] raw, int width, int height)
    {
        const int Bpp = 3;
        int stride = width * Bpp;
        if (raw.Length < height * (stride + 1))
        {
            throw new InvalidDataException("image data too short");
        }

        byte[] pixels = new byte[height * stride];
        for (int y = 0; y < height; y++)
        {
            int filter = raw[y * (stride + 1)];
            int source = y * (stride + 1) + 1;
            int row = y * stride;
            for (int x = 0; x < stride; x++)
            {
                int a = x >= Bpp ? pixels[row + x - Bpp] : 0;
                int b = y > 0 ? pixels[row - stride + x] : 0;
                int c = x >= Bpp && y > 0 ? pixels[row - stride + x - Bpp] : 0;
                int predictor = filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => throw new InvalidDataException("unknown filter type " + filter),
                };
                pixels[row + x] = (byte)(raw[source + x] + predictor);
            }
        }

        return pixels;
    }

    /// <summary>The Paeth predictor of the PNG specification.</summary>
    internal static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    }
}
