using System.Text.Json;
using System.Text.RegularExpressions;

namespace CSLPanelViewer;

/// <summary>A value that can be changed in the window, with an example to start from.</summary>
public class Field { public string key { get; set; } = ""; public string label { get; set; } = ""; public string example { get; set; } = ""; public string hint { get; set; } = ""; }

public class Panel
{
    public string title { get; set; } = "";
    public string fixedArgs { get; set; } = "";
    public Field[] fields { get; set; } = [];
    public bool startMod { get; set; }      // the mod is switched on and the city loaded, as in the game, before the panel is opened

    public bool InGameScenario;     // opened by Scenarios/Game instead of the mod's own scenario
    public bool OfGame;
    public string Variant = "";     // one kind of what the panel can show, from Scenarios/Shared/Variants.cs
    public List<Panel> Variants = [];
}

public static class GamePanels
{
    /// <summary>The game's panels, each with its variants.</summary>
    public static List<Panel> All()
    {
        if (!File.Exists(App.PanelList)) return [];
        var list = File.ReadAllLines(App.PanelList).Where(l => l.Trim().Length > 0).Select(l => new Panel { title = l.Trim(), fixedArgs = "panel=" + l.Trim(), InGameScenario = true, OfGame = true }).ToList();
        string text; try { text = File.ReadAllText(Path.Combine(App.Scenarios, "Shared", "Variants.cs")); } catch (IOException) { return list; }
        foreach (Match m in Regex.Matches(text, @"^\s*V\(""(\w+)"",\s*""([^""]+)""", RegexOptions.Multiline))
        {
            var (name, variant) = (m.Groups[1].Value, m.Groups[2].Value);
            list.Find(p => p.title == name)?.Variants.Add(new Panel { title = name + " - " + variant, Variant = variant, fixedArgs = "panel=" + name + ";variant=" + variant, InGameScenario = true, OfGame = true });
        }
        return list;
    }
}

/// <summary>One mod: a folder in Scenarios with a panels.json. A Scenario.cs is only needed for panels that need data of their own.</summary>
public class Mod
{
    public string title { get; set; } = "";
    public string modProject { get; set; } = "";
    public string modDll { get; set; } = "";
    public string[] extraDlls { get; set; } = [];
    public Panel[] panels { get; set; } = [];
    public bool onlyThesePanels { get; set; }       // the other panel classes in the source are not listed, when they show nothing by themselves

    public string Folder;
    public string Root => Path.Combine(App.Scenarios, Folder);
    public string Output => Path.Combine(App.Live, Folder);
    public string Project => Full(modProject);
    public string ProjectDir => Path.GetDirectoryName(Project);
    public string Dll => Path.Combine(Output, "mod", modDll.Length > 0 ? modDll : Path.GetFileNameWithoutExtension(modProject) + ".dll");
    public string Scenario => Directory.GetFiles(Root, "*.csproj").FirstOrDefault();
    public string ScenarioDll => Path.Combine(Output, "scenario", Path.GetFileNameWithoutExtension(Scenario) + ".dll");
    public string Full(string path) => (Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(Root, path))).Replace('/', '\\');
    public override string ToString() => title;

    public static List<Mod> All(out string problem)
    {
        var all = new List<Mod>(); problem = null;
        foreach (var file in Directory.GetDirectories(App.Scenarios).Select(d => Path.Combine(d, "panels.json")).Where(File.Exists))
            try
            {
                var mod = JsonSerializer.Deserialize<Mod>(File.ReadAllText(file), App.Json);
                mod.Folder = Path.GetFileName(Path.GetDirectoryName(file));
                if (mod.title.Length == 0) mod.title = mod.Folder;
                all.Add(mod);
            }
            catch (Exception e) { problem = "Cannot read " + file + ": " + e.Message; }
        return all.OrderBy(m => m.title).ToList();
    }

    /// <summary>The panels in panels.json, then the other panel classes that the source has.</summary>
    public List<Panel> AllPanels()
    {
        var list = new List<Panel>(panels);
        // without a Scenario.cs of its own, the general one opens the panels
        if (Scenario == null) foreach (var p in list) p.InGameScenario = true;
        if (Scenario != null && !onlyThesePanels && Directory.Exists(ProjectDir))      // without a Scenario.cs the mod's own panels would have no data, so they are not listed
            foreach (var name in FindPanels(ProjectDir).Where(n => !panels.Any(p => p.fixedArgs == "class=" + n)))
                list.Add(new Panel { title = name[(name.LastIndexOf('.') + 1)..], fixedArgs = "class=" + name, InGameScenario = true });
        return list;
    }

    public static string Add(string project, out string folder)
    {
        folder = Path.GetFileNameWithoutExtension(project);
        var target = Path.Combine(App.Scenarios, folder);
        if (File.Exists(Path.Combine(target, "panels.json"))) return folder + " is already in the list.";
        var assembly = Regex.Match(File.ReadAllText(project), "<AssemblyName>([^<$]+)</AssemblyName>");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "panels.json"), JsonSerializer.Serialize(new
        {
            title = folder, modProject = project.Replace('\\', '/'), modDll = (assembly.Success ? assembly.Groups[1].Value.Trim() : folder) + ".dll",
            extraDlls = Array.Empty<string>(), panels = Array.Empty<object>()
        }, App.Json));
        return null;
    }

    /// <summary>Gives the mod its own Scenario.cs, for panels that need data.</summary>
    public void AddScenario()
    {
        var template = Path.Combine(App.Scenarios, "Template");
        File.Copy(Path.Combine(template, "Scenario.cs"), Path.Combine(Root, "Scenario.cs"));
        File.Copy(Path.Combine(template, "Scenario.csproj"), Path.Combine(Root, Folder + "Scenario.csproj"));
    }

    /// <summary>Full names of the classes that derive from UIPanel, directly or through another class of the mod.</summary>
    static List<string> FindPanels(string root)
    {
        Dictionary<string, string> parents = [], full = []; HashSet<string> isAbstract = [];
        foreach (var file in App.SourceFiles(root).Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            string text; try { text = File.ReadAllText(file); } catch (IOException) { continue; }
            var space = Regex.Match(text, @"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline);
            foreach (Match m in Regex.Matches(text, @"^[ \t]*((?:(?:public|internal|sealed|abstract|partial)\s+)*)class\s+(\w+)\s*:\s*([\w.]+)", RegexOptions.Multiline))
            {
                var name = m.Groups[2].Value;
                if (!parents.TryAdd(name, m.Groups[3].Value[(m.Groups[3].Value.LastIndexOf('.') + 1)..])) continue;
                full[name] = space.Success ? space.Groups[1].Value + "." + name : name;
                if (m.Groups[1].Value.Contains("abstract")) isAbstract.Add(name);
            }
        }
        var found = new List<string>();
        foreach (var name in parents.Keys.Where(n => !isAbstract.Contains(n)))
        {
            var up = name; for (int i = 0; i < 10 && parents.ContainsKey(up); i++) up = parents[up];
            if (up is "UIPanel" or "UIScrollablePanel") found.Add(full[name]);
        }
        found.Sort(StringComparer.Ordinal);
        return found;
    }
}

/// <summary>What the program remembers, in Scenarios/live/viewer.json.</summary>
public class Settings
{
    public string managed { get; set; } = "";
    public string gameStamp { get; set; } = "";
    public string roadStamp { get; set; } = "";
    public string mod { get; set; } = "";
    public string panel { get; set; } = "";
    public bool showMod { get; set; } = true;
    public bool keepSpare { get; set; }        // off: the second view could stop the clicks in the panel from arriving
    public string[] also { get; set; } = [];       // folders of the mods that are loaded next to the one that is chosen
    public Dictionary<string, string> values { get; set; } = [];      // "folder/panel/key", only what differs from the example

    static string FilePath => Path.Combine(App.Live, "viewer.json");
    public static Settings Load() { try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), App.Json); } catch { return new Settings(); } }
    public void Save() { Directory.CreateDirectory(App.Live); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, App.Json)); }
}
