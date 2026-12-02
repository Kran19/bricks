using UnityEditor;
using UnityEngine;

namespace AmazingBricks.Editor
{
    /// <summary>
    /// Applies the current UI system version once when the project is opened in the Editor:
    /// rebuilds prefabs + scenes, then captures verification screenshots.
    /// </summary>
    [InitializeOnLoad]
    public static class AmazingBricksThemeAutoApply
    {
        private const string ThemeVersionPrefKey = "AmazingBricks_ModernPastelUI_Version";
        private const int TargetThemeVersion = 12;

        static AmazingBricksThemeAutoApply()
        {
            if (Application.isBatchMode) return;
            if (EditorPrefs.GetInt(ThemeVersionPrefKey, 0) >= TargetThemeVersion) return;
            EditorApplication.delayCall += ApplyThemeOnce;
        }

        private static void ApplyThemeOnce()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += ApplyThemeOnce;
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetInt(ThemeVersionPrefKey, 0) >= TargetThemeVersion) return;

            EditorPrefs.SetInt(ThemeVersionPrefKey, TargetThemeVersion);
            AmazingBricksProjectSetup.SetupAll(() =>
            {
                AmazingBricksVisualVerifier.CaptureAll();
                if (SceneView.lastActiveSceneView != null)
                {
                    SceneView.lastActiveSceneView.in2DMode = true;
                    SceneView.lastActiveSceneView.Repaint();
                }
            });
        }
    }
}
