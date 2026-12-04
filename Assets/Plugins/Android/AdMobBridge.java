package com.brickrush.ads;

import android.app.Activity;
import android.graphics.Color;
import android.os.Handler;
import android.os.Looper;
import android.util.DisplayMetrics;
import android.util.Log;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;

import androidx.annotation.NonNull;
import androidx.core.view.ViewCompat;
import androidx.core.view.WindowInsetsCompat;

import com.google.android.gms.ads.AdError;
import com.google.android.gms.ads.AdListener;
import com.google.android.gms.ads.AdRequest;
import com.google.android.gms.ads.AdSize;
import com.google.android.gms.ads.AdView;
import com.google.android.gms.ads.FullScreenContentCallback;
import com.google.android.gms.ads.LoadAdError;
import com.google.android.gms.ads.MobileAds;
import com.google.android.gms.ads.OnUserEarnedRewardListener;
import com.google.android.gms.ads.appopen.AppOpenAd;
import com.google.android.gms.ads.interstitial.InterstitialAd;
import com.google.android.gms.ads.interstitial.InterstitialAdLoadCallback;
import com.google.android.gms.ads.rewarded.RewardItem;
import com.google.android.gms.ads.rewarded.RewardedAd;
import com.google.android.gms.ads.rewarded.RewardedAdLoadCallback;
import com.unity3d.player.UnityPlayer;

import java.lang.ref.WeakReference;

public final class AdMobBridge {
    private static final String TAG = "BrickRushAdMob";
    private static final long APP_OPEN_EXPIRY_MS = 4L * 60L * 60L * 1000L; // 4 hours per AdMob policy
    private static final Handler MAIN_HANDLER = new Handler(Looper.getMainLooper());

    private static volatile boolean initialized = false;
    private static volatile boolean initializing = false;
    private static volatile boolean isShowingFullScreenAd = false;

    private static String callbackObject = "AdMobManager";
    private static String appOpenUnitId = "";
    private static String bannerUnitId = "";
    private static String interstitialUnitId = "";
    private static String rewardedUnitId = "";

    private static WeakReference<Activity> activityRef = new WeakReference<>(null);

    // Banner state
    private static FrameLayout bannerContainer = null;
    private static AdView bannerView = null;
    private static boolean bannerDesiredVisible = false;
    private static boolean bannerLoaded = false;

    // App Open state
    private static AppOpenAd appOpenAd = null;
    private static long appOpenLoadTimeMs = 0L;
    private static boolean isLoadingAppOpen = false;
    private static boolean showInitialAppOpenWhenReady = false;
    private static boolean initialAppOpenConsumed = false;
    private static int appOpenRetryCount = 0;

    // Interstitial state
    private static InterstitialAd interstitialAd = null;
    private static boolean isLoadingInterstitial = false;
    private static int interstitialRetryCount = 0;

    // Rewarded state
    private static RewardedAd rewardedAd = null;
    private static boolean isLoadingRewarded = false;
    private static int rewardedRetryCount = 0;

    private AdMobBridge() {}

    public static void initialize(
            final Activity activity,
            final String unityCallbackObject,
            final String appOpenId,
            final String bannerId,
            final String interstitialId,
            final String rewardedId,
            final boolean autoShowInitialAppOpen) {
        if (activity == null) {
            return;
        }
        activityRef = new WeakReference<>(activity);
        callbackObject = unityCallbackObject != null && !unityCallbackObject.isEmpty()
                ? unityCallbackObject : "AdMobManager";
        appOpenUnitId = safe(appOpenId);
        bannerUnitId = safe(bannerId);
        interstitialUnitId = safe(interstitialId);
        rewardedUnitId = safe(rewardedId);
        showInitialAppOpenWhenReady = autoShowInitialAppOpen && !initialAppOpenConsumed;

        if (initialized || initializing) {
            return;
        }
        initializing = true;

        activity.runOnUiThread(() -> {
            try {
                MobileAds.initialize(activity, initializationStatus -> {
                    initialized = true;
                    initializing = false;
                    Log.i(TAG, "Google Mobile Ads SDK initialized.");
                    sendToUnity("OnAdMobInitialized", "1");

                    loadAppOpenAdInternal(activity);
                    loadInterstitialInternal(activity);
                    loadRewardedInternal(activity);
                    if (bannerDesiredVisible) {
                        ensureBannerCreatedAndLoaded(activity);
                    }
                });
            } catch (Throwable t) {
                initializing = false;
                Log.e(TAG, "MobileAds.initialize failed: " + t.getMessage(), t);
            }
        });
    }

    public static void cancelInitialAppOpen() {
        showInitialAppOpenWhenReady = false;
        initialAppOpenConsumed = true;
    }

    // ------------------------------------------------------------------ Banner

    public static void setBannerVisible(final Activity activity, final boolean visible) {
        if (activity == null) {
            return;
        }
        activityRef = new WeakReference<>(activity);
        bannerDesiredVisible = visible;

        activity.runOnUiThread(() -> {
            try {
                if (visible) {
                    if (initialized) {
                        ensureBannerCreatedAndLoaded(activity);
                    }
                    if (bannerContainer != null) {
                        bannerContainer.setVisibility(View.VISIBLE);
                    }
                    if (bannerView != null) {
                        bannerView.resume();
                    }
                } else {
                    if (bannerContainer != null) {
                        bannerContainer.setVisibility(View.GONE);
                    }
                    if (bannerView != null) {
                        bannerView.pause();
                    }
                }
            } catch (Throwable t) {
                Log.e(TAG, "setBannerVisible failed: " + t.getMessage(), t);
            }
        });
    }

    private static void ensureBannerCreatedAndLoaded(final Activity activity) {
        if (bannerUnitId.isEmpty() || activity.isFinishing() || activity.isDestroyed()) {
            return;
        }

        if (bannerView != null && bannerContainer != null) {
            if (!bannerLoaded) {
                bannerView.loadAd(new AdRequest.Builder().build());
            }
            return;
        }

        ViewGroup root = activity.findViewById(android.R.id.content);
        if (root == null) {
            return;
        }

        FrameLayout container = new FrameLayout(activity);
        container.setBackgroundColor(Color.TRANSPARENT);
        FrameLayout.LayoutParams containerParams = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT,
                Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL);
        container.setLayoutParams(containerParams);
        container.setVisibility(bannerDesiredVisible ? View.VISIBLE : View.GONE);

        ViewCompat.setOnApplyWindowInsetsListener(container, (v, insets) -> {
            int bottomInset = insets.getInsets(WindowInsetsCompat.Type.systemBars()).bottom;
            v.setPadding(0, 0, 0, bottomInset);
            return insets;
        });

        AdView adView = new AdView(activity);
        adView.setAdUnitId(bannerUnitId);
        adView.setAdSize(computeAdaptiveBannerSize(activity));
        FrameLayout.LayoutParams adParams = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT,
                ViewGroup.LayoutParams.WRAP_CONTENT,
                Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL);
        adView.setLayoutParams(adParams);

        adView.setAdListener(new AdListener() {
            @Override
            public void onAdLoaded() {
                bannerLoaded = true;
                Log.i(TAG, "Banner loaded.");
                if (bannerContainer != null) {
                    bannerContainer.setVisibility(bannerDesiredVisible ? View.VISIBLE : View.GONE);
                }
            }

            @Override
            public void onAdFailedToLoad(@NonNull LoadAdError loadAdError) {
                bannerLoaded = false;
                Log.w(TAG, "Banner failed to load: " + loadAdError.getMessage());
            }
        });

        container.addView(adView);
        root.addView(container);
        ViewCompat.requestApplyInsets(container);

        bannerContainer = container;
        bannerView = adView;
        adView.loadAd(new AdRequest.Builder().build());
    }

    private static AdSize computeAdaptiveBannerSize(Activity activity) {
        try {
            DisplayMetrics metrics = activity.getResources().getDisplayMetrics();
            float density = metrics.density > 0f ? metrics.density : 1f;
            int adWidthDp = Math.max(320, Math.round(metrics.widthPixels / density));
            return AdSize.getCurrentOrientationAnchoredAdaptiveBannerAdSize(activity, adWidthDp);
        } catch (Throwable t) {
            return AdSize.BANNER;
        }
    }

    // ------------------------------------------------------------------ App Open

    private static boolean isAppOpenAvailable() {
        return appOpenAd != null && (System.currentTimeMillis() - appOpenLoadTimeMs) < APP_OPEN_EXPIRY_MS;
    }

    private static void loadAppOpenAdInternal(final Activity activity) {
        if (!initialized || appOpenUnitId.isEmpty() || isLoadingAppOpen || isAppOpenAvailable()) {
            return;
        }
        isLoadingAppOpen = true;
        AppOpenAd.load(
                activity.getApplicationContext(),
                appOpenUnitId,
                new AdRequest.Builder().build(),
                new AppOpenAd.AppOpenAdLoadCallback() {
                    @Override
                    public void onAdLoaded(@NonNull AppOpenAd ad) {
                        appOpenAd = ad;
                        appOpenLoadTimeMs = System.currentTimeMillis();
                        isLoadingAppOpen = false;
                        appOpenRetryCount = 0;
                        Log.i(TAG, "App Open ad loaded.");

                        if (showInitialAppOpenWhenReady && !initialAppOpenConsumed && !isShowingFullScreenAd) {
                            Activity current = activityRef.get();
                            if (current != null && !current.isFinishing() && !current.isDestroyed()) {
                                initialAppOpenConsumed = true;
                                showInitialAppOpenWhenReady = false;
                                showAppOpen(current);
                            }
                        }
                    }

                    @Override
                    public void onAdFailedToLoad(@NonNull LoadAdError loadAdError) {
                        isLoadingAppOpen = false;
                        appOpenAd = null;
                        Log.w(TAG, "App Open ad failed to load: " + loadAdError.getMessage());
                        scheduleRetry(++appOpenRetryCount, () -> {
                            Activity a = activityRef.get();
                            if (a != null && !a.isFinishing()) {
                                loadAppOpenAdInternal(a);
                            }
                        });
                    }
                });
    }

    public static void showAppOpen(final Activity activity) {
        if (activity == null) {
            return;
        }
        activityRef = new WeakReference<>(activity);
        activity.runOnUiThread(() -> {
            try {
                if (isShowingFullScreenAd || activity.isFinishing() || activity.isDestroyed()) {
                    return;
                }
                if (!isAppOpenAvailable()) {
                    loadAppOpenAdInternal(activity);
                    return;
                }

                final AppOpenAd ad = appOpenAd;
                appOpenAd = null;
                isShowingFullScreenAd = true;
                initialAppOpenConsumed = true;
                showInitialAppOpenWhenReady = false;

                ad.setFullScreenContentCallback(new FullScreenContentCallback() {
                    @Override
                    public void onAdShowedFullScreenContent() {
                        sendToUnity("OnFullScreenAdOpened", "app_open");
                    }

                    @Override
                    public void onAdDismissedFullScreenContent() {
                        isShowingFullScreenAd = false;
                        sendToUnity("OnAppOpenClosed", "1");
                        loadAppOpenAdInternal(activity);
                    }

                    @Override
                    public void onAdFailedToShowFullScreenContent(@NonNull AdError adError) {
                        isShowingFullScreenAd = false;
                        Log.w(TAG, "App Open failed to show: " + adError.getMessage());
                        sendToUnity("OnAppOpenClosed", "0");
                        loadAppOpenAdInternal(activity);
                    }
                });

                ad.show(activity);
            } catch (Throwable t) {
                isShowingFullScreenAd = false;
                Log.e(TAG, "showAppOpen failed: " + t.getMessage(), t);
                sendToUnity("OnAppOpenClosed", "0");
            }
        });
    }

    // ------------------------------------------------------------------ Interstitial

    public static boolean isInterstitialReady() {
        return interstitialAd != null && !isShowingFullScreenAd;
    }

    private static void loadInterstitialInternal(final Activity activity) {
        if (!initialized || interstitialUnitId.isEmpty() || isLoadingInterstitial || interstitialAd != null) {
            return;
        }
        isLoadingInterstitial = true;
        InterstitialAd.load(
                activity.getApplicationContext(),
                interstitialUnitId,
                new AdRequest.Builder().build(),
                new InterstitialAdLoadCallback() {
                    @Override
                    public void onAdLoaded(@NonNull InterstitialAd ad) {
                        interstitialAd = ad;
                        isLoadingInterstitial = false;
                        interstitialRetryCount = 0;
                        Log.i(TAG, "Interstitial ad loaded.");
                    }

                    @Override
                    public void onAdFailedToLoad(@NonNull LoadAdError loadAdError) {
                        interstitialAd = null;
                        isLoadingInterstitial = false;
                        Log.w(TAG, "Interstitial failed to load: " + loadAdError.getMessage());
                        scheduleRetry(++interstitialRetryCount, () -> {
                            Activity a = activityRef.get();
                            if (a != null && !a.isFinishing()) {
                                loadInterstitialInternal(a);
                            }
                        });
                    }
                });
    }

    public static void showInterstitial(final Activity activity) {
        if (activity == null) {
            sendToUnity("OnInterstitialClosed", "0");
            return;
        }
        activityRef = new WeakReference<>(activity);
        activity.runOnUiThread(() -> {
            try {
                if (isShowingFullScreenAd || interstitialAd == null || activity.isFinishing() || activity.isDestroyed()) {
                    sendToUnity("OnInterstitialClosed", "0");
                    loadInterstitialInternal(activity);
                    return;
                }

                final InterstitialAd ad = interstitialAd;
                interstitialAd = null;
                isShowingFullScreenAd = true;

                ad.setFullScreenContentCallback(new FullScreenContentCallback() {
                    @Override
                    public void onAdShowedFullScreenContent() {
                        sendToUnity("OnFullScreenAdOpened", "interstitial");
                    }

                    @Override
                    public void onAdDismissedFullScreenContent() {
                        isShowingFullScreenAd = false;
                        sendToUnity("OnInterstitialClosed", "1");
                        loadInterstitialInternal(activity);
                    }

                    @Override
                    public void onAdFailedToShowFullScreenContent(@NonNull AdError adError) {
                        isShowingFullScreenAd = false;
                        Log.w(TAG, "Interstitial failed to show: " + adError.getMessage());
                        sendToUnity("OnInterstitialClosed", "0");
                        loadInterstitialInternal(activity);
                    }
                });

                ad.show(activity);
            } catch (Throwable t) {
                isShowingFullScreenAd = false;
                Log.e(TAG, "showInterstitial failed: " + t.getMessage(), t);
                sendToUnity("OnInterstitialClosed", "0");
            }
        });
    }

    // ------------------------------------------------------------------ Rewarded

    public static boolean isRewardedReady() {
        return rewardedAd != null && !isShowingFullScreenAd;
    }

    private static void loadRewardedInternal(final Activity activity) {
        if (!initialized || rewardedUnitId.isEmpty() || isLoadingRewarded || rewardedAd != null) {
            return;
        }
        isLoadingRewarded = true;
        RewardedAd.load(
                activity.getApplicationContext(),
                rewardedUnitId,
                new AdRequest.Builder().build(),
                new RewardedAdLoadCallback() {
                    @Override
                    public void onAdLoaded(@NonNull RewardedAd ad) {
                        rewardedAd = ad;
                        isLoadingRewarded = false;
                        rewardedRetryCount = 0;
                        Log.i(TAG, "Rewarded ad loaded.");
                        sendToUnity("OnRewardedAvailabilityChanged", "1");
                    }

                    @Override
                    public void onAdFailedToLoad(@NonNull LoadAdError loadAdError) {
                        rewardedAd = null;
                        isLoadingRewarded = false;
                        Log.w(TAG, "Rewarded failed to load: " + loadAdError.getMessage());
                        sendToUnity("OnRewardedAvailabilityChanged", "0");
                        scheduleRetry(++rewardedRetryCount, () -> {
                            Activity a = activityRef.get();
                            if (a != null && !a.isFinishing()) {
                                loadRewardedInternal(a);
                            }
                        });
                    }
                });
    }

    public static void showRewarded(final Activity activity) {
        if (activity == null) {
            sendToUnity("OnRewardedClosed", "0");
            return;
        }
        activityRef = new WeakReference<>(activity);
        activity.runOnUiThread(() -> {
            try {
                if (isShowingFullScreenAd || rewardedAd == null || activity.isFinishing() || activity.isDestroyed()) {
                    sendToUnity("OnRewardedAvailabilityChanged", "0");
                    sendToUnity("OnRewardedClosed", "0");
                    loadRewardedInternal(activity);
                    return;
                }

                final RewardedAd ad = rewardedAd;
                rewardedAd = null;
                isShowingFullScreenAd = true;
                sendToUnity("OnRewardedAvailabilityChanged", "0");

                final boolean[] rewardEarned = new boolean[] { false };

                ad.setFullScreenContentCallback(new FullScreenContentCallback() {
                    @Override
                    public void onAdShowedFullScreenContent() {
                        sendToUnity("OnFullScreenAdOpened", "rewarded");
                    }

                    @Override
                    public void onAdDismissedFullScreenContent() {
                        isShowingFullScreenAd = false;
                        sendToUnity("OnRewardedClosed", rewardEarned[0] ? "1" : "0");
                        loadRewardedInternal(activity);
                    }

                    @Override
                    public void onAdFailedToShowFullScreenContent(@NonNull AdError adError) {
                        isShowingFullScreenAd = false;
                        Log.w(TAG, "Rewarded failed to show: " + adError.getMessage());
                        sendToUnity("OnRewardedClosed", "0");
                        loadRewardedInternal(activity);
                    }
                });

                ad.show(activity, new OnUserEarnedRewardListener() {
                    @Override
                    public void onUserEarnedReward(@NonNull RewardItem rewardItem) {
                        rewardEarned[0] = true;
                        Log.i(TAG, "User earned reward: " + rewardItem.getAmount() + " " + rewardItem.getType());
                    }
                });
            } catch (Throwable t) {
                isShowingFullScreenAd = false;
                Log.e(TAG, "showRewarded failed: " + t.getMessage(), t);
                sendToUnity("OnRewardedClosed", "0");
            }
        });
    }

    // ------------------------------------------------------------------ Helpers

    private static void scheduleRetry(int attempt, Runnable task) {
        long delayMs = attempt <= 1 ? 5000L : (attempt == 2 ? 15000L : 30000L);
        if (attempt <= 4) {
            MAIN_HANDLER.postDelayed(task, delayMs);
        }
    }

    private static void sendToUnity(String method, String payload) {
        try {
            UnityPlayer.UnitySendMessage(callbackObject, method, payload != null ? payload : "");
        } catch (Throwable t) {
            Log.w(TAG, "UnitySendMessage(" + method + ") failed: " + t.getMessage());
        }
    }

    private static String safe(String s) {
        return s == null ? "" : s.trim();
    }
}
