using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// This file lives in Assets/Plugins/Editor on purpose: Unity compiles it in the first pass,
// before the rest of the project, so the Setup menu still appears while the runtime scripts
// are waiting for the game DLLs. (The runtime scripts are wrapped in #if CSL_PRESENT.)

namespace CSLHarness
{
    [InitializeOnLoad]
    static class CSLSetupAutoOpen
    {
        static CSLSetupAutoOpen()
        {
            EditorApplication.delayCall += RemoveOldScripts;
            if (!File.Exists("Assets/Plugins/CSL/ColossalManaged.dll"))
            { 
                EditorApplication.delayCall += CSLSetupWindow.Open; 
            }
        }

        // Earlier versions kept the harness in Assets/Scripts. Unity compiles that folder into an
        // assembly named Assembly-CSharp, the same name as the game's, so the game's DLL could never
        // load. The harness now lives in Assets/Plugins/CSLHarness; remove the stale copies.
        static void RemoveOldScripts()
        {
            string[] old = new string[]
            {
                "HarnessApp", "UIEnvironment", "ModHost", "SampleModPanel",
                "HarnessLog", "UIHelperProxy", "GameSetup"
            };

            bool removed = false;

            foreach (string n in old)
            {
                string path = "Assets/Scripts/" + n + ".cs";
                if (File.Exists(path))
                {
                    AssetDatabase.DeleteAsset(path);
                    removed = true;
                }
            }

            if (!removed) 
            { 
                return; 
            }

            if (Directory.Exists("Assets/Scripts"))
            {
                bool empty = true;

                foreach (string f in Directory.GetFileSystemEntries("Assets/Scripts"))
                {
                    if (!f.EndsWith(".meta")) 
                    { 
                        empty = false; 
                        break; 
                    }
                }

                if (empty) 
                { 
                    AssetDatabase.DeleteAsset("Assets/Scripts"); 
                }
            }
            Debug.Log("[CSL Setup] Removed the old Assets/Scripts harness files; the harness now lives in Assets/Plugins/CSLHarness.");
        }
    }

    /// <summary>
    /// One-time setup: copies the Cities: Skylines managed DLLs into Assets/Plugins/CSL
    /// and turns on the CSL_PRESENT define that un-gates the runtime scripts.
    /// </summary>
    public class CSLSetupWindow : EditorWindow
    {
        private const string PathPref = "CSLHarness.ManagedPath";
        private const string ExtraPref = "CSLHarness.ExtraDlls";
        private const string Define = "CSL_PRESENT";
        private const string PluginDir = "Assets/Plugins/CSL";

        private const string GameUi = "GameUI/ui.xml";

        private static readonly string[] RequiredDlls = { "ColossalManaged.dll", "ICities.dll" };

        private string managedPath;
        private string extraDlls;
        private Vector2 scroll;

        [MenuItem("CSL Harness/Setup")]
        public static void Open()
        {
            GetWindow<CSLSetupWindow>("CSL Setup").Show();
        }

        public void OnEnable()
        {
            managedPath = EditorPrefs.GetString(PathPref, GuessManagedPath());
            extraDlls = EditorPrefs.GetString(ExtraPref, "");
        }

        public static string GuessManagedPath()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            string[] candidates = new string[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines\Cities_Data\Managed",
                @"D:\SteamLibrary\steamapps\common\Cities_Skylines\Cities_Data\Managed",
                Path.Combine(home, "Library/Application Support/Steam/steamapps/common/Cities_Skylines/Cities.app/Contents/Resources/Data/Managed"),
                Path.Combine(home, ".steam/steam/steamapps/common/Cities_Skylines/Cities_Data/Managed"),
                Path.Combine(home, ".local/share/Steam/steamapps/common/Cities_Skylines/Cities_Data/Managed")
            };
            foreach (string c in candidates)
            { 
                if (Directory.Exists(c))
                { 
                    return c; 
                }
            }
            return candidates[0];
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("Cities: Skylines UI Test Harness", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Point this at the game's Managed folder (Cities_Data/Managed). Only the Colossal / ICities DLLs are copied; Unity's own UnityEngine*.dll are never touched.", MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            managedPath = EditorGUILayout.TextField("Managed folder", managedPath);

            if (GUILayout.Button("Browse", GUILayout.Width(70)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select Cities_Data/Managed", managedPath, "");
                if (!string.IsNullOrEmpty(picked)) managedPath = picked;
            }

            EditorGUILayout.EndHorizontal();

            extraDlls = EditorGUILayout.TextField(new GUIContent("Extra DLLs", "Comma-separated names, e.g. if Unity reports a missing assembly"), extraDlls);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Status", EditorStyles.boldLabel);

            foreach (string dll in RequiredDlls)
            { 
                DrawStatus(dll); 
            }

            EditorGUILayout.LabelField("Game UI", File.Exists(GameUi) ? "read from the game" : "not read yet");
            EditorGUILayout.LabelField(Define + " define", HasDefine() ? "enabled" : "not set");

            EditorGUILayout.Space();
            EditorGUI.BeginDisabledGroup(!Directory.Exists(managedPath));

            if (GUILayout.Button("Install / Update DLLs", GUILayout.Height(30)))
            { 
                Install(); 
            }

            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(!Directory.Exists(managedPath));
            if (GUILayout.Button(new GUIContent("Read the game's UI again", "After a game update")) && ReadGameUi(false)) AssetDatabase.Refresh();
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Remove DLLs and define"))
            { 
                Remove(); 
            }

            EditorGUILayout.EndScrollView();
        }

        public void DrawStatus(string dll)
        {
            bool inGame = File.Exists(Path.Combine(managedPath ?? "", dll));
            bool inProject = File.Exists(Path.Combine(PluginDir, dll));
            EditorGUILayout.LabelField(dll, (inGame ? "found in game folder" : "NOT in game folder") + "  |  " + (inProject ? "installed in project" : "not installed"));
        }

        public void Install()
        {
            EditorPrefs.SetString(PathPref, managedPath);
            EditorPrefs.SetString(ExtraPref, extraDlls);

            List<string> names = new List<string>(RequiredDlls);
            foreach (string raw in (extraDlls ?? "").Split(','))
            {
                string n = raw.Trim();
                if (n.Length == 0) continue;
                if (!n.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) n += ".dll";
                if (n.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase) || n.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning("[CSL Setup] Skipping " + n + " (would clash with Unity's own assemblies).");
                    continue;
                }
                names.Add(n);
            }

            foreach (string n in names)
            {
                if (!File.Exists(Path.Combine(managedPath, n)))
                {
                    EditorUtility.DisplayDialog("CSL Setup", n + " was not found in:\n" + managedPath, "OK");
                    return;
                }
            }

            Directory.CreateDirectory(PluginDir);

            // An earlier version offered Assembly-CSharp.dll; it clashes with Unity's own assembly.
            foreach (string stale in new string[] { "Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll" })
            {   
                if (File.Exists(Path.Combine(PluginDir, stale)))
                { 
                    AssetDatabase.DeleteAsset(PluginDir + "/" + stale); 
                }
            }

            foreach (string n in names)
            { 
                File.Copy(Path.Combine(managedPath, n), Path.Combine(PluginDir, n), true); 
            }

            if (!ReadGameUi(true)) return;
            // the DLLs first, otherwise the scripts that the define turns on do not compile
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SetDefine(true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[CSL Setup] Installed " + string.Join(", ", names.ToArray()) + ". Unity will recompile; then press Play in any scene.");
        }

        /// <summary>Runs Tools/PanelReader, which copies the panels, sprites and fonts out of this computer's game.</summary>
        private bool ReadGameUi(bool onlyIfMissing)
        {
            if (onlyIfMissing && File.Exists(GameUi) && File.Exists("Assets/Resources/Fonts/OpenSans-Regular.ttf")) return true;
            string error;
            try
            {
                EditorUtility.DisplayProgressBar("CSL Setup", "Reading the game's panels, sprites and fonts...", 0.5f);
                string data = Path.GetDirectoryName(managedPath.TrimEnd('/', '\\'));
                System.Diagnostics.ProcessStartInfo info = new System.Diagnostics.ProcessStartInfo("cmd.exe",
                    "/d /s /c \"dotnet run --project Tools\\PanelReader -- --game-ui \"" + data + "\" GameUI Assets\\Resources\\Fonts > Tools\\PanelReader\\last-run.log 2>&1\"");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(info))
                {
                    p.WaitForExit();
                    error = p.ExitCode == 0 ? null : File.ReadAllText("Tools/PanelReader/last-run.log");
                }
            }
            catch (Exception e) { error = e.Message; }
            finally { EditorUtility.ClearProgressBar(); }

            if (error == null) return true;
            Debug.LogError("[CSL Setup] " + error);
            EditorUtility.DisplayDialog("CSL Setup", "The game's UI could not be read. The .NET SDK (8 or newer) has to be installed.\n\n" + (error.Length > 600 ? error.Substring(0, 600) : error), "OK");
            return false;
        }

        public void Remove()
        {
            SetDefine(false);
            if (Directory.Exists(PluginDir))
            { 
                AssetDatabase.DeleteAsset(PluginDir); 
            }
            AssetDatabase.Refresh();
        }

        public static bool HasDefine()
        {
            string d = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
            return new List<string>(d.Split(';')).Contains(Define);
        }

        public static void SetDefine(bool on)
        {
            string d = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
            List<string> list = new List<string>(d.Split(';'));
            list.RemoveAll(delegate (string s) { return string.IsNullOrEmpty(s); });
            if (on && !list.Contains(Define)) list.Add(Define);
            if (!on) list.Remove(Define);
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, string.Join(";", list.ToArray()));
        }
    }
}
