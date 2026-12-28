#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CSLHarness
{
    /// <summary>
    /// The viewer has the same Harmony as the game (the one of the CitiesHarmony mod). Most mods ask through the small library
    /// CitiesHarmony.API whether that mod is there, and it asks Steam. Here the answer is always yes.
    /// </summary>
    public static class HarmonyApi
    {
        private const string LibraryName = "CitiesHarmony.API";

        private static readonly List<Assembly> patched = new List<Assembly>();

        /// <summary>Mods may ask for Harmony under either name.</summary>
        public static bool IsHarmony(string assemblyName)
        {
            return assemblyName == "CitiesHarmony.Harmony" || assemblyName == "0Harmony";
        }

        /// <summary>To call for each library that is loaded for a mod.</summary>
        public static void OnLoaded(string name, Assembly library)
        {
            if (name != LibraryName || patched.Contains(library)) return;
            patched.Add(library);
            Type helper = library.GetType("CitiesHarmony.API.HarmonyHelper");
            if (helper == null) return;

            Harmony harmony = new Harmony("CSLHarness.HarmonyReady");
            foreach (MethodInfo method in helper.GetMethods(Members.OfClass))
            {
                string answer = AnswerTo(method.Name);
                if (answer != null) harmony.Patch(method, new HarmonyMethod(typeof(HarmonyApi).GetMethod(answer, Members.OfClass)));
            }
        }

        private static string AnswerTo(string method)
        {
            switch (method)
            {
                case "DoOnHarmonyReady": return "RunNow";
                case "get_IsHarmonyInstalled": return "IsInstalled";
                case "EnsureHarmonyInstalled": return "DoNothing";
                default: return null;
            }
        }

        private static bool RunNow(object[] __args)
        {
            ((Delegate)__args[0]).DynamicInvoke();
            return false;
        }

        private static bool IsInstalled(ref bool __result)
        {
            __result = true;
            return false;
        }

        private static bool DoNothing()
        {
            return false;
        }
    }
}
#endif
