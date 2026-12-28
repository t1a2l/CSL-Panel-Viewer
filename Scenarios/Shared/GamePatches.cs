using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework.Threading;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Answers for the game's methods that need Steam or a running city. Every panel needs these.</summary>
    static class GamePatches
    {
        /// <summary>The area that all buildings are in, for the panels of areas. 0 is none.</summary>
        public static byte ParkHere;

        public static void Apply()
        {
            LogMissingTypes();
            // a few of the game's classes cannot load here, which makes the game's own search for panels fail
            var search = typeof(WorldInfoPanel).GetMethod("GetEnumerableOfType", All).MakeGenericMethod(typeof(WorldInfoPanel));
            Patcher.Before(search, typeof(GamePatches), nameof(PanelTypes));

            AnswerForSteam();
            UnlockEverything();
            DoActionsNow();
            StayAtPanel();
            AnswerForCity();
        }

        static void LogMissingTypes()
        {
            try
            {
                typeof(BuildingInfo).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                foreach (var message in e.LoaderExceptions.Select(x => x == null ? "null" : x.Message + " | " + (x as TypeLoadException)?.TypeName).Distinct())
                    Log("type load: " + message);
            }
        }

        static void AnswerForSteam()
        {
            Patcher.Skip(typeof(UITextField).GetMethod("FilterText", All));      // the profanity filter
            Patcher.AnswerYes(typeof(SteamHelper).GetMethod("IsDLCOwned", All));
            foreach (var method in typeof(LoadingManager).GetMethods().Where(m => m.Name == "SupportsExpansion"))
                Patcher.AnswerYes(method);
            var controllerButtons = typeof(SteamController).GetMethods(All | BindingFlags.DeclaredOnly)
                .Where(m => m.ReturnType == typeof(bool) && !m.IsGenericMethodDefinition)
                .Where(m => m.Name.StartsWith("GetDigital") || m.Name == "GetAnyDigitalActionDown");
            foreach (var method in controllerButtons)
                Patcher.AnswerNo(method);
        }

        static void UnlockEverything()
        {
            foreach (var method in Patcher.Methods(typeof(UnlockManager), "Unlocked").Where(m => m.ReturnType == typeof(bool)))
                Patcher.AnswerYes(method);
            foreach (var method in Patcher.Methods(typeof(DistrictManager), "IsPolicyLoaded"))
                Patcher.AnswerYes(method);
            foreach (var method in OfAllKinds<MilestoneInfo>("IsPassed"))
                Patcher.AnswerYes(method);
        }

        /// <summary>What a button asks the simulation to do is done at once, because no simulation runs.</summary>
        static void DoActionsNow()
        {
            foreach (var method in Patcher.Methods(typeof(SimulationManager), "AddAction"))
                Patcher.Before(method.IsGenericMethodDefinition ? method.MakeGenericMethod(typeof(bool)) : method, typeof(GamePatches), nameof(DoNow));
            Patcher.Before(typeof(DispatcherBase).GetMethod("Dispatch", new[] { typeof(Action) }), typeof(GamePatches), nameof(DoNow));
        }

        /// <summary>Buttons that leave the panel for the city: move the building, go to it, show its routes.
        /// There is no city, so the panel stays.</summary>
        static void StayAtPanel()
        {
            foreach (var type in GameTypes().Where(t => typeof(WorldInfoPanel).IsAssignableFrom(t)))
                foreach (var method in Patcher.Methods(type, "TempHide", "OnRelocateBuilding", "OnShowHideRoutesButtonClicked", "OnLocationMarkerClicked"))
                    Patcher.Skip(method);
            // a loaded game stops the program from closing, to unload the city first
            Patcher.Skip(typeof(LoadingManager).GetMethod("OnApplicationQuit", All));
        }

        /// <summary>What the game works out from its maps, routes and running city.</summary>
        static void AnswerForCity()
        {
            var students = typeof(DistrictPark).GetMethods(All).First(m => m.Name == "CalculateExchangeStudentAttractiveness");
            Patcher.Before(students, typeof(GamePatches), students.ReturnType == typeof(float) ? nameof(SomeFloat) : nameof(SomeInt));
            Patcher.Before(typeof(SportMatchAI).GetMethod("SetColor", All | BindingFlags.DeclaredOnly), typeof(GamePatches), nameof(TeamColor));
            foreach (var method in OfAllKinds<VehicleAI>("GetProgressStatus"))
                Patcher.After(method, typeof(GamePatches), nameof(OnLine));
            foreach (var method in OfAllKinds<GuideTriggerBase>("Activate", "Deactivate", "Disable").Where(m => m.ReturnType == typeof(void)))
                Patcher.Skip(method);
            Patcher.Before(typeof(EventAI).GetMethod("CountVisitors", All), typeof(GamePatches), nameof(Visitors));
            // the exported panel has no list of things to unlock
            Patcher.IgnoreErrors(typeof(PedestrianZoneWorldInfoPanel).GetMethod("SpawnCategory", All));
            // no race has been driven yet, which the game does not expect
            Patcher.IgnoreErrors(typeof(RaceEventWorldInfoPanel).GetMethod("UpdateRankings", All));
            foreach (var method in Patcher.Methods(typeof(RenderManager), "UpdateInstance"))
                Patcher.Skip(method);
            Patcher.Before(typeof(BuildingManager).GetMethods(All).First(m => m.Name == "FindTransportBuilding"), typeof(GamePatches), nameof(AnyStation));
            Patcher.Before(typeof(DistrictManager).GetMethod("GetPark", new[] { typeof(Vector3) }), typeof(GamePatches), nameof(InPark));
            Patcher.Before(typeof(TransportLine).GetMethod("CalculatePassengerCount", All), typeof(GamePatches), nameof(Waiting));
        }

        /// <summary>The methods with these names in a class of the game and in every class that is based on it.</summary>
        static IEnumerable<MethodInfo> OfAllKinds<T>(params string[] names)
        {
            return GameTypes().Where(t => typeof(T).IsAssignableFrom(t)).SelectMany(t => Patcher.Methods(t, names)).Where(m => !m.IsAbstract);
        }

        static bool PanelTypes(ref IEnumerable<Type> __result)
        {
            __result = GameTypes().Where(t => t.IsClass && !t.IsAbstract && t.IsSubclassOf(typeof(WorldInfoPanel))).ToArray();
            return false;
        }

        static bool DoNow(object[] __args)
        {
            var work = __args[__args.Length - 1];
            try
            {
                if (work is Action action)
                    action();
                else if (work is IEnumerator steps)
                    while (steps.MoveNext()) { }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            return !(work is Action);
        }

        static bool SomeFloat(ref float __result)
        {
            __result = 12f;
            return false;
        }

        static bool SomeInt(ref int __result)
        {
            __result = 12;
            return false;
        }

        static bool TeamColor(ref EventData __1, Color32 __2)
        {
            __1.m_color = __2;
            return false;
        }

        /// <summary>How far a vehicle is on its line comes from its route. The last stop is used instead.</summary>
        static void OnLine(ref bool __result, ref Vehicle __1)
        {
            if (__1.m_transportLine != 0) __result = true;
        }

        static bool Visitors(ref int __2, ref int __3, ref int __4)
        {
            __2 = 340;
            __3 = 180;
            __4 = 900;
            return false;
        }

        static bool AnyStation(ref ushort __result)
        {
            __result = Samples.Monument;
            return false;
        }

        static bool InPark(ref byte __result)
        {
            __result = ParkHere;
            return ParkHere == 0;
        }

        /// <summary>People at a stop, a different number at each.</summary>
        static bool Waiting(ushort __0, ref int __result)
        {
            __result = 4 + __0 * 37 % 29;
            return false;
        }
    }
}
