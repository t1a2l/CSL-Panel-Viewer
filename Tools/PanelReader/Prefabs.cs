using System.Xml;

// Copies the game's own panels with everything that Unity stored in them, so that the tool can make them again with their own scripts.
static partial class Program
{
    static readonly Dictionary<string, Obj> usedAtlases = new();

    // One file for each panel that the game can open in a city, and the pictures that they use.
    static void WritePanels(string folder)
    {
        string panels = Path.Combine(folder, "panels"), sheets = Path.Combine(folder, "atlases");
        Directory.CreateDirectory(panels); Directory.CreateDirectory(sheets);
        var names = new List<string>();
        foreach (var o in Open("sharedassets9.assets").objects.Values.Where(o => o.cls == 114))
        {
            var r = o.Reader(); r.P(); r.Bool(); var (type, cls) = Script(r.P()); r.Str();
            if (cls != "ColossalFramework.UI.UIDynamicPanels") continue;
            var v = new Dictionary<string, object>(); r.Fields(type, v, 0);
            foreach (Dictionary<string, object> entry in (List<object>)v["m_DynamicPanels"])
            {
                var name = (string)entry["m_Name"]; var root = ((PPtr)entry["m_PanelRoot"]).Get();
                if (root == null) continue;
                try { WritePrefab(root.Reader().P().Get(), Path.Combine(panels, name + ".xml")); names.Add(name); }
                catch (Exception e) { Console.WriteLine(name + " could not be read: " + e.Message); }
            }
        }
        WriteTemplates(Path.Combine(folder, "templates"));
        WriteProperties(Path.Combine(folder, "properties"));
        foreach (var (name, atlas) in usedAtlases)
        {
            try { WriteAtlasFile(atlas, name, sheets); } catch (Exception e) { Console.WriteLine("sprites " + name + " could not be read: " + e.Message); }
        }
        names.Sort(StringComparer.Ordinal);
        File.WriteAllLines(Path.Combine(panels, "list.txt"), names);
        Console.WriteLine(names.Count + " game panels, " + usedAtlases.Count + " sprite sheets");
    }

    // The game's own settings: park levels, line colors, prices and so on (of the Sunny maps).
    static void WriteProperties(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var o in Open("level12").objects.Values.Where(o => o.cls == 114))
        {
            var r = o.Reader(); var go = r.P(); r.Bool(); var name = Script(r.P()).cls;
            if (name.EndsWith("Properties")) WritePrefab(go.Get(), Path.Combine(folder, name + ".xml"));
        }
    }

    // The small parts that panels copy for each row of a list and so on.
    static void WriteTemplates(string folder)
    {
        Directory.CreateDirectory(folder);
        var done = new HashSet<string>();
        foreach (var file in new[] { "sharedassets9.assets", "level9", "sharedassets6.assets" })
            foreach (var o in Open(file).objects.Values.Where(o => o.cls == 114))
            {
                var r = o.Reader(); var go = r.P(); r.Bool();
                if (Script(r.P()).cls != "ColossalFramework.UI.UITemplate") continue;
                var root = go.Get(); string name = GameObj(root).name;
                if (done.Add(name)) WritePrefab(root, Path.Combine(folder, name + ".xml"));
            }
    }

    static void WritePrefab(Obj rootObject, string file)
    {
        var ids = new Dictionary<(Serialized, long), string>();
        void Number(Obj o, string id)
        {
            ids[(o.file, o.id)] = id; var g = GameObj(o); int n = 0;
            foreach (var c in g.comps.Select(c => c.Get()).Where(c => c != null)) ids[(c.file, c.id)] = c.cls == 114 ? id + ":" + n++ : id + ":t";
            var kids = Trans(g).children; for (int i = 0; i < kids.Count; i++) Number(GoOf(kids[i]), id + "/" + i);
        }
        Number(rootObject, "0");

        using var x = XmlWriter.Create(file, new XmlWriterSettings { Indent = true, IndentChars = " ", CheckCharacters = false });
        void Value(object v)
        {
            switch (v)
            {
                case null: break;
                case PPtr p:
                    var o = p.Get(); if (o == null) break;
                    if (ids.TryGetValue((o.file, o.id), out var id)) x.WriteAttributeString("ref", id);
                    else if (o.cls == 114)
                    {
                        var r = o.Reader(); r.P(); r.Bool(); var cls = Script(r.P()).cls; var name = r.Str();
                        if (cls == "ColossalFramework.UI.UITextureAtlas") { usedAtlases[name] = o; x.WriteAttributeString("atlas", name); }
                        else if (cls == "ColossalFramework.UI.UIDynamicFont") x.WriteAttributeString("font", name);
                    }
                    break;
                case List<object> l: x.WriteAttributeString("n", l.Count.ToString()); foreach (var i in l) { x.WriteStartElement("I"); Value(i); x.WriteEndElement(); } break;
                case Dictionary<string, object> d: Fields(d); break;
                default: x.WriteAttributeString("v", Txt(v)); break;
            }
        }
        void Fields(Dictionary<string, object> d) { foreach (var (k, v) in d) { x.WriteStartElement("F"); x.WriteAttributeString("k", k); Value(v); x.WriteEndElement(); } }
        void Node(Obj o)
        {
            var g = GameObj(o); var t = Trans(g);
            x.WriteStartElement("Node"); x.WriteAttributeString("name", g.name); if (!g.active) x.WriteAttributeString("off", "1");
            x.WriteAttributeString("pos", Txt(t.pos)); x.WriteAttributeString("rot", Txt(t.rot)); x.WriteAttributeString("scale", Txt(t.scale));
            foreach (var c in g.comps.Select(c => c.Get()).Where(c => c?.cls == 114))
            {
                var r = c.Reader(); r.P(); bool on = r.Bool(); var (type, name) = Script(r.P()); r.Str();
                x.WriteStartElement("C"); x.WriteAttributeString("type", name); if (!on) x.WriteAttributeString("off", "1");
                var v = new Dictionary<string, object>();
                if (type != null) { try { r.Fields(type, v, 0); } catch (Exception e) { Console.WriteLine("  " + name + ": " + e.Message); } Fields(v); }
                x.WriteEndElement();
            }
            foreach (var c in t.children) Node(GoOf(c));
            x.WriteEndElement();
        }
        Node(rootObject);
    }

    static void WriteAtlasFile(Obj o, string name, string folder)
    {
        var r = o.Reader(); r.P(); r.Bool(); var type = Script(r.P()).type; r.Str();
        var v = new Dictionary<string, object>(); r.Fields(type, v, 0);
        if (name != "Ingame")
        {
            var (w, h, pixels) = Texture(MainTexture(((PPtr)v["m_Material"]).Get()));
            SavePng(Path.Combine(folder, name + ".png"), w, h, pixels);
        }
        File.WriteAllLines(Path.Combine(folder, name + ".txt"), ((List<object>)v["m_Sprites"]).Cast<Dictionary<string, object>>().Select(s => s["m_Name"] + "\t" + Txt(s["m_AtlasRegion"]) + "\t" + Txt(s["m_Border"])));
    }
}
