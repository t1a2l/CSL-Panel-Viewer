namespace PanelReader;

/// <summary>Copies the game's fonts out of its files.</summary>
static class Fonts
{
    const int SmallestFont = 10000;     // bytes, to tell a font from other data that starts like one

    static readonly string[] names = { "OpenSans-Regular", "OpenSans-Semibold" };

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var font in GameFiles.Open("sharedassets6.assets").Objects(UnityClass.Font))
        {
            string name = font.Reader().Text();
            if (!names.Contains(name)) continue;
            var file = FontFileIn(font.AllBytes());
            if (file == null) continue;
            File.WriteAllBytes(Path.Combine(folder, name + ".ttf"), file);
            Console.WriteLine("font: " + name);
        }
    }

    /// <summary>The TrueType file inside the font object: it comes after its length and starts with 0, 1, 0, 0.</summary>
    static byte[] FontFileIn(byte[] stored)
    {
        ReadOnlySpan<byte> start = new byte[] { 0, 1, 0, 0 };
        for (int at = 4; at + 8 < stored.Length; at++)
        {
            if (!stored.AsSpan(at, 4).SequenceEqual(start)) continue;
            int length = BitConverter.ToInt32(stored, at - 4);
            if (length >= SmallestFont && at + length <= stored.Length) return stored.AsSpan(at, length).ToArray();
        }
        return null;
    }
}
