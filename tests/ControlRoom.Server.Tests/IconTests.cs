using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

namespace ControlRoom.Server.Tests;

/// <summary>Checks the home screen icons: served as PNG, sized as named and opaque RGB (no alpha), and (#206) the
/// graphite dial made from <c>design/app-icon-source.png</c>: full bleed with no grey or halo at the edge, no old
/// blue, the green arc, the white hub and a whole ring with a graphite margin. How the icon reads at 60 px is checked
/// by hand.</summary>
public sealed class IconTests
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Theory]
    [InlineData("/icons/apple-touch-icon.png", 180)]
    [InlineData("/icons/icon-192.png", 192)]
    [InlineData("/icons/icon-512.png", 512)]
    public async Task Icon_IsAnOpaqueRgbPngOfItsNamedSize(string path, int size)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path);
        byte[] bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.True(bytes.Length > 33);
        Assert.Equal(Signature, bytes[..8]);
        // The first chunk is IHDR: length, type, width, height, bit depth, colour type.
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(bytes, 12, 4));
        Assert.Equal(size, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)));
        Assert.Equal(size, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));
        Assert.Equal(2, bytes[25]);
        Assert.Equal(8, bytes[24]);
        Assert.Equal(0, bytes[28]);
    }

    [Theory]
    [InlineData("/icons/apple-touch-icon.png", 180)]
    [InlineData("/icons/icon-192.png", 192)]
    [InlineData("/icons/icon-512.png", 512)]
    public async Task Icon_EdgeIsGraphiteWithNoGreyOrHalo(string path, int size)
    {
        PngPixels icon = await Fetch(path);

        Assert.Equal(size, icon.Width);
        Assert.Equal(size, icon.Height);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool border = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                Assert.True(!border || IsGraphite(icon.At(x, y)), path + " edge pixel " + x + "," + y + " is " + icon.At(x, y));
            }
        }
    }

    [Theory]
    [InlineData("/icons/apple-touch-icon.png", 180)]
    [InlineData("/icons/icon-192.png", 192)]
    [InlineData("/icons/icon-512.png", 512)]
    public async Task Icon_IsTheGraphiteDialWithAGreenArcAndAWhiteHub(string path, int size)
    {
        PngPixels icon = await Fetch(path);

        bool green = false;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                (int r, int g, int b) = icon.At(x, y);
                Assert.True(b <= r + 80, path + " pixel " + x + "," + y + " is blue: " + icon.At(x, y));
                bool upperRight = x >= size / 2 && y < size / 2;
                green |= upperRight && g >= 150 && g >= r + 60 && g >= b + 60;
            }
        }

        Assert.True(green, path + " has no green arc pixel in its upper-right quarter");
        (int hubR, int hubG, int hubB) = icon.At(size / 2, size / 2);
        Assert.True(hubR >= 180 && hubG >= 180 && hubB >= 180, path + " centre is " + icon.At(size / 2, size / 2));
    }

    [Theory]
    [InlineData("/icons/apple-touch-icon.png", 180)]
    [InlineData("/icons/icon-192.png", 192)]
    [InlineData("/icons/icon-512.png", 512)]
    public async Task Icon_RingIsWholeWithAGraphiteMargin(string path, int size)
    {
        PngPixels icon = await Fetch(path);
        int y = size / 2;

        int ring = -1;
        for (int x = (int)Math.Ceiling(size * 0.05); x <= size * 0.25 && ring < 0; x++)
        {
            (int r, int g, int b) = icon.At(x, y);
            if (r >= 200 && g >= 200 && b >= 200)
            {
                ring = x;
            }
        }

        Assert.True(ring >= 0, path + " has no white ring pixel between 5% and 25% of its width on the centre line");
        bool margin = false;
        for (int x = 0; x < ring; x++)
        {
            margin |= IsGraphite(icon.At(x, y));
        }

        Assert.True(margin, path + " has no graphite left of the ring");
    }

    [Fact]
    public void Decoder_UndoesEveryFilterType()
    {
        // 2x5 RGB pixels; row n is stored with filter type n (0 none, 1 sub, 2 up, 3 average, 4 Paeth).
        byte[][] rows =
        [
            [10, 20, 30, 200, 100, 50],
            [15, 25, 35, 0, 255, 128],
            [250, 1, 2, 3, 250, 9],
            [7, 77, 177, 70, 7, 17],
            [128, 64, 32, 16, 8, 4],
        ];

        PngPixels pixels = PngPixels.Decode(Png(2, rows));

        Assert.Equal(2, pixels.Width);
        Assert.Equal(5, pixels.Height);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < 2; x++)
            {
                Assert.Equal((rows[y][x * 3], rows[y][x * 3 + 1], rows[y][x * 3 + 2]), pixels.At(x, y));
            }
        }
    }

    private static async Task<PngPixels> Fetch(string path)
    {
        using TempFactoryRoot root = new();
        using ServerFactory factory = new(root.Path);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return PngPixels.Decode(await response.Content.ReadAsByteArrayAsync());
    }

    /// <summary>Dark graphite: every channel at most 90 and nearly grey (spread at most 24); the source's grey
    /// background and light rim fail it.</summary>
    private static bool IsGraphite((int R, int G, int B) pixel)
    {
        int max = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B));
        int min = Math.Min(pixel.R, Math.Min(pixel.G, pixel.B));
        return max <= 90 && max - min <= 24;
    }

    /// <summary>Builds an 8-bit RGB PNG whose row n uses filter type n. CRCs are left at 0: the decoder skips them.</summary>
    private static byte[] Png(int width, byte[][] rows)
    {
        const int Bpp = 3;
        int stride = width * Bpp;
        using MemoryStream raw = new();
        for (int y = 0; y < rows.Length; y++)
        {
            int filter = y % 5;
            raw.WriteByte((byte)filter);
            for (int x = 0; x < stride; x++)
            {
                int a = x >= Bpp ? rows[y][x - Bpp] : 0;
                int b = y > 0 ? rows[y - 1][x] : 0;
                int c = x >= Bpp && y > 0 ? rows[y - 1][x - Bpp] : 0;
                int predictor = filter switch
                {
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => PngPixels.Paeth(a, b, c),
                    _ => 0,
                };
                raw.WriteByte((byte)(rows[y][x] - predictor));
            }
        }

        using MemoryStream compressed = new();
        using (ZLibStream zlib = new(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw.ToArray());
        }

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4, 4), rows.Length);
        header[8] = 8;
        header[9] = 2;
        byte[] data = compressed.ToArray();
        int half = data.Length / 2;
        using MemoryStream png = new();
        png.Write(Signature);
        Chunk(png, "IHDR", header);
        // Two IDAT chunks, so the decoder has to join them.
        Chunk(png, "IDAT", data[..half]);
        Chunk(png, "IDAT", data[half..]);
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(MemoryStream png, string type, byte[] data)
    {
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        png.Write(length);
        png.Write(System.Text.Encoding.ASCII.GetBytes(type));
        png.Write(data);
        png.Write(new byte[4]);
    }

    /// <summary>The design source (#206) is kept in the repo, outside wwwroot, so the icons can be made again.</summary>
    public sealed class DesignSource
    {
        private const string Sha256 = "0198e9aaa677726f829e6d658393563a7e965482db5ea98418871ca48cd264ba";

        [Fact]
        public void Source_IsTheGeminiImageAt2048Pixels()
        {
            string path = Path.Combine(RepoCopy.RepoFolder(), "design", "app-icon-source.png");

            byte[] bytes = File.ReadAllBytes(path);

            Assert.Equal(Sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
            Assert.Equal(Signature, bytes[..8]);
            Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(bytes, 12, 4));
            Assert.Equal(2048, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)));
            Assert.Equal(2048, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));
        }
    }
}
