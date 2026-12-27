using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.DataBinding;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLScenario
{
    /// <summary>The parts of a fake city that every mod can use. Nothing in here knows about a certain mod.
    /// Usual order: City(), PatchGame(), AddBuilding(...), UseGameAtlas(...), then open the panel.</summary>
    public static class Fake
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Log(string s) { Debug.Log("[Scenario] " + s); }

        public static FieldInfo Field(Type t, string n)
        {
            for (; t != null; t = t.BaseType) { var f = t.GetField(n, All | BindingFlags.DeclaredOnly); if (f != null) return f; }
            throw new MissingFieldException(n);
        }

        /// A component whose Awake/Start never run: the game's managers expect a loaded city.
        public static T Dormant<T>() where T : Component
        {
            var go = new GameObject("Stub " + typeof(T).Name);
            go.SetActive(false);
            return go.AddComponent<T>();
        }

        public static T Manager<T>() where T : Component
        {
            var m = Dormant<T>();
            typeof(Singleton<>).MakeGenericType(typeof(T)).GetField("sInstance", All).SetValue(null, m);
            // Awake would have made the collections and locks.
            foreach (var f in typeof(T).GetFields(All))
            {
                if (f.IsStatic || f.FieldType.IsValueType || f.GetValue(m) != null) continue;
                var ns = f.FieldType.Namespace;
                if (f.FieldType == typeof(object) || (f.FieldType.IsGenericType && !f.FieldType.IsAbstract && ns == "System.Collections.Generic")) f.SetValue(m, Activator.CreateInstance(f.FieldType));
            }
            if (m is ISimulationManager part) SimulationManager.RegisterSimulationManager(part);      // the list of managers, which mods look at
            return m;
        }

        /// The first place in the game's lists of assets is empty, also before a city is loaded. Mods ask for the assets of all the building numbers, used or not.
        public static void EmptyAssets<T>() where T : PrefabInfo
        {
            var prefabs = (FastList<PrefabCollection<T>.PrefabData>)Field(typeof(PrefabCollection<T>), "m_simulationPrefabs").GetValue(null);
            if (prefabs.m_size == 0) prefabs.Add(default(PrefabCollection<T>.PrefabData));
        }

        static bool PanelTypes(ref IEnumerable<Type> __result)
        {
            Type[] all;
            try { all = typeof(WorldInfoPanel).Assembly.GetTypes(); } catch (ReflectionTypeLoadException e) { all = e.Types; }
            __result = all.Where(t => t != null && t.IsClass && !t.IsAbstract && t.IsSubclassOf(typeof(WorldInfoPanel))).ToArray();
            return false;
        }

        static Type[] GetLoadableTypes(this Assembly a) { try { return a.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); } }
        static bool AnyStation(ref ushort __result) { __result = 6; return false; }       // the first building of the samples that is a place to go to
        /// The area that all buildings are in, for the panels of areas.
        public static byte ParkHere;
        static bool InPark(ref byte __result) { __result = ParkHere; return ParkHere == 0; }
        static void OnLine(ref bool __result, ref Vehicle __1) { if (__1.m_transportLine != 0) __result = true; }
        static bool Visitors(ref int __2, ref int __3, ref int __4) { __2 = 340; __3 = 180; __4 = 900; return false; }
        static bool SomeFloat(ref float __result) { __result = 12f; return false; }
        static bool SomeInt(ref int __result) { __result = 12; return false; }
        static Exception Quiet(Exception __exception) { return null; }
        static bool TeamColor(ref EventData __1, Color32 __2) { __1.m_color = __2; return false; }
        static bool Waiting(ushort __0, ref int __result) { __result = 4 + __0 * 37 % 29; return false; }

        static bool DoNow(object[] __args)
        {
            var work = __args[__args.Length - 1];
            try { if (work is Action a) a(); else if (work is IEnumerator e) while (e.MoveNext()) { } } catch (Exception x) { Debug.LogException(x); }
            return !(work is Action);
        }

        static bool Skip() => false;
        static bool ReturnFalse(ref bool __result) { __result = false; return false; }
        static bool ZeroFloat(ref float __result) { __result = 0f; return false; }
        static bool ZeroInt(ref int __result) { __result = 0; return false; }
        static bool Yes(ref bool __result) { __result = true; return false; }

        /// "name=Silo;fill=60" becomes a list of names and values.
        public static Dictionary<string, string> Args(string text)
        {
            return (text ?? "").Split(';').Where(a => a.Contains("=")).ToDictionary(a => a.Split('=')[0].Trim(), a => a.Substring(a.IndexOf('=') + 1));
        }

        /// The managers that panels ask for data, empty but usable.
        public static void City()
        {
            Log("building managers");
            var bm = Manager<BuildingManager>();
            bm.m_buildings = new Array16<Building>(49152u);
            var bonus = Field(typeof(BuildingManager), "m_finalFacultyBonus"); bonus.SetValue(bm, Array.CreateInstance(bonus.FieldType.GetElementType(), 16));
            var sim = Manager<SimulationManager>();
            sim.m_metaData = (SimulationMetaData)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(SimulationMetaData));
            sim.m_metaData.m_environment = "Temperate";
            var dm = Manager<DistrictManager>();
            dm.m_parkGrid = new DistrictManager.Cell[512 * 512];
            dm.m_parks = new Array8<DistrictPark>(128u);
            dm.m_districtGrid = new DistrictManager.Cell[512 * 512];
            dm.m_districts = new Array8<District>(128u);
            Manager<InfoManager>(); Manager<InstanceManager>(); Manager<VehicleManager>();
            Manager<LoadingManager>(); Manager<MessageManager>(); 
            var economy = Manager<EconomyManager>();
            economy.m_EconomyWrapper = new EconomyWrapper(economy);
            foreach (var n in new[] { "m_serviceBudgetDay", "m_serviceBudgetNight" }) Field(typeof(EconomyManager), n).SetValue(economy, Enumerable.Repeat(100, 42).ToArray());
            Field(typeof(ToolsModifierControl), "m_CameraController").SetValue(null, Dormant<CameraController>());

            Log("the fake city is ready");
        }

        /// A few game methods need Steam or the real game, these get a simple answer here.
        public static void PatchGame()
        {
            try { typeof(BuildingInfo).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { foreach (var m in e.LoaderExceptions.Select(x => x == null ? "null" : x.Message + " | " + ((x as TypeLoadException)?.TypeName)).Distinct()) Log("type load: " + m); }
            // A few game classes cannot load in the editor, which makes Assembly.GetTypes throw; list the rest.
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(WorldInfoPanel).GetMethod("GetEnumerableOfType", All).MakeGenericMethod(typeof(WorldInfoPanel)),
                new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("PanelTypes", All)));
            // The profanity filter asks Steam, which is not there.
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(UITextField).GetMethod("FilterText", All), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Skip", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(SteamHelper).GetMethod("IsDLCOwned", All), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Yes", All)));
            // This needs the resource maps of a running city.
            var students = typeof(DistrictPark).GetMethods(All).First(x => x.Name == "CalculateExchangeStudentAttractiveness");
            new HarmonyLib.Harmony("CSLScenario").Patch(students, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod(students.ReturnType == typeof(float) ? "SomeFloat" : "SomeInt", All)));
            // Controllers are read through Steam.
            foreach (var m in typeof(SteamController).GetMethods(All | BindingFlags.DeclaredOnly).Where(m => m.ReturnType == typeof(bool) && !m.IsGenericMethodDefinition && (m.Name.StartsWith("GetDigital") || m.Name == "GetAnyDigitalActionDown")))
                new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("ReturnFalse", All)));
            // Everything is unlocked. What a button asks the simulation to do is done at once, because no simulation runs.
            foreach (var m in typeof(UnlockManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "Unlocked" && x.ReturnType == typeof(bool)).Concat(typeof(DistrictManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "IsPolicyLoaded")).Cast<MethodBase>())
                new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Yes", All)));
            foreach (var m in typeof(MilestoneInfo).Assembly.GetLoadableTypes().Where(x => typeof(MilestoneInfo).IsAssignableFrom(x)).SelectMany(x => x.GetMethods(All | BindingFlags.DeclaredOnly)).Where(x => x.Name == "IsPassed" && !x.IsAbstract))
                new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Yes", All)));
            foreach (var m in typeof(SimulationManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "AddAction"))
                new HarmonyLib.Harmony("CSLScenario").Patch(m.IsGenericMethodDefinition ? m.MakeGenericMethod(typeof(bool)) : m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("DoNow", All)));
            // Buttons that leave the panel for the city: move the building, go to it, show its routes. There is no city, so the panel stays.
            foreach (var type in typeof(WorldInfoPanel).Assembly.GetLoadableTypes().Where(x => typeof(WorldInfoPanel).IsAssignableFrom(x)))
                foreach (var m in type.GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "TempHide" || x.Name == "OnRelocateBuilding" || x.Name == "OnShowHideRoutesButtonClicked" || x.Name == "OnLocationMarkerClicked"))
                    new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Skip", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(SportMatchAI).GetMethod("SetColor", All | BindingFlags.DeclaredOnly), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("TeamColor", All)));
            // where a vehicle is on its line comes from its route, which needs a running city. The last stop is used instead.
            foreach (var m in typeof(VehicleAI).Assembly.GetLoadableTypes().Where(x => typeof(VehicleAI).IsAssignableFrom(x)).SelectMany(x => x.GetMethods(All | BindingFlags.DeclaredOnly)).Where(x => x.Name == "GetProgressStatus" && !x.IsAbstract))
                new HarmonyLib.Harmony("CSLScenario").Patch(m, null, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("OnLine", All)));
            foreach (var m in typeof(GuideTriggerBase).Assembly.GetLoadableTypes().Where(x => typeof(GuideTriggerBase).IsAssignableFrom(x)).SelectMany(x => x.GetMethods(All | BindingFlags.DeclaredOnly)).Where(x => (x.Name == "Activate" || x.Name == "Deactivate" || x.Name == "Disable") && x.ReturnType == typeof(void) && !x.IsAbstract))
                new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Skip", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(ColossalFramework.Threading.DispatcherBase).GetMethod("Dispatch", new[] { typeof(Action) }), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("DoNow", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(EventAI).GetMethod("CountVisitors", All), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Visitors", All)));
            // the list of things to unlock in a pedestrian zone is not in the exported panel
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(PedestrianZoneWorldInfoPanel).GetMethod("SpawnCategory", All), null, null, null, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Quiet", All)));
            // no race has been driven yet, the game does not expect that
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(RaceEventWorldInfoPanel).GetMethod("UpdateRankings", All), null, null, null, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Quiet", All)));
            // a loaded game stops the program from closing, to unload the city first
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(LoadingManager).GetMethod("OnApplicationQuit", All), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Skip", All)));
            foreach (var m in typeof(RenderManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(x => x.Name == "UpdateInstance")) new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Skip", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(BuildingManager).GetMethods(All).First(x => x.Name == "FindTransportBuilding"), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("AnyStation", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(DistrictManager).GetMethod("GetPark", new[] { typeof(Vector3) }), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("InPark", All)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(TransportLine).GetMethod("CalculatePassengerCount", All), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Waiting", All)));
            foreach (var m in typeof(LoadingManager).GetMethods().Where(x => x.Name == "SupportsExpansion")) new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Yes", All)));
        }

        /// Puts a building with this AI in the city and returns it, so that the caller can fill in its stock and problems.
        public static ref Building AddBuilding<T>(ushort id, string name, ItemClass.Service service, out T ai) where T : BuildingAI
        {
            var info = Dormant<BuildingInfo>();
            info.gameObject.name = name;
            info.m_class = ScriptableObject.CreateInstance<ItemClass>();
            info.m_class.m_service = service;
            ai = info.gameObject.AddComponent<T>();
            ai.m_info = info; info.m_buildingAI = ai;

            var prefabs = (FastList<PrefabCollection<BuildingInfo>.PrefabData>)Field(typeof(PrefabCollection<BuildingInfo>), "m_simulationPrefabs").GetValue(null);
            if (prefabs.m_size == 0) prefabs.Add(default(PrefabCollection<BuildingInfo>.PrefabData));
            object data = default(PrefabCollection<BuildingInfo>.PrefabData);
            Field(data.GetType(), "m_prefab").SetValue(data, info);
            Field(data.GetType(), "m_name").SetValue(data, name);
            ref Building building = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id];
            building.m_infoIndex = (ushort)prefabs.m_size;
            prefabs.Add((PrefabCollection<BuildingInfo>.PrefabData)data);
            building.m_flags = Building.Flags.Created | Building.Flags.Completed | Building.Flags.Active | Building.Flags.CustomName;
            building.m_productionRate = 100; building.m_health = 100;

            var names = Field(typeof(InstanceManager), "m_names");
            var manager = Singleton<InstanceManager>.instance;
            if (names.GetValue(manager) == null) names.SetValue(manager, Activator.CreateInstance(names.FieldType));
            ((IDictionary)names.GetValue(manager))[new InstanceID { Building = id }] = name;
            return ref building;
        }

        /// The game's sprites, as default for new controls. Mods that look the atlas up by the name "Ingame" find it this way too.
        public static UITextureAtlas UseGameAtlas(UIView view, Func<string, UIComponent> load)
        {
            var any = (UIPanel)load("VariationPanel");
            any.isVisible = false;
            view.defaultAtlas = any.atlas;
            return any.atlas;
        }

        /// Makes a panel of the mod by its class name and shows it. Enough for panels that need no city data.
        public static UIComponent OpenClass(UIView view, string name)
        {
            Type type = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) type = type ?? a.GetType(name);
            if (type == null) throw new ArgumentException("There is no class " + name + " in the mod.");
            if (!typeof(UIComponent).IsAssignableFrom(type)) throw new ArgumentException(name + " is not a UIComponent, open it in Scenario.cs.");
            // a window that has a static maker with no arguments (CreateMainMenuWindow) is made the way the mod makes it
            UIComponent panel = null;
            // the mod may have made the window itself when it started (a second one would share, and then destroy, the first one's pictures)
            foreach (var have in Resources.FindObjectsOfTypeAll(type)) { var comp = have as UIComponent; if (comp != null && comp.gameObject.scene.IsValid() && panel == null) { panel = comp; Log("window of the mod: " + comp.name); } }
            foreach (var m in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                if (panel == null && m.GetParameters().Length == 0 && type.IsAssignableFrom(m.ReturnType) && m.Name.StartsWith("Create")) { try { Log("maker " + m.Name); panel = (UIComponent)m.Invoke(null, null); } catch (Exception e) { Log("maker " + m.Name + " failed: " + (e.InnerException ?? e).Message); } }
            if (panel == null) panel = view.AddUIComponent(type);
            panel.isVisible = true;
            panel.relativePosition = new Vector3(100f, 140f);
            return panel;
        }

        public static UIPanel Plain(UIView view, string name, UIComponent parent)
        {
            var p = (UIPanel)(parent == null ? view.AddUIComponent(typeof(UIPanel)) : parent.AddUIComponent(typeof(UIPanel)));
            p.name = name; return p;
        }

        /// The panel's Start destroys a template that still listens to a component it keeps. Harness workaround: without it the panel cannot open here.
        public static void DropDeadHandlers()
        {
            foreach (var c in Resources.FindObjectsOfTypeAll(typeof(UIComponent)).Cast<UIComponent>())
                for (var t = c.GetType(); t != typeof(object) && t != null; t = t.BaseType)
                    foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly))
                    {
                        if (f.IsStatic || !typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                        var d = (Delegate)f.GetValue(c);
                        if (d == null) continue;
                        foreach (var h in d.GetInvocationList())
                            if (h.Target is UnityEngine.Object o && o == null) { Log("dead handler: " + c.name + "." + f.Name + " -> destroyed " + h.Target.GetType().Name); d = Delegate.Remove(d, h); }
                        f.SetValue(c, d);
                    }
        }

        public static void Bind(Transform t)
        {
            bool was = t.gameObject.activeSelf;
            t.gameObject.SetActive(false);
            var bind = t.gameObject.AddComponent<BindEvent>();
            bind.enabled = false;
            t.gameObject.SetActive(was);
            foreach (var n in new[] { "m_DataTarget", "m_DataSource" })
            {
                var f = typeof(BindEvent).GetField(n, All);
                if (f != null && f.GetValue(bind) == null) f.SetValue(bind, Activator.CreateInstance(f.FieldType));
            }
        }

        public static UIDynamicPanels.DynamicPanelInfo Entry(string name, UIComponent root, UIView view, bool instance)
        {
            var e = new UIDynamicPanels.DynamicPanelInfo { viewOwner = view };
            Field(e.GetType(), "m_Name").SetValue(e, name);
            Field(e.GetType(), "m_PanelRoot").SetValue(e, root);
            if (instance) e.AddInstance(root);
            return e;
        }
    }
}
