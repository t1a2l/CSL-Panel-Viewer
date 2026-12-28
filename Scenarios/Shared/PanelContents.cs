using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.Packaging;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>Windows that the game opens with a text, an amount or a list. This gives them one.</summary>
    static class PanelContents
    {
        public static void Fill(string name, UIComponent ui)
        {
            var scripts = ui.GetComponents<MonoBehaviour>();
            var script = scripts.FirstOrDefault(s => s.GetType().Name == name) ?? scripts.FirstOrDefault(s => s is UICustomControl);
            Samples.Try(name, () => Fill(name, ui, script));
        }

        static void Fill(string name, UIComponent ui, MonoBehaviour script)
        {
            switch (name)
            {
                case "BailoutPanel":
                    Call(script, "SetAmount", 50000);
                    break;
                case "BuySellInvestmentPanel":
                    Call(script, "SetInvestment", (byte)0);
                    break;
                case "ConfirmPanel":
                    Call(script, "SetMessage", "Delete line", "Are you sure you want to delete Harbor Line?");
                    break;
                case "ExitConfirmPanel":
                    Call(script, "SetMessage", "Quit", "Unsaved progress will be lost. Do you want to quit?");
                    break;
                case "WaitPanel":
                    Call(script, "SetMessage", "Please wait", "Saving Sample City...");
                    break;
                case "TimerConfirmPanel":
                    Call(script, "SetMessage", "Keep these display settings?", "The old settings return in {0} seconds.");
                    break;
                case "ExceptionPanel":
                    Call(script, "SetMessage", "An error occurred", "NullReferenceException: Object reference not set to an instance of an object\n"
                        + "  at SampleMod.SamplePanel.UpdateBindings ()\n  at WorldInfoPanel.LateUpdate ()", false);
                    break;
                case "MessageBoxPanel":
                    FillMessageBox(ui);
                    break;
                case "EpicAchievementPanel":
                    Get<UILabel>(script, "m_Name").text = Locale.Get("ACH_TITLE", "AirlineTycoon");
                    Get<UILabel>(script, "m_Description").text = Locale.Get("ACH_DESC", "AirlineTycoon");
                    break;
                case "GameAreaInfoPanel":
                    Field(typeof(GameAreaInfoPanel), "m_AreaIndex").SetValue(script, 0);
                    Call(script, "ShowInternal", 0);
                    break;
                case "HotelChainPanel":
                    Call(script, "OnBecameVisible");
                    break;
                case "AcademicYearReportPanel":
                    Call(script, "PopupPanel", new List<byte> { Samples.Campus }, (byte)0, false);
                    break;
                case "ParkAreaUnlockingPanel":
                    FillParkUnlocking(script);
                    break;
                case "StoryMessagePanel":
                    FillStory(ui);
                    break;
                case "DisasterReportPanel":
                    FillDisasterReports(script);
                    break;
                case "ChirpOptionsPanel":
                    FillChirpers(script);
                    break;
                case "NewGamePanel":
                    FillNewGames(ui);
                    break;
                case "DistrictWorldInfoPanel":
                    FillStyles(ui);
                    break;
                case "HappinessInfoViewPanel":
                    var bar = ColorBars.Picture(new Color(0.85f, 0.2f, 0.15f, 1f), new Color(0.95f, 0.8f, 0.2f, 1f), new Color(0.35f, 0.8f, 0.2f, 1f));
                    foreach (var sprite in ui.GetComponentsInChildren<UITextureSprite>(true)) sprite.texture = bar;
                    break;
                case "LoadPanel":
                case "SavePanel":
                    FillSaves(script);
                    break;
                case "DebugOutputPanel":
                    foreach (var line in new[] { "Sample Mod 1.2 enabled", "Sample Mod: 24 buildings found", "Sample Mod: settings saved" })
                        DebugOutputPanel.AddMessage(PluginManager.MessageType.Message, line);
                    break;
            }
        }

        static void Show(UIComponent part, bool visible)
        {
            if (part != null) part.isVisible = visible;
        }

        static void SetText(MonoBehaviour panel, string label, string text)
        {
            var found = Get<UILabel>(panel, label);
            if (found != null) found.text = text;
        }

        static void FillMessageBox(UIComponent ui)
        {
            foreach (var label in ui.GetComponentsInChildren<UILabel>(true))
            {
                if (label.name == "Caption") label.text = "Mod updated";
                else if (label.text == ":D") label.text = "Sample Mod has a new version. Open its options to see what changed.";
            }
        }

        static void FillStyles(UIComponent ui)
        {
            var styles = ui.Find<UIDropDown>("StyleDropdown");
            if (styles == null) return;
            styles.items = new[] { "Default", "European", "Sample Style" };
            styles.selectedIndex = 0;
        }

        static void FillStory(UIComponent ui)
        {
            foreach (var part in new[] { "PanelWin", "PanelLose", "PanelFine", "PanelReason", "PanelRestart", "PanelWon" }) Show(ui.Find(part), false);
            ui.Find<UILabel>("Caption").text = "A new beginning";
            ui.Find<UILabel>("MessageText").text = "The harbor is open again and the first ships are on their way. "
                + "Reach 50,000 citizens to bring the festival to town.";
            var reward = "You have gained " + 250000.ToString("C0", new CultureInfo("en-US")) + " money!";
            foreach (var label in ui.Find("PanelReward").GetComponentsInChildren<UILabel>(true)) label.text = reward;
            foreach (var part in new[] { "PanelMessage", "PanelReward", "PanelOK" }) Show(ui.Find(part), true);
        }

        static void FillParkUnlocking(MonoBehaviour panel)
        {
            var milestone = ScriptableObject.CreateInstance<ManualMilestone>();
            milestone.name = milestone.m_name = "Amusement Park Level 4";
            Field(panel.GetType(), "m_unlockAllIsEnabled").SetValue(panel, false);
            Call(panel, "OnMilestoneUnlocked", milestone);

            var button = Get<UIButton>(panel, "m_ParkButton");
            if (button.objectUserData == null)
            {
                button.objectUserData = Samples.Park;
                button.text = "Sunset Park ";
                Get<UILabel>(panel, "m_ParkLabel").text = StringUtils.SafeFormat(Locale.Get("PAUNLOCKINGPANEL_PARKBUTTONLABEL"), "4");
            }
            Show(Get<UILabel>(panel, "m_levelBonusLabel"), false);

            var unlocked = Get<UITemplateList<UIComponent>>(panel, "m_UnlockedItems");
            if (unlocked.items.Count > 0) return;
            var names = new[] { "Ferris Wheel", "Rollercoaster", "Pirate Ship Ride", "Haunted House" };
            unlocked.SetItemCount(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                var label = unlocked.items[i].Find<UILabel>("Name");
                if (label != null) label.text = names[i];
                var picture = unlocked.items[i].Find<UISprite>("Thumbnail");
                if (picture != null) picture.spriteName = "ThumbnailBuildingDefault";
            }
        }

        static void FillNewGames(UIComponent ui)
        {
            foreach (var tabs in ui.GetComponentsInChildren<UITabstrip>(true))
                foreach (var tab in tabs.GetComponentsInChildren<UIButton>(true)) tab.isEnabled = true;
            foreach (var panel in ui.GetComponentsInChildren<NewGamePanel>(true))
                FillNewGame(panel, new[] { "Harbor Bay", "Green Plains", "Two Rivers", "Sandy Beach", "Foggy Hills" });
            foreach (var panel in ui.GetComponentsInChildren<NewScenarioGamePanel>(true))
            {
                FillNewGame(panel, new[] { "Ferry Empire", "Fix the Traffic", "Island Hopping", "Trains!" });
                SetText(panel, "m_ScenarioDescription", "Bring 20,000 visitors to the harbor with ferries before the year ends.");
            }
        }

        static void FillNewGame(MonoBehaviour panel, string[] names)
        {
            Show(Get<UIComponent>(panel, "m_DLCNotOwnedPanel"), false);
            var list = Get<UIListBox>(panel, "m_FileList");
            list.items = names;
            list.selectedIndex = 0;
            SetText(panel, "m_Theme", "Map theme: Temperate");
            SetText(panel, "m_BuildableArea", "Suitable area for building: 72 %");
            SetText(panel, "m_Author", "Created by Sample Author");
            SetResource(panel, "Oil", 0.35f);
            SetResource(panel, "Ore", 0.5f);
            SetResource(panel, "Forestry", 0.8f);
            SetResource(panel, "Fertility", 0.65f);
            SetResource(panel, "Water", 0.4f);
            foreach (var choice in panel.GetComponentsInChildren<UIDropDown>(true))
            {
                bool empty = choice.items.Length == 0 || choice.items[0].StartsWith("fgdf");      // the game's own filler text
                if (!empty) continue;
                choice.items = new[] { "None" };
                choice.selectedIndex = 0;
            }
            var start = Get<UIComponent>(panel, "m_StartButton");
            if (start != null) start.isEnabled = true;
        }

        static void SetResource(MonoBehaviour panel, string name, float amount)
        {
            var bar = Get<UIProgressBar>(panel, "m_" + name + "Resources");
            if (bar != null) bar.value = amount;
            Show(Get<UIComponent>(panel, "m_" + name + "NoResources"), false);
        }

        static readonly string[] damage =
        {
            "totalCitizensLost", "totalBuildingsDestroyed", "totalRoadMetersDestroyed", "totalTrainTrackMetersDestroyed",
            "totalPowerLineMetersDestroyed", "totalBuildingFires", "totalForestFires", "totalBuildingsUpgraded",
        };

        static void FillDisasterReports(MonoBehaviour panel)
        {
            var reports = Get<IList>(panel, "m_reports");
            // the numbers are in the order of the list above
            AddDisasterReport(reports, "Meteor strike", 12, 27, 840, 0, 260, 9, 14, 0);
            AddDisasterReport(reports, "Forest fire", 0, 2, 0, 0, 0, 5, 180, 0);
            AddDisasterReport(reports, "Tornado", 3, 11, 320, 90, 410, 0, 0, 0);
            var list = Get<UIListBox>(panel, "m_listBox");
            list.items = new[] { "Meteor strike", "Forest fire", "Tornado" };
            list.selectedIndex = 0;
            Call(panel, "Refresh");
        }

        static void AddDisasterReport(IList reports, string name, params uint[] numbers)
        {
            var type = reports.GetType().GetGenericArguments()[0];
            var report = Activator.CreateInstance(type, true);
            var day = Singleton<SimulationManager>.instance.m_currentGameTime.AddDays(-9 * reports.Count - 2);
            Field(type, "m_expiryDate").SetValue(report, day.AddYears(1));
            Field(type, "m_title").SetValue(report, day.ToString("dd/MM/yyyy"));
            var names = Field(type, "m_disasterNames");
            var text = names.FieldType.GetNestedTypes(All).First(t => t.Name == "String");
            names.SetValue(report, Activator.CreateInstance(text, name));
            for (int i = 0; i < numbers.Length; i++) Field(type, damage[i]).SetValue(report, numbers[i]);
            reports.Add(report);
        }

        /// <summary>The birds to choose from: every one that the game's pictures have in all its states.</summary>
        static void FillChirpers(MonoBehaviour panel)
        {
            var loader = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("CSLHarness.GamePanelLoader")).First(t => t != null);
            var atlas = (UITextureAtlas)loader.GetMethod("Atlas", All).Invoke(null, new object[] { "ChirperAtlas" });
            var names = atlas.sprites.Select(s => s.name).Where(n => atlas[n + "Hovered"] != null && atlas[n + "Pressed"] != null).ToArray();
            var owner = Dormant<ChirpPanel>();
            Field(typeof(ChirpPanel), "m_ChirperAtlas").SetValue(owner, atlas);

            var setsField = Field(typeof(ChirpPanel), "m_ChirperSet");
            var type = setsField.FieldType.GetElementType();
            var sets = Array.CreateInstance(type, names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                var set = Activator.CreateInstance(type, true);
                Field(type, "m_SetName").SetValue(set, names[i]);
                Field(type, "m_Normal").SetValue(set, names[i]);
                Field(type, "m_Pressed").SetValue(set, names[i] + "Pressed");
                Field(type, "m_Hovered").SetValue(set, names[i] + "Hovered");
                Field(type, "m_Achievement").SetValue(set, "");
                sets.SetValue(set, i);
            }
            setsField.SetValue(owner, sets);
            Field(typeof(ChirpPanel), "m_visibleSet").SetValue(owner, names[0]);
            panel.GetType().GetProperty("owner", All).SetValue(panel, owner, null);
        }

        static void FillSaves(MonoBehaviour panel)
        {
            AddSave(panel, "Sample City", "45,000", "$84,500,000", 1);
            AddSave(panel, "Harbor Town", "12,500", "$3,120,000", 4);
            AddSave(panel, "Old Valley", "87,300", "$212,000,000", 19);
            var list = Get<UIListBox>(panel, panel is SavePanel ? "m_FileList" : "m_SaveList");
            list.items = (string[])Call(panel, "GetListingItems");
            list.selectedIndex = 0;
            if (!(panel is LoadPanel)) return;

            // the game reads these from the save file
            ShowText(panel, "m_CityName", "Sample City");
            ShowText(panel, "m_Population", "45,000");
            ShowText(panel, "m_Cash", "$84,500,000");
            ShowText(panel, "m_MapTheme", "Temperate");
            foreach (var part in new[] { "m_PopulationLabel", "m_CashLabel", "m_MapThemeLabel", "m_saveStatsPanel" }) Show(Get<UIComponent>(panel, part), true);
            Show(Get<UIComponent>(panel, "m_labelNoSearchResults"), false);
            var load = Get<UIComponent>(panel, "m_LoadButton");
            if (load != null) load.isEnabled = true;
        }

        static void ShowText(MonoBehaviour panel, string label, string text)
        {
            SetText(panel, label, text);
            Show(Get<UILabel>(panel, label), true);
        }

        static void AddSave(MonoBehaviour panel, string city, string population, string cash, int daysAgo)
        {
            var file = (Package.Asset)FormatterServices.GetUninitializedObject(typeof(Package.Asset));
            var day = DateTime.Now.AddDays(-daysAgo);
            var data = new SaveGameMetaData
            {
                cityName = city,
                population = population,
                cash = cash,
                timeStamp = day,
                environment = "Temperate",
                mods = new ModInfo[0],
                assets = new ModInfo[0],
            };
            Call(panel, "AddToListing", city, day, file, data, true, false);
        }
    }
}
