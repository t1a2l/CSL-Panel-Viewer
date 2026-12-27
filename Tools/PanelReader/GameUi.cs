using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Xml;

// Reads the game's sprite atlas and fonts, so that the tool can draw panels the way the game does.
static partial class Program
{
    // Adds the sprites to the xml and writes atlas0.png beside it.
    static void WriteAtlas(XmlElement root, string folder)
    {
        var shared = Open("sharedassets6.assets");
        foreach (var o in shared.objects.Values.Where(o => o.cls == 114))
        {
            var r = o.Reader(); r.P(); r.Bool(); var script = r.P();
            if (r.Str() != "Ingame") continue;
            var type = Script(script).type;
            if (type?.Name != "UITextureAtlas") continue;
            var v = new Dictionary<string, object>(); r.Fields(type, v, 0);

            var all = root.OwnerDocument.CreateElement("Atlases"); root.AppendChild(all);
            var atlas = root.OwnerDocument.CreateElement("Atlas"); all.AppendChild(atlas);
            atlas.SetAttribute("id", "atlas0"); atlas.SetAttribute("name", "Ingame"); atlas.SetAttribute("texture", "atlas0.png");
            var sprites = (List<object>)v["m_Sprites"];
            foreach (Dictionary<string, object> s in sprites)
            {
                var e = root.OwnerDocument.CreateElement("Sprite"); atlas.AppendChild(e);
                e.SetAttribute("name", (string)s["m_Name"]); e.SetAttribute("region", Txt(s["m_AtlasRegion"])); e.SetAttribute("border", Txt(s["m_Border"]));
            }

            var texture = MainTexture(((PPtr)v["m_Material"]).Get());
            var (w, h, pixels) = Texture(texture);
            SavePng(Path.Combine(folder, "atlas0.png"), w, h, pixels);
            Console.WriteLine($"atlas: {sprites.Count} sprites, {w} x {h}");
            return;
        }
        throw new Exception("The game's sprite atlas was not found in sharedassets6.assets.");
    }

    // the texture is the one called _MainTex in the atlas' material
    static Obj MainTexture(Obj material)
    {
        byte[] raw = material.Reader().Raw((int)material.size), key = Encoding.ASCII.GetBytes("_MainTex");
        int at = raw.AsSpan().IndexOf(key) + key.Length;
        return new PPtr(material.file, BitConverter.ToInt32(raw, at), BitConverter.ToInt64(raw, at + 4)).Get();
    }

    // RGBA, top row first
    static (int w, int h, byte[] rgba) Texture(Obj o)
    {
        var r = o.Reader(); r.Str(); int w = r.I32(), h = r.I32(); r.I32(); int format = r.I32(); r.I32();
        r.U8(); r.U8(); r.Align(); r.I32(); r.I32();
        r.Raw(16); r.I32(); r.I32();    // filter settings, lightmap format, color space
        int size = r.I32(); byte[] d = r.Raw(size); r.Align();
        if (size == 0)
        {
            uint offset = r.U32(), length = r.U32(); string path = Path.GetFileName(r.Str());
            using var f = File.OpenRead(Path.Combine(data, path)); f.Position = offset; d = new byte[length]; f.ReadExactly(d);
        }
        var p = new byte[w * h * 4];
        void Put(int x, int y, byte red, byte green, byte blue, byte alpha)
        {
            if (x >= w || y >= h) return;
            int i = ((h - 1 - y) * w + x) * 4; p[i] = red; p[i + 1] = green; p[i + 2] = blue; p[i + 3] = alpha;
        }
        if (format is 4 or 5 or 14)     // RGBA32, ARGB32, BGRA32
        {
            int R = format == 4 ? 0 : format == 5 ? 1 : 2, G = format == 5 ? 2 : 1, B = format == 4 ? 2 : format == 5 ? 3 : 0, A = format == 5 ? 0 : 3;
            for (int i = 0; i < w * h; i++) Put(i % w, i / w, d[i * 4 + R], d[i * 4 + G], d[i * 4 + B], d[i * 4 + A]);
        }
        else if (format == 10)          // DXT1
        {
            for (int by = 0, at = 0; by < h; by += 4)
                for (int bx = 0; bx < w; bx += 4, at += 8)
                {
                    int c0 = BitConverter.ToUInt16(d, at), c1 = BitConverter.ToUInt16(d, at + 2); uint cb = BitConverter.ToUInt32(d, at + 4);
                    int[] e0 = { (c0 >> 11) * 255 / 31, (c0 >> 5 & 63) * 255 / 63, (c0 & 31) * 255 / 31 }, e1 = { (c1 >> 11) * 255 / 31, (c1 >> 5 & 63) * 255 / 63, (c1 & 31) * 255 / 31 };
                    for (int i = 0; i < 16; i++)
                    {
                        int ci = (int)(cb >> 2 * i & 3);
                        int Mix(int k) => ci == 0 ? e0[k] : ci == 1 ? e1[k] : c0 > c1 ? (ci == 2 ? (2 * e0[k] + e1[k]) / 3 : (e0[k] + 2 * e1[k]) / 3) : ci == 2 ? (e0[k] + e1[k]) / 2 : 0;
                        Put(bx + i % 4, by + i / 4, (byte)Mix(0), (byte)Mix(1), (byte)Mix(2), 255);
                    }
                }
        }
        else if (format == 12)          // DXT5
        {
            for (int by = 0, at = 0; by < h; by += 4)
                for (int bx = 0; bx < w; bx += 4, at += 16)
                {
                    int a0 = d[at], a1 = d[at + 1]; ulong ab = BitConverter.ToUInt64(d, at) >> 16;
                    int c0 = BitConverter.ToUInt16(d, at + 8), c1 = BitConverter.ToUInt16(d, at + 10); uint cb = BitConverter.ToUInt32(d, at + 12);
                    int[] e0 = { (c0 >> 11) * 255 / 31, (c0 >> 5 & 63) * 255 / 63, (c0 & 31) * 255 / 31 }, e1 = { (c1 >> 11) * 255 / 31, (c1 >> 5 & 63) * 255 / 63, (c1 & 31) * 255 / 31 };
                    for (int i = 0; i < 16; i++)
                    {
                        int ai = (int)(ab >> 3 * i & 7), ci = (int)(cb >> 2 * i & 3);
                        int alpha = ai == 0 ? a0 : ai == 1 ? a1 : a0 > a1 ? ((8 - ai) * a0 + (ai - 1) * a1) / 7 : ai == 6 ? 0 : ai == 7 ? 255 : ((6 - ai) * a0 + (ai - 1) * a1) / 5;
                        byte C(int n) => (byte)(ci == 0 ? e0[n] : ci == 1 ? e1[n] : ci == 2 ? (2 * e0[n] + e1[n]) / 3 : (e0[n] + 2 * e1[n]) / 3);
                        Put(bx + i % 4, by + i / 4, C(0), C(1), C(2), (byte)alpha);
                    }
                }
        }
        else throw new Exception("Texture format " + format + " is not supported.");
        return (w, h, p);
    }

    static void SavePng(string file, int w, int h, byte[] rgba)
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Optimal, true))
            for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgba, y * w * 4, w * 4); }
        using var f = File.Create(file);
        f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        static byte[] Big(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        void Chunk(string name, byte[] body)
        {
            var b = Encoding.ASCII.GetBytes(name).Concat(body).ToArray(); uint crc = 0xFFFFFFFF;
            foreach (var x in b) { crc ^= x; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1; }
            f.Write(Big((uint)body.Length)); f.Write(b); f.Write(Big(~crc));
        }
        Chunk("IHDR", Big((uint)w).Concat(Big((uint)h)).Concat(new byte[] { 8, 6, 0, 0, 0 }).ToArray());
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", new byte[0]);
    }

    static void WriteFonts(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var o in Open("sharedassets6.assets").objects.Values.Where(o => o.cls == 128))
        {
            string name = o.Reader().Str();
            if (name != "OpenSans-Regular" && name != "OpenSans-Semibold") continue;
            byte[] raw = o.Reader().Raw((int)o.size);
            // the font file is inside, after its length
            for (int i = 4; i + 8 < raw.Length; i++)
            {
                int length = BitConverter.ToInt32(raw, i - 4);
                if (raw[i] != 0 || raw[i + 1] != 1 || raw[i + 2] != 0 || raw[i + 3] != 0 || length < 10000 || i + length > raw.Length) continue;
                File.WriteAllBytes(Path.Combine(folder, name + ".ttf"), raw.AsSpan(i, length).ToArray());
                Console.WriteLine("font: " + name);
                break;
            }
        }
    }
}
