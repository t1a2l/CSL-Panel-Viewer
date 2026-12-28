using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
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
        /// <summary>For reflection: every kind of member, also private and static ones.</summary>
        internal const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static Type[] gameTypes;

        public static void Log(string text)
        {
            Debug.Log("[Scenario] " + text);
        }

        // ---------------------------------------------------------------- the helpers that README.md describes

        /// <summary>"name=Silo;fill=60" becomes a list of names and values.</summary>
        public static Dictionary<string, string> Args(string text)
        {
            return (text ?? "").Split(';').Where(a => a.Contains("=")).ToDictionary(a => a.Split('=')[0].Trim(), a => a.Substring(a.IndexOf('=') + 1));
        }

        /// <summary>The managers that panels ask for data, empty but usable.</summary>
        public static void City()
        {
            Log("building managers");
            var buildings = Manager<BuildingManager>();
            buildings.m_buildings = new Array16<Building>(49152u);
            var bonus = Field(typeof(BuildingManager), "m_finalFacultyBonus");
            bonus.SetValue(buildings, Array.CreateInstance(bonus.FieldType.GetElementType(), 16));

            var simulation = Manager<SimulationManager>();
            simulation.m_metaData = (SimulationMetaData)FormatterServices.GetUninitializedObject(typeof(SimulationMetaData));
            simulation.m_metaData.m_environment = "Temperate";

            var districts = Manager<DistrictManager>();
            districts.m_parkGrid = new DistrictManager.Cell[512 * 512];
            districts.m_parks = new Array8<DistrictPark>(128u);
            districts.m_districtGrid = new DistrictManager.Cell[512 * 512];
            districts.m_districts = new Array8<District>(128u);

            Manager<InfoManager>();
            Manager<InstanceManager>();
            Manager<VehicleManager>();
            Manager<LoadingManager>();
            Manager<MessageManager>();
            var economy = Manager<EconomyManager>();
            economy.m_EconomyWrapper = new EconomyWrapper(economy);
            SetBudgets();
            Field(typeof(ToolsModifierControl), "m_CameraController").SetValue(null, Dormant<CameraController>());
            Log("the fake city is ready");
        }

        /// <summary>A few game methods need Steam or the real game, these get a simple answer here.</summary>
        public static void PatchGame()
        {
            GamePatches.Apply();
        }

        /// <summary>The game's sprites, as default for new controls. Mods that look the atlas up by the name "Ingame" find it this way too.</summary>
        public static UITextureAtlas UseGameAtlas(UIView view, Func<string, UIComponent> load)
        {
            var any = (UIPanel)load("VariationPanel");
            any.isVisible = false;
            view.defaultAtlas = any.atlas;
            return any.atlas;
        }

        /// <summary>Puts a building with this AI in the city and returns it, so that the caller can fill in its stock and problems.</summary>
        public static ref Building AddBuilding<T>(ushort id, string name, ItemClass.Service service, out T ai) where T : BuildingAI
        {
            var info = Dormant<BuildingInfo>();
            info.gameObject.name = name;
            info.m_class = ScriptableObject.CreateInstance<ItemClass>();
            info.m_class.m_service = service;
            ai = info.gameObject.AddComponent<T>();
            ai.m_info = info;
            info.m_buildingAI = ai;

            EmptyAssets<BuildingInfo>();
            var assets = Assets<BuildingInfo>();
            ref Building building = ref Singleton<BuildingManager>.instance.m_buildings.m_buffer[id];
            building.m_infoIndex = (ushort)assets.m_size;
            assets.Add(Asset(info, name));
            building.m_flags = Building.Flags.Created | Building.Flags.Completed | Building.Flags.Active | Building.Flags.CustomName;
            building.m_productionRate = 100;
            building.m_health = 100;
            Samples.Name(new InstanceID { Building = id }, name);
            return ref building;
        }

        /// <summary>A component whose Awake and Start never run: the game's managers expect a loaded city.</summary>
        public static T Dormant<T>() where T : Component
        {
            var holder = new GameObject("Stub " + typeof(T).Name);
            holder.SetActive(false);
            return holder.AddComponent<T>();
        }

        /// <summary>Makes a panel of the mod by its class name and shows it. Enough for panels that need no city data.</summary>
        public static UIComponent OpenClass(UIView view, string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
            if (type == null) throw new ArgumentException("There is no class " + name + " in the mod.");
            if (!typeof(UIComponent).IsAssignableFrom(type)) throw new ArgumentException(name + " is not a UIComponent, open it in Scenario.cs.");
            var panel = FindMade(type) ?? MakeByMod(type) ?? view.AddUIComponent(type);
            panel.isVisible = true;
            panel.relativePosition = new Vector3(100f, 140f);
            return panel;
        }

        /// <summary>Finds a private or public field, also one of the classes that the class is based on.</summary>
        public static FieldInfo Field(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, All | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            throw new MissingFieldException(type.Name, name);
        }

        // ---------------------------------------------------------------- the rest

        /// <summary>The value of a private field, or null when it is something else.</summary>
        internal static T Get<T>(object of, string field) where T : class
        {
            return Field(of.GetType(), field).GetValue(of) as T;
        }

        /// <summary>Calls a private method.</summary>
        internal static object Call(object of, string method, params object[] args)
        {
            return of.GetType().GetMethods(All).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(of, args);
        }

        /// <summary>The classes of the game, without the few that cannot load here.</summary>
        internal static Type[] GameTypes()
        {
            if (gameTypes != null) return gameTypes;
            try
            {
                gameTypes = typeof(WorldInfoPanel).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                gameTypes = e.Types.Where(t => t != null).ToArray();
            }
            return gameTypes;
        }

        /// <summary>One of the game's managers, asleep, with the lists that its Awake would have made.</summary>
        public static T Manager<T>() where T : Component
        {
            var manager = Dormant<T>();
            typeof(Singleton<>).MakeGenericType(typeof(T)).GetField("sInstance", All).SetValue(null, manager);
            foreach (var field in typeof(T).GetFields(All).Where(f => !f.IsStatic && !f.FieldType.IsValueType && f.GetValue(manager) == null))
            {
                var type = field.FieldType;
                bool isLock = type == typeof(object);
                bool isList = type.IsGenericType && !type.IsAbstract && type.Namespace == "System.Collections.Generic";
                if (isLock || isList) field.SetValue(manager, Activator.CreateInstance(type));
            }
            if (manager is ISimulationManager part) SimulationManager.RegisterSimulationManager(part);      // the list of managers, which mods look at
            return manager;
        }

        internal static void SetBudgets()
        {
            foreach (var name in new[] { "m_serviceBudgetDay", "m_serviceBudgetNight" })
                Field(typeof(EconomyManager), name).SetValue(Singleton<EconomyManager>.instance, Enumerable.Repeat(100, 42).ToArray());
        }

        /// <summary>The game's list of assets of one kind.</summary>
        internal static FastList<PrefabCollection<T>.PrefabData> Assets<T>() where T : PrefabInfo
        {
            return (FastList<PrefabCollection<T>.PrefabData>)Field(typeof(PrefabCollection<T>), "m_simulationPrefabs").GetValue(null);
        }

        /// <summary>One entry of that list.</summary>
        internal static PrefabCollection<T>.PrefabData Asset<T>(T info, string name) where T : PrefabInfo
        {
            object data = default(PrefabCollection<T>.PrefabData);
            Field(data.GetType(), "m_prefab").SetValue(data, info);
            Field(data.GetType(), "m_name").SetValue(data, name);
            return (PrefabCollection<T>.PrefabData)data;
        }

        /// <summary>The first place in the game's lists of assets is empty, also before a city is loaded.
        /// Mods ask for the assets of all the building numbers, used or not.</summary>
        public static void EmptyAssets<T>() where T : PrefabInfo
        {
            var assets = Assets<T>();
            if (assets.m_size == 0) assets.Add(default(PrefabCollection<T>.PrefabData));
        }

        /// <summary>Whether a field has no value, or one that Unity has destroyed.</summary>
        internal static bool IsEmpty(object value)
        {
            return value == null || value is UnityEngine.Object made && made == null;
        }

        /// <summary>The mod may have made the window itself when it started. A second one would share, and then destroy, the first one's
        /// pictures.</summary>
        static UIComponent FindMade(Type type)
        {
            var made = Resources.FindObjectsOfTypeAll(type).OfType<UIComponent>().FirstOrDefault(c => c != null && c.gameObject.scene.IsValid());
            if (made == null) return null;
            Log("window of the mod: " + made.name);
            return made;
        }

        /// <summary>A window that has a static maker without arguments, such as CreateMainMenuWindow, is made the way the mod makes it.</summary>
        static UIComponent MakeByMod(Type type)
        {
            var makers = type.GetMethods(All)
                .Where(m => m.IsStatic && m.Name.StartsWith("Create") && m.GetParameters().Length == 0 && type.IsAssignableFrom(m.ReturnType));
            foreach (var maker in makers)
                try
                {
                    Log("maker " + maker.Name);
                    var made = (UIComponent)maker.Invoke(null, null);
                    if (made != null) return made;
                }
                catch (Exception e)
                {
                    Log("maker " + maker.Name + " failed: " + (e.InnerException ?? e).Message);
                }
            return null;
        }

        public static UIPanel Plain(UIView view, string name, UIComponent parent)
        {
            var panel = (UIPanel)(parent == null ? view.AddUIComponent(typeof(UIPanel)) : parent.AddUIComponent(typeof(UIPanel)));
            panel.name = name;
            return panel;
        }

        /// <summary>An entry of the game's list of panels.</summary>
        public static UIDynamicPanels.DynamicPanelInfo Entry(string name, UIComponent root, UIView view, bool instance)
        {
            var entry = new UIDynamicPanels.DynamicPanelInfo { viewOwner = view };
            Field(entry.GetType(), "m_Name").SetValue(entry, name);
            Field(entry.GetType(), "m_PanelRoot").SetValue(entry, root);
            if (instance) entry.AddInstance(root);
            return entry;
        }
    }
}
