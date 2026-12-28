#if CSL_PRESENT
using System;
using ICities;

namespace CSLHarness
{
    /// <summary>
    /// The mods that the command line names, run by a scenario the way the game runs them:
    ///   -cslMod mod.dll       the mod to load
    ///   -cslAlsoMod a|b       more mods that are loaded next to it
    ///   -cslRun               the whole mods, not only their classes: what they do when they are switched on and when a city is loaded
    /// </summary>
    public class ModSession
    {
        private readonly UIEnvironment env;
        private readonly ModHost host;
        private readonly Action<string> report;
        private readonly ExtraMods others = new ExtraMods();

        /// <param name="report">Gets each error.</param>
        public ModSession(UIEnvironment env, ModHost host, Action<string> report)
        {
            this.env = env;
            this.host = host;
            this.report = report;
        }

        /// <summary>True from the moment that the panel is there and the mods hear that the city is loaded.</summary>
        public bool IsLevelReady { get; private set; }

        /// <summary>Returns false when the first mod did not load.</summary>
        public bool Load()
        {
            string mod = CommandLine.Text("-cslMod");
            bool loaded = mod == null || host.Load(mod);
            Report(others.Load(env, CommandLine.Text("-cslAlsoMod")));
            return loaded;
        }

        /// <summary>Lets the scenario start the mods, when it has made what they need.</summary>
        /// <param name="afterLevelLoaded">Called when the mods have heard that the city is loaded. Can be null.</param>
        public void RunWithScenario(Action afterLevelLoaded)
        {
            if (!CommandLine.Has("-cslRun")) return;
            HarnessScenario.CityReady = Enable;
            HarnessScenario.LevelReady = delegate
            {
                IsLevelReady = true;
                host.SimulateLevelLoaded(LoadMode.LoadGame);
                others.SimulateLevelLoaded(LoadMode.LoadGame);
                if (afterLevelLoaded != null) afterLevelLoaded();
            };
        }

        private void Enable()
        {
            Report(host.Enable());
            Report(others.Enable());
            host.MakeSettings();
            others.MakeSettings();
        }

        private void Report(string error)
        {
            if (error != null) report(error);
        }
    }
}
#endif
