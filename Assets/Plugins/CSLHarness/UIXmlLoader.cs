#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Makes a panel from ui.xml, the copies of the game's panels that mods change: only the UI components with their public properties,
    /// without the game's own scripts. Places and sizes are taken as they were stored, so nothing may arrange itself while it is made.
    /// </summary>
    public static class UIXmlLoader
    {
        private const string RootName = "FactoryUiExport";

        /// <summary>UI pixels to a transform unit in the game, whose UI is 1080 pixels high and 2 units.</summary>
        private const float GamePixelsPerUnit = 540f;

        /// <summary>Properties that make a control arrange itself. Restored last, in this order, and only for a panel that code will drive.</summary>
        private static readonly string[] automaticLayout =
        {
            "anchor", "autoSize", "autoHeight", "autoFitChildrenHorizontally", "autoFitChildrenVertically", "autoLayout"
        };

        private static readonly Vector3 position = new Vector3(100f, 140f, 0f);

        private struct Made
        {
            public UIComponent Component;
            public XmlElement Xml;
        }

        private static readonly List<Made> made = new List<Made>();
        private static Dictionary<string, UITextureAtlas> atlases;

        /// <summary>Loads the panel that -cslRole names, as a picture that does not move.</summary>
        public static UIComponent Load(UIEnvironment env, string xmlPath)
        {
            return Load(env, xmlPath, CommandLine.Text("-cslRole") ?? "FactoryPanel", false);
        }

        /// <param name="live">Also restore auto layout, auto size and anchors, so that code driving the panel can re-arrange it.</param>
        public static UIComponent Load(UIEnvironment env, string xmlPath, string role, bool live)
        {
            XmlDocument document = new XmlDocument();
            document.Load(xmlPath);
            XmlElement node = FindPanel(document.DocumentElement, role, xmlPath);
            atlases = LoadAtlases(document.DocumentElement, Path.GetDirectoryName(xmlPath));

            made.Clear();
            UIComponent panel = BuildNode(env, env.View.transform, node);
            if (panel == null) throw new InvalidOperationException("The root of " + role + " has no supported UIComponent.");
            panel.gameObject.SetActive(true);
            panel.relativePosition = position;
            Debug.Log("[UI XML] Imported " + role + ": " + panel.name + " size=" + panel.size + " components=" + made.Count);

            RestoreOrder();
            RestoreLinks();
            if (live) RestoreAutomaticLayout();
            made.Clear();
            return panel;
        }

        private static XmlElement FindPanel(XmlElement root, string role, string xmlPath)
        {
            if (root.Name != RootName)
                throw new InvalidOperationException("Expected root element <" + RootName + "> in " + xmlPath + ", but found " + root.Name);
            foreach (XmlElement hierarchy in root.SelectNodes("Hierarchy"))
            {
                if (hierarchy.GetAttribute("role") != role) continue;
                XmlNode node = hierarchy.SelectSingleNode("Node");
                if (node == null) throw new InvalidOperationException("The hierarchy " + role + " has no root Node.");
                return (XmlElement)node;
            }
            throw new InvalidOperationException("There is no hierarchy " + role + " in " + xmlPath);
        }

        // ------------------------------------------------------------------ sprites

        private static Dictionary<string, UITextureAtlas> LoadAtlases(XmlElement root, string folder)
        {
            Dictionary<string, UITextureAtlas> loaded = new Dictionary<string, UITextureAtlas>();
            foreach (XmlElement element in root.SelectNodes("Atlases/Atlas"))
            {
                string id = element.GetAttribute("id");
                string picture = element.GetAttribute("texture");
                if (id.Length == 0 || picture.Length == 0) continue;
                UITextureAtlas atlas = LoadAtlas(element, Path.Combine(folder, picture));
                if (atlas != null) loaded[id] = atlas;
            }
            return loaded;
        }

        private static UITextureAtlas LoadAtlas(XmlElement element, string picture)
        {
            if (!File.Exists(picture))
            {
                Debug.LogWarning("[UI XML] Atlas texture missing: " + picture);
                return null;
            }

            Texture2D texture = new Texture2D(2, 2);
            if (!texture.LoadImage(File.ReadAllBytes(picture)))
            {
                Debug.LogWarning("[UI XML] Could not decode atlas texture: " + picture);
                return null;
            }

            UITextureAtlas atlas = GameAtlases.Create(element.GetAttribute("name"), texture);
            foreach (XmlElement sprite in element.SelectNodes("Sprite"))
            {
                string border = sprite.GetAttribute("border");
                RectOffset offset = border.Length > 0 ? ValueParser.RectOffset(border) : new RectOffset();
                GameAtlases.AddSprite(atlas, texture, sprite.GetAttribute("name"), ValueParser.Rect(sprite.GetAttribute("region")), offset);
            }
            Debug.Log("[UI XML] Loaded atlas " + picture + " size=" + texture.width + "x" + texture.height + " sprites=" + atlas.sprites.Count);
            return atlas;
        }

        // ------------------------------------------------------------------ objects

        /// <summary>Makes an object with its children. Returns its first UI component, or null when it has none.</summary>
        private static UIComponent BuildNode(UIEnvironment env, Transform parent, XmlElement node)
        {
            string name = node.GetAttribute("name");
            UIComponent first = null;
            foreach (XmlElement element in node.SelectNodes("UIComponent"))
            {
                Type type = FindComponentType(element.GetAttribute("type"));
                if (type == null)
                {
                    Debug.LogWarning("[UI XML] Unsupported UIComponent: " + element.GetAttribute("type"));
                    continue;
                }

                UIComponent component = first == null
                    ? AddObject(env, parent, name, type)
                    : first.gameObject.AddComponent(type) as UIComponent;
                if (component == null) continue;
                if (first == null) first = component;
                SetUp(env, component, element);
            }

            GameObject owner = first != null ? first.gameObject : AddEmptyObject(parent, name);
            foreach (XmlElement child in node.SelectNodes("Node")) BuildNode(env, owner.transform, child);
            Place(env, owner.transform, node);
            owner.SetActive(!string.Equals(node.GetAttribute("active"), "False", StringComparison.OrdinalIgnoreCase));
            return first;
        }

        private static UIComponent AddObject(UIEnvironment env, Transform parent, string name, Type type)
        {
            UIComponent parentComponent = parent.GetComponent<UIComponent>();
            UIComponent component;
            if (parentComponent != null) component = parentComponent.AddUIComponent(type);
            else if (parent == env.View.transform) component = env.View.AddUIComponent(type);
            else component = AddEmptyObject(parent, name).AddComponent(type) as UIComponent;

            if (component == null) throw new InvalidOperationException("Could not create " + type.FullName);
            component.gameObject.name = name;
            return component;
        }

        private static GameObject AddEmptyObject(Transform parent, string name)
        {
            GameObject empty = new GameObject(name);
            empty.transform.SetParent(parent, false);
            return empty;
        }

        private static void Place(UIEnvironment env, Transform transform, XmlElement node)
        {
            string stored = node.GetAttribute("position");
            if (stored.Length > 0)
            {
                Vector3 inGame = ValueParser.Vector3(stored);
                float scale = env.View.PixelsToUnits() * GamePixelsPerUnit;
                transform.localPosition = new Vector3(inGame.x * scale, inGame.y * scale, inGame.z);
            }
            string rotation = node.GetAttribute("rotation");
            if (rotation.Length > 0) transform.localRotation = ValueParser.Quaternion(rotation);
            string size = node.GetAttribute("scale");
            if (size.Length > 0) transform.localScale = ValueParser.Vector3(size);
        }

        private static Type FindComponentType(string name)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(name);
                if (type != null && typeof(UIComponent).IsAssignableFrom(type) && !type.IsAbstract) return type;
            }
            return null;
        }

        // ------------------------------------------------------------------ properties

        private static void SetUp(UIEnvironment env, UIComponent component, XmlElement element)
        {
            made.Add(new Made { Component = component, Xml = element });
            SetProperty(component, "font", env.DefaultFont);
            UITextureAtlas atlas;
            if (atlases.TryGetValue(element.GetAttribute("atlas"), out atlas)) SetProperty(component, "atlas", atlas);

            component.anchor = UIAnchorStyle.None;
            SetProperty(component, "autoSize", false);
            SetProperty(component, "autoHeight", false);
            foreach (XmlElement property in element.SelectNodes("Property")) Restore(component, property.GetAttribute("name"), property.InnerText);

            // Again at the end: other properties can change it.
            string size = StoredValue(element, "size");
            if (size != null) component.size = ValueParser.Vector2(size);
        }

        private static void Restore(UIComponent component, string name, string text)
        {
            if (name.Length == 0 || name == "zOrder" || name == "relativePosition") return;
            if (Array.IndexOf(automaticLayout, name) >= 0)
            {
                if (name != "anchor") SetProperty(component, name, false);
                return;
            }

            UIMultiStateButton multiState = component as UIMultiStateButton;
            if (multiState != null && SetStateSprite(multiState, name, text)) return;

            PropertyInfo property = component.GetType().GetProperty(name);
            if (property == null || !property.CanWrite || !ValueParser.CanParse(property.PropertyType)) return;
            try
            {
                UITextField textField = component as UITextField;
                if (textField != null && name == "text") SetText(textField, text);
                else property.SetValue(component, ValueParser.Parse(property.PropertyType, text), null);
            }
            catch (Exception e)
            {
                Exception cause = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Debug.LogWarning("[UI XML] Could not apply " + component.GetType().Name + "." + name + " on '" + component.name + "'\n" + cause);
            }
        }

        /// <summary>Does nothing when the component has no such property, or one of another type.</summary>
        private static void SetProperty(UIComponent component, string name, object value)
        {
            PropertyInfo property = component.GetType().GetProperty(name);
            if (property != null && property.CanWrite && property.PropertyType.IsInstanceOfType(value)) property.SetValue(component, value, null);
        }

        private static string StoredValue(XmlElement element, string property)
        {
            XmlNode stored = element.SelectSingleNode("Property[@name='" + property + "']");
            return stored == null ? null : stored.InnerText;
        }

        /// <summary>The property would tell the mod that the user has typed.</summary>
        private static void SetText(UITextField field, string text)
        {
            Members.Field(field.GetType(), "m_Text").SetValue(field, text);
            field.Invalidate();
        }

        /// <summary>
        /// normalBgSprite and friends are read-only on UIMultiStateButton: they show the sprite set of the
        /// active state. The export holds that one state, so restore it as state 0.
        /// </summary>
        private static bool SetStateSprite(UIMultiStateButton button, string property, string sprite)
        {
            const string background = "BgSprite", foreground = "FgSprite";
            bool isBackground = property.EndsWith(background, StringComparison.Ordinal);
            if (!isBackground && !property.EndsWith(foreground, StringComparison.Ordinal)) return false;

            // Unset when the button is created from code, and the button fails to draw without it.
            if (button.spritePadding == null) button.spritePadding = new RectOffset();
            if (button.backgroundSprites.Count == 0) button.backgroundSprites.AddState();
            if (button.foregroundSprites.Count == 0) button.foregroundSprites.AddState();

            UIMultiStateButton.SpriteSet sprites = isBackground ? button.backgroundSprites[0] : button.foregroundSprites[0];
            switch (property.Substring(0, property.Length - background.Length))
            {
                case "normal": sprites.normal = sprite; break;
                case "hovered": sprites.hovered = sprite; break;
                case "pressed": sprites.pressed = sprite; break;
                case "focused": sprites.focused = sprite; break;
                case "disabled": sprites.disabled = sprite; break;
            }
            button.Invalidate();
            return true;
        }

        // ------------------------------------------------------------------ when all components are there

        /// <summary>From the back to the front, because setting one moves the others.</summary>
        private static void RestoreOrder()
        {
            List<KeyValuePair<int, UIComponent>> order = new List<KeyValuePair<int, UIComponent>>();
            foreach (Made entry in made)
            {
                string stored = StoredValue(entry.Xml, "zOrder");
                if (stored != null) order.Add(new KeyValuePair<int, UIComponent>(int.Parse(stored), entry.Component));
            }
            order.Sort(delegate (KeyValuePair<int, UIComponent> a, KeyValuePair<int, UIComponent> b) { return a.Key.CompareTo(b.Key); });
            foreach (KeyValuePair<int, UIComponent> entry in order) entry.Value.zOrder = entry.Key;
        }

        /// <summary>Links such as a slider's thumb or a check box's tick, then the fill sprite the exporter leaves out.</summary>
        private static void RestoreLinks()
        {
            Dictionary<string, UIComponent> byId = new Dictionary<string, UIComponent>();
            foreach (Made entry in made) byId[entry.Xml.GetAttribute("id")] = entry.Component;

            foreach (Made entry in made)
            {
                foreach (XmlElement link in entry.Xml.SelectNodes("Reference"))
                {
                    UIComponent target;
                    if (byId.TryGetValue(link.GetAttribute("target"), out target)) SetProperty(entry.Component, link.GetAttribute("name"), target);
                }
                UIProgressBar bar = entry.Component as UIProgressBar;
                if (bar != null && bar.atlas != null && string.IsNullOrEmpty(bar.progressSprite)) FindProgressSprite(bar);
            }
        }

        private static void FindProgressSprite(UIProgressBar bar)
        {
            foreach (string suffix in new string[] { "FillGrey", "Fill" })
            {
                if (bar.atlas[bar.backgroundSprite + suffix] == null) continue;
                bar.progressSprite = bar.backgroundSprite + suffix;
                return;
            }
        }

        private static void RestoreAutomaticLayout()
        {
            Dictionary<UIComponent, Vector3> places = new Dictionary<UIComponent, Vector3>();
            foreach (Made entry in made) places[entry.Component] = entry.Component.relativePosition;

            foreach (string name in automaticLayout)
            {
                foreach (Made entry in made)
                {
                    string stored = StoredValue(entry.Xml, name);
                    PropertyInfo property = stored == null ? null : entry.Component.GetType().GetProperty(name);
                    if (property == null || !property.CanWrite) continue;
                    property.SetValue(entry.Component, ValueParser.Parse(property.PropertyType, stored), null);
                }
            }

            // Turning on an anchor can move a control whose parent has not been laid out yet. Moving one back can move its children.
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (Made entry in made)
                {
                    Vector3 place = places[entry.Component];
                    bool hasMoved = (entry.Component.relativePosition - place).sqrMagnitude > 1f;
                    if (hasMoved) entry.Component.relativePosition = place;
                }
            }
        }
    }
}
#endif
