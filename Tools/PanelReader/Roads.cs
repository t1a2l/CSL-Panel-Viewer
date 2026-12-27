using System.Globalization;
using System.Text;

// Copies one of the game's roads, for the sample junction: its lanes, its models and their pictures.
static partial class Program
{
    static void WriteRoad(string road, string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var o in Open("sharedassets11.assets").objects.Values.Where(o => o.cls == 114))
        {
            var r = o.Reader(); var go = r.P(); r.Bool(); var (type, cls) = Script(r.P()); if (cls != "NetInfo" || GameObj(go.Get()).name != road) continue;
            r.Str(); var v = new Dictionary<string, object>(); r.Fields(type, v, 0);
            var text = new List<string>();
            foreach (var k in new[] { "m_halfWidth", "m_pavementWidth", "m_segmentLength", "m_minHeight", "m_maxHeight", "m_minCornerOffset", "m_maxCornerOffset", "m_maxTurnAngle", "m_surfaceLevel",
                "m_clipSegmentEnds", "m_enableBendingSegments", "m_enableBendingNodes", "m_enableMiddleNodes", "m_flatJunctions", "m_straightSegmentEnds", "m_twistSegmentEnds" }) if (v.TryGetValue(k, out var x)) text.Add(k + "\t" + Txt(x));
            foreach (Dictionary<string, object> l in (List<object>)v["m_lanes"])
                text.Add("lane\t" + string.Join("\t", new[] { "m_position", "m_width", "m_verticalOffset", "m_stopOffset", "m_speedLimit" }.Select(k => Txt(l[k])).Concat(new[] { "m_direction", "m_laneType", "m_vehicleType" }.Select(k => Convert.ToInt64(l[k]).ToString(CultureInfo.InvariantCulture)))));
            foreach (var (list, name) in new[] { ("m_segments", "segment"), ("m_nodes", "node") })
            {
                var part = (Dictionary<string, object>)((List<object>)v[list])[0];
                WriteMesh(((PPtr)part["m_mesh"]).Get(), Path.Combine(folder, name + ".mesh"));
                var (w, h, pixels) = Texture(MainTexture(((PPtr)part["m_material"]).Get())); SavePng(Path.Combine(folder, name + ".png"), w, h, pixels);
            }
            File.WriteAllLines(Path.Combine(folder, "road.txt"), text);      // last: it says that the rest is there
            Console.WriteLine("road: " + road);
            return;
        }
        Console.WriteLine("The road " + road + " was not found in the game.");
    }

    // positions, normals, the first texture coordinates and the triangles of a Unity 5.6 mesh
    static void WriteMesh(Obj o, string file)
    {
        var r = o.Reader(); string name = r.Str();
        for (int i = r.I32(); i > 0; i--) r.Raw(20 + 24);
        r.Raw(40 * r.I32()); r.Raw(12 * r.I32());                                                                   // blend shapes: vertices, shapes
        for (int i = r.I32(); i > 0; i--) { r.Str(); r.Raw(12); } r.Raw(4 * r.I32());                               // channels, weights
        r.Raw(64 * r.I32()); r.Raw(4 * r.I32()); r.U32(); if (r.U8() != 0) throw new Exception("the mesh " + name + " is packed"); r.Raw(3);
        var index = r.Raw(r.I32()); r.Align(); r.Raw(32 * r.I32());
        r.U32(); int count = r.I32(); var c = new byte[r.I32()][]; for (int i = 0; i < c.Length; i++) c[i] = r.Raw(4); var d = r.Raw(r.I32());
        int Size(byte format) => format == 0 ? 4 : format == 1 ? 2 : 1;
        int stride = c.Sum(x => x[3] * Size(x[2]));
        using var w = new BinaryWriter(File.Create(file)); w.Write(count);
        void Channel(int n, int size) { for (int v = 0; v < count; v++) for (int k = 0; k < size; k++) w.Write(c[n][3] > k && c[n][2] == 0 ? BitConverter.ToSingle(d, v * stride + c[n][1] + k * 4) : 0f); }
        Channel(0, 3); Channel(1, 3); Channel(3, 2);
        w.Write(index.Length / 2); w.Write(index);
    }
}
