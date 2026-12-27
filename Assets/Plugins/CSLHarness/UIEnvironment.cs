#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Stands up a standalone ColossalFramework UIView: camera, UIView, a generated sprite
    /// atlas (the game's own art is not available outside the game) and a dynamic font.
    /// Also provides small helpers for building harness windows and stub game panels.
    /// </summary>
    public class UIEnvironment : MonoBehaviour
    {
        // Sprite names available in the generated atlas.
        public const string SpriteWhite = "EmptySprite";
        public const string SpriteButton = "HarnessButton";
        public const string SpriteButtonHover = "HarnessButtonHover";
        public const string SpriteButtonDown = "HarnessButtonDown";
        public const string SpritePanel = "HarnessPanel";
        public const string SpriteTitle = "HarnessTitle";
        public const string SpriteStub = "HarnessStub";

        public static UIEnvironment Instance { get; private set; }

        public UIView View { get; private set; }

        public Camera UICamera { get; private set; }

        public UITextureAtlas DefaultAtlas { get; private set; }

        public UIFont DefaultFont { get; private set; }

        private readonly List<UIComponent> stubs = new List<UIComponent>();
        private Camera backdropCamera;

        public Camera BackdropCamera { get { return backdropCamera; } }

        public void Awake()
        {
            Instance = this;
        }

        public void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ build

        public void Build()
        {
            DefaultAtlas = BuildAtlas();
            DefaultFont = BuildFont("OpenSans-Regular");
            GameFont("OpenSans-Semibold");      // both are there from the start, as in the game

            // Keep the object inactive until the UIView is configured: Unity only runs Awake/OnEnable
            // on activation, and the UIView needs its atlas and font before it starts up.
            GameObject camGo = new GameObject("CSL UI Camera");
            camGo.SetActive(false);
            camGo.transform.SetParent(transform, false);
            UICamera = camGo.AddComponent<Camera>();
            UICamera.orthographic = true;

            // The UIView draws on top of whatever is already on screen (like in the game), so the
            // solid background comes from a separate camera that renders first and sees nothing.
            GameObject bgGo = new GameObject("CSL Backdrop Camera");
            bgGo.transform.SetParent(transform, false);
            backdropCamera = bgGo.AddComponent<Camera>();
            backdropCamera.clearFlags = CameraClearFlags.SolidColor;
            backdropCamera.backgroundColor = new Color(0.13f, 0.15f, 0.19f);
            backdropCamera.cullingMask = 0;
            backdropCamera.depth = 99f;

            // The Colossal UI is built for an orthographic camera of size 1 (the view scales its
            // pixels to fit that) and draws in the plane of its own object, so keep the clip range
            // symmetric around zero.
            UICamera.orthographicSize = 1f;
            UICamera.nearClipPlane = -50f;
            UICamera.farClipPlane = 50f;
            UICamera.clearFlags = CameraClearFlags.Depth;
            UICamera.cullingMask = ~0;
            UICamera.depth = 100f;

            if (HarnessBatch.Target != null)
            {
                UICamera.targetTexture = HarnessBatch.Target;
                backdropCamera.targetTexture = HarnessBatch.Target;
            }

            View = camGo.AddComponent<UIView>();
            ApplyViewDefaults();
            if (!HarnessBatch.Active) AddInput(camGo);
            camGo.SetActive(true);

            HarnessLog.Add("UIView ready. Atlas sprites: " + DefaultAtlas.sprites.Count);
        }

        /// <summary>The game's own version of this asks Steam for controllers too.</summary>
        private sealed class PlainInput : IInputTranslator
        {
            public bool GetKeyDown(KeyCode key) { return Input.GetKeyDown(key); }
            public bool GetKeyUp(KeyCode key) { return Input.GetKeyUp(key); }
            public float GetAxis(string axis) { return Input.GetAxis(axis); }
            public Vector2 GetMousePosition() { return Input.mousePosition; }
            public bool GetMouseButton(int button) { return Input.GetMouseButton(button); }
            public bool GetMouseButtonDown(int button) { return Input.GetMouseButtonDown(button); }
            public bool GetMouseButtonUp(int button) { return Input.GetMouseButtonUp(button); }
        }

        /// <summary>Mouse and keyboard for the panels. In the game this component is part of the scene.</summary>
        private void AddInput(GameObject go)
        {
            UIInput input = go.AddComponent<UIInput>();
            input.inputTranslator = new PlainInput();
            foreach (FieldInfo f in typeof(UIInput).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (f.FieldType == typeof(Camera)) f.SetValue(input, UICamera);
                else if (f.FieldType == typeof(UIView)) f.SetValue(input, View);
                else if (f.FieldType == typeof(UIKeyShortcuts) && f.GetValue(input) == null)
                    f.SetValue(input, typeof(MonoBehaviour).IsAssignableFrom(f.FieldType) ? (object)go.AddComponent(f.FieldType)
                        : typeof(ScriptableObject).IsAssignableFrom(f.FieldType) ? ScriptableObject.CreateInstance(f.FieldType) : Activator.CreateInstance(f.FieldType));
            }
        }

        /// <summary>
        /// In the game the UIView's camera reference is filled in by the scene setup. Here we assign
        /// our camera to every Camera field on UIView (UIView.OnResolutionChanged and
        /// UIComponent.GetCamera() read it and throw without it) and make sure the fixed height is sane.
        /// </summary>
        void AssignViewCamera()
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            int assigned = 0;
            foreach (FieldInfo field in typeof(UIView).GetFields(flags))
            {
                if (field.FieldType != typeof(Camera)) 
                { 
                    continue; 
                }
                field.SetValue(View, UICamera);
                HarnessLog.Add("UIView." + field.Name + " set to the harness camera.");
                assigned++;
            }
            if (assigned == 0)
            { 
                HarnessLog.Add("UIView has no Camera field; see HarnessApiDump.txt."); 
            }

            string[] heightNames = new string[] { "fixedHeight", "m_FixedHeight" };
            object height = GetMemberValue(View, heightNames);
            HarnessLog.Add("UIView fixed height = " + (height ?? "unknown"));
            // The game lays its UI out on a 1080-high canvas; a UIView created from code defaults to 600.
            SetMember(View, heightNames, 1080);
        }

        void ApplyViewDefaults()
        {
            AssignViewCamera();

            // The member names differ between game versions, so try the likely ones.
            bool atlasOk = SetMember(View, new string[] { "defaultAtlas", "m_Atlas", "m_DefaultAtlas" }, DefaultAtlas);
            bool fontOk = SetMember(View, new string[] { "defaultFont", "m_DefaultFont", "m_Font" }, DefaultFont);

            if (!atlasOk)
            { 
                HarnessLog.Add("Could not set UIView default atlas; mod UI that relies on the default atlas may render blank."); 
            }
            if (!fontOk)
            { 
                HarnessLog.Add("Could not set UIView default font; mod UI that relies on the default font may not show text."); 
            }
        }

        UITextureAtlas BuildAtlas()
        {
            List<string> names = new List<string>();
            List<Texture2D> textures = new List<Texture2D>();

            AddSolid(names, textures, SpriteWhite, Color.white);
            AddSolid(names, textures, SpriteButton, new Color(0.25f, 0.42f, 0.70f, 1f));
            AddSolid(names, textures, SpriteButtonHover, new Color(0.33f, 0.52f, 0.82f, 1f));
            AddSolid(names, textures, SpriteButtonDown, new Color(0.18f, 0.32f, 0.55f, 1f));
            AddSolid(names, textures, SpritePanel, new Color(0.10f, 0.11f, 0.14f, 0.96f));
            AddSolid(names, textures, SpriteTitle, new Color(0.17f, 0.19f, 0.25f, 1f));
            AddSolid(names, textures, SpriteStub, new Color(1f, 1f, 1f, 0.10f));

            // Drop PNGs into StreamingAssets/Sprites to add your own sprites (name = file name).
            string dir = Path.Combine(Application.streamingAssetsPath, "Sprites");
            if (Directory.Exists(dir))
            {
                foreach (string file in Directory.GetFiles(dir, "*.png"))
                {
                    string spriteName = Path.GetFileNameWithoutExtension(file);
                    if (names.Contains(spriteName))
                    {
                        continue;
                    }
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                    if (!tex.LoadImage(File.ReadAllBytes(file)))
                    {
                        Destroy(tex);
                        HarnessLog.Add("Could not read sprite " + file);
                        continue;
                    }
                    names.Add(spriteName);
                    textures.Add(tex);
                }
            }

            Texture2D packed = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            Rect[] rects = packed.PackTextures(textures.ToArray(), 2, 4096, false);
            packed.filterMode = FilterMode.Bilinear;
            packed.wrapMode = TextureWrapMode.Clamp;

            Material material = new Material(FindUIShader())
            {
                mainTexture = packed
            };

            UITextureAtlas atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
            atlas.name = "HarnessAtlas";
            atlas.material = material;
            for (int i = 0; i < names.Count; i++)
            {
                UITextureAtlas.SpriteInfo info = new UITextureAtlas.SpriteInfo
                {
                    name = names[i],
                    region = rects[i],
                    texture = textures[i],
                    border = new RectOffset()
                };
                atlas.sprites.Add(info);
            }
            return atlas;
        }

        static void AddSolid(List<string> names, List<Texture2D> textures, string name, Color color)
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.ARGB32, false);
            Color[] pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) 
            { 
                pixels[i] = color; 
            }
            tex.SetPixels(pixels);
            tex.Apply();
            names.Add(name);
            textures.Add(tex);
        }

        static Shader FindUIShader()
        {
            // Test a mesh-oriented sprite shader before Unity's Canvas UI shader.
            string[] candidates = new string[]
            {
                "Sprites/Default",
                "UI/Default",
                "Unlit/Transparent"
            };

            foreach (string candidate in candidates)
            {
                Shader shader = Shader.Find(candidate);

                if (shader != null && shader.isSupported)
                {
                    HarnessLog.Add("Harness selected shader: " + shader.name);
                    return shader;
                }
            }

            throw new InvalidOperationException("No supported shader is available for the harness UI.");
        }

        private readonly Dictionary<string, UIFont> gameFonts = new Dictionary<string, UIFont>();

        /// <summary>The game's fonts by the name of their asset. The "Copy-For-Fix" ones are the same letters.</summary>
        public UIFont GameFont(string name)
        {
            string file = name.Contains("Semibold") ? "OpenSans-Semibold" : "OpenSans-Regular";
            UIFont font;
            if (!gameFonts.TryGetValue(file, out font)) gameFonts[file] = font = file == "OpenSans-Regular" ? DefaultFont : BuildFont(file);
            return font;
        }

        UIFont BuildFont(string file)
        {
            // The game's own font (Open Sans) when it is in Assets/Resources/Fonts, else a system font.
            UnityEngine.Font gameFont = Resources.Load<UnityEngine.Font>("Fonts/" + file);
            UnityEngine.Font baseFont = gameFont != null ? gameFont : UnityEngine.Font.CreateDynamicFontFromOSFont(new string[]
            {
                "Arial",
                "Segoe UI",
                "Helvetica",
                "DejaVu Sans",
                "Liberation Sans"
            }, 16);

            if (baseFont == null || baseFont.material == null)
            {
                throw new InvalidOperationException("The OS font or its material could not be created.");
            }

            baseFont.RequestCharactersInTexture("ABCDEFGHIJKLMNOPQRSTUVWXYZ" + "abcdefghijklmnopqrstuvwxyz" + "0123456789 ()[]:.-_", 16, FontStyle.Normal);

            // Use a font shader, not the atlas/sprite shader.
            Shader fontShader = baseFont.material.shader;

            if (fontShader == null || !fontShader.isSupported)
            {
                fontShader = Shader.Find("GUI/Text Shader");
            }

            if (fontShader == null || !fontShader.isSupported)
            {
                throw new InvalidOperationException("No supported font shader is available.");
            }

            Material fontMaterial = new Material(baseFont.material);
            fontMaterial.name = "HarnessFontMaterial";
            fontMaterial.shader = fontShader;

            if (fontMaterial.HasProperty("_Color"))
            {
                fontMaterial.SetColor("_Color", Color.white);
            }

            UIDynamicFont font =
                ScriptableObject.CreateInstance<UIDynamicFont>();

            font.name = file;      // mods look for the game's fonts by name

            if (!SetMember(font, new string[] { "baseFont" }, baseFont))
            {
                throw new InvalidOperationException("Could not assign UIDynamicFont.baseFont.");
            }

            // Keep this: the UIDynamicFont material getter uses it.
            if (!SetMember(font, new string[] { "shader" }, fontShader))
            {
                throw new InvalidOperationException("Could not assign UIDynamicFont.shader.");
            }

            if (!SetMember(font, new string[] { "material" }, fontMaterial))
            {
                throw new InvalidOperationException("Could not assign UIDynamicFont.material.");
            }

            SetMember(font, new string[] { "size" }, 16);

            // The game's font asset uses size 16, baseline 18, line height 22.
            int baseline = gameFont != null ? 18 : baseFont.ascent > 0 ? baseFont.ascent : 14;
            int lineHeight = gameFont != null ? 22 : baseFont.lineHeight > 0 ? baseFont.lineHeight : 20;

            bool baselineAssigned =
                SetMember(font, new string[] { "baseline" }, baseline);

            bool lineHeightAssigned =
                SetMember(font, new string[] { "lineHeight" }, lineHeight);

            Debug.Log(
                "[Harness Font Metrics]" +
                " baseFont=" + baseFont.name +
                " fontSize=" + baseFont.fontSize +
                " ascent=" + baseFont.ascent +
                " lineHeight=" + baseFont.lineHeight +
                " assignedBaseline=" + baseline +
                " baselineOK=" + baselineAssigned +
                " assignedLineHeight=" + lineHeight +
                " lineHeightOK=" + lineHeightAssigned);

            return font;
        }

        public static object GetMemberValue(object target, string[] names)
        {
            if (target == null) return null;
            Type type = target.GetType();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (string n in names)
            {
                FieldInfo field = type.GetField(n, flags);
                if (field != null) 
                { 
                    return field.GetValue(target); 
                }
                PropertyInfo prop = type.GetProperty(n, flags);
                if (prop != null && prop.CanRead)
                { 
                    return prop.GetValue(target, null); 
                }
            }
            return null;
        }

        /// <summary>Sets the first matching field or property by name. Returns false if none matched.</summary>
        public static bool SetMember(object target, string[] names, object value)
        {
            if (target == null || value == null) return false;
            Type type = target.GetType();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (string n in names)
            {
                FieldInfo field = type.GetField(n, flags);
                if (field != null && field.FieldType.IsAssignableFrom(value.GetType()))
                {
                    field.SetValue(target, value);
                    return true;
                }
                PropertyInfo prop = type.GetProperty(n, flags);
                if (prop != null && prop.CanWrite && prop.PropertyType.IsAssignableFrom(value.GetType()))
                {
                    prop.SetValue(target, value, null);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Logs what the UIView did to its camera and which shaders the UI materials use.</summary>
        public void LogRenderState()
        {
            Camera c = UICamera;
            HarnessLog.Add("UI camera: enabled=" + c.enabled + " ortho=" + c.orthographic +
                           " size=" + c.orthographicSize + " near=" + c.nearClipPlane + " far=" + c.farClipPlane +
                           " clear=" + c.clearFlags + " depth=" + c.depth +
                           " pixels=" + c.pixelWidth + "x" + c.pixelHeight);

            HarnessLog.Add("UIView scale=" + View.transform.localScale + " pos=" + View.transform.position + " components=" + View.GetComponentsInChildren<UIComponent>().Length);
            LogShader("Atlas", DefaultAtlas.material);
            LogShader("Font", GetMemberValue(DefaultFont, new string[] { "material" }) as Material);
        }

        private static void LogShader(string label, Material m)
        {
            if (m == null || m.shader == null)
            {
                HarnessLog.Add(label + " material: missing");
                return;
            }
            HarnessLog.Add(label + " shader: " + m.shader.name + " (supported=" + m.shader.isSupported + ")");
        }

        // ------------------------------------------------------------------ state

        public Color Backdrop
        {
            get 
            { 
                return backdropCamera.backgroundColor; 
            }
            set 
            { 
                backdropCamera.backgroundColor = value; 
            }
        }

        /// <summary>The virtual UI resolution (the game uses a fixed 1080-high canvas).</summary>
        public Vector2 ScreenResolution
        {
            get
            {
                try
                {
                    MethodInfo m = typeof(UIView).GetMethod("GetScreenResolution", BindingFlags.Instance | BindingFlags.Public);
                    if (m != null) 
                    { 
                        return (Vector2)m.Invoke(View, null); 
                    }
                }
                catch (Exception) { }
                float h = 1080f;
                return new Vector2(h * Screen.width / Mathf.Max(1, Screen.height), h);
            }
        }

        /// <summary>Destroys every top-level UI component except the harness stubs.</summary>
        public void ClearUI()
        {
            List<GameObject> doomed = new List<GameObject>();
            foreach (Transform child in View.transform)
            {
                UIComponent c = child.GetComponent<UIComponent>();
                if (c == null || stubs.Contains(c)) 
                { 
                    continue; 
                }
                doomed.Add(child.gameObject);
            }
            foreach (GameObject go in doomed) Destroy(go);
        }

        // ------------------------------------------------------------------ stubs

        /// <summary>
        /// Placeholder panels with the names mods commonly look up in the real game
        /// (positions and sizes are approximate).
        /// </summary>
        public void SetStubsVisible(bool visible)
        {
            if (visible && stubs.Count == 0)
            {
                Vector2 res = ScreenResolution;
                stubs.Add(MakeStub("FullScreenContainer", Vector2.zero, res, false));
                stubs.Add(MakeStub("TSBar", new Vector3(res.x * 0.5f - 480f, res.y - 130f), new Vector2(960f, 120f), true));
                stubs.Add(MakeStub("InfoPanel", new Vector3(res.x - 400f, 60f), new Vector2(380f, 520f), true));
            }
            else if (!visible)
            {
                foreach (UIComponent c in stubs)
                { 
                    if (c != null) 
                    { 
                        Destroy(c.gameObject); 
                    }
                }
                stubs.Clear();
            }
        }

        UIComponent MakeStub(string name, Vector3 position, Vector2 size, bool showLabel)
        {
            UIPanel panel = (UIPanel)View.AddUIComponent(typeof(UIPanel));
            panel.name = name;
            panel.atlas = DefaultAtlas;
            panel.backgroundSprite = showLabel ? SpriteStub : "";
            panel.size = size;
            panel.relativePosition = position;
            panel.isInteractive = false;

            if (showLabel)
            {
                UILabel label = CreateLabel(panel, name + " (stub)");
                label.textColor = new Color32(255, 255, 255, 140);
                label.relativePosition = new Vector3(8f, 6f);
            }
            return panel;
        }

        // ------------------------------------------------------------------ widgets

        public UILabel CreateLabel(UIComponent parent, string text)
        {
            UILabel label = parent.AddUIComponent<UILabel>();
            label.font = DefaultFont;
            label.text = text;
            label.autoSize = true;
            label.isInteractive = false;
            return label;
        }

        public UIButton CreateButton(UIComponent parent, string text, Vector2 size)
        {
            UIButton button = parent.AddUIComponent<UIButton>();
            button.atlas = DefaultAtlas;
            button.font = DefaultFont;
            button.size = size;
            button.text = text;
            button.normalBgSprite = SpriteButton;
            button.focusedBgSprite = SpriteButton;
            button.disabledBgSprite = SpriteButton;
            button.hoveredBgSprite = SpriteButtonHover;
            button.pressedBgSprite = SpriteButtonDown;
            button.textHorizontalAlignment = UIHorizontalAlignment.Center;
            button.textVerticalAlignment = UIVerticalAlignment.Middle;
            return button;
        }

        /// <summary>
        /// A draggable window with a title bar and close button. Returns the root panel;
        /// <paramref name="content"/> is an auto-laid-out panel for your controls.
        /// </summary>
        public UIPanel CreateWindow(string title, Vector2 size, out UIPanel content)
        {
            UIPanel root = (UIPanel)View.AddUIComponent(typeof(UIPanel));
            root.name = "HarnessWindow";
            root.atlas = DefaultAtlas;
            root.backgroundSprite = SpritePanel;
            root.size = size;
            Vector2 res = ScreenResolution;
            root.relativePosition = new Vector3(Mathf.Max(0f, (res.x - size.x) * 0.5f), Mathf.Max(70f, (res.y - size.y) * 0.5f));

            UIPanel bar = root.AddUIComponent<UIPanel>();
            bar.atlas = DefaultAtlas;
            bar.backgroundSprite = SpriteTitle;
            bar.size = new Vector2(size.x, 36f);
            bar.relativePosition = Vector3.zero;

            UIDragHandle drag = bar.AddUIComponent<UIDragHandle>();
            drag.target = root;
            drag.size = bar.size;
            drag.relativePosition = Vector3.zero;

            UILabel titleLabel = CreateLabel(bar, title);
            titleLabel.relativePosition = new Vector3(12f, 9f);

            UIButton close = CreateButton(bar, "X", new Vector2(28f, 28f));
            close.relativePosition = new Vector3(size.x - 34f, 4f);
            close.eventClick += delegate (UIComponent comp, UIMouseEventParameter param)
            {
                Destroy(root.gameObject);
            };

            content = root.AddUIComponent<UIPanel>();
            content.atlas = DefaultAtlas;
            content.size = new Vector2(size.x - 24f, size.y - 56f);
            content.relativePosition = new Vector3(12f, 46f);
            content.autoLayout = true;
            content.autoLayoutDirection = LayoutDirection.Vertical;
            content.autoLayoutPadding = new RectOffset(0, 0, 0, 8);
            content.clipChildren = true;
            return root;
        }
    }
}
#endif
