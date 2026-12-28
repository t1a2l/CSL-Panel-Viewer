using System.IO.Compression;
using System.Text;

namespace PanelReader;

/// <summary>A texture of the game, unpacked.</summary>
class Picture
{
    // Unity's numbers for the texture formats that the game's UI and roads use
    const int Rgba32 = 4, Argb32 = 5, Dxt1 = 10, Dxt5 = 12, Bgra32 = 14;

    readonly byte[] pixels;     // red, green, blue, alpha; the top row first

    public int Width { get; }
    public int Height { get; }

    Picture(int width, int height)
    {
        Width = width;
        Height = height;
        pixels = new byte[width * height * 4];
    }

    public static Picture Read(UnityObject texture)
    {
        var reader = texture.Reader();
        reader.Text();              // name
        int width = reader.Int();
        int height = reader.Int();
        reader.Int();               // size of the complete picture
        int format = reader.Int();
        reader.Int();               // mip levels
        reader.Byte();              // is readable
        reader.Byte();              // read allowed
        reader.Align();
        reader.Int();               // number of pictures
        reader.Int();               // dimension
        reader.Bytes(16);           // filter settings
        reader.Int();               // lightmap format
        reader.Int();               // color space
        byte[] stored = reader.Bytes(reader.Int());
        reader.Align();
        if (stored.Length == 0) stored = ReadFromOtherFile(reader);

        var picture = new Picture(width, height);
        switch (format)
        {
            case Rgba32: picture.Unpack(stored, red: 0, green: 1, blue: 2, alpha: 3); break;
            case Argb32: picture.Unpack(stored, red: 1, green: 2, blue: 3, alpha: 0); break;
            case Bgra32: picture.Unpack(stored, red: 2, green: 1, blue: 0, alpha: 3); break;
            case Dxt1: picture.UnpackDxt1(stored); break;
            case Dxt5: picture.UnpackDxt5(stored); break;
            default: throw new Exception("Texture format " + format + " is not supported.");
        }
        return picture;
    }

    /// <summary>Large pictures are in a file of their own. The texture says where.</summary>
    static byte[] ReadFromOtherFile(ObjectReader reader)
    {
        uint offset = reader.UInt();
        uint length = reader.UInt();
        string name = Path.GetFileName(reader.Text());
        using var file = File.OpenRead(Path.Combine(GameFiles.DataFolder, name));
        file.Position = offset;
        var stored = new byte[length];
        file.ReadExactly(stored);
        return stored;
    }

    /// <summary>Unity stores the bottom row first. Compressed pictures can be a little larger than the texture.</summary>
    void SetPixel(int x, int y, byte red, byte green, byte blue, byte alpha)
    {
        if (x >= Width || y >= Height) return;
        int at = ((Height - 1 - y) * Width + x) * 4;
        pixels[at] = red;
        pixels[at + 1] = green;
        pixels[at + 2] = blue;
        pixels[at + 3] = alpha;
    }

    void Unpack(byte[] stored, int red, int green, int blue, int alpha)
    {
        for (int i = 0; i < Width * Height; i++)
        {
            int at = i * 4;
            SetPixel(i % Width, i / Width, stored[at + red], stored[at + green], stored[at + blue], stored[at + alpha]);
        }
    }

    // DXT stores blocks of 4 x 4 pixels: two colors, and for each pixel which of them, or which mix of them, it has.

    void UnpackDxt1(byte[] stored)
    {
        int at = 0;
        for (int y = 0; y < Height; y += 4)
        {
            for (int x = 0; x < Width; x += 4)
            {
                bool hasBlack = BitConverter.ToUInt16(stored, at) <= BitConverter.ToUInt16(stored, at + 2);
                SetBlock(x, y, BlockColors(stored, at, hasBlack), BitConverter.ToUInt32(stored, at + 4), null, 0);
                at += 8;
            }
        }
    }

    void UnpackDxt5(byte[] stored)
    {
        int at = 0;
        for (int y = 0; y < Height; y += 4)
        {
            for (int x = 0; x < Width; x += 4)
            {
                var alphas = BlockAlphas(stored[at], stored[at + 1]);
                ulong alphaChoices = BitConverter.ToUInt64(stored, at) >> 16;
                SetBlock(x, y, BlockColors(stored, at + 8, false), BitConverter.ToUInt32(stored, at + 12), alphas, alphaChoices);
                at += 16;
            }
        }
    }

    void SetBlock(int x, int y, byte[][] colors, uint colorChoices, byte[] alphas, ulong alphaChoices)
    {
        for (int i = 0; i < 16; i++)
        {
            var color = colors[colorChoices >> 2 * i & 3];
            byte alpha = alphas == null ? (byte)255 : alphas[alphaChoices >> 3 * i & 7];
            SetPixel(x + i % 4, y + i / 4, color[0], color[1], color[2], alpha);
        }
    }

    /// <summary>The two colors of a block and the two between them, or with black: the one between them, and black.</summary>
    static byte[][] BlockColors(byte[] stored, int at, bool hasBlack)
    {
        int[] first = Color565(BitConverter.ToUInt16(stored, at));
        int[] second = Color565(BitConverter.ToUInt16(stored, at + 2));
        byte[] Mix(int ofFirst, int ofSecond)
        {
            int parts = ofFirst + ofSecond;
            return first.Zip(second, (a, b) => (byte)((ofFirst * a + ofSecond * b) / parts)).ToArray();
        }
        return hasBlack
            ? new[] { Mix(1, 0), Mix(0, 1), Mix(1, 1), new byte[3] }
            : new[] { Mix(1, 0), Mix(0, 1), Mix(2, 1), Mix(1, 2) };
    }

    static int[] Color565(int color) => new[] { (color >> 11) * 255 / 31, (color >> 5 & 63) * 255 / 63, (color & 31) * 255 / 31 };

    /// <summary>The two alpha values of a block and those between them: six, or four together with 0 and 255.</summary>
    static byte[] BlockAlphas(int first, int second)
    {
        var alphas = new byte[8];
        alphas[0] = (byte)first;
        alphas[1] = (byte)second;
        int steps = first > second ? 7 : 5;
        for (int i = 1; i < steps; i++) alphas[i + 1] = (byte)(((steps - i) * first + i * second) / steps);
        if (steps == 5) alphas[7] = 255;
        return alphas;
    }

    public void SavePng(string path)
    {
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        byte[] eightBitRgba = { 8, 6, 0, 0, 0 };
        WriteChunk(file, "IHDR", BigEndian((uint)Width).Concat(BigEndian((uint)Height)).Concat(eightBitRgba).ToArray());
        WriteChunk(file, "IDAT", PackedRows());
        WriteChunk(file, "IEND", Array.Empty<byte>());
    }

    byte[] PackedRows()
    {
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            int rowLength = Width * 4;
            for (int y = 0; y < Height; y++)
            {
                zip.WriteByte(0);       // the row is stored as it is
                zip.Write(pixels, y * rowLength, rowLength);
            }
        }
        return packed.ToArray();
    }

    static void WriteChunk(Stream file, string name, byte[] body)
    {
        var chunk = Encoding.ASCII.GetBytes(name).Concat(body).ToArray();
        file.Write(BigEndian((uint)body.Length));
        file.Write(chunk);
        file.Write(BigEndian(Checksum(chunk)));
    }

    static uint Checksum(byte[] bytes)
    {
        uint sum = 0xFFFFFFFF;
        foreach (byte next in bytes)
        {
            sum ^= next;
            for (int bit = 0; bit < 8; bit++) sum = (sum & 1) != 0 ? sum >> 1 ^ 0xEDB88320 : sum >> 1;
        }
        return ~sum;
    }

    static byte[] BigEndian(uint value) => new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };
}
