#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Xml;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    public static class UIXmlLoader
    {
        private sealed class PendingZOrder
        {
            public UIComponent Component;
            public int Value;
        }

        private static readonly List<PendingZOrder> pendingZOrders = new List<PendingZOrder>();

        private static Dictionary<string, UITextureAtlas> m_Atlases;

        public static UIComponent Load(UIEnvironment env, string xmlPath)
        {
            return Load(env, xmlPath, HarnessBatch.Arg("-cslRole") ?? "FactoryPanel", false);
        }

        private static readonly List<KeyValuePair<UIComponent, XmlElement>> liveLayout = new List<KeyValuePair<UIComponent, XmlElement>>();

        /// <param name="live">Also restore auto layout, auto size and anchors, so that code driving the panel can re-arrange it.</param>
        public static UIComponent Load(UIEnvironment env, string xmlPath, string role, bool live)
        {
            liveLayout.Clear();
            XmlDocument document = new XmlDocument();
            document.Load(xmlPath);
            pendingZOrders.Clear();

            XmlElement root = document.DocumentElement;

            if (root == null || root.Name != "FactoryUiExport")
            {
                throw new InvalidOperationException("Expected root element <FactoryUiExport> in " + xmlPath + ", but found " + (root != null ? root.Name : "null"));
            }

            string exportFolder = Path.GetDirectoryName(xmlPath);

            m_Atlases = LoadAtlases(document, exportFolder);

            XmlElement factoryHierarchy = FindHierarchy(root, role);

            if (factoryHierarchy == null)
            {
                throw new InvalidOperationException("FactoryPanel hierarchy was not found in " + xmlPath);
            }

            XmlElement factoryNode = factoryHierarchy.SelectSingleNode("Node") as XmlElement;

            if (factoryNode == null)
            {
                throw new InvalidOperationException("FactoryPanel hierarchy has no root Node.");
            }

            UIComponent rootPanel = BuildNode(env, env.View.transform, factoryNode);

            if (rootPanel == null)
            {
                throw new InvalidOperationException("FactoryPanel root has no supported UIComponent.");
            }

            rootPanel.gameObject.SetActive(true);

            // Change only the imported root's placement.
            rootPanel.relativePosition = new Vector3(100f, 140f, 0f);

            Debug.Log(
                "[UI XML] Imported root: " + rootPanel.name +
                " size=" + rootPanel.size +
                " components=" +
                rootPanel.GetComponentsInChildren<UIComponent>(true).Length);

            LogPixelConversion(rootPanel);
            LogImportedLabelColors(rootPanel);
            ImportedUIDiagnostics.Run(rootPanel);
            ApplyPendingZOrders();
            LogTextLayout(rootPanel);

            ApplyReferences();

            if (live)
            {
                Dictionary<UIComponent, Vector3> placed = new Dictionary<UIComponent, Vector3>();
                foreach (KeyValuePair<UIComponent, XmlElement> entry in liveLayout) placed[entry.Key] = entry.Key.relativePosition;

                foreach (string name in new string[] { "anchor", "autoSize", "autoHeight", "autoFitChildrenHorizontally", "autoFitChildrenVertically", "autoLayout" })
                {
                    foreach (KeyValuePair<UIComponent, XmlElement> entry in liveLayout)
                    {
                        XmlElement e = entry.Value.SelectSingleNode("Property[@name='" + name + "']") as XmlElement;
                        PropertyInfo p = e == null ? null : entry.Key.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                        if (p != null && p.CanWrite) p.SetValue(entry.Key, ParseValue(p.PropertyType, e.InnerText), null);
                    }
                }

                // Turning on an anchor can move a control whose parent has not been laid out yet.
                for (int pass = 0; pass < 3; pass++)
                foreach (KeyValuePair<UIComponent, XmlElement> entry in liveLayout)
                    if ((entry.Key.relativePosition - placed[entry.Key]).sqrMagnitude > 1f) entry.Key.relativePosition = placed[entry.Key];
            }

            liveLayout.Clear();

            return rootPanel;
        }

        /// <summary>Links such as a slider's thumb or a check box's tick, then the fill sprite the exporter leaves out.</summary>
        private static void ApplyReferences()
        {
            Dictionary<string, UIComponent> byId = new Dictionary<string, UIComponent>();
            foreach (KeyValuePair<UIComponent, XmlElement> entry in liveLayout) byId[entry.Value.GetAttribute("id")] = entry.Key;

            foreach (KeyValuePair<UIComponent, XmlElement> entry in liveLayout)
            {
                foreach (XmlNode node in entry.Value.SelectNodes("Reference"))
                {
                    XmlElement reference = (XmlElement)node;
                    PropertyInfo p = entry.Key.GetType().GetProperty(reference.GetAttribute("name"), BindingFlags.Instance | BindingFlags.Public);
                    UIComponent target;
                    if (p != null && p.CanWrite && byId.TryGetValue(reference.GetAttribute("target"), out target) && p.PropertyType.IsInstanceOfType(target)) p.SetValue(entry.Key, target, null);
                }

                UIProgressBar bar = entry.Key as UIProgressBar;
                if (bar != null && string.IsNullOrEmpty(bar.progressSprite) && bar.atlas != null)
                {
                    foreach (string suffix in new string[] { "FillGrey", "Fill" })
                    {
                        if (bar.atlas[bar.backgroundSprite + suffix] == null) continue;
                        bar.progressSprite = bar.backgroundSprite + suffix;
                        break;
                    }
                }
            }
        }

        private static XmlElement FindHierarchy(XmlElement root, string role)
        {
            foreach (XmlNode node in root.SelectNodes("Hierarchy"))
            {
                XmlElement element = node as XmlElement;

                if (element != null && element.GetAttribute("role") == role)
                {
                    return element;
                }
            }

            return null;
        }

        private static Dictionary<string, UITextureAtlas> LoadAtlases(XmlDocument document, string exportFolder)
        {
            Dictionary<string, UITextureAtlas> atlases = new Dictionary<string, UITextureAtlas>();

            foreach (XmlNode atlasNode in document.SelectNodes("/FactoryUiExport/Atlases/Atlas"))
            {
                XmlElement atlasElement = atlasNode as XmlElement;

                if (atlasElement == null)
                {
                    continue;
                }

                string atlasId = atlasElement.GetAttribute("id");
                string textureName = atlasElement.GetAttribute("texture");

                if (string.IsNullOrEmpty(atlasId) || string.IsNullOrEmpty(textureName))
                {
                    continue;
                }

                string texturePath = Path.Combine(exportFolder, textureName);

                if (!File.Exists(texturePath))
                {
                    Debug.LogWarning("[UI XML] Atlas texture missing: " + texturePath);
                    continue;
                }

                Texture2D texture = new Texture2D(2, 2);

                if (!texture.LoadImage(File.ReadAllBytes(texturePath)))
                {
                    Debug.LogWarning("[UI XML] Could not decode atlas texture: " + texturePath);
                    continue;
                }

                UITextureAtlas atlas = ScriptableObject.CreateInstance<UITextureAtlas>();

                atlas.name = atlasElement.GetAttribute("name");

                UIEnvironment env = UIEnvironment.Instance;

                if (env == null || env.DefaultAtlas == null || env.DefaultAtlas.material == null)
                {
                    throw new InvalidOperationException("The harness default atlas material is not ready.");
                }

                atlas.material = new Material(env.DefaultAtlas.material);
                atlas.material.mainTexture = texture;

                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;

                foreach (XmlNode spriteNode in atlasElement.SelectNodes("Sprite"))
                {
                    XmlElement spriteElement = spriteNode as XmlElement;

                    if (spriteElement == null)
                    {
                        continue;
                    }

                    UITextureAtlas.SpriteInfo info = new UITextureAtlas.SpriteInfo
                    {
                        name = spriteElement.GetAttribute("name"),
                        texture = texture,
                        region = ParseRect(spriteElement.GetAttribute("region"))
                    };

                    string border = spriteElement.GetAttribute("border");

                    if (!string.IsNullOrEmpty(border))
                    {
                        info.border = ParseRectOffset(border);
                    }

                    // The game asks this texture only for the size of the sprite.
                    info.texture = new Texture2D(Mathf.Max(1, Mathf.RoundToInt(info.region.width * texture.width)), Mathf.Max(1, Mathf.RoundToInt(info.region.height * texture.height)), TextureFormat.Alpha8, false);
                    GamePanelLoader.Register(info.texture, texture, info.region);
                    atlas.sprites.Add(info);
                }

                atlases[atlasId] = atlas;

                Debug.Log(
                    "[UI XML] Loaded atlas " + atlasId +
                    " from " + texturePath +
                    " size=" + texture.width + "x" + texture.height +
                    " sprites=" + atlas.sprites.Count +
                    " shader=" + atlas.material.shader.name);
            }

            return atlases;
        }

        private static UIComponent BuildNode(UIEnvironment env, Transform parent, XmlElement nodeElement)
        {
            GameObject go = null;
            UIComponent primary = null;

            foreach (XmlNode node in nodeElement.SelectNodes("UIComponent"))
            {
                XmlElement componentElement = node as XmlElement;

                if (componentElement == null)
                {
                    continue;
                }

                string typeName = componentElement.GetAttribute("type");
                Type type = FindUIComponentType(typeName);

                if (type == null || type.IsAbstract)
                {
                    Debug.LogWarning("[UI XML] Unsupported UIComponent: " + typeName);
                    continue;
                }

                UIComponent component;

                if (go == null)
                {
                    UIComponent parentComponent = parent.GetComponent<UIComponent>();

                    if (parentComponent != null)
                    {
                        component = parentComponent.AddUIComponent(type);
                    }
                    else if (parent == env.View.transform)
                    {
                        component = env.View.AddUIComponent(type);
                    }
                    else
                    {
                        go = new GameObject(nodeElement.GetAttribute("name"));
                        go.transform.SetParent(parent, false);
                        component = go.AddComponent(type) as UIComponent;
                    }

                    if (component == null)
                    {
                        throw new InvalidOperationException("Could not create " + typeName);
                    }

                    go = component.gameObject;
                    primary = component;
                    go.name = nodeElement.GetAttribute("name");
                }
                else
                {
                    component = go.AddComponent(type) as UIComponent;

                    if (component == null)
                    {
                        continue;
                    }
                }

                // Keep your existing font assignment here.
                PropertyInfo fontProperty = type.GetProperty("font", BindingFlags.Instance | BindingFlags.Public);

                if (fontProperty != null && fontProperty.CanWrite && env.DefaultFont != null && fontProperty.PropertyType.IsInstanceOfType(env.DefaultFont))
                {
                    fontProperty.SetValue(component, env.DefaultFont, null);
                }

                // Keep your atlas assignment.
                string atlasId = componentElement.GetAttribute("atlas");
                UITextureAtlas atlas;

                if (!string.IsNullOrEmpty(atlasId) && m_Atlases.TryGetValue(atlasId, out atlas))
                {
                    SetAtlas(component, atlas);
                }

                liveLayout.Add(new KeyValuePair<UIComponent, XmlElement>(component, componentElement));
                component.anchor = UIAnchorStyle.None;

                SetBooleanProperty(component, "autoSize", false);
                SetBooleanProperty(component, "autoHeight", false);

                foreach (XmlNode propertyNode in componentElement.SelectNodes("Property"))
                {
                    XmlElement property = propertyNode as XmlElement;
                    if (property == null)
                    { 
                        continue; 
                    }

                    string propertyName = property.GetAttribute("name");
                    string propertyValue = property.InnerText;

                    if (propertyName == "zOrder")
                    {
                        int zOrder;

                        if (int.TryParse(propertyValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out zOrder))
                        {
                            pendingZOrders.Add(new PendingZOrder
                            {
                                Component = component,
                                Value = zOrder
                            });
                        }
                        else
                        {
                            Debug.LogWarning("[UI XML] Invalid zOrder for " + component.name + ": " + propertyValue);
                        }

                        continue;
                    }

                    ApplyProperty(component, propertyName, propertyValue);
                }

                XmlElement sizeProperty = componentElement.SelectSingleNode("Property[@name='size']") as XmlElement;

                if (sizeProperty != null)
                {
                    component.size = ParseVector2(sizeProperty.InnerText);
                }
            }

            // Preserve nodes that contain no UIComponent.
            if (go == null)
            {
                go = new GameObject(nodeElement.GetAttribute("name"));
                go.transform.SetParent(parent, false);
            }

            foreach (XmlNode childNode in nodeElement.SelectNodes("Node"))
            {
                XmlElement child = childNode as XmlElement;

                if (child != null)
                {
                    BuildNode(env, go.transform, child);
                }
            }

            string position = nodeElement.GetAttribute("position");
            string rotation = nodeElement.GetAttribute("rotation");
            string scale = nodeElement.GetAttribute("scale");

            // The export uses the game scale: 1/540 transform units per UI pixel (1080-high canvas).
            float positionMultiplier = env.View.PixelsToUnits() * 540f;

            if (!string.IsNullOrEmpty(position))
            {
                Vector3 importedPosition = ParseVector3(position);

                go.transform.localPosition = new Vector3(
                    importedPosition.x * positionMultiplier,
                    importedPosition.y * positionMultiplier,
                    importedPosition.z);
            }

            if (!string.IsNullOrEmpty(rotation))
            {
                Vector4 q = ParseVector4(rotation);
                go.transform.localRotation = new Quaternion(q.x, q.y, q.z, q.w);
            }

            if (!string.IsNullOrEmpty(scale))
            {
                go.transform.localScale = ParseVector3(scale);
            }

            go.SetActive(!string.Equals(nodeElement.GetAttribute("active"), "False", StringComparison.OrdinalIgnoreCase));

            return primary;
        }

        private static void ApplyProperty(UIComponent component, string name, string text)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            // Snapshot mode: use exported Node transforms and explicit sizes.
            // Do not restore behaviours that can move or resize the controls.
            if (name == "anchor" || name == "relativePosition")
            {
                return;
            }

            if (name == "autoLayout" ||
                name == "autoFitChildrenHorizontally" ||
                name == "autoFitChildrenVertically" ||
                name == "autoSize" ||
                name == "autoHeight")
            {
                PropertyInfo automaticProperty = component.GetType().GetProperty(
                    name,
                    BindingFlags.Instance | BindingFlags.Public);

                if (automaticProperty != null &&
                    automaticProperty.CanWrite &&
                    automaticProperty.PropertyType == typeof(bool))
                {
                    automaticProperty.SetValue(component, false, null);
                }

                return;
            }

            UIMultiStateButton multiState = component as UIMultiStateButton;

            if (multiState != null && SetMultiStateSprite(multiState, name, text))
            {
                return;
            }

            PropertyInfo property = component.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);

            if (property == null || !property.CanWrite)
            {
                return;
            }

            try
            {
                UITextField textField = component as UITextField;

                if (name == "text" && textField != null)
                {
                    RestoreTextFieldText(textField, text);
                    return;
                }

                object value = ParseValue(property.PropertyType, text);

                if (value == null)
                {
                    return;
                }

                property.SetValue(component, value, null);
            }
            catch (Exception exception)
            {
                Exception cause = exception;

                while (cause is TargetInvocationException &&
                       cause.InnerException != null)
                {
                    cause = cause.InnerException;
                }

                Debug.LogWarning(
                    "[UI XML] Could not apply " +
                    component.GetType().Name + "." + name +
                    " on object '" + component.gameObject.name + "'" +
                    "\n" + cause.ToString());
            }
        }

        /// <summary>
        /// normalBgSprite and friends are read-only on UIMultiStateButton: they show the sprite set of the
        /// active state. The export holds that one state, so restore it as state 0.
        /// </summary>
        private static bool SetMultiStateSprite(UIMultiStateButton button, string name, string sprite)
        {
            bool background = name.EndsWith("BgSprite", StringComparison.Ordinal);

            if (!background && !name.EndsWith("FgSprite", StringComparison.Ordinal))
            {
                return false;
            }

            // Unset when the button is created from code, and the button fails to draw without it.
            if (button.spritePadding == null) button.spritePadding = new RectOffset();

            if (button.backgroundSprites.Count == 0) button.backgroundSprites.AddState();
            if (button.foregroundSprites.Count == 0) button.foregroundSprites.AddState();

            UIMultiStateButton.SpriteSet set = background ? button.backgroundSprites[0] : button.foregroundSprites[0];

            switch (name.Substring(0, name.Length - "BgSprite".Length))
            {
                case "normal": set.normal = sprite; break;
                case "hovered": set.hovered = sprite; break;
                case "pressed": set.pressed = sprite; break;
                case "focused": set.focused = sprite; break;
                case "disabled": set.disabled = sprite; break;
            }

            button.Invalidate();
            return true;
        }

        private static object ParseValue(Type targetType, string text)
        {
            if (targetType == typeof(string))
            {
                return text;
            }

            if (targetType == typeof(bool))
            {
                return bool.Parse(text);
            }

            if (targetType == typeof(int))
            {
                return int.Parse(text, CultureInfo.InvariantCulture);
            }

            if (targetType == typeof(float))
            {
                return float.Parse(text, CultureInfo.InvariantCulture);
            }

            if (targetType == typeof(double))
            {
                return double.Parse(text, CultureInfo.InvariantCulture);
            }

            if (targetType == typeof(Vector2))
            {
                return ParseVector2(text);
            }

            if (targetType == typeof(Vector3))
            {
                return ParseVector3(text);
            }

            if (targetType == typeof(Vector4))
            {
                return ParseVector4(text);
            }

            if (targetType == typeof(Rect))
            {
                return ParseRect(text);
            }

            if (targetType == typeof(RectOffset))
            {
                return ParseRectOffset(text);
            }

            if (targetType == typeof(Color))
            {
                return ParseColor(text);
            }

            if (targetType == typeof(Color32))
            {
                Color color = ParseColor(text);
                return new Color32((byte)color.r, (byte)color.g, (byte)color.b, (byte)color.a);
            }

            if (targetType.IsEnum)
            {
                return Enum.Parse(targetType, text);
            }

            return null;
        }

        private static Type FindUIComponentType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
            {
                return null;
            }

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(typeName);

                if (type != null && typeof(UIComponent).IsAssignableFrom(type))
                {
                    return type;
                }
            }

            return null;
        }

        private static Vector2 ParseVector2(string text)
        {
            string[] parts = text.Split(',');

            return new Vector2(
                float.Parse(parts[0], CultureInfo.InvariantCulture),
                float.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        private static Vector3 ParseVector3(string text)
        {
            string[] parts = text.Split(',');

            return new Vector3(
                float.Parse(parts[0], CultureInfo.InvariantCulture),
                float.Parse(parts[1], CultureInfo.InvariantCulture),
                float.Parse(parts[2], CultureInfo.InvariantCulture));
        }

        private static Vector4 ParseVector4(string text)
        {
            string[] parts = text.Split(',');

            return new Vector4(
                float.Parse(parts[0], CultureInfo.InvariantCulture),
                float.Parse(parts[1], CultureInfo.InvariantCulture),
                float.Parse(parts[2], CultureInfo.InvariantCulture),
                float.Parse(parts[3], CultureInfo.InvariantCulture));
        }

        private static Rect ParseRect(string text)
        {
            string[] parts = text.Split(',');

            return new Rect(
                float.Parse(parts[0], CultureInfo.InvariantCulture),
                float.Parse(parts[1], CultureInfo.InvariantCulture),
                float.Parse(parts[2], CultureInfo.InvariantCulture),
                float.Parse(parts[3], CultureInfo.InvariantCulture));
        }

        private static RectOffset ParseRectOffset(string text)
        {
            string[] parts = text.Split(',');

            return new RectOffset(
                int.Parse(parts[0], CultureInfo.InvariantCulture),
                int.Parse(parts[1], CultureInfo.InvariantCulture),
                int.Parse(parts[2], CultureInfo.InvariantCulture),
                int.Parse(parts[3], CultureInfo.InvariantCulture));
        }

        private static Color ParseColor(string text)
        {
            string[] parts = text.Split(',');

            return new Color(
                float.Parse(parts[0], CultureInfo.InvariantCulture),
                float.Parse(parts[1], CultureInfo.InvariantCulture),
                float.Parse(parts[2], CultureInfo.InvariantCulture),
                float.Parse(parts[3], CultureInfo.InvariantCulture));
        }

        private static void SetAtlas(UIComponent component, UITextureAtlas atlas)
        {
            PropertyInfo property = component.GetType().GetProperty("atlas", BindingFlags.Instance | BindingFlags.Public);

            if (property == null || !property.CanWrite)
            {
                return;
            }

            if (!typeof(UITextureAtlas).IsAssignableFrom(property.PropertyType))
            {
                return;
            }

            property.SetValue(component, atlas, null);
        }

        private static void RestoreTextFieldText(UITextField textField, string text)
        {
            FieldInfo field = null;

            for (Type type = textField.GetType();
                 type != null;
                 type = type.BaseType)
            {
                field = type.GetField(
                    "m_Text",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic |
                    BindingFlags.Public |
                    BindingFlags.DeclaredOnly);

                if (field != null)
                {
                    break;
                }
            }

            if (field == null || field.FieldType != typeof(string))
            {
                throw new MissingFieldException(
                    textField.GetType().FullName,
                    "m_Text");
            }

            field.SetValue(textField, text ?? string.Empty);
            textField.Invalidate();
        }

        private static void LogPixelConversion(UIComponent parent)
        {
            UIPanel probe = parent.AddUIComponent(typeof(UIPanel)) as UIPanel;

            probe.name = "PixelConversionProbe";
            probe.anchor = UIAnchorStyle.None;
            probe.pivot = UIPivotPoint.TopLeft;
            probe.size = new Vector2(1f, 1f);
            probe.isInteractive = false;

            probe.relativePosition = Vector3.zero;
            Vector3 start = probe.transform.localPosition;

            probe.relativePosition = new Vector3(100f, 100f, 0f);
            Vector3 end = probe.transform.localPosition;

            Vector3 delta = end - start;

            Debug.Log(
                "[UI XML Scale] 100 UI pixels gives local delta=" +
                delta.ToString("F9") +
                " | X units per pixel=" +
                (Mathf.Abs(delta.x) / 100f).ToString(
                    "R", CultureInfo.InvariantCulture) +
                " | Y units per pixel=" +
                (Mathf.Abs(delta.y) / 100f).ToString(
                    "R", CultureInfo.InvariantCulture));

            UnityEngine.Object.Destroy(probe.gameObject);
        }

        private static void LogImportedLabelColors(UIComponent root)
        {
            foreach (UILabel label in root.GetComponentsInChildren<UILabel>(true))
            {
                if (label.text != "MATERIAL COST" && label.text != "PRODUCTION VALUE" && label.text != "Raw Forest Products")
                {
                    continue;
                }

                Color32 textColor = label.textColor;
                Color32 color = label.color;

                Debug.Log(
                    "[UI XML Text] object=" + label.gameObject.name +
                    " text=\"" + label.text + "\"" +
                    " textColor=" +
                    textColor.r + "," +
                    textColor.g + "," +
                    textColor.b + "," +
                    textColor.a +
                    " componentColor=" +
                    color.r + "," +
                    color.g + "," +
                    color.b + "," +
                    color.a +
                    " enabled=" + label.isEnabled +
                    " size=" + label.size +
                    " textScale=" + label.textScale +
                    " font=" +
                    (label.font == null ? "(none)" : label.font.name));
            }
        }

        private static void SetBooleanProperty(UIComponent component, string name, bool value)
        {
            PropertyInfo property = component.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);

            if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
            {
                property.SetValue(component, value, null);
            }
        }

        private static void ApplyPendingZOrders()
        {
            pendingZOrders.Sort(delegate (PendingZOrder a, PendingZOrder b)
            {
                return a.Value.CompareTo(b.Value);
            });

            foreach (PendingZOrder entry in pendingZOrders)
            {
                if (entry.Component == null)
                { 
                    continue; 
                }
                entry.Component.zOrder = entry.Value;
            }

            pendingZOrders.Clear();
        }

        private static void LogTextLayout(UIComponent root)
        {
            foreach (UILabel label in
                root.GetComponentsInChildren<UILabel>(true))
            {
                bool selected =
                    label.text == "On/off" ||
                    label.text == "MATERIAL COST" ||
                    label.text == "PRODUCTION VALUE" ||
                    label.text == "Raw Forest Products" ||
                    (label.text != null && label.text.Contains("999"));

                if (!selected)
                    continue;

                RectOffset p = label.padding;

                Debug.Log(
                    "[UI XML Text Layout]" +
                    " object=" + label.name +
                    " parent=" +
                        (label.parent == null ? "(none)" : label.parent.name) +
                    " text=\"" + label.text + "\"" +
                    " relativePosition=" + label.relativePosition +
                    " size=" + label.size +
                    " textScale=" + label.textScale +
                    " verticalAlignment=" + label.verticalAlignment +
                    " wordWrap=" + label.wordWrap +
                    " autoSize=" + label.autoSize +
                    " autoHeight=" + label.autoHeight +
                    " padding=" +
                        p.left + "," + p.right + "," +
                        p.top + "," + p.bottom);
            }
        }
    }
}
#endif