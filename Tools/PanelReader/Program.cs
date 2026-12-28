// Reads UI panels straight from the files of Cities: Skylines (Unity 5.6.7), without starting the game.
//
// PanelReader --game-ui <Cities_Data folder> <output folder> <font folder> [Role=GameObjectName ...]     what Setup in the tool runs
// PanelReader <Cities_Data folder> <output xml> <atlas id> Role=GameObjectName ...                       only these panels, as xml
// PanelReader <Cities_Data folder> --list <text>                                                         names of objects that contain the text
// PanelReader <Cities_Data folder> --road <output folder>                                                only the sample road
using System.Xml;

namespace PanelReader;

static class Program
{
    const string PanelFile = "sharedassets9.assets";
    const string SampleRoad = "Medium Road";

    // The panels that mods copy, as Role=GameObjectName. A scenario opens them by their role.
    static readonly string[] gameUi =
    {
        "FactoryPanel=UniqueFactoryWorldInfoPanel",
        "InputResourceTemplate=UniqueFactoryInputResource",
        "VariationPanel=VariationPanel",
        "ServicePanel=CityServiceWorldInfoPanel",
        "WarehousePanel=WarehouseWorldInfoPanel",
        "IndustryPanel=IndustryWorldInfoPanel",
        "TouristPanel=TouristWorldInfoPanel",
        "CitizenPanel=CitizenWorldInfoPanel"
    };

    static int Main(string[] args)
    {
        if (args.Length > 3 && args[0] == "--game-ui")
        {
            GameFiles.UseGame(args[1]);
            return ReadGameUi(args[2], args[3], gameUi.Concat(args.Skip(4)));
        }

        GameFiles.UseGame(args[0]);
        switch (args[1])
        {
            case "--road":
                RoadFiles.Write(SampleRoad, args[2]);
                return 0;
            case "--list":
                ListObjects(args[2]);
                return 0;
        }

        var ui = new UiXml(atlasId: args[2]);
        if (!AddPanels(ui, args.Skip(3))) return 1;
        Save(ui, args[1]);
        return 0;
    }

    /// <summary>Everything that the tool needs from the game.</summary>
    static int ReadGameUi(string folder, string fontFolder, IEnumerable<string> panels)
    {
        Directory.CreateDirectory(folder);
        var ui = new UiXml(atlasId: "atlas0");
        if (!AddPanels(ui, panels)) return 1;

        SpriteSheets.WriteMain(ui.Root, folder);
        try
        {
            RoadFiles.Write(SampleRoad, Path.Combine(folder, "road"));
        }
        catch (Exception e)
        {
            Console.WriteLine("The road could not be read: " + e.Message);
        }
        PrefabFiles.WriteAll(folder);
        Fonts.Write(fontFolder);
        Save(ui, Path.Combine(folder, "ui.xml"));
        return 0;
    }

    /// <summary>Adds each "Role=GameObjectName" to the xml. False when the game has no object with that name.</summary>
    static bool AddPanels(UiXml ui, IEnumerable<string> panels)
    {
        var objects = NamedObjects();
        foreach (var panel in panels)
        {
            var parts = panel.Split('=');
            string role = parts[0], name = parts[1];
            var found = objects.Where(o => o.data.name == name).ToList();
            if (found.Count == 0)
            {
                Console.WriteLine(name + " was not found in the game.");
                return false;
            }
            Console.WriteLine(name + ": " + found.Count + " found");
            ui.AddHierarchy(role, found[0].source);
        }
        return true;
    }

    static void Save(UiXml ui, string file)
    {
        ui.Document.Save(file);
        var atlases = string.Join(", ", ui.AtlasUses.Select(use => use.Key + " x" + use.Value));
        Console.WriteLine($"behaviours read {ui.ReadCompletely}, size mismatch {ui.ReadWrongly}, atlases: {atlases}");
        foreach (var problem in ui.Problems) Console.WriteLine("  mismatch " + problem);
    }

    static void ListObjects(string text)
    {
        foreach (var (_, data) in NamedObjects().Where(o => o.data.name.Contains(text)))
        {
            bool isRoot = TransformData.Of(data).parent.IsNull;
            Console.WriteLine(data.name + "  parent=" + isRoot);
        }
    }

    static List<(UnityObject source, GameObjectData data)> NamedObjects() =>
        GameFiles.Open(PanelFile).Objects(UnityClass.GameObject).Select(o => (o, GameObjectData.Read(o))).ToList();
}
