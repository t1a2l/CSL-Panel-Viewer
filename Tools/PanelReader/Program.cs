// Reads UI panels straight from the files of Cities: Skylines (Unity 5.6.7) and writes them as ui.xml, without starting the game.
// usage: PanelReader <Cities_Data folder> <output xml> <atlas id> Role=GameObjectName ...      (or: --list text)
//        PanelReader --game-ui <Cities_Data folder> <output folder> <font folder> [Role=GameObjectName ...]      what Setup in the tool runs
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml;

static partial class Program
{
    static string data;
    static readonly Dictionary<string, Serialized> files = new(StringComparer.OrdinalIgnoreCase);
    static Assembly[] game;

    // what the tool needs from the game: the panels that mods copy, the sprites and the fonts
    static readonly string[] gameUi = { "FactoryPanel=UniqueFactoryWorldInfoPanel", "InputResourceTemplate=UniqueFactoryInputResource", "VariationPanel=VariationPanel",
        "ServicePanel=CityServiceWorldInfoPanel", "WarehousePanel=WarehouseWorldInfoPanel", "IndustryPanel=IndustryWorldInfoPanel",
        "TouristPanel=TouristWorldInfoPanel", "CitizenPanel=CitizenWorldInfoPanel" };

    static int Main(string[] a)
    {
        bool setup = a.Length > 3 && a[0] == "--game-ui";
        if (setup)
        {
            Directory.CreateDirectory(a[2]);
            a = new[] { a[1], Path.Combine(a[2], "ui.xml"), "atlas0" }.Concat(gameUi).Concat(a.Skip(4)).Append(a[3]).ToArray();
        }
        data = a[0];
        var managed = Path.Combine(data, "Managed");
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var p = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
        game = new[] { "ColossalManaged", "Assembly-CSharp", "UnityEngine" }.Select(n => Assembly.LoadFrom(Path.Combine(managed, n + ".dll"))).ToArray();
        if (a[1] == "--road") { WriteRoad("Medium Road", a[2]); return 0; }      // PanelReader <Cities_Data folder> --road <output folder>
        var main = Open("sharedassets9.assets");
        var names = main.objects.Values.Where(o => o.cls == 1).Select(o => (o, go: GameObj(o))).ToList();
        if (a[1] == "--list") { foreach (var n in names.Where(n => n.go.name.Contains(a[2])).Select(n => n.go.name + "  parent=" + (Trans(n.go).father.path == 0))) Console.WriteLine(n); return 0; }

        var doc = new XmlDocument();
        var root = doc.CreateElement("FactoryUiExport"); doc.AppendChild(root);
        root.SetAttribute("formatVersion", "1"); root.SetAttribute("unityVersion", "5.6.7f1"); root.SetAttribute("source", "game files");
        foreach (var arg in a.Skip(3).Take(a.Length - (setup ? 4 : 3)))
        {
            var kv = arg.Split('=');
            var hits = names.Where(n => n.go.name == kv[1]).ToList();
            if (hits.Count == 0) { Console.WriteLine(kv[1] + " was not found in the game."); return 1; }
            Console.WriteLine(kv[1] + ": " + hits.Count + " found");
            var h = doc.CreateElement("Hierarchy"); h.SetAttribute("role", kv[0]); root.AppendChild(h);
            Write(hits.First().o, h, kv[0], a[2]);
        }
        if (setup) { WriteAtlas(root, Path.GetDirectoryName(a[1])); try { WriteRoad("Medium Road", Path.Combine(Path.GetDirectoryName(a[1]), "road")); } catch (Exception e) { Console.WriteLine("The road could not be read: " + e.Message); } WritePanels(Path.GetDirectoryName(a[1])); WriteFonts(a[^1]); }
        doc.Save(a[1]);
        Console.WriteLine($"behaviours read {good}, size mismatch {bad}, atlases: {string.Join(", ", atlases.Select(x => x.Key + " x" + x.Value))}");
        foreach (var b in badTypes) Console.WriteLine("  mismatch " + b);
        return 0;
    }

    static int good, bad; static readonly HashSet<string> badTypes = new(); static readonly Dictionary<string, int> atlases = new();

    static Serialized Open(string name) { name = Path.GetFileName(name); if (!files.TryGetValue(name, out var f)) files[name] = f = new Serialized(Path.Combine(File.Exists(Path.Combine(data, name)) ? data : Path.Combine(data, "Resources"), name)); return f; }

    record struct PPtr(Serialized from, int file, long path)
    {
        public Obj Get() => path == 0 ? null : (file == 0 ? from : Open(from.externals[file - 1])).objects.GetValueOrDefault(path);
    }
    class Go { public string name; public bool active; public List<PPtr> comps = new(); }
    class Tr { public float[] pos, rot, scale; public List<PPtr> children = new(); public PPtr father; }
    class Obj { public Serialized file; public long id; public int cls; public uint start, size; public Rd Reader() => new Rd(file, start); }

    static Go GameObj(Obj o)
    {
        var r = o.Reader(); var g = new Go(); int n = r.I32();
        for (int i = 0; i < n; i++) g.comps.Add(r.P());
        r.U32(); g.name = r.Str(); r.U16(); g.active = r.U8() != 0; return g;
    }
    static Tr Trans(Go g)
    {
        var o = g.comps.Select(c => c.Get()).First(c => c != null && (c.cls == 4 || c.cls == 224));
        var r = o.Reader(); r.P(); var t = new Tr { rot = r.F(4), pos = r.F(3), scale = r.F(3) };
        int n = r.I32(); for (int i = 0; i < n; i++) t.children.Add(r.P());
        t.father = r.P(); return t;
    }

    static (Type type, string cls) Script(PPtr p)
    {
        var o = p.Get(); if (o == null) return (null, null);
        var r = o.Reader(); r.Str(); r.I32(); r.Raw(16); string c = r.Str(), ns = r.Str();
        var full = ns == "" ? c : ns + "." + c;
        return (game.Select(g => g.GetType(full)).FirstOrDefault(t => t != null), full);
    }

    static readonly Dictionary<long, string> ids = new();
    static void Index(Obj o, string id)
    {
        var g = GameObj(o); int ui = 0;
        foreach (var c in g.comps.Select(c => c.Get()).Where(c => c?.cls == 114)) { var r = c.Reader(); r.P(); r.Bool(); var t = Script(r.P()).type; if (t != null && IsUi(t)) ids[c.id] = id + ":ui" + ui++; }
        var kids = Trans(g).children; for (int i = 0; i < kids.Count; i++) Index(GoOf(kids[i]), id + "/" + i);
    }
    static Obj GoOf(PPtr tr) { var r = tr.Get().Reader(); return r.P().Get(); }
    static bool IsUi(Type t) { for (; t != null; t = t.BaseType) if (t.Name == "UIComponent") return true; return false; }

    static void Write(Obj o, XmlElement parent, string id, string atlasId)
    {
        if (parent.Name == "Hierarchy") { ids.Clear(); Index(o, id); }
        var doc = parent.OwnerDocument; var g = GameObj(o); var t = Trans(g);
        var e = doc.CreateElement("Node"); parent.AppendChild(e);
        e.SetAttribute("id", id); e.SetAttribute("name", g.name); e.SetAttribute("active", g.active.ToString());
        e.SetAttribute("position", Txt(t.pos)); e.SetAttribute("rotation", Txt(t.rot)); e.SetAttribute("scale", Txt(t.scale));
        foreach (var c in g.comps.Select(c => c.Get()).Where(c => c?.cls == 114))
        {
            var r = c.Reader(); r.P(); r.Bool(); var (type, name) = Script(r.P()); r.Str();
            if (type == null) { Console.WriteLine("  no type for " + name); continue; }
            var v = new Dictionary<string, object>();
            try { r.Fields(type, v, 0); } catch (Exception x) { badTypes.Add(type.Name + " " + x.Message); }
            if (r.pos == c.start + c.size) good++; else { bad++; badTypes.Add($"{type.Name} {r.pos - c.start}/{c.size}"); }
            if (!IsUi(type))
            {
                var om = doc.CreateElement("OmittedComponent"); om.SetAttribute("type", name); e.AppendChild(om);
                if (parent.Name == "Hierarchy")
                    foreach (var f in v.Where(f => f.Value is float[] { Length: 4 } or byte[] { Length: 4 }))
                    { var pc = doc.CreateElement("PanelColor"); pc.SetAttribute("name", f.Key); pc.SetAttribute("type", f.Value is byte[] ? "UnityEngine.Color32" : "UnityEngine.Color"); pc.InnerText = Txt(f.Value); parent.InsertBefore(pc, e); }
                continue;
            }
            var ui = doc.CreateElement("UIComponent"); e.AppendChild(ui); ui.SetAttribute("id", ids[c.id]); ui.SetAttribute("type", name);
            if (v.TryGetValue("m_Atlas", out var at) && at is PPtr ap && ap.Get() is Obj ao)
            {
                var ar = ao.Reader(); ar.P(); ar.Bool(); ar.P(); var an = ar.Str(); atlases[an] = atlases.GetValueOrDefault(an) + 1;
                ui.SetAttribute("atlas", an == "Ingame" ? atlasId : an);
            }
            Properties(type, v, ui);
        }
        for (int i = 0; i < t.children.Count; i++) Write(GoOf(t.children[i]), e, id + "/" + i, atlasId);
    }

    static readonly Dictionary<string, string> map = new()
    {
        ["m_Size"] = "size", ["m_Pivot"] = "pivot", ["m_ZIndex"] = "zOrder", ["m_IsVisible"] = "isVisible", ["m_IsEnabled"] = "isEnabled", ["m_IsInteractive"] = "isInteractive", ["m_Opacity"] = "opacity",
        ["m_Color"] = "color", ["m_DisabledColor"] = "disabledColor", ["m_ClipChildren"] = "clipChildren", ["m_MinSize"] = "minimumSize", ["m_MaxSize"] = "maximumSize",
        ["m_AutoLayout"] = "autoLayout", ["m_AutoLayoutDirection"] = "autoLayoutDirection", ["m_AutoLayoutPadding"] = "autoLayoutPadding", ["m_AutoLayoutStart"] = "autoLayoutStart", ["m_WrapLayout"] = "wrapLayout", ["m_Center"] = "useCenter",
        ["m_AutoFitChildrenHorizontally"] = "autoFitChildrenHorizontally", ["m_AutoFitChildrenVertically"] = "autoFitChildrenVertically", ["m_BackgroundSprite"] = "backgroundSprite", ["m_SpriteName"] = "spriteName",
        ["m_Flip"] = "flip", ["m_FillDirection"] = "fillDirection", ["m_FillAmount"] = "fillAmount", ["m_InvertFill"] = "invertFill", ["m_Text"] = "text", ["m_LocaleID"] = "localeID", ["m_TextScale"] = "textScale", ["m_TextColor"] = "textColor", ["m_DisabledTextColor"] = "disabledTextColor",
        ["m_Align"] = "textAlignment", ["m_VertAlign"] = "verticalAlignment", ["m_TextHorizontalAlign"] = "textHorizontalAlignment", ["m_TextVerticalAlign"] = "textVerticalAlignment", ["m_WordWrap"] = "wordWrap", ["m_AutoSize"] = "autoSize", ["m_AutoHeight"] = "autoHeight",
        ["m_Padding"] = "padding", ["m_TextPadding"] = "textPadding", ["m_TextFieldPadding"] = "textFieldPadding", ["m_ItemPadding"] = "itemPadding", ["m_PressedBgSprite"] = "pressedBgSprite", ["m_PressedFgSprite"] = "pressedFgSprite", ["m_ProgressColor"] = "progressColor", ["m_ProgressSprite"] = "progressSprite", ["m_FillMode"] = "fillMode",
        ["m_MinValue"] = "minValue", ["m_MaxValue"] = "maxValue", ["m_RawValue"] = "value", ["m_IsChecked"] = "isChecked", ["m_Items"] = "items", ["m_SelectedIndex"] = "selectedIndex", ["m_Tooltip"] = "tooltip", ["m_HoveredColor"] = "hoveredColor", ["m_PressedColor"] = "pressedColor", ["m_FocusedColor"] = "focusedColor",
        ["m_HoveredTextColor"] = "hoveredTextColor", ["m_PressedTextColor"] = "pressedTextColor", ["m_FocusedTextColor"] = "focusedTextColor", ["m_HorizontalAlign"] = "horizontalAlignment", ["m_VerticalAlign"] = "verticalAlignment", ["m_ForegroundSpriteMode"] = "foregroundSpriteMode", ["m_ScaleFactor"] = "scaleFactor", ["m_SpritePadding"] = "spritePadding", ["m_StepSize"] = "stepSize", ["m_Orientation"] = "orientation",
    };
    static readonly Dictionary<string, string> refs = new() { ["m_CheckBoxComponent"] = "checkedBoxObject", ["m_Label"] = "label", ["m_ThumbObject"] = "thumbObject", ["m_TrackObject"] = "trackObject", ["m_TriggerButton"] = "triggerButton" };

    static void Properties(Type type, Dictionary<string, object> v, XmlElement ui)
    {
        void Add(string n, string tn, string text) { var p = ui.OwnerDocument.CreateElement("Property"); p.SetAttribute("name", n); p.SetAttribute("type", tn); p.InnerText = text; ui.AppendChild(p); }
        foreach (var (f, x) in v)
        {
            if (f == "m_Layout") { Add("anchor", "ColossalFramework.UI.UIAnchorStyle", Txt(((Dictionary<string, object>)x)["m_AnchorStyle"])); continue; }
            if (f is "m_BackgroundSprites" or "m_ForegroundSprites") { foreach (var (k, s) in (Dictionary<string, object>)(((Dictionary<string, object>)x).TryGetValue("m_SpriteSetStates", out var sets) ? ((List<object>)sets).FirstOrDefault() ?? new Dictionary<string, object>() : x)) if (s is string) Add(k.Substring(2).ToLower() + (f == "m_BackgroundSprites" ? "BgSprite" : "FgSprite"), "System.String", (string)s); continue; }
            if (refs.TryGetValue(f, out var rn)) { if (x is PPtr p && ids.TryGetValue(p.path, out var target)) { var re = ui.OwnerDocument.CreateElement("Reference"); re.SetAttribute("name", rn); re.SetAttribute("target", target); ui.AppendChild(re); } continue; }
            if (!map.TryGetValue(f, out var n)) continue;
            var prop = type.GetProperty(n, BindingFlags.Public | BindingFlags.Instance); if (prop == null) continue;
            if (x is List<object> l) { var pe = ui.OwnerDocument.CreateElement("Property"); pe.SetAttribute("name", n); pe.SetAttribute("type", "System.String[]"); foreach (var i in l) { var ie = ui.OwnerDocument.CreateElement("Item"); ie.InnerText = (string)i; pe.AppendChild(ie); } ui.AppendChild(pe); continue; }
            Add(n, prop.PropertyType.FullName, Txt(x));
        }
    }

    static string Txt(object o) => o switch
    {
        float f => f.ToString("R", CultureInfo.InvariantCulture), float[] a => string.Join(",", a.Select(x => x.ToString("R", CultureInfo.InvariantCulture))),
        byte[] b => string.Join(",", b), int[] i => string.Join(",", i), _ => Convert.ToString(o, CultureInfo.InvariantCulture)
    };

    class Serialized
    {
        public byte[] b; public uint dataOffset; public string name; public Dictionary<long, Obj> objects = new(); public List<string> externals = new();
        public Serialized(string path)
        {
            name = path; b = File.ReadAllBytes(path);
            uint Be(int at) => (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);
            if (Be(8) != 17 || b[16] != 0) throw new Exception("unexpected file format in " + path);
            dataOffset = Be(12);
            var r = new Rd(this, 20, true); r.Zero(); r.I32(); if (r.U8() != 0) throw new Exception("has type trees");
            int n = r.I32(); var cls = new List<int>();
            for (int i = 0; i < n; i++) { int c = r.I32(); r.U8(); r.U16(); if (c == 114) r.Raw(16); r.Raw(16); cls.Add(c); }
            n = r.I32(); for (int i = 0; i < n; i++) { r.AlignAbs(); long id = r.I64(); uint st = r.U32(), sz = r.U32(); int ty = r.I32(); objects[id] = new Obj { file = this, id = id, cls = cls[ty], start = st, size = sz }; }
            n = r.I32(); for (int i = 0; i < n; i++) { r.I32(); r.AlignAbs(); r.I64(); }
            n = r.I32(); for (int i = 0; i < n; i++) { r.Zero(); r.Raw(16); r.I32(); externals.Add(r.Zero()); }
        }
    }

    class Rd
    {
        readonly Serialized f; readonly uint bas; public uint pos;
        public Rd(Serialized f, uint start, bool meta = false) { this.f = f; bas = meta ? 0 : f.dataOffset; pos = start; }
        uint At => bas + pos;
        byte[] Take(int n) { var r = new byte[n]; Array.Copy(f.b, At, r, 0, n); pos += (uint)n; return r; }
        public byte[] Raw(int n) => Take(n); public byte U8() => Take(1)[0]; public ushort U16() => BitConverter.ToUInt16(Take(2)); public int I32() => BitConverter.ToInt32(Take(4)); public uint U32() => BitConverter.ToUInt32(Take(4)); public long I64() => BitConverter.ToInt64(Take(8));
        public float[] F(int n) { var r = new float[n]; for (int i = 0; i < n; i++) r[i] = BitConverter.ToSingle(Take(4)); return r; }
        public void Align() { pos = (pos + 3) & ~3u; } public void AlignAbs() => Align();
        public bool Bool() { var v = U8() != 0; Align(); return v; }
        public string Str() { int n = I32(); if (n < 0 || n > 1 << 20) throw new Exception("string length " + n); var s = Encoding.UTF8.GetString(Take(n)); Align(); return s; }
        public string Zero() { var s = new StringBuilder(); byte c; while ((c = U8()) != 0) s.Append((char)c); return s.ToString(); }
        public PPtr P() => new(f, I32(), I64());

        public void Fields(Type t, Dictionary<string, object> v, int depth)
        {
            if (t == null || t.FullName is "System.Object" or "UnityEngine.MonoBehaviour" or "UnityEngine.ScriptableObject" or "UnityEngine.Object") return;
            Fields(t.BaseType, v, depth);
            foreach (var x in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).OrderBy(x => x.MetadataToken))
            {
                var at = x.CustomAttributes.Select(c => c.AttributeType.Name).ToList();
                if (x.IsInitOnly || x.IsNotSerialized || !(x.IsPublic || at.Contains("SerializeField")) || !Ok(x.FieldType, depth)) continue;
                v[x.Name] = Value(x.FieldType, depth);
            }
        }
        static bool UObj(Type t) { for (; t != null; t = t.BaseType) if (t.FullName == "UnityEngine.Object") return true; return false; }
        static Type Elem(Type t) => t.IsArray && t.GetArrayRank() == 1 ? t.GetElementType() : t.IsGenericType && t.GetGenericTypeDefinition().FullName == "System.Collections.Generic.List`1" ? t.GetGenericArguments()[0] : null;
        static readonly HashSet<string> unity = new() { "Vector2", "Vector3", "Vector4", "Quaternion", "Color", "Color32", "Rect", "RectOffset", "LayerMask", "AnimationCurve", "Gradient", "Bounds", "Matrix4x4", "GUIStyle" };
        static bool Ok(Type t, int depth)
        {
            if (t.IsEnum) return Enum.GetUnderlyingType(t) != typeof(long) && Enum.GetUnderlyingType(t) != typeof(ulong);
            if (t.IsPrimitive || t == typeof(string)) return t != typeof(IntPtr);
            if (UObj(t)) return true; if (t.Namespace == "UnityEngine" && unity.Contains(t.Name)) return true;
            var e = Elem(t); if (e != null) return Elem(e) == null && Ok(e, depth);
            if (t.IsGenericType || t.IsAbstract || t.IsInterface || t.Namespace?.StartsWith("System") == true || typeof(Delegate).IsAssignableFrom(t)) return false;
            return (t.Attributes & TypeAttributes.Serializable) != 0 && depth < 7;
        }
        object Value(Type t, int depth, bool inArray = false)
        {
            if (t.IsEnum) { var u = Enum.GetUnderlyingType(t); return Enum.ToObject(t, Value(u, depth, inArray)); }
            object small(object x) { if (!inArray) Align(); return x; }
            switch (t.FullName)
            {
                case "System.Boolean": return small(U8() != 0); case "System.Byte": return small(U8()); case "System.SByte": return small((sbyte)U8());
                case "System.Int16": return small((short)U16()); case "System.UInt16": return small(U16()); case "System.Char": return small((char)U16());
                case "System.Int32": return I32(); case "System.UInt32": return U32(); case "System.Int64": return I64(); case "System.UInt64": return (ulong)I64();
                case "System.Single": return F(1)[0]; case "System.Double": return BitConverter.ToDouble(Take(8)); case "System.String": return Str();
                case "UnityEngine.Vector2": return F(2); case "UnityEngine.Vector3": return F(3); case "UnityEngine.Vector4": case "UnityEngine.Quaternion": case "UnityEngine.Color": case "UnityEngine.Rect": return F(4);
                case "UnityEngine.Color32": return Take(4); case "UnityEngine.LayerMask": return I32(); case "UnityEngine.RectOffset": return new[] { I32(), I32(), I32(), I32() }; case "UnityEngine.Bounds": return F(6); case "UnityEngine.Matrix4x4": return F(16);
                case "UnityEngine.AnimationCurve": { int n = I32(); for (int i = 0; i < n; i++) F(4); I32(); I32(); I32(); return null; }
                case "UnityEngine.Gradient": case "UnityEngine.GUIStyle": throw new Exception("not supported: " + t.Name);
            }
            if (UObj(t)) return P();
            var e = Elem(t);
            if (e != null) { int n = I32(); if (n < 0 || n > 1 << 20) throw new Exception("array length " + n); var l = new List<object>(); for (int i = 0; i < n; i++) l.Add(Value(e, depth, true)); Align(); return l; }
            var d = new Dictionary<string, object>(); Fields(t, d, depth + 1); return d;
        }
    }
}
