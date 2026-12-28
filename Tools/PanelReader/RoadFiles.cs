using System.Globalization;

namespace PanelReader;

/// <summary>Copies one of the game's roads, for the sample junction: its lanes, its models and their pictures.</summary>
static class RoadFiles
{
    static readonly string[] roadFields =
    {
        "m_halfWidth", "m_pavementWidth", "m_segmentLength", "m_minHeight", "m_maxHeight", "m_minCornerOffset", "m_maxCornerOffset",
        "m_maxTurnAngle", "m_surfaceLevel", "m_clipSegmentEnds", "m_enableBendingSegments", "m_enableBendingNodes", "m_enableMiddleNodes",
        "m_flatJunctions", "m_straightSegmentEnds", "m_twistSegmentEnds"
    };

    static readonly string[] laneFields = { "m_position", "m_width", "m_verticalOffset", "m_stopOffset", "m_speedLimit" };
    static readonly string[] laneFlags = { "m_direction", "m_laneType", "m_vehicleType" };

    public static void Write(string road, string folder)
    {
        Directory.CreateDirectory(folder);
        var info = BehaviourData.AllIn("sharedassets11.assets")
            .FirstOrDefault(b => b.ClassName == "NetInfo" && GameObjectData.Read(b.GameObject).name == road);
        if (info == null)
        {
            Console.WriteLine("The road " + road + " was not found in the game.");
            return;
        }

        var fields = info.Fields();
        WriteModel(fields, "m_segments", Path.Combine(folder, "segment"));
        WriteModel(fields, "m_nodes", Path.Combine(folder, "node"));
        File.WriteAllLines(Path.Combine(folder, "road.txt"), Describe(fields));      // last: it says that the rest is there
        Console.WriteLine("road: " + road);
    }

    static IEnumerable<string> Describe(Dictionary<string, object> road)
    {
        foreach (var name in roadFields)
        {
            if (road.TryGetValue(name, out var value)) yield return name + "\t" + ValueText.Of(value);
        }
        foreach (Dictionary<string, object> lane in (List<object>)road["m_lanes"])
        {
            var values = laneFields.Select(name => ValueText.Of(lane[name]));
            var flags = laneFlags.Select(name => Convert.ToInt64(lane[name]).ToString(CultureInfo.InvariantCulture));
            yield return "lane\t" + string.Join("\t", values.Concat(flags));
        }
    }

    /// <summary>The first model of a list, as a .mesh and a .png file.</summary>
    static void WriteModel(Dictionary<string, object> road, string list, string fileName)
    {
        var model = (Dictionary<string, object>)((List<object>)road[list])[0];
        WriteMesh(((Pointer)model["m_mesh"]).Target(), fileName + ".mesh");
        SpriteSheets.MainPictureOf(((Pointer)model["m_material"]).Target()).SavePng(fileName + ".png");
    }

    /// <summary>Writes the positions, normals, first texture coordinates and triangles of a Unity 5.6 mesh.</summary>
    static void WriteMesh(UnityObject mesh, string path)
    {
        var reader = mesh.Reader();
        string name = reader.Text();
        reader.Bytes(44 * reader.Int());        // parts
        reader.Bytes(40 * reader.Int());        // blend shapes: vertices
        reader.Bytes(12 * reader.Int());        // blend shapes: shapes
        for (int left = reader.Int(); left > 0; left--)
        {
            reader.Text();                      // blend shapes: name of a channel
            reader.Bytes(12);
        }
        reader.Bytes(4 * reader.Int());         // blend shapes: weights
        reader.Bytes(64 * reader.Int());        // bind poses
        reader.Bytes(4 * reader.Int());         // bone names
        reader.UInt();                          // root bone
        bool isPacked = reader.Byte() != 0;
        if (isPacked) throw new Exception("the mesh " + name + " is packed");
        reader.Bytes(3);                        // is readable, keep vertices, keep triangles
        byte[] triangles = reader.Bytes(reader.Int());
        reader.Align();
        reader.Bytes(32 * reader.Int());        // skin
        reader.UInt();                          // channels in use

        int vertexCount = reader.Int();
        var channels = new VertexChannel[reader.Int()];
        for (int i = 0; i < channels.Length; i++) channels[i] = new VertexChannel(reader.Bytes(4));
        byte[] vertices = reader.Bytes(reader.Int());
        int vertexSize = channels.Sum(c => c.Size);

        using var file = new BinaryWriter(File.Create(path));
        void WriteChannel(int number, int numbersPerVertex)
        {
            var channel = channels[number];
            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                for (int i = 0; i < numbersPerVertex; i++)
                {
                    bool isStored = i < channel.Count && channel.IsFloat;
                    file.Write(isStored ? BitConverter.ToSingle(vertices, vertex * vertexSize + channel.Offset + i * 4) : 0f);
                }
            }
        }

        file.Write(vertexCount);
        WriteChannel(0, 3);     // positions
        WriteChannel(1, 3);     // normals
        WriteChannel(3, 2);     // texture coordinates
        file.Write(triangles.Length / 2);
        file.Write(triangles);
    }

    /// <summary>What a vertex has of one kind, for example its normal. Stored as stream, offset, format and count.</summary>
    readonly struct VertexChannel
    {
        readonly byte format;
        public int Offset { get; }
        public int Count { get; }

        public VertexChannel(byte[] stored)
        {
            Offset = stored[1];
            format = stored[2];
            Count = stored[3];
        }

        public bool IsFloat => format == 0;
        public int Size => Count * (format == 0 ? 4 : format == 1 ? 2 : 1);
    }
}
