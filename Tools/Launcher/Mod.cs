using System.Text.Json;
using System.Text.RegularExpressions;

namespace CSLPanelViewer;

/// <summary>One mod: a folder in Scenarios with a panels.json. A Scenario.cs is only needed for panels that need data of their own.
/// The names with a small letter are those in panels.json.</summary>
public class Mod
{
    public string title { get; set; } = "";
    public string modProject { get; set; } = "";
    public string modDll { get; set; } = "";
    public string[] extraDlls { get; set; } = [];
    public Panel[] panels { get; set; } = [];

    /// <summary>The other panel classes in the source are not listed, when they show nothing by themselves.</summary>
    public bool onlyThesePanels { get; set; }

    public string Folder;
    public string Root => Path.Combine(App.Scenarios, Folder);
    public string Output => Path.Combine(App.Live, Folder);
    public string Project => Full(modProject);
    public string ProjectDir => Path.GetDirectoryName(Project);
    public string Dll => Path.Combine(Output, "mod", modDll.Length > 0 ? modDll : Path.GetFileNameWithoutExtension(modProject) + ".dll");

    /// <summary>The project of the mod's own scenario, or null.</summary>
    public string Scenario => Directory.GetFiles(Root, "*.csproj").FirstOrDefault();

    public string ScenarioDll => Path.Combine(Output, "scenario", Path.GetFileNameWithoutExtension(Scenario) + ".dll");

    public string Full(string path) => Path.GetFullPath(path, Root);

    public override string ToString() => title;

    public static List<Mod> All(out string problem)
    {
        problem = null;
        var mods = new List<Mod>();
        foreach (var file in Directory.GetDirectories(App.Scenarios).Select(d => Path.Combine(d, "panels.json")).Where(File.Exists))
            try
            {
                var mod = JsonSerializer.Deserialize<Mod>(File.ReadAllText(file), App.Json);
                mod.Folder = Path.GetFileName(Path.GetDirectoryName(file));
                if (mod.title.Length == 0) mod.title = mod.Folder;
                mods.Add(mod);
            }
            catch (Exception e)
            {
                problem = "Cannot read " + file + ": " + e.Message;
            }
        return mods.OrderBy(m => m.title).ToList();
    }

    /// <summary>Makes the folder for a mod. Returns what is wrong, or null.</summary>
    public static string Add(string project, out string folder)
    {
        folder = Path.GetFileNameWithoutExtension(project);
        var target = Path.Combine(App.Scenarios, folder);
        if (File.Exists(Path.Combine(target, "panels.json"))) return folder + " is already in the list.";
        var assembly = Regex.Match(File.ReadAllText(project), "<AssemblyName>([^<$]+)</AssemblyName>");
        var name = assembly.Success ? assembly.Groups[1].Value.Trim() : folder;
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "panels.json"), JsonSerializer.Serialize(new
        {
            title = folder,
            modProject = project.Replace('\\', '/'),
            modDll = name + ".dll",
            extraDlls = Array.Empty<string>(),
            panels = Array.Empty<object>(),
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

    /// <summary>The panels in panels.json, then the other panel classes that the source has.</summary>
    public List<Panel> AllPanels()
    {
        var list = new List<Panel>(panels);
        if (Scenario == null)
        {
            // the general scenario opens the panels. The other classes would have no data there, so they are not listed
            foreach (var panel in list) panel.InGameScenario = true;
            return list;
        }
        if (onlyThesePanels || !Directory.Exists(ProjectDir)) return list;
        foreach (var name in PanelClasses.In(ProjectDir).Where(n => !panels.Any(p => p.fixedArgs == "class=" + n)))
            list.Add(new Panel { title = name[(name.LastIndexOf('.') + 1)..], fixedArgs = "class=" + name, InGameScenario = true });
        return list;
    }
}
