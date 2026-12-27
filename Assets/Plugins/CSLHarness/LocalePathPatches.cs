#if CSL_PRESENT
using System;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Harmony 2 patch for LocaleManager.localePath.
    ///
    /// Harmony cannot prefix DataLocation.executablePathName because it is an
    /// extern/InternalCall method with no IL body. Instead, this patches the
    /// first method in the localization path chain that does have a body:
    /// LocaleManager.get_localePath.
    ///
    /// It returns the game's Files/Locale folder directly, avoiding:
    ///   DataLocation.executablePathName
    ///   DataLocation.executableDirectory
    ///   DataLocation.applicationBase
    ///   DataLocation.gameContentPath
    /// </summary>
    public static class LocalePathPatches
    {
        const string HarmonyId = "CSLHarness.LocalePath";
        const string LocaleManagerTypeName = "ColossalFramework.Globalization.LocaleManager";
        const string LocalePathPropertyName = "localePath";
        const string PrefixName = "LocalePathPrefix";

        static bool installed;

        public static void Install()
        {
            if (installed)
                return;

            installed = true;

            try
            {
                Assembly colossal = typeof(UIView).Assembly;
                Type localeManager = colossal.GetType(LocaleManagerTypeName);

                if (localeManager == null)
                {
                    Debug.LogError("[CSL Harness] Locale path patch skipped: type not found: " + LocaleManagerTypeName);
                    return;
                }

                PropertyInfo property = localeManager.GetProperty(LocalePathPropertyName, BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (property == null || !property.CanRead)
                {
                    Debug.LogError("[CSL Harness] Locale path patch skipped: localePath property not found.");
                    return;
                }

                MethodInfo original = property.GetGetMethod(true);

                if (original == null)
                {
                    Debug.LogError("[CSL Harness] Locale path patch skipped: localePath getter not found.");
                    return;
                }

                MethodInfo prefix = typeof(LocalePathPatches).GetMethod(PrefixName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

                if (prefix == null)
                {
                    Debug.LogError("[CSL Harness] Locale path patch skipped: prefix method not found.");
                    return;
                }

                Harmony harmony = new Harmony(HarmonyId);
                harmony.Patch(original, new HarmonyMethod(prefix));

                Debug.Log("[CSL Harness] LocaleManager.localePath patched with Harmony 2. Locale path: " + GetLocalePath());
            }
            catch (Exception e)
            {
                installed = false;
                Debug.LogError("[CSL Harness] Locale path patch failed: " + e);
            }
        }

        /// <summary>Mods keep their settings in the player's game folder. Here they get a folder of the tool, so that a test never changes the real ones.</summary>
        public static void RedirectUserData()
        {
            MethodInfo original = typeof(ColossalFramework.IO.DataLocation).GetProperty("localApplicationData").GetGetMethod();
            Debug.Log("[CSL Harness] Mod settings go to " + UserDataPath + " instead of " + ColossalFramework.IO.DataLocation.localApplicationData);
            new Harmony(HarmonyId).Patch(original, new HarmonyMethod(typeof(LocalePathPatches).GetMethod("UserDataPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            // a click in a text field asks Steam for its on-screen keyboard, and there is no Steam here
            new Harmony(HarmonyId).Patch(typeof(ColossalFramework.UI.UITextField).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                transpiler: new HarmonyMethod(typeof(LocalePathPatches).GetMethod("NoGamepad", BindingFlags.Static | BindingFlags.NonPublic)));
            new Harmony(HarmonyId).Patch(typeof(ColossalFramework.UI.UIComponent).GetMethod("GetInheritedTooltipAnchor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                postfix: new HarmonyMethod(typeof(LocalePathPatches).GetMethod("TooltipAtMouse", BindingFlags.Static | BindingFlags.NonPublic)));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Logs"));        // the game has this folder, and mods write their logs there
            // mods write their own files (settings, logs) next to the program, so that is a folder of their own, not the folder of the tool
            try { Directory.SetCurrentDirectory(ScratchFolder()); } catch (Exception) { }
        }

        // A folder in the temp folder for the files that mods write next to the program (logs, config). It is made new for each viewer, and the ones that viewers left behind are removed.
        private static string ScratchFolder()
        {
            string parent = Path.Combine(Path.GetTempPath(), "csl-panel-viewer-files");
            Directory.CreateDirectory(parent);
            int me = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (string old in Directory.GetDirectories(parent))
            {
                int id; if (!int.TryParse(Path.GetFileName(old), out id) || id == me) continue;
                bool alive = false; try { alive = !System.Diagnostics.Process.GetProcessById(id).HasExited; } catch (Exception) { }
                if (!alive) try { Directory.Delete(old, true); } catch (Exception) { }
            }
            string mine = Path.Combine(parent, me.ToString());
            Directory.CreateDirectory(mine);
            return mine;
        }

        private static string UserDataPath { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../GameUI/UserData")); } }

        private static bool NoInput(int mode, int lines, string text, int length, string old) { return false; }

        private static System.Collections.Generic.IEnumerable<CodeInstruction> NoGamepad(System.Collections.Generic.IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction c in code)
            {
                MethodInfo m = c.operand as MethodInfo;
                if (m != null && m.Name == "ShowGamepadTextInput") c.operand = typeof(LocalePathPatches).GetMethod("NoInput", BindingFlags.Static | BindingFlags.NonPublic);
                yield return c;
            }
        }

        // Panels take this from what they are in. In the game that is a part of the screen that the panels here do not have.
        private static void TooltipAtMouse(ref ColossalFramework.UI.UITooltipAnchor __result)
        {
            if (__result == ColossalFramework.UI.UITooltipAnchor.InheritParent) __result = ColossalFramework.UI.UITooltipAnchor.Floating;
        }

        private static bool UserDataPrefix(ref string __result)
        {
            __result = UserDataPath;
            Directory.CreateDirectory(__result);
            return false;
        }

        public static bool LocalePathPrefix(ref string __result)
        {
            __result = GetLocalePath();
            return false;
        }

        public static string GetLocalePath()
        {
            // GameRoot is Cities_Data; the Files folder sits next to it.
            string filesPath = Path.GetFullPath(Path.Combine(GameSetup.GameRoot, "../Files"));
            return Path.Combine(filesPath, "Locale");
        }
    }
}
#endif
