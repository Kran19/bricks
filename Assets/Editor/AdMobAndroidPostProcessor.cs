#if UNITY_ANDROID
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

namespace AmazingBricks.Editor
{
    /// <summary>
    /// Injects Google Mobile Ads SDK (play-services-ads), AdMob APPLICATION_ID metadata, AD_ID permission,
    /// and ProGuard keep rules into the generated Unity Android Gradle project without overriding Unity's
    /// built-in Gradle templates.
    /// </summary>
    public class AdMobAndroidPostProcessor : IPostGenerateGradleAndroidProject
    {
        private const string AdMobAppId = "ca-app-pub-9661048212416719~9517201160";
        private const string PlayServicesAdsDependency = "implementation 'com.google.android.gms:play-services-ads:24.0.0'";

        public int callbackOrder => 50;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            PatchUnityLibraryGradle(unityLibraryPath);
            PatchAndroidManifest(unityLibraryPath);
            PatchProguardRules(unityLibraryPath);
        }

        private static void PatchUnityLibraryGradle(string unityLibraryPath)
        {
            string gradlePath = Path.Combine(unityLibraryPath, "build.gradle");
            if (!File.Exists(gradlePath))
            {
                Debug.LogWarning($"[AdMobPostProcessor] build.gradle not found at {gradlePath}");
                return;
            }

            string content = File.ReadAllText(gradlePath);
            if (!content.Contains("com.google.android.gms:play-services-ads"))
            {
                Regex depsRegex = new Regex(@"dependencies\s*\{", RegexOptions.Multiline);
                if (depsRegex.IsMatch(content))
                {
                    content = depsRegex.Replace(content, $"dependencies {{\n    {PlayServicesAdsDependency}", 1);
                    File.WriteAllText(gradlePath, content);
                    Debug.Log($"[AdMobPostProcessor] Added {PlayServicesAdsDependency} to {gradlePath}");
                }
                else
                {
                    Debug.LogError($"[AdMobPostProcessor] Could not locate dependencies block in {gradlePath}");
                }
            }
        }

        private static void PatchAndroidManifest(string unityLibraryPath)
        {
            string manifestPath = Path.Combine(unityLibraryPath, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                Debug.LogWarning($"[AdMobPostProcessor] AndroidManifest.xml not found at {manifestPath}");
                return;
            }

            string xml = File.ReadAllText(manifestPath);
            bool modified = false;

            if (!xml.Contains("com.google.android.gms.permission.AD_ID"))
            {
                xml = xml.Replace("<application",
                    "  <uses-permission android:name=\"com.google.android.gms.permission.AD_ID\" />\n  <application");
                modified = true;
            }

            if (!xml.Contains("android.permission.ACCESS_NETWORK_STATE"))
            {
                xml = xml.Replace("<application",
                    "  <uses-permission android:name=\"android.permission.ACCESS_NETWORK_STATE\" />\n  <application");
                modified = true;
            }

            if (!xml.Contains("com.google.android.gms.ads.APPLICATION_ID"))
            {
                string metaBlock =
                    $"\n    <meta-data android:name=\"com.google.android.gms.ads.APPLICATION_ID\" android:value=\"{AdMobAppId}\" />" +
                    "\n    <meta-data android:name=\"com.google.android.gms.ads.flag.OPTIMIZE_INITIALIZATION\" android:value=\"true\" />" +
                    "\n    <meta-data android:name=\"com.google.android.gms.ads.flag.OPTIMIZE_AD_LOADING\" android:value=\"true\" />\n  </application>";

                xml = xml.Replace("</application>", metaBlock);
                modified = true;
            }

            if (modified)
            {
                File.WriteAllText(manifestPath, xml);
                Debug.Log($"[AdMobPostProcessor] Injected AdMob APPLICATION_ID ({AdMobAppId}) and permissions into {manifestPath}");
            }
        }

        private static void PatchProguardRules(string unityLibraryPath)
        {
            string proguardPath = Path.Combine(unityLibraryPath, "proguard-unity.txt");
            if (!File.Exists(proguardPath))
            {
                return;
            }

            string text = File.ReadAllText(proguardPath);
            if (!text.Contains("com.brickrush.ads.AdMobBridge"))
            {
                text += "\n-keep class com.brickrush.ads.AdMobBridge { *; }\n";
                File.WriteAllText(proguardPath, text);
            }
        }
    }
}
#endif
