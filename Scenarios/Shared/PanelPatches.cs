using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using ColossalFramework;
using ColossalFramework.PlatformServices;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Answers for what single panels ask for: Steam, save files, and numbers that only a running city has.</summary>
    static class PanelPatches
    {
        public static void Apply()
        {
            Steam();
            SaveFiles();
            NewGames();
            CityNumbers();
            OtherWindows();
            PanelStart.Patch();
            StayOpen.Patch();
            ColorBars.Patch();
            ColorPickers.Patch();
            UIMarkupTokenizer.settingsFile = string.IsNullOrEmpty(Settings.inputSettingsFile) ? "gameSettings" : Settings.inputSettingsFile;
        }

        static void Steam()
        {
            Patcher.Rewrite(typeof(SavePanel).GetMethod("Awake", All), typeof(PanelPatches), nameof(NoSteam));
            Patcher.Rewrite(typeof(SavePanel).GetMethod("Update", All), typeof(PanelPatches), nameof(NoSteam));
            Patcher.Rewrite(typeof(SavePanel).GetMethod("OnVisibilityChanged", All), typeof(PanelPatches), nameof(NoSteam));
            Patcher.Rewrite(typeof(LoadPanel).GetMethod("OnListingSelectionChanged", All), typeof(PanelPatches), nameof(NoSteam));
            Patcher.Rewrite(typeof(EpicAchievementPanel).GetMethod("ShowPopup", All), typeof(PanelPatches), nameof(NoSteam));
            Patcher.AnswerYes(typeof(SteamHelper).GetMethod("IsAchieved", All));
            Patcher.Skip(typeof(SteamHelper).GetMethod("UnlockAchievement", All));
        }

        /// <summary>Never write or load a real save file.</summary>
        static void SaveFiles()
        {
            foreach (var method in Patcher.Methods(typeof(SavePanel), "SaveGame", "SaveRoutine", "QuickSave", "AutoSave"))
            {
                var answer = method.ReturnType == typeof(void) ? nameof(NoFiles)
                    : method.ReturnType == typeof(bool) ? nameof(NoSave)
                    : nameof(NoRoutine);
                Patcher.Before(method, typeof(PanelPatches), answer);
            }
            foreach (var method in Patcher.Methods(typeof(LoadPanel), "LoadRoutine", "QuickLoad"))
                Patcher.Before(method, typeof(PanelPatches), nameof(NoFiles));
            Patcher.Before(typeof(SavePanel).GetMethod("Snapshot", All), typeof(PanelPatches), nameof(NoRoutine));
            // the sample games in the lists have no file
            Patcher.IgnoreErrors(typeof(LoadPanel).GetMethod("OnListingSelectionChanged", All));
            Patcher.IgnoreErrors(typeof(SavePanel).GetMethod("OnSaveSelectionChanged", All));
        }

        static void NewGames()
        {
            foreach (var type in new[] { typeof(NewGamePanel), typeof(NewScenarioGamePanel) })
            {
                var methods = type.GetMethods(All | BindingFlags.DeclaredOnly).Where(m => m.ReturnType == typeof(void)).ToList();
                foreach (var method in methods.Where(m => m.Name.Contains("Buy")))
                    Patcher.Skip(method);
                foreach (var method in Patcher.Methods(type, "OnMapSelectionChanged", "OnScenarioSelectionChanged", "Refresh"))
                    Patcher.Skip(method);
                foreach (var method in methods.Where(m => m.Name.StartsWith("OnStart")))
                    Patcher.Before(method, typeof(PanelPatches), nameof(NoStart));
            }
        }

        static void CityNumbers()
        {
            foreach (var method in Patcher.Methods(typeof(RenderManager), "UpdateGroup"))
                Patcher.Skip(method);
            foreach (var method in Patcher.Methods(typeof(InfoViewPanel), "SetTabUnlockedState"))
                Patcher.Before(method, typeof(PanelPatches), nameof(TabUnlocked));
            Patcher.AnswerYes(typeof(TransportManager).GetMethod("TransportTypeLoaded", All));
            Patcher.Before(typeof(TerrainManager).GetMethod("GetTileFlatness", All), typeof(PanelPatches), nameof(Flat));
            Patcher.Before(typeof(PublicTransportLineInfo).GetMethod("OnVisibilityChanged", All), typeof(PanelPatches), nameof(HasLine));
            Patcher.After(typeof(ShelterAI).GetMethod("GetLocalizedStats", All), typeof(PanelPatches), nameof(Sheltered));
            Patcher.After(typeof(IndustryInfoViewPanel).GetMethod("UpdatePanel", All), typeof(PanelPatches), nameof(OreAndOil));
            Patcher.After(typeof(WaterFacilityAI).GetMethod("GetWaterRate", All), typeof(PanelPatches), nameof(Water));
            foreach (var method in Patcher.Methods(typeof(SchoolAI), "GetStudentCount").Where(m => m.GetParameters().Length == 5))
                Patcher.After(method, typeof(PanelPatches), nameof(Students));
            Patcher.Before(typeof(HotelAI).GetMethod("CheckLocationPopularity", All), typeof(PanelPatches), nameof(Popular));
            foreach (var method in typeof(DistrictManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(m => m.Name.Contains("Expenses")))
            {
                if (method.ReturnType == typeof(int)) Patcher.After(method, typeof(PanelPatches), nameof(Costs));
                if (method.ReturnType == typeof(long)) Patcher.After(method, typeof(PanelPatches), nameof(CostsLong));
            }
            Patcher.IgnoreErrors(typeof(DepotAI).GetMethod("BuildingDeactivated", All));      // the sample depot has no kind of transport
            foreach (var method in Patcher.Methods(typeof(CitizenManager), "GetGroupCitizenInfo"))
                Patcher.Before(method, typeof(PanelPatches), nameof(AnyPerson));
        }

        static void OtherWindows()
        {
            // these belong to the bar at the bottom of the screen, which is not part of one panel
            Patcher.Before(typeof(GameMainToolbar).GetMethod("ShowPoliciesPanel", All), typeof(PanelPatches), nameof(NoToolbar));
            Patcher.Before(typeof(GameMainToolbar).GetMethod("ShowEconomyPanel", All), typeof(PanelPatches), nameof(NoToolbar));
            Patcher.IgnoreErrors(typeof(BuySellInvestmentPanel).GetMethod("OnButtonClicked", All));      // it tells the economy window, which is not there
            Patcher.Skip(typeof(ChirpPanel).GetMethod("SetChirperImage", All));
            Patcher.Skip(typeof(WarningPhasePanel).GetMethod("RefreshReportsButtonVisibility", All));
            Patcher.Before(typeof(ExceptionPanel).GetMethod("OnCopy", All), typeof(PanelPatches), nameof(Copy));
        }

        /// <summary>Questions to Steam that need no other information get the answer 0 or false.</summary>
        static IEnumerable<CodeInstruction> NoSteam(IEnumerable<CodeInstruction> code)
        {
            foreach (var instruction in code)
            {
                if (instruction.operand is MethodInfo called && called.DeclaringType == typeof(PlatformService) && called.GetParameters().Length == 0
                    && (called.Name == "get_platformType" || called.ReturnType == typeof(bool)))
                {
                    instruction.opcode = OpCodes.Ldc_I4_0;
                    instruction.operand = null;
                }
                yield return instruction;
            }
        }

        static bool NoFiles()
        {
            Log("this saves or loads a game, which is not done here");
            return false;
        }

        static bool NoSave(ref bool __result)
        {
            __result = false;
            return NoFiles();
        }

        static bool NoRoutine(ref IEnumerator __result)
        {
            __result = new object[0].GetEnumerator();
            return false;
        }

        static bool NoStart()
        {
            Log("this starts a new game, which is not done here");
            return false;
        }

        static bool NoToolbar(MethodBase __originalMethod)
        {
            Log("this opens the " + (__originalMethod.Name.Contains("Policies") ? "policies" : "economy") + " window of the game, which is not shown here");
            return false;
        }

        static bool Copy(ExceptionPanel __instance)
        {
            GUIUtility.systemCopyBuffer = string.Join("\n", __instance.component.GetComponentsInChildren<UILabel>().Select(l => l.text).ToArray());
            return false;
        }

        static bool TabUnlocked(UIButton __0)
        {
            if (__0 != null) __0.isEnabled = true;
            return false;
        }

        static bool Flat(ref float __result)
        {
            __result = 0.72f;
            return false;
        }

        static bool HasLine(ushort ___m_LineID)
        {
            return ___m_LineID != 0;
        }

        static void Sheltered(ref string __result)
        {
            __result = __result.Replace(": 0 / ", ": 846 / ");
        }

        static void OreAndOil(IndustryInfoViewPanel __instance)
        {
            foreach (var name in new[] { "m_oreTab", "m_oilTab" })
            {
                var tab = Get<UIComponent>(__instance, name);
                if (tab != null) tab.isEnabled = true;
            }
        }

        static void Water(WaterFacilityAI __instance, ref int __result)
        {
            if (__result == 0) __result = __instance.m_waterIntake != 0 ? 1600 : -1600;
        }

        static void Students(ref int __4)
        {
            if (__4 == 0) __4 = 2350;
        }

        static bool Popular(HotelAI __instance, ImmaterialResourceManager.Resource __0, ref int __result)
        {
            __result = __instance.GetAttractivenessByResource(__0) * 7 / 10;
            return false;
        }

        static void Costs(ref int __result)
        {
            if (__result == 0) __result = 1248000;
        }

        static void CostsLong(ref long __result)
        {
            if (__result == 0) __result = 1248000;
        }

        static bool AnyPerson(ref CitizenInfo __result, ItemClass.Service __1)
        {
            var walker = __1 == ItemClass.Service.Tourism ? Samples.TouristWalker : Samples.ResidentWalker;
            __result = Singleton<CitizenManager>.instance.m_instances.m_buffer[walker].Info;
            return false;
        }
    }
}
