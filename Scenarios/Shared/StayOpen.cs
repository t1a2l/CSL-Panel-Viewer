using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Keeps the panel that was asked for on the screen. Closing it does nothing, and neither do buttons that go to another window of the
    /// game: those are in the list of panels.</summary>
    static class StayOpen
    {
        static readonly Regex opensAnotherWindow = new Regex(
            "^(On)?Open.*(Panel|PanelDefaultTab|PanelButtonClicked|Investments)$"
            + "|^OnLinesOverviewClicked$|^OnCampusOverviewClicked$|^OnBudgetClicked$|^OnViewCampus$"
            + "|^OnModifyLineClicked$|^OnInvestmentsButtonClicked$|^OnAdjustRoadButton$|^OnParkButtonClicked$|^OnSpectateBuilding$");
        static readonly Regex pauseMenuEntry = new Regex("^(New|Load|Save|Reload|Update)[A-Z]|^Options$|^Statistics$|^TutorialsLogPanel$|^Quit");
        static readonly string[] closing = { "OnCloseButton", "OnClosed", "OnClose" };
        static readonly string[] closingStory = { "OnOkayButton", "OnExitToMainMenu", "OnRestartButton" };

        static UIComponent shown;
        static string shownName;

        /// <summary>From now on this panel stays open.</summary>
        public static void Keep(string name, UIComponent ui)
        {
            shownName = name;
            shown = ui;
        }

        static bool CanBeHandler(MethodInfo method)
        {
            return method.ReturnType == typeof(void) && !method.IsStatic && !method.IsAbstract && !method.IsGenericMethodDefinition;
        }

        public static void Patch()
        {
            foreach (var type in GameTypes().Where(t => typeof(UICustomControl).IsAssignableFrom(t) && !t.IsGenericTypeDefinition))
                foreach (var method in type.GetMethods(All | BindingFlags.DeclaredOnly).Where(CanBeHandler))
                {
                    if (OpensAnother(type, method))
                        Patcher.Before(method, typeof(StayOpen), nameof(NotElsewhere));
                    else if (closing.Contains(method.Name) || type == typeof(StoryMessagePanel) && closingStory.Contains(method.Name))
                        Patcher.Before(method, typeof(StayOpen), nameof(NotClosed));
                }
            foreach (var method in Patcher.Methods(typeof(UIDynamicPanels), "Hide").Where(m => !m.IsStatic && !m.IsGenericMethodDefinition))
                if (method.GetParameters().Length > 0 && method.GetParameters()[0].ParameterType == typeof(string))
                    Patcher.Before(method, typeof(StayOpen), nameof(NotHidden));
        }

        static bool OpensAnother(Type type, MethodInfo method)
        {
            return opensAnotherWindow.IsMatch(method.Name)
                || type == typeof(PauseMenu) && method.GetParameters().Length == 0 && pauseMenuEntry.IsMatch(method.Name);
        }

        static bool NotElsewhere()
        {
            if (shown == null) return true;
            Log("this opens another window of the game, pick it in the list instead");
            return false;
        }

        static bool NotClosed(Component __instance)
        {
            if (shown == null || !__instance.transform.IsChildOf(shown.transform)) return true;
            Log("this closes the panel, which stays open here");
            return false;
        }

        static bool NotHidden(object[] __args)
        {
            if (shown == null || (string)__args[0] != shownName) return true;
            Log("this closes the panel, which stays open here");
            return false;
        }
    }
}
