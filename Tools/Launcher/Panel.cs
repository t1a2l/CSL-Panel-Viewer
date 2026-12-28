using System.Text.RegularExpressions;

namespace CSLPanelViewer;

/// <summary>A value that can be changed in the window, with an example to start from. The names are those in panels.json.</summary>
public class Field
{
    public string key { get; set; } = "";
    public string label { get; set; } = "";
    public string example { get; set; } = "";
    public string hint { get; set; } = "";
}

/// <summary>One entry in the list of panels. The names with a small letter are those in panels.json.</summary>
public class Panel
{
    public string title { get; set; } = "";
    public string fixedArgs { get; set; } = "";
    public Field[] fields { get; set; } = [];

    /// <summary>The mod is switched on and the city loaded, as in the game, before the panel is opened.</summary>
    public bool startMod { get; set; }

    /// <summary>Opened by Scenarios/Game instead of the mod's own scenario.</summary>
    public bool InGameScenario;

    public bool OfGame;

    /// <summary>One kind of what the panel can show, from Scenarios/Shared/Variants.cs.</summary>
    public string Variant = "";

    public List<Panel> Variants = [];

    /// <summary>The game's panels, each with its variants.</summary>
    public static List<Panel> AllOfGame()
    {
        if (!File.Exists(App.PanelList)) return [];
        var names = File.ReadAllLines(App.PanelList).Select(l => l.Trim()).Where(l => l.Length > 0);
        var panels = names.Select(n => new Panel { title = n, fixedArgs = "panel=" + n, InGameScenario = true, OfGame = true }).ToList();
        string source;
        try
        {
            source = File.ReadAllText(Path.Combine(App.Scenarios, "Shared", "Variants.cs"));
        }
        catch (IOException)
        {
            return panels;      // the editor is saving it: the list is read again after that
        }
        foreach (Match line in Regex.Matches(source, @"^\s*V\(""(\w+)"",\s*""([^""]+)""", RegexOptions.Multiline))
        {
            var (name, variant) = (line.Groups[1].Value, line.Groups[2].Value);
            panels.Find(p => p.title == name)?.Variants.Add(new Panel
            {
                title = name + " - " + variant,
                Variant = variant,
                fixedArgs = "panel=" + name + ";variant=" + variant,
                InGameScenario = true,
                OfGame = true,
            });
        }
        return panels;
    }
}
