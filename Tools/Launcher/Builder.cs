using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CSLPanelViewer;

/// <summary>Builds the sample city and mods with the .NET SDK. An error is returned as text, null means that all went well.</summary>
static class Builder
{
    /// <summary>What a mod reads from its own folder while it runs.</summary>
    static readonly string[] contentTypes = [".xml", ".json", ".txt", ".csv", ".png", ".jpg", ".dds", ".tga", ".ogg", ".wav", ".unity3d", ".locale"];

    public static async Task<string> BuildGame()
    {
        var project = Path.Combine(App.Scenarios, "Game", "GameScenario.csproj");
        var folder = Path.GetDirectoryName(App.GameScenario);
        var (ok, log) = await Run("dotnet", $"build \"{project}\" -nologo -v:q -clp:NoSummary \"-p:OutDir={folder}\\\\\"");
        return ok ? null : ErrorsIn(log);
    }

    public static async Task<string> BuildMod(Mod mod, bool withScenario)
    {
        Directory.CreateDirectory(mod.Output);
        if (!File.Exists(mod.Project)) return "The mod's project is not there: " + mod.Project;
        var parts = new[]
        {
            Path.Combine(App.Scenarios, "build-live.cmd"),
            mod.Project,
            withScenario ? mod.Scenario : "-",
            mod.Output
        }.Concat(mod.extraDlls.Select(mod.Full));
        var command = string.Join(" ", parts.Select(p => "\"" + p + "\""));
        var (ok, log) = await Run("cmd.exe", "/d /s /c \"" + command + "\"", GamePlaces(mod));
        if (!ok) return ErrorsIn(log);
        try
        {
            CopyContent(mod);
        }
        catch (IOException e)
        {
            return "The mod's files could not be copied: " + e.Message;
        }
        return null;
    }

    /// <summary>Runs a program without a window and returns what it wrote.</summary>
    public static async Task<(bool ok, string log)> Run(string file, string args, Dictionary<string, string> variables = null)
    {
        var info = new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = App.Root,
        };
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        foreach (var (name, value) in variables ?? []) info.Environment[name] = value;
        try
        {
            using var process = Process.Start(info);
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            return (process.ExitCode == 0, await output + await errors);
        }
        catch (Win32Exception)
        {
            return (false, file + " was not found. Install the .NET SDK (8 or newer) from https://dotnet.microsoft.com/download "
                + "and start this program again.");
        }
    }

    /// <summary>Only the errors of a build, each once.</summary>
    static string ErrorsIn(string log)
    {
        var lines = log.Split('\n').Select(l => Regex.Replace(l.Trim(), @" \[[^\[]*\]$", ""));      // without the name of the project at the end
        var errors = lines.Where(l => l.Contains("error")).Distinct().ToList();
        return errors.Count > 0 ? string.Join("\r\n", errors) : log.Trim();
    }

    /// <summary>Some projects do not say where the game is: a script of the mod passes it in, like $(GameManagedPath)\ICities.dll and $(HarmonyPath).
    /// Those names get their value here. They are passed as environment variables, so what a project sets by itself still wins.</summary>
    static Dictionary<string, string> GamePlaces(Mod mod)
    {
        var places = new Dictionary<string, string>();
        var managed = File.Exists(App.GameProps) ? XDocument.Load(App.GameProps).Descendants("Managed").FirstOrDefault()?.Value : null;
        if (string.IsNullOrEmpty(managed)) return places;
        var project = File.ReadAllText(mod.Project);
        const string gameDll = @"<HintPath>\s*\$\((\w+)\)[\\/]?(?:ICities|Assembly-CSharp|ColossalManaged|UnityEngine)\.dll\s*</HintPath>";
        const string harmonyDll = @"<Reference Include=""(?:CitiesHarmony\.Harmony|0Harmony)[^>]*>\s*<HintPath>\s*\$\((\w+)\)\s*</HintPath>";
        foreach (Match m in Regex.Matches(project, gameDll)) places[m.Groups[1].Value] = managed;
        foreach (Match m in Regex.Matches(project, harmonyDll))
            places[m.Groups[1].Value] = Path.Combine(App.ViewerManaged, "CitiesHarmony.Harmony.dll");
        return places;
    }

    /// <summary>Texts, pictures and other files that the mod reads from its own folder. Which go where is known from the mod's folder in the game,
    /// with the newest version of each from the project. Nothing is written to the game's folder.
    /// A mod that is not there gets the project's files as they lie.</summary>
    static void CopyContent(Mod mod)
    {
        var target = Path.GetDirectoryName(mod.Dll);
        var own = ContentIn(mod.ProjectDir).ToList();
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var installed = Path.Combine(localData, "Colossal Order", "Cities_Skylines", "Addons", "Mods", Path.GetFileNameWithoutExtension(mod.Dll));
        if (!Directory.Exists(installed))
        {
            foreach (var file in own) CopyIfChanged(file, Path.Combine(target, Path.GetRelativePath(mod.ProjectDir, file)));
            return;
        }
        foreach (var file in ContentIn(installed))
        {
            var sameName = own.Where(o => Path.GetFileName(o).Equals(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)).ToList();
            CopyIfChanged(sameName.Count == 1 ? sameName[0] : file, Path.Combine(target, Path.GetRelativePath(installed, file)));
        }
    }

    static IEnumerable<string> ContentIn(string folder) => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .Where(f => contentTypes.Contains(Path.GetExtension(f).ToLowerInvariant()) && !SourceFiles.IsInOtherFolder(folder, f));

    static void CopyIfChanged(string from, string to)
    {
        if (File.Exists(to) && File.GetLastWriteTimeUtc(to) == File.GetLastWriteTimeUtc(from)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from, to, true);
    }
}
