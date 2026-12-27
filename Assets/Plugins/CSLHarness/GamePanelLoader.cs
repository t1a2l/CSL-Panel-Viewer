#if CSL_PRESENT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Xml;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Makes one of the game's own panels again from the file that Setup wrote (GameUI/panels/Name.xml): every object, every
    /// component with its script, and every stored field. Like Unity does with a prefab, scripts start only when all is in place.
    /// </summary>
    public static class GamePanelLoader
    {
        private static readonly Dictionary<string, UITextureAtlas> atlases = new Dictionary<string, UITextureAtlas>();
        private static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        private static Dictionary<string, UnityEngine.Object> objects;
        private static List<KeyValuePair<Component, XmlElement>> filled;
        private static string folder;

        public static UIComponent Load(UIEnvironment env, string gameUiFolder, string name)
        {
            folder = gameUiFolder;
            bool settings = name.StartsWith("properties/"), template = settings || name.StartsWith("templates/");
            bool hidden = name.StartsWith("hidden/");
            if (hidden) name = name.Substring(7);
            string file = Path.Combine(folder, (template ? name : "panels/" + name) + ".xml");
            if (!File.Exists(file)) throw new FileNotFoundException("The game has no panel " + name + ", or Setup has not read it yet.", file);
            XmlDocument document = new XmlDocument();
            document.Load(file);

            objects = new Dictionary<string, UnityEngine.Object>();
            filled = new List<KeyValuePair<Component, XmlElement>>();
            GameObject root = Build(document.DocumentElement, env.View.transform, "0", true);
            foreach (KeyValuePair<Component, XmlElement> c in filled)
            {
                Fill(c.Key, c.Value);
                UITextureSprite picture = c.Key as UITextureSprite;
                if (picture != null) GivePicture(picture);
            }
            if (template)
            {
                // stays asleep, only its copies are used
                UITemplate mark = root.GetComponent<UITemplate>();
                if (mark != null) UnityEngine.Object.DestroyImmediate(mark);
                // templates inside this one: the game has moved them out, each has a file of its own
                foreach (UITemplate inner in root.GetComponentsInChildren<UITemplate>(true))
                    if (inner != null && inner.gameObject != root && File.Exists(Path.Combine(Path.GetDirectoryName(file), inner.name + ".xml"))) UnityEngine.Object.DestroyImmediate(inner.gameObject);
            }
            else if (!hidden) root.SetActive(true);
            return root.GetComponent<UIComponent>();
        }

        /// <summary>Photos and city views are drawn by the game while it runs, here they stay empty.</summary>
        private static void GivePicture(UITextureSprite sprite)
        {
            FieldInfo material = FindField(sprite.GetType(), "m_Material"), texture = FindField(sprite.GetType(), "m_Texture");
            if (empty == null) { empty = new Texture2D(1, 1, TextureFormat.ARGB32, false); empty.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.35f)); empty.Apply(); }
            if ((UnityEngine.Object)material.GetValue(sprite) == null) material.SetValue(sprite, new Material(UIEnvironment.Instance.DefaultAtlas.material) { mainTexture = empty });
            if ((UnityEngine.Object)texture.GetValue(sprite) == null) texture.SetValue(sprite, empty);
        }

        private static Texture2D empty;

        private static GameObject Build(XmlElement e, Transform parent, string id, bool isRoot)
        {
            GameObject go = new GameObject(e.GetAttribute("name"));
            if (isRoot || e.HasAttribute("off")) go.SetActive(false);
            go.layer = parent.gameObject.layer;
            go.transform.parent = parent;
            go.transform.localPosition = (Vector3)Parse(typeof(Vector3), e.GetAttribute("pos"));
            go.transform.localRotation = (Quaternion)Parse(typeof(Quaternion), e.GetAttribute("rot"));
            go.transform.localScale = (Vector3)Parse(typeof(Vector3), e.GetAttribute("scale"));
            objects[id] = go;
            objects[id + ":t"] = go.transform;

            int component = 0, child = 0;
            foreach (XmlNode node in e.ChildNodes)
            {
                XmlElement c = node as XmlElement;
                if (c == null) continue;
                if (c.Name == "Node") { Build(c, go.transform, id + "/" + child++, false); continue; }
                string key = id + ":" + component++;
                Type type = FindType(c.GetAttribute("type"));
                if (type == null) { HarnessLog.Add("Unknown component " + c.GetAttribute("type")); continue; }
                Component made = go.GetComponent(type) ?? go.AddComponent(type);
                if (made == null) continue;
                if (c.HasAttribute("off") && made is Behaviour) ((Behaviour)made).enabled = false;
                objects[key] = made;
                filled.Add(new KeyValuePair<Component, XmlElement>(made, c));
            }
            return go;
        }

        private static Type FindType(string name)
        {
            Type type;
            if (types.TryGetValue(name, out type)) return type;
            type = typeof(UIView).Assembly.GetType(name);
            if (type == null)
            {
                Assembly game = GameAssemblies.Resolve("Assembly-CSharp");
                if (game != null) type = game.GetType(name);
            }
            types[name] = type;
            return type;
        }

        private static FieldInfo FindField(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        private static void Fill(object target, XmlElement e)
        {
            foreach (XmlNode node in e.ChildNodes)
            {
                XmlElement f = node as XmlElement;
                if (f == null || f.Name != "F") continue;
                FieldInfo field = FindField(target.GetType(), f.GetAttribute("k"));
                if (field == null) continue;
                try { field.SetValue(target, Read(field.FieldType, f, field.GetValue(target))); }
                catch (Exception x) { HarnessLog.Add("Could not set " + target.GetType().Name + "." + field.Name + ": " + x.Message); }
            }
        }

        private static object Read(Type type, XmlElement e, object old)
        {
            if (e.HasAttribute("v")) return Parse(type, e.GetAttribute("v"));
            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                UnityEngine.Object found = null;
                if (e.HasAttribute("ref")) objects.TryGetValue(e.GetAttribute("ref"), out found);
                else if (e.HasAttribute("atlas")) found = Atlas(e.GetAttribute("atlas"));
                else if (e.HasAttribute("font")) found = UIEnvironment.Instance.GameFont(e.GetAttribute("font"));
                return type.IsInstanceOfType(found) ? found : null;
            }
            if (e.HasAttribute("n"))
            {
                Type item = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
                Array array = Array.CreateInstance(item, int.Parse(e.GetAttribute("n")));
                int i = 0;
                foreach (XmlNode node in e.ChildNodes) if (node is XmlElement) array.SetValue(Read(item, (XmlElement)node, null), i++);
                if (type.IsArray) return array;
                IList list = (IList)Activator.CreateInstance(type);
                foreach (object o in array) list.Add(o);
                return list;
            }
            if (type == typeof(AnimationCurve)) return new AnimationCurve(new Keyframe(0f, 100f), new Keyframe(100000f, 100f));   // the curve itself is not read
            if (!e.HasChildNodes) return old;
            object value = old ?? (type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(type) : System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type));
            Fill(value, e);
            return value;
        }

        private static float[] Numbers(string text)
        {
            return Array.ConvertAll(text.Split(','), delegate (string s) { return float.Parse(s, CultureInfo.InvariantCulture); });
        }

        private static object Parse(Type type, string text)
        {
            if (type == typeof(string)) return text;
            if (type.IsEnum) return Enum.Parse(type, text);
            if (type.IsPrimitive) return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            float[] n = Numbers(text);
            if (type == typeof(Vector2)) return new Vector2(n[0], n[1]);
            if (type == typeof(Vector3)) return new Vector3(n[0], n[1], n[2]);
            if (type == typeof(Vector4)) return new Vector4(n[0], n[1], n[2], n[3]);
            if (type == typeof(Quaternion)) return new Quaternion(n[0], n[1], n[2], n[3]);
            if (type == typeof(Color)) return new Color(n[0], n[1], n[2], n[3]);
            if (type == typeof(Color32)) return new Color32((byte)n[0], (byte)n[1], (byte)n[2], (byte)n[3]);
            if (type == typeof(Rect)) return new Rect(n[0], n[1], n[2], n[3]);
            if (type == typeof(RectOffset)) return new RectOffset((int)n[0], (int)n[1], (int)n[2], (int)n[3]);
            if (type == typeof(LayerMask)) return (LayerMask)(int)n[0];
            throw new NotSupportedException(type.Name);
        }

        /// <summary>One of the game's sprite sheets. The pictures are loaded when a panel asks for them.</summary>
        public static UITextureAtlas Atlas(string name)
        {
            UITextureAtlas atlas;
            if (atlases.TryGetValue(name, out atlas) && atlas != null) return atlas;
            string picture = Path.Combine(folder, name == "Ingame" ? "atlas0.png" : "atlases/" + name + ".png"), list = Path.Combine(folder, "atlases/" + name + ".txt");
            if (!File.Exists(picture) || !File.Exists(list)) return null;

            Texture2D texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(picture));
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            PatchSpritePictures();
            atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
            atlas.name = name;
            atlas.material = new Material(UIEnvironment.Instance.DefaultAtlas.material);
            atlas.material.mainTexture = texture;
            foreach (string line in File.ReadAllLines(list))
            {
                string[] parts = line.Split('\t');
                UITextureAtlas.SpriteInfo info = new UITextureAtlas.SpriteInfo { name = parts[0], region = (Rect)Parse(typeof(Rect), parts[1]), border = (RectOffset)Parse(typeof(RectOffset), parts[2]) };
                // The game asks this texture only for the size of the sprite.
                info.texture = new Texture2D(Mathf.Max(1, Mathf.RoundToInt(info.region.width * texture.width)), Mathf.Max(1, Mathf.RoundToInt(info.region.height * texture.height)), TextureFormat.Alpha8, false);
                pending[info.texture] = new KeyValuePair<Texture2D, Rect>(texture, info.region);
                atlas.sprites.Add(info);
            }
            atlases[name] = atlas;
            return atlas;
        }

        // The sprites of a game atlas start with an empty picture of the right size. A mod that builds its own atlas out of them (the way many do) asks for the real picture, which is cut out of the atlas then.
        static readonly Dictionary<Texture2D, KeyValuePair<Texture2D, Rect>> pending = new Dictionary<Texture2D, KeyValuePair<Texture2D, Rect>>();
        static bool patched;

        internal static void Register(Texture2D placeholder, Texture2D atlasPicture, Rect region)
        {
            PatchSpritePictures();
            pending[placeholder] = new KeyValuePair<Texture2D, Rect>(atlasPicture, region);
        }

        static void PatchSpritePictures()
        {
            if (patched) return;
            patched = true;
            MethodInfo getter = typeof(UITextureAtlas.SpriteInfo).GetProperty("texture").GetGetMethod();
            new HarmonyLib.Harmony("CSLHarness.SpritePictures").Patch(getter, postfix: new HarmonyLib.HarmonyMethod(typeof(GamePanelLoader).GetMethod("RealPicture", BindingFlags.Static | BindingFlags.NonPublic)));
        }

        static void RealPicture(UITextureAtlas.SpriteInfo __instance, ref Texture2D __result)
        {
            KeyValuePair<Texture2D, Rect> source;
            if (__result == null || !pending.TryGetValue(__result, out source)) return;
            pending.Remove(__result);
            Texture2D atlasPicture = source.Key;
            int x = Mathf.RoundToInt(source.Value.x * atlasPicture.width), y = Mathf.RoundToInt(source.Value.y * atlasPicture.height);
            int w = Mathf.Max(1, __result.width), h = Mathf.Max(1, __result.height);
            try
            {
                Texture2D real = new Texture2D(w, h, TextureFormat.RGBA32, false);
                real.SetPixels(atlasPicture.GetPixels(x, y, Mathf.Min(w, atlasPicture.width - x), Mathf.Min(h, atlasPicture.height - y)));
                real.Apply();
                __instance.texture = real;
                __result = real;
            }
            catch (Exception) { }
        }
    }
}
#endif
