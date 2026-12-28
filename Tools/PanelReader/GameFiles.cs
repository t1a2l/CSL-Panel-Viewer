using System.Reflection;

namespace PanelReader;

/// <summary>The files of the game, each read once when something in it is asked for, and the classes in the game's DLLs.</summary>
static class GameFiles
{
    static readonly Dictionary<string, UnityFile> opened = new(StringComparer.OrdinalIgnoreCase);
    static Assembly[] assemblies;

    /// <summary>The game's Cities_Data folder.</summary>
    public static string DataFolder { get; private set; }

    public static void UseGame(string dataFolder)
    {
        DataFolder = dataFolder;
        var managed = Path.Combine(dataFolder, "Managed");
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
        {
            var file = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        assemblies = new[] { "ColossalManaged", "Assembly-CSharp", "UnityEngine" }
            .Select(name => Assembly.LoadFrom(Path.Combine(managed, name + ".dll")))
            .ToArray();
    }

    public static UnityFile Open(string name)
    {
        name = Path.GetFileName(name);
        if (!opened.TryGetValue(name, out var file))
        {
            var path = Path.Combine(DataFolder, name);
            if (!File.Exists(path)) path = Path.Combine(DataFolder, "Resources", name);
            opened[name] = file = new UnityFile(path);
        }
        return file;
    }

    public static Type FindType(string fullName) => assemblies.Select(a => a.GetType(fullName)).FirstOrDefault(t => t != null);
}
