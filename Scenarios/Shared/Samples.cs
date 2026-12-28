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
    /// <summary>A city with all the game's managers and one sample of most things that a panel can be about.</summary>
    public static class Samples
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        // Buildings
        public const ushort House = 1, Service = 2, Warehouse = 3, Factory = 4, Shelter = 5, Monument = 6, Stadium = 7, Hotel = 8, StockExchange = 9, Office = 10, Festival = 11, MediaTower = 12, SportsArena = 13, Gate = 14, RaceStart = 2002;
        // Citizens, and the people and animals that walk around
        public const uint Resident = 100, Tourist = 101;
        public const ushort ResidentWalker = 1, TouristWalker = 2, Animal = 3, ServicePerson = 4, Racer = 5;
        // Vehicles
        public const ushort Car = 1, TouristCar = 2, ServiceCar = 3, Bus = 4, RaceCar = 5, Meteor = 6;
        public const byte District = 1;
        // Areas
        public const byte Park = 1, Industry = 2, Campus = 3, Airport = 4, PedestrianZone = 5;
        public const ushort Line = 1, Road = 1, Stop = 10;
        /// A junction of four roads with traffic lights: node Junction, and road ends and segments Junction + 1 to + 4.
        public const ushort Junction = 200;

        /// Managers that start threads or load a city, these stay asleep.
        static readonly HashSet<string> asleep = new HashSet<string> { "SimulationManager", "LoadingManager", "ErrorManager", "CODebug", "PopsManager", "AudioManager", "RenderManager", "ToolManager" };

        /// The game's managers with their real (empty) lists. Their updates stay off, nothing in the city moves.
        public static void Managers(Func<string, UIComponent> load)
        {
            Fake.EmptyAssets<BuildingInfo>(); Fake.EmptyAssets<VehicleInfo>(); Fake.EmptyAssets<CitizenInfo>(); Fake.EmptyAssets<NetInfo>(); Fake.EmptyAssets<PropInfo>(); Fake.EmptyAssets<TreeInfo>(); Fake.EmptyAssets<TransportInfo>(); Fake.EmptyAssets<EventInfo>(); Fake.EmptyAssets<DisasterInfo>();
            var sim = Fake.Manager<SimulationManager>();
            sim.m_metaData = new SimulationMetaData { m_environment = "Temperate", m_CityName = "Sample City", m_updateMode = SimulationManager.UpdateMode.NewGameFromMap };
            sim.m_currentFrameIndex = 300000; sim.m_referenceFrameIndex = 300000;
            sim.m_currentGameTime = new DateTime(2026, 6, 1, 12, 0, 0);
            sim.m_timePerFrame = new TimeSpan(1476562500); sim.m_timeOffsetTicks = sim.m_currentGameTime.Ticks - 300000L * 1476562500L;     // 4096 frames are a week, as in the game
            Fake.Field(typeof(ToolsModifierControl), "m_CameraController").SetValue(null, Fake.Dormant<CameraController>());
            foreach (var type in GameTypes().Where(t => !t.IsAbstract && IsSingleton(t) && t.Name != "SimulationManager"))
            {
                var instance = typeof(Singleton<>).MakeGenericType(type).GetField("sInstance", All);
                if ((UnityEngine.Object)instance.GetValue(null) != null) continue;
                if (asleep.Contains(type.Name)) { typeof(Fake).GetMethod("Manager").MakeGenericMethod(type).Invoke(null, null); continue; }
                var manager = (MonoBehaviour)new GameObject(type.Name).AddComponent(type);
                manager.enabled = false;
                instance.SetValue(null, manager);
            }
            foreach (var type in GameTypes().Where(t => !t.IsAbstract && IsSingleton(t))) Complete((MonoBehaviour)typeof(Singleton<>).MakeGenericType(type).GetField("sInstance", All).GetValue(null), load);
            Daylight();
            // The game sets this while it starts. Without it a number field fails on every digit.
            if (ColossalFramework.Globalization.LocaleManager.cultureInfo == null) ColossalFramework.Globalization.LocaleManager.cultureInfo = new System.Globalization.CultureInfo(ColossalFramework.Globalization.Locale.Get("MONEY_LOCALE"));
            // Milestones are not read from the game. Every thing that can be unlocked gets an empty one, which counts as reached.
            var unlock = Fake.Dormant<UnlockController>();
            foreach (var f in typeof(UnlockController).GetFields(All).Where(f => f.FieldType == typeof(MilestoneInfo[])))
                f.SetValue(unlock, Enumerable.Range(0, f.Name == "m_progressionMilestones" ? 13 : 64).Select(i => { var m = ScriptableObject.CreateInstance<ManualMilestone>(); m.name = "Milestone" + (i + 1); return (MilestoneInfo)m; }).ToArray());
            Singleton<UnlockManager>.instance.m_properties = unlock;
            var tools = new GameObject("Tool Controller"); tools.SetActive(false);
            var controller = tools.AddComponent<ToolController>();
            Fake.Field(typeof(ToolController), "m_tools").SetValue(controller, GameTypes().Where(t => !t.IsAbstract && typeof(ToolBase).IsAssignableFrom(t)).Select(t => (ToolBase)tools.AddComponent(t)).ToArray());
            Fake.Field(typeof(ToolsModifierControl), "m_ToolController").SetValue(null, controller);
            Singleton<ToolManager>.instance.m_properties = controller;
            foreach (var n in new[] { "m_serviceBudgetDay", "m_serviceBudgetNight" }) Fake.Field(typeof(EconomyManager), n).SetValue(Singleton<EconomyManager>.instance, Enumerable.Repeat(100, 42).ToArray());

            // The big panels around the city view. Other panels ask where they are, so there are hidden ones without content.
            foreach (var f in typeof(ToolsModifierControl).GetFields(All).Where(f => f.IsStatic && typeof(MonoBehaviour).IsAssignableFrom(f.FieldType) && f.Name != "m_CameraController" && f.Name != "m_ToolController"))
            {
                if ((UnityEngine.Object)f.GetValue(null) != null) continue;
                var go = new GameObject(f.FieldType.Name); go.SetActive(false);
                var panel = typeof(UIComponent).IsAssignableFrom(f.FieldType) ? null : go.AddComponent<UIPanel>();
                var control = go.AddComponent(f.FieldType.IsAbstract ? GameTypes().First(t => t.Name == "Game" + f.FieldType.Name) : f.FieldType);
                f.SetValue(null, control);
                if (control is UICustomControl) Fake.Field(typeof(UICustomControl), "m_Component").SetValue(control, panel);
            }
            if (Camera.main == null)
            {
                // a camera that draws nothing, for panels that follow a place in the city
                var eye = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                eye.cullingMask = 0; eye.clearFlags = CameraClearFlags.Nothing; eye.depth = -100f; eye.transform.position = new Vector3(0f, 500f, -500f); eye.transform.LookAt(Vector3.zero);
            }
        }

        /// The parts of a manager that loading a city would add.
        static void Complete(MonoBehaviour manager, Func<string, UIComponent> load)
        {
            if (manager == null) return;
            for (var t = manager.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(All | BindingFlags.DeclaredOnly))
                {
                    if (f.IsStatic || f.GetValue(manager) is object o && !(o is UnityEngine.Object u && u == null)) continue;
                    try
                    {
                        if (f.Name.EndsWith("Wrapper") && f.FieldType.GetConstructor(new[] { manager.GetType() }) is ConstructorInfo c) f.SetValue(manager, c.Invoke(new object[] { manager }));
                        else if (typeof(GuideTriggerBase).IsAssignableFrom(f.FieldType) && !f.FieldType.IsAbstract) f.SetValue(manager, Activator.CreateInstance(f.FieldType));   // hints of the advisor
                        else if (f.Name == "m_properties" && f.FieldType.Name.EndsWith("Controller") && typeof(MonoBehaviour).IsAssignableFrom(f.FieldType)) { var go = new GameObject("Stub " + f.FieldType.Name); go.SetActive(false); f.SetValue(manager, go.AddComponent(f.FieldType)); }
                        else if (f.Name == "m_properties" && f.FieldType.Name.EndsWith("Properties") && typeof(MonoBehaviour).IsAssignableFrom(f.FieldType))
                        {
                            load("game:properties/" + f.FieldType.Name);    // the settings as they are in the game, without pictures and assets
                            var settings = (Component)Resources.FindObjectsOfTypeAll(f.FieldType).FirstOrDefault();
                            f.SetValue(manager, settings);
                            if (settings is DistrictProperties) Fake.Field(typeof(DistrictProperties), "m_parkProperties").SetValue(settings, settings.GetComponent<DistrictParkProperties>());
                        }
                    }
                    catch (System.IO.FileNotFoundException) { var go = new GameObject("Stub " + f.FieldType.Name); go.SetActive(false); f.SetValue(manager, go.AddComponent(f.FieldType)); } catch (Exception e) { Fake.Log("not completed: " + manager.GetType().Name + "." + f.Name + " " + (e.InnerException ?? e).Message); }
                }
        }

        static Func<string, UIComponent> loadTemplate;
        static UIView view;

        /// The game's list of panels. Each is made the first time that something asks for it or opens it.
        public static UIDynamicPanels Library(UIView owner)
        {
            view = owner;
            var library = ScriptableObject.CreateInstance<UIDynamicPanels>();
            library.m_DynamicPanels = new UIDynamicPanels.DynamicPanelInfo[0];
            Fake.Field(typeof(UIDynamicPanels), "m_CachedPanels").SetValue(library, new Dictionary<string, UIDynamicPanels.DynamicPanelInfo>());
            Fake.Field(typeof(UIView), "m_PanelsLibrary").SetValue(view, library);
            foreach (var m in typeof(UIDynamicPanels).GetMethods(All | BindingFlags.DeclaredOnly).Where(m => !m.IsStatic && m.Name != "Hide" && !m.IsGenericMethodDefinition && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(string)))
                new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Samples).GetMethod("ReadPanel", All)));
            // The game moves these panels along with their place in the city. Here they stay where they are put.
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(WorldInfoPanel).GetMethod("UpdatePosition", All), new HarmonyLib.HarmonyMethod(typeof(Fake).GetMethod("Skip", All)));
            return library;
        }

        static void ReadPanel(object[] __args)
        {
            var name = (string)__args[0];
            var all = (Dictionary<string, UIDynamicPanels.DynamicPanelInfo>)Fake.Field(typeof(UIDynamicPanels), "m_CachedPanels").GetValue(UIView.library);
            bool known = name == null || all.ContainsKey(name);
            var ui = Panel(name);
            if (!known && ui != null) Extras.StartNow(ui);
        }

        /// One of the game's panels, hidden until it gets opened.
        public static UIComponent Panel(string name)
        {
            var all = (Dictionary<string, UIDynamicPanels.DynamicPanelInfo>)Fake.Field(typeof(UIDynamicPanels), "m_CachedPanels").GetValue(UIView.library);
            if (name == null) return null;
            if (all.TryGetValue(name, out var known)) return known?.instance;
            all[name] = null;
            try
            {
                var ui = loadTemplate("game:hidden/" + name);
                ui.name = "(Library) " + name;      // the name it has in the game
                Fake.Field(typeof(UIComponent), "m_IsVisible").SetValue(ui, false);
                foreach (var script in ui.GetComponentsInChildren<MonoBehaviour>(true))
                    foreach (var f in script.GetType().GetFields(All).Where(f => f.FieldType.IsArray && typeof(MilestoneInfo).IsAssignableFrom(f.FieldType.GetElementType()) && f.GetValue(script) != null))
                    {
                        var list = (MilestoneInfo[])f.GetValue(script);
                        for (int i = 0; i < list.Length; i++) if (list[i] == null) { list[i] = (MilestoneInfo)ScriptableObject.CreateInstance(f.FieldType == typeof(MilestoneInfo[]) ? typeof(ManualMilestone) : f.FieldType.GetElementType()); list[i].name = "Sample milestone " + i; }
                    }
                Extras.Before(ui);
                all[name] = Fake.Entry(name, ui, view, true);
                ui.gameObject.SetActive(true);
                if (Extras.Container != null) Extras.Container.AttachUIComponent(ui.gameObject);
                return ui;
            }
            catch (Exception e) { Fake.Log("no panel " + name + ": " + e); all.Remove(name); return null; }
        }

        /// Templates are read when a panel asks for one.
        public static void Templates(Func<string, UIComponent> load)
        {
            loadTemplate = load;
            foreach (var m in typeof(UITemplateManager).GetMethods(All | BindingFlags.DeclaredOnly).Where(m => m.IsStatic && !m.IsGenericMethodDefinition && (m.Name == "Get" || m.Name == "Peek" || m.Name == "GetAsGameObject") && m.GetParameters().Length == 1))
                new HarmonyLib.Harmony("CSLScenario").Patch(m, new HarmonyLib.HarmonyMethod(typeof(Samples).GetMethod("ReadTemplate", All, null, new[] { typeof(object[]) }, null)));
            new HarmonyLib.Harmony("CSLScenario").Patch(typeof(PedestrianZoneWorldInfoPanel).GetMethod("SpawnCategory", All), new HarmonyLib.HarmonyMethod(typeof(Samples).GetMethod("FillCategory", All)));
        }

        static void ReadTemplate(object[] __args) { ReadTemplate((string)__args[0]); }


        /// The pedestrian area panel lists buildings to unlock, the exported panel only has their number.
        static void FillCategory(object[] __args)
        {
            ReadTemplate("AirportPolicyTemplate"); ReadTemplate("PedZoneTitleTemplate"); ReadTemplate("PedZoneUnlockableTemplate");
            var names = new Queue<string>(new[] { "Small Cargo Service Point", "Large Cargo Service Point", "Large Garbage Service Point", "Small Pedestrian Area Service Point", "Large Pedestrian Area Service Point", "Regular Plaza", "Flower Plaza 01", "Large Fountain Plaza", "Financial Plaza 01", "Financial Plaza 02", "Food Truck Plaza 01", "Ice Cream Stand Plaza 01", "Future Plaza", "Shopping Plaza" });
            var category = __args.OfType<PedZoneUnlockableCategory>().First();
            int first = new[] { "PEDUNLOCK_SERVICEPOINTS", "PEDUNLOCK_DECORATION", "PEDUNLOCK_ZONES", "PEDUNLOCK_VISITORS" }.TakeWhile(x => x != category.m_titleLocaleID).Sum(x => x == "PEDUNLOCK_SERVICEPOINTS" ? 5 : 3);
            var list = names.Skip(first).ToArray();
            for (int i = 0; i < category.m_unlockables.Length; i++)
            {
                if (category.m_unlockables[i].m_building != null) continue;
                var info = Info<BuildingInfo>(list[i % list.Length], ItemClass.Service.Beautification);
                var m = ScriptableObject.CreateInstance<StatisticMilestone>(); m.name = info.name; m.m_value = Milestone(); m.m_targetLatestInt = 60 + i * 5;
                info.m_UnlockMilestone = m; category.m_unlockables[i].m_building = info;
            }
        }

        /// A kind of number that the game has a text for.
        static StatisticType Milestone()
        {
            foreach (StatisticType t in Enum.GetValues(typeof(StatisticType))) if (t >= 0 && ColossalFramework.Globalization.Locale.Exists("MILESTONE_STAT_LONGDESC", t.ToString())) return t;
            return StatisticType.CitizenHappiness;
        }

        static void ReadTemplate(string name)
        {
            var all = (Dictionary<string, UIComponent>)Fake.Field(typeof(UITemplateManager), "m_Templates").GetValue(Singleton<UITemplateManager>.instance);
            if (name == null || all.TryGetValue(name, out var c) && c != null) return;
            try { all[name] = loadTemplate("game:templates/" + name); Extras.Pickers(all[name]); all[name].transform.SetParent(Singleton<UITemplateManager>.instance.transform, false); } catch (Exception e) { Fake.Log("no template " + name + ": " + e.Message); }
        }

        static Mesh body;

        /// A plain box as the vehicle's model. Mods that draw a preview of a vehicle need a model, and an error while the mouse enters a row stops its clicks too.
        static void Body(VehicleInfo info)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.SetActive(false);
            if (body == null)
            {
                body = UnityEngine.Object.Instantiate(box.GetComponent<MeshFilter>().sharedMesh); body.name = "Sample vehicle";
                body.vertices = body.vertices.Select(v => new Vector3(v.x * 2.5f, (v.y + 0.5f) * 3f, v.z * 10f)).ToArray(); body.RecalculateBounds();
            }
            if (info.m_mesh == null) info.m_mesh = body;
            if (info.m_material == null) info.m_material = new Material(Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Sprites/Default")) { color = new Color(0.45f, 0.55f, 0.65f) };      // the material of the box itself has no shader in the viewer
            UnityEngine.Object.Destroy(box);
            if (info.m_generatedInfo.m_tyres == null || info.m_generatedInfo.m_tyres.Length == 0) info.m_generatedInfo.m_tyres = new[] { new Vector4(-1f, 0.5f, 3f, 0.5f), new Vector4(1f, 0.5f, 3f, 0.5f), new Vector4(-1f, 0.5f, -3f, 0.5f), new Vector4(1f, 0.5f, -3f, 0.5f) };
        }

        /// The sun and the moon, which previews of models borrow as their light.
        static void Daylight()
        {
            if (DayNightProperties.instance != null) return;
            var sky = Fake.Dormant<DayNightProperties>();
            foreach (var name in new[] { "Sun", "Moon" })
            {
                var light = new GameObject(name).AddComponent<Light>(); light.type = LightType.Directional; light.transform.eulerAngles = new Vector3(50f, 180f, 70f); light.enabled = name == "Sun";
                Fake.Field(typeof(DayNightProperties), "m_" + name + "Light").SetValue(sky, light.transform); Fake.Field(typeof(DayNightProperties), "m_" + name + "LightSource").SetValue(sky, light);
                if (name == "Sun") Singleton<RenderManager>.instance.MainLight = light;
            }
            Fake.Field(typeof(DayNightProperties), "sInstance").SetValue(null, sky);
        }

        static bool IsSingleton(Type t)
        {
            for (t = t.BaseType; t != null; t = t.BaseType) if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Singleton<>)) return true;
            return false;
        }

        public static Type[] GameTypes()
        {
            try { return typeof(WorldInfoPanel).Assembly.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); }
        }

        /// Adds a fake asset to the game's list of assets and returns its number there.
        public static ushort AddPrefab<T>(T info) where T : PrefabInfo
        {
            var prefabs = (FastList<PrefabCollection<T>.PrefabData>)Fake.Field(typeof(PrefabCollection<T>), "m_simulationPrefabs").GetValue(null);
            if (prefabs.m_size == 0) prefabs.Add(default(PrefabCollection<T>.PrefabData));
            object data = default(PrefabCollection<T>.PrefabData);
            Fake.Field(data.GetType(), "m_prefab").SetValue(data, info);
            Fake.Field(data.GetType(), "m_name").SetValue(data, info.name);
            Plain(info);
            if (info is VehicleInfo vehicle) Body(vehicle);
            prefabs.Add((PrefabCollection<T>.PrefabData)data);
            info.m_prefabDataIndex = prefabs.m_size - 1; info.m_prefabInitialized = true;
            if (info is EventInfo) ((FastList<PrefabCollection<T>.PrefabData>)Fake.Field(typeof(PrefabCollection<T>), "m_scenePrefabs").GetValue(null)).Add((PrefabCollection<T>.PrefabData)data);
            // FindLoaded(name) looks the prefab up by name
            try { var dictField = Fake.Field(typeof(PrefabCollection<T>), "m_prefabDict"); var dict = dictField.GetValue(null) as Dictionary<string, PrefabCollection<T>.PrefabData>; if (dict == null) { dict = new Dictionary<string, PrefabCollection<T>.PrefabData>(); dictField.SetValue(null, dict); } dict[info.name] = (PrefabCollection<T>.PrefabData)data; } catch (Exception) { }
            return (ushort)info.m_prefabDataIndex;
        }

        /// What an asset always has in the game: lists, also when they are empty, and its measurements.
        static void Plain(PrefabInfo info)
        {
            foreach (var f in info.GetType().GetFields(All).Where(f => !f.IsStatic && f.GetValue(info) is var v && (v == null || v is UnityEngine.Object u && u == null)))
                if (f.FieldType.IsArray) f.SetValue(info, Array.CreateInstance(f.FieldType.GetElementType(), 0));
                else if (f.Name == "m_generatedInfo") f.SetValue(info, ScriptableObject.CreateInstance(f.FieldType));
        }

        public static T Info<T>(string name, ItemClass.Service service) where T : PrefabInfo
        {
            var info = Fake.Dormant<T>();
            info.gameObject.name = name;
            var c = ScriptableObject.CreateInstance<ItemClass>(); c.m_service = service; c.name = name;
            var f = typeof(T).GetField("m_class", All); if (f != null) f.SetValue(info, c);
            return info;
        }

        public static void Name(InstanceID id, string name)
        {
            var names = Fake.Field(typeof(InstanceManager), "m_names");
            var manager = Singleton<InstanceManager>.instance;
            if (names.GetValue(manager) == null) names.SetValue(manager, Activator.CreateInstance(names.FieldType));
            ((IDictionary)names.GetValue(manager))[id] = name;
        }

        /// Runs one part of the city. A part that fails is logged, the rest still gets made.
        static void Try(string what, Action make)
        {
            try { make(); } catch (Exception e) { Fake.Log("no sample " + what + ": " + (e.InnerException ?? e)); }
        }

        public static void Building<T>(ushort id, string name, ItemClass.Service service, Action<T> setup = null, string asset = null) where T : BuildingAI
        {
            Try(name, () =>
            {
                ref Building b = ref Fake.AddBuilding<T>(id, asset ?? name, service, out var ai);
                Name(new InstanceID { Building = id }, name);
                ai.m_info.m_prefabDataIndex = b.m_infoIndex;
                Plain(ai.m_info);
                b.m_position = new Vector3(id * 100f, 0f, 0f);
                if (ai.m_info.m_UnlockMilestone == null) { ai.m_info.m_UnlockMilestone = ScriptableObject.CreateInstance<ManualMilestone>(); ai.m_info.m_UnlockMilestone.name = name; }
                var upgrade = ai.GetType().GetField("m_upgradeTarget", All); if (upgrade != null && upgrade.GetValue(ai) == null) upgrade.SetValue(ai, ai.m_info);
                b.m_education3 = 100;
                if (ai is PlayerBuildingAI) foreach (var f in ai.GetType().GetFields(All).Where(f => f.Name == "m_maintenanceCost" && (int)f.GetValue(ai) == 100)) f.SetValue(ai, 1200);
                b.m_finalImport = 190; b.m_finalExport = 60;
                setup?.Invoke(ai);
            });
        }

        public static ushort Human<T>(string name, ItemClass.Service service) where T : CitizenAI
        {
            var info = Info<CitizenInfo>(name, service);
            var ai = info.gameObject.AddComponent<T>(); ai.m_info = info; info.m_citizenAI = ai;
            return AddPrefab(info);
        }

        public static void Walker(ushort id, ushort info, uint citizen)
        {
            ref CitizenInstance w = ref Singleton<CitizenManager>.instance.m_instances.m_buffer[id];
            w.m_flags = CitizenInstance.Flags.Created | CitizenInstance.Flags.Character;
            w.m_infoIndex = info; w.m_citizen = citizen; w.m_targetBuilding = Monument; w.m_sourceBuilding = Service;
        }

        public static void Vehicle<T>(ushort id, string name, ItemClass.Service service, uint owner = 0) where T : VehicleAI
        {
            Try(name, () =>
            {
                var info = Info<VehicleInfo>(name, service);
                var ai = info.gameObject.AddComponent<T>(); ai.m_info = info; info.m_vehicleAI = ai;
                ref Vehicle v = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id];
                v.m_infoIndex = AddPrefab(info);
                v.m_flags = global::Vehicle.Flags.Created | global::Vehicle.Flags.Spawned;
                v.m_sourceBuilding = Service; v.m_targetBuilding = Monument;
                if (owner != 0)
                {
                    // the driver is found through the list of people in the car
                    ref CitizenUnit unit = ref Singleton<CitizenManager>.instance.m_units.m_buffer[id];
                    unit.m_flags = CitizenUnit.Flags.Created | CitizenUnit.Flags.Vehicle; unit.m_citizen0 = owner; unit.m_vehicle = id; v.m_citizenUnits = id;
                    Singleton<CitizenManager>.instance.m_citizens.m_buffer[owner].m_vehicle = id; v.m_transferSize = (ushort)owner; v.m_targetBuilding = Office; v.m_sourceBuilding = House;
                }
                if ((v.m_flags & global::Vehicle.Flags.Created) == 0) Name(new InstanceID { Vehicle = id }, name);
            });
        }

        static void Investment<T>(byte id, string name) where T : InvestmentAI
        {
            Try(name, () =>
            {
                var info = Info<InvestmentInfo>(name, ItemClass.Service.Monument);
                var ai = info.gameObject.AddComponent<T>(); info.m_investmentAI = ai; info.m_name = name;
                var f = ai.GetType().GetField("m_info", All); if (f != null) f.SetValue(ai, info);
                ref global::Investment i = ref Singleton<EconomyManager>.instance.m_investments.m_buffer[id];
                i.m_infoIndex = AddPrefab(info); i.m_baseValue = 100f; i.m_playerOwnedShareCount = 5; i.m_playerSpentMoney = 40000;
                i.m_flags = (global::Investment.Flags)1;
                i.m_values = new global::Investment.Queue<float>(20);
                for (int n = 0; n < 20; n++) i.m_values.Add(100f + 10f * Mathf.Sin(n));
            });
        }

        static void Event<T>(string name, ushort building, EventManager.EventType type) where T : EventAI
        {
            Try(name, () =>
            {
                var info = Info<EventInfo>(name, ItemClass.Service.Monument);
                var ai = info.gameObject.AddComponent<T>(); ai.m_info = info; info.m_eventAI = ai; info.m_type = type;
                ai.m_eventDuration = 48f; ai.m_securityBudget = 50000;
                foreach (var f in ai.GetType().GetFields(All).Where(f => f.FieldType.IsArray && f.GetValue(ai) == null)) f.SetValue(ai, Array.CreateInstance(f.FieldType.GetElementType(), 0));
                var events = Singleton<EventManager>.instance.m_events;
                var e = default(EventData);
                e.m_flags = EventData.Flags.Created | EventData.Flags.Preparing; e.m_infoIndex = AddPrefab(info); e.m_building = building; e.m_ticketPrice = 1000; e.m_securityBudget = 20000; e.m_createdFrame = 200000; e.m_startFrame = 400000; e.m_expireFrame = 500000; e.m_color = new Color32(60, 120, 220, 255);
                Singleton<BuildingManager>.instance.m_buildings.m_buffer[building].m_eventIndex = (ushort)events.m_size;
                events.Add(e);
            });
        }

        static ref Building At(ushort id) { return ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id]; }

        /// The first name in the game's texts that has this kind of text. Teams and opponents are looked up by it.
        static string Names(string text, string other, string part = "")
        {
            var locale = Fake.Field(typeof(ColossalFramework.Globalization.LocaleManager), "m_Locale").GetValue(ColossalFramework.Globalization.LocaleManager.instance);
            var all = (IDictionary)Fake.Field(typeof(ColossalFramework.Globalization.Locale), "m_LocalizedStrings").GetValue(locale);
            foreach (ColossalFramework.Globalization.Locale.Key k in all.Keys) if (k.m_Identifier == text && !string.IsNullOrEmpty(k.m_Key) && k.m_Key.Contains(part)) return k.m_Key;
            return other;
        }

        /// Earlier matches, concerts and launches of a building, some won and some lost.
        static void PastEvents(ushort building)
        {
            var events = Singleton<EventManager>.instance.m_events;
            var first = events.m_buffer[At(building).m_eventIndex].Info;
            if (At(building).Info.m_buildingAI is PlayerBuildingAI ai) { ai.m_supportEvents = first.m_type; ai.m_supportGroups = (EventManager.EventGroup)(-1); first.m_group = (EventManager.EventGroup)(-1); }
            for (int i = 0; i < 6; i++)
            {
                ushort last = At(building).m_eventIndex;
                while (events.m_buffer[last].m_nextBuildingEvent != 0) last = events.m_buffer[last].m_nextBuildingEvent;
                var e = events.m_buffer[last];
                e.m_flags = EventData.Flags.Created | EventData.Flags.Completed | EventData.Flags.Expired | (i == 1 || i == 4 ? EventData.Flags.Failure : EventData.Flags.Success);
                e.m_nextBuildingEvent = 0; e.m_startFrame -= 30000; e.m_createdFrame -= 30000; e.m_expireFrame -= 30000;
                e.m_ticketMoney = (ulong)(1850000 + i * 130000); e.m_rewardMoney = (e.m_flags & EventData.Flags.Success) != 0 ? 1000000ul : 0ul; e.m_totalTicket = e.m_ticketMoney; e.m_totalReward = e.m_rewardMoney; e.m_customSeed = (ulong)(i * 7919 + 3);
                e.m_successCount = 4; e.m_failureCount = 2;
                events.m_buffer[last].m_nextBuildingEvent = (ushort)events.m_size;
                events.Add(e);
            }
        }

        public static void Area(byte id, string name, DistrictPark.ParkType type)
        {
            Try(name, () =>
            {
                ref DistrictPark p = ref Singleton<DistrictManager>.instance.m_parks.m_buffer[id];
                p.m_flags = DistrictPark.Flags.Created | DistrictPark.Flags.CustomName;
                p.m_parkType = type; p.m_parkLevel = DistrictPark.ParkLevel.Level3; p.m_mainGate = Gate; p.m_randomGate = Gate; FillArea(id, ref p);
                Name(new InstanceID { Park = id }, name);
            });
        }

        /// People, homes, jobs, tourists and land value of a district (number 0 is the whole city).
        static void FillDistrict(ref District d, uint people)
        {
            d.m_populationData.m_finalCount = people; d.m_finalHappiness = 80; d.m_groundData.m_finalLandvalue = 64;
            d.m_childData.m_finalCount = people * 14 / 100; d.m_teenData.m_finalCount = people * 15 / 100; d.m_youngData.m_finalCount = people * 22 / 100; d.m_adultData.m_finalCount = people * 34 / 100; d.m_seniorData.m_finalCount = people * 15 / 100;
            d.m_tourist1Data.m_averageVisits = people / 30; d.m_tourist2Data.m_averageVisits = people / 50; d.m_tourist3Data.m_averageVisits = people / 90;
            d.m_finalCrimeRate = 12; d.m_groundData.m_finalPollution = 9; d.m_lastAverageLifespan = 78;
            ref DistrictProductionData p = ref d.m_productionData;
            // electricity and heating are counted in kW, water, sewage and garbage in units a week, all a bit more than the city uses
            p.m_finalElectricityCapacity = people * 4; p.m_finalHeatingCapacity = people * 3; p.m_finalWaterCapacity = people * 20; p.m_finalSewageCapacity = people * 18; p.m_finalIncinerationCapacity = people * 5;
            p.m_finalRenewableElectricity = people; p.m_finalPollutingElectricity = people * 3; p.m_finalGarbageAmount = people * 40; p.m_finalGarbageCapacity = people * 110;
            p.m_finalHealCapacity = people / 20; p.m_finalHospitalCount = people / 9000; p.m_finalHealthCareProductivity = 80; p.m_finalCremateCapacity = people / 400; p.m_finalDeadAmount = people / 30; p.m_finalDeadCapacity = people / 9; p.m_finalDeathCareProductivity = 75; p.m_finalCemeteryCount = people / 12000;
            p.m_finalEducation1Capacity = people / 7; p.m_finalEducation2Capacity = people / 6; p.m_finalEducation3Capacity = people / 9; p.m_finalLibraryCapacity = people / 20;
            p.m_finalCriminalAmount = people / 600; p.m_finalCriminalCapacity = people / 200; p.m_finalTaxiCapacity = 40; p.m_finalSnowAmount = people / 5; p.m_finalSnowCapacity = people; p.m_finalSnowCover = 30;
            p.m_finalWaterStorageAmount = people * 12; p.m_finalWaterStorageCapacity = people * 30; p.m_finalShelterCitizenNumber = people / 50; p.m_finalShelterCitizenCapacity = people / 5;
            d.m_childHealthData.m_finalCount = d.m_childData.m_finalCount * 88; d.m_seniorHealthData.m_finalCount = d.m_seniorData.m_finalCount * 74; d.m_childSickData.m_finalCount = d.m_childData.m_finalCount / 60; d.m_seniorSickData.m_finalCount = d.m_seniorData.m_finalCount / 30;
            d.m_deadSeniorsData.m_finalCount = people / 900; d.m_ageAtDeathData.m_finalCount = people / 900 * 78; d.m_birthData.m_finalCount = people / 180; d.m_deathData.m_finalCount = people / 260;
            d.m_elementaryEligibleData.m_finalCount = people * 11 / 100; d.m_highschoolEligibleData.m_finalCount = people * 13 / 100; d.m_universityEligibleData.m_finalCount = people * 12 / 100;
            d.m_education1Data.m_finalCount = people * 70 / 100; d.m_education2Data.m_finalCount = people * 52 / 100; d.m_education3Data.m_finalCount = people * 24 / 100;
            d.m_student1Data.m_finalCount = people * 9 / 100; d.m_student2Data.m_finalCount = people * 10 / 100; d.m_student3Data.m_finalCount = people * 7 / 100; d.m_libraryVisitorData.m_finalCount = people / 35;
            Schooling(ref d.m_educated0Data, people * 18 / 100, 9); Schooling(ref d.m_educated1Data, people * 28 / 100, 7); Schooling(ref d.m_educated2Data, people * 32 / 100, 5); Schooling(ref d.m_educated3Data, people * 22 / 100, 4);
            d.m_tourist1Data.m_finalCount = people / 40; d.m_tourist2Data.m_finalCount = people / 60; d.m_tourist3Data.m_finalCount = people / 130;
            Use(ref d.m_residentialConsumption, people, 320); Use(ref d.m_commercialConsumption, people / 3, 90); Use(ref d.m_industrialConsumption, people / 2, 70); Use(ref d.m_officeConsumption, people / 4, 60); Use(ref d.m_playerConsumption, people / 5, 40);
            object box = d;
            foreach (var f in typeof(District).GetFields(All).Where(f => f.FieldType == typeof(DistrictResourceData)))
            {
                var trade = f.GetValue(box); uint n = people / (f.Name == "m_importData" ? 60u : 90u); int k = 0;
                foreach (var g in trade.GetType().GetFields(All).Where(g => g.FieldType == typeof(uint) && !g.Name.Contains("temp"))) g.SetValue(trade, n * (uint)(5 + k++ * 3 % 11) / 5);
                f.SetValue(box, trade);
            }
            d = (District)box;
            Zone(ref d.m_residentialData, people * 45 / 100, 3, 320); Zone(ref d.m_commercialData, people * 12 / 100, 2, 90); Zone(ref d.m_industrialData, people * 16 / 100, 1, 70); Zone(ref d.m_officeData, people * 18 / 100, 2, 60); Zone(ref d.m_playerData, people * 6 / 100, 1, 40);
        }

        static void Schooling(ref DistrictEducationData e, uint people, uint unemployed) { e.m_finalCount = people; e.m_finalEligibleWorkers = people * 60 / 100; e.m_finalUnemployed = e.m_finalEligibleWorkers * unemployed / 100; }

        static void Use(ref DistrictConsumptionData c, uint n, ushort buildings)
        {
            c.m_finalElectricityConsumption = n * 3 / 2; c.m_finalHeatingConsumption = n; c.m_finalWaterConsumption = n * 7; c.m_finalSewageAccumulation = n * 7; c.m_finalGarbageAccumulation = n; c.m_finalIncomeAccumulation = n * 12; c.m_finalDeadCount = n / 2000; c.m_finalSickCount = n / 70;
            c.m_finalBuildingCount = buildings; c.m_finalGarbagePiles = 8; c.m_finalWaterPollution = 4; c.m_finalImportAmount = n / 4; c.m_finalExportAmount = n / 6;
        }

        static void Zone(ref DistrictPrivateData z, uint places, byte level, uint buildings)
        {
            z.m_finalHomeOrWorkCount = places; z.m_finalAliveCount = places * 93 / 100; z.m_finalEmptyCount = places - z.m_finalAliveCount; z.m_finalBuildingCount = (ushort)buildings; z.m_finalBuildingArea = buildings * 16; z.m_finalLevel = level; z.m_finalHappiness = 80; z.m_finalHealth = 85;
            z.m_finalLevel1 = 30; z.m_finalLevel2 = 40; z.m_finalLevel3 = 30;
        }

        static uint seed = 7;
        static uint Number(uint low, uint high) { seed = seed * 1103515245 + 12345; return low + (seed >> 8) % (high - low); }

        /// Ordinary numbers for everything that the panel of an area shows.
        static void FillArea(byte id, ref DistrictPark p)
        {
            seed = id;
            p.m_finalWorkerCount = 480; p.m_totalProductionAmount = 5000000; p.m_totalAlpha = 75000;
            p.m_totalVisitorCount = 6200; p.m_lastVisitorCount = 5800; p.m_finalResidentCount = 410; p.m_finalTouristCount = 235; p.m_finalVisitorCapacity = 900; p.m_finalMainCapacity = 400; p.m_finalGateCount = 2;
            p.m_finalEntertainmentAccumulation = 1450; p.m_finalAttractivenessAccumulation = p.m_tempAttractivenessAccumulation = 820; p.m_ticketPrice = 1000; p.m_finalTicketIncome = 645000; p.m_condition = 45000; p.m_dayNightCount = 100;
            // airport
            p.m_hasTerminal = p.m_hasAircraftStand = p.m_hasRunway = true; p.m_totalIncomingPassengerCount = 2240; p.m_totalOutgoingPassengerCount = 1980; p.m_finalWeeklyPassengerCapacity = 900; p.m_finalIncomingPassengers = 340; DistrictPark.m_airlineName = "Sunset Air";
            if (p.m_parkType == DistrictPark.ParkType.Airport) p.m_finalTouristCount = 640;
            // industry: every material has stock, production, use and trade
            object box = p;
            foreach (var f in typeof(DistrictPark).GetFields(All).Where(f => f.FieldType == typeof(DistrictAreaResourceData)))
            {
                var d = new DistrictAreaResourceData();
                d.m_finalProduction = Number(200, 900) * 100; d.m_finalConsumption = Number(100, 700) * 100; d.m_finalBufferCapacity = 400000; d.m_finalBufferAmount = Number(60000, 390000); d.m_finalImport = Number(0, 90) * 100; d.m_finalExport = Number(50, 400) * 100; d.m_finalIncomingTransfer = 8000;
                f.SetValue(box, d);
            }
            // pedestrian zone: people, homes and traffic
            foreach (var f in typeof(DistrictPark).GetFields(All).Where(f => f.FieldType == typeof(DistrictParkPrivateData)))
            {
                var d = new DistrictParkPrivateData();
                d.m_finalChildCount = Number(40, 120); d.m_finalTeenCount = Number(40, 120); d.m_finalYoungCount = Number(80, 200); d.m_finalAdultCount = Number(200, 500); d.m_finalSeniorCount = Number(50, 150); d.m_finalWorkCount = Number(200, 600); d.m_finalAliveWorkCount = d.m_finalWorkCount * 9 / 10; d.m_zonedSquares = Number(60, 300);
                f.SetValue(box, d);
            }
            p = (DistrictPark)box;
            p.m_finalHappinessAccumulation = 7800; p.m_finalMaxHappinessAccumulation = 10000; p.m_finalGoodsSold = 12500; p.m_cargoServicePointExist = p.m_garbageServicePointExist = true;
            for (int i = 0; p.m_finalIncome != null && i < p.m_finalIncome.Length; i++) p.m_finalIncome[i] = Number(20000, 90000);
            for (int i = 0; p.m_finalOutcome != null && i < p.m_finalOutcome.Length; i++) p.m_finalOutcome[i] = Number(10000, 60000);
            if (p.IsCampus) FillCampus(id, ref p);
        }

        static void FillCampus(byte id, ref DistrictPark p)
        {
            p.m_studentCount = 1240; p.m_studentCapacity = 1500; p.m_campusBuildingAttractiveness = 260; p.m_campusBuildingCount = 14; p.m_academicStaffCount = 12; p.m_coachCount = 4; p.m_cheerleadingBudget = 2000; p.m_winProbability = 62;
            p.m_varsityColor = new Color32(40, 110, 200, 255); p.m_varsityIdentityIndex = 2; p.m_lifetimeTrophies = 3; p.m_staticVarsityAttractivenessModifier = 40; p.m_dynamicVarsityAttractivenessModifier = 25; p.m_isMainCampus = true;
            p.m_academicWorksData = new AcademicWorksData { m_worksType1 = 5, m_worksType2 = 3, m_worksType3 = 2, m_worksCount = 10 };
            Building<MainCampusBuildingAI>(30, "Administration Building", ItemClass.Service.PlayerEducation, null, "University Administration 01");
            p.m_mainGate = 30; p.m_awayMatchesDone = new bool[5];
            Report(ref p.m_currentYearReportData, 3); Report(ref p.m_lastYearReportData, 2); Report(ref p.m_secondLastYearReportData, 1);
            p.m_ledger = new DistrictYearReportLedger();
            {
                var f = Fake.Field(typeof(DistrictYearReportLedger), "m_reports"); var list = (DistrictYearReportData[])f.GetValue(p.m_ledger);
                for (int i = 0; list != null && i < list.Length; i++) Report(ref list[i], Math.Max(1, 4 - i));
            }
            Event<AcademicYearAI>("Academic year", 30, EventManager.EventType.AcademicYear);
            Singleton<EventManager>.instance.m_events.m_buffer[Singleton<BuildingManager>.instance.m_buildings.m_buffer[30].m_eventIndex].m_startFrame = 200000;
            p.m_arenas = new Dictionary<DistrictPark.SportIndex, FastList<ushort>>(); p.m_activeArenas = new Dictionary<DistrictPark.SportIndex, FastList<ushort>>();
            var sports = new[] { DistrictPark.Sports.Baseball, DistrictPark.Sports.Basketball, DistrictPark.Sports.Football, DistrictPark.Sports.Swimming, DistrictPark.Sports.TrackAndField };
            var index = new[] { DistrictPark.SportIndex.Baseball, DistrictPark.SportIndex.Basketball, DistrictPark.SportIndex.Football, DistrictPark.SportIndex.Swimming, DistrictPark.SportIndex.TrackAndField };
            for (int i = 0; i < 5; i++)
            {
                var arena = (ushort)(31 + i); var sport = sports[i];
                Building<VarsitySportsArenaAI>(arena, "Varsity " + sport + " Arena", ItemClass.Service.VarsitySports, ai => ai.m_sports = sport);
                Event<VarsitySportsMatchAI>("Varsity match " + sport, arena, EventManager.EventType.VarsitySportsMatch);
                foreach (var d in new[] { p.m_arenas, p.m_activeArenas }) { var list = new FastList<ushort>(); list.Add(arena); d[index[i]] = list; }
                p.m_sports |= sport;
            }
        }

        static void Report(ref DistrictYearReportData r, int year)
        {
            r.m_reputationLevel = (byte)year; r.m_studentCount = 900 + year * 110; r.m_campusAttractiveness = 180 + year * 30; r.m_totalWorks = year * 3; r.m_totalPrizeMoney = (ulong)(year * 400000); r.m_togaPartyCount = 1;
            r.m_academicWorksData = new AcademicWorksData { m_worksType1 = year, m_worksType2 = 1, m_worksType3 = 1, m_worksCount = year + 2 };
            object box = r;
            foreach (var f in typeof(DistrictYearReportData).GetFields(All).Where(f => f.FieldType.IsArray))
            {
                // one number per sport
                var list = Array.CreateInstance(f.FieldType.GetElementType(), 6);
                for (int i = 0; i < 6; i++)
                    if (list is ulong[] money) money[i] = Number(1000, 9000) * 100;
                    else if (list is byte[] matches) matches[i] = (byte)(f.Name == "m_matchesCancelled" ? 0 : Number(1, 8));
                    else if (list is bool[] trophies) trophies[i] = i == year;
                f.SetValue(box, list);
            }
            r = (DistrictYearReportData)box;
        }

        /// The sample line: six stops in a circle, with waiting people, and the given vehicles.
        public static void TransportLine(ushort info, ushort firstVehicle)
        {
            var net = Singleton<NetManager>.instance; const int count = 6;
            for (int i = 0; i < count; i++)
            {
                ushort node = (ushort)(Stop + i), next = (ushort)(Stop + (i + 1) % count), previous = (ushort)(Stop + (i + count - 1) % count);
                var angle = i * Mathf.PI * 2f / count;
                ref NetNode n = ref net.m_nodes.m_buffer[node];
                n.m_flags = NetNode.Flags.Created; n.m_infoIndex = net.m_segments.m_buffer[Road].m_infoIndex; n.m_transportLine = Line; n.m_segment0 = node; n.m_segment1 = previous; n.m_position = new Vector3(Mathf.Cos(angle) * 900f, 0f, Mathf.Sin(angle) * 900f);
                ref NetSegment s = ref net.m_segments.m_buffer[node];
                s.m_flags = NetSegment.Flags.Created; s.m_infoIndex = n.m_infoIndex; s.m_startNode = node; s.m_endNode = next; s.m_averageLength = 900f;
                Name(new InstanceID { NetNode = node }, new[] { "Harbor", "City Hall", "Sunset Park", "University", "Old Town", "Airport" }[i]);
            }
            ref TransportLine line = ref Singleton<TransportManager>.instance.m_lines.m_buffer[Line];
            line.m_flags = global::TransportLine.Flags.Created | global::TransportLine.Flags.Complete | global::TransportLine.Flags.CustomName | global::TransportLine.Flags.CustomColor;
            line.m_infoIndex = info; line.m_vehicles = firstVehicle; line.m_stops = Stop; line.m_lineNumber = 1; line.m_budget = 100; line.m_ticketPrice = 200; line.m_color = new Color32(60, 120, 220, 255); line.m_totalLength = 5400f; line.m_averageInterval = 20;
            line.m_passengers.m_residentPassengers.m_finalCount = line.m_passengers.m_residentPassengers.m_averageCount = 1480; line.m_passengers.m_touristPassengers.m_finalCount = line.m_passengers.m_touristPassengers.m_averageCount = 260;
            line.m_passengers.m_childPassengers.m_averageCount = 140; line.m_passengers.m_teenPassengers.m_averageCount = 210; line.m_passengers.m_youngPassengers.m_averageCount = 380; line.m_passengers.m_adultPassengers.m_averageCount = 560; line.m_passengers.m_seniorPassengers.m_averageCount = 190; line.m_passengers.m_carOwningPassengers.m_averageCount = 150;
        }

        /// The city counts as loaded from here on, many panels wait for that.
        public static void Loaded() { Singleton<LoadingManager>.instance.m_loadingComplete = true; foreach (var a in Resources.FindObjectsOfTypeAll<LoadingAnimation>()) a.enabled = false; }

        /// Everything in the list above. Values are ordinary ones, change them afterwards where a panel needs something else.
        public static void Everything()
        {
            Building<ResidentialBuildingAI>(House, "Sunset Apartments", ItemClass.Service.Residential);
            Building<HospitalAI>(Service, "Harbor Clinic", ItemClass.Service.HealthCare, ai => { ai.m_workPlaceCount0 = 10; ai.m_workPlaceCount1 = 20; ai.m_workPlaceCount2 = 10; ai.m_workPlaceCount3 = 5; ai.m_ambulanceCount = 8; ai.m_patientCapacity = 100; ai.m_maintenanceCost = 1200; }, "Medical Clinic");
            Building<WarehouseAI>(Warehouse, "Harbor Warehouse", ItemClass.Service.PlayerIndustry, ai => { ai.m_storageType = TransferManager.TransferReason.None; ai.m_storageCapacity = 400000; ai.m_truckCount = 12; ai.m_maintenanceCost = 1200; ai.m_workPlaceCount0 = 10; }, "Medium Warehouse 01");
            Building<UniqueFactoryAI>(Factory, "Toy Factory", ItemClass.Service.PlayerIndustry, ai => { ai.m_maintenanceCost = 1200; ai.m_workPlaceCount0 = 40; ai.m_outputVehicleCount = 10; ai.m_outputRate = 1000; ai.m_outputResource = TransferManager.TransferReason.LuxuryProducts; ai.m_inputResource1 = TransferManager.TransferReason.Plastics; ai.m_inputResource2 = TransferManager.TransferReason.Paper; ai.m_inputRate1 = 500; ai.m_inputRate2 = 500; }, "Toy Factory 01");
            Building<ShelterAI>(Shelter, "City Shelter", ItemClass.Service.Disaster, ai => { ai.m_capacity = 1000; ai.m_evacuationBusCount = 10; ai.m_goodsStockpileAmount = ai.m_waterStockpileAmount = ai.m_electricityStockpileAmount = 10000; ref Building b = ref At(Shelter); b.m_customBuffer1 = 8200; b.m_waterBuffer = 7400; b.m_electricityBuffer = 9100; b.m_finalExport = 100; b.m_flags |= global::Building.Flags.Downgrading; /* nobody was called in yet */ }, "Large Emergency Shelter");
            Building<MonumentAI>(Monument, "City Museum", ItemClass.Service.Monument, null, "Modern Art Museum");
            Building<MonumentAI>(Stadium, "Stadium", ItemClass.Service.Monument, null, "Football Stadium");
            Building<HotelAI>(Hotel, "Grand Hotel", ItemClass.Service.Hotel, ai => { ai.m_rooms = 120; ai.m_minRoomCost = 50; ai.m_maxRoomCost = 400; ai.m_sightseeingAttractiveness = 18; ai.m_shoppingAttractiveness = 21; ai.m_businessAttractiveness = 12; ai.m_natureAttractiveness = 7; ref Building b = ref At(Hotel); b.m_roomMax = 120; b.m_roomUsed = 86; b.m_roomCost = b.m_roomCostTarget = 180; b.m_customBuffer1 = 78; }, "Luxury Hotel");
            Building<StockExchangeAI>(StockExchange, "Stock Exchange", ItemClass.Service.Monument, ai => { ai.m_level = StockExchangeAI.Level.Level2; ai.m_taxBonus = 10; ai.m_earnForUpgrade = 25000000; ai.m_upgradePrice = 6000000; Fake.Field(typeof(StockExchangeAI), "m_buildingID").SetValue(null, StockExchange); }, "Stock Exchange Level 1");
            Building<OfficeBuildingAI>(Office, "Harbor Offices", ItemClass.Service.Office);
            Building<FestivalAreaAI>(Festival, "Festival Area", ItemClass.Service.Monument, null, "Festival Area 1");
            Building<MonumentAI>(MediaTower, "Media Tower", ItemClass.Service.Monument, null, "ChirpX Launch Control Center");
            Building<VarsitySportsArenaAI>(SportsArena, "Varsity Arena", ItemClass.Service.VarsitySports, null, "Basketball Arena 01");
            Building<ParkGateAI>(Gate, "Main Gate", ItemClass.Service.Beautification, null, "Park Main Gate");

            Investment<HealthCareSectorAI>(0, Names("INVESTMENT_NAME", "Health care sector"));
            Investment<HealthCareSectorAI>(1, Names("INVESTMENT_NAME", "Health care sector"));
            foreach (var band in new[] { "Harbor Lights", "Sunset Drive" })
                Try(band, () => { var info = Info<EventInfo>(band, ItemClass.Service.Monument); var ai = info.gameObject.AddComponent<ConcertAI>(); ai.m_info = info; info.m_eventAI = ai; info.m_type = EventManager.EventType.Concert; info.m_group = (EventManager.EventGroup)(-1); ai.m_eventDuration = 48f; ai.m_securityBudget = 50000; AddPrefab(info); });
            Event<SportMatchAI>(Names("SPORT_TEAM_NAME", "Football match"), Stadium, EventManager.EventType.Football);
            Event<ConcertAI>("Lily Carver", Festival, EventManager.EventType.Concert);
            Event<RocketLaunchAI>("Rocket launch", MediaTower, EventManager.EventType.RocketLaunch);
            Event<VarsitySportsMatchAI>("Varsity match", SportsArena, EventManager.EventType.VarsitySportsMatch);

            foreach (var b in new[] { Stadium, Festival, MediaTower, SportsArena }) Try("past events", () => PastEvents(b));
            Try("investments", () => { foreach (var f in typeof(EconomyManager).GetFields(All).Where(f => f.Name == "m_moneyEarnedFromInvestments" || f.Name == "m_finalMonthlyEarned")) f.SetValue(Singleton<EconomyManager>.instance, Convert.ChangeType(f.Name[2] == 'f' ? 1250000 : 14600000, f.FieldType)); });

            Try("people", () =>
            {
                var cm = Singleton<CitizenManager>.instance;
                foreach (uint id in new[] { Resident, Tourist })
                {
                    ref Citizen c = ref cm.m_citizens.m_buffer[id];
                    c.m_flags = Citizen.Flags.Created; c.Age = 120; c.m_health = 90; c.m_wellbeing = 90; c.m_family = 7; c.WealthLevel = Citizen.Wealth.Medium;
                    c.CurrentLocation = Citizen.Location.Moving; c.m_visitBuilding = Monument;
                }
                cm.m_citizens.m_buffer[Tourist].m_flags |= Citizen.Flags.Tourist;
                ref Citizen r = ref cm.m_citizens.m_buffer[Resident];
                r.Education1 = true; r.Education2 = true; r.m_homeBuilding = House; r.m_workBuilding = Office; r.m_instance = ResidentWalker;
                cm.m_citizens.m_buffer[Tourist].m_instance = TouristWalker; cm.m_citizens.m_buffer[Tourist].m_hotelBuilding = Hotel;
                Walker(ResidentWalker, Human<ResidentAI>("Sample resident", ItemClass.Service.Residential), Resident);
                Walker(TouristWalker, Human<TouristAI>("Sample tourist", ItemClass.Service.Tourism), Tourist);
                Walker(Animal, Human<PetAI>("Dog", ItemClass.Service.Residential), 0);
                Walker(ServicePerson, Human<ServicePersonAI>("Park Worker", ItemClass.Service.Beautification), 0);
            });

            Vehicle<PassengerCarAI>(Car, "Sedan", ItemClass.Service.Residential, Resident);
            Vehicle<PassengerCarAI>(TouristCar, "SUV", ItemClass.Service.Residential, Tourist);
            Vehicle<AmbulanceAI>(ServiceCar, "Ambulance", ItemClass.Service.HealthCare);
            Vehicle<BusAI>(Bus, "Bus", ItemClass.Service.PublicTransport);

            Vehicle<MeteorAI>(Meteor, "Meteor", ItemClass.Service.Disaster);
            Try("meteor", () => { ref Vehicle m = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[Meteor]; m.m_frame0.m_velocity = m.m_frame1.m_velocity = m.m_frame2.m_velocity = m.m_frame3.m_velocity = new Vector3(120f, -240f, 90f); });

            Try("district", () =>
            {
                ref District d = ref Singleton<DistrictManager>.instance.m_districts.m_buffer[District];
                d.m_flags = global::District.Flags.Created | global::District.Flags.CustomName;
                FillDistrict(ref d, 12500);
                Singleton<DistrictManager>.instance.m_districts.m_buffer[0].m_flags = global::District.Flags.Created;
                FillDistrict(ref Singleton<DistrictManager>.instance.m_districts.m_buffer[0], 45000);
                Name(new InstanceID { District = District }, "Sunset District");
            });
            Area(Park, "Sunset Park", DistrictPark.ParkType.AmusementPark);
            Area(Industry, "Harbor Farms", DistrictPark.ParkType.Farming);
            Area(Campus, "City University", DistrictPark.ParkType.University);
            Area(Airport, "City Airport", DistrictPark.ParkType.Airport);
            Try("airline", () => { Building<AirlineHeadquartersAI>(15, "Sunset Air", ItemClass.Service.Monument, null, "Airline HQ"); Fake.Field(typeof(AirlineHeadquartersAI), "m_buildingID").SetValue(null, (ushort)15); });
            Building<ServicePointAI>(2000, "Old Town Cargo", ItemClass.Service.ServicePoint, ai => { ai.m_deliveryCategories = DistrictPark.DeliveryCategories.Cargo; ai.m_cargoTrafficLimit = 120; At(2000).m_cargoTrafficRate = 76 * 256; }, "Large Cargo Service Point");
            Building<ServicePointAI>(2001, "Old Town Garbage", ItemClass.Service.ServicePoint, ai => { ai.m_deliveryCategories = DistrictPark.DeliveryCategories.Garbage; ai.m_garbageTrafficLimit = 60; At(2001).m_garbageTrafficRate = 22 * 256; }, "Large Garbage Service Point");
            Area(PedestrianZone, "Old Town", DistrictPark.ParkType.PedestrianZone);
            Try("service points", () => { ref DistrictPark z = ref Singleton<DistrictManager>.instance.m_parks.m_buffer[PedestrianZone]; z.m_finalServicePointList = new ushort[] { 2000, 2001, 0, 0, 0, 0, 0, 0 }; z.m_cargoServicePointExist = z.m_garbageServicePointExist = true; });
            Try("race kinds", () =>
            {
                foreach (var kind in new[] { "Hypercar Race", "Formula Race" })
                {
                    var info = Info<EventInfo>(kind, ItemClass.Service.Monument); var ai = info.gameObject.AddComponent<MotorRaceAI>(); ai.m_info = info; info.m_eventAI = ai; info.m_type = EventManager.EventType.MotorRace; Fake.Field(typeof(PrefabInfo), "m_cachedName").SetValue(info, kind);
                    foreach (var f in ai.GetType().GetFields(All).Where(f => f.FieldType.IsArray && f.GetValue(ai) == null)) f.SetValue(ai, Array.CreateInstance(f.FieldType.GetElementType(), 0));
                    ai.m_icon = new Texture2D(1, 1) { name = "" }; ai.m_tiers = new RaceEventAI.TierInfo[3]; for (int i = 0; i < 3; i++) ai.m_tiers[i] = new RaceEventAI.TierInfo { m_maxParticipants = 8 + i * 4, m_prizePool = 1500000 * (i + 1) };
                    AddPrefab(info);
                }
            });
            Try("race", () =>
            {
                var em = Singleton<EventManager>.instance;
                Building<RaceStartBuildingAI>(RaceStart, "Harbor Race Start", ItemClass.Service.Monument, ai => { ai.m_supportEvents = EventManager.EventType.MotorRace; }, "Race Start 01");
                while (em.m_eventRoutes.m_size < 2) em.m_eventRoutes.Add(default(EventRouteData));
                var route = default(EventRouteData);
                route.m_flags = EventRouteData.Flags.Created | EventRouteData.Flags.Valid; route.m_startBuilding = RaceStart; route.m_endBuilding = RaceStart; route.m_length = 4200; route.m_pitGarageCount = 12; route.m_payingSpectators = 1850; route.m_nonpayingSpectators = 640; route.m_standCapacity = 3000; route.m_eventRoadCount = 14; route.m_eventRoadLength = 4200; route.m_eventRoadAttractiveness = 55; route.m_eventRoadCapacity = 5200; route.m_averageAttractiveness = 72; route.m_standExpenses = 320000; route.m_startSegment = route.m_endSegment = Road; route.m_startNode = 1; route.m_endNode = 2;
                object box = route;
                foreach (var f in typeof(EventRouteData).GetFields(All).Where(f => !f.IsStatic && f.GetValue(box) == null)) f.SetValue(box, f.FieldType.IsArray ? Array.CreateInstance(f.FieldType.GetElementType(), 8) : Activator.CreateInstance(f.FieldType));
                route = (EventRouteData)box;
                int kinds = PrefabCollection<EventInfo>.LoadedCount(); if (route.m_scheduleData.Length > 1 && route.m_scheduledEvents.Length > 1 && kinds > 0)
                {
                    route.m_scheduleCount = 2; route.m_hasScheduledEvents = true; var kind = PrefabCollection<EventInfo>.GetLoaded((uint)kinds - 1);
                    for (int i = 0; i < 2; i++)
                    {
                        var day = Singleton<SimulationManager>.instance.m_currentGameTime.AddDays(12 + i * 40); ref var d = ref route.m_scheduleData[i];
                        d.m_scheduleID = i + 1; d.Info = kind; d.m_tier = (ushort)i; d.m_laps = (ushort)(3 + i * 2); d.m_ticketPrice = (ushort)(200 + i * 100); d.m_name = i == 0 ? "Harbor Grand Prix" : "Sunset Cup"; d.m_startDay = (byte)(day.Day - 1); d.m_startMonth = (byte)(day.Month - 1);
                        route.m_scheduledEvents[i].m_scheduleIndex = i; route.m_scheduledEvents[i].m_startDate = day;
                    }
                }
                for (int i = 2; i < route.m_scheduledEvents.Length; i++) { route.m_scheduledEvents[i].m_scheduleIndex = i % 2; route.m_scheduledEvents[i].m_startDate = Singleton<SimulationManager>.instance.m_currentGameTime.AddDays(12 + i * 40); }
                em.m_eventRoutes.m_buffer[1] = route;
                At(RaceStart).m_eventRouteIndex = 1;
            });
            Try("race going on", () =>
            {
                var em = Singleton<EventManager>.instance; const ushort start = 64;
                Building<RaceStartBuildingAI>(start, "Old Town Race Start", ItemClass.Service.Monument, ai => { ai.m_supportEvents = EventManager.EventType.MotorRace; }, "Race Start 01");
                EventInfo kind = null; for (uint i = 0; i < PrefabCollection<EventInfo>.LoadedCount(); i++) { var k = PrefabCollection<EventInfo>.GetLoaded(i); if (k != null && k.m_type == EventManager.EventType.MotorRace) kind = k; }
                var team = Info<RaceTeamInfo>("RaceTeam3", ItemClass.Service.Monument); Fake.Field(typeof(PrefabInfo), "m_cachedName").SetValue(team, "RaceTeam3");
                ushort teamId = AddPrefab(team);
                Vehicle<RaceCarAI>(RaceCar, Names("VEHICLE_TITLE", "Hatchback", "ace"), ItemClass.Service.Monument);
                var race = new RaceEventData(); race.m_racerCount = 8; race.m_lapCount = 3; race.m_trackPathLength = 200; race.m_racerData = new RacerData[32];
                var drivers = new[] { "Alex Morgan", "Robin Hart", "Sam Rivers", "Jamie Stone", "Charlie Reed", "Casey Lane", "Taylor Brooks", "Jordan Field" };
                for (int i = 0; i < race.m_racerData.Length; i++) race.m_racerData[i] = new RacerData { m_racerID = i == 4 ? Racer : RaceCar, m_racerType = i == 4 ? RacerType.Citizen : RacerType.Vehicle, m_localisedName = drivers[i % 8], m_raceTeamInfoIndex = teamId, m_pathIndex = 410 - i * 14 };
                while (em.m_events.m_size < 2) em.m_events.Add(default(EventData));
                var e = default(EventData); e.m_flags = EventData.Flags.Created | EventData.Flags.Active; e.m_infoIndex = (ushort)kind.m_prefabDataIndex; e.m_building = start; e.m_raceEventData = race;
                ushort id = (ushort)em.m_events.m_size; em.m_events.Add(e);
                var route = em.m_eventRoutes.m_buffer[1]; route.m_startBuilding = route.m_endBuilding = start; route.m_event = id; em.m_eventRoutes.Add(route);
                At(start).m_eventRouteIndex = (ushort)(em.m_eventRoutes.m_size - 1);
                ref Vehicle v = ref Singleton<VehicleManager>.instance.m_vehicles.m_buffer[RaceCar]; v.m_custom = (ushort)(em.m_eventRoutes.m_size - 1); v.m_racerIndex = 2; v.m_sourceBuilding = start;
                Name(new InstanceID { Vehicle = RaceCar }, "Sam Rivers");
                Walker(Racer, Human<RaceCitizenAI>("Racer", ItemClass.Service.Monument), 0);
                ref CitizenInstance w = ref Singleton<CitizenManager>.instance.m_instances.m_buffer[Racer]; w.m_sourceBuilding = start; w.m_racerIndex = 4;
                Name(new InstanceID { CitizenInstance = Racer }, "Charlie Reed");
            });

            Try("bus line", () =>
            {
                var info = Info<TransportInfo>("Bus", ItemClass.Service.PublicTransport);
                info.m_transportType = TransportInfo.TransportType.Bus; info.m_vehicleType = VehicleInfo.VehicleType.Car; info.m_class.m_subService = ItemClass.SubService.PublicTransportBus;
                var bus = AddPrefab(info);
                TransportLine(bus, Bus);
                Singleton<VehicleManager>.instance.m_vehicles.m_buffer[Bus].m_transportLine = Line;
                Name(new InstanceID { TransportLine = Line }, "Harbor Line");
            });
            Try("road", () =>
            {
                var info = Info<NetInfo>("Basic Road", ItemClass.Service.Road);
                var ai = info.gameObject.AddComponent<RoadAI>(); ai.m_info = info; info.m_netAI = ai; info.m_lanes = new NetInfo.Lane[0]; info.m_sortedLanes = new int[0];
                ref NetSegment s = ref Singleton<NetManager>.instance.m_segments.m_buffer[Road];
                s.m_infoIndex = AddPrefab(info); s.m_flags = NetSegment.Flags.Created; s.m_startNode = 1; s.m_endNode = 2; s.m_averageLength = 80f;
                foreach (ushort n in new ushort[] { 1, 2 }) { ref NetNode node = ref Singleton<NetManager>.instance.m_nodes.m_buffer[n]; node.m_flags = NetNode.Flags.Created; node.m_infoIndex = s.m_infoIndex; node.m_segment0 = Road; node.m_position = new Vector3(n * 80f, 0f, 0f); }
                // the stops of the line were made before there was a road
                for (int i = 0; i < 6; i++) { Singleton<NetManager>.instance.m_nodes.m_buffer[Stop + i].m_infoIndex = s.m_infoIndex; Singleton<NetManager>.instance.m_segments.m_buffer[Stop + i].m_infoIndex = s.m_infoIndex; }
                Name(new InstanceID { NetSegment = Road }, "Harbor Street");
            });
            Try("junction", MakeJunction);
        }

        static NetInfo.Lane RoadLane(float position, bool walk, bool forward, int similar)
        {
            return new NetInfo.Lane
            {
                m_position = position, m_width = 3f, m_speedLimit = walk ? 0.25f : 1f, m_stopOffset = 0f, m_allowConnect = true, m_useTerrainHeight = false,
                m_laneType = walk ? NetInfo.LaneType.Pedestrian : NetInfo.LaneType.Vehicle, m_vehicleType = walk ? VehicleInfo.VehicleType.None : VehicleInfo.VehicleType.Car,
                m_direction = walk ? NetInfo.Direction.Both : forward ? NetInfo.Direction.Forward : NetInfo.Direction.Backward, m_finalDirection = walk ? NetInfo.Direction.Both : forward ? NetInfo.Direction.Forward : NetInfo.Direction.Backward,
                m_similarLaneIndex = similar, m_similarLaneCount = 2,
            };
        }

        static void Listed(string method, ushort id, object item)
        {
            typeof(NetManager).GetMethod(method, All).Invoke(Singleton<NetManager>.instance, new object[] { id, item });       // this writes the lists itself, the item is only read
        }

        /// On the ground of the sample city, as tools ask for the height of the ground.
        public static Vector3 JunctionPosition { get { float y = 0f; try { y = Singleton<TerrainManager>.instance.SampleDetailHeightSmooth(Vector3.zero); } catch (Exception) { } return new Vector3(0f, y, 0f); } }

        /// Four roads with two lanes each way that meet, with traffic lights, for tools that work on roads.
        static void MakeJunction()
        {
            var net = Singleton<NetManager>.instance;
            var info = Info<NetInfo>("Medium Road", ItemClass.Service.Road);
            var ai = info.gameObject.AddComponent<RoadAI>(); ai.m_info = info; ai.m_trafficLights = true; info.m_netAI = ai;
            info.m_lanes = new[] { RoadLane(-9f, true, false, 0), RoadLane(-4.5f, false, false, 1), RoadLane(-1.5f, false, false, 0), RoadLane(1.5f, false, true, 0), RoadLane(4.5f, false, true, 1), RoadLane(9f, true, true, 1) };
            if (!Roads.Fill(info)) { info.m_halfWidth = 16f; info.m_pavementWidth = 5f; info.m_minCornerOffset = 22f; }
            info.m_maxTurnAngleCos = -1f; info.m_hasParkingSpaces = info.m_lanes.Any(l => (l.m_laneType & NetInfo.LaneType.Parking) != 0);
            info.m_sortedLanes = Enumerable.Range(0, info.m_lanes.Length).OrderBy(i => info.m_lanes[i].m_position).ToArray();
            foreach (var l in info.m_lanes)      // counted from the middle of the road, among the lanes of the same kind and way
            {
                var alike = info.m_lanes.Where(o => o.m_laneType == l.m_laneType && o.m_finalDirection == l.m_finalDirection).OrderBy(o => Mathf.Abs(o.m_position)).ToList();
                l.m_similarLaneIndex = alike.IndexOf(l); l.m_similarLaneCount = alike.Count;
            }
            info.m_hasForwardVehicleLanes = info.m_hasBackwardVehicleLanes = true; info.m_forwardVehicleLaneCount = info.m_backwardVehicleLaneCount = 2;
            info.m_laneTypes = NetInfo.LaneType.Vehicle | NetInfo.LaneType.Pedestrian | (info.m_hasParkingSpaces ? NetInfo.LaneType.Parking : 0); info.m_vehicleTypes = VehicleInfo.VehicleType.Car; info.m_averageVehicleLaneSpeed = 1f; info.m_hasPedestrianLanes = true;
            info.m_nodes = new NetInfo.Node[0]; info.m_segments = new NetInfo.Segment[0];
            ushort index = AddPrefab(info);
            ref NetNode middle = ref net.m_nodes.m_buffer[Junction];
            middle.m_flags = NetNode.Flags.Created | NetNode.Flags.Junction | NetNode.Flags.TrafficLights | NetNode.Flags.OnGround; middle.m_infoIndex = index; middle.m_position = JunctionPosition;
            info.m_class.m_layer = ItemClass.Layer.Default; info.m_minHeight = -1f; info.m_maxHeight = 5f;
            middle.m_bounds = new Bounds(middle.m_position, new Vector3(24f, 10f, 24f));
            uint lane = 1000;
            for (int i = 0; i < 4; i++)
            {
                ushort id = (ushort)(Junction + 1 + i); var way = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left }[i];
                ref NetNode end = ref net.m_nodes.m_buffer[id];
                end.m_flags = NetNode.Flags.Created | NetNode.Flags.End | NetNode.Flags.OnGround; end.m_infoIndex = index; end.m_position = JunctionPosition + way * 80f; end.m_segment0 = id;
                switch (i) { case 0: middle.m_segment0 = id; break; case 1: middle.m_segment1 = id; break; case 2: middle.m_segment2 = id; break; default: middle.m_segment3 = id; break; }
                ref NetSegment s = ref net.m_segments.m_buffer[id];
                s.m_flags = NetSegment.Flags.Created; s.m_infoIndex = index; s.m_startNode = Junction; s.m_endNode = id; s.m_startDirection = way; s.m_endDirection = -way; s.m_averageLength = 80f; s.m_middlePosition = JunctionPosition + way * 40f;
                s.m_bounds = new Bounds(JunctionPosition + way * 40f, new Vector3(80f, 20f, 80f)); s.m_lanes = lane;
                s.m_startLeftSegment = (ushort)(Junction + 1 + (i + 1) % 4); s.m_startRightSegment = (ushort)(Junction + 1 + (i + 3) % 4);      // the next road clockwise, and the one before
                var side = Vector3.Cross(Vector3.up, way);
                for (int l = 0; l < info.m_lanes.Length; l++, lane++)
                {
                    ref NetLane n = ref net.m_lanes.m_buffer[lane]; var kind = info.m_lanes[l]; var from = JunctionPosition + side * kind.m_position + Vector3.up * kind.m_verticalOffset;
                    n.m_segment = id; n.m_nextLane = l + 1 < info.m_lanes.Length ? lane + 1 : 0u; n.m_length = 80f;
                    n.m_bezier = new ColossalFramework.Math.Bezier3 { a = from, b = from + way * 26f, c = from + way * 53f, d = from + way * 80f };
                    n.m_flags = (ushort)(NetLane.Flags.Created | (kind.m_laneType != NetInfo.LaneType.Vehicle || kind.m_finalDirection != NetInfo.Direction.Backward ? NetLane.Flags.None : kind.m_similarLaneIndex == 0 ? NetLane.Flags.LeftForward : NetLane.Flags.ForwardRight));
                }
                // in the lists by place, in which tools look for what is under the mouse
                end.m_bounds = new Bounds(end.m_position, new Vector3(24f, 10f, 24f));
                Listed("InitializeNode", id, end); Listed("InitializeSegment", id, s);
                Name(new InstanceID { NetSegment = id }, new[] { "North Road", "East Road", "South Road", "West Road" }[i]);
            }
            Listed("InitializeNode", Junction, middle);
            if (Roads.Real) Roads.Lanes();
        }

        /// What each of the game's info panels is opened on.
        public static InstanceID For(string panel)
        {
            switch (panel)
            {
                case "ZonedBuildingWorldInfoPanel": return new InstanceID { Building = House };
                case "WarehouseWorldInfoPanel": return new InstanceID { Building = Warehouse };
                case "UniqueFactoryWorldInfoPanel": return new InstanceID { Building = Factory };
                case "ShelterWorldInfoPanel": return new InstanceID { Building = Shelter };
                case "FootballPanel": return new InstanceID { Building = Stadium };
                case "FestivalPanel": return new InstanceID { Building = Festival };
                case "ChirpXPanel": return new InstanceID { Building = MediaTower };
                case "VarsitySportsArenaPanel": return new InstanceID { Building = SportsArena };
                case "HotelWorldInfoPanel": return new InstanceID { Building = Hotel };
                case "StockExchangeWorldInfoPanel": return new InstanceID { Building = StockExchange };
                case "CitizenWorldInfoPanel": return new InstanceID { Citizen = Resident };
                case "TouristWorldInfoPanel": return new InstanceID { Citizen = Tourist };
                case "AnimalWorldInfoPanel": return new InstanceID { CitizenInstance = Animal };
                case "ServicePersonWorldInfoPanel": return new InstanceID { CitizenInstance = ServicePerson };
                case "RacePersonWorldInfoPanel": return new InstanceID { CitizenInstance = Racer };
                case "CitizenVehicleWorldInfoPanel": return new InstanceID { Vehicle = Car };
                case "TouristVehicleWorldInfoPanel": return new InstanceID { Vehicle = TouristCar };
                case "CityServiceVehicleWorldInfoPanel": return new InstanceID { Vehicle = ServiceCar };
                case "PublicTransportVehicleWorldInfoPanel": return new InstanceID { Vehicle = Bus };
                case "RaceVehicleWorldInfoPanel": return new InstanceID { Vehicle = RaceCar };
                case "PublicTransportWorldInfoPanel": return new InstanceID { TransportLine = Line };
                case "RoadWorldInfoPanel": return new InstanceID { NetSegment = Road };
                case "DistrictWorldInfoPanel": return new InstanceID { District = District };
                case "ParkWorldInfoPanel": return new InstanceID { Park = Park };
                case "IndustryWorldInfoPanel": return new InstanceID { Park = Industry };
                case "CampusWorldInfoPanel": return new InstanceID { Park = Campus };
                case "AirportWorldInfoPanel": return new InstanceID { Park = Airport };
                case "PedestrianZoneWorldInfoPanel": return new InstanceID { Park = PedestrianZone };
                case "MeteorWorldInfoPanel": return new InstanceID { Vehicle = Meteor };
                case "RaceEventWorldInfoPanel": return new InstanceID { Building = RaceStart };
                default: return new InstanceID { Building = Service };
            }
        }
    }
}
