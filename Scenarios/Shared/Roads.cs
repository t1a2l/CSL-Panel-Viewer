using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Math;
using UnityEngine;

namespace CSLScenario
{
    /// <summary>The game's own road that Setup has read (GameUI/road): its lanes for the sample junction, and its models, which the game's code bends into place.</summary>
    public static class Roads
    {
        const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static string folder;
        static string Folder
        {
            get
            {
                if (folder != null) return folder;
                var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-cslXml");
                return folder = at < 0 || at + 1 >= args.Length ? "" : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[at + 1])), "road");
            }
        }
        public static bool Real { get { return Folder != "" && File.Exists(Path.Combine(Folder, "road.txt")); } }

        /// Gives a road the size and the lanes of the real one. False when Setup has not read it.
        public static bool Fill(NetInfo info)
        {
            if (!Real) return false;
            var lanes = new List<NetInfo.Lane>();
            foreach (var line in File.ReadAllLines(Path.Combine(Folder, "road.txt")))
            {
                var p = line.Split('\t'); Func<int, float> f = i => float.Parse(p[i], CultureInfo.InvariantCulture); Func<int, int> n = i => (int)long.Parse(p[i], CultureInfo.InvariantCulture);
                if (p[0] != "lane") { var field = typeof(NetInfo).GetField(p[0], All); if (field != null) field.SetValue(info, field.FieldType == typeof(bool) ? (object)bool.Parse(p[1]) : f(1)); continue; }
                lanes.Add(new NetInfo.Lane { m_position = f(1), m_width = f(2), m_verticalOffset = f(3), m_stopOffset = f(4), m_speedLimit = f(5), m_direction = (NetInfo.Direction)n(6), m_finalDirection = (NetInfo.Direction)n(6), m_laneType = (NetInfo.LaneType)n(7), m_vehicleType = (VehicleInfo.VehicleType)n(8), m_allowConnect = true });
            }
            info.m_lanes = lanes.ToArray();
            info.m_requireSegmentRenderers = true;
            return true;
        }

        /// The lanes begin where the road meets the junction, as the game cuts it.
        public static void Lanes()
        {
            var net = Singleton<NetManager>.instance;
            for (ushort id = Samples.Junction + 1; id <= Samples.Junction + 4; id++)
            {
                ref NetSegment s = ref net.m_segments.m_buffer[id]; var info = s.Info; Vector3 way; bool smooth; Vector3 a, b, c, d;
                s.CalculateCorner(id, true, true, true, out a, out way, out smooth); s.CalculateCorner(id, true, true, false, out b, out way, out smooth);
                s.CalculateCorner(id, true, false, true, out c, out way, out smooth); s.CalculateCorner(id, true, false, false, out d, out way, out smooth);
                uint lane = s.m_lanes; var right = Vector3.Cross(Vector3.up, s.m_startDirection); if (Vector3.Dot(a - b, right) > 0f) { var x = a; a = b; b = x; } if (Vector3.Dot(c - d, right) > 0f) { var x = c; c = d; d = x; }
                for (int l = 0; l < info.m_lanes.Length && lane != 0; l++, lane = net.m_lanes.m_buffer[lane].m_nextLane)
                {
                    float at = info.m_lanes[l].m_position / info.m_halfWidth * 0.5f + 0.5f; var up = Vector3.up * info.m_lanes[l].m_verticalOffset;
                    var from = Vector3.Lerp(a, b, at) + up; var to = Vector3.Lerp(c, d, at) + up;
                    net.m_lanes.m_buffer[lane].m_bezier = new Bezier3 { a = from, b = Vector3.Lerp(from, to, 0.333f), c = Vector3.Lerp(from, to, 0.667f), d = to }; net.m_lanes.m_buffer[lane].m_length = Vector3.Distance(from, to);
                }
                if (id == Samples.Junction + 1) Fake.Log("the road starts " + Vector3.Distance((a + b) * 0.5f, Samples.JunctionPosition) + " m from the middle");
            }
        }

        static RenderGroup.MeshData Read(string name)
        {
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(Folder, name + ".mesh"))))
            {
                int n = r.ReadInt32(); var d = new RenderGroup.MeshData();
                d.m_vertices = new Vector3[n]; for (int i = 0; i < n; i++) d.m_vertices[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                d.m_normals = new Vector3[n]; for (int i = 0; i < n; i++) d.m_normals[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                d.m_uvs = new Vector2[n]; for (int i = 0; i < n; i++) d.m_uvs[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                d.m_tangents = new Vector4[n]; for (int i = 0; i < n; i++) d.m_tangents[i] = new Vector4(1f, 0f, 0f, 1f);
                d.m_triangles = new int[r.ReadInt32()]; for (int i = 0; i < d.m_triangles.Length; i++) d.m_triangles[i] = r.ReadUInt16();
                return d;
            }
        }

        static NetInfo.LodValue Lod(RenderGroup.MeshData data) { return new NetInfo.LodValue { m_key = new NetInfo.LodKey { m_mesh = new NetInfo.MeshValue { m_data = data } } }; }

        /// Shows the sample junction to this camera: the game's road, or plain grey ones when there is none.
        public static void Show(Camera eye, int layer)
        {
            var at = Samples.JunctionPosition; var ground = GameObject.CreatePrimitive(PrimitiveType.Quad); ground.name = "Sample ground"; ground.layer = layer; UnityEngine.Object.Destroy(ground.GetComponent<Collider>());
            ground.transform.position = at + Vector3.down * 1.2f; ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f); ground.transform.localScale = new Vector3(900f, 900f, 1f);
            ground.GetComponent<Renderer>().sharedMaterial = Paint(new Color(0.17f, 0.21f, 0.12f), null);
            bool drawn = false;
            if (Real) try { Build(layer); drawn = true; } catch (Exception e) { Fake.Log("the road could not be drawn: " + (e.InnerException ?? e)); }
            if (!drawn) foreach (var size in new[] { new Vector3(32f, 0.2f, 160f), new Vector3(160f, 0.2f, 32f) })
            {
                var road = GameObject.CreatePrimitive(PrimitiveType.Cube); road.name = "Sample road"; road.layer = layer; UnityEngine.Object.Destroy(road.GetComponent<Collider>());
                road.transform.position = at + Vector3.down * 0.5f; road.transform.localScale = size; road.GetComponent<Renderer>().sharedMaterial = Paint(new Color(0.15f, 0.15f, 0.16f), null);
            }
            if (eye.GetComponent<Overlays>() == null) eye.gameObject.AddComponent<Overlays>();
        }

        static Material Paint(Color color, string picture)
        {
            var m = new Material(Shader.Find("CSLHarness/Road") ?? Shader.Find("Sprites/Default")); m.color = color;
            if (picture != null) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, true); t.LoadImage(File.ReadAllBytes(Path.Combine(Folder, picture + ".png"))); t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 8; m.mainTexture = t; }
            return m;
        }

        static void Build(int layer)
        {
            var net = Singleton<NetManager>.instance; var info = net.m_nodes.m_buffer[Samples.Junction].Info;
            info.m_segments = new[] { new NetInfo.Segment { m_combinedLod = Lod(Read("segment")), m_layer = 5 } };
            info.m_nodes = new[] { new NetInfo.Node { m_combinedLod = Lod(Read("node")), m_layer = 5, m_maxSameTags = 7, m_maxOtherTags = 7 } };
            info.m_netLayers = 1 << 5;
            try
            {
                Piece("Sample roads", "segment", layer, (ref int v, ref int t, RenderGroup.MeshData d) => { for (ushort id = Samples.Junction + 1; id <= Samples.Junction + 4; id++) Populate(typeof(NetSegment), net.m_segments.m_buffer[id], id, ref v, ref t, d); });
                Piece("Sample junction", "node", layer, (ref int v, ref int t, RenderGroup.MeshData d) => Populate(typeof(NetNode), net.m_nodes.m_buffer[Samples.Junction], Samples.Junction, ref v, ref t, d));
            }
            finally { info.m_segments = new NetInfo.Segment[0]; info.m_nodes = new NetInfo.Node[0]; info.m_netLayers = 0; }
        }

        delegate void Filler(ref int vertex, ref int triangle, RenderGroup.MeshData data);

        static void Populate(Type type, object item, ushort id, ref int vertex, ref int triangle, RenderGroup.MeshData data)
        {
            var method = type.GetMethods(All).First(m => m.Name == "PopulateGroupData" && !m.IsStatic);
            var with = new object[] { id, 0, 0, 5, vertex, triangle, Vector3.zero, data, Vector3.zero, Vector3.zero, 0f, 0f, false };
            method.Invoke(item, with); vertex = (int)with[4]; triangle = (int)with[5];
        }

        static void Piece(string name, string part, int layer, Filler fill)
        {
            const int most = 20000; int v = 0, t = 0;
            var d = new RenderGroup.MeshData { m_vertices = new Vector3[most], m_normals = new Vector3[most], m_tangents = new Vector4[most], m_uvs = new Vector2[most], m_uvs2 = new Vector2[most], m_uvs3 = new Vector2[most], m_uvs4 = new Vector4[most], m_colors = new Color32[most], m_triangles = new int[most * 3] };
            fill(ref v, ref t, d);
            Fake.Log("drawn " + name + ": " + v + " points, " + t / 3 + " triangles");
            var mesh = new Mesh { vertices = d.m_vertices.Take(v).ToArray(), normals = d.m_normals.Take(v).ToArray(), uv = d.m_uvs.Take(v).ToArray() }; mesh.triangles = d.m_triangles.Take(t).ToArray(); mesh.RecalculateBounds();
            var go = new GameObject(name) { layer = layer }; go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = Paint(Color.white, part);
        }
    }

    /// <summary>What a tool paints on the ground. The game does it with a step after each picture of the camera, and with its own shaders; here the same calls are drawn plainly.</summary>
    public class Overlays : MonoBehaviour
    {
        static Material paint; static bool drawing; static readonly HashSet<string> told = new HashSet<string>();
        const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        RenderManager.CameraInfo info; Camera eye;

        void Awake()
        {
            eye = GetComponent<Camera>(); paint = new Material(Shader.Find("CSLHarness/Overlay") ?? Shader.Find("Sprites/Default"));
            var harmony = new HarmonyLib.Harmony("CSLScenario.Overlays");
            foreach (var m in typeof(OverlayEffect).GetMethods(All | BindingFlags.DeclaredOnly))
            {
                var p = m.GetParameters(); string mine = m.Name == "DrawQuad" ? (p[1].ParameterType == typeof(Color) ? "Quad" : "Picture") : m.Name == "DrawCircle" ? "Circle" : m.Name == "DrawBezier" ? "Bezier" : m.Name == "DrawSegment" ? (p[3].ParameterType == typeof(float) ? "Line" : "Area") : null;
                if (mine != null) harmony.Patch(m, new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod(mine, All)));
            }
            var holder = new GameObject("Overlay effect"); holder.SetActive(false);      // asleep: it would look for the game's shaders
            Fake.Field(typeof(RenderManager), "m_overlay").SetValue(Singleton<RenderManager>.instance, holder.AddComponent<OverlayEffect>());
            info = new RenderManager.CameraInfo(); Fake.Field(typeof(RenderManager), "m_cameraInfo").SetValue(Singleton<RenderManager>.instance, info);
        }

        Vector3 grabbed;
        /// The wheel goes nearer and farther, the middle button drags the ground.
        void Update()
        {
            if (!Singleton<LoadingManager>.instance.m_loadingComplete || ColossalFramework.UI.UIView.IsInsideUI()) return;
            float wheel = Input.GetAxis("Mouse ScrollWheel"); var t = transform; float height = t.position.y - Samples.JunctionPosition.y;
            if (wheel != 0f && (wheel > 0f ? height > 35f : height < 400f)) t.position += t.forward * height * Mathf.Clamp(wheel, -0.3f, 0.3f);
            Vector3 now; if (!Ground(out now)) return;
            if (Input.GetMouseButtonDown(2)) grabbed = now; else if (Input.GetMouseButton(2)) t.position += grabbed - now;
        }
        bool Ground(out Vector3 point) { var ray = eye.ScreenPointToRay(Input.mousePosition); float far; bool hit = new Plane(Vector3.up, Samples.JunctionPosition).Raycast(ray, out far); point = ray.GetPoint(far); return hit; }

        void OnPostRender()
        {
            if (Camera.current != eye || !Singleton<LoadingManager>.instance.m_loadingComplete) return;
            var t = eye.transform; info.m_camera = eye; info.m_position = t.position; info.m_rotation = t.rotation; info.m_forward = t.forward; info.m_right = t.right; info.m_up = t.up; info.m_near = eye.nearClipPlane; info.m_far = eye.farClipPlane; info.m_height = t.position.y; info.m_layerMask = -1;
            info.m_bounds = new Bounds(t.position, Vector3.one * 4000f); info.m_nearBounds = info.m_bounds;
            var tools = ToolsModifierControl.toolController; var tool = tools == null ? null : tools.CurrentTool;
            if (tool == null || !tool.isActiveAndEnabled) return;
            drawing = true;
            try { tool.RenderOverlay(info); }
            catch (Exception e) { if (told.Add(e.GetType().Name + tool.GetType().Name)) Fake.Log("the overlay of " + tool.GetType().Name + " failed: " + e); }
            drawing = false;
        }

        static void Begin(Texture picture, Color color, int mode) { paint.mainTexture = picture; paint.SetPass(0); GL.Begin(mode); GL.Color(color); }

        static void Band(Color color, Bezier3 b, float width, float from, float to)
        {
            Begin(null, color, GL.TRIANGLE_STRIP);
            for (int i = 0; i <= 24; i++)
            {
                float at = Mathf.Lerp(from, to, i / 24f); var p = b.Position(at); var way = b.Tangent(at); way.y = 0f; var side = new Vector3(way.z, 0f, -way.x).normalized * width * 0.5f;
                GL.Vertex(p - side); GL.Vertex(p + side);
            }
            GL.End();
        }

        static void Disc(Color color, Vector3 center, float outer, float inner)
        {
            Begin(null, color, GL.TRIANGLE_STRIP);
            for (int i = 0; i <= 40; i++) { float a = i * Mathf.PI / 20f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); GL.Vertex(center + d * inner); GL.Vertex(center + d * outer); }
            GL.End();
        }

        static Color Thin(Color c) { c.a *= 0.35f; return c; }

        static bool Bezier(Color color, Bezier3 bezier, float size, float cutStart, float cutEnd)
        {
            if (!drawing) return false;
            float length = Mathf.Max(0.01f, Vector3.Distance(bezier.a, bezier.b) + Vector3.Distance(bezier.b, bezier.c) + Vector3.Distance(bezier.c, bezier.d));
            float from = cutStart > 0f ? Mathf.Min(0.5f, cutStart / length) : 0f, to = cutEnd > 0f ? 1f - Mathf.Min(0.5f, cutEnd / length) : 1f;
            Band(size > 4f ? Thin(color) : color, bezier, size, from, to);
            if (cutStart <= 0f && size <= 4f) Disc(color, bezier.a, size * 0.5f, 0f);
            if (cutEnd <= 0f && size <= 4f) Disc(color, bezier.d, size * 0.5f, 0f);
            return false;
        }

        static bool Circle(Color color, Vector3 center, float size)
        {
            if (!drawing) return false;
            float r = size * 0.5f; if (r < 2f) { Disc(color, center, r, 0f); return false; }
            Disc(Thin(color), center, r, 0f); Disc(color, center, r, r - Mathf.Min(0.6f, r * 0.1f)); return false;
        }

        static void Four(Texture picture, Color color, Quad3 q)
        {
            Begin(picture, color, GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex(q.a); GL.TexCoord2(0f, 1f); GL.Vertex(q.b); GL.TexCoord2(1f, 1f); GL.Vertex(q.c); GL.TexCoord2(1f, 0f); GL.Vertex(q.d); GL.End();
        }
        static bool Quad(Color color, Quad3 quad) { if (drawing) Four(null, color, quad); return false; }
        static bool Picture(Texture2D texture, Color color, Quad3 quad) { if (drawing) Four(texture, color, quad); return false; }
        static bool Line(Color color, Segment3 segment, float size)
        {
            if (drawing) Band(color, new Bezier3 { a = segment.a, b = Vector3.Lerp(segment.a, segment.b, 0.333f), c = Vector3.Lerp(segment.a, segment.b, 0.667f), d = segment.b }, size, 0f, 1f);
            return false;
        }
        static bool Area(Color color, Segment3 segment1, Segment3 segment2) { if (drawing) Four(null, Thin(color), new Quad3(segment1.a, segment1.b, segment2.b, segment2.a)); return false; }
    }
}
