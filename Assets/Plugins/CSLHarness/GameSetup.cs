#if CSL_PRESENT
using System;
using System.IO;
using System.Reflection;
using ColossalFramework.IO;

namespace CSLHarness
{
    /// <summary>Prepares the game's libraries before anything uses them.</summary>
    public static class GameSetup
    {
        private static bool done;

        /// <summary>The game's Cities_Data folder.</summary>
        public static string GameRoot
        {
            get
            {
                string managed = GameAssemblies.ManagedPath;
                if (string.IsNullOrEmpty(managed))
                    throw new InvalidOperationException("CSL Harness: select the game's Cities_Data/Managed folder in CSL Harness > Setup.");
                bool isManaged = managed.EndsWith("Managed", StringComparison.OrdinalIgnoreCase);
                return isManaged ? Path.GetFullPath(Path.Combine(managed, "..")) : managed;
            }
        }

        public static void Prepare()
        {
            if (done) return;
            done = true;
            GamePatches.Install();
            UserFiles.Redirect();
            LeaveEditorMode();
        }

        /// <summary>The game's code looks for its files in other places when it takes the program for the Unity editor.</summary>
        private static void LeaveEditorMode()
        {
            try
            {
                if (!CallEditorSetters()) HarnessLog.Add("No editor-flag setter found on DataLocation; see HarnessApiDump.txt.");
            }
            catch (Exception e)
            {
                Exception cause = e is TargetInvocationException ? e.InnerException ?? e : e;
                HarnessLog.Add("Editor-flag setup failed: " + cause.GetType().Name + ": " + cause.Message);
            }
        }

        /// <summary>The name differs between versions of the game. It is a method with one bool, which can also belong to a property.</summary>
        private static bool CallEditorSetters()
        {
            bool found = false;
            foreach (MethodInfo method in typeof(DataLocation).GetMethods(Members.OfClass))
            {
                ParameterInfo[] parameters = method.GetParameters();
                bool isSetter = method.Name.IndexOf("editor", StringComparison.OrdinalIgnoreCase) >= 0
                    && parameters.Length == 1 && parameters[0].ParameterType == typeof(bool);
                if (!isSetter) continue;
                method.Invoke(null, new object[] { false });
                HarnessLog.Add("DataLocation." + method.Name + "(false) called.");
                found = true;
            }
            return found;
        }
    }
}
#endif
