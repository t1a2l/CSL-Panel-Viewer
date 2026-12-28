#if CSL_PRESENT
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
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
        private const string Hidden = "hidden/";

        private static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        /// <summary>
        /// The objects of the panel that is being made, by the names that links in the file use: "0/2" for an object, "0/2:1" for a script
        /// on it, "0/2:t" for its transform.
        /// </summary>
        private static Dictionary<string, UnityEngine.Object> objects;

        private static List<KeyValuePair<Component, XmlElement>> components;
        private static string folder;
        private static Texture2D emptyPicture;

        /// <param name="name">
        /// The name of a panel, "hidden/" and the name for one that stays closed, or "templates/" or "properties/" and the name for the small
        /// parts that panels copy and for the game's settings.
        /// </param>
        public static UIComponent Load(UIEnvironment env, string gameUiFolder, string name)
        {
            folder = gameUiFolder;
            bool isTemplate = name.StartsWith("properties/") || name.StartsWith("templates/");
            bool isHidden = name.StartsWith(Hidden);
            if (isHidden) name = name.Substring(Hidden.Length);
            string file = Path.Combine(folder, (isTemplate ? name : "panels/" + name) + ".xml");
            if (!File.Exists(file)) throw new FileNotFoundException("The game has no panel " + name + ", or Setup has not read it yet.", file);
            XmlDocument document = new XmlDocument();
            document.Load(file);

            objects = new Dictionary<string, UnityEngine.Object>();
            components = new List<KeyValuePair<Component, XmlElement>>();
            GameObject root = Build(document.DocumentElement, env.View.transform, "0", true);
            foreach (KeyValuePair<Component, XmlElement> component in components)
            {
                SetFields(component.Key, component.Value);
                UITextureSprite picture = component.Key as UITextureSprite;
                if (picture != null) GivePicture(picture);
            }

            if (isTemplate) RemoveTemplateMarks(root, Path.GetDirectoryName(file));     // stays asleep, only its copies are used
            else if (!isHidden) root.SetActive(true);
            return root.GetComponent<UIComponent>();
        }

        /// <summary>One of the game's sprite sheets, or null when it has none with this name.</summary>
        public static UITextureAtlas Atlas(string name)
        {
            return GameAtlases.Get(folder, name);
        }

        private static void RemoveTemplateMarks(GameObject root, string templateFolder)
        {
            UITemplate mark = root.GetComponent<UITemplate>();
            if (mark != null) UnityEngine.Object.DestroyImmediate(mark);

            // Templates inside this one: the game has moved them out, each has a file of its own.
            foreach (UITemplate inner in root.GetComponentsInChildren<UITemplate>(true))
            {
                if (inner == null || inner.gameObject == root) continue;
                bool hasOwnFile = File.Exists(Path.Combine(templateFolder, inner.name + ".xml"));
                if (hasOwnFile) UnityEngine.Object.DestroyImmediate(inner.gameObject);
            }
        }

        /// <summary>Photos and city views are drawn by the game while it runs, here they stay empty.</summary>
        private static void GivePicture(UITextureSprite sprite)
        {
            if (emptyPicture == null)
            {
                emptyPicture = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                emptyPicture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.35f));
                emptyPicture.Apply();
            }

            FieldInfo material = Members.Field(sprite.GetType(), "m_Material");
            if ((UnityEngine.Object)material.GetValue(sprite) == null)
            {
                Material standard = UIEnvironment.Instance.DefaultAtlas.material;
                material.SetValue(sprite, new Material(standard) { mainTexture = emptyPicture });
            }
            FieldInfo texture = Members.Field(sprite.GetType(), "m_Texture");
            if ((UnityEngine.Object)texture.GetValue(sprite) == null) texture.SetValue(sprite, emptyPicture);
        }

        // ------------------------------------------------------------------ objects

        private static GameObject Build(XmlElement node, Transform parent, string id, bool isRoot)
        {
            GameObject made = new GameObject(node.GetAttribute("name"));
            if (isRoot || node.HasAttribute("off")) made.SetActive(false);
            made.layer = parent.gameObject.layer;
            made.transform.parent = parent;
            made.transform.localPosition = ValueParser.Vector3(node.GetAttribute("pos"));
            made.transform.localRotation = ValueParser.Quaternion(node.GetAttribute("rot"));
            made.transform.localScale = ValueParser.Vector3(node.GetAttribute("scale"));
            objects[id] = made;
            objects[id + ":t"] = made.transform;

            int component = 0, child = 0;
            foreach (XmlElement part in node.SelectNodes("*"))
            {
                if (part.Name == "Node") Build(part, made.transform, id + "/" + child++, false);
                else AddComponent(part, made, id + ":" + component++);
            }
            return made;
        }

        private static void AddComponent(XmlElement element, GameObject owner, string id)
        {
            string typeName = element.GetAttribute("type");
            Type type = FindType(typeName);
            if (type == null)
            {
                HarnessLog.Add("Unknown component " + typeName);
                return;
            }

            Component made = owner.GetComponent(type) ?? owner.AddComponent(type);
            if (made == null) return;
            Behaviour behaviour = made as Behaviour;
            if (behaviour != null && element.HasAttribute("off")) behaviour.enabled = false;
            objects[id] = made;
            components.Add(new KeyValuePair<Component, XmlElement>(made, element));
        }

        private static Type FindType(string name)
        {
            Type type;
            if (!types.TryGetValue(name, out type))
            {
                type = typeof(UIView).Assembly.GetType(name) ?? GameAssemblies.FindType(name);
                types[name] = type;
            }
            return type;
        }

        // ------------------------------------------------------------------ fields

        private static void SetFields(object target, XmlElement element)
        {
            foreach (XmlElement stored in element.SelectNodes("F"))
            {
                FieldInfo field = Members.Field(target.GetType(), stored.GetAttribute("k"));
                if (field == null) continue;
                try
                {
                    field.SetValue(target, Read(field.FieldType, stored, field.GetValue(target)));
                }
                catch (Exception e)
                {
                    HarnessLog.Add("Could not set " + target.GetType().Name + "." + field.Name + ": " + e.Message);
                }
            }
        }

        /// <param name="old">What the field has now. It is kept when nothing is stored, and filled when it is an object with fields.</param>
        private static object Read(Type type, XmlElement element, object old)
        {
            if (element.HasAttribute("v")) return ValueParser.Parse(type, element.GetAttribute("v"));
            if (typeof(UnityEngine.Object).IsAssignableFrom(type)) return ReadLink(type, element);
            if (element.HasAttribute("n")) return ReadList(type, element);

            // The curve itself is not in the file.
            if (type == typeof(AnimationCurve)) return new AnimationCurve(new Keyframe(0f, 100f), new Keyframe(100000f, 100f));

            if (!element.HasChildNodes) return old;
            object value = old ?? Create(type);
            SetFields(value, element);
            return value;
        }

        private static object Create(Type type)
        {
            bool canBeCreated = type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null;
            return canBeCreated ? Activator.CreateInstance(type) : FormatterServices.GetUninitializedObject(type);
        }

        private static UnityEngine.Object ReadLink(Type type, XmlElement element)
        {
            UnityEngine.Object found = null;
            if (element.HasAttribute("ref")) objects.TryGetValue(element.GetAttribute("ref"), out found);
            else if (element.HasAttribute("atlas")) found = Atlas(element.GetAttribute("atlas"));
            else if (element.HasAttribute("font")) found = UIEnvironment.Instance.GameFont(element.GetAttribute("font"));
            return type.IsInstanceOfType(found) ? found : null;
        }

        private static object ReadList(Type type, XmlElement element)
        {
            Type itemType = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
            Array items = Array.CreateInstance(itemType, int.Parse(element.GetAttribute("n")));
            int i = 0;
            foreach (XmlElement item in element.SelectNodes("*")) items.SetValue(Read(itemType, item, null), i++);
            if (type.IsArray) return items;

            IList list = (IList)Activator.CreateInstance(type);
            foreach (object item in items) list.Add(item);
            return list;
        }
    }
}
#endif
