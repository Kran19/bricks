using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Cross-platform AdMob controller backed by <c>com.brickrush.ads.AdMobBridge</c> on Android.
    /// Safe no-op in Unity Editor, WebGL, and automated tests so non-Android flows never break.
    /// </summary>
    public class AdMobManager : MonoBehaviour
    {
        public const string ReceiverObjectName = "AdMobManager";

        public const string AndroidAppId = "ca-app-pub-9661048212416719~9517201160";
        public const string AndroidAppOpenUnitId = "ca-app-pub-9661048212416719/2161455323";
        public const string AndroidBannerUnitId = "ca-app-pub-9661048212416719/4176198394";
        public const string AndroidRewardedUnitId = "ca-app-pub-9661048212416719/6100700336";
        public const string AndroidInterstitialUnitId = "ca-app-pub-9661048212416719/7924917896";

        [Header("Ad Cadence")]
        [SerializeField] private int gamesBetweenInterstitials = 3;
        [SerializeField] private float minSecondsBetweenInterstitials = 45f;
        [SerializeField] private float minBackgroundSecondsForAppOpen = 30f;

        private static AdMobManager _instance;

        private bool _initialized;
        private bool _rewardedReady;
        private bool _fullScreenAdOpen;
        private int _gamesSinceLastInterstitial;
        private float _lastInterstitialShownTime = -999f;
        private double _pausedAtRealtime = -1.0;

        private Action _pendingInterstitialClosed;
        private Action _pendingRewardedEarned;
        private Action _pendingRewardedClosedWithoutReward;

        public static AdMobManager Instance => _instance;
        public bool IsInitialized => _initialized;
        public bool IsRewardedReady => _rewardedReady && !_fullScreenAdOpen;
        public bool IsFullScreenAdOpen => _fullScreenAdOpen;

        public event Action<bool> OnRewardedAvailabilityChangedEvent;
        public event Action<bool> OnFullScreenAdStateChanged;

        public static AdMobManager EnsureInstance()
        {
            if (_instance != null) return _instance;

            GameObject existing = GameObject.Find(ReceiverObjectName);
            if (existing != null)
            {
                _instance = existing.GetComponent<AdMobManager>() ?? existing.AddComponent<AdMobManager>();
            }
            else
            {
                GameObject go = new GameObject(ReceiverObjectName);
                _instance = go.AddComponent<AdMobManager>();
                DontDestroyOnLoad(go);
            }

            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            gameObject.name = ReceiverObjectName;
            DontDestroyOnLoad(gameObject);
        }

        public void Initialize(bool autoShowInitialAppOpen = true)
        {
            if (_initialized) return;
            _initialized = true;

#if UNITY_ANDROID && !UNITY_EDITOR
            CallBridge(bridge =>
            {
                using (AndroidJavaObject activity = GetCurrentActivity())
                {
                    if (activity == null) return;
                    bridge.CallStatic(
                        "initialize",
                        activity,
                        ReceiverObjectName,
                        AndroidAppOpenUnitId,
                        AndroidBannerUnitId,
                        AndroidInterstitialUnitId,
                        AndroidRewardedUnitId,
                        autoShowInitialAppOpen);
                }
            });
#endif
        }

        public void CancelInitialAppOpen()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            CallBridge(bridge => bridge.CallStatic("cancelInitialAppOpen"));
#endif
        }

        public void SetBannerVisible(bool visible)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            CallBridge(bridge =>
            {
                using (AndroidJavaObject activity = GetCurrentActivity())
                {
                    if (activity != null) bridge.CallStatic("setBannerVisible", activity, visible);
                }
            });
#endif
        }

        public void NotifyApplicationPaused(bool paused, bool canShowAppOpenNow)
        {
            if (paused)
            {
                if (!_fullScreenAdOpen)
                {
                    _pausedAtRealtime = Time.realtimeSinceStartupAsDouble;
                }
                return;
            }

            if (_fullScreenAdOpen || _pausedAtRealtime < 0.0)
            {
                return;
            }

            double awaySeconds = Time.realtimeSinceStartupAsDouble - _pausedAtRealtime;
            _pausedAtRealtime = -1.0;

            if (canShowAppOpenNow && awaySeconds >= minBackgroundSecondsForAppOpen)
            {
                ShowAppOpenIfReady();
            }
        }

        public void ShowAppOpenIfReady()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_fullScreenAdOpen) return;
            CallBridge(bridge =>
            {
                using (AndroidJavaObject activity = GetCurrentActivity())
                {
                    if (activity != null) bridge.CallStatic("showAppOpen", activity);
                }
            });
#endif
        }

        public void NotifyGameOver()
        {
            _gamesSinceLastInterstitial++;
        }

        public void TryShowInterstitialIfDue(Action onCompleted)
        {
            if (onCompleted == null) return;

            bool dueByCount = _gamesSinceLastInterstitial >= Mathf.Max(1, gamesBetweenInterstitials);
            bool dueByTime = (Time.unscaledTime - _lastInterstitialShownTime) >= minSecondsBetweenInterstitials;

            if (!dueByCount || !dueByTime || _fullScreenAdOpen || !IsNativeInterstitialReady())
            {
                onCompleted.Invoke();
                return;
            }

            _gamesSinceLastInterstitial = 0;
            _lastInterstitialShownTime = Time.unscaledTime;
            _pendingInterstitialClosed = onCompleted;

#if UNITY_ANDROID && !UNITY_EDITOR
            bool invoked = false;
            CallBridge(bridge =>
            {
                using (AndroidJavaObject activity = GetCurrentActivity())
                {
                    if (activity != null)
                    {
                        bridge.CallStatic("showInterstitial", activity);
                        invoked = true;
                    }
                }
            });
            if (!invoked) CompletePendingInterstitial();
#else
            CompletePendingInterstitial();
#endif
        }

        public void TryShowRewarded(Action onRewardEarned, Action onClosedWithoutReward = null)
        {
            if (_fullScreenAdOpen || !IsRewardedReady)
            {
                onClosedWithoutReward?.Invoke();
                return;
            }

            _pendingRewardedEarned = onRewardEarned;
            _pendingRewardedClosedWithoutReward = onClosedWithoutReward;

#if UNITY_ANDROID && !UNITY_EDITOR
            bool invoked = false;
            CallBridge(bridge =>
            {
                using (AndroidJavaObject activity = GetCurrentActivity())
                {
                    if (activity != null)
                    {
                        bridge.CallStatic("showRewarded", activity);
                        invoked = true;
                    }
                }
            });
            if (!invoked) CompletePendingRewarded(false);
#else
            CompletePendingRewarded(false);
#endif
        }

        private bool IsNativeInterstitialReady()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            bool ready = false;
            CallBridge(bridge => ready = bridge.CallStatic<bool>("isInterstitialReady"));
            return ready;
#else
            return false;
#endif
        }

        // ------------------------------------------------------------------ Native callbacks (UnitySendMessage)

        public void OnAdMobInitialized(string status)
        {
            Debug.Log($"[AdMobManager] SDK initialized ({status}).");
        }

        public void OnFullScreenAdOpened(string adType)
        {
            _fullScreenAdOpen = true;
            AudioListener.pause = true;
            OnFullScreenAdStateChanged?.Invoke(true);
        }

        public void OnAppOpenClosed(string shown)
        {
            _fullScreenAdOpen = false;
            AudioListener.pause = false;
            OnFullScreenAdStateChanged?.Invoke(false);
        }

        public void OnInterstitialClosed(string shown)
        {
            _fullScreenAdOpen = false;
            AudioListener.pause = false;
            OnFullScreenAdStateChanged?.Invoke(false);
            CompletePendingInterstitial();
        }

        public void OnRewardedAvailabilityChanged(string availableFlag)
        {
            bool available = availableFlag == "1";
            if (_rewardedReady == available) return;
            _rewardedReady = available;
            OnRewardedAvailabilityChangedEvent?.Invoke(_rewardedReady);
        }

        public void OnRewardedClosed(string earnedFlag)
        {
            _fullScreenAdOpen = false;
            AudioListener.pause = false;
            OnFullScreenAdStateChanged?.Invoke(false);
            CompletePendingRewarded(earnedFlag == "1");
        }

        private void CompletePendingInterstitial()
        {
            Action cb = _pendingInterstitialClosed;
            _pendingInterstitialClosed = null;
            cb?.Invoke();
        }

        private void CompletePendingRewarded(bool earned)
        {
            Action earnedCb = _pendingRewardedEarned;
            Action closedCb = _pendingRewardedClosedWithoutReward;
            _pendingRewardedEarned = null;
            _pendingRewardedClosedWithoutReward = null;

            if (earned) earnedCb?.Invoke();
            else closedCb?.Invoke();
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject GetCurrentActivity()
        {
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    return unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AdMobManager] Could not get currentActivity: {ex.Message}");
                return null;
            }
        }

        private static void CallBridge(Action<AndroidJavaClass> action)
        {
            try
            {
                using (AndroidJavaClass bridge = new AndroidJavaClass("com.brickrush.ads.AdMobBridge"))
                {
                    action(bridge);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AdMobManager] Native AdMobBridge call failed: {ex.Message}");
            }
        }
#endif
    }
}
