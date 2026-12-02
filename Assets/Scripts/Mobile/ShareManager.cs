using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace AmazingBricks
{
    public class ShareManager : MonoBehaviour
    {
        public event Action<string> OnShareInvoked;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void AmazingBricks_ShareText(string subject, string message);
#endif

        public string BuildShareMessage(int currentScore, int bestScore)
        {
            if (bestScore > currentScore)
            {
                return $"I scored {currentScore} (Best: {bestScore}) in AMAZING BRICKS! Can you beat it?";
            }

            return $"I scored {currentScore} in AMAZING BRICKS! Can you beat my score?";
        }

        public void ShareScore(int currentScore, int bestScore)
        {
            string message = BuildShareMessage(currentScore, bestScore);

#if UNITY_ANDROID && !UNITY_EDITOR
            ShareOnAndroid("AMAZING BRICKS", message);
#elif UNITY_IOS && !UNITY_EDITOR
            ShareOnIOS("AMAZING BRICKS", message);
#else
            GUIUtility.systemCopyBuffer = message;
            Debug.Log($"[ShareManager] Share text copied to clipboard: {message}");
#endif

            OnShareInvoked?.Invoke(message);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void ShareOnAndroid(string subject, string message)
        {
            try
            {
                using (AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent"))
                using (AndroidJavaObject intentObject = new AndroidJavaObject("android.content.Intent"))
                {
                    intentObject.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intentObject.Call<AndroidJavaObject>("setType", "text/plain");
                    intentObject.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_SUBJECT"), subject);
                    intentObject.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), message);

                    using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intentObject, "Share Score"))
                    {
                        currentActivity.Call("startActivity", chooser);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ShareManager] Android native share failed: {ex.Message}");
                GUIUtility.systemCopyBuffer = message;
            }
        }
#endif

#if UNITY_IOS && !UNITY_EDITOR
        private static void ShareOnIOS(string subject, string message)
        {
            try
            {
                AmazingBricks_ShareText(subject, message);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ShareManager] iOS native share failed: {ex.Message}");
                GUIUtility.systemCopyBuffer = message;
            }
        }
#endif
    }
}
