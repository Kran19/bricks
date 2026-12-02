# Amazing Bricks — Complete Implementation, Testing & Profiling Report

**Engine:** Unity 6 (`6000.3.29f1`) · **Language:** C# · **Targets:** Android + iOS (Portrait 9:16 responsive) · **Zero third-party dependencies**

---

## 1. Architecture Summary

All gameplay tuning, difficulty progression, and visual styling are data-driven through ScriptableObjects under `Assets/Resources/`:

| Asset | Type | Purpose |
|---|---|---|
| `Assets/Resources/GameConfig.asset` | `GameConfig` | Player physics, playfield dimensions, fairness guards, input debounce, pool size, haptics, audio volumes, tutorial thresholds, reward medals, store URLs |
| `Assets/Resources/DifficultyConfig.asset` | `DifficultyConfig` | 5 progressive difficulty stages with smooth interpolation, pattern weights, speed ceiling, and minimum gap floor |
| `Assets/Resources/UITheme.asset` | `UIThemeConfig` | Colour, typography (Manrope TMP SDF), spacing, component metrics, and motion tokens |

### Core Gameplay & Systems (`Assets/Scripts/`)

| Module | Scripts | Highlights |
|---|---|---|
| **Player & Physics** | `PlayerController`, `PlayerPhysics`, `JumpKinematics`, `PlayerFx` | One-touch left/right diagonal jump with closed-form speed-invariant arc scaling (`v × s`, `g × s²`), 45 ms input debounce, continuous 2D collision detection, soft playfield wall rebound, pre-warmed shatter shard pool, jump trail. Decoupled from UI and state via events. |
| **5-Stage Difficulty** | `DifficultyManager`, `DifficultyConfig` | **Beginner (0–20)** → **Learning (21–50)** → **Intermediate (51–100)** → **Advanced (101–200)** → **Expert (201+)** with `SmoothStep` interpolation between anchors, Expert plateau at score 300, reaction-time window validation (`≥ 0.50 s` at fast tapping), and `OnStageChanged` feedback (toast + SFX + haptic). |
| **Obstacle Generation & Pooling** | `ObstacleManager`, `ObstacleSpawner`, `ObstaclePatternGenerator`, `ObstaclePatternValidator`, `ObstacleGate`, `ObstacleMovement` | Deterministic seeded generator producing 5 pattern families (`OpenGate`, `SingleBrick`, `StaggeredPair`, `Zigzag`, `Corridor`) around a guaranteed flight corridor. Every layout passes runtime analytic validation (`ValidateLayout`) with safe fallback. Pool pre-warmed (`10` gates) before gameplay — **0 GameObjects instantiated or destroyed during active play**. |
| **State Machine** | `GameManager`, `GameStateManager` | Explicit 6-state FSM (`Loading → MainMenu → Ready → Playing ⇄ Paused → GameOver`) with enforced transition table preventing duplicate start or duplicate game-over transitions, single-scene panel switching (zero mid-session scene loads), Android back navigation, and `OnApplicationPause` / `OnApplicationFocus` auto-pause + best-score flush. |
| **Score & Persistence** | `ScoreManager`, `SaveManager` | Event-validated per-gate scoring (duplicate-proof via `HashSet<int>`), zero mid-run disk I/O (commits on Game Over, Pause, Quit, or app suspend), versioned JSON (`v2`) with FNV-1a integrity checksum, atomic write with `.bak` rotation & automatic corruption recovery, legacy `v0/v1` migration, and `PlayerPrefs` fallback. |
| **UI & Onboarding** | `MainMenuController`, `SettingsController`, `TutorialController`, `TutorialCoach`, `GameplayHudController`, `PauseMenuController`, `GameOverController`, `MobileSafeArea`, `ResponsiveCanvasScaler` | 6 screens + 16 reusable prefabs (`10` components + `6` screens), allocation-free TMP `SetText("{0}", score)` HUD updates, interactive first-play coaching hints (`Tap to climb → Fly through gap → +1 per gate`, auto-completes at score 3 so experienced players are never interrupted), and Settings overlay (Sound, Music, Haptics, How To Play). |
| **Audio & Haptics** | `AudioManager`, `HapticsManager`, `Assets/Plugins/iOS/AmazingBricksHaptics.mm` | 8 original audio clips (`sfx_jump` with subtle pitch jitter, `sfx_score`, `sfx_collision`, `sfx_button`, `sfx_new_record`, `sfx_game_over`, `sfx_level_up`, `bgm_loop` with pause/game-over ducking). Native Android `Vibrator` (`VibrationEffect` API 26+ cached JNI) and iOS `UIImpactFeedbackGenerator` bridge (iOS-only `PluginImporter`), rate-limited and toggleable in Settings. |
| **Profiling & Diagnostics** | `AutoPilot`, `PerformanceProbe` | Corridor-following test bot (`-autoplay -soakSeconds N -perfReport path.md`) and allocation-free `ProfilerRecorder` frame/GC/heap sampler. |

---

## 2. Automated Test Results

All tests were executed in Unity 6 batchmode (`6000.3.29f1`). Raw NUnit XML reports are stored in `Builds/Performance/results_EditMode.xml` and `Builds/Performance/results_PlayMode.xml`.

| Suite | Total | Passed | Failed | Duration |
|---|---:|---:|---:|---:|
| **EditMode** | 42 | **42** | 0 | 11.91 s |
| **PlayMode** | 10 | **10** | 0 | 47.41 s |
| **Total** | **52** | **52** | **0** | **59.32 s** |

### Key Verification Coverage
- **Fairness Proof (EditMode):**
  - `Patterns_AllGeneratedLayoutsPassAnalyticValidation`: 5 seeds × 5 stages × 300 layouts (**7,500 layouts**) validated across Beginner through Expert (score 320), with zero excessive fallbacks.
  - `Patterns_EverySegmentIsReachableWithHumanTapPacing`: 3 seeds × 5 stages × 24 consecutive segments (**360 segments**) exhaustively solved via BFS using exact jump kinematics and human tap intervals (`≥ 0.12 s`).
  - `Patterns_ValidatorRejectsImpossibleLayouts`: proves both analytic validator and BFS reject narrow gaps and corridor-blocking bricks.
  - `Difficulty_CurveIsSmoothMonotonicAndBounded` & `Difficulty_ReactionWindowStaysAboveMinimumAtEveryScore`: verifies monotonic easing, Expert plateau, and `≥ 0.50 s` reaction window from score 0 to 600.
- **Persistence & State Machine (EditMode + PlayMode):**
  - Schema v2 checksum verification, `.bak` corruption recovery, unversioned v1 migration, and cross-restart scene reload persistence.
  - Illegal state transition rejection, single Game Over guarantee on collision, and full temporary state reset on restart.
- **End-to-End Gameplay & UI (PlayMode):**
  - Real `InputSystem` virtual `Keyboard` and `Touchscreen` input + hold non-repeat + 45 ms debounce filter (`InputTestFixture`).
  - Physics trigger scoring, 21-gate progression into `Learning` stage with HUD toast & speed increase, pause freeze & resume, mobile interruption (`HandleApplicationPause`), every UI button across all screens, and loading all 6 standalone preview scenes.

---

## 3. Profiling & Soak Verification

### Standalone Development Profiling Build (`Builds/Performance/standalone_profile.md`)
Built via **Amazing Bricks › Build › Windows Profiling Player** (`AmazingBricks.exe`, 176.2 MB) and profiled live for 35 seconds with `-autoplay -soakSeconds 35`:

| Metric | Measured Result |
|---|---|
| Platform | `WindowsPlayer (development)` |
| Hardware | Intel Core i7-1255U / Intel Iris Xe Graphics |
| Duration & Frames | 35.0 s · 2,097 frames (2,061 in active gameplay) |
| Average FPS | **59.9 FPS** (target 60) |
| Frame time (avg / p50 / p95 / p99 / max) | **16.70 / 16.67 / 16.77 / 16.97 / 46.02 ms** |
| Frames > 25 ms | **1 (0.05 %)** |
| GC alloc during gameplay | **65,397 B total** (~31.7 B/frame avg; **92.6 % of gameplay frames allocated 0 B**) |
| GC collections (gen 0) | 3 |
| Managed heap (start / end / peak) | **1,948 / 2,660 / 2,736 KB** (~2.7 MB peak, no leak) |
| Gate objects created / recycled | 10 (pre-warm pool) / **21 recycled**, **0** created mid-play |
| Pattern validation fallbacks | **0** |

### Editor PlayMode Soak (`Builds/Performance/editor_soak.md`)
40.0 s · 2,400 frames · **60.0 FPS** · p99 `18.01 ms` · **0** frames > 25 ms · **0** gate objects created mid-run · **24** gates recycled · managed heap `14,996 KB → 14,428 KB` (no leak).

> **Note on real mobile hardware:** Profiling above was measured on the standalone Windows Development Player and Unity Editor. Real Android and iOS device profiling (Unity Profiler over USB / Xcode Instruments) still needs to be run on physical target devices once the mobile build modules are installed.

---

## 4. Mobile Build Configuration & Status

Validated automatically via **Amazing Bricks › Build › Validate Mobile Build Configuration** (`Builds/Performance/mobile_build_validation.txt`):

| Check | Status | Details |
|---|---|---|
| Mobile PlayerSettings | **VALID** | Portrait locked, `com.amazingbricks.game`, v1.0.0, IL2CPP, Android minSdk 25 / ARM64 + ARMv7 / render outside safe area, iOS 13.0+ iPhone & iPad |
| Mobile Texture Compression | **VALID** | Android & iOS platform overrides configured to **ASTC 4×4** on all UI/gameplay/medal sprites |
| Native iOS Haptics Plugin | **VALID** | `Assets/Plugins/iOS/AmazingBricksHaptics.mm` restricted to `BuildTarget.iOS` only |
| Primary Build Scene | **VALID** | `Assets/Scenes/AmazingBricks.unity` enabled at build index 0 |
| Android APK / AAB Execution | **BLOCKED (Environment)** | `androidModuleInstalled=False` — this machine's Unity `6000.3.29f1` installation currently has only `windowsstandalonesupport` installed (no Android Build Support / SDK / NDK). |
| iOS Xcode Project Execution | **BLOCKED (Environment)** | `iosModuleInstalled=False` — iOS Build Support is not installed on this Windows host (and final IPA signing requires macOS + Xcode). |

### Steps to Produce Android & iOS Builds
1. In **Unity Hub → Installs → 6000.3.29f1 → Add Modules**, install **Android Build Support** (with OpenJDK & Android SDK/NDK Tools) and **iOS Build Support**.
2. Open `D:\Games\bricks` in Unity 6 and run:
   - **Amazing Bricks › Build › Android Development APK** → `Builds/Android/AmazingBricks-Dev.apk`
   - **Amazing Bricks › Build › Android Release AAB** → `Builds/Android/AmazingBricks-Release.aab`
   - **Amazing Bricks › Build › iOS Xcode Project** → `Builds/iOS/AmazingBricks-Xcode` (open on macOS in Xcode, set Signing Team, Archive).
3. On a connected Android/iOS device, launch a Development Build with **Autoconnect Profiler** enabled to confirm 60 FPS pacing and thermal stability on target hardware.
