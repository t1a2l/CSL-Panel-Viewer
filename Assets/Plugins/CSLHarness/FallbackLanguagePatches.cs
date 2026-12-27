#if CSL_PRESENT
using System;
using System.Reflection;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Patches LocaleManager.fallbackLanguage so localization does not call
    /// PlatformService.apiBackend, which is an InternalCall implemented only by
    /// Cities: Skylines' customized Unity build.
    ///
    /// This follows the same approach as the localePath patch: patch the first
    /// LocaleManager method in the chain that has a normal method body.
    /// </summary>
    public static class FallbackLanguagePatches
    {
        private static readonly string HarmonyId = "CSLHarness.FallbackLanguage";
        private static readonly string LocaleManagerTypeName = "ColossalFramework.Globalization.LocaleManager";
        private static readonly string FallbackLanguagePropertyName = "fallbackLanguage";
        private static readonly string PrefixName = "FallbackLanguagePrefix";

        private static readonly string FallbackLanguage = "en";

        private static bool installed;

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
                    Debug.LogError("[CSL Harness] Fallback-language patch skipped: type not found: " +
                                   LocaleManagerTypeName);
                    return;
                }

                PropertyInfo property = localeManager.GetProperty(
                    FallbackLanguagePropertyName,
                    BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (property == null || !property.CanRead)
                {
                    Debug.LogError("[CSL Harness] Fallback-language patch skipped: fallbackLanguage property not found.");
                    return;
                }

                MethodInfo original = property.GetGetMethod(true);

                if (original == null)
                {
                    Debug.LogError("[CSL Harness] Fallback-language patch skipped: fallbackLanguage getter not found.");
                    return;
                }

                MethodInfo prefix = typeof(FallbackLanguagePatches).GetMethod(
                    PrefixName,
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

                if (prefix == null)
                {
                    Debug.LogError("[CSL Harness] Fallback-language patch skipped: prefix method not found.");
                    return;
                }

                Harmony harmony = new Harmony(HarmonyId);
                harmony.Patch(original, new HarmonyMethod(prefix));

                Debug.Log("[CSL Harness] LocaleManager.fallbackLanguage patched with Harmony 2. Fallback: " +
                          FallbackLanguage);
            }
            catch (Exception e)
            {
                installed = false;
                Debug.LogError("[CSL Harness] Fallback-language patch failed: " + e);
            }
        }

        private static bool FallbackLanguagePrefix(ref string __result)
        {
            __result = FallbackLanguage;
            return false;
        }
    }
}
#endif
