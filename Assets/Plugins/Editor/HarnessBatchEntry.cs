using UnityEditor;
using UnityEngine;

namespace CSLHarness
{
    /// <summary>Unity.exe -batchmode -projectPath ... -executeMethod CSLHarness.HarnessBatchEntry.Run -cslOut shot.png ...</summary>
    public static class HarnessBatchEntry
    {
        public static void Run()
        {
            // The game renders in linear colour space; in gamma the UI text comes out too dark and saturated.
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            EditorApplication.isPlaying = true;
        }
    }
}
