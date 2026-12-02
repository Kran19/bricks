using System.Runtime.InteropServices;
using UnityEngine;

namespace AmazingBricks
{
    public enum HapticKind
    {
        Light = 0,
        Medium = 1,
        Heavy = 2
    }

    /// <summary>
    /// Lightweight haptic feedback with no third-party dependencies.
    /// Android: <c>android.os.Vibrator</c> one-shot effects (API 26+ amplitude control, legacy fallback),
    /// Java objects cached once. iOS: <c>UIImpactFeedbackGenerator</c> via Assets/Plugins/iOS/AmazingBricksHaptics.mm.
    /// Editor/desktop: no-op (pulses are counted for tests).
    /// </summary>
    public class HapticsManager : MonoBehaviour
    {
        [SerializeField] private GameConfig config;

        private SaveManager _saveManager;
        private float _lastPulseTime = -1f;

        public bool Enabled { get; private set; } = true;
        public int PulseCount { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private AndroidJavaClass _vibrationEffect;
        private bool _hasAmplitudeControl;
        private int _sdkInt;
#endif

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void _AmazingBricksImpact(int style);
#endif

        public void Initialize(GameConfig gameConfig, SaveManager saveManager)
        {
            if (gameConfig != null) config = gameConfig;
            _saveManager = saveManager;
            Enabled = saveManager != null ? saveManager.HapticsEnabled : (config == null || config.hapticsDefaultEnabled);
            InitPlatform();
        }

        public void SetEnabled(bool enabled)
        {
            Enabled = enabled;
            _saveManager?.SetHapticsEnabled(enabled);
            if (enabled) Pulse(HapticKind.Light);
        }

        public void Toggle() => SetEnabled(!Enabled);

        public void Pulse(HapticKind kind)
        {
            if (!Enabled) return;

            // Never stack pulses closer than 40 ms (keeps the motor responsive and avoids buzzing).
            float now = Time.unscaledTime;
            if (now - _lastPulseTime < 0.04f) return;
            _lastPulseTime = now;
            PulseCount++;

#if UNITY_ANDROID && !UNITY_EDITOR
            PulseAndroid(kind);
#elif UNITY_IOS && !UNITY_EDITOR
            _AmazingBricksImpact((int)kind);
#endif
        }

        private void InitPlatform()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_vibrator != null) return;
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    _sdkInt = version.GetStatic<int>("SDK_INT");
                }

                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }

                if (_vibrator != null && _sdkInt >= 26)
                {
                    _vibrationEffect = new AndroidJavaClass("android.os.VibrationEffect");
                    _hasAmplitudeControl = _vibrator.Call<bool>("hasAmplitudeControl");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Haptics] Vibrator unavailable: {e.Message}");
                _vibrator = null;
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void PulseAndroid(HapticKind kind)
        {
            if (_vibrator == null) return;
            int ms = kind == HapticKind.Heavy ? (config != null ? config.hapticCollisionMs : 45)
                   : kind == HapticKind.Medium ? (config != null ? config.hapticRecordMs : 25)
                   : (config != null ? config.hapticScoreMs : 12);
            int amplitude = kind == HapticKind.Heavy ? 255 : kind == HapticKind.Medium ? 170 : 90;
            try
            {
                if (_vibrationEffect != null)
                {
                    using (AndroidJavaObject effect = _vibrationEffect.CallStatic<AndroidJavaObject>(
                               "createOneShot", (long)ms, _hasAmplitudeControl ? amplitude : -1))
                    {
                        _vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    _vibrator.Call("vibrate", (long)ms);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Haptics] Pulse failed: {e.Message}");
            }
        }

        private void OnDestroy()
        {
            _vibrator?.Dispose();
            _vibrationEffect?.Dispose();
        }
#endif

#if UNITY_ANDROID
        // Never called: referencing Handheld.Vibrate makes Unity add android.permission.VIBRATE to the manifest.
        [UnityEngine.Scripting.Preserve]
        private static void RequestVibratePermissionInManifest() => Handheld.Vibrate();
#endif
    }
}
