#if CSL_PRESENT
using System.Collections.Generic;
using ICities;

namespace CSLHarness
{
    /// <summary>
    /// More mods next to the first one, each in a host of its own: the game runs all mods that are switched on in the same session.
    /// </summary>
    public class ExtraMods
    {
        private readonly List<ModHost> hosts = new List<ModHost>();

        /// <summary>Paths of the mods, separated by |. Returns what went wrong, or null.</summary>
        public string Load(UIEnvironment env, string paths)
        {
            if (string.IsNullOrEmpty(paths)) return null;
            string problems = null;
            foreach (string path in paths.Split('|'))
            {
                if (path.Length == 0) continue;
                ModHost host = new ModHost(env);
                if (host.Load(path)) hosts.Add(host);
                else problems = Join(problems, "A mod did not load: " + path);
            }
            return problems;
        }

        /// <summary>Returns what went wrong, or null.</summary>
        public string Enable()
        {
            string problems = null;
            foreach (ModHost host in hosts) problems = Join(problems, host.Enable());
            return problems;
        }

        public void MakeSettings()
        {
            foreach (ModHost host in hosts) host.MakeSettings();
        }

        public void SimulateLevelLoaded(LoadMode mode)
        {
            foreach (ModHost host in hosts) host.SimulateLevelLoaded(mode);
        }

        private static string Join(string problems, string next)
        {
            if (next == null) return problems;
            return problems == null ? next : problems + "\n" + next;
        }
    }
}
#endif
