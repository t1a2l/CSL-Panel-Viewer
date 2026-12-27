#if CSL_PRESENT
using System;
using System.IO;
using ICities;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Creates the harness automatically when you press Play, in any scene.</summary>
    public static class HarnessBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Prepare()
        {
            GameSetup.PrepareStatics();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Init()
        {
            if (UnityEngine.Object.FindObjectOfType<HarnessApp>() != null) return;
            GameObject go = new GameObject("CSL UI Harness");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<HarnessApp>();
        }
    }

    /// <summary>IMGUI toolbar that drives the UIEnvironment and the ModHost.</summary>
    public class HarnessApp : MonoBehaviour
    {
        private const string PrefPath = "CSLHarness.ModPath";

        private static readonly string[] BackdropNames = { "Slate", "Sky", "Grass", "Light" };
        private static readonly Color[] Backdrops =
        {
            new Color(0.13f, 0.15f, 0.19f),
            new Color(0.45f, 0.65f, 0.85f),
            new Color(0.30f, 0.45f, 0.25f),
            new Color(0.85f, 0.86f, 0.88f)
        };

        private UIEnvironment env;
        private ModHost host;
        private readonly ExtraMods others = new ExtraMods();
        private bool ready;
        private bool renderLogged;

        private string modPath = "";
        private bool autoReload = true;
        private bool showLog = true;
        private bool stubsOn = true;
        private int backdropIndex;
        private LoadMode loadMode = LoadMode.NewGame;
        private string uiXmlPath;

        private DateTime lastWrite;
        private float nextPoll;
        private Vector2 logScroll;
        private int lastLogVersion = -1;

        public void Awake()
        {
            Application.logMessageReceived += OnUnityLog;
            GameSetup.PrepareStatics();
            GameSetup.WriteApiDump();
            try
            {
                env = gameObject.AddComponent<UIEnvironment>();
                env.Build();
                env.SetStubsVisible(stubsOn);
                host = new ModHost(env);
                ready = true;
            }
            catch (Exception e)
            {
                HarnessLog.Add("Harness failed to start: " + e);
            }
        }

        public void Start()
        {
            #if UNITY_EDITOR
            if (HarnessLive.On)
            {
                if (ready) StartCoroutine(RunLive());
                else HarnessLive.Status = "The harness failed to start, see the Console.";
                return;
            }
            #endif

            if (Standalone)
            {
                if (ready) StartCoroutine(RunStandalone());
                else WriteStatus("error");
                return;
            }

            if (HarnessBatch.Active)
            {
                if (ready)
                {
                    HarnessBatch.Begin(gameObject, env, host);
                }
                #if UNITY_EDITOR
                else
                {
                    UnityEditor.EditorApplication.Exit(1);
                }
                #endif
                return;
            }

            modPath = PlayerPrefs.GetString(PrefPath, "");
            if (ready && File.Exists(modPath)) LoadMod();
        }

        // ------------------------------------------------------------------ view inside the standalone program
        //   -cslStatus file   turns it on. First line: ready or error, then the errors. Written again when there are more.
        //   other arguments as in HarnessBatch

        // Windows does not give the keyboard to a window inside another program's window when it is clicked, the list would keep it.
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);

        private static void TakeKeyboard()
        {
            long parent;
            if (!long.TryParse(HarnessBatch.Arg("-parentHWND"), out parent)) return;
            SetFocus(new IntPtr(parent));       // the program passes it on to this window, and knows that the panel is in use
        }

        private static bool Standalone { get { return HarnessBatch.Has("-cslStatus"); } }

        private readonly System.Collections.Generic.List<string> errors = new System.Collections.Generic.List<string>();
        private bool errorsChanged, shown;

        private System.Collections.IEnumerator RunStandalone()
        {
            // Until the panel is there this view is behind the old one, and Windows slows the pictures of a covered window down.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            env.SetStubsVisible(false);
            yield return null;
            string mod = HarnessBatch.Arg("-cslMod");
            if (mod != null && !host.Load(mod)) AddError("The mod did not load: " + string.Join("\n", HarnessLog.Snapshot()));
            string more = others.Load(env, HarnessBatch.Arg("-cslAlsoMod"));
            if (more != null) AddError(more);
            if (HarnessBatch.Has("-cslRun"))
            {
                // the whole mod, as in the game: its patches, and what it does when a city is loaded
                HarnessScenario.CityReady = delegate
                {
                    string error = host.Enable();
                    if (error != null) AddError(error);
                    error = others.Enable();
                    if (error != null) AddError(error);
                    host.MakeSettings();
                    others.MakeSettings();
                };
                HarnessScenario.LevelReady = delegate
                {
                    levelReady = true;
                    host.SimulateLevelLoaded(LoadMode.LoadGame);
                    others.SimulateLevelLoaded(LoadMode.LoadGame);
                    foreach (string line in HarnessLog.Snapshot()) if (line.Contains(" threw: ")) AddError(line);
                };
            }
            yield return StartCoroutine(HarnessScenario.Run(env, HarnessBatch.Arg("-cslScenario"), HarnessBatch.Arg("-cslXml"), HarnessBatch.Arg("-cslScenarioArgs")));
            if (HarnessScenario.Error != null) AddError(HarnessScenario.Error);
            for (int i = 0; i < 5; i++) yield return null;
            Fit(HarnessScenario.Panel);
            for (int i = 0; i < 2; i++) yield return null;
            if (HarnessScenario.Panel != null) HarnessLog.Add("fit: window " + Screen.width + "x" + Screen.height + " camera " + env.View.uiCamera.pixelWidth + "x" + env.View.uiCamera.pixelHeight + " view " + env.View.fixedHeight + " " + env.View.GetScreenResolution() + " panel " + HarnessScenario.Panel.size + " at " + HarnessScenario.Panel.relativePosition);
            shown = true;
            Application.targetFrameRate = 60;
            WriteStatus(HarnessScenario.Panel == null ? "error" : "ready");
        }

        /// <summary>Shows the whole panel: the view gets smaller when the panel is higher or wider than the window.</summary>
        private void Fit(ColossalFramework.UI.UIComponent panel)
        {
            fitted = panel;
            fittedScreen = new Vector2(Screen.width, Screen.height);
            if (panel == null) return;
            float height = Mathf.Max(Screen.height, panel.height + 40f, (panel.width + 40f) * Screen.height / Mathf.Max(1, Screen.width));
            // by default the view is as large as the window, whatever its height says
            System.Reflection.FieldInfo keep = typeof(ColossalFramework.UI.UIView).GetField("m_PreserveSizes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (keep != null) keep.SetValue(env.View, false);
            env.View.fixedHeight = Mathf.CeilToInt(height);
            float width = height * Screen.width / Mathf.Max(1, Screen.height);
            panel.relativePosition = new Vector3(Mathf.Round(Mathf.Max(20f, (width - panel.width) / 2f)), Mathf.Round(Mathf.Max(20f, (height - panel.height) / 3f)));
        }

        private ColossalFramework.UI.UIComponent fitted;
        private Vector2 fittedScreen;

        private int lastErrorFrame = -1;
        private void AddError(string text)
        {
            if (errors.Count >= 30 || errors.Contains(text)) return;
            errors.Add(text);
            lastErrorFrame = Time.frameCount;
            errorsChanged = true;
        }

        private void WriteStatus(string state)
        {
            errorsChanged = false;
            try { File.WriteAllText(HarnessBatch.Arg("-cslStatus"), state + "\n" + string.Join("\n\n", errors.ToArray())); }
            catch (IOException) { errorsChanged = true; }   // being read, next time
        }

        #if UNITY_EDITOR
        private System.Collections.IEnumerator RunLive()
        {
            showLog = false;
            stubsOn = false;
            env.SetStubsVisible(false);
            LiveSettings settings = HarnessLive.Load();
            modPath = settings.Mod.ModDll;
            autoReload = false;     // the watcher restarts play mode instead
            yield return null;

            if (!host.Load(modPath))
            {
                HarnessLive.Status = "The mod did not load, see the log.";
                showLog = true;
                yield break;
            }

            yield return StartCoroutine(HarnessScenario.Run(env, settings.Mod.ScenarioDll, settings.UiXml, settings.ScenarioArgs));
            for (int i = 0; i < 10; i++) yield return null;

            showLog = HarnessScenario.Error != null;
            HarnessLive.Status = HarnessScenario.Error != null ? "The panel threw an error, see the log." : "Updated at " + DateTime.Now.ToString("HH:mm:ss") + ". Waiting for changes.";
            Debug.Log("[Harness] Live view shown: " + HarnessLive.Status);
            if (HarnessBatch.Active) HarnessBatch.Capture(env, Path.GetFullPath(HarnessBatch.Arg("-cslOut")), HarnessScenario.Panel);
        }

        private void DrawLive(float w, float h)
        {
            GUI.Box(new Rect(0, h - 26, w, 26), "Live view: " + HarnessLive.Status);
            string errors = HarnessLive.Errors;
            if (errors.Length == 0) return;
            GUI.color = new Color(1f, 0.6f, 0.6f);
            GUI.skin.box.wordWrap = true;
            float height = GUI.skin.box.CalcHeight(new GUIContent(errors), w);
            GUI.Box(new Rect(0, h - 28 - height, w, height), errors);
            GUI.color = Color.white;
        }
        #endif

        public void OnDestroy()
        {
            Application.logMessageReceived -= OnUnityLog;
        }

        private bool levelReady;

        void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            // A text that the game has no translation for is worth knowing, but only for the panel that is opened, not for the others that are made for the mod.
            if (!levelReady && HarnessBatch.Has("-cslRun") && condition.Contains("was not found in the localization files")) return;
            if (condition.StartsWith("[Harness]")) return;
            if (condition.StartsWith("FileNotFoundException") && condition.Contains(Directory.GetCurrentDirectory()))    // the settings file of a mod, which is not there the first time: that is every time here
            {
                if (lastErrorFrame == Time.frameCount && errors.Count > 0) errors.RemoveAt(errors.Count - 1);      // and what the mod said about it just before
                return;
            }
            if (condition.StartsWith("UI Template ") && condition.EndsWith(" is colliding")) return;    // the game's panels bring their own copy of a template, which does no harm
            if (type == LogType.Error || type == LogType.Exception) AddError(condition + "\n" + stackTrace.Trim());
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Warning)
                HarnessLog.Push(type + ": " + condition);
        }

        public void Update()
        {
            if (shown && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))) TakeKeyboard();
            if (ready && !renderLogged && Time.unscaledTime > 1f)
            {
                renderLogged = true;
                env.LogRenderState();
            }

            if (Standalone)
            {
                if (fitted != null && fittedScreen != new Vector2(Screen.width, Screen.height)) Fit(fitted);
                if (shown && errorsChanged) WriteStatus(HarnessScenario.Panel == null ? "error" : "ready");
                return;
            }

            if (!ready || HarnessBatch.Active || !autoReload || !host.IsLoaded || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;

            try
            {
                DateTime stamp = File.GetLastWriteTimeUtc(host.CurrentPath);
                if (stamp != lastWrite)
                {
                    // Give the compiler a moment to finish writing the file.
                    if ((DateTime.UtcNow - stamp).TotalSeconds < 1.0) return;
                    HarnessLog.Add("DLL changed on disk, reloading...");
                    ReloadMod();
                }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ actions

        public void LoadMod()
        {
            PlayerPrefs.SetString(PrefPath, modPath);
            if (host.Load(modPath)) lastWrite = File.GetLastWriteTimeUtc(modPath);
        }

        public void ReloadMod()
        {
            if (host.Reload()) lastWrite = File.GetLastWriteTimeUtc(host.CurrentPath);
            else lastWrite = DateTime.MinValue;
        }

        public void CycleLoadMode()
        {
            Array values = Enum.GetValues(typeof(LoadMode));
            int index = Array.IndexOf(values, loadMode);
            loadMode = (LoadMode)values.GetValue((index + 1) % values.Length);
        }

        // ------------------------------------------------------------------ IMGUI

        public void OnGUI()
        {
            if (!ready)
            {
                GUI.Label(new Rect(10, 10, 900, 60), "CSL harness failed to start. See the Console / log for details.");
                return;
            }

            if (Standalone) return;
            float s = Mathf.Clamp(Screen.height / 900f, 1f, 2.5f);
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), Vector2.zero);
            float w = Screen.width / s;
            float h = Screen.height / s;

            #if UNITY_EDITOR
            if (HarnessLive.On)
            {
                DrawLive(w, h);
                if (showLog) DrawLog(w, h - 28);
                return;
            }
            #endif

            GUILayout.BeginArea(new Rect(0, 0, w, 64), GUI.skin.box);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Mod DLL", GUILayout.Width(60));
            modPath = GUILayout.TextField(modPath, GUILayout.ExpandWidth(true), GUILayout.MinWidth(240));

            #if UNITY_EDITOR
                if (GUILayout.Button("Browse", GUILayout.Width(70)))
                {
                    string picked = UnityEditor.EditorUtility.OpenFilePanel("Select mod DLL", SafeDir(modPath), "dll");
                    if (!string.IsNullOrEmpty(picked)) modPath = picked;
                }
            #endif
            
            if (GUILayout.Button("Load", GUILayout.Width(60))) 
            { 
                LoadMod(); 
            }

            GUI.enabled = host.IsLoaded;

            if (GUILayout.Button("Reload", GUILayout.Width(70))) 
            { 
                ReloadMod(); 
            }

            if (GUILayout.Button("Load UI XML", GUILayout.Width(100)))
            {
                LoadUIXml();
            }

            GUI.enabled = true;
            autoReload = GUILayout.Toggle(autoReload, "Auto-reload", GUILayout.Width(100));
            string name = host.ModName;
            GUILayout.Label(host.IsLoaded ? (name ?? "(no IUserMod)") : "(no mod loaded)", GUILayout.Width(220));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.enabled = host.IsLoaded;
            if (GUILayout.Button("Settings UI", GUILayout.Width(95))) host.ShowSettings();
            if (GUILayout.Button("Helper: " + (host.UseGameHelper ? "Game" : "Harness"), GUILayout.Width(120)))
            { 
                host.UseGameHelper = !host.UseGameHelper; 
            }
            if (GUILayout.Button("Mode: " + loadMode, GUILayout.Width(150))) 
            { 
                CycleLoadMode(); 
            }
            if (GUILayout.Button("Level loaded", GUILayout.Width(100)))
            {
                host.SimulateLevelLoaded(loadMode);
            }
            if (GUILayout.Button("Level unloading", GUILayout.Width(110))) 
            { 
                host.SimulateLevelUnloading(); 
            }

            GUI.enabled = true;

            if (GUILayout.Button("Sample panel", GUILayout.Width(100))) 
            { 
                SampleModPanel.Spawn(); 
            }
            if (GUILayout.Button("Clear UI", GUILayout.Width(75))) 
            { 
                env.ClearUI(); 
            }

            bool newStubs = GUILayout.Toggle(stubsOn, "Game stubs", GUILayout.Width(90));
            if (newStubs != stubsOn)
            {
                stubsOn = newStubs;
                env.SetStubsVisible(stubsOn);
            }

            if (GUILayout.Button("Backdrop: " + BackdropNames[backdropIndex], GUILayout.Width(130)))
            {
                backdropIndex = (backdropIndex + 1) % Backdrops.Length;
                env.Backdrop = Backdrops[backdropIndex];
            }

            showLog = GUILayout.Toggle(showLog, "Log", GUILayout.Width(50));
            GUILayout.EndHorizontal();

            GUILayout.EndArea();

            if (showLog) DrawLog(w, h);
        }

        public void DrawLog(float w, float h)
        {
            const float logHeight = 150f;
            GUILayout.BeginArea(new Rect(0, h - logHeight, w, logHeight), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Log");

            if (GUILayout.Button("Clear", GUILayout.Width(60))) 
            { 
                HarnessLog.Clear(); 
            }

            GUILayout.EndHorizontal();

            logScroll = GUILayout.BeginScrollView(logScroll);

            foreach (string line in HarnessLog.Snapshot())
            { 
                GUILayout.Label(line); 
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (HarnessLog.Version != lastLogVersion)
            {
                lastLogVersion = HarnessLog.Version;
                logScroll.y = float.MaxValue; // stick to the newest line
            }
        }

        public static string SafeDir(string path)
        {
            try
            {
                string dir = string.IsNullOrEmpty(path) ? "" : Path.GetDirectoryName(path);
                return dir ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        private void LoadUIXml()
        {
            string path = uiXmlPath;

            #if UNITY_EDITOR
                path = UnityEditor.EditorUtility.OpenFilePanel("Select exported UI XML", string.IsNullOrEmpty(path) ? Application.dataPath : path, "xml");
            #endif

            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
            {
                return;
            }

            uiXmlPath = path;

            if (env == null)
            {
                HarnessLog.Add("UI environment is not ready.");
                return;
            }

            try
            {
                env.ClearUI();

                UIXmlLoader.Load(env, path);

                HarnessLog.Add("Loaded UI XML: " + path);
            }
            catch (Exception e)
            {
                HarnessLog.Add("UI XML load failed: " + e.Message);
                Debug.LogException(e);
            }
        }
    }
}
#endif
