using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The game's list of panels and templates. Each is read the first time that something asks for it.</summary>
    static class PanelLibrary
    {
        static Func<string, UIComponent> read;
        static UIView view;

        static Dictionary<string, UIDynamicPanels.DynamicPanelInfo> Panels
        {
            get { return (Dictionary<string, UIDynamicPanels.DynamicPanelInfo>)Field(typeof(UIDynamicPanels), "m_CachedPanels").GetValue(UIView.library); }
        }

        public static void Make(UIView owner, Func<string, UIComponent> load)
        {
            view = owner;
            read = load;
            MakeTemplates();
            MakePanels();
        }

        static void MakePanels()
        {
            var library = ScriptableObject.CreateInstance<UIDynamicPanels>();
            library.m_DynamicPanels = new UIDynamicPanels.DynamicPanelInfo[0];
            Field(typeof(UIDynamicPanels), "m_CachedPanels").SetValue(library, new Dictionary<string, UIDynamicPanels.DynamicPanelInfo>());
            Field(typeof(UIView), "m_PanelsLibrary").SetValue(view, library);
            var methods = typeof(UIDynamicPanels).GetMethods(All | BindingFlags.DeclaredOnly);
            foreach (var method in methods.Where(m => !m.IsStatic && m.Name != "Hide" && !m.IsGenericMethodDefinition))
                if (method.GetParameters().Length > 0 && method.GetParameters()[0].ParameterType == typeof(string))
                    Patcher.Before(method, typeof(PanelLibrary), nameof(ReadPanel));
            // the game moves these panels along with their place in the city; here they stay where they are put
            Patcher.Skip(typeof(WorldInfoPanel).GetMethod("UpdatePosition", All));
        }

        static void MakeTemplates()
        {
            foreach (var method in Patcher.Methods(typeof(UITemplateManager), "Get", "Peek", "GetAsGameObject"))
                if (method.IsStatic && !method.IsGenericMethodDefinition && method.GetParameters().Length == 1)
                    Patcher.Before(method, typeof(PanelLibrary), nameof(ReadAskedTemplate));
            Patcher.Before(typeof(PedestrianZoneWorldInfoPanel).GetMethod("SpawnCategory", All), typeof(PanelLibrary), nameof(FillCategory));
        }

        /// <summary>One of the game's panels, hidden until it gets opened. Null when it cannot be made.</summary>
        public static UIComponent Panel(string name)
        {
            if (name == null) return null;
            var panels = Panels;
            if (panels.TryGetValue(name, out var known)) return known?.instance;
            panels[name] = null;      // a panel that asks for itself while it is made gets nothing
            try
            {
                var ui = read("game:hidden/" + name);
                ui.name = "(Library) " + name;      // the name it has in the game
                Field(typeof(UIComponent), "m_IsVisible").SetValue(ui, false);
                FillMilestones(ui);
                PanelStart.Prepare(ui);
                panels[name] = Entry(name, ui, view, true);
                ui.gameObject.SetActive(true);
                if (GameScreen.Container != null) GameScreen.Container.AttachUIComponent(ui.gameObject);
                return ui;
            }
            catch (Exception e)
            {
                Log("no panel " + name + ": " + e);
                panels.Remove(name);
                return null;
            }
        }

        /// <summary>The game's panels whose names are in the mod's dll.</summary>
        public static List<string> PanelsNamedIn(string dll, string uiXml)
        {
            var found = new List<string>();
            try
            {
                var latin1 = Encoding.GetEncoding(28591);
                var text = latin1.GetString(File.ReadAllBytes(dll)).Replace("\0", "");      // names in the code have two bytes for each letter
                var list = Path.Combine(Path.GetDirectoryName(uiXml), "panels/list.txt");
                foreach (var name in File.ReadAllLines(list).Select(l => l.Trim()).Where(l => l.Length > 0))
                    if (Regex.IsMatch(text, "(?<![A-Za-z])" + name + "(?![A-Za-z])")) found.Add(name);
            }
            catch (Exception e)
            {
                Log("the panels of the mod are not known: " + e.Message);
            }
            return found;
        }

        static bool IsListOfMilestones(Type type) => type.IsArray && typeof(MilestoneInfo).IsAssignableFrom(type.GetElementType());

        /// <summary>Lists of milestones in a panel lost their entries when the panel was exported.</summary>
        static void FillMilestones(UIComponent ui)
        {
            foreach (var script in ui.GetComponentsInChildren<MonoBehaviour>(true))
                foreach (var field in script.GetType().GetFields(All).Where(f => IsListOfMilestones(f.FieldType)))
                {
                    var list = (MilestoneInfo[])field.GetValue(script);
                    var kind = field.FieldType == typeof(MilestoneInfo[]) ? typeof(ManualMilestone) : field.FieldType.GetElementType();
                    for (int i = 0; list != null && i < list.Length; i++)
                    {
                        if (list[i] != null) continue;
                        list[i] = (MilestoneInfo)ScriptableObject.CreateInstance(kind);
                        list[i].name = "Sample milestone " + i;
                    }
                }
        }

        static void ReadPanel(object[] __args)
        {
            var name = (string)__args[0];
            bool known = name == null || Panels.ContainsKey(name);
            var ui = Panel(name);
            if (!known && ui != null) PanelStart.StartNow(ui);
        }

        static void ReadAskedTemplate(object[] __args)
        {
            ReadTemplate((string)__args[0]);
        }

        static void ReadTemplate(string name)
        {
            var manager = Singleton<UITemplateManager>.instance;
            var templates = (Dictionary<string, UIComponent>)Field(typeof(UITemplateManager), "m_Templates").GetValue(manager);
            if (name == null || templates.TryGetValue(name, out var known) && known != null) return;
            try
            {
                var template = read("game:templates/" + name);
                templates[name] = template;
                ColorPickers.AddTo(template);
                template.transform.SetParent(manager.transform, false);
            }
            catch (Exception e)
            {
                Log("no template " + name + ": " + e.Message);
            }
        }

        static readonly string[] pedestrianBuildings =
        {
            "Small Cargo Service Point", "Large Cargo Service Point", "Large Garbage Service Point",
            "Small Pedestrian Area Service Point", "Large Pedestrian Area Service Point",
            "Regular Plaza", "Flower Plaza 01", "Large Fountain Plaza",
            "Financial Plaza 01", "Financial Plaza 02", "Food Truck Plaza 01",
            "Ice Cream Stand Plaza 01", "Future Plaza", "Shopping Plaza",
        };

        /// <summary>The panel of a pedestrian area lists buildings to unlock. The exported panel only has their number.</summary>
        static void FillCategory(object[] __args)
        {
            foreach (var template in new[] { "AirportPolicyTemplate", "PedZoneTitleTemplate", "PedZoneUnlockableTemplate" }) ReadTemplate(template);
            var category = __args.OfType<PedZoneUnlockableCategory>().First();
            var categories = new[] { "PEDUNLOCK_SERVICEPOINTS", "PEDUNLOCK_DECORATION", "PEDUNLOCK_ZONES", "PEDUNLOCK_VISITORS" };
            var before = categories.TakeWhile(c => c != category.m_titleLocaleID);
            var names = pedestrianBuildings.Skip(before.Sum(c => c == "PEDUNLOCK_SERVICEPOINTS" ? 5 : 3)).ToArray();
            for (int i = 0; i < category.m_unlockables.Length; i++)
            {
                if (category.m_unlockables[i].m_building != null) continue;
                var info = Samples.Info<BuildingInfo>(names[i % names.Length], ItemClass.Service.Beautification);
                var milestone = ScriptableObject.CreateInstance<StatisticMilestone>();
                milestone.name = info.name;
                milestone.m_value = StatisticWithText();
                milestone.m_targetLatestInt = 60 + i * 5;
                info.m_UnlockMilestone = milestone;
                category.m_unlockables[i].m_building = info;
            }
        }

        /// <summary>A kind of number that the game has a text for.</summary>
        static StatisticType StatisticWithText()
        {
            foreach (StatisticType type in Enum.GetValues(typeof(StatisticType)))
                if (type >= 0 && Locale.Exists("MILESTONE_STAT_LONGDESC", type.ToString())) return type;
            return StatisticType.CitizenHappiness;
        }
    }
}
