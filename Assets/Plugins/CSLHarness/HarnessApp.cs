#if CSL_PRESENT
using System;
using System.Collections;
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
            GameSetup.Prepare();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Init()
        {
            if (UnityEngine.Object.FindObjectOfType<HarnessApp>() != null) return;
            GameObject harness = new GameObject("CSL UI Harness");
            UnityEngine.Object.DontDestroyOnLoad(harness);
            harness.AddComponent<HarnessApp>();
        }
    }

    /// <summary>
    /// Builds the UI and hands it to the mode that the command line asks for: the view inside the program, a picture, or the live view
    /// of the editor. Without one it shows a toolbar to load a mod and try it.
    /// </summary>
    public class HarnessApp : MonoBehaviour
    {
        private const string ModPathSetting = "CSLHarness.ModPath";
        private const float ToolbarHeight = 64f;
        private const float LogHeight = 150f;

        private static readonly string[] backdropNames = { "Slate", "Sky", "Grass", "Light" };

        private static readonly Color[] backdrops =
        {
            new Color(0.13f, 0.15f, 0.19f),
            new Color(0.45f, 0.65f, 0.85f),
            new Color(0.30f, 0.45f, 0.25f),
            new Color(0.85f, 0.86f, 0.88f)
        };

        private UIEnvironment env;
        private ModHost host;
        private StandaloneView standaloneView;
        private bool isReady;
        private bool isRenderStateLogged;

        // toolbar
        private string modPath = "";
        private bool autoReload = true;
        private bool showLog = true;
        private bool showStubs = true;
        private int backdropIndex;
        private LoadMode loadMode = LoadMode.NewGame;
        private Vector2 logScroll;
        private int lastLogVersion = -1;

        // watching the mod's DLL
        private DateTime loadedStamp;
        private float nextCheck;

        public void Awake()
        {
            if (StandaloneView.Active) standaloneView = gameObject.AddComponent<StandaloneView>();
            Application.logMessageReceived += OnUnityLog;
            GameSetup.Prepare();
            ApiDump.Write();
            try
            {
                env = gameObject.AddComponent<UIEnvironment>();
                env.Build();
                env.SetStubsVisible(showStubs);
                host = new ModHost(env);
                isReady = true;
            }
            catch (Exception e)
            {
                HarnessLog.Add("Harness failed to start: " + e);
            }
        }

        public void OnDestroy()
        {
            Application.logMessageReceived -= OnUnityLog;
        }

        public void Start()
        {
#if UNITY_EDITOR
            if (HarnessLive.On)
            {
                if (isReady) StartCoroutine(RunLive());
                else HarnessLive.Status = "The harness failed to start, see the Console.";
                return;
            }
#endif
            if (standaloneView != null)
            {
                if (isReady) standaloneView.Begin(env, host);
                else standaloneView.Fail();
                return;
            }

            if (HarnessBatch.Active)
            {
                if (isReady) HarnessBatch.Begin(gameObject, env, host);
#if UNITY_EDITOR
                else UnityEditor.EditorApplication.Exit(1);
#endif
                return;
            }

            modPath = PlayerPrefs.GetString(ModPathSetting, "");
            if (isReady && File.Exists(modPath)) LoadMod();
        }

        public void Update()
        {
            if (isReady && !isRenderStateLogged && Time.unscaledTime > 1f)
            {
                isRenderStateLogged = true;
                env.LogRenderState();
            }

            bool isToolbarMode = isReady && standaloneView == null && !HarnessBatch.Active;
            if (!isToolbarMode || !autoReload || !host.IsLoaded || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1f;
            ReloadWhenChanged();
        }

        private void OnUnityLog(string message, string stackTrace, LogType type)
        {
            if (message.StartsWith("[Harness]")) return;
            if (standaloneView != null && !standaloneView.Accept(message, stackTrace, type)) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Warning) HarnessLog.Push(type + ": " + message);
        }

        // ------------------------------------------------------------------ live view of the editor
#if UNITY_EDITOR

        private IEnumerator RunLive()
        {
            showLog = false;
            showStubs = false;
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
            HarnessLive.Status = HarnessScenario.Error != null
                ? "The panel threw an error, see the log."
                : "Updated at " + DateTime.Now.ToString("HH:mm:ss") + ". Waiting for changes.";
            Debug.Log("[Harness] Live view shown: " + HarnessLive.Status);
            if (HarnessBatch.Active) HarnessBatch.Capture(env, HarnessScenario.Panel);
        }

        private static void DrawLive(float width, float height)
        {
            const float statusHeight = 26f;
            GUI.Box(new Rect(0, height - statusHeight, width, statusHeight), "Live view: " + HarnessLive.Status);
            string errors = HarnessLive.Errors;
            if (errors.Length == 0) return;
            GUI.color = new Color(1f, 0.6f, 0.6f);
            GUI.skin.box.wordWrap = true;
            float errorsHeight = GUI.skin.box.CalcHeight(new GUIContent(errors), width);
            GUI.Box(new Rect(0, height - statusHeight - 2f - errorsHeight, width, errorsHeight), errors);
            GUI.color = Color.white;
        }
#endif

        // ------------------------------------------------------------------ what the toolbar does

        private void LoadMod()
        {
            PlayerPrefs.SetString(ModPathSetting, modPath);
            if (host.Load(modPath)) loadedStamp = File.GetLastWriteTimeUtc(modPath);
        }

        private void ReloadMod()
        {
            loadedStamp = host.Reload() ? File.GetLastWriteTimeUtc(host.CurrentPath) : DateTime.MinValue;
        }

        private void ReloadWhenChanged()
        {
            try
            {
                DateTime stamp = File.GetLastWriteTimeUtc(host.CurrentPath);
                bool mayBeUnfinished = (DateTime.UtcNow - stamp).TotalSeconds < 1.0;
                if (stamp == loadedStamp || mayBeUnfinished) return;
                HarnessLog.Add("DLL changed on disk, reloading...");
                ReloadMod();
            }
            catch (Exception e)
            {
                HarnessLog.Add("The mod's DLL could not be checked: " + e.Message);
            }
        }

        private void NextLoadMode()
        {
            Array modes = Enum.GetValues(typeof(LoadMode));
            int index = Array.IndexOf(modes, loadMode);
            loadMode = (LoadMode)modes.GetValue((index + 1) % modes.Length);
        }

#if UNITY_EDITOR
        private void BrowseForMod()
        {
            string folder = File.Exists(modPath) ? Path.GetDirectoryName(modPath) : "";
            string picked = UnityEditor.EditorUtility.OpenFilePanel("Select mod DLL", folder, "dll");
            if (!string.IsNullOrEmpty(picked)) modPath = picked;
        }

        private void LoadUIXml()
        {
            string path = UnityEditor.EditorUtility.OpenFilePanel("Select exported UI XML", Application.dataPath, "xml");
            if (string.IsNullOrEmpty(path)) return;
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
#endif

        // ------------------------------------------------------------------ toolbar

        public void OnGUI()
        {
            if (!isReady)
            {
                GUI.Label(new Rect(10, 10, 900, 60), "CSL harness failed to start. See the Console / log for details.");
                return;
            }
            if (standaloneView != null) return;

            float scale = Mathf.Clamp(Screen.height / 900f, 1f, 2.5f);
            GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), Vector2.zero);
            float width = Screen.width / scale;
            float height = Screen.height / scale;

#if UNITY_EDITOR
            if (HarnessLive.On)
            {
                DrawLive(width, height);
                if (showLog) DrawLog(width, height - 28f);
                return;
            }
#endif
            GUILayout.BeginArea(new Rect(0, 0, width, ToolbarHeight), GUI.skin.box);
            GUILayout.BeginHorizontal();
            DrawModRow();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawActionRow();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (showLog) DrawLog(width, height);
        }

        private static bool Button(string text, float width)
        {
            return GUILayout.Button(text, GUILayout.Width(width));
        }

        private void DrawModRow()
        {
            GUILayout.Label("Mod DLL", GUILayout.Width(60));
            modPath = GUILayout.TextField(modPath, GUILayout.ExpandWidth(true), GUILayout.MinWidth(240));
#if UNITY_EDITOR
            if (Button("Browse", 70)) BrowseForMod();
#endif
            if (Button("Load", 60)) LoadMod();

            GUI.enabled = host.IsLoaded;
            if (Button("Reload", 70)) ReloadMod();
#if UNITY_EDITOR
            if (Button("Load UI XML", 100)) LoadUIXml();
#endif
            GUI.enabled = true;

            autoReload = GUILayout.Toggle(autoReload, "Auto-reload", GUILayout.Width(100));
            string name = host.IsLoaded ? host.ModName ?? "(no IUserMod)" : "(no mod loaded)";
            GUILayout.Label(name, GUILayout.Width(220));
        }

        private void DrawActionRow()
        {
            GUI.enabled = host.IsLoaded;
            if (Button("Settings UI", 95)) host.ShowSettings();
            if (Button("Helper: " + (host.UseGameHelper ? "Game" : "Harness"), 120)) host.UseGameHelper = !host.UseGameHelper;
            if (Button("Mode: " + loadMode, 150)) NextLoadMode();
            if (Button("Level loaded", 100)) host.SimulateLevelLoaded(loadMode);
            if (Button("Level unloading", 110)) host.SimulateLevelUnloading();
            GUI.enabled = true;

            if (Button("Sample panel", 100)) SampleModPanel.Spawn();
            if (Button("Clear UI", 75)) env.ClearUI();

            bool wantStubs = GUILayout.Toggle(showStubs, "Game stubs", GUILayout.Width(90));
            if (wantStubs != showStubs)
            {
                showStubs = wantStubs;
                env.SetStubsVisible(showStubs);
            }

            if (Button("Backdrop: " + backdropNames[backdropIndex], 130))
            {
                backdropIndex = (backdropIndex + 1) % backdrops.Length;
                env.Backdrop = backdrops[backdropIndex];
            }

            showLog = GUILayout.Toggle(showLog, "Log", GUILayout.Width(50));
        }

        private void DrawLog(float width, float bottom)
        {
            GUILayout.BeginArea(new Rect(0, bottom - LogHeight, width, LogHeight), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Log");
            if (Button("Clear", 60)) HarnessLog.Clear();
            GUILayout.EndHorizontal();

            logScroll = GUILayout.BeginScrollView(logScroll);
            foreach (string line in HarnessLog.Snapshot()) GUILayout.Label(line);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (HarnessLog.Version == lastLogVersion) return;
            lastLogVersion = HarnessLog.Version;
            logScroll.y = float.MaxValue;       // stick to the newest line
        }
    }
}
#endif
