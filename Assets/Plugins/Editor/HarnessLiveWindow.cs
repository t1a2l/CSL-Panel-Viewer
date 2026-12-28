#if CSL_PRESENT
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Watches the mod's source. On save: build to Scenarios/live, then restart play mode, which reopens the panel.
    /// A restart is used, not a reload in place, because Mono cannot unload the old DLL.</summary>
    [InitializeOnLoad]
    public static class HarnessLiveWatcher
    {
        private const string Restart = "CSLHarness.liveRestart", Shown = "CSLHarness.liveStamp", Started = "CSLHarness.liveStart";
        private static Process build;
        private static string building, previous;
        private static double nextPoll;

        static HarnessLiveWatcher()
        {
            EditorApplication.update += Update;
        }

        public static void Start()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            // the projects in Scenarios find the game through this file
            Directory.CreateDirectory(HarnessLive.Folder);
            string props = Path.Combine(HarnessLive.Folder, "local.props");
            string managed = GameAssemblies.ManagedPath.Replace("&", "&amp;");
            string text = "<Project><PropertyGroup><Managed>" + managed + "</Managed></PropertyGroup></Project>";
            if (!File.Exists(props) || File.ReadAllText(props) != text) File.WriteAllText(props, text);
            SessionState.SetString(Shown, "");
            HarnessLive.Errors = "";
            HarnessLive.On = true;
        }

        public static void Stop()
        {
            HarnessLive.On = false;
            HarnessLive.Status = "";
            HarnessLive.Errors = "";
            SessionState.SetBool(Restart, false);
            EditorApplication.isPlaying = false;
        }

        private static void Update()
        {
            if (!HarnessLive.On) return;

            if (SessionState.GetBool(Restart, false))
            {
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                else if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                {
                    SessionState.SetBool(Restart, false);
                    EditorApplication.isPlaying = true;
                }
                return;
            }

            if (build != null)
            {
                if (!build.HasExited) return;
                bool ok = build.ExitCode == 0;
                build.Dispose();
                build = null;
                SessionState.SetString(Shown, building);
                HarnessLive.Errors = ok ? "" : Tidy(File.ReadAllText(Path.Combine(HarnessLive.Folder, "build.log")));
                HarnessLive.Status = ok ? "Opening the panel..." : "Build failed, still showing the last version that worked.";
                if (ok) SessionState.SetBool(Restart, true);
                return;
            }

            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 0.3;

            string stamp;
            LiveSettings settings = HarnessLive.Load();
            LiveMod mod = settings.Mod;
            if (mod == null)
            {
                HarnessLive.Status = "There is no mod in the Scenarios folder yet.";
                return;
            }
            if (!File.Exists(settings.UiXml))
            {
                HarnessLive.Status = "The game's UI is missing: open CSL Harness > Setup and press Install.";
                return;
            }
            try
            {
                stamp = Stamp(settings);
            }
            catch (Exception e)
            {
                HarnessLive.Status = "Cannot read the mod's folder: " + e.Message;
                return;
            }

            // Wait until two looks agree, so that a "save all" is built once.
            bool settled = stamp == previous;
            previous = stamp;
            if (!settled || stamp == SessionState.GetString(Shown, "")) return;

            building = stamp;
            HarnessLive.Status = "Building...";
            SessionState.SetString(Started, DateTime.UtcNow.Ticks.ToString());
            Directory.CreateDirectory(mod.Output);
            string quoted = Quote(Path.Combine(HarnessLive.Root, "build-live.cmd")) + " " + Quote(mod.ModProject) + " "
                + Quote(mod.ScenarioProject) + " " + Quote(mod.Output);
            foreach (string dll in mod.extraDlls) quoted += " " + Quote(mod.Full(dll));
            quoted += " > " + Quote(Path.Combine(HarnessLive.Folder, "build.log")) + " 2>&1";
            ProcessStartInfo info = new ProcessStartInfo("cmd.exe", "/d /s /c \"" + quoted + "\"");
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            build = Process.Start(info);
        }

        private static string Quote(string s) { return "\"" + s + "\""; }

        /// <summary>Changes whenever a source file, the scenario, the exported UI or the settings change.</summary>
        private static string Stamp(LiveSettings s)
        {
            long hash = 17;
            Add(ref hash, HarnessLive.SettingsPath);
            Add(ref hash, s.UiXml);
            AddFolder(ref hash, Path.GetDirectoryName(s.Mod.ModProject));
            AddFolder(ref hash, s.Mod.Root);
            AddFolder(ref hash, Path.Combine(HarnessLive.Root, "Shared"));
            return hash.ToString();
        }

        private static void AddFolder(ref long hash, string folder)
        {
            foreach (string file in Directory.GetFiles(folder))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".cs" || ext == ".csproj" || ext == ".png" || ext == ".xml" || ext == ".csv" || ext == ".json" || ext == ".props")
                    Add(ref hash, file);
            }
            foreach (string sub in Directory.GetDirectories(folder))
            {
                string name = Path.GetFileName(sub);
                if (name != "bin" && name != "obj" && !name.StartsWith(".")) AddFolder(ref hash, sub);
            }
        }

        private static void Add(ref long hash, string file)
        {
            unchecked
            {
                hash = (hash * 31 + file.GetHashCode()) * 31 + File.GetLastWriteTimeUtc(file).Ticks;
            }
        }

        private static string Tidy(string log)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string raw in log.Split('\n'))
            {
                string line = raw.Trim();
                int project = line.LastIndexOf(" [", StringComparison.Ordinal);
                if (project > 0) line = line.Substring(0, project);
                if (line.Contains("error") && sb.ToString().IndexOf(line, StringComparison.Ordinal) < 0) sb.AppendLine(line);
            }
            return sb.Length > 0 ? sb.ToString() : log;
        }

        /// <summary>Seconds since the save that led to the panel now on screen was noticed.</summary>
        public static double SecondsSinceSave()
        {
            long ticks;
            if (!long.TryParse(SessionState.GetString(Started, ""), out ticks)) return 0;
            return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalSeconds;
        }
    }

    public class HarnessLiveWindow : EditorWindow
    {
        private LiveSettings s;
        private Vector2 scroll;

        [MenuItem("CSL Harness/Live panel")]
        public static void Open()
        {
            GetWindow<HarnessLiveWindow>("Live panel").Show();
        }

        private void OnInspectorUpdate()
        {
            Repaint();
        }

        private void Pick(string mod, string panel)
        {
            s.mod = mod;
            s.panel = panel;
            GUI.FocusControl(null);     // otherwise the text being typed moves to the new panel
            if (HarnessLive.On) HarnessLive.Save(s);
        }

        private void AddMod()
        {
            string project = EditorUtility.OpenFilePanel("Select the mod's project file", "", "csproj");
            if (string.IsNullOrEmpty(project)) return;
            string folder;
            string problem = HarnessNewMod.Create(project, out folder);
            if (problem != null)
            {
                EditorUtility.DisplayDialog("Add a mod", problem, "OK");
                return;
            }
            HarnessLive.Save(s);
            s = HarnessLive.Load();
            Pick(folder, s.Mods.Find(delegate (LiveMod m) { return m.folder == folder; }).panels[0].title);
        }

        private void OnGUI()
        {
            if (s == null) s = HarnessLive.Load();

            EditorGUILayout.HelpBox("Press Start, then edit the mod in your own editor. Every save rebuilds it and reopens the panel here. "
                + "The game's mod folder is not touched.", MessageType.Info);
            if (s.Mod == null)
            {
                EditorGUILayout.HelpBox("There is no mod yet. Press \"Add a mod\".", MessageType.Warning);
            }
            else
            {
                int mod = EditorGUILayout.Popup("Mod", s.Mods.IndexOf(s.Mod), s.Mods.ConvertAll(delegate (LiveMod m)
                {
                    return m.title;
                }).ToArray());
                if (s.Mods[mod] != s.Mod) Pick(s.Mods[mod].folder, s.Mods[mod].panels[0].title);

                string[] titles = Array.ConvertAll(s.Mod.panels, delegate (LivePanel p) { return p.title; });
                int picked = EditorGUILayout.Popup("Panel", Array.IndexOf(s.Mod.panels, s.Panel), titles);
                if (s.Mod.panels[picked] != s.Panel) Pick(s.Mod.folder, titles[picked]);

                EditorGUILayout.Space();
                foreach (LiveField f in s.Panel.fields) s.Set(f, EditorGUILayout.TextField(new GUIContent(f.label, f.hint), s.Get(f)));
            }
            EditorGUILayout.Space();

            GUILayout.BeginHorizontal();
            if (!HarnessLive.On)
            {
                if (GUILayout.Button("Start", GUILayout.Height(28)))
                {
                    HarnessLive.Save(s);
                    HarnessLiveWatcher.Start();
                }
            }
            else
            {
                if (GUILayout.Button("Apply", GUILayout.Height(28))) HarnessLive.Save(s);
                if (GUILayout.Button("Stop", GUILayout.Height(28))) HarnessLiveWatcher.Stop();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add a mod")) AddMod();
            if (GUILayout.Button("Open this mod's files") && s.Mod != null)
                EditorUtility.RevealInFinder(Path.Combine(s.Mod.Root, "panels.json"));
            if (GUILayout.Button("Refresh list")) s = HarnessLive.Load();
            GUILayout.EndHorizontal();

            if (HarnessLive.On) EditorGUILayout.LabelField(HarnessLive.Status);
            if (HarnessLive.Errors.Length > 0)
            {
                scroll = EditorGUILayout.BeginScrollView(scroll);
                EditorGUILayout.HelpBox(HarnessLive.Errors, MessageType.Error);
                EditorGUILayout.EndScrollView();
            }
        }
    }
}
#endif
