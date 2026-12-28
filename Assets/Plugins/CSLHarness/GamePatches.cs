#if CSL_PRESENT
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Changes the few places where the game's UI code asks for something that only the game's own Unity build or Steam has.
    /// Methods that Unity itself implements cannot be patched, so the first method before them that has a body is.
    /// </summary>
    public static class GamePatches
    {
        private const string FallbackLanguage = "en";

        private static readonly Harmony harmony = new Harmony("CSLHarness.GamePatches");

        public static void Install()
        {
            try
            {
                harmony.Patch(Getter(typeof(LocaleManager), "localePath"), prefix: Patch("LocalePath"));
                Debug.Log("[CSL Harness] LocaleManager.localePath patched. Locale path: " + LocaleFolder);
                harmony.Patch(Getter(typeof(LocaleManager), "fallbackLanguage"), prefix: Patch("Language"));
                Debug.Log("[CSL Harness] LocaleManager.fallbackLanguage patched. Fallback: " + FallbackLanguage);
            }
            catch (Exception e)
            {
                Debug.LogError("[CSL Harness] The game's texts are not available: " + e);
            }

            harmony.Patch(typeof(UITextField).GetMethod("OnMouseUp", Members.OfObject), transpiler: Patch("WithoutSteamKeyboard"));
            harmony.Patch(typeof(UIComponent).GetMethod("GetInheritedTooltipAnchor", Members.OfObject), postfix: Patch("TooltipAtMouse"));
        }

        private static MethodInfo Getter(Type type, string property)
        {
            MethodInfo getter = AccessTools.PropertyGetter(type, property);
            if (getter == null) throw new MissingMemberException(type.Name, property);
            return getter;
        }

        private static HarmonyMethod Patch(string name)
        {
            return new HarmonyMethod(typeof(GamePatches).GetMethod(name, Members.OfClass));
        }

        /// <summary>The game's Files/Locale folder. Files is next to Cities_Data.</summary>
        private static string LocaleFolder
        {
            get { return Path.Combine(Path.GetFullPath(Path.Combine(GameSetup.GameRoot, "../Files")), "Locale"); }
        }

        private static bool LocalePath(ref string __result)
        {
            __result = LocaleFolder;
            return false;
        }

        private static bool Language(ref string __result)
        {
            __result = FallbackLanguage;
            return false;
        }

        /// <summary>A click in a text field asks Steam for its on-screen keyboard, and there is no Steam here.</summary>
        private static IEnumerable<CodeInstruction> WithoutSteamKeyboard(IEnumerable<CodeInstruction> code)
        {
            foreach (CodeInstruction instruction in code)
            {
                MethodInfo called = instruction.operand as MethodInfo;
                if (called != null && called.Name == "ShowGamepadTextInput")
                    instruction.operand = typeof(GamePatches).GetMethod("NoKeyboard", Members.OfClass);
                yield return instruction;
            }
        }

        private static bool NoKeyboard(int mode, int lines, string text, int length, string old)
        {
            return false;
        }

        /// <summary>Panels take this from what they are in. In the game that is a part of the screen that the panels here do not have.</summary>
        private static void TooltipAtMouse(ref UITooltipAnchor __result)
        {
            if (__result == UITooltipAnchor.InheritParent) __result = UITooltipAnchor.Floating;
        }
    }
}
#endif
