#if CSL_PRESENT
using System;
using System.IO;
using ColossalFramework.IO;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Where mods are on the disk.</summary>
    public static class ModFiles
    {
        /// <summary>
        /// Puts the mod where the game has local mods: Addons/Mods/name in the folder for settings, which is the tool's own one here.
        /// Some mods look for their files there. Returns the folder that the mod is loaded from.
        /// </summary>
        public static string Install(string from, string name)
        {
            try
            {
                string to = Path.Combine(DataLocation.localApplicationData, "Addons/Mods/" + name).Replace('/', Path.DirectorySeparatorChar);
                if (!IsInsideTool(to)) return from;
                foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                {
                    string copy = Path.Combine(to, file.Substring(from.Length).TrimStart('\\', '/'));
                    if (File.Exists(copy) && File.GetLastWriteTimeUtc(copy) == File.GetLastWriteTimeUtc(file)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(file, copy, true);
                }
                return to;
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod stays in its build folder: " + e.Message);
                return from;
            }
        }

        /// <summary>Nothing may be written to the player's real game folder.</summary>
        private static bool IsInsideTool(string folder)
        {
            string tool = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.GetFullPath(folder).StartsWith(tool, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A mod's file in the player's own mods or in the ones from the Workshop, or null. It is only read.</summary>
        public static string Find(string name)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string file = FindIn(Path.Combine(appData, "Colossal Order/Cities_Skylines/Addons/Mods"), name);
            if (file != null || string.IsNullOrEmpty(GameAssemblies.ManagedPath)) return file;
            return FindIn(Path.GetFullPath(Path.Combine(GameAssemblies.ManagedPath, "../../../../workshop/content/255710")), name);
        }

        private static string FindIn(string modsFolder, string name)
        {
            if (!Directory.Exists(modsFolder)) return null;
            foreach (string folder in Directory.GetDirectories(modsFolder))
            {
                string file = Path.Combine(folder, name + ".dll");
                if (File.Exists(file)) return file;
            }
            return null;
        }
    }
}
#endif
