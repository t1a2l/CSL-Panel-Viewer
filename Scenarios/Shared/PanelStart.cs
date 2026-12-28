using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>What happens to a panel after it is made and before it is opened.
    /// In the game all panels were made, and had their first start, when the city was loaded.
    /// Here a panel is made when something asks for it, so that is made up for at once.</summary>
    class PanelStart : MonoBehaviour
    {
        /// <summary>Scripts that had their start already, so that Unity does not start them again.</summary>
        static readonly HashSet<MonoBehaviour> started = new HashSet<MonoBehaviour>();
        static readonly HashSet<MethodBase> patched = new HashSet<MethodBase>();
        static readonly List<UIComponent> waiting = new List<UIComponent>();

        public static void Patch()
        {
            Patcher.Before(typeof(PublicTransportLineInfo).GetMethod("SetLineID", All), typeof(PanelStart), nameof(RowReady));
        }

        /// <summary>Things that a panel expects to find when it is made.</summary>
        public static void Prepare(UIComponent ui)
        {
            ColorPickers.AddTo(ui);
            MakeTooltip(ui);
            foreach (var story in ui.GetComponentsInChildren<StoryMessagePanel>(true))
            {
                var fireworks = Field(typeof(StoryMessagePanel), "m_fireworks");
                if (fireworks.GetValue(story) as ParticleSystem) continue;
                var asleep = new GameObject("Fireworks");
                asleep.SetActive(false);
                fireworks.SetValue(story, asleep.AddComponent<ParticleSystem>());
            }
            foreach (var report in ui.GetComponentsInChildren<DisasterReportPanel>(true))
                Field(typeof(DisasterReportPanel), "m_warningPhasePanel").SetValue(report, Dormant<WarningPhasePanel>());
        }

        /// <summary>Starts a panel that another panel opens. What it does when a city was loaded follows after this frame.</summary>
        public static void StartNow(UIComponent ui)
        {
            foreach (var script in ui.GetComponentsInChildren<MonoBehaviour>(true).Where(s => s.enabled && s is UICustomControl))
            {
                var start = FindOwn(script.GetType(), "Start");
                if (start != null && start.ReturnType == typeof(void)) RunOnce(script, start);
            }
            waiting.Add(ui);
        }

        /// <summary>What these panels do when a city has been loaded.</summary>
        public static void CityLoaded(UIComponent ui)
        {
            foreach (var script in ui.GetComponentsInChildren<MonoBehaviour>(true).Where(s => s is PublicTransportDetailPanel || s is StoryMessagePanel))
                try
                {
                    Call(script, "OnLevelLoaded", SimulationManager.UpdateMode.NewGameFromMap);
                }
                catch (Exception e)
                {
                    Debug.LogException(e.InnerException ?? e);
                }
        }

        void LateUpdate()
        {
            if (waiting.Count == 0) return;
            var panels = waiting.ToArray();
            waiting.Clear();
            foreach (var ui in panels)
                if (ui != null) CityLoaded(ui);
        }

        /// <summary>The small box with a text that appears beside the mouse, in the style of the first panel.</summary>
        static void MakeTooltip(UIComponent ui)
        {
            var view = UIView.GetAView();
            if (view.defaultTooltipBox != null) return;
            var like = ui.GetComponentsInChildren<UILabel>(true).FirstOrDefault(l => l.font != null && l.atlas != null);
            if (like == null) return;
            var box = (UILabel)view.AddUIComponent(typeof(UILabel));
            box.name = "DefaultTooltip";
            box.atlas = like.atlas;
            box.font = like.font;
            box.backgroundSprite = "InfoviewPanel";
            box.color = new Color32(0, 0, 0, 235);
            box.textColor = new Color32(255, 255, 255, 255);
            box.padding = new RectOffset(10, 10, 6, 6);
            box.textScale = 0.8f;
            box.isInteractive = false;
            box.isVisible = false;
            view.defaultTooltipBox = box;
        }

        /// <summary>The list of lines fills a row before it has been shown, so before Unity woke the row's scripts.</summary>
        static void RowReady(PublicTransportLineInfo __instance)
        {
            if (Field(typeof(PublicTransportLineInfo), "m_VehicleSelectorContainer").GetValue(__instance) as UnityEngine.Object) return;
            var scripts = __instance.GetComponentsInChildren<MonoBehaviour>(true).Where(s => s is UICustomControl && !started.Contains(s));
            foreach (var script in scripts.OrderBy(s => s == __instance))      // the row itself last, it uses the others
            {
                var awake = FindOwn(script.GetType(), "Awake");
                if (awake != null) RunOnce(script, awake);
            }
        }

        /// <summary>The method without arguments that Unity would call: the one of the class itself, or else of the nearest class it is based
        /// on.</summary>
        static MethodInfo FindOwn(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var method = type.GetMethod(name, All | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (method != null) return method;
            }
            return null;
        }

        static void RunOnce(MonoBehaviour script, MethodInfo method)
        {
            if (patched.Add(method)) Patcher.Before(method, typeof(PanelStart), nameof(NotTwice));
            try
            {
                method.Invoke(script, null);
            }
            catch (Exception e)
            {
                Debug.LogException(e.InnerException ?? e);
            }
            started.Add(script);
        }

        static bool NotTwice(MonoBehaviour __instance)
        {
            return !started.Contains(__instance);
        }
    }
}
