using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Math;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>What a tool paints on the ground. The game does it with a step after each picture of the camera, and with its own shaders; here the
    /// same calls are drawn plainly.</summary>
    public class Overlays : MonoBehaviour
    {
        static readonly HashSet<string> logged = new HashSet<string>();
        static Material paint;
        static bool drawing;

        RenderManager.CameraInfo info;
        Camera eye;
        Vector3 grabbed;

        void Awake()
        {
            eye = GetComponent<Camera>();
            paint = new Material(Shader.Find("CSLHarness/Overlay") ?? Shader.Find("Sprites/Default"));
            foreach (var method in typeof(OverlayEffect).GetMethods(All | BindingFlags.DeclaredOnly))
            {
                var mine = MyDrawing(method);
                if (mine != null) Patcher.Before(method, typeof(Overlays), mine);
            }
            // asleep: it would look for the game's shaders
            Field(typeof(RenderManager), "m_overlay").SetValue(Singleton<RenderManager>.instance, Dormant<OverlayEffect>());
            info = new RenderManager.CameraInfo();
            Field(typeof(RenderManager), "m_cameraInfo").SetValue(Singleton<RenderManager>.instance, info);
        }

        /// <summary>The method below that draws instead of this one of the game. Some have two forms, told apart by one argument.</summary>
        static string MyDrawing(MethodInfo method)
        {
            var args = method.GetParameters();
            switch (method.Name)
            {
                case "DrawQuad": return args[1].ParameterType == typeof(Color) ? nameof(Quad) : nameof(Picture);
                case "DrawCircle": return nameof(Circle);
                case "DrawBezier": return nameof(Bezier);
                case "DrawSegment": return args[3].ParameterType == typeof(float) ? nameof(Line) : nameof(Area);
                default: return null;
            }
        }

        /// <summary>The wheel goes nearer and farther, the middle button drags the ground.</summary>
        void Update()
        {
            if (!Singleton<LoadingManager>.instance.m_loadingComplete || UIView.IsInsideUI()) return;
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            float height = transform.position.y - Samples.JunctionPosition.y;
            bool canMove = wheel > 0f ? height > 35f : height < 400f;
            if (wheel != 0f && canMove) transform.position += transform.forward * height * Mathf.Clamp(wheel, -0.3f, 0.3f);

            if (!FindGround(out var now)) return;
            if (Input.GetMouseButtonDown(2)) grabbed = now;
            else if (Input.GetMouseButton(2)) transform.position += grabbed - now;
        }

        /// <summary>The place on the ground under the mouse.</summary>
        bool FindGround(out Vector3 point)
        {
            var ray = eye.ScreenPointToRay(Input.mousePosition);
            bool hit = new Plane(Vector3.up, Samples.JunctionPosition).Raycast(ray, out var distance);
            point = ray.GetPoint(distance);
            return hit;
        }

        void OnPostRender()
        {
            if (Camera.current != eye || !Singleton<LoadingManager>.instance.m_loadingComplete) return;
            UpdateCameraInfo();
            var tools = ToolsModifierControl.toolController;
            var tool = tools == null ? null : tools.CurrentTool;
            if (tool == null || !tool.isActiveAndEnabled) return;
            drawing = true;
            try
            {
                tool.RenderOverlay(info);
            }
            catch (Exception e)
            {
                var name = tool.GetType().Name;
                if (logged.Add(e.GetType().Name + name)) Log("the overlay of " + name + " failed: " + e);
            }
            drawing = false;
        }

        void UpdateCameraInfo()
        {
            info.m_camera = eye;
            info.m_position = transform.position;
            info.m_rotation = transform.rotation;
            info.m_forward = transform.forward;
            info.m_right = transform.right;
            info.m_up = transform.up;
            info.m_near = eye.nearClipPlane;
            info.m_far = eye.farClipPlane;
            info.m_height = transform.position.y;
            info.m_layerMask = -1;
            info.m_bounds = info.m_nearBounds = new Bounds(transform.position, Vector3.one * 4000f);
        }

        // ---------------------------------------------------------------- instead of the game's drawing, by the names of its arguments

        static bool Bezier(Color color, Bezier3 bezier, float size, float cutStart, float cutEnd)
        {
            if (!drawing) return false;
            float length = Vector3.Distance(bezier.a, bezier.b) + Vector3.Distance(bezier.b, bezier.c) + Vector3.Distance(bezier.c, bezier.d);
            length = Mathf.Max(0.01f, length);
            float from = cutStart > 0f ? Mathf.Min(0.5f, cutStart / length) : 0f;
            float to = cutEnd > 0f ? 1f - Mathf.Min(0.5f, cutEnd / length) : 1f;
            bool wide = size > 4f;
            DrawBand(wide ? Thin(color) : color, bezier, size, from, to);
            if (wide) return false;
            if (cutStart <= 0f) DrawRing(color, bezier.a, size * 0.5f, 0f);
            if (cutEnd <= 0f) DrawRing(color, bezier.d, size * 0.5f, 0f);
            return false;
        }

        static bool Circle(Color color, Vector3 center, float size)
        {
            if (!drawing) return false;
            float radius = size * 0.5f;
            if (radius < 2f)
            {
                DrawRing(color, center, radius, 0f);
                return false;
            }
            DrawRing(Thin(color), center, radius, 0f);
            DrawRing(color, center, radius, radius - Mathf.Min(0.6f, radius * 0.1f));
            return false;
        }

        static bool Quad(Color color, Quad3 quad)
        {
            if (drawing) DrawQuad(null, color, quad);
            return false;
        }

        static bool Picture(Texture2D texture, Color color, Quad3 quad)
        {
            if (drawing) DrawQuad(texture, color, quad);
            return false;
        }

        static bool Line(Color color, Segment3 segment, float size)
        {
            if (!drawing) return false;
            var straight = new Bezier3
            {
                a = segment.a,
                b = Vector3.Lerp(segment.a, segment.b, 0.333f),
                c = Vector3.Lerp(segment.a, segment.b, 0.667f),
                d = segment.b,
            };
            DrawBand(color, straight, size, 0f, 1f);
            return false;
        }

        static bool Area(Color color, Segment3 segment1, Segment3 segment2)
        {
            if (drawing) DrawQuad(null, Thin(color), new Quad3(segment1.a, segment1.b, segment2.b, segment2.a));
            return false;
        }

        // ---------------------------------------------------------------- shapes

        static Color Thin(Color color)
        {
            color.a *= 0.35f;
            return color;
        }

        static void Begin(Texture picture, Color color, int mode)
        {
            paint.mainTexture = picture;
            paint.SetPass(0);
            GL.Begin(mode);
            GL.Color(color);
        }

        static void DrawBand(Color color, Bezier3 curve, float width, float from, float to)
        {
            const int steps = 24;
            Begin(null, color, GL.TRIANGLE_STRIP);
            for (int i = 0; i <= steps; i++)
            {
                float at = Mathf.Lerp(from, to, i / (float)steps);
                var point = curve.Position(at);
                var way = curve.Tangent(at);
                way.y = 0f;
                var side = new Vector3(way.z, 0f, -way.x).normalized * width * 0.5f;
                GL.Vertex(point - side);
                GL.Vertex(point + side);
            }
            GL.End();
        }

        /// <summary>A ring, or a full disc when the inner radius is 0.</summary>
        static void DrawRing(Color color, Vector3 center, float outer, float inner)
        {
            const int steps = 40;
            Begin(null, color, GL.TRIANGLE_STRIP);
            for (int i = 0; i <= steps; i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                GL.Vertex(center + way * inner);
                GL.Vertex(center + way * outer);
            }
            GL.End();
        }

        static void DrawQuad(Texture picture, Color color, Quad3 quad)
        {
            Begin(picture, color, GL.QUADS);
            GL.TexCoord2(0f, 0f);
            GL.Vertex(quad.a);
            GL.TexCoord2(0f, 1f);
            GL.Vertex(quad.b);
            GL.TexCoord2(1f, 1f);
            GL.Vertex(quad.c);
            GL.TexCoord2(1f, 0f);
            GL.Vertex(quad.d);
            GL.End();
        }
    }
}
