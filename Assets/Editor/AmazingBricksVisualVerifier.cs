using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks.Editor
{
    /// <summary>
    /// Renders real Unity scenes offscreen to PNG for visual QA: each of the five screen scenes at
    /// 9:16 phone, 19.5:9 notched phone (with simulated safe area) and 3:4 tablet, plus the runtime scene.
    /// Output: Builds/Verification/.
    /// </summary>
    public static class AmazingBricksVisualVerifier
    {
        private struct Device
        {
            public string name;
            public int width;
            public int height;
            public Rect safeArea;
        }

        private static readonly Device[] Devices =
        {
            new Device { name = "Phone_1080x1920", width = 1080, height = 1920, safeArea = new Rect(0, 0, 1080, 1920) },
            new Device { name = "iPhone15Pro_1179x2556", width = 1179, height = 2556, safeArea = new Rect(0, 102, 1179, 2277) },
            new Device { name = "iPad_1536x2048", width = 1536, height = 2048, safeArea = new Rect(0, 40, 1536, 1968) }
        };

        public const string OutputDir = "Builds/Verification";

        [MenuItem("Amazing Bricks/Capture Visual Verification Screenshots", priority = 20)]
        public static void CaptureAllMenu()
        {
            List<string> files = CaptureAll();
            EditorUtility.RevealInFinder(files.Count > 0 ? files[0] : OutputDir);
        }

        public static List<string> CaptureAll()
        {
            string outDir = Path.GetFullPath(OutputDir);
            Directory.CreateDirectory(outDir);
            foreach (string old in Directory.GetFiles(outDir, "*.png"))
            {
                File.Delete(old);
            }

            List<string> written = new List<string>();
            string[] scenes = AmazingBricksProjectSetup.ScreenSceneNames;
            for (int i = 0; i < scenes.Length; i++)
            {
                string path = $"Assets/Scenes/{scenes[i]}.unity";
                if (!File.Exists(Path.GetFullPath(path)))
                {
                    Debug.LogError($"[VisualVerifier] Missing scene {path}. Run Amazing Bricks > Setup Complete Project.");
                    continue;
                }

                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (Device d in Devices)
                {
                    string file = Path.Combine(outDir, $"{i + 1:00}_{scenes[i]}_{d.name}.png");
                    if (CaptureOpenScene(d, file)) written.Add(file);
                }
            }

            EditorSceneManager.OpenScene(AmazingBricksProjectSetup.MainScenePath, OpenSceneMode.Single);
            string runtime = Path.Combine(outDir, "00_RuntimeScene_AmazingBricks_Phone_1080x1920.png");
            if (CaptureOpenScene(Devices[0], runtime)) written.Add(runtime);

            Debug.Log($"[VisualVerifier] Captured {written.Count} verification screenshots to {outDir}");
            return written;
        }

        private static bool CaptureOpenScene(Device device, string filePath)
        {
            Camera cam = Camera.main;
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (cam == null || canvas == null)
            {
                Debug.LogError("[VisualVerifier] Scene is missing a Main Camera or Canvas.");
                return false;
            }

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            ResponsiveCanvasScaler responsive = canvas.GetComponent<ResponsiveCanvasScaler>();
            MobileSafeArea safeArea = canvas.GetComponentInChildren<MobileSafeArea>(true);

            RenderMode originalMode = canvas.renderMode;
            Camera originalCam = canvas.worldCamera;
            float originalPlane = canvas.planeDistance;
            float originalOrtho = cam.orthographicSize;
            bool scalerEnabled = scaler != null && scaler.enabled;
            bool responsiveEnabled = responsive != null && responsive.enabled;

            RenderTexture rt = new RenderTexture(device.width, device.height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.orthographicSize = CameraFollow.ComputeOrthographicSize((float)device.width / device.height, null);

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;

                // Mirror ResponsiveCanvasScaler: match height on wide screens, width on tall phones.
                if (responsive != null) responsive.enabled = false;
                if (scaler != null) scaler.enabled = false;
                float aspect = (float)device.width / device.height;
                canvas.scaleFactor = aspect >= 1080f / 1920f ? device.height / 1920f : device.width / 1080f;

                if (safeArea != null) safeArea.ApplySafeArea(device.safeArea, device.width, device.height);

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.GetComponent<RectTransform>());
                Canvas.ForceUpdateCanvases();
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(device.width, device.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, device.width, device.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                return true;
            }
            finally
            {
                cam.targetTexture = null;
                cam.orthographicSize = originalOrtho;
                RenderTexture.active = prevActive;
                rt.Release();
                Object.DestroyImmediate(rt);
                canvas.renderMode = originalMode;
                canvas.worldCamera = originalCam;
                canvas.planeDistance = originalPlane;
                if (scaler != null) scaler.enabled = scalerEnabled;
                if (responsive != null) responsive.enabled = responsiveEnabled;
                if (safeArea != null) safeArea.Refresh();
            }
        }
    }

    /// <summary>
    /// Batch-mode entry point (no -quit; exits itself once asynchronous imports finish):
    /// Unity.exe -batchmode -projectPath . -executeMethod AmazingBricks.Editor.AmazingBricksCI.SetupAndVerify -logFile setup.log
    /// </summary>
    public static class AmazingBricksCI
    {
        private static int _errors;

        public static void SetupAndVerify()
        {
            Application.logMessageReceived += CountErrors;
            double deadline = EditorApplication.timeSinceStartup + 900;
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup > deadline)
                {
                    Debug.LogError("[AmazingBricksCI] Timed out.");
                    EditorApplication.Exit(2);
                }
            };

            AmazingBricksProjectSetup.SetupAll(() =>
            {
                List<string> shots = AmazingBricksVisualVerifier.CaptureAll();
                Debug.Log($"[AmazingBricksCI] Setup finished with {_errors} error(s); {shots.Count} screenshots.");
                EditorApplication.Exit(_errors == 0 && shots.Count > 0 ? 0 : 1);
            });
        }

        private static void CountErrors(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors++;
            }
        }
    }
}
