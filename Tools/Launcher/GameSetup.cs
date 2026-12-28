using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CSLPanelViewer;

/// <summary>Finds the player's game and copies out of it what the program needs.</summary>
static class GameSetup
{
    /// <summary>The package has none of these: they come from the player's own game. Tools/make-package.ps1 has the same list.</summary>
    static readonly string[] fromGame =
    [
        "ColossalManaged.dll", "ICities.dll", "UnityEngine.dll", "UnityEngine.Networking.dll", "UnityEngine.UI.dll",
        "mscorlib.dll", "System.dll", "System.Core.dll", "System.Xml.dll", "System.Configuration.dll", "System.Security.dll",
        "Mono.Posix.dll", "Mono.Security.dll",
    ];

    /// <summary>The game's Managed folder in one of Steam's libraries, or null.</summary>
    public static string FindGame()
    {
        const string game = @"steamapps\common\Cities_Skylines\Cities_Data\Managed";
        return SteamLibraries().Select(l => Path.GetFullPath(Path.Combine(l, game))).FirstOrDefault(IsGame);
    }

    static IEnumerable<string> SteamLibraries()
    {
        var steams = new[]
        {
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null),
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null),
        };
        foreach (var steam in steams.OfType<string>())
        {
            yield return steam;
            var list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(list)) continue;
            foreach (Match library in Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\""))
                yield return library.Groups[1].Value.Replace(@"\\", @"\");
        }
    }

    public static bool IsGame(string managed) =>
        !string.IsNullOrEmpty(managed)
            && File.Exists(Path.Combine(managed, "Assembly-CSharp.dll"))
            && File.Exists(Path.Combine(managed, "ColossalManaged.dll"));

    /// <summary>Another text after each update of the game.</summary>
    static string GameStamp(string managed)
    {
        var files = new[] { "Assembly-CSharp.dll", "ColossalManaged.dll" }.Select(f => new FileInfo(Path.Combine(managed, f)));
        return string.Join("|", files.Select(f => f.Length + "-" + f.LastWriteTimeUtc.Ticks));
    }

    public static bool IsDone(Settings settings) =>
        settings.gameStamp == GameStamp(settings.managed) && File.Exists(App.PanelList) && File.Exists(App.GameScenario)
        && File.Exists(Path.Combine(App.ViewerManaged, "ColossalManaged.dll"));

    /// <summary>Copies what the program needs out of the player's own game. Returns an error, or null.</summary>
    public static async Task<string> Run(Settings settings, Action<string> say)
    {
        say("Copying the game's UI library...");
        CopyLibraries(settings.managed);
        Directory.CreateDirectory(App.Live);
        File.WriteAllText(App.GameProps,
            "<Project><PropertyGroup><Managed>" + SecurityElement.Escape(settings.managed) + "</Managed></PropertyGroup></Project>");

        say("Reading the game's panels, sprites and settings. This takes about half a minute, and is only needed once...");
        var (ok, log) = await RunPanelReader($"--game-ui \"{Path.GetDirectoryName(settings.managed)}\" GameUI GameUI\\fonts");
        if (!ok || !File.Exists(App.PanelList)) return "The game's UI could not be read.\r\n\r\n" + log;
        FillFonts();

        say("Building the sample city...");
        var error = await Builder.BuildGame();
        if (error != null) return error;
        settings.gameStamp = GameStamp(settings.managed);
        settings.roadStamp = settings.gameStamp;
        settings.Save();
        return null;
    }

    /// <summary>Copies set up by an older version have no road for the sample junction yet.
    /// Tried once; without it the junction is plain grey.</summary>
    public static async Task ReadRoad(Settings settings, Action<string> say)
    {
        if (settings.roadStamp == settings.gameStamp || File.Exists(Path.Combine(App.GameUI, "road", "road.txt"))) return;
        say("Reading a road from the game, for the sample junction. This is only needed once...");
        await RunPanelReader($"\"{Path.GetDirectoryName(settings.managed)}\" --road GameUI\\road");
        settings.roadStamp = settings.gameStamp;
        settings.Save();
    }

    static Task<(bool ok, string log)> RunPanelReader(string args) =>
        Builder.Run("dotnet", $"run --project \"{Path.Combine(App.Root, "Tools", "PanelReader")}\" -- {args}");

    static void CopyLibraries(string managed)
    {
        foreach (var dll in fromGame) File.Copy(Path.Combine(managed, dll), Path.Combine(App.ViewerManaged, dll), true);
        var gameData = Path.GetDirectoryName(managed);
        var others = Directory.GetFiles(Path.Combine(gameData, "Mono"), "*", SearchOption.AllDirectories)
            .Append(Path.Combine(gameData, "Resources", "unity default resources"));
        foreach (var file in others)
        {
            var copy = Path.Combine(App.ViewerData, Path.GetRelativePath(gameData, file));
            if (File.Exists(copy)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(copy));
            File.Copy(file, copy);
        }
    }

    /// <summary>In the package, the viewer's two fonts are empty places of the right size, which begin with their name.
    /// The game's own are put there.</summary>
    static void FillFonts()
    {
        var file = Path.Combine(App.ViewerData, "resources.assets");
        var data = File.ReadAllBytes(file);
        bool changed = false;
        foreach (var name in new[] { "OpenSans-Regular", "OpenSans-Semibold" })
        {
            int at = data.AsSpan().IndexOf(Encoding.ASCII.GetBytes("CSL-FONT:" + name + "\n"));
            if (at < 4) continue;      // filled already, or a viewer that was built without fonts
            var font = File.ReadAllBytes(Path.Combine(App.GameUI, "fonts", name + ".ttf"));
            int room = BitConverter.ToInt32(data, at - 4);
            if (font.Length > room)
                throw new InvalidDataException("The font " + name + " of this version of the game does not fit in the viewer.");
            Array.Clear(data, at, room);
            font.CopyTo(data, at);
            changed = true;
        }
        if (changed) File.WriteAllBytes(file, data);
    }
}
