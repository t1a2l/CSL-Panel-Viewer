using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The game's own road that Setup has read (GameUI/road): its lanes for the sample junction, and its models, which the game's code
    /// bends into place.</summary>
    public static class Roads
    {
        const int NetLayer = 5;
        const ushort FirstArm = Samples.Junction + 1;
        const ushort LastArm = Samples.Junction + 4;

        static string folder;

        delegate void Filler(ref int vertex, ref int triangle, RenderGroup.MeshData data);

        /// <summary>Whether Setup has read the road.</summary>
        public static bool Real
        {
            get { return Folder != "" && File.Exists(Path.Combine(Folder, "road.txt")); }
        }

        static string Folder
        {
            get
            {
                if (folder != null) return folder;
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-cslXml");
                folder = at < 0 || at + 1 >= args.Length ? "" : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[at + 1])), "road");
                return folder;
            }
        }

        /// <summary>Gives a road the size and the lanes of the real one. False when Setup has not read it.</summary>
        public static bool Fill(NetInfo info)
        {
            if (!Real) return false;
            var lanes = new List<NetInfo.Lane>();
            foreach (var line in File.ReadAllLines(Path.Combine(Folder, "road.txt")))
            {
                var parts = line.Split('\t');
                if (parts[0] == "lane") lanes.Add(ReadLane(parts));
                else SetSize(info, parts[0], parts[1]);
            }
            info.m_lanes = lanes.ToArray();
            info.m_requireSegmentRenderers = true;
            return true;
        }

        static void SetSize(NetInfo info, string name, string value)
        {
            var field = typeof(NetInfo).GetField(name, All);
            if (field == null) return;
            field.SetValue(info, field.FieldType == typeof(bool) ? (object)bool.Parse(value) : Number(value));
        }

        static float Number(string text)
        {
            return float.Parse(text, CultureInfo.InvariantCulture);
        }

        static NetInfo.Lane ReadLane(string[] parts)
        {
            var way = (NetInfo.Direction)Whole(parts[6]);
            return new NetInfo.Lane
            {
                m_position = Number(parts[1]),
                m_width = Number(parts[2]),
                m_verticalOffset = Number(parts[3]),
                m_stopOffset = Number(parts[4]),
                m_speedLimit = Number(parts[5]),
                m_direction = way,
                m_finalDirection = way,
                m_laneType = (NetInfo.LaneType)Whole(parts[7]),
                m_vehicleType = (VehicleInfo.VehicleType)Whole(parts[8]),
                m_allowConnect = true,
            };
        }

        static int Whole(string text)
        {
            return (int)long.Parse(text, CultureInfo.InvariantCulture);
        }

        /// <summary>The lanes begin where the road meets the junction, as the game cuts it.</summary>
        public static void Lanes()
        {
            for (ushort id = FirstArm; id <= LastArm; id++) CutLanes(id);
        }

        static void CutLanes(ushort id)
        {
            var net = Singleton<NetManager>.instance;
            ref NetSegment road = ref net.m_segments.m_buffer[id];
            var info = road.Info;
            var right = Vector3.Cross(Vector3.up, road.m_startDirection);
            Corners(id, true, right, out var startLeft, out var startRight);
            Corners(id, false, right, out var endLeft, out var endRight);
            uint lane = road.m_lanes;
            for (int i = 0; i < info.m_lanes.Length && lane != 0; i++)
            {
                float across = info.m_lanes[i].m_position / info.m_halfWidth * 0.5f + 0.5f;
                var up = Vector3.up * info.m_lanes[i].m_verticalOffset;
                var from = Vector3.Lerp(startLeft, startRight, across) + up;
                var to = Vector3.Lerp(endLeft, endRight, across) + up;
                net.m_lanes.m_buffer[lane].m_bezier = new Bezier3 { a = from, b = Vector3.Lerp(from, to, 0.333f), c = Vector3.Lerp(from, to, 0.667f), d = to };
                net.m_lanes.m_buffer[lane].m_length = Vector3.Distance(from, to);
                lane = net.m_lanes.m_buffer[lane].m_nextLane;
            }
            if (id == FirstArm) Log("the road starts " + Vector3.Distance((startLeft + startRight) * 0.5f, Samples.JunctionPosition) + " m from the middle");
        }

        /// <summary>The two corners at one end of a road. The game's left and right are seen from that end, here they are the same for both
        /// ends.</summary>
        static void Corners(ushort id, bool start, Vector3 toRight, out Vector3 left, out Vector3 right)
        {
            ref NetSegment road = ref Singleton<NetManager>.instance.m_segments.m_buffer[id];
            road.CalculateCorner(id, true, start, true, out left, out _, out _);
            road.CalculateCorner(id, true, start, false, out right, out _, out _);
            if (Vector3.Dot(left - right, toRight) <= 0f) return;
            var other = left;
            left = right;
            right = other;
        }

        // ---------------------------------------------------------------- the picture

        /// <summary>Shows the sample junction to this camera: the game's road, or plain grey ones when there is none.</summary>
        public static void Show(Camera eye, int layer)
        {
            var ground = Shape("Sample ground", PrimitiveType.Quad, layer, new Color(0.17f, 0.21f, 0.12f));
            ground.position = Samples.JunctionPosition + Vector3.down * 1.2f;
            ground.rotation = Quaternion.Euler(90f, 0f, 0f);
            ground.localScale = new Vector3(900f, 900f, 1f);
            if (!BuildReal(layer))
                foreach (var size in new[] { new Vector3(32f, 0.2f, 160f), new Vector3(160f, 0.2f, 32f) })
                {
                    var road = Shape("Sample road", PrimitiveType.Cube, layer, new Color(0.15f, 0.15f, 0.16f));
                    road.position = Samples.JunctionPosition + Vector3.down * 0.5f;
                    road.localScale = size;
                }
            if (eye.GetComponent<Overlays>() == null) eye.gameObject.AddComponent<Overlays>();
        }

        static Transform Shape(string name, PrimitiveType type, int layer, Color color)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.layer = layer;
            UnityEngine.Object.Destroy(shape.GetComponent<Collider>());
            shape.GetComponent<Renderer>().sharedMaterial = Paint(color, null);
            return shape.transform;
        }

        static Material Paint(Color color, string picture)
        {
            var material = new Material(Shader.Find("CSLHarness/Road") ?? Shader.Find("Sprites/Default")) { color = color };
            if (picture == null) return material;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            texture.LoadImage(File.ReadAllBytes(Path.Combine(Folder, picture + ".png")));
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 8;
            material.mainTexture = texture;
            return material;
        }

        static bool BuildReal(int layer)
        {
            if (!Real) return false;
            try
            {
                Build(layer);
                return true;
            }
            catch (Exception e)
            {
                Log("the road could not be drawn: " + (e.InnerException ?? e));
                return false;
            }
        }

        static void Build(int layer)
        {
            var net = Singleton<NetManager>.instance;
            var info = net.m_nodes.m_buffer[Samples.Junction].Info;
            info.m_segments = new[] { new NetInfo.Segment { m_combinedLod = Lod(ReadModel("segment")), m_layer = NetLayer } };
            info.m_nodes = new[] { new NetInfo.Node { m_combinedLod = Lod(ReadModel("node")), m_layer = NetLayer, m_maxSameTags = 7, m_maxOtherTags = 7 } };
            info.m_netLayers = 1 << NetLayer;
            try
            {
                Draw("Sample roads", "segment", layer, (ref int vertex, ref int triangle, RenderGroup.MeshData data) =>
                {
                    for (ushort id = FirstArm; id <= LastArm; id++)
                        Populate(typeof(NetSegment), net.m_segments.m_buffer[id], id, ref vertex, ref triangle, data);
                });
                Draw("Sample junction", "node", layer, (ref int vertex, ref int triangle, RenderGroup.MeshData data) =>
                    Populate(typeof(NetNode), net.m_nodes.m_buffer[Samples.Junction], Samples.Junction, ref vertex, ref triangle, data));
            }
            finally
            {
                info.m_segments = new NetInfo.Segment[0];
                info.m_nodes = new NetInfo.Node[0];
                info.m_netLayers = 0;
            }
        }

        static NetInfo.LodValue Lod(RenderGroup.MeshData data)
        {
            return new NetInfo.LodValue { m_key = new NetInfo.LodKey { m_mesh = new NetInfo.MeshValue { m_data = data } } };
        }

        static RenderGroup.MeshData ReadModel(string name)
        {
            using (var file = new BinaryReader(File.OpenRead(Path.Combine(Folder, name + ".mesh"))))
            {
                int count = file.ReadInt32();
                var data = new RenderGroup.MeshData
                {
                    m_vertices = ReadAll(count, () => new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle())),
                    m_normals = ReadAll(count, () => new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle())),
                    m_uvs = ReadAll(count, () => new Vector2(file.ReadSingle(), file.ReadSingle())),
                    m_tangents = ReadAll(count, () => new Vector4(1f, 0f, 0f, 1f)),
                };
                data.m_triangles = ReadAll(file.ReadInt32(), () => (int)file.ReadUInt16());
                return data;
            }
        }

        static T[] ReadAll<T>(int count, Func<T> read)
        {
            var all = new T[count];
            for (int i = 0; i < count; i++) all[i] = read();
            return all;
        }

        /// <summary>Lets the game's code add its bent model of this road or junction to the data.</summary>
        static void Populate(Type type, object item, ushort id, ref int vertex, ref int triangle, RenderGroup.MeshData data)
        {
            var method = type.GetMethods(All).First(m => m.Name == "PopulateGroupData" && !m.IsStatic);
            var args = new object[] { id, 0, 0, NetLayer, vertex, triangle, Vector3.zero, data, Vector3.zero, Vector3.zero, 0f, 0f, false };
            method.Invoke(item, args);
            vertex = (int)args[4];
            triangle = (int)args[5];
        }

        static void Draw(string name, string part, int layer, Filler fill)
        {
            const int most = 20000;
            int vertices = 0, triangles = 0;
            var data = new RenderGroup.MeshData
            {
                m_vertices = new Vector3[most],
                m_normals = new Vector3[most],
                m_tangents = new Vector4[most],
                m_uvs = new Vector2[most],
                m_uvs2 = new Vector2[most],
                m_uvs3 = new Vector2[most],
                m_uvs4 = new Vector4[most],
                m_colors = new Color32[most],
                m_triangles = new int[most * 3],
            };
            fill(ref vertices, ref triangles, data);
            Log("drawn " + name + ": " + vertices + " points, " + triangles / 3 + " triangles");

            var mesh = new Mesh
            {
                vertices = data.m_vertices.Take(vertices).ToArray(),
                normals = data.m_normals.Take(vertices).ToArray(),
                uv = data.m_uvs.Take(vertices).ToArray(),
            };
            mesh.triangles = data.m_triangles.Take(triangles).ToArray();
            mesh.RecalculateBounds();
            var piece = new GameObject(name) { layer = layer };
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = Paint(Color.white, part);
        }
    }
}
