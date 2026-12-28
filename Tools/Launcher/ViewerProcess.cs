using System.ComponentModel;
using System.Diagnostics;

namespace CSLPanelViewer;

/// <summary>What a view has to be started with: the mod or null, the scenario, whether the mod is switched on, and the DLLs of the mods next to
/// it.</summary>
record ViewRequest(Mod Mod, string Scenario, bool SwitchOn, string OtherDlls)
{
    /// <summary>Another text when one of the DLLs was built again.</summary>
    public string Stamp()
    {
        var dlls = new List<string> { Scenario };
        if (Mod != null) dlls.Add(Mod.Dll);
        dlls.AddRange(OtherDlls.Split('|').Where(d => d.Length > 0));
        return string.Join("|", dlls.Select(d => File.GetLastWriteTimeUtc(d).Ticks));
    }
}

/// <summary>Starts and stops Viewer.exe.</summary>
static class ViewerProcess
{
    public static Process Start(ViewRequest request, string managed, string scenarioArgs, string log, params string[] more)
    {
        var info = new ProcessStartInfo(App.Viewer) { UseShellExecute = false };
        void Add(params string[] args) => Array.ForEach(args, info.ArgumentList.Add);
        Add("-logFile", Path.Combine(LogFolder(log), log));
        Add("-cslManaged", managed);
        Add("-cslXml", App.UiXml);
        Add("-cslScenario", request.Scenario);
        Add("-cslScenarioArgs", scenarioArgs);
        if (request.Mod != null) Add("-cslMod", request.Mod.Dll);
        if (request.Mod != null && request.OtherDlls.Length > 0) Add("-cslAlsoMod", request.OtherDlls);
        if (request.SwitchOn) Add("-cslRun");
        Add(more);
        return Process.Start(info);
    }

    public static void Stop(Process process)
    {
        try
        {
            if (process == null || process.HasExited) return;
            process.Kill();
            process.WaitForExit(5000);      // until then Windows does not let anyone replace the files that it uses
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // it ended by itself in the meantime
        }
    }

    /// <summary>A folder for the log that no other view is writing to. Mods put their own log next to it, and two views can be open for a
    /// moment.</summary>
    static string LogFolder(string log)
    {
        for (int i = 1; ; i++)
        {
            var folder = Path.Combine(App.Live, "logs", i.ToString());
            Directory.CreateDirectory(folder);
            try
            {
                using var free = new FileStream(Path.Combine(folder, log), FileMode.Create, FileAccess.Write, FileShare.None);
                return folder;
            }
            catch (IOException) when (i < 9)
            {
                // in use, so the next one
            }
        }
    }

    /// <summary>Opens the panel once more without a window and saves its picture. Returns false when the viewer made none.</summary>
    public static async Task<bool> SavePicture(ViewRequest request, string managed, string scenarioArgs, string target)
    {
        var whole = Path.Combine(Path.GetTempPath(), "csl-panel-viewer-picture.png");
        var cropped = Path.ChangeExtension(whole, ".panel.png");
        TempFile.Delete(whole);
        TempFile.Delete(cropped);
        try
        {
            using (var process = Start(request, managed, scenarioArgs, "picture.log", "-batchmode", "-cslOut", whole))
                await process.WaitForExitAsync();
            var made = File.Exists(cropped) ? cropped : whole;
            if (!File.Exists(made)) return false;
            File.Copy(made, target, true);
            return true;
        }
        finally
        {
            TempFile.Delete(whole);
            TempFile.Delete(cropped);
            TempFile.Delete(Path.ChangeExtension(whole, ".txt"));
        }
    }
}

static class TempFile
{
    public static void Delete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (IOException)
        {
            // still in use: it stays in the folder for temporary files, which Windows cleans up
        }
    }
}
