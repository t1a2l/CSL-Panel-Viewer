using System.Text;
using System.Xml;

namespace PanelReader;

/// <summary>The game's sprite atlases: a picture for each, and a list of where the sprites are in it.</summary>
static class SpriteSheets
{
    /// <summary>The one that nearly all panels use.</summary>
    public const string Main = "Ingame";

    const string MainPicture = "atlas0.png";

    /// <summary>Adds the sprites of the main atlas to ui.xml, and writes its picture beside it.</summary>
    public static void WriteMain(XmlElement root, string folder)
    {
        var atlas = BehaviourData.AllIn("sharedassets6.assets").FirstOrDefault(b => b.name == Main && b.Type?.Name == "UITextureAtlas");
        if (atlas == null) throw new Exception("The game's sprite atlas was not found in sharedassets6.assets.");
        var fields = atlas.Fields();

        var list = UiXml.Add(UiXml.Add(root, "Atlases"), "Atlas", ("id", "atlas0"), ("name", Main), ("texture", MainPicture));
        int count = 0;
        foreach (var sprite in Sprites(fields))
        {
            UiXml.Add(list, "Sprite", ("name", sprite.name), ("region", sprite.region), ("border", sprite.border));
            count++;
        }

        var picture = PictureOf(fields);
        picture.SavePng(Path.Combine(folder, MainPicture));
        Console.WriteLine($"atlas: {count} sprites, {picture.Width} x {picture.Height}");
    }

    /// <summary>Writes the list of sprites, and the picture unless it is the main atlas, which has one already.</summary>
    public static void Write(UnityObject source, string name, string folder)
    {
        var fields = new BehaviourData(source).Fields();
        if (name != Main) PictureOf(fields).SavePng(Path.Combine(folder, name + ".png"));
        var lines = Sprites(fields).Select(s => s.name + "\t" + s.region + "\t" + s.border);
        File.WriteAllLines(Path.Combine(folder, name + ".txt"), lines);
    }

    /// <summary>The picture of a material: the texture that it calls _MainTex.</summary>
    public static Picture MainPictureOf(UnityObject material)
    {
        // After the name follow the file and the id of the texture.
        byte[] stored = material.AllBytes(), name = Encoding.ASCII.GetBytes("_MainTex");
        int at = stored.AsSpan().IndexOf(name) + name.Length;
        var texture = new Pointer(material.file, BitConverter.ToInt32(stored, at), BitConverter.ToInt64(stored, at + 4));
        return Picture.Read(texture.Target());
    }

    static Picture PictureOf(Dictionary<string, object> atlasFields) => MainPictureOf(((Pointer)atlasFields["m_Material"]).Target());

    static IEnumerable<(string name, string region, string border)> Sprites(Dictionary<string, object> atlasFields) =>
        from Dictionary<string, object> sprite in (List<object>)atlasFields["m_Sprites"]
        select ((string)sprite["m_Name"], ValueText.Of(sprite["m_AtlasRegion"]), ValueText.Of(sprite["m_Border"]));
}
