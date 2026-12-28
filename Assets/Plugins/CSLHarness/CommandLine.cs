#if CSL_PRESENT
using System;
using System.Globalization;

namespace CSLHarness
{
    /// <summary>The arguments that the viewer was started with. HarnessBatch and StandaloneView list them.</summary>
    public static class CommandLine
    {
        public static bool Has(string name)
        {
            return Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;
        }

        /// <summary>What follows after the name, or null.</summary>
        public static string Text(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static int Number(string name, int fallback)
        {
            int number;
            bool isNumber = int.TryParse(Text(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
            return isNumber && number > 0 ? number : fallback;
        }
    }
}
#endif
