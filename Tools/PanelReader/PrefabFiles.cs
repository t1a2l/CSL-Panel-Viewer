using System.Xml;

namespace PanelReader;

/// <summary>Copies the game's own panels with everything that Unity stored in them, so that the viewer can make them again with their own
/// scripts.</summary>
static class PrefabFiles
{
    /// <summary>One file for each panel that the game can open in a city, the parts and settings that they need, and the pictures that they
    /// use.</summary>
    public static void WriteAll(string folder)
    {
        var usedAtlases = new Dictionary<string, UnityObject>();
        var names = WritePanels(Path.Combine(folder, "panels"), usedAtlases);
        WriteTemplates(Path.Combine(folder, "templates"), usedAtlases);
        WriteProperties(Path.Combine(folder, "properties"), usedAtlases);
        WriteAtlases(Path.Combine(folder, "atlases"), usedAtlases);
        Console.WriteLine(names.Count + " game panels, " + usedAtlases.Count + " sprite sheets");
    }

    static List<string> WritePanels(string folder, Dictionary<string, UnityObject> usedAtlases)
    {
        Directory.CreateDirectory(folder);
        var names = new List<string>();
        foreach (var library in BehaviourData.AllIn("sharedassets9.assets").Where(b => b.ClassName == "ColossalFramework.UI.UIDynamicPanels"))
        {
            foreach (Dictionary<string, object> entry in (List<object>)library.Fields()["m_DynamicPanels"])
            {
                var name = (string)entry["m_Name"];
                var panel = ((Pointer)entry["m_PanelRoot"]).Target();
                if (panel == null) continue;
                try
                {
                    WritePrefab(TransformData.GameObjectOf(panel), Path.Combine(folder, name + ".xml"), usedAtlases);
                    names.Add(name);
                }
                catch (Exception e)
                {
                    Console.WriteLine(name + " could not be read: " + e.Message);
                }
            }
        }
        names.Sort(StringComparer.Ordinal);
        File.WriteAllLines(Path.Combine(folder, "list.txt"), names);
        return names;
    }

    /// <summary>The small parts that panels copy, for example for each row of a list.</summary>
    static void WriteTemplates(string folder, Dictionary<string, UnityObject> usedAtlases)
    {
        Directory.CreateDirectory(folder);
        var written = new HashSet<string>();
        foreach (var file in new[] { "sharedassets9.assets", "level9", "sharedassets6.assets" })
        {
            foreach (var template in BehaviourData.AllIn(file).Where(b => b.ClassName == "ColossalFramework.UI.UITemplate"))
            {
                var root = template.GameObject;
                string name = GameObjectData.Read(root).name;
                if (written.Add(name)) WritePrefab(root, Path.Combine(folder, name + ".xml"), usedAtlases);
            }
        }
    }

    /// <summary>The game's own settings: park levels, line colors, prices and so on (of the Sunny maps).</summary>
    static void WriteProperties(string folder, Dictionary<string, UnityObject> usedAtlases)
    {
        Directory.CreateDirectory(folder);
        foreach (var settings in BehaviourData.AllIn("level12").Where(b => b.ClassName.EndsWith("Properties")))
            WritePrefab(settings.GameObject, Path.Combine(folder, settings.ClassName + ".xml"), usedAtlases);
    }

    static void WriteAtlases(string folder, Dictionary<string, UnityObject> usedAtlases)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, atlas) in usedAtlases)
        {
            try
            {
                SpriteSheets.Write(atlas, name, folder);
            }
            catch (Exception e)
            {
                Console.WriteLine("sprites " + name + " could not be read: " + e.Message);
            }
        }
    }

    static void WritePrefab(UnityObject root, string file, Dictionary<string, UnityObject> usedAtlases)
    {
        using var xml = XmlWriter.Create(file, new XmlWriterSettings { Indent = true, IndentChars = " ", CheckCharacters = false });
        new PrefabWriter(xml, usedAtlases).Write(root);
    }
}

/// <summary>
/// Writes one object with its children: Node for a GameObject, C for a component, F for a field, I for an item of a list.
/// GamePanelLoader in the viewer reads them back.
/// </summary>
class PrefabWriter
{
    readonly XmlWriter xml;
    readonly Dictionary<string, UnityObject> usedAtlases;

    /// <summary>What the objects inside this prefab are called: "0/2" is the third child of the root, "0/2:1" its second script, "0/2:t" its
    /// transform.</summary>
    readonly Dictionary<(UnityFile, long), string> ids = new();

    public PrefabWriter(XmlWriter xml, Dictionary<string, UnityObject> usedAtlases)
    {
        this.xml = xml;
        this.usedAtlases = usedAtlases;
    }

    public void Write(UnityObject root)
    {
        NameObjects(root, "0");
        WriteNode(root);
    }

    void NameObjects(UnityObject source, string id)
    {
        ids[(source.file, source.id)] = id;
        var data = GameObjectData.Read(source);
        int script = 0;
        foreach (var component in data.Components())
        {
            bool isScript = component.unityClass == UnityClass.MonoBehaviour;
            ids[(component.file, component.id)] = isScript ? id + ":" + script++ : id + ":t";
        }

        int child = 0;
        foreach (var childObject in TransformData.Of(data).Children()) NameObjects(childObject, id + "/" + child++);
    }

    void WriteNode(UnityObject source)
    {
        var data = GameObjectData.Read(source);
        var transform = TransformData.Of(data);
        xml.WriteStartElement("Node");
        xml.WriteAttributeString("name", data.name);
        if (!data.active) xml.WriteAttributeString("off", "1");
        xml.WriteAttributeString("pos", ValueText.Of(transform.position));
        xml.WriteAttributeString("rot", ValueText.Of(transform.rotation));
        xml.WriteAttributeString("scale", ValueText.Of(transform.scale));
        foreach (var component in data.Behaviours()) WriteComponent(new BehaviourData(component));
        foreach (var child in transform.Children()) WriteNode(child);
        xml.WriteEndElement();
    }

    void WriteComponent(BehaviourData component)
    {
        xml.WriteStartElement("C");
        xml.WriteAttributeString("type", component.ClassName);
        if (!component.enabled) xml.WriteAttributeString("off", "1");
        if (component.Type != null)
        {
            var fields = new Dictionary<string, object>();
            try
            {
                component.ReadFields(fields);
            }
            catch (Exception e)
            {
                Console.WriteLine("  " + component.ClassName + ": " + e.Message);
            }
            WriteFields(fields);
        }
        xml.WriteEndElement();
    }

    void WriteFields(Dictionary<string, object> fields)
    {
        foreach (var (name, value) in fields)
        {
            xml.WriteStartElement("F");
            xml.WriteAttributeString("k", name);
            WriteValue(value);
            xml.WriteEndElement();
        }
    }

    void WriteValue(object value)
    {
        switch (value)
        {
            case null:
                break;
            case Pointer pointer:
                WriteLink(pointer.Target());
                break;
            case List<object> list:
                xml.WriteAttributeString("n", list.Count.ToString());
                foreach (var item in list)
                {
                    xml.WriteStartElement("I");
                    WriteValue(item);
                    xml.WriteEndElement();
                }
                break;
            case Dictionary<string, object> fields:
                WriteFields(fields);
                break;
            default:
                xml.WriteAttributeString("v", ValueText.Of(value));
                break;
        }
    }

    /// <summary>A link inside the prefab, or the name of the atlas or font outside of it. Other links are left out.</summary>
    void WriteLink(UnityObject target)
    {
        if (target == null) return;
        if (ids.TryGetValue((target.file, target.id), out var id))
        {
            xml.WriteAttributeString("ref", id);
            return;
        }
        if (target.unityClass != UnityClass.MonoBehaviour) return;

        var asset = new BehaviourData(target);
        switch (asset.ClassName)
        {
            case "ColossalFramework.UI.UITextureAtlas":
                usedAtlases[asset.name] = target;
                xml.WriteAttributeString("atlas", asset.name);
                break;
            case "ColossalFramework.UI.UIDynamicFont":
                xml.WriteAttributeString("font", asset.name);
                break;
        }
    }
}
