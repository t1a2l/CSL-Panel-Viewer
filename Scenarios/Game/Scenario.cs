using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;
using static CSLScenario.Fake;
using Debug = UnityEngine.Debug;

namespace CSLScenario
{
    /// <summary>Opens any of the game's own panels, with its own script, in a fake city. args: "panel=CitizenWorldInfoPanel".
    /// "class=MyMod.MyPanel" opens a panel class of the mod in the same city.
    /// Panels about a building, person, vehicle and so on open on one of the samples in Shared/Samples.cs.</summary>
    public static partial class Scenario
    {
        /// <summary>The program starts the next view ahead of time. It makes the city, and waits here until a file says which panel to
        /// open.</summary>
        public const bool Waits = true;

        static readonly Stopwatch clock = new Stopwatch();

        // A mod's own scenario can be this one plus a file that fills in these: its project then includes Game/Scenario.cs too.

        /// <summary>Opens the mod's own screens instead of a panel.</summary>
        static partial void ModSteps(UIView view, Dictionary<string, string> args, Action level, ref IEnumerator steps);

        /// <summary>Adds what the mod needs in the city, after the city was loaded and before the panel is shown.</summary>
        static partial void BeforePanelOpens(Dictionary<string, string> args);

        /// <summary>Changes or tests the panel once it is open.</summary>
        static partial void AfterPanelOpened(Dictionary<string, string> args, UIComponent panel);

        /// <summary>The viewer calls this and goes through its steps. The open panel is one of them.</summary>
        public static IEnumerator Run(UIView view, Func<string, UIComponent> load, string argText)
        {
            RestartClock();
            MakeCity(view, load);
            if (HasMod)
                foreach (var step in SwitchModOn(view, load)) yield return step;
            Samples.Loaded();

            var args = Args(argText);
            var order = CommandLine("-cslWait");
            if (order != null)
            {
                OpenHiddenPanels(load);
                LogTime("waiting");
                foreach (var step in WaitFor(order)) yield return step;
                args = Args(File.ReadAllText(order));
                RestartClock();
            }

            if (view.GetComponent<ToolSteps>() == null) view.gameObject.AddComponent<ToolSteps>();
            Watch.StartIfAsked(view);
            if (args.ContainsKey("call")) view.StartCoroutine(PanelTests.Call(args));

            IEnumerator modSteps = null;
            ModSteps(view, args, () => LoadLevel(load), ref modSteps);
            var steps = modSteps != null ? UntilError(modSteps)
                : args.TryGetValue("class", out var type) ? OpenModPanel(view, type)
                : OpenGamePanel(load, args);
            foreach (var step in steps) yield return step;
        }

        // ---------------------------------------------------------------- the city

        static bool HasMod
        {
            get { return Environment.GetCommandLineArgs().Contains("-cslRun"); }
        }

        static string CommandLine(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(all, name);
            return at < 0 || at + 1 >= all.Length ? null : all[at + 1];
        }

        static void RestartClock()
        {
            clock.Reset();
            clock.Start();
        }

        static void LogTime(string what)
        {
            Log(what + " after " + clock.ElapsedMilliseconds + " ms");
        }

        static void MakeCity(UIView view, Func<string, UIComponent> load)
        {
            PatchGame();
            PanelPatches.Apply();
            GameManagers.Make(load);
            LogTime("managers");
            Samples.Everything();
            LogTime("samples");
            GameScreen.FindContainer(view);
            UseGameAtlas(view, load);
            PanelLibrary.Make(view, load);
            CityValues.Make();
        }

        /// <summary>In the order of the game: the mod is switched on, then the panels are made, then the city is loaded.
        /// Panels that the mod does not name are made when they are opened.</summary>
        static IEnumerable SwitchModOn(UIView view, Func<string, UIComponent> load)
        {
            GameScreen.Make(view);
            GameScreen.SetScene("IntroScreen");      // the game switches mods on while it starts; one that is switched on later takes it for a reload
            load("run:mod");
            LogTime("mod switched on");
            var mods = new[] { CommandLine("-cslMod") }.Concat((CommandLine("-cslAlsoMod") ?? "").Split('|')).Where(m => !string.IsNullOrEmpty(m));
            foreach (var panel in mods.SelectMany(m => PanelLibrary.PanelsNamedIn(m, CommandLine("-cslXml"))).Distinct())
            {
                PanelLibrary.Panel(panel);
                Log("for the mods: " + panel);
            }
            for (int i = 0; i < 3; i++) yield return null;
            LogTime("panels for the mod");
        }

        /// <summary>The first panel takes the longest: its pictures and code get loaded. One that nobody sees does that now.</summary>
        static void OpenHiddenPanels(Func<string, UIComponent> load)
        {
            foreach (var name in new[] { "HotelWorldInfoPanel", "CitizenWorldInfoPanel" })
                try
                {
                    var hidden = load("game:hidden/" + name);
                    if (hidden != null) UnityEngine.Object.DestroyImmediate(hidden.gameObject);
                }
                catch (Exception e)
                {
                    Log("not prepared " + name + ": " + e.Message);
                }
        }

        /// <summary>Waits, with little work for the computer, until the file is there.</summary>
        static IEnumerable WaitFor(string file)
        {
            int sync = QualitySettings.vSyncCount;
            int rate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            while (!File.Exists(file)) yield return null;
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = rate;
        }

        /// <summary>Tells the mod that a city is loaded. The game says before that it is about to: mods that must change what the managers made hear
        /// it then.</summary>
        static void LoadLevel(Func<string, UIComponent> load)
        {
            GameScreen.SetScene("Game");
            try
            {
                var handler = Get<Delegate>(Singleton<LoadingManager>.instance, "m_levelPreLoaded");
                if (handler != null) handler.DynamicInvoke();
            }
            catch (Exception e)
            {
                Log("the level pre-load event failed: " + (e.InnerException ?? e).Message);
            }
            load("run:level");
        }

        // ---------------------------------------------------------------- the panel

        static IEnumerable UntilError(IEnumerator steps)
        {
            while (true)
            {
                try
                {
                    if (!steps.MoveNext()) yield break;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    yield break;
                }
                yield return steps.Current;
            }
        }

        /// <summary>A panel of the mod that can be made without data of its own.</summary>
        static IEnumerable OpenModPanel(UIView view, string type)
        {
            var panel = OpenClass(view, type);
            yield return panel;
            for (int i = 0; i < 10; i++) yield return null;
            if (panel == null) yield break;
            // some windows hide themselves when they start
            panel.isVisible = true;
            panel.BringToFront();
        }

        static IEnumerable OpenGamePanel(Func<string, UIComponent> load, Dictionary<string, string> args)
        {
            args.TryGetValue("panel", out var name);
            args.TryGetValue("variant", out var variant);
            var target = MakeTarget(name, variant);
            if (name == "CitizenWorldInfoPanel" && target.Citizen == Samples.Tourist) name = "TouristWorldInfoPanel";
            var ui = PanelLibrary.Panel(name);
            if (ui == null) yield break;
            LogTime("panel made");
            for (int i = 0; i < 3; i++) yield return null;      // the panel's own Start runs here
            if (HasMod)
            {
                LoadLevel(load);
                if (target.Citizen != 0) Samples.Step(target.Citizen);
                // what the mod made when the city loaded runs its Start before the panel looks at the target
                for (int i = 0; i < 31; i++) yield return null;
                LogTime("city loaded for the mod");
            }
            AddMissingParts(ui);
            BeforePanelOpens(args);

            var info = ui.GetComponents<MonoBehaviour>().OfType<WorldInfoPanel>().FirstOrDefault();
            bool lookAgain = info != null && !Show(info, target, true);
            if (lookAgain)
            {
                // a mod's first look at the target can fail while its own panels are still being made, the game then shows it again on the next click
                for (int i = 0; i < 2; i++) yield return null;
                Show(info, target, false);
            }
            Present(name, ui);
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                ui.relativePosition = new Vector3(100f, 60f);
            }

            if (args.ContainsKey("crawl"))
                foreach (var step in PanelTests.Crawl(ui)) yield return step;
            if (args.TryGetValue("press", out var parts))
                foreach (var step in PanelTests.Press(ui, parts)) yield return step;
            if (lookAgain)
            {
                LetModsLookAgain(info.GetType().Name);
                for (int i = 0; i < 5; i++) yield return null;
            }
            AfterPanelOpened(args, ui);
            yield return ui;
            LogTime("done");
        }

        static InstanceID MakeTarget(string panel, string variant)
        {
            try
            {
                return Variants.Make(panel, variant);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return InstanceID.Empty;
            }
        }

        /// <summary>The copy of this panel for a tourist's car has no hotel line, which the game's code does expect.</summary>
        static void AddMissingParts(UIComponent ui)
        {
            foreach (var panel in ui.GetComponentsInChildren<TouristWorldInfoPanel>(true))
            {
                AddIfMissing<UIButton>(panel, "m_Hotel");
                AddIfMissing<UILabel>(panel, "m_StayAt");
            }
        }

        static void AddIfMissing<T>(TouristWorldInfoPanel panel, string name) where T : UIComponent
        {
            var field = Field(typeof(TouristWorldInfoPanel), name);
            if (field.GetValue(panel) as UIComponent) return;
            var part = panel.component.AddUIComponent<T>();
            part.size = Vector2.zero;
            part.opacity = 0f;
            field.SetValue(panel, part);
        }

        /// <summary>Lets the game show its info panel on this target. Answers whether that went well.</summary>
        static bool Show(WorldInfoPanel info, InstanceID target, bool first)
        {
            try
            {
                var show = typeof(WorldInfoPanel).GetMethods(All).First(m => m.Name == "Show" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                show.MakeGenericMethod(info.GetType()).Invoke(null, new object[] { Vector3.zero, target });
                return true;
            }
            catch (Exception e)
            {
                var error = e.InnerException ?? e;
                if (first) Log("first show failed: " + error.GetType().Name);
                else Debug.LogException(error);
                return false;
            }
        }

        static void Present(string name, UIComponent ui)
        {
            try
            {
                ui.isVisible = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e.InnerException ?? e);
            }
            PanelStart.CityLoaded(ui);
            PanelContents.Fill(name, ui);
            ui.opacity = 1f;
            ui.BringToFront();
            StayOpen.Keep(name, ui);
        }

        /// <summary>A mod that was not ready for the first look at the target gets another one after the panel is open, as when someone clicks it
        /// again.
        /// The mod's own static handlers are called directly: the game's patched method still fails from here, for a reason that was not
        /// found.</summary>
        static void LetModsLookAgain(string panel)
        {
            var notMods = new[] { "Assembly-CSharp", "Unity", "Colossal", "0Harmony", "System", "mscorlib" };
            var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.GlobalAssemblyCache && !notMods.Any(n => a.FullName.StartsWith(n)));
            foreach (var type in assemblies.SelectMany(a => TypesOf(a)).Where(t => t.Name.EndsWith(panel)))
            {
                var handler = type.GetMethod("OnSetTarget", All, null, Type.EmptyTypes, null);
                if (handler == null) continue;
                try
                {
                    handler.Invoke(null, null);
                    Log("second look done: " + type.Name);
                }
                catch (Exception e)
                {
                    Log("second look failed: " + (e.InnerException ?? e).GetType().Name);
                }
            }
        }

        static Type[] TypesOf(System.Reflection.Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (System.Reflection.ReflectionTypeLoadException)
            {
                return Type.EmptyTypes;      // a mod with parts for other mods that are not here
            }
        }
    }
}
