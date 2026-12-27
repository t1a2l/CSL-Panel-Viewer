using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CSLPanelViewer;

public static class App
{
    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static readonly string Root = FindRoot();
    public static string Scenarios => Path.Combine(Root, "Scenarios");
    public static string Live => Path.Combine(Scenarios, "live");
    public static string Viewer => Path.Combine(Root, "Viewer", "Viewer.exe");
    public static string ViewerManaged => Path.Combine(Root, "Viewer", "Viewer_Data", "Managed");
    public static string UiXml => Path.Combine(Root, "GameUI", "ui.xml");
    public static string PanelList => Path.Combine(Root, "GameUI", "panels", "list.txt");
    public static string GameScenario => Path.Combine(Live, "Game", "scenario", "GameScenario.dll");

    static string FindRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "Scenarios", "Shared"))) return d.FullName;
        return AppContext.BaseDirectory;
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (!File.Exists(Viewer) || !Directory.Exists(Scenarios))
        {
            MessageBox.Show("The folders Viewer and Scenarios have to be next to this program. Unpack the whole zip first.", "CSL Panel Viewer");
            return;
        }
        Application.Run(new MainForm(args));
    }

    public static IEnumerable<string> SourceFiles(string folder)
    {
        foreach (var file in Directory.GetFiles(folder)) if (IsSource(file)) yield return file;
        foreach (var sub in Directory.GetDirectories(folder))
            if (Path.GetFileName(sub) is var n && n != "bin" && n != "obj" && n != "packages" && !n.StartsWith('.'))
                foreach (var file in SourceFiles(sub)) yield return file;
    }

    public static bool IsSource(string file) => Path.GetExtension(file).ToLowerInvariant() is ".cs" or ".csproj" or ".png" or ".xml" or ".csv" or ".json" or ".props" or ".resx";

    /// <summary>The game's Managed folder: Steam's libraries first.</summary>
    public static string FindGame()
    {
        var libraries = new List<string>();
        foreach (var (key, value) in new[] { (@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"), (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath") })
            if (Registry.GetValue(key, value, null) is string steam)
            {
                libraries.Add(steam);
                var list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(list)) foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\"")) libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
        return libraries.Select(l => Path.GetFullPath(Path.Combine(l, @"steamapps\common\Cities_Skylines\Cities_Data\Managed"))).FirstOrDefault(IsGame);
    }

    public static bool IsGame(string managed) => !string.IsNullOrEmpty(managed) && File.Exists(Path.Combine(managed, "Assembly-CSharp.dll")) && File.Exists(Path.Combine(managed, "ColossalManaged.dll"));

    public static string GameStamp(string managed) => string.Join("|", new[] { "Assembly-CSharp.dll", "ColossalManaged.dll" }.Select(f => new FileInfo(Path.Combine(managed, f))).Select(f => f.Length + "-" + f.LastWriteTimeUtc.Ticks));

    /// <summary>The package has none of these: they come from the player's own game. Tools/make-package.ps1 has the same list.</summary>
    static readonly string[] FromGame = ["ColossalManaged.dll", "ICities.dll", "UnityEngine.dll", "UnityEngine.Networking.dll", "UnityEngine.UI.dll", "mscorlib.dll", "System.dll", "System.Core.dll", "System.Xml.dll", "System.Configuration.dll", "System.Security.dll", "Mono.Posix.dll", "Mono.Security.dll"];

    /// <summary>In the package, the viewer's two fonts are empty places of the right size, which begin with their name. The game's own are put there.</summary>
    static void FillFonts()
    {
        string file = Path.Combine(Root, "Viewer", "Viewer_Data", "resources.assets");
        var data = File.ReadAllBytes(file); bool changed = false;
        foreach (var name in new[] { "OpenSans-Regular", "OpenSans-Semibold" })
        {
            int at = data.AsSpan().IndexOf(Encoding.ASCII.GetBytes("CSL-FONT:" + name + "\n"));
            if (at < 4) continue;      // filled already, or a viewer that was built without fonts
            var font = File.ReadAllBytes(Path.Combine(Root, "GameUI", "fonts", name + ".ttf")); int room = BitConverter.ToInt32(data, at - 4);
            if (font.Length > room) throw new Exception("The font " + name + " of this version of the game does not fit in the viewer.");
            Array.Clear(data, at, room); font.CopyTo(data, at); changed = true;
        }
        if (changed) File.WriteAllBytes(file, data);
    }

    /// <summary>Copies what the program needs out of the player's own game. Returns an error, or null.</summary>
    public static async Task<string> Setup(Settings s, Action<string> say)
    {
        say("Copying the game's UI library...");
        foreach (var dll in FromGame) File.Copy(Path.Combine(s.managed, dll), Path.Combine(ViewerManaged, dll), true);
        string from = Path.GetDirectoryName(s.managed), to = Path.GetDirectoryName(ViewerManaged);
        foreach (var file in Directory.GetFiles(Path.Combine(from, "Mono"), "*", SearchOption.AllDirectories).Append(Path.Combine(from, "Resources", "unity default resources")))
        {
            var copy = Path.Combine(to, Path.GetRelativePath(from, file));
            if (File.Exists(copy)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(file, copy);
        }
        WriteProps(s);
        say("Reading the game's panels, sprites and settings. This takes about half a minute, and is only needed once...");
        var (ok, log) = await Run("dotnet", $"run --project \"{Path.Combine(Root, "Tools", "PanelReader")}\" -- --game-ui \"{Path.GetDirectoryName(s.managed)}\" GameUI GameUI\\fonts");
        if (!ok || !File.Exists(PanelList)) return "The game's UI could not be read.\r\n\r\n" + log;
        FillFonts();
        say("Building the sample city...");
        var error = await BuildGame();
        if (error != null) return error;
        s.gameStamp = GameStamp(s.managed);
        s.roadStamp = s.gameStamp;
        s.Save();
        return null;
    }

    /// <summary>Copies set up by an older version have no road for the sample junction yet. Tried once; without it the junction is plain grey.</summary>
    public static async Task ReadRoad(Settings s, Action<string> say)
    {
        if (s.roadStamp == s.gameStamp || File.Exists(Path.Combine(Root, "GameUI", "road", "road.txt"))) return;
        say("Reading a road from the game, for the sample junction. This is only needed once...");
        await Run("dotnet", $"run --project \"{Path.Combine(Root, "Tools", "PanelReader")}\" -- \"{Path.GetDirectoryName(s.managed)}\" --road GameUI\\road");
        s.roadStamp = s.gameStamp; s.Save();
    }

    /// <summary>The projects in Scenarios find the game through this file.</summary>
    static void WriteProps(Settings s)
    {
        Directory.CreateDirectory(Live);
        File.WriteAllText(Path.Combine(Live, "local.props"), "<Project><PropertyGroup><Managed>" + System.Security.SecurityElement.Escape(s.managed) + "</Managed></PropertyGroup></Project>");
    }

    public static async Task<string> BuildGame()
    {
        var (ok, log) = await Run("dotnet", $"build \"{Path.Combine(Scenarios, "Game", "GameScenario.csproj")}\" -nologo -v:q -clp:NoSummary \"-p:OutDir={Path.GetDirectoryName(GameScenario)}\\\\\"");
        return ok ? null : Tidy(log);
    }

    public static async Task<string> BuildMod(Mod mod, bool withScenario)
    {
        Directory.CreateDirectory(mod.Output);
        if (!File.Exists(mod.Project)) return "The mod's project is not there: " + mod.Project;
        var line = $"\"{Path.Combine(Scenarios, "build-live.cmd")}\" \"{mod.Project}\" \"{(withScenario ? mod.Scenario : "-")}\" \"{mod.Output}\"" + string.Concat(mod.extraDlls.Select(d => $" \"{mod.Full(d)}\""));
        var (ok, log) = await Run("cmd.exe", "/d /s /c \"" + line + "\"", GamePlaces(mod));
        if (!ok) return Tidy(log);
        try { AddFiles(mod); } catch (IOException e) { return "The mod's files could not be copied: " + e.Message; }
        return null;
    }

    /// <summary>A folder for the log that no other view is writing to. Mods put their own log next to it, and two views can be open for a moment.</summary>
    public static string LogFolder(string log)
    {
        for (int i = 1; ; i++)
        {
            var folder = Path.Combine(Live, "logs", i.ToString()); Directory.CreateDirectory(folder);
            try { using var free = new FileStream(Path.Combine(folder, log), FileMode.Create, FileAccess.Write, FileShare.None); return folder; }
            catch (IOException) when (i < 9) { }
        }
    }

    /// <summary>Some projects do not say where the game is: a script of the mod passes it in, like $(GameManagedPath)\ICities.dll and $(HarmonyPath). Those names get their value here.
    /// They are passed as environment variables, so what a project sets by itself still wins.</summary>
    static Dictionary<string, string> GamePlaces(Mod mod)
    {
        var places = new Dictionary<string, string>();
        var props = Path.Combine(Live, "local.props");
        var managed = File.Exists(props) ? System.Xml.Linq.XDocument.Load(props).Descendants("Managed").FirstOrDefault()?.Value : null;
        if (string.IsNullOrEmpty(managed)) return places;
        var text = File.ReadAllText(mod.Project);
        foreach (Match m in Regex.Matches(text, @"<HintPath>\s*\$\((\w+)\)[\\/]?(?:ICities|Assembly-CSharp|ColossalManaged|UnityEngine)\.dll\s*</HintPath>")) places[m.Groups[1].Value] = managed;
        foreach (Match m in Regex.Matches(text, @"<Reference Include=""(?:CitiesHarmony\.Harmony|0Harmony)[^>]*>\s*<HintPath>\s*\$\((\w+)\)\s*</HintPath>")) places[m.Groups[1].Value] = Path.Combine(ViewerManaged, "CitiesHarmony.Harmony.dll");
        return places;
    }

    /// <summary>Texts, pictures and other files that the mod reads from its own folder. Which go where is known from the mod's folder in the game,
    /// with the newest version of each from the project. Nothing is written to the game's folder. A mod that is not there gets the project's files as they lie.</summary>
    static void AddFiles(Mod mod)
    {
        var target = Path.GetDirectoryName(mod.Dll);
        string[] kinds = { ".xml", ".json", ".txt", ".csv", ".png", ".jpg", ".dds", ".tga", ".ogg", ".wav", ".unity3d", ".locale" };
        bool Wanted(string root, string file) => kinds.Contains(Path.GetExtension(file).ToLowerInvariant()) && !Path.GetRelativePath(root, file).Split('\\').SkipLast(1).Any(p => p is "bin" or "obj" or "packages" || p.StartsWith('.'));
        var own = Directory.EnumerateFiles(mod.ProjectDir, "*", SearchOption.AllDirectories).Where(f => Wanted(mod.ProjectDir, f)).ToList();
        var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colossal Order", "Cities_Skylines", "Addons", "Mods", Path.GetFileNameWithoutExtension(mod.Dll));
        void Add(string from, string relative)
        {
            var to = Path.Combine(target, relative);
            if (File.Exists(to) && File.GetLastWriteTimeUtc(to) == File.GetLastWriteTimeUtc(from)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(from, to, true);
        }
        if (!Directory.Exists(installed)) { foreach (var f in own) Add(f, Path.GetRelativePath(mod.ProjectDir, f)); return; }
        foreach (var f in Directory.EnumerateFiles(installed, "*", SearchOption.AllDirectories).Where(f => Wanted(installed, f)))
        {
            var newer = own.Where(o => Path.GetFileName(o).Equals(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase)).ToList();
            Add(newer.Count == 1 ? newer[0] : f, Path.GetRelativePath(installed, f));
        }
    }

    static async Task<(bool ok, string log)> Run(string file, string args, Dictionary<string, string> places = null)
    {
        var info = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Root };
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en"; info.Environment["DOTNET_NOLOGO"] = "1"; info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        if (places != null) foreach (var (name, value) in places) info.Environment[name] = value;
        try
        {
            using var p = Process.Start(info);
            var output = p.StandardOutput.ReadToEndAsync(); var error = p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync();
            return (p.ExitCode == 0, await output + await error);
        }
        catch (System.ComponentModel.Win32Exception) { return (false, file + " was not found. Install the .NET SDK (8 or newer) from https://dotnet.microsoft.com/download and start this program again."); }
    }

    /// <summary>Only the errors of a build, each once.</summary>
    static string Tidy(string log)
    {
        var errors = log.Split('\n').Select(l => Regex.Replace(l.Trim(), @" \[[^\[]*\]$", "")).Where(l => l.Contains("error")).Distinct().ToList();
        return errors.Count > 0 ? string.Join("\r\n", errors) : log.Trim();
    }
}
