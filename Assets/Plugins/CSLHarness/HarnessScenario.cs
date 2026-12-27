#if CSL_PRESENT
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using ColossalFramework.UI;

namespace CSLHarness
{
    /// <summary>
    /// Runs a scenario DLL: a class CSLScenario.Scenario with
    ///   static IEnumerator Run(UIView view, Func&lt;string, UIComponent&gt; loadRole, string args)
    /// that fakes what a panel needs from the game and opens it. The last UIComponent it yields is the panel.
    /// </summary>
    public static class HarnessScenario
    {
        public static UIComponent Panel;
        public static string Error;

        /// <summary>Called when the scenario asks for "run:mod": the city and the list of panels are there, the panel is not open yet.</summary>
        public static Action CityReady;

        /// <summary>Called for "run:level": the panel and what it shows are there too, now the mod may know that the city is loaded.</summary>
        public static Action LevelReady;

        public static IEnumerator Run(UIEnvironment env, string dll, string xml, string args)
        {
            GameAssemblies.Hook();
            Panel = null;
            Error = null;
            IEnumerator scenario = null;

            // Started ahead of time: the panel to open comes later, in a file. The scenario can also wait for it itself, and prepare more.
            string order = HarnessBatch.Arg("-cslWait");
            Type waits = null;
            if (order != null)
            {
                try { waits = Assembly.Load(File.ReadAllBytes(dll)).GetType("CSLScenario.Scenario", false); } catch (Exception) { }
                if (waits == null || waits.GetField("Waits") == null)
                {
                    UnityEngine.Application.targetFrameRate = 30;
                    while (!File.Exists(order)) yield return null;
                    UnityEngine.Application.targetFrameRate = -1;
                    args = File.ReadAllText(order);
                }
            }

            try
            {
                Type type = waits ?? Assembly.Load(File.ReadAllBytes(dll)).GetType("CSLScenario.Scenario", true);
                Func<string, UIComponent> load = delegate(string role) { if (role == "run:mod") { if (CityReady != null) CityReady(); return null; } if (role == "run:level") { if (LevelReady != null) LevelReady(); return null; } return role.StartsWith("game:") ? GamePanelLoader.Load(env, Path.GetDirectoryName(xml), role.Substring(5)) : UIXmlLoader.Load(env, xml, role, true); };
                scenario = (IEnumerator)type.GetMethod("Run").Invoke(null, new object[] { env.View, load, args ?? "" });
            }
            catch (Exception e)
            {
                Fail("Scenario failed to start: " + e);
            }

            while (scenario != null)
            {
                try
                {
                    if (!scenario.MoveNext()) break;
                }
                catch (Exception e)
                {
                    Fail("Scenario threw: " + e);
                    break;
                }
                if (scenario.Current is UIComponent) Panel = (UIComponent)scenario.Current;
                yield return null;
            }
        }

        private static void Fail(string message)
        {
            Error = message;
            HarnessLog.Add(message);
        }
    }
}
#endif
