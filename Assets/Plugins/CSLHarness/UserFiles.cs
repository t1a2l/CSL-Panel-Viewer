#if CSL_PRESENT
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using ColossalFramework.IO;
using HarmonyLib;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CSLHarness
{
    /// <summary>Folders of the tool for all that mods write, so that a test never changes the player's own files.</summary>
    public static class UserFiles
    {
        /// <summary>Takes the place of the player's game folder, where mods keep their settings.</summary>
        private static string SettingsFolder
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../GameUI/UserData")); }
        }

        public static void Redirect()
        {
            MethodInfo original = typeof(DataLocation).GetProperty("localApplicationData").GetGetMethod();
            Debug.Log("[CSL Harness] Mod settings go to " + SettingsFolder + " instead of " + DataLocation.localApplicationData);
            HarmonyMethod prefix = new HarmonyMethod(typeof(UserFiles).GetMethod("LocalApplicationData", Members.OfClass));
            new Harmony("CSLHarness.UserFiles").Patch(original, prefix);

            // The game has this folder, and mods write their logs there.
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Logs"));

            // Mods also write settings and logs next to the program, which is the current folder.
            try
            {
                Directory.SetCurrentDirectory(MakeWorkFolder());
            }
            catch (Exception e)
            {
                string folder = Directory.GetCurrentDirectory();
                Debug.LogWarning("[CSL Harness] Files that mods write next to the program stay in " + folder + ": " + e.Message);
            }
        }

        private static bool LocalApplicationData(ref string __result)
        {
            __result = SettingsFolder;
            Directory.CreateDirectory(__result);
            return false;
        }

        /// <summary>Makes an empty folder for this viewer in the temp folder, and removes those that earlier viewers left behind.</summary>
        private static string MakeWorkFolder()
        {
            string parent = Path.Combine(Path.GetTempPath(), "csl-panel-viewer-files");
            Directory.CreateDirectory(parent);
            int ownId = Process.GetCurrentProcess().Id;
            foreach (string folder in Directory.GetDirectories(parent))
            {
                int id;
                bool isFromViewer = int.TryParse(Path.GetFileName(folder), out id);
                if (isFromViewer && id != ownId && !IsRunning(id)) TryDelete(folder);
            }

            string own = Path.Combine(parent, ownId.ToString());
            Directory.CreateDirectory(own);
            return own;
        }

        private static bool IsRunning(int processId)
        {
            try
            {
                return !Process.GetProcessById(processId).HasExited;
            }
            catch (Exception)
            {
                return false;       // this is how .NET says that there is no such process
            }
        }

        private static void TryDelete(string folder)
        {
            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception)
            {
                // Another viewer that starts now is removing it too, or a file is still open. The next viewer tries again.
            }
        }
    }
}
#endif
