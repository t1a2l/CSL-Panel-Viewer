#if CSL_PRESENT && UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>A value that can be changed in the live window, with an example to start from.</summary>
    [Serializable]
    public class LiveField
    {
        public string key = "", label = "", example = "", hint = "";
    }

    /// <summary>A panel that the live view can open.</summary>
    [Serializable]
    public class LivePanel
    {
        public string title = "", fixedArgs = "";
        public LiveField[] fields = new LiveField[0];
    }

    /// <summary>A mod that the tool knows: one folder in Scenarios with a panels.json, a scenario project and a Scenario.cs.</summary>
    [Serializable]
    public class LiveMod
    {
        public string title = "", modProject = "", modDll = "";
        public string[] extraDlls = new string[0];      // DLLs of other mods that this one needs, * is allowed in the file name
        public LivePanel[] panels = new LivePanel[0];

        [NonSerialized] public string folder;           // the folder's name in Scenarios

        public string Root { get { return Path.Combine(HarnessLive.Root, folder); } }
        public string Output { get { return Path.Combine(HarnessLive.Folder, folder); } }

        public string ModDll
        {
            get { return Path.Combine(Output, "mod/" + (modDll.Length > 0 ? modDll : Path.GetFileNameWithoutExtension(modProject) + ".dll")); }
        }

        public string ModProject { get { return Full(modProject); } }
        public string ScenarioProject { get { return Directory.GetFiles(Root, "*.csproj")[0]; } }

        public string ScenarioDll
        {
            get { return Path.Combine(Output, "scenario/" + Path.GetFileNameWithoutExtension(ScenarioProject) + ".dll"); }
        }

        /// <summary>Paths in panels.json start at the folder of that file, unless they are complete.</summary>
        public string Full(string path) { return (Path.IsPathRooted(path) ? path : Path.Combine(Root, path)).Replace('/', '\\'); }

        public static List<LiveMod> FindAll()
        {
            List<LiveMod> all = new List<LiveMod>();
            foreach (string dir in Directory.GetDirectories(HarnessLive.Root))
            {
                string file = Path.Combine(dir, "panels.json");
                if (!File.Exists(file)) continue;
                LiveMod mod = new LiveMod();
                try
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(file), mod);
                }
                catch (Exception e)
                {
                    Debug.LogError("Cannot read " + file + ": " + e.Message);
                    continue;
                }
                mod.folder = Path.GetFileName(dir);
                if (mod.title.Length == 0) mod.title = mod.folder;
                if (mod.panels.Length > 0) all.Add(mod);
                else Debug.LogError(file + " has no panels.");
            }
            return all;
        }
    }

    /// <summary>What the live view shows. Saved in Scenarios/live/settings.json.</summary>
    [Serializable]
    public class LiveSettings
    {
        public string mod = "";         // folder in Scenarios
        public string panel = "";       // title in panels.json
        public string uiXml = "";       // empty: what Setup read from the game
        public List<string> values = new List<string>();    // "folder/panel title/key=value", only what differs from the example

        private List<LiveMod> mods;
        public List<LiveMod> Mods { get { return mods ?? (mods = LiveMod.FindAll()); } }

        public LiveMod Mod
        {
            get
            {
                LiveMod chosen = Mods.Find(delegate (LiveMod m) { return m.folder == mod; });
                if (chosen != null) return chosen;
                return Mods.Count > 0 ? Mods[0] : null;
            }
        }

        public LivePanel Panel
        {
            get
            {
                if (Mod == null) return null;
                return Array.Find(Mod.panels, delegate (LivePanel p) { return p.title == panel; }) ?? Mod.panels[0];
            }
        }

        public string UiXml { get { return string.IsNullOrEmpty(uiXml) ? HarnessLive.GameUi : uiXml; } }

        private string Start(LiveField f) { return Mod.folder + "/" + Panel.title + "/" + f.key + "="; }

        public string Get(LiveField f)
        {
            string start = Start(f);
            string found = values.Find(delegate (string v) { return v.StartsWith(start, StringComparison.Ordinal); });
            return found == null ? f.example : found.Substring(start.Length);
        }

        public void Set(LiveField f, string value)
        {
            string start = Start(f);
            values.RemoveAll(delegate (string v) { return v.StartsWith(start, StringComparison.Ordinal); });
            if (value != f.example) values.Add(start + value);
        }

        /// <summary>What Scenario.Run gets: "key=value;key=value", without the empty ones.</summary>
        public string ScenarioArgs
        {
            get
            {
                string all = Panel.fixedArgs;
                foreach (LiveField f in Panel.fields)
                {
                    string value = Get(f);
                    if (value.Length > 0) all += (all.Length > 0 ? ";" : "") + f.key + "=" + value;
                }
                return all;
            }
        }
    }

    /// <summary>State shared by the editor side (watch, build, restart) and play mode. Survives play mode restarts.</summary>
    public static class HarnessLive
    {
        public static string Root { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../Scenarios")); } }
        public static string Folder { get { return Path.Combine(Root, "live"); } }
        public static string SettingsPath { get { return Path.Combine(Folder, "settings.json"); } }
        public static string GameUi { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../GameUI/ui.xml")); } }

        public static bool On
        {
            get { return SessionState.GetBool("CSLHarness.live", false); }
            set { SessionState.SetBool("CSLHarness.live", value); }
        }

        public static string Status
        {
            get { return SessionState.GetString("CSLHarness.liveStatus", ""); }
            set { SessionState.SetString("CSLHarness.liveStatus", value); }
        }

        /// <summary>Compiler output of the last failed build, or empty.</summary>
        public static string Errors
        {
            get { return SessionState.GetString("CSLHarness.liveErrors", ""); }
            set { SessionState.SetString("CSLHarness.liveErrors", value); }
        }

        public static LiveSettings Load()
        {
            LiveSettings s = new LiveSettings();
            if (File.Exists(SettingsPath)) JsonUtility.FromJsonOverwrite(File.ReadAllText(SettingsPath), s);
            return s;
        }

        public static void Save(LiveSettings s)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(SettingsPath, JsonUtility.ToJson(s, true));
        }
    }
}
#endif
