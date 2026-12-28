#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Loads the game's own assemblies (Assembly-CSharp and friends) at runtime from the game's
    /// Managed folder, so a mod that references them can bind to the real ones.
    ///
    /// They are deliberately NOT imported into the Unity project: Unity names the assembly it
    /// builds from Assets/Scripts "Assembly-CSharp", which is the game's own assembly name, and
    /// two assemblies with one name cannot coexist. The harness therefore lives under
    /// Assets/Plugins (assembly "Assembly-CSharp-firstpass") and this class loads the game's
    /// DLL from disk on demand. Loading a type is not the same as running game logic: anything
    /// that needs a running game (managers, prefabs, the game's native calls) still fails.
    /// </summary>
    public static class GameAssemblies
    {
        private const string Firstpass = "Assembly-CSharp-firstpass";
        private const string RenamedFirstpass = "Assembly-CSharp-firstpasG";

        private static readonly Dictionary<string, Assembly> cache = new Dictionary<string, Assembly>();
        private static readonly List<string> missing = new List<string>();

        private static bool hooked;

        /// <summary>Lets anything that is loaded later find the game's assemblies, also when no mod is loaded.</summary>
        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object sender, ResolveEventArgs e)
            {
                string name = new AssemblyName(e.Name).Name;
                return HarmonyApi.IsHarmony(name) ? typeof(HarmonyLib.Harmony).Assembly : Resolve(name);
            };
        }

        /// <summary>
        /// The game's Cities_Data/Managed folder, as entered in CSL Harness > Setup or given by -cslManaged. Empty when it is not known.
        /// </summary>
        public static string ManagedPath
        {
            get
            {
#if UNITY_EDITOR
                string entered = UnityEditor.EditorPrefs.GetString("CSLHarness.ManagedPath", "");
                if (!string.IsNullOrEmpty(entered)) return entered;
#endif
                return CommandLine.Text("-cslManaged") ?? "";
            }
        }

        /// <summary>
        /// Reads a DLL for Assembly.Load. The harness itself compiles to Assembly-CSharp-firstpass, which is also
        /// the name of a game assembly, so the loaded copy refers to the game's one under another name of the
        /// same length. Only the bytes in memory change, never the file.
        /// </summary>
        public static byte[] ReadForLoading(string file)
        {
            byte[] bytes = File.ReadAllBytes(file);
            byte[] name = System.Text.Encoding.ASCII.GetBytes(Firstpass);

            for (int start = 0; start + name.Length <= bytes.Length; start++)
            {
                int same = 0;
                while (same < name.Length && bytes[start + same] == name[same]) same++;
                if (same == name.Length) bytes[start + same - 1] = (byte)'G';
            }

            return bytes;
        }

        /// <summary>Returns the named game assembly (simple name, no ".dll"), loading it once, or null.</summary>
        public static Assembly Resolve(string simpleName)
        {
            Assembly found;
            if (cache.TryGetValue(simpleName, out found)) return found;
            if (missing.Contains(simpleName)) return null;

            // Never load a second copy of something Unity already has: its types would not match.
            foreach (Assembly present in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (present.GetName().Name != simpleName) continue;
                cache[simpleName] = present;
                return present;
            }

            found = LoadFromGame(simpleName);
            if (found != null) cache[simpleName] = found;
            else missing.Add(simpleName);
            return found;
        }

        private static Assembly LoadFromGame(string simpleName)
        {
            string fileName = simpleName == RenamedFirstpass ? Firstpass : simpleName;
            string file = Path.Combine(ManagedPath, fileName + ".dll");
            if (ManagedPath.Length == 0 || !File.Exists(file))
            {
                string folder = ManagedPath.Length == 0 ? "(not set; open CSL Harness > Setup and click Install)" : ManagedPath;
                bool isGameCode = simpleName.StartsWith("Assembly-CSharp", StringComparison.Ordinal);
                if (isGameCode) HarnessLog.Add("Game assembly " + simpleName + " not found. Managed folder: " + folder);
                return null;
            }

            try
            {
                Assembly loaded = Assembly.Load(ReadForLoading(file));
                HarnessLog.Add("Loaded game assembly " + simpleName + " from the game's Managed folder.");
                return loaded;
            }
            catch (Exception e)
            {
                HarnessLog.Add("Could not load game assembly " + simpleName + ": " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Finds a type in the game's Assembly-CSharp by full name, or null.</summary>
        public static Type FindType(string fullName)
        {
            Assembly game = Resolve("Assembly-CSharp");
            return game == null ? null : game.GetType(fullName);
        }
    }
}
#endif
