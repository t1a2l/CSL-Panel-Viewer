using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLScenario
{
    /// <summary>In the game the simulation thread lets the tool in use look where the mouse is. There is no simulation here, so this does it for each picture.</summary>
    public class ToolSteps : MonoBehaviour
    {
        readonly HashSet<string> told = new HashSet<string>();
        static readonly FieldInfo inside = Fake.Field(typeof(ToolController), "m_isInsideUI"), typing = Fake.Field(typeof(ToolController), "m_hasInputFocus");
        void Update()
        {
            var tools = ToolsModifierControl.toolController; if (tools == null) return;
            inside.SetValue(tools, UIView.IsInsideUI() || Input.mousePosition.x < 0 || Input.mousePosition.y < 0 || Input.mousePosition.x > Screen.width || Input.mousePosition.y > Screen.height);
            typing.SetValue(tools, UIView.HasInputFocus());
        }
        void LateUpdate()
        {
            var tools = ToolsModifierControl.toolController; var tool = tools == null ? null : tools.CurrentTool;
            if (tool == null || !tool.isActiveAndEnabled || !ColossalFramework.Singleton<LoadingManager>.instance.m_loadingComplete) return;
            var eye = Camera.main; if (eye != null) { var sim = ColossalFramework.Singleton<SimulationManager>.instance; sim.m_simulationView.m_position = eye.transform.position; sim.m_simulationView.m_direction = eye.transform.forward; }      // signs get their size from it
            try { tool.SimulationStep(); }
            catch (Exception e) { if (told.Add(tool.GetType().Name + e.GetType().Name)) Fake.Log("the step of " + tool.GetType().Name + " failed: " + e); }
        }
    }

    /// <summary>Numbers about the whole city, the windows that are opened with a text or an amount, the color picker and the colored bars of the info views.</summary>
    public static class Extras
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static BuildingInfo anyBuilding;

        /// In the game an empty building slot still names the first prefab. Here it names none, and mods that look at the building at a stop (0 when there is none) fail on it.
        static void NoEmptyInfo(ref BuildingInfo __result)
        {
            if (__result != null) return;
            if (anyBuilding == null) for (uint i = 0; i < PrefabCollection<BuildingInfo>.PrefabCount() && anyBuilding == null; i++) anyBuilding = PrefabCollection<BuildingInfo>.GetPrefab(i);
            __result = anyBuilding;
        }

        /// The game closes the color picker once it loses focus. A real mouse keeps the focus; here it was lost a moment after the picker opened. A click outside still closes it (CheckForPopupClose).
        static void PickerHasFocus(UIColorPicker __instance, ref bool __result)
        {
            if (!__result && __instance != null && __instance.component != null && __instance.component.isVisible) __result = true;
        }

        /// In the game every control draws from one atlas, the default one, and mods add their own sprites to it. Here the controls made from the game's XML carry their own copy, so the sprites a mod added (the star of a terminal stop) were not found there. Controls that carry a copy of the game atlas now draw from the default one.
        static void OneAtlas(ref UITextureAtlas __result)
        {
            if (__result == null || __result.name != "Ingame") return;
            var view = UIView.GetAView();
            if (view != null && view.defaultAtlas != null && !object.ReferenceEquals(view.defaultAtlas, __result) && view.defaultAtlas.count >= __result.count) __result = view.defaultAtlas;
        }

        /// WorldInfoPanel.UpdateBindings (pin and routes buttons) fails every frame here on states the game buttons have. A mod that adds its own update after it (Transport Lines Manager does) then never got to run. The failure is dropped.
        // An atlas that a mod makes while it runs is kept by nothing that Unity counts, so the clean-up of unused assets removes it and the buttons that use it are blank.
        static void KeepAtlas(UITextureAtlas __instance)
        {
            try
            {
                __instance.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                var m = __instance.material; if (m == null) return;
                m.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                if (m.mainTexture != null) m.mainTexture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            }
            catch (Exception) { }
        }

        static Exception QuietBase(Exception __exception) { return __exception is NullReferenceException ? null : __exception; }

        /// The managers here are switched off (they expect a loaded city), and a switched-off object cannot run a coroutine. Mods start theirs on the simulation manager (Transport Lines Manager refreshes its line map that way), so the refresh never ran. Those coroutines now run on an active helper object.
        class CoroutineHost : MonoBehaviour { }
        static CoroutineHost coroutineHost;

        static bool RunOnHost(MonoBehaviour __instance, System.Collections.IEnumerator routine, ref Coroutine __result)
        {
            if (__instance == null || __instance.isActiveAndEnabled || routine == null || __instance.GetType().Name != "SimulationManager") return true;
            if (coroutineHost == null) { var go = new GameObject("Coroutines of the stub managers"); UnityEngine.Object.DontDestroyOnLoad(go); coroutineHost = go.AddComponent<CoroutineHost>(); }
            __result = coroutineHost.StartCoroutine(routine);
            return false;
        }

        static void Patch(MethodBase method, string before, string after = null)
        {
            try
            {
                new HarmonyLib.Harmony("CSLScenario").Patch(method, before == null ? null : new HarmonyLib.HarmonyMethod(typeof(Extras).GetMethod(before, All) ?? typeof(Fake).GetMethod(before, All)), after == null ? null : new HarmonyLib.HarmonyMethod(typeof(Extras).GetMethod(after, All)));
            }
            catch (Exception e) { Fake.Log("not patched " + method + ": " + e.Message); }
        }

        static void Try(string what, Action make)
        {
            try { make(); } catch (Exception e) { Fake.Log("no sample " + what + ": " + (e.InnerException ?? e)); }
        }

        static object Call(object on, string method, params object[] args)
        {
            var m = on.GetType().GetMethods(All).First(x => x.Name == method && x.GetParameters().Length == args.Length);
            return m.Invoke(on, args);
        }

        static T Get<T>(object on, string field) where T : class { return Fake.Field(on.GetType(), field).GetValue(on) as T; }

        public static void PatchGame()
        {
            // these belong to the bar at the bottom of the screen, which is not part of one panel
            foreach (var name in new[] { "ShowPoliciesPanel", "ShowEconomyPanel" }) Patch(typeof(GameMainToolbar).GetMethod(name, All), "NoToolbar");
            foreach (var m in typeof(RenderManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "UpdateGroup")) Patch(m, "Skip");
            // questions to Steam, which is not there
            foreach (var m in new MethodBase[] { typeof(SavePanel).GetMethod("Awake", All), typeof(SavePanel).GetMethod("Update", All), typeof(SavePanel).GetMethod("OnVisibilityChanged", All), typeof(LoadPanel).GetMethod("OnListingSelectionChanged", All), typeof(EpicAchievementPanel).GetMethod("ShowPopup", All) })
                new HarmonyLib.Harmony("CSLScenario").Patch(m, transpiler: new HarmonyLib.HarmonyMethod(typeof(Extras).GetMethod("NoSteam", All)));
            foreach (var m in typeof(InfoViewPanel).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "SetTabUnlockedState")) Patch(m, "TabUnlocked");
            Patch(typeof(TransportManager).GetMethod("TransportTypeLoaded", All), "Yes");
            Patch(typeof(TerrainManager).GetMethod("GetTileFlatness", All), "Flat");
            Patch(typeof(ChirpPanel).GetMethod("SetChirperImage", All), "Skip");
            foreach (var t in new[] { typeof(NewGamePanel), typeof(NewScenarioGamePanel) })
                foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.ReturnType == typeof(void) && (x.Name == "OnBuyNotOwnedDLC" || x.Name == "OnBuyDLC" || x.Name.Contains("Buy")))) Patch(m, "Skip");
            foreach (var m in typeof(NewGamePanel).GetMethods(All | BindingFlags.DeclaredOnly).Concat(typeof(NewScenarioGamePanel).GetMethods(All | BindingFlags.DeclaredOnly)).Where(x => x.Name == "OnMapSelectionChanged" || x.Name == "OnScenarioSelectionChanged" || x.Name == "Refresh")) Patch(m, "Skip");
            foreach (var m in typeof(NewGamePanel).GetMethods(All | BindingFlags.DeclaredOnly).Concat(typeof(NewScenarioGamePanel).GetMethods(All | BindingFlags.DeclaredOnly)).Where(x => x.ReturnType == typeof(void) && x.Name.StartsWith("OnStart"))) Patch(m, "NoStart");
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(BuySellInvestmentPanel).GetMethod("OnButtonClicked", All), finalizer: new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Quiet", All)));      // it tells the economy window, which is not there
            UIMarkupTokenizer.settingsFile = string.IsNullOrEmpty(Settings.inputSettingsFile) ? "gameSettings" : Settings.inputSettingsFile;
            Patch(typeof(SteamHelper).GetMethod("IsAchieved", All), "Yes");
            Patch(typeof(SteamHelper).GetMethod("UnlockAchievement", All), "Skip");
            Patch(typeof(PublicTransportLineInfo).GetMethod("SetLineID", All), "RowReady"); Patch(typeof(PublicTransportLineInfo).GetMethod("OnVisibilityChanged", All), "HasLine");
            Patch(typeof(ShelterAI).GetMethod("GetLocalizedStats", All), null, "Sheltered");
            Patch(typeof(IndustryInfoViewPanel).GetMethod("UpdatePanel", All), null, "OreOil");
            Patch(typeof(WaterFacilityAI).GetMethod("GetWaterRate", All), null, "Water");
            foreach (var m in typeof(SchoolAI).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "GetStudentCount" && x.GetParameters().Length == 5)) Patch(m, null, "Students");
            Patch(typeof(HotelAI).GetMethod("CheckLocationPopularity", All), "Popular");
            foreach (var m in typeof(DistrictManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name.Contains("Expenses") && (x.ReturnType == typeof(int) || x.ReturnType == typeof(long)))) Patch(m, null, m.ReturnType == typeof(int) ? "Costs" : "CostsLong");
            Patch(typeof(WarningPhasePanel).GetMethod("RefreshReportsButtonVisibility", All), "Skip");
            Patch(typeof(ExceptionPanel).GetMethod("OnCopy", All), "Copy");
            foreach (var m in new[] { typeof(LoadPanel).GetMethod("OnListingSelectionChanged", All), typeof(SavePanel).GetMethod("OnSaveSelectionChanged", All) })
                new HarmonyLib.Harmony("CSLScenario").Patch(m, finalizer: new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Quiet", All)));     // the sample games have no file
            Stay();
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(DepotAI).GetMethod("BuildingDeactivated", All), finalizer: new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Quiet", All)));      // the sample depot has no kind of transport
            foreach (var m in typeof(CitizenManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "GetGroupCitizenInfo")) Patch(m, "AnyPerson");
            // never write or load a real save file
            foreach (var m in typeof(SavePanel).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "SaveGame" || x.Name == "SaveRoutine" || x.Name == "QuickSave" || x.Name == "AutoSave"))
                Patch(m, m.ReturnType == typeof(void) ? "NoFiles" : m.ReturnType == typeof(bool) ? "NoSave" : "NoPicture");
            foreach (var m in typeof(LoadPanel).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "LoadRoutine" || x.Name == "QuickLoad")) Patch(m, "NoFiles");
            Patch(typeof(SavePanel).GetMethod("Snapshot", All), "NoPicture");
            // the colored bars are drawn by effects of the game, here they are small pictures
            Patch(typeof(Material).GetMethod("SetColor", new[] { typeof(string), typeof(Color) }), "ColorSet");
            Patch(typeof(Material).GetMethod("CopyPropertiesFromMaterial", All), null, "ColorsCopied");
            Patch(typeof(UIColorPicker).GetMethod("UpdateHSBField", All), "PaintField");
        }

        static bool TabUnlocked(UIButton __0) { if (__0 != null) __0.isEnabled = true; return false; }
        /// A row that is filled before it has been shown.
        static void RowReady(PublicTransportLineInfo __instance)
        {
            if (Fake.Field(typeof(PublicTransportLineInfo), "m_VehicleSelectorContainer").GetValue(__instance) as UnityEngine.Object) return;
            foreach (var s in __instance.GetComponentsInChildren<MonoBehaviour>(true).Where(x => x is UICustomControl && !started.Contains(x)).OrderBy(x => x == __instance))
            {
                MethodInfo awake = null; for (var t = s.GetType(); t != null && awake == null; t = t.BaseType) awake = t.GetMethod("Awake", All | BindingFlags.DeclaredOnly);
                if (awake == null) continue;
                if (once.Add(awake)) Patch(awake, "NotTwice");
                try { awake.Invoke(s, null); } catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
                started.Add(s);
            }
        }
        static ref Building At(ushort id) { return ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id]; }
        static void OreOil(IndustryInfoViewPanel __instance) { foreach (var n in new[] { "m_oreTab", "m_oilTab" }) { var tab = Get<UIComponent>(__instance, n); if (tab != null) tab.isEnabled = true; } }
        static void Water(WaterFacilityAI __instance, ref int __result) { if (__result == 0) __result = __instance.m_waterIntake != 0 ? 1600 : -1600; }
        static void Students(ref int __4) { if (__4 == 0) __4 = 2350; }
        static void Sheltered(ref string __result) { __result = __result.Replace(": 0 / ", ": 846 / "); }
        static bool HasLine(ushort ___m_LineID) { return ___m_LineID != 0; }
        static bool Popular(HotelAI __instance, ImmaterialResourceManager.Resource __0, ref int __result) { __result = __instance.GetAttractivenessByResource(__0) * 7 / 10; return false; }
        static bool Flat(ref float __result) { __result = 0.72f; return false; }
        static void Costs(ref int __result) { if (__result == 0) __result = 1248000; }
        static void CostsLong(ref long __result) { if (__result == 0) __result = 1248000; }
        static UIComponent shown;       // the panel that was asked for
        static string shownName;
        static readonly System.Text.RegularExpressions.Regex elsewhere = new System.Text.RegularExpressions.Regex(
            "^(On)?Open.*(Panel|PanelDefaultTab|PanelButtonClicked|Investments)$|^OnLinesOverviewClicked$|^OnCampusOverviewClicked$|^OnBudgetClicked$|^OnViewCampus$|^OnModifyLineClicked$|^OnInvestmentsButtonClicked$|^OnAdjustRoadButton$|^OnParkButtonClicked$|^OnSpectateBuilding$");

        /// The panel stays: closing it does nothing, and neither do buttons that go to another window. Those are in the list of panels.
        static void Stay()
        {
            foreach (var t in typeof(WorldInfoPanel).Assembly.GetTypes().Where(t => typeof(UICustomControl).IsAssignableFrom(t) && !t.IsGenericTypeDefinition))
                foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly).Where(m => !m.IsStatic && !m.IsAbstract && m.ReturnType == typeof(void) && !m.IsGenericMethodDefinition))
                    if (elsewhere.IsMatch(m.Name) || t == typeof(PauseMenu) && m.GetParameters().Length == 0 && System.Text.RegularExpressions.Regex.IsMatch(m.Name, "^(New|Load|Save|Reload|Update)[A-Z]|^Options$|^Statistics$|^TutorialsLogPanel$|^Quit")) Patch(m, "NotElsewhere");
                    else if (m.Name == "OnCloseButton" || m.Name == "OnClosed" || m.Name == "OnClose" || t == typeof(StoryMessagePanel) && (m.Name == "OnOkayButton" || m.Name == "OnExitToMainMenu" || m.Name == "OnRestartButton")) Patch(m, "NotClosed");
            foreach (var m in typeof(UIDynamicPanels).GetMethods(All | BindingFlags.DeclaredOnly).Where(m => !m.IsStatic && m.Name == "Hide" && !m.IsGenericMethodDefinition && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(string))) Patch(m, "NotHidden");
        }

        /// From now on the panel stays open.
        public static void Keep(string name, UIComponent ui) { shownName = name; shown = ui; }

        static bool NotElsewhere() { if (shown == null) return true; Fake.Log("this opens another window of the game, pick it in the list instead"); return false; }
        static bool NotClosed(Component __instance) { if (shown == null || !__instance.transform.IsChildOf(shown.transform)) return true; Fake.Log("this closes the panel, which stays open here"); return false; }
        static bool NotHidden(object[] __args) { if (shown == null || (string)__args[0] != shownName) return true; Fake.Log("this closes the panel, which stays open here"); return false; }

        static bool AnyPerson(ref CitizenInfo __result, ItemClass.Service __1) { __result = Singleton<CitizenManager>.instance.m_instances.m_buffer[__1 == ItemClass.Service.Tourism ? Samples.TouristWalker : Samples.ResidentWalker].Info; return false; }

        static bool NoFiles() { Fake.Log("this saves or loads a game, which is not done here"); return false; }
        static bool NoSave(ref bool __result) { NoFiles(); return __result = false; }
        static bool NoStart() { Fake.Log("this starts a new game, which is not done here"); return false; }
        static bool NoPicture(ref IEnumerator __result) { __result = new object[0].GetEnumerator(); return false; }
        static bool NoToolbar(MethodBase __originalMethod) { Fake.Log("this opens the " + (__originalMethod.Name.Contains("Policies") ? "policies" : "economy") + " window of the game, which is not shown here"); return false; }
        static IEnumerable<HarmonyLib.CodeInstruction> NoSteam(IEnumerable<HarmonyLib.CodeInstruction> code)
        {
            foreach (var c in code)
            {
                if (c.operand is MethodInfo m && m.DeclaringType == typeof(ColossalFramework.PlatformServices.PlatformService) && m.GetParameters().Length == 0 && (m.Name == "get_platformType" || m.ReturnType == typeof(bool))) { c.opcode = System.Reflection.Emit.OpCodes.Ldc_I4_0; c.operand = null; }
                yield return c;
            }
        }
        static bool Copy(ExceptionPanel __instance) { GUIUtility.systemCopyBuffer = string.Join("\n", __instance.component.GetComponentsInChildren<UILabel>().Select(l => l.text).ToArray()); return false; }

        // ---- the colored bars ----

        static readonly Dictionary<Material, Color[]> bars = new Dictionary<Material, Color[]>();
        static bool changed;

        static void ColorSet(Material __instance, string name, Color value)
        {
            int i = name == "_ColorA" ? 0 : name == "_ColorB" ? 1 : name == "_ColorC" ? 2 : -1;
            if (i < 0) return;
            if (!bars.TryGetValue(__instance, out var colors)) bars[__instance] = colors = new Color[3];
            value.a = 1f; colors[i] = value; changed = true;
        }

        static void ColorsCopied(Material __instance, Material mat) { if (mat != null && bars.TryGetValue(mat, out var colors)) { bars[__instance] = colors; changed = true; } }

        static Texture2D Bar(Color[] c)
        {
            var t = new Texture2D(64, 1, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++)
            {
                float f = x / 63f;
                t.SetPixel(x, 0, c[2].a == 0f ? Color.Lerp(c[0], c[1], f) : f < 0.5f ? Color.Lerp(c[0], c[1], f * 2f) : Color.Lerp(c[1], c[2], f * 2f - 1f));
            }
            t.Apply();
            return t;
        }

        class Painter : MonoBehaviour
        {
            void LateUpdate()
            {
                if (later.Count > 0) { var list = later.ToArray(); later.Clear(); foreach (var ui in list) if (ui != null) CityLoaded(ui); }
                if (!changed) return;
                changed = false;
                foreach (var s in Resources.FindObjectsOfTypeAll<UITextureSprite>())
                {
                    var m = Fake.Field(typeof(UITextureSprite), "m_RenderMaterial").GetValue(s) as Material;
                    if (m != null && bars.TryGetValue(m, out var colors)) s.texture = Bar(colors);
                }
            }
        }

        // ---- the color picker ----

        static UIColorPicker picker;

        /// Every color button opens the same color picker, which is not among the exported panels. This one works the same way.
        public static void Pickers(Component top)
        {
            foreach (var field in top.GetComponentsInChildren<UIColorField>(true))
                if (field.colorPicker == null) field.colorPicker = picker ?? (picker = Picker(field.atlas));
        }

        static UIColorPicker Picker(UITextureAtlas atlas)
        {
            var home = new GameObject("Color picker"); home.SetActive(false); home.transform.parent = UIView.GetAView().transform;
            var root = (UIPanel)UIView.GetAView().AddUIComponent(typeof(UIPanel)); root.name = "ColorPicker";
            root.atlas = atlas; root.backgroundSprite = "InfoPanelBack"; root.size = new Vector2(254f, 226f);
            var empty = new Texture2D(1, 1); empty.SetPixel(0, 0, Color.white); empty.Apply();
            UITextureSprite picture(string name, float x, float y, float w, float h)
            {
                var s = root.AddUIComponent<UITextureSprite>(); s.name = name;
                s.material = new Material(atlas.material) { mainTexture = empty }; s.texture = empty; s.size = new Vector2(w, h); s.relativePosition = new Vector3(x, y);
                return s;
            }
            var field = picture("HSBField", 13f, 13f, 200f, 200f);
            var hues = new Texture2D(1, 64, TextureFormat.ARGB32, false);
            for (int y = 0; y < 64; y++) hues.SetPixel(0, y, Color.HSVToRGB(y / 63f, 1f, 1f));
            hues.Apply();
            picture("HueField", 223f, 13f, 18f, 200f).texture = hues;
            var slider = root.AddUIComponent<UISlider>(); slider.name = "HueSlider";
            slider.atlas = atlas; slider.orientation = UIOrientation.Vertical; slider.size = new Vector2(18f, 200f); slider.relativePosition = new Vector3(223f, 13f); slider.minValue = 0f; slider.maxValue = 1f; slider.stepSize = 0.01f;
            var thumb = slider.AddUIComponent<UISprite>(); thumb.atlas = atlas; thumb.spriteName = "ColorPickerIndicator"; thumb.size = new Vector2(20f, 20f); thumb.isInteractive = false;
            slider.thumbObject = thumb;
            var spot = field.AddUIComponent<UISprite>(); spot.atlas = atlas; spot.spriteName = "ColorPickerIndicator"; spot.size = new Vector2(16f, 16f); spot.isInteractive = false;
            root.gameObject.SetActive(false);       // it stays asleep, only its copies are used
            var result = root.gameObject.AddComponent<UIColorPicker>();
            result.m_HSBField = field; result.m_HueSlider = slider; result.m_Indicator = spot;
            root.transform.parent = home.transform; root.gameObject.SetActive(true);
            return result;
        }

        static bool PaintField(UIColorPicker __instance)
        {
            var field = __instance.m_HSBField;
            if (field == null) return false;
            var hue = __instance.hue; const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { var c = Color.Lerp(Color.white, hue, x / (n - 1f)) * (y / (n - 1f)); c.a = 1f; t.SetPixel(x, y, c); }
            t.Apply();
            field.texture = t;
            return false;
        }

        // ---- numbers about the whole city ----

        /// The history of one number, growing with the city.
        class History : StatisticBase
        {
            readonly int type, part;
            public History(int type, int part) { this.type = type; this.part = part; }

            static readonly Dictionary<StatisticType, double> now = new Dictionary<StatisticType, double>
            {
                { StatisticType.PlayerMoney, 8450000000 }, { StatisticType.CityValue, 21500000000 }, { StatisticType.ServiceIncome, 1250000 }, { StatisticType.ServiceExpenses, 980000 }, { StatisticType.PlayerDebt, 600000000 },
                { StatisticType.CityHappiness, 84 }, { StatisticType.CitizenHappiness, 82 }, { StatisticType.CitizenHealth, 85 }, { StatisticType.BirthRate, 250 }, { StatisticType.DeathRate, 173 }, { StatisticType.MoveRate, 310 },
                { StatisticType.IncomingTourists, 2900 }, { StatisticType.TouristVisits, 2900 }, { StatisticType.PrisonerAmount, 75 }, { StatisticType.CyclistAmount, 640 }, { StatisticType.DisasterCount, 3 }, { StatisticType.CasualtyCount, 12 }, { StatisticType.CollapsedCount, 27 },
                { StatisticType.ImportedGoods, 890 }, { StatisticType.ExportedGoods, 640 }, { StatisticType.HotelProfit, 4200000 }, { StatisticType.HotelVisits, 5200 }, { StatisticType.WorkplaceCount, 5850 }, { StatisticType.JobVacancyCount, 410 }, { StatisticType.StudentCount, 2400 }, { StatisticType.EducatedCount, 9300 },
            };

            double At(double time)
            {
                double n;
                if (type == (int)StatisticType.EligibleWorkers) n = new[] { 5200, 7100, 6900, 4300 }[(part + 4) % 4];
                else if (type == (int)StatisticType.Unemployed) n = new[] { 420, 480, 350, 130 }[(part + 4) % 4];
                else if (!now.TryGetValue((StatisticType)type, out n)) n = 1200;
                return Math.Round(n * (0.25 + 0.75 * time) * (1 + (time < 1 ? 0.06 * Math.Sin(time * 25 + type + part) : 0)) * (part > 0 && type > 2 ? 1.0 / (1 + part % 5) : 1));
            }

            public override void GetValues(double[] buffer, out int count, out DateTime start, out DateTime end)
            {
                count = Math.Min(buffer.Length, 200); end = Singleton<SimulationManager>.instance.m_currentGameTime; start = end.AddYears(-6);
                for (int i = 0; i < count; i++) buffer[i] = At(i / (count - 1.0));
            }
            public override void AddValues(double[] buffer, ref int count, ref DateTime start, ref DateTime end)
            {
                var more = new double[buffer.Length]; GetValues(more, out count, out start, out end);
                for (int i = 0; i < count; i++) buffer[i] += more[i];
            }
            public override StatisticBase Get(int index) { return type < 0 ? new History(index, 0) : new History(type, index); }
            public override StatisticBase Acquire<T>(int index, int count) { return Get(index); }
            public override int GetLatestInt32() { return (int)Math.Min(int.MaxValue, At(1)); }
            public override int GetTotalInt32() { return (int)Math.Min(int.MaxValue, At(1) * 40); }
            public override long GetLatestInt64() { return (long)At(1); }
            public override long GetTotalInt64() { return (long)(At(1) * 40); }
            public override float GetLatestFloat() { return (float)At(1); }
            public override float GetTotalFloat() { return (float)(At(1) * 40); }
            public override void Reset() { }
            public override void Add(int delta) { }
            public override void Set(int value) { }
            public override void Add(long delta) { }
            public override void Set(long value) { }
            public override void Add(float delta) { }
            public override void Set(float value) { }
            public override void Tick() { }
            public override void Serialize(ColossalFramework.IO.DataSerializer s) { }
            public override void Deserialize(ColossalFramework.IO.DataSerializer s) { }
            public override void AfterDeserialize(ColossalFramework.IO.DataSerializer s) { }
        }

        /// One step of the simulation for the person in the panel, with the mod's changes to it. What the person does in the sample city stays the same.
        public static void Moment(InstanceID who)
        {
            if (who.Citizen == 0) return;
            var m = Singleton<CitizenManager>.instance; ref Citizen c = ref m.m_citizens.m_buffer[who.Citizen];
            var before = c; var walker = m.m_instances.m_buffer[before.m_instance];
            try { c.GetCitizenInfo(who.Citizen).m_citizenAI.SimulationStep(who.Citizen, ref c); } catch (Exception e) { Fake.Log("the person did not move: " + e); }
            c = before; m.m_instances.m_buffer[before.m_instance] = walker;
        }

        /// The game's panels whose names are in the mod's dll.
        public static List<string> PanelsOf(string mod, string xml)
        {
            var found = new List<string>();
            try
            {
                var bytes = System.IO.File.ReadAllBytes(mod); var text = System.Text.Encoding.GetEncoding(28591).GetString(bytes).Replace("\0", "");
                foreach (var name in System.IO.File.ReadAllLines(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(xml), "panels/list.txt")).Select(l => l.Trim()).Where(l => l.Length > 0))
                    if (System.Text.RegularExpressions.Regex.IsMatch(text, "(?<![A-Za-z])" + name + "(?![A-Za-z])")) found.Add(name);
            }
            catch (Exception e) { Fake.Log("the panels of the mod are not known: " + e.Message); }
            return found;
        }

        /// The parts of the game's main screen that mods look for when a city is loaded: the bar at the bottom with the clock. They are there, but not shown.
        /// Where the game has its panels. Mods look for them in here.
        public static UIPanel Container;

        /// The toolbar at the bottom, out of sight. A mod adds its button here before it makes the rest of its windows.
        static void Toolbar(UIView view)
        {
            var bar = Fake.Plain(view, "MainToolstrip", null); bar.size = new Vector2(860f, 108f); bar.relativePosition = new Vector3(0f, -600f);
            var strip = bar.AddUIComponent<UITabstrip>(); strip.size = new Vector2(860f, 50f);
            strip.tabPages = bar.AddUIComponent<UITabContainer>(); strip.tabPages.size = new Vector2(860f, 108f);
            foreach (var name in new[] { "Awake", "OnEnable", "OnDisable" }) foreach (var type in new[] { typeof(GameMainToolbar), typeof(MainToolbar) }) { var method = type.GetMethod(name, All | System.Reflection.BindingFlags.DeclaredOnly); if (method != null) Patch(method, "Skip"); }
            Patch(typeof(GeneratedGroupPanel).GetMethod("OnTabIndexChanged", All), "Skip");
            var toolbar = bar.gameObject.AddComponent<GameMainToolbar>(); toolbar.enabled = false;
            Fake.Field(typeof(ToolsModifierControl), "m_MainToolbar").SetValue(null, toolbar);
        }

        /// The game's tool controller, empty. Mods that add a tool (a selection tool for buildings) add it to this.
        static void Tools()
        {
            foreach (var name in new[] { "Awake", "Start", "OnEnable", "OnDisable", "OnDestroy", "Update", "LateUpdate" }) { var method = typeof(ToolController).GetMethod(name, All | System.Reflection.BindingFlags.DeclaredOnly); if (method != null) Patch(method, "Skip"); }
            var info = UIView.GetAView().AddUIComponent(typeof(UILabel)) as UILabel; info.name = "CursorInfo"; info.isInteractive = false; info.isVisible = false;      // the label that follows the cursor; tools copy it
            foreach (var name in new[] { "OnEnable", "OnDisable" }) foreach (var type in new[] { typeof(DefaultTool), typeof(ToolBase) }) { var method = type.GetMethod(name, All | System.Reflection.BindingFlags.DeclaredOnly); if (method != null) Patch(method, "Skip"); }
            var go = new GameObject("Tool Controller");
            var controller = go.AddComponent<ToolController>();
            // the game's own tools are there, asleep: mods go back to the default tool, or look for the road tool
            var asleep = new GameObject("Game tools"); asleep.SetActive(false);
            Fake.Field(typeof(ToolController), "m_tools").SetValue(controller, typeof(ToolBase).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(ToolBase).IsAssignableFrom(t)).Select(t => { var tool = (ToolBase)asleep.AddComponent(t); Fake.Field(typeof(ToolBase), "m_toolController").SetValue(tool, controller); return tool; }).ToArray());
            Fake.Field(typeof(ToolsModifierControl), "m_Tools").SetValue(null, null);
            Fake.Field(typeof(ToolsModifierControl), "m_ToolController").SetValue(null, controller);
            Singleton<ToolManager>.instance.m_properties = controller;
            foreach (var name in new[] { "Awake", "Start", "OnEnable", "OnDisable", "OnDestroy", "Update", "LateUpdate" }) { var method = typeof(CameraController).GetMethod(name, All | System.Reflection.BindingFlags.DeclaredOnly); if (method != null) Patch(method, "Skip"); }
            var camera = new GameObject("Camera Controller").AddComponent<CameraController>();
            Fake.Field(typeof(ToolsModifierControl), "m_CameraController").SetValue(null, camera);
        }

        /// Mods ask the name of the scene to know whether the main menu or a city is on. What is made keeps its own scene.
        public static void Scene(string name)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName(name);
            if (!scene.IsValid()) scene = UnityEngine.SceneManagement.SceneManager.CreateScene(name);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        }

        static VehicleInfo.VehicleType Rides(string line)
        {
            switch (line)
            {
                case "Bus": case "TouristBus": return VehicleInfo.VehicleType.Car;
                case "Ship": return VehicleInfo.VehicleType.Ferry;
                case "Airplane": return VehicleInfo.VehicleType.Blimp;
                case "Pedestrian": return VehicleInfo.VehicleType.None;
                default: return (VehicleInfo.VehicleType)Enum.Parse(typeof(VehicleInfo.VehicleType), line);
            }
        }

        /// Mods look this window up by its name when the city loads, to add something to it. It is there, but empty and never shown.
        static void TransportView(UIView view)
        {
            const string name = "(Library) PublicTransportInfoViewPanel";
            if (GameObject.Find(name) != null) return;
            for (var type = typeof(PublicTransportInfoViewPanel); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (var each in new[] { "Awake", "Start", "OnEnable", "OnDisable", "Update", "LateUpdate" }) { var method = type.GetMethod(each, All | System.Reflection.BindingFlags.DeclaredOnly); if (method != null && type.Assembly == typeof(PublicTransportInfoViewPanel).Assembly && (type == typeof(PublicTransportInfoViewPanel))) Patch(method, "Skip"); }
            var panel = Fake.Plain(view, name, null); panel.name = name; panel.isInteractive = false; panel.isVisible = false;
            panel.gameObject.AddComponent<PublicTransportInfoViewPanel>().enabled = false;
        }

        public static void Screen(UIView view)
        {
            TransportView(view);
            if (UIView.Find("MovingPanel") == null) { var moving = Fake.Plain(view, "MovingPanel", null); moving.isVisible = false; Fake.Plain(view, "Close", moving); }      // the game hides this one each time it closes the panel of a building
            foreach (var method in typeof(TutorialAdvisorPanel).GetMethods(All | System.Reflection.BindingFlags.DeclaredOnly).Where(m => m.Name == "Show" || m.Name == "Refresh" || m.Name == "Hide")) Patch(method, "Skip");      // the adviser belongs to a part of the screen that is not here
            if (view.panelsLibraryModalEffect == null) { var dark = Fake.Plain(view, "ModalEffect", null); dark.isInteractive = false; dark.isVisible = false; view.panelsLibraryModalEffect = dark; }      // the shade behind message windows
            // only one, as in the game: with two of the same name a panel ends up in both, and then an opened dropdown list lies behind it
            Container = UIView.Find<UIPanel>("FullScreenContainer");
            if (Container == null) { Container = Fake.Plain(view, "FullScreenContainer", null); Container.isInteractive = false; Container.size = new Vector2(1920f, 1080f); Container.relativePosition = Vector3.zero; }
            try { Toolbar(view); } catch (Exception e) { Fake.Log("no toolbar: " + e); }
            var tsBar = Fake.Plain(view, "TSBar", null); tsBar.size = new Vector2(860f, 100f); tsBar.opacity = 0f; tsBar.isInteractive = false; tsBar.relativePosition = new Vector3(0f, -300f);      // the bar with the game's top buttons; some mods add their button to it
            Patch(typeof(Building).GetProperty("Info", All).GetGetMethod(true), null, "NoEmptyInfo");
            Patch(typeof(UIColorPicker).GetProperty("containsFocus", All).GetGetMethod(true), null, "PickerHasFocus");
            if (Environment.GetEnvironmentVariable("NOCO") == null) Patch(typeof(MonoBehaviour).GetMethod("StartCoroutine", new Type[] { typeof(System.Collections.IEnumerator) }), "RunOnHost");
            // closing every game panel first (mods do this before opening their own) fails on the panels that are not there
            try { new HarmonyLib.Harmony("CSLScenarioBase").Patch(typeof(UITextureAtlas).GetMethod("AddSprite", All | BindingFlags.DeclaredOnly), postfix: new HarmonyLib.HarmonyMethod(typeof(Extras).GetMethod("KeepAtlas", All))); } catch (Exception) { }
            try { new HarmonyLib.Harmony("CSLScenarioBase").Patch(typeof(ToolsModifierControl).GetMethod("CloseEverything", All | BindingFlags.DeclaredOnly), finalizer: new HarmonyLib.HarmonyMethod(typeof(Extras).GetMethod("QuietBase", All))); } catch (Exception) { }
            try { new HarmonyLib.Harmony("CSLScenarioBase").Patch(typeof(WorldInfoPanel).GetMethod("UpdateBindings", All | BindingFlags.DeclaredOnly), finalizer: new HarmonyLib.HarmonyMethod(typeof(Extras).GetMethod("QuietBase", All))); } catch (Exception e) { Fake.Log("base not quiet: " + e.Message); }
            foreach (var type in typeof(UIComponent).Assembly.GetTypes())
                if (typeof(UIComponent).IsAssignableFrom(type))
                {
                    var atlasProperty = type.GetProperty("atlas", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
                    if (Environment.GetEnvironmentVariable("NOATLAS") == null && atlasProperty != null && atlasProperty.GetGetMethod() != null && atlasProperty.PropertyType == typeof(UITextureAtlas)) Patch(atlasProperty.GetGetMethod(), null, "OneAtlas");
                }
            try { Tools(); } catch (Exception e) { Fake.Log("no tool controller: " + e); }
            var bar = Fake.Plain(view, "InfoPanel", null); bar.size = new Vector2(1920f, 40f); bar.opacity = 0f; bar.isInteractive = false; bar.relativePosition = new Vector3(0f, -200f);
            var time = Fake.Plain(view, "PanelTime", bar); time.size = new Vector2(220f, 30f);
            var progress = time.AddUIComponent<UISprite>(); progress.name = "Sprite"; progress.size = new Vector2(200f, 20f);
            var text = progress.AddUIComponent<UILabel>(); text.name = "Time"; text.text = "";
            var bindings = view.gameObject.AddComponent<Bindings>(); bindings.enabled = false;
            Fake.Field(typeof(Bindings), "m_GameTime").SetValue(bindings, new UIDateTimeWrapper(Singleton<SimulationManager>.instance.m_currentGameTime));
        }

        public static void City()
        {
            new GameObject("Painter").AddComponent<Painter>();
            Try("statistics", () => Fake.Field(typeof(StatisticsManager), "m_statistics").SetValue(Singleton<StatisticsManager>.instance, new History(-1, 0)));
            Try("city values", () =>
            {
                var r = Singleton<ImmaterialResourceManager>.instance;
                foreach (var n in new[] { "m_totalFinalResources", "m_globalFinalResources" })
                {
                    var list = (int[])Fake.Field(typeof(ImmaterialResourceManager), n).GetValue(r);
                    list[(int)ImmaterialResourceManager.Resource.Attractiveness] = n[2] == 't' ? 62 : 900; list[(int)ImmaterialResourceManager.Resource.FireHazard] = 24; list[(int)ImmaterialResourceManager.Resource.NoisePollution] = 18; list[(int)ImmaterialResourceManager.Resource.LandValue] = 64;
                }
                Singleton<VehicleManager>.instance.m_lastTrafficFlow = 78;
            });
            Try("natural resources", () =>
            {
                var n = Singleton<NaturalResourceManager>.instance; var f = Fake.Field(typeof(NaturalResourceManager), "m_areaResources");
                var cells = (NaturalResourceManager.AreaCell[])f.GetValue(n);
                for (int i = 0; i < cells.Length; i++) { cells[i].m_finalOre = cells[i].m_tempOre = 9000000; cells[i].m_finalOil = cells[i].m_tempOil = 12500000; cells[i].m_finalForest = cells[i].m_tempForest = 6400000; cells[i].m_finalFertility = cells[i].m_tempFertility = 15800000; cells[i].m_finalWater = cells[i].m_tempWater = 4000000; }
                var u = Fake.Field(typeof(NaturalResourceManager), "m_usedResources"); var used = (NaturalResourceManager.AreaCell)u.GetValue(n);
                used.m_finalOre = used.m_tempOre = 24000; used.m_finalOil = used.m_tempOil = 31000; used.m_finalForest = used.m_tempForest = 18500; used.m_finalFertility = used.m_tempFertility = 5200000; u.SetValue(n, used);
                var areas = Singleton<GameAreaManager>.instance; areas.m_areaCount = 9;
                for (int z = 1; z < 4; z++) for (int x = 1; x < 4; x++) areas.m_areaGrid[z * 5 + x] = (z - 1) * 3 + x;
            });
            Try("color corrections", () =>
            {
                var c = Fake.Dormant<ColorCorrectionManager>();
                foreach (var f in typeof(ColorCorrectionManager).GetFields(All).Where(f => !f.IsStatic && f.GetValue(c) == null))
                    if (f.FieldType.IsArray) f.SetValue(c, Array.CreateInstance(f.FieldType.GetElementType(), 0)); else if (f.FieldType.IsGenericType) f.SetValue(c, Activator.CreateInstance(f.FieldType));
                Fake.Field(typeof(SingletonResource<ColorCorrectionManager>), "sInstance").SetValue(null, c);
            });
            Try("money", () =>
            {
                foreach (var n in new[] { "m_cashAmount", "m_lastCashAmount" }) Fake.Field(typeof(EconomyManager), n).SetValue(Singleton<EconomyManager>.instance, 8450000000L);
                foreach (var n in new[] { "m_cashDelta", "m_lastCashDelta" }) Fake.Field(typeof(EconomyManager), n).SetValue(Singleton<EconomyManager>.instance, 27000000L);
            });
            Try("tutorials", () =>
            {
                // every hint of the advisor has a text and has been shown once
                var mine = Singleton<GuideManager>.instance; if (mine.m_properties == null) mine.m_properties = Fake.Dormant<GuideController>();
                var texts = (IDictionary)Fake.Field(typeof(ColossalFramework.Globalization.Locale), "m_LocalizedStrings").GetValue(Fake.Field(typeof(ColossalFramework.Globalization.LocaleManager), "m_Locale").GetValue(ColossalFramework.Globalization.LocaleManager.instance));
                var titles = texts.Keys.Cast<ColossalFramework.Globalization.Locale.Key>().Where(k => k.m_Identifier == "TUTORIAL_TITLE").Select(k => k.m_Key).Distinct().OrderBy(k => k).ToList();
                var infos = typeof(GuideController).GetFields(All).Where(f => f.FieldType == typeof(GuideInfo)).ToArray(); var missing = new List<GuideInfo>(); var left = new List<string>(titles);
                foreach (var f in infos)
                {
                    var g = f.GetValue(mine.m_properties) as GuideInfo ?? new GuideInfo(); f.SetValue(mine.m_properties, g);
                    var title = titles.FirstOrDefault(t => string.Equals("m_" + t, f.Name, StringComparison.OrdinalIgnoreCase));
                    if (title == null) missing.Add(g); else { g.m_name = title; left.Remove(title); }
                }
                for (int i = 0; i < missing.Count; i++) missing[i].m_name = left[i % left.Count];

                foreach (var type in Samples.GameTypes().Where(t => !t.IsAbstract && typeof(ISimulationManager).IsAssignableFrom(t) && typeof(MonoBehaviour).IsAssignableFrom(t)))
                    foreach (var manager in Resources.FindObjectsOfTypeAll(type))
                        foreach (var f in type.GetFields(All).Where(f => !f.IsStatic))
                        {
                            var v = f.GetValue(manager);
                            if (v == null && f.FieldType.IsArray && typeof(GuideTriggerBase).IsAssignableFrom(f.FieldType.GetElementType())) continue;
                            foreach (var g in v is GuideTriggerBase one ? new[] { one } : v is GuideTriggerBase[] many ? many : new GuideTriggerBase[0])
                                if (g != null) { var c = Fake.Field(typeof(GuideTriggerBase), "m_displayCount"); c.SetValue(g, (byte)1); }
                        }
            });
            Try("policies", () =>
            {
                At(Samples.StockExchange).m_customBuffer2 = 215; At(Samples.Monument).m_customBuffer2 = 1850; At(Samples.Monument).m_finalExport = 160;
                foreach (var p in new[] { "MatchSecurity", "SubsidizedYouth", "VIPArea" }) Singleton<DistrictManager>.instance.SetCityPolicy((DistrictPolicies.Policies)Enum.Parse(typeof(DistrictPolicies.Policies), p));
            });
            Try("soil", () => { var f = Fake.Field(typeof(TerrainManager), "m_dirtBuffer"); f.SetValue(Singleton<TerrainManager>.instance, 320000); });
            Try("service buildings", () =>
            {
                var bm = Singleton<BuildingManager>.instance; var lists = (FastList<ushort>[])Fake.Field(typeof(BuildingManager), "m_serviceBuildings").GetValue(bm);
                int hotels = ItemClass.GetPublicServiceIndex(ItemClass.Service.Hotel);
                if (lists[hotels] == null) lists[hotels] = new FastList<ushort>();
                var names = new[] { "Grand Hotel", "Sunset Beach Resort", "Harbor Inn", "City Center Hotel" };
                for (int i = 0; i < names.Length; i++)
                {
                    ushort id = i == 0 ? Samples.Hotel : (ushort)(60 + i); int rooms = new[] { 120, 260, 48, 180 }[i];
                    if (i > 0) Samples.Building<HotelAI>(id, names[i], ItemClass.Service.Hotel, ai => { ai.m_rooms = rooms; ai.m_minRoomCost = 50; ai.m_maxRoomCost = 400; });
                    ref Building b = ref bm.m_buildings.m_buffer[id]; b.m_roomUsed = (ushort)(rooms * (9 - i) / 10); b.m_customBuffer1 = (ushort)(88 - i * 9);
                    lists[hotels].Add(id);
                }
            });
            Try("passengers", () =>
            {
                var list = Singleton<TransportManager>.instance.m_passengers;
                for (int i = 0; i < list.Length; i++) { int n = 4200 - i * 230 % 3900; list[i].m_residentPassengers.m_finalCount = list[i].m_residentPassengers.m_averageCount = (uint)n; list[i].m_touristPassengers.m_finalCount = list[i].m_touristPassengers.m_averageCount = (uint)(n / 6); }
            });
            Try("lines", () =>
            {
                var tm = Singleton<TransportManager>.instance; ushort id = 20;
                var lines = new[] { "Bus|Airport Express", "Bus|University Loop", "Trolleybus|Old Town Trolley", "Tram|Harbor Tram", "Metro|Red Line", "Metro|Blue Line", "Train|Coast Railway", "Ship|Harbor Ferry", "Airplane|Skyline Blimp", "Monorail|Center Monorail", "Pedestrian|Old Town Walk", "TouristBus|City Sights" };
                foreach (var l in lines)
                {
                    var p = l.Split('|');
                    var info = Samples.Info<TransportInfo>(p[0], ItemClass.Service.PublicTransport); info.m_transportType = (TransportInfo.TransportType)Enum.Parse(typeof(TransportInfo.TransportType), p[0]); info.m_vehicleType = Rides(p[0]);
                    // mods tell the kinds of line apart by these, as they are in the game
                    info.m_class.m_subService = p[0] == "Pedestrian" || p[0] == "TouristBus" ? ItemClass.SubService.PublicTransportTours : p[0] == "Trolleybus" ? ItemClass.SubService.PublicTransportTrolleybus : p[0] == "Airplane" ? ItemClass.SubService.PublicTransportPlane : (ItemClass.SubService)Enum.Parse(typeof(ItemClass.SubService), "PublicTransport" + p[0]);
                    info.m_class.m_level = p[0] == "Pedestrian" ? ItemClass.Level.Level5 : p[0] == "TouristBus" ? ItemClass.Level.Level3 : p[0] == "Ship" || p[0] == "Airplane" ? ItemClass.Level.Level2 : ItemClass.Level.Level1;
                    ref TransportLine line = ref tm.m_lines.m_buffer[id];
                    line = tm.m_lines.m_buffer[Samples.Line]; line.m_infoIndex = Samples.AddPrefab(info); line.m_lineNumber = id; line.m_vehicles = p[0] == "Pedestrian" ? (ushort)0 : Samples.Bus;
                    line.m_color = Color.HSVToRGB(id * 0.37f % 1f, 0.75f, 0.85f);
                    line.m_passengers.m_residentPassengers.m_averageCount = (uint)(400 + id * 67 % 900); line.m_passengers.m_touristPassengers.m_averageCount = (uint)(40 + id * 31 % 200);
                    Samples.Name(new InstanceID { TransportLine = id }, p[1]); id++;
                }
                tm.m_lineCount = lines.Length + 1;
            });
        }

        // ---- windows that the game opens with a text, an amount or a list ----

        /// Panels that another panel opens. In the game all of them were made, and had their first start, when the city was loaded.
        static readonly HashSet<MonoBehaviour> started = new HashSet<MonoBehaviour>();
        static readonly HashSet<MethodBase> once = new HashSet<MethodBase>();

        /// Things that a panel expects to find when it is made.
        public static void Before(UIComponent ui)
        {
            Pickers(ui); Tooltip(ui);
            foreach (var s in ui.GetComponentsInChildren<StoryMessagePanel>(true))
            {
                var f = Fake.Field(typeof(StoryMessagePanel), "m_fireworks");
                if (!(f.GetValue(s) as ParticleSystem)) { var go = new GameObject("Fireworks"); go.SetActive(false); f.SetValue(s, go.AddComponent<ParticleSystem>()); }
            }
            foreach (var s in ui.GetComponentsInChildren<DisasterReportPanel>(true)) Fake.Field(typeof(DisasterReportPanel), "m_warningPhasePanel").SetValue(s, Fake.Dormant<WarningPhasePanel>());
        }

        /// Shows the tooltip of the component under the mouse by itself, when the game's own way does not (it stops when something in the panels goes wrong).
        class TooltipFollower : MonoBehaviour
        {
            UILabel mine;
            void LateUpdate()
            {
                try
                {
                    var view = UIView.GetAView(); if (view == null) return;
                    var game = view.defaultTooltipBox;
                    UIComponent over = UIInput.hoveredComponent; string text = null;
                    for (var c = over; c != null && string.IsNullOrEmpty(text); c = c.parent) if (c.isVisible && !string.IsNullOrEmpty(c.tooltip)) text = c.tooltip;
                    if (game != null && game.isVisible && game != mine) { if (mine != null) mine.Hide(); return; }
                    if (string.IsNullOrEmpty(text) || over == null) { if (mine != null && mine.isVisible) mine.Hide(); return; }
                    if (mine == null)
                    {
                        var like = view.GetComponentsInChildren<UILabel>(true).FirstOrDefault(l => l.font != null && l.atlas != null && l != game); if (like == null) return;
                        mine = (UILabel)view.AddUIComponent(typeof(UILabel)); mine.name = "HarnessTooltip";
                        mine.atlas = like.atlas; mine.font = like.font; mine.backgroundSprite = "InfoviewPanel"; mine.color = new Color32(0, 0, 0, 235); mine.textColor = new Color32(255, 255, 255, 255); mine.padding = new RectOffset(10, 10, 6, 6); mine.autoSize = true; mine.isInteractive = false;
                    }
                    if (mine.text != text) mine.text = text;
                    var gui = view.ScreenPointToGUI((Vector2)Input.mousePosition) / view.inputScale;
                    var x = gui.x + 16f; var y = gui.y + 22f;
                    var size = view.GetScreenResolution() / view.inputScale;
                    if (x + mine.width > size.x) x = size.x - mine.width;
                    if (y + mine.height > size.y) y = gui.y - mine.height - 6f;
                    mine.relativePosition = new Vector3(x, y);
                    if (!mine.isVisible) mine.Show();
                    mine.BringToFront();
                }
                catch (Exception) { }
            }
        }

        /// The small box with a text that appears beside the mouse.
        static void Tooltip(UIComponent ui)
        {
            var view = UIView.GetAView(); if (view.defaultTooltipBox != null) { if (false && UnityEngine.Object.FindObjectOfType<TooltipFollower>() == null) { var go2 = new GameObject("Tooltip follower"); UnityEngine.Object.DontDestroyOnLoad(go2); go2.AddComponent<TooltipFollower>(); } return; }
            if (false && UnityEngine.Object.FindObjectOfType<TooltipFollower>() == null) { var go3 = new GameObject("Tooltip follower"); UnityEngine.Object.DontDestroyOnLoad(go3); go3.AddComponent<TooltipFollower>(); }
            var like = ui.GetComponentsInChildren<UILabel>(true).FirstOrDefault(l => l.font != null && l.atlas != null); if (like == null) return;
            var box = (UILabel)view.AddUIComponent(typeof(UILabel)); box.name = "DefaultTooltip";
            box.atlas = like.atlas; box.font = like.font; box.backgroundSprite = "InfoviewPanel"; box.color = new Color32(0, 0, 0, 235); box.textColor = new Color32(255, 255, 255, 255); box.padding = new RectOffset(10, 10, 6, 6); box.textScale = 0.8f; box.isInteractive = false; box.isVisible = false;
            view.defaultTooltipBox = box;
            if (false && UnityEngine.Object.FindObjectOfType<TooltipFollower>() == null) { var tgo = new GameObject("Tooltip follower"); UnityEngine.Object.DontDestroyOnLoad(tgo); tgo.AddComponent<TooltipFollower>(); }
        }

        static bool NotTwice(MonoBehaviour __instance) { return !started.Contains(__instance); }

        public static void StartNow(UIComponent ui)
        {
            foreach (var script in ui.GetComponentsInChildren<MonoBehaviour>(true).Where(s => s.enabled && s is UICustomControl))
            {
                MethodInfo start = null;
                for (var t = script.GetType(); t != null && start == null; t = t.BaseType) start = t.GetMethod("Start", All | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (start == null || start.ReturnType != typeof(void)) continue;
                if (once.Add(start)) Patch(start, "NotTwice");
                try { start.Invoke(script, null); } catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
                started.Add(script);
            }
            later.Add(ui);
        }
        static readonly List<UIComponent> later = new List<UIComponent>();

        /// What these panels do when a city has been loaded.
        public static void CityLoaded(UIComponent ui)
        {
            foreach (var script in ui.GetComponentsInChildren<MonoBehaviour>(true).Where(s => s is PublicTransportDetailPanel || s is StoryMessagePanel))
                try { Call(script, "OnLevelLoaded", SimulationManager.UpdateMode.NewGameFromMap); } catch (Exception e) { Debug.LogException(e.InnerException ?? e); }
        }

        public static void Open(string name, UIComponent ui)
        {
            Try(name, () =>
            {
                var script = ui.GetComponents<MonoBehaviour>().FirstOrDefault(s => s.GetType().Name == name) ?? ui.GetComponents<MonoBehaviour>().FirstOrDefault(s => s is UICustomControl);
                var tm = Singleton<DistrictManager>.instance;
                switch (name)
                {
                    case "BailoutPanel": Call(script, "SetAmount", 50000); break;
                    case "BuySellInvestmentPanel": Call(script, "SetInvestment", (byte)0); break;
                    case "ConfirmPanel": Call(script, "SetMessage", "Delete line", "Are you sure you want to delete Harbor Line?"); break;
                    case "ExitConfirmPanel": Call(script, "SetMessage", "Quit", "Unsaved progress will be lost. Do you want to quit?"); break;
                    case "WaitPanel": Call(script, "SetMessage", "Please wait", "Saving Sample City..."); break;
                    case "TimerConfirmPanel": Call(script, "SetMessage", "Keep these display settings?", "The old settings return in {0} seconds."); break;
                    case "ExceptionPanel": Call(script, "SetMessage", "An error occurred", "NullReferenceException: Object reference not set to an instance of an object\n  at SampleMod.SamplePanel.UpdateBindings ()\n  at WorldInfoPanel.LateUpdate ()", false); break;
                    case "MessageBoxPanel":
                        foreach (var l in ui.GetComponentsInChildren<UILabel>(true)) { if (l.name == "Caption") l.text = "Mod updated"; else if (l.text == ":D") l.text = "Sample Mod has a new version. Open its options to see what changed."; }
                        break;
                    case "EpicAchievementPanel":
                        Get<UILabel>(script, "m_Name").text = ColossalFramework.Globalization.Locale.Get("ACH_TITLE", "AirlineTycoon"); Get<UILabel>(script, "m_Description").text = ColossalFramework.Globalization.Locale.Get("ACH_DESC", "AirlineTycoon");
                        break;
                    case "GameAreaInfoPanel": Fake.Field(typeof(GameAreaInfoPanel), "m_AreaIndex").SetValue(script, 0); Call(script, "ShowInternal", 0); break;
                    case "HotelChainPanel": Call(script, "OnBecameVisible"); break;
                    case "AcademicYearReportPanel": Call(script, "PopupPanel", new List<byte> { Samples.Campus }, (byte)0, false); break;
                    case "ParkAreaUnlockingPanel":
                        var m = ScriptableObject.CreateInstance<ManualMilestone>(); m.name = m.m_name = "Amusement Park Level 4"; m.m_name = m.name;
                        Fake.Field(script.GetType(), "m_unlockAllIsEnabled").SetValue(script, false);
                        Call(script, "OnMilestoneUnlocked", m); Unlocked(script);
                        break;
                    case "StoryMessagePanel":
                        foreach (var p in new[] { "PanelWin", "PanelLose", "PanelFine", "PanelReason", "PanelRestart", "PanelWon" }) { var c = ui.Find(p); if (c != null) c.isVisible = false; }
                        ui.Find<UILabel>("Caption").text = "A new beginning"; ui.Find<UILabel>("MessageText").text = "The harbor is open again and the first ships are on their way. Reach 50,000 citizens to bring the festival to town.";
                        foreach (var l in ui.Find("PanelReward").GetComponentsInChildren<UILabel>(true)) l.text = "You have gained " + 250000.ToString("C0", new System.Globalization.CultureInfo("en-US")) + " money!";
                        foreach (var p in new[] { "PanelMessage", "PanelReward", "PanelOK" }) { var c = ui.Find(p); if (c != null) c.isVisible = true; }
                        break;
                    case "DisasterReportPanel": Reports(script); break;
                    case "ChirpOptionsPanel": Chirpers(script); break;
                    case "NewGamePanel":
                        NewGames(ui);
                        break;
                    case "DistrictWorldInfoPanel":
                        var styles = ui.Find<UIDropDown>("StyleDropdown"); if (styles != null) { styles.items = new[] { "Default", "European", "Sample Style" }; styles.selectedIndex = 0; }
                        break;
                    case "HappinessInfoViewPanel":
                        foreach (var s in ui.GetComponentsInChildren<UITextureSprite>(true)) s.texture = Bar(new[] { new Color(0.85f, 0.2f, 0.15f, 1f), new Color(0.95f, 0.8f, 0.2f, 1f), new Color(0.35f, 0.8f, 0.2f, 1f) });
                        break;
                    case "LoadPanel": case "SavePanel": Saves(script); break;
                    case "DebugOutputPanel":
                        foreach (var line in new[] { "Sample Mod 1.2 enabled", "Sample Mod: 24 buildings found", "Sample Mod: settings saved" }) DebugOutputPanel.AddMessage(ColossalFramework.Plugins.PluginManager.MessageType.Message, line);
                        break;
                }
            });
        }

        static void Unlocked(MonoBehaviour panel)
        {
            var button = Get<UIButton>(panel, "m_ParkButton");
            if (button.objectUserData == null) { button.objectUserData = Samples.Park; button.text = "Sunset Park "; Get<UILabel>(panel, "m_ParkLabel").text = StringUtils.SafeFormat(ColossalFramework.Globalization.Locale.Get("PAUNLOCKINGPANEL_PARKBUTTONLABEL"), "4"); }
            var bonus = Get<UILabel>(panel, "m_levelBonusLabel"); if (bonus != null) bonus.isVisible = false;
            var items = Fake.Field(panel.GetType(), "m_UnlockedItems").GetValue(panel) as UITemplateList<UIComponent>; var names = new[] { "Ferris Wheel", "Rollercoaster", "Pirate Ship Ride", "Haunted House" };
            if (items.items.Count > 0) return;
            items.SetItemCount(names.Length);
            for (int i = 0; i < names.Length; i++) { var name = items.items[i].Find<UILabel>("Name"); if (name != null) name.text = names[i]; var s = items.items[i].Find<UISprite>("Thumbnail"); if (s != null) s.spriteName = "ThumbnailBuildingDefault"; }
        }

        static void NewGames(UIComponent ui)
        {
            foreach (var t in ui.GetComponentsInChildren<UITabstrip>(true)) foreach (var b in t.GetComponentsInChildren<UIButton>(true)) b.isEnabled = true;
            foreach (var s in ui.GetComponentsInChildren<MonoBehaviour>(true).Where(x => x is NewGamePanel || x is NewScenarioGamePanel).ToArray())
            {
                bool maps = s is NewGamePanel;
                var missing = Get<UIComponent>(s, "m_DLCNotOwnedPanel"); if (missing != null) missing.isVisible = false;
                var list = Get<UIListBox>(s, "m_FileList"); list.items = maps ? new[] { "Harbor Bay", "Green Plains", "Two Rivers", "Sandy Beach", "Foggy Hills" } : new[] { "Ferry Empire", "Fix the Traffic", "Island Hopping", "Trains!" }; list.selectedIndex = 0;
                foreach (var t in new[] { "m_Theme|Map theme: Temperate", "m_BuildableArea|Suitable area for building: 72 %", "m_Author|Created by Sample Author", "m_ScenarioDescription|Bring 20,000 visitors to the harbor with ferries before the year ends." }) { if (maps && t.StartsWith("m_Sc")) continue; var x = t.Split('|'); var l = Get<UILabel>(s, x[0]); if (l != null) l.text = x[1]; }
                foreach (var t in new[] { "m_OilResources|0.35", "m_OreResources|0.5", "m_ForestryResources|0.8", "m_FertilityResources|0.65", "m_WaterResources|0.4" }) { var x = t.Split('|'); var b = Get<UIProgressBar>(s, x[0]); if (b != null) b.value = float.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture); }
                foreach (var n in new[] { "Oil", "Ore", "Forestry", "Fertility", "Water" }) { var no = Get<UIComponent>(s, "m_" + n + "NoResources"); if (no != null) no.isVisible = false; }
                foreach (var d in s.GetComponentsInChildren<UIDropDown>(true)) if (d.items.Length == 0 || d.items[0].StartsWith("fgdf")) { d.items = new[] { "None" }; d.selectedIndex = 0; }
                var start = Get<UIComponent>(s, "m_StartButton"); if (start != null) start.isEnabled = true;
            }
        }

        static void Reports(MonoBehaviour panel)
        {
            var list = Get<IList>(panel, "m_reports"); var type = list.GetType().GetGenericArguments()[0];
            var texts = new[] { "Meteor strike|12|27|840|0|260|9|14|0", "Forest fire|0|2|0|0|0|5|180|0", "Tornado|3|11|320|90|410|0|0|0" };
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i].Split('|'); var r = Activator.CreateInstance(type, true);
                var day = Singleton<SimulationManager>.instance.m_currentGameTime.AddDays(-9 * i - 2);
                Fake.Field(type, "m_expiryDate").SetValue(r, day.AddYears(1)); Fake.Field(type, "m_title").SetValue(r, day.ToString("dd/MM/yyyy"));
                var names = Fake.Field(type, "m_disasterNames"); var text = names.FieldType.GetNestedTypes(All).First(x => x.Name == "String");
                names.SetValue(r, Activator.CreateInstance(text, t[0]));
                var numbers = new[] { "totalCitizensLost", "totalBuildingsDestroyed", "totalRoadMetersDestroyed", "totalTrainTrackMetersDestroyed", "totalPowerLineMetersDestroyed", "totalBuildingFires", "totalForestFires", "totalBuildingsUpgraded" };
                for (int n = 0; n < numbers.Length; n++) Fake.Field(type, numbers[n]).SetValue(r, uint.Parse(t[n + 1]));
                list.Add(r);
            }
            Get<UIListBox>(panel, "m_listBox").items = texts.Select(t => t.Split('|')[0]).ToArray(); Get<UIListBox>(panel, "m_listBox").selectedIndex = 0;
            Call(panel, "Refresh");
        }

        static void Chirpers(MonoBehaviour panel)
        {
            var atlas = (UITextureAtlas)AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("CSLHarness.GamePanelLoader")).First(t => t != null).GetMethod("Atlas", All).Invoke(null, new object[] { "ChirperAtlas" });
            var owner = Fake.Dormant<ChirpPanel>(); Fake.Field(typeof(ChirpPanel), "m_ChirperAtlas").SetValue(owner, atlas);
            var names = atlas.sprites.Select(s => s.name).Where(n => atlas[n + "Hovered"] != null && atlas[n + "Pressed"] != null).ToArray();
            var f = Fake.Field(typeof(ChirpPanel), "m_ChirperSet"); var type = f.FieldType.GetElementType(); var sets = Array.CreateInstance(type, names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                var set = Activator.CreateInstance(type, true);
                foreach (var p in new[] { "m_SetName|", "m_Normal|", "m_Pressed|Pressed", "m_Hovered|Hovered", "m_Achievement|-" }) { var x = p.Split('|'); Fake.Field(type, x[0]).SetValue(set, x[1] == "-" ? "" : names[i] + x[1]); }
                sets.SetValue(set, i);
            }
            f.SetValue(owner, sets); Fake.Field(typeof(ChirpPanel), "m_visibleSet").SetValue(owner, names[0]);
            panel.GetType().GetProperty("owner", All).SetValue(panel, owner, null);
        }

        static void Saves(MonoBehaviour panel)
        {
            var names = new[] { "Sample City|45,000|$84,500,000|1", "Harbor Town|12,500|$3,120,000|4", "Old Valley|87,300|$212,000,000|19" };
            var add = panel.GetType().GetMethods(All).First(m => m.Name == "AddToListing" && m.GetParameters().Length == 6);
            var asset = (ColossalFramework.Packaging.Package.Asset)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(ColossalFramework.Packaging.Package.Asset));
            foreach (var n in names)
            {
                var t = n.Split('|'); var day = DateTime.Now.AddDays(-int.Parse(t[3]));
                add.Invoke(panel, new object[] { t[0], day, asset, new SaveGameMetaData { cityName = t[0], population = t[1], cash = t[2], timeStamp = day, environment = "Temperate", mods = new ModInfo[0], assets = new ModInfo[0] }, true, false });
            }
            var list = Get<UIListBox>(panel, panel is SavePanel ? "m_FileList" : "m_SaveList"); list.items = (string[])Call(panel, "GetListingItems"); list.selectedIndex = 0;
            if (!(panel is LoadPanel)) return;
            foreach (var p in new[] { "m_CityName|Sample City", "m_Population|45,000", "m_Cash|$84,500,000", "m_MapTheme|Temperate" }) { var x = p.Split('|'); var l = Get<UILabel>(panel, x[0]); if (l != null) { l.text = x[1]; l.isVisible = true; } }
            foreach (var p in new[] { "m_PopulationLabel", "m_CashLabel", "m_MapThemeLabel", "m_saveStatsPanel" }) { var c = Get<UIComponent>(panel, p); if (c != null) c.isVisible = true; }
            var none = Get<UIComponent>(panel, "m_labelNoSearchResults"); if (none != null) none.isVisible = false;
            var button = Get<UIComponent>(panel, "m_LoadButton"); if (button != null) button.isEnabled = true;
        }
    }
}
