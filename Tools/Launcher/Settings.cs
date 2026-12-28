using System.Text.Json;

namespace CSLPanelViewer;

/// <summary>What the program remembers, in Scenarios/live/viewer.json. The names are those in the file.</summary>
public class Settings
{
    public string managed { get; set; } = "";
    public string gameStamp { get; set; } = "";
    public string roadStamp { get; set; } = "";
    public string mod { get; set; } = "";
    public string panel { get; set; } = "";
    public bool showMod { get; set; } = true;

    /// <summary>Off: the second view could stop the clicks in the panel from arriving.</summary>
    public bool keepSpare { get; set; }

    /// <summary>Folders of the mods that are loaded next to the one that is chosen.</summary>
    public string[] also { get; set; } = [];

    /// <summary>By "folder/panel/key", only what differs from the example.</summary>
    public Dictionary<string, string> values { get; set; } = [];

    static string FilePath => Path.Combine(App.Live, "viewer.json");

    public static Settings Load()
    {
        if (!File.Exists(FilePath)) return new Settings();
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), App.Json);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new Settings();      // nothing in it is worth keeping the program from starting
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(App.Live);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, App.Json));
    }
}
