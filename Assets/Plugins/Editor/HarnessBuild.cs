using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Builds the viewer, the part of the standalone program that draws the panels.
    /// Unity.exe -batchmode -quit -projectPath ... -executeMethod CSLHarness.HarnessBuild.Run -cslBuild folder</summary>
    public static class HarnessBuild
    {
        public static void Run()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string folder = args[System.Array.IndexOf(args, "-cslBuild") + 1];
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultIsFullScreen = false;
            PlayerSettings.displayResolutionDialog = ResolutionDialogSetting.Disabled;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.forceSingleInstance = false;
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_2_0);
            PlayerSettings.strippingLevel = StrippingLevel.Disabled;
            EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), "Assets/Viewer.unity");
            string error = BuildPipeline.BuildPlayer(new string[] { "Assets/Viewer.unity" }, folder + "/Viewer.exe",
                BuildTarget.StandaloneWindows64, BuildOptions.None);
            AssetDatabase.DeleteAsset("Assets/Viewer.unity");
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError(error);
                EditorApplication.Exit(1);
            }
        }
    }
}
