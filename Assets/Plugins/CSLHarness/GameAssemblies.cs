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
        private static readonly string PathPref = "CSLHarness.ManagedPath";

        private static readonly Dictionary<string, Assembly> cache = new Dictionary<string, Assembly>();
        private static readonly Dictionary<string, bool> failed = new Dictionary<string, bool>();

        private static bool hooked;

        /// <summary>Lets anything that is loaded later find the game's assemblies, also when no mod is loaded.</summary>
        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object sender, ResolveEventArgs e)
            {
                string name = new AssemblyName(e.Name).Name;
                return name == "CitiesHarmony.Harmony" || name == "0Harmony" ? typeof(HarmonyLib.Harmony).Assembly : Resolve(name);
            };
        }

        /// <summary>The game's Cities_Data/Managed folder, as entered in CSL Harness > Setup.</summary>
        public static string ManagedPath
        {
            get
            {
                #if UNITY_EDITOR
                    string p = UnityEditor.EditorPrefs.GetString(PathPref, "");
                    if (!string.IsNullOrEmpty(p)) return p;
                #endif
                return HarnessBatch.Arg("-cslManaged") ?? "";
            }
        }

        private const string Firstpass = "Assembly-CSharp-firstpass";
        private const string RenamedFirstpass = "Assembly-CSharp-firstpasG";

        /// <summary>
        /// Reads a DLL for Assembly.Load. The harness itself compiles to Assembly-CSharp-firstpass, which is also
        /// the name of a game assembly, so the loaded copy refers to the game's one under another name of the
        /// same length. Only the bytes in memory change, never the file.
        /// </summary>
        public static byte[] ReadForLoading(string file)
        {
            byte[] bytes = File.ReadAllBytes(file);
            byte[] name = System.Text.Encoding.ASCII.GetBytes(Firstpass);

            for (int i = 0; i + name.Length <= bytes.Length; i++)
            {
                int j = 0;
                while (j < name.Length && bytes[i + j] == name[j]) j++;
                if (j == name.Length) bytes[i + j - 1] = (byte)'G';
            }

            return bytes;
        }

        /// <summary>Returns the named game assembly (simple name, no ".dll"), loading it once, or null.</summary>
        public static Assembly Resolve(string simpleName)
        {
            Assembly found;
            if (cache.TryGetValue(simpleName, out found)) return found;
            if (failed.ContainsKey(simpleName)) return null;

            // Never load a second copy of something Unity already has: its types would not match.
            foreach (Assembly present in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (present.GetName().Name == simpleName)
                {
                    cache[simpleName] = present;
                    return present;
                }
            }

            string dir = ManagedPath;
            string fileName = simpleName == RenamedFirstpass ? Firstpass : simpleName;
            string file = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, fileName + ".dll");
            if (file == null || !File.Exists(file))
            {
                failed[simpleName] = true;
                if (simpleName.StartsWith("Assembly-CSharp", StringComparison.Ordinal))
                { 
                    HarnessLog.Add("Game assembly " + simpleName + " not found. Managed folder: " + (string.IsNullOrEmpty(dir) ? "(not set; open CSL Harness > Setup and click Install)" : dir)); 
                }
                return null;
            }

            try
            {
                found = Assembly.Load(ReadForLoading(file));
                cache[simpleName] = found;
                HarnessLog.Add("Loaded game assembly " + simpleName + " from the game's Managed folder.");

                if (simpleName == "Assembly-CSharp")
                {
                    foreach (AssemblyName r in found.GetReferencedAssemblies())
                    {
                        if (r.Name == "Assembly-CSharp-firstpass")
                        {
                            HarnessLog.Add("Note: the game's Assembly-CSharp references Assembly-CSharp-firstpass, which in this project is the harness itself. Types that live in the game's firstpass will not be found.");
                        }
                    }
                }
                return found;
            }
            catch (Exception e)
            {
                failed[simpleName] = true;
                HarnessLog.Add("Could not load game assembly " + simpleName + ": " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Finds a type in the game's Assembly-CSharp by full name, or null.</summary>
        public static Type FindType(string fullName)
        {
            Assembly a = Resolve("Assembly-CSharp");
            if(a == null) return null;
            return a.GetType(fullName);
        }
    }
}
#endif
