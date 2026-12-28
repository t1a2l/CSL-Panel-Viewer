#if CSL_PRESENT
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// Runs a scenario DLL: a class CSLScenario.Scenario with
    ///   static IEnumerator Run(UIView view, Func&lt;string, UIComponent&gt; load, string args)
    /// that fakes what a panel needs from the game and opens it. The last UIComponent it yields is the panel.
    /// </summary>
    public static class HarnessScenario
    {
        private const string GamePanel = "game:";

        public static UIComponent Panel { get; private set; }
        public static string Error { get; private set; }

        /// <summary>Called when the scenario asks for "run:mod": the city and the list of panels are there, the panel is not open yet.</summary>
        public static Action CityReady;

        /// <summary>Called for "run:level": the panel and what it shows are there too, now the mod may know that the city is loaded.</summary>
        public static Action LevelReady;

        /// <summary>Uses -cslScenario, -cslXml and -cslScenarioArgs.</summary>
        public static IEnumerator RunFromCommandLine(UIEnvironment env)
        {
            string args = CommandLine.Text("-cslScenarioArgs");
            return Run(env, CommandLine.Text("-cslScenario"), CommandLine.Text("-cslXml"), args);
        }

        public static IEnumerator Run(UIEnvironment env, string dll, string xml, string args)
        {
            GameAssemblies.Hook();
            Panel = null;
            Error = null;

            Type type = null;
            Exception problem = null;
            try
            {
                type = Assembly.Load(File.ReadAllBytes(dll)).GetType("CSLScenario.Scenario", true);
            }
            catch (Exception e)
            {
                problem = e;
            }

            // Started ahead of time: the panel to open comes later, in a file. A scenario with a field "Waits" waits for it itself,
            // and prepares more until then.
            string order = CommandLine.Text("-cslWait");
            bool waitsItself = type != null && type.GetField("Waits") != null;
            if (order != null && !waitsItself)
            {
                Application.targetFrameRate = 30;
                while (!File.Exists(order)) yield return null;
                Application.targetFrameRate = -1;
                args = File.ReadAllText(order);
            }

            IEnumerator scenario = problem == null ? Start(type, env, xml, args, out problem) : null;
            if (problem != null) Fail("Scenario failed to start: " + problem);
            while (scenario != null && MoveNext(scenario))
            {
                UIComponent made = scenario.Current as UIComponent;
                if (made != null) Panel = made;
                yield return null;
            }
        }

        private static IEnumerator Start(Type type, UIEnvironment env, string xml, string args, out Exception problem)
        {
            problem = null;
            try
            {
                Func<string, UIComponent> load = delegate (string role) { return Load(env, xml, role); };
                return (IEnumerator)type.GetMethod("Run").Invoke(null, new object[] { env.View, load, args ?? "" });
            }
            catch (Exception e)
            {
                problem = e;
                return null;
            }
        }

        private static bool MoveNext(IEnumerator scenario)
        {
            try
            {
                return scenario.MoveNext();
            }
            catch (Exception e)
            {
                Fail("Scenario threw: " + e);
                return false;
            }
        }

        /// <summary>What a scenario can ask for: one of the game's own panels ("game:Name"), a role in ui.xml, or to run the mod.</summary>
        private static UIComponent Load(UIEnvironment env, string xml, string role)
        {
            switch (role)
            {
                case "run:mod":
                    if (CityReady != null) CityReady();
                    return null;
                case "run:level":
                    if (LevelReady != null) LevelReady();
                    return null;
            }
            if (role.StartsWith(GamePanel)) return GamePanelLoader.Load(env, Path.GetDirectoryName(xml), role.Substring(GamePanel.Length));
            return UIXmlLoader.Load(env, xml, role, true);
        }

        private static void Fail(string message)
        {
            Error = message;
            HarnessLog.Add(message);
        }
    }
}
#endif
