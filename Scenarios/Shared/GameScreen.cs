using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using static CSLScenario.Fake;

namespace CSLScenario
{
    /// <summary>The parts of the game's main screen that mods look for when they start or when a city is loaded.
    /// They are there, but not shown.</summary>
    static class GameScreen
    {
        static readonly string[] steps = { "Awake", "Start", "OnEnable", "OnDisable", "OnDestroy", "Update", "LateUpdate" };

        /// <summary>Where the game has its panels, once the screen was made for a mod. Mods look for the panels in here.</summary>
        public static UIPanel Container { get; private set; }

        public static void Make(UIView view)
        {
            MakeTransportView(view);
            MakeMovingPanel(view);
            // the adviser belongs to a part of the screen that is not here
            foreach (var method in Patcher.Methods(typeof(TutorialAdvisorPanel), "Show", "Refresh", "Hide")) Patcher.Skip(method);
            MakeShade(view);
            Container = FindContainer(view);
            Try("toolbar", () => MakeToolbar(view));
            MakeTopButtons(view);

            Patcher.After(typeof(Building).GetProperty("Info", All).GetGetMethod(true), typeof(GameScreen), nameof(NoEmptyInfo));
            ColorPickers.KeepFocus();
            var startCoroutine = typeof(MonoBehaviour).GetMethod("StartCoroutine", new[] { typeof(IEnumerator) });
            Patcher.Before(startCoroutine, typeof(CoroutineHost), nameof(CoroutineHost.RunOnHost));
            Atlases.Patch();
            // Mods close every window of the game before they open their own. That starts with the economy and policies windows, which are only
            // empty stand-ins here and fail when they are closed. No other window is open and the panel stays, so there is nothing to close.
            // Last in the row, so that a mod's own patches of this still run, and their errors are seen.
            Patcher.Skip(typeof(ToolsModifierControl).GetMethod("CloseEverything", All | BindingFlags.DeclaredOnly), HarmonyLib.Priority.Last);

            Try("tool controller", MakeTools);
            MakeClock(view);
        }

        /// <summary>The container of the panels. There is only one, as in the game: with two of the same name a panel ends up in both, and then an
        /// opened dropdown list lies behind it.</summary>
        public static UIPanel FindContainer(UIView view)
        {
            var container = UIView.Find<UIPanel>("FullScreenContainer");
            if (container != null) return container;
            container = Plain(view, "FullScreenContainer", null);
            container.isInteractive = false;
            container.size = view.GetScreenResolution();
            container.relativePosition = Vector3.zero;
            return container;
        }

        /// <summary>Mods ask the name of the scene to know whether the main menu or a city is on. What was made before keeps its own scene.</summary>
        public static void SetScene(string name)
        {
            var scene = SceneManager.GetSceneByName(name);
            if (!scene.IsValid()) scene = SceneManager.CreateScene(name);
            SceneManager.SetActiveScene(scene);
        }

        static void Try(string what, Action make)
        {
            try
            {
                make();
            }
            catch (Exception e)
            {
                Log("no " + what + ": " + e);
            }
        }

        /// <summary>Mods look this window up by its name when the city loads, to add something to it. It is empty.</summary>
        static void MakeTransportView(UIView view)
        {
            const string name = "(Library) PublicTransportInfoViewPanel";
            if (GameObject.Find(name) != null) return;
            foreach (var method in Patcher.Methods(typeof(PublicTransportInfoViewPanel), steps)) Patcher.Skip(method);
            var panel = Plain(view, name, null);
            panel.isInteractive = false;
            panel.isVisible = false;
            panel.gameObject.AddComponent<PublicTransportInfoViewPanel>().enabled = false;
        }

        /// <summary>The game hides this one each time it closes the panel of a building.</summary>
        static void MakeMovingPanel(UIView view)
        {
            if (UIView.Find("MovingPanel") != null) return;
            var moving = Plain(view, "MovingPanel", null);
            moving.isVisible = false;
            Plain(view, "Close", moving);
        }

        /// <summary>The shade behind message windows.</summary>
        static void MakeShade(UIView view)
        {
            if (view.panelsLibraryModalEffect != null) return;
            var shade = Plain(view, "ModalEffect", null);
            shade.isInteractive = false;
            shade.isVisible = false;
            view.panelsLibraryModalEffect = shade;
        }

        /// <summary>The toolbar at the bottom, out of sight. A mod adds its button here before it makes the rest of its windows.</summary>
        static void MakeToolbar(UIView view)
        {
            var bar = Plain(view, "MainToolstrip", null);
            bar.size = new Vector2(860f, 108f);
            bar.relativePosition = new Vector3(0f, -600f);
            var strip = bar.AddUIComponent<UITabstrip>();
            strip.size = new Vector2(860f, 50f);
            strip.tabPages = bar.AddUIComponent<UITabContainer>();
            strip.tabPages.size = new Vector2(860f, 108f);

            foreach (var type in new[] { typeof(GameMainToolbar), typeof(MainToolbar) })
                foreach (var method in Patcher.Methods(type, "Awake", "OnEnable", "OnDisable")) Patcher.Skip(method);
            Patcher.Skip(typeof(GeneratedGroupPanel).GetMethod("OnTabIndexChanged", All));
            var toolbar = bar.gameObject.AddComponent<GameMainToolbar>();
            toolbar.enabled = false;
            Field(typeof(ToolsModifierControl), "m_MainToolbar").SetValue(null, toolbar);
        }

        /// <summary>The bar with the game's top buttons. Some mods add their button to it.</summary>
        static void MakeTopButtons(UIView view)
        {
            var bar = Plain(view, "TSBar", null);
            bar.size = new Vector2(860f, 100f);
            bar.opacity = 0f;
            bar.isInteractive = false;
            bar.relativePosition = new Vector3(0f, -300f);
        }

        /// <summary>The game's tool controller. Mods that add a tool, such as one to select buildings, add it to this.</summary>
        static void MakeTools()
        {
            foreach (var method in Patcher.Methods(typeof(ToolController), steps)) Patcher.Skip(method);
            foreach (var type in new[] { typeof(DefaultTool), typeof(ToolBase) })
                foreach (var method in Patcher.Methods(type, "OnEnable", "OnDisable")) Patcher.Skip(method);

            // the label that follows the cursor; tools copy it
            var info = UIView.GetAView().AddUIComponent(typeof(UILabel));
            info.name = "CursorInfo";
            info.isInteractive = false;
            info.isVisible = false;

            var controller = new GameObject("Tool Controller").AddComponent<ToolController>();
            // the game's own tools are there, asleep: mods go back to the default tool, or look for the road tool
            var asleep = new GameObject("Game tools");
            asleep.SetActive(false);
            var tools = GameManagers.AddTools(asleep);
            foreach (var tool in tools) Field(typeof(ToolBase), "m_toolController").SetValue(tool, controller);
            Field(typeof(ToolController), "m_tools").SetValue(controller, tools);
            Field(typeof(ToolsModifierControl), "m_Tools").SetValue(null, null);
            Field(typeof(ToolsModifierControl), "m_ToolController").SetValue(null, controller);
            Singleton<ToolManager>.instance.m_properties = controller;

            foreach (var method in Patcher.Methods(typeof(CameraController), steps)) Patcher.Skip(method);
            var camera = new GameObject("Camera Controller").AddComponent<CameraController>();
            Field(typeof(ToolsModifierControl), "m_CameraController").SetValue(null, camera);
        }

        /// <summary>The bar at the bottom with the date and the clock.</summary>
        static void MakeClock(UIView view)
        {
            var bar = Plain(view, "InfoPanel", null);
            bar.size = new Vector2(1920f, 40f);
            bar.opacity = 0f;
            bar.isInteractive = false;
            bar.relativePosition = new Vector3(0f, -200f);
            var time = Plain(view, "PanelTime", bar);
            time.size = new Vector2(220f, 30f);
            var progress = time.AddUIComponent<UISprite>();
            progress.name = "Sprite";
            progress.size = new Vector2(200f, 20f);
            var text = progress.AddUIComponent<UILabel>();
            text.name = "Time";
            text.text = "";
            var bindings = view.gameObject.AddComponent<Bindings>();
            bindings.enabled = false;
            Field(typeof(Bindings), "m_GameTime").SetValue(bindings, new UIDateTimeWrapper(Singleton<SimulationManager>.instance.m_currentGameTime));
        }

        static BuildingInfo anyBuilding;

        /// <summary>In the game an empty building slot still names the first prefab.
        /// Here it names none, and mods that look at the building at a stop (0 when there is none) fail on it.</summary>
        static void NoEmptyInfo(ref BuildingInfo __result)
        {
            if (__result != null) return;
            for (uint i = 0; anyBuilding == null && i < PrefabCollection<BuildingInfo>.PrefabCount(); i++)
                anyBuilding = PrefabCollection<BuildingInfo>.GetPrefab(i);
            __result = anyBuilding;
        }
    }

    /// <summary>The managers here are switched off (they expect a loaded city), and a switched-off object cannot run a coroutine.
    /// Mods start theirs on the simulation manager, so those coroutines run on this active object instead.</summary>
    class CoroutineHost : MonoBehaviour
    {
        static CoroutineHost host;

        internal static bool RunOnHost(MonoBehaviour __instance, IEnumerator routine, ref Coroutine __result)
        {
            if (__instance == null || __instance.isActiveAndEnabled || routine == null || !(__instance is SimulationManager)) return true;
            if (host == null)
            {
                var holder = new GameObject("Coroutines of the stub managers");
                DontDestroyOnLoad(holder);
                host = holder.AddComponent<CoroutineHost>();
            }
            __result = host.StartCoroutine(routine);
            return false;
        }
    }
}
