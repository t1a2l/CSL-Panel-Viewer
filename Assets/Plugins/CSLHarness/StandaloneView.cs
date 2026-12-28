#if CSL_PRESENT
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using ColossalFramework.UI;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>
    /// The view inside the window of the program. Command line:
    ///   -cslStatus file       turns it on. The first line of the file is "ready" or "error", then come the errors.
    ///                         It is written again when there are more.
    ///   -parentHWND number    the part of the program's window that this view is in
    ///   -cslWait file         start ahead of time, and open the panel when this file with the scenario's arguments is there
    ///   and those of <see cref="ModSession"/>, and -cslScenario, -cslXml and -cslScenarioArgs of <see cref="HarnessBatch"/>
    /// </summary>
    public sealed class StandaloneView : MonoBehaviour
    {
        private const int MostErrors = 30;
        private const float Margin = 20f;       // around the panel, in pixels of the UI

        private readonly List<string> errors = new List<string>();
        private int lastErrorFrame = -1;
        private bool errorsChanged;
        private bool isShown;

        private UIEnvironment env;
        private ModSession mods;
        private UIComponent panel;
        private bool isFitted;
        private Vector2 fittedScreen;

        public static bool Active { get { return CommandLine.Has("-cslStatus"); } }

        public void Begin(UIEnvironment environment, ModHost host)
        {
            env = environment;
            mods = new ModSession(env, host, AddError);
            StartCoroutine(Run());
        }

        /// <summary>For when the UI could not be built at all.</summary>
        public void Fail()
        {
            WriteStatus("error");
        }

        private IEnumerator Run()
        {
            // Until the panel is there this view is behind the old one, and Windows slows the pictures of a covered window down.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            env.SetStubsVisible(false);
            yield return null;

            if (!mods.Load()) AddError("The mod did not load: " + string.Join("\n", HarnessLog.Snapshot()));
            mods.RunWithScenario(AddErrorsOfMods);
            yield return StartCoroutine(HarnessScenario.RunFromCommandLine(env));
            if (HarnessScenario.Error != null) AddError(HarnessScenario.Error);
            panel = HarnessScenario.Panel;

            // The panel gets its size first, then the view has to follow it.
            for (int i = 0; i < 5; i++) yield return null;
            if (panel != null) FitPanel();
            for (int i = 0; i < 2; i++) yield return null;
            isShown = true;
            Application.targetFrameRate = 60;
            WriteStatus();
        }

        public void Update()
        {
            if (isShown && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))) TakeKeyboard();
            if (panel != null && isFitted && fittedScreen != new Vector2(Screen.width, Screen.height)) FitPanel();
            if (isShown && errorsChanged) WriteStatus();
        }

        // ------------------------------------------------------------------ size

        /// <summary>Shows the whole panel: the view gets smaller when the panel is higher or wider than the window.</summary>
        private void FitPanel()
        {
            isFitted = true;
            fittedScreen = new Vector2(Screen.width, Screen.height);
            float shape = (float)Screen.width / Mathf.Max(1, Screen.height);
            float heightForWidth = (panel.width + 2f * Margin) * Screen.height / Mathf.Max(1, Screen.width);
            float height = Mathf.Max(Screen.height, panel.height + 2f * Margin, heightForWidth);

            // By default the view is as large as the window, whatever its height says.
            FieldInfo preserveSizes = Members.Field(typeof(UIView), "m_PreserveSizes");
            if (preserveSizes != null) preserveSizes.SetValue(env.View, false);
            env.View.fixedHeight = Mathf.CeilToInt(height);

            float left = Mathf.Max(Margin, (height * shape - panel.width) / 2f);
            float top = Mathf.Max(Margin, (height - panel.height) / 3f);
            panel.relativePosition = new Vector3(Mathf.Round(left), Mathf.Round(top));
        }

        // ------------------------------------------------------------------ keyboard

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr window);

        /// <summary>
        /// Windows does not give the keyboard to a window inside another program's window when it is clicked. The program passes it on
        /// to this view, and knows that the panel is in use.
        /// </summary>
        private static void TakeKeyboard()
        {
            long parent;
            if (long.TryParse(CommandLine.Text("-parentHWND"), out parent)) SetFocus(new IntPtr(parent));
        }

        // ------------------------------------------------------------------ errors

        /// <summary>Collects the errors in Unity's log. Returns false for a message that is normal here and can be ignored.</summary>
        public bool Accept(string message, string stackTrace, LogType type)
        {
            // A text that the game has no translation for is worth knowing, but only for the panel that is opened,
            // not for the others that are made for the mod.
            bool isOtherPanel = CommandLine.Has("-cslRun") && (mods == null || !mods.IsLevelReady);
            if (isOtherPanel && message.Contains("was not found in the localization files")) return false;

            // The settings file of a mod is not there the first time, and that is every time here.
            if (message.StartsWith("FileNotFoundException") && message.Contains(Directory.GetCurrentDirectory()))
            {
                bool modLoggedItToo = lastErrorFrame == Time.frameCount && errors.Count > 0;
                if (modLoggedItToo) errors.RemoveAt(errors.Count - 1);
                return false;
            }

            // The game's panels bring their own copy of a template, which does no harm.
            if (message.StartsWith("UI Template ") && message.EndsWith(" is colliding")) return false;

            if (type == LogType.Error || type == LogType.Exception) AddError(message + "\n" + stackTrace.Trim());
            return true;
        }

        private void AddErrorsOfMods()
        {
            foreach (string line in HarnessLog.Snapshot())
            {
                if (line.Contains(" threw: ")) AddError(line);
            }
        }

        private void AddError(string text)
        {
            if (errors.Count >= MostErrors || errors.Contains(text)) return;
            errors.Add(text);
            lastErrorFrame = Time.frameCount;
            errorsChanged = true;
        }

        private void WriteStatus()
        {
            WriteStatus(panel == null ? "error" : "ready");
        }

        private void WriteStatus(string state)
        {
            errorsChanged = false;
            try
            {
                File.WriteAllText(CommandLine.Text("-cslStatus"), state + "\n" + string.Join("\n\n", errors.ToArray()));
            }
            catch (IOException)
            {
                errorsChanged = true;       // the program is reading it: try again in the next frame
            }
        }
    }
}
#endif
