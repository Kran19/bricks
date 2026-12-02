# AMAZING BRICKS — Setup & Installation Guide

## 1. Prerequisites
- **Unity 6 LTS**: `6000.3.29f1` (recommended) or any Unity 6 LTS (`6000.0.x` / `6000.3.x`) installed via Unity Hub or Unity CLI.
- **Required Unity Build Modules**:
  - **Android Build Support** (including Android SDK & NDK Tools and OpenJDK)
  - **iOS Build Support** (required to generate the iOS Xcode project; macOS + Xcode 15+ required to compile, sign, and archive `.ipa`)
- **Disk Space**: Ensure at least **10 GB free on `C:`** (for Windows installer temp extraction) and **20 GB free on `D:`** (for Unity Editor + Android SDK/NDK + Gradle builds).

## 2. Installing Unity 6 LTS + Mobile Modules (Windows)
If Unity 6 LTS is not yet installed on this machine:

1. Free up at least ~6–10 GB on `C:` (Unity Hub's elevated install worker copies the ~4 GB installer through `C:` temp space before installing to `D:\Tools\Unity\Editors`).
2. Install **Unity `6000.3.29f1` (LTS)** via Unity Hub (or an Administrator PowerShell window):
   ```powershell
   & "D:\Tools\UnityCLI\bin\unity.exe" install 6000.3.29f1 -m android -m ios --yes --accept-eula --set-default
   ```
   Or in **Unity Hub → Installs → Install Editor → 6000.3.29f1 (LTS)**, check:
   - **Android Build Support** (plus **OpenJDK** and **Android SDK & NDK Tools**)
   - **iOS Build Support**

## 3. Opening & Initializing the Project
1. Add the project folder `d:\Games\bricks` in Unity Hub (or open via Unity CLI).
2. On first open, Unity 6 imports all packages (`Packages/manifest.json`), C# scripts, fonts (`Assets/Fonts/Roboto-*.ttf`), sprites (`Assets/Art/`), and audio (`Assets/Audio/`).
3. Run the automated project & scene setup:
   - **In Unity Editor**: Menu bar → **`Amazing Bricks → Setup Complete Project`**
   - **Via CLI (Batch Mode)**:
     ```powershell
     & "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
       -batchmode -quit -projectPath "d:\Games\bricks" `
       -executeMethod AmazingBricks.Editor.AmazingBricksProjectSetup.SetupAll `
       -logFile "d:\Games\bricks\Logs\setup.log"
     ```
4. This configures:
   - Sprite & 9-slice import settings for all UI, gameplay, and medal assets
   - Audio clip compression & latency settings
   - `Assets/Resources/GameConfig.asset` (visual palette, physics tuning, obstacle geometry, difficulty scaling, and configurable reward medal thresholds)
   - `Assets/Scenes/AmazingBricks.unity` (complete scene with Main Menu, Tutorial, Gameplay, HUD, Game Over, Safe Area, and zero hardcoded runtime references)
   - Android & iOS `PlayerSettings` (Portrait orientation, bundle IDs, IL2CPP, API levels)

## 4. Configuring Reward Medal Thresholds & Store Links
Open `Assets/Resources/GameConfig.asset` in the Unity Inspector to adjust without modifying code:
- **Reward Thresholds** (default: Bronze = 5, Silver = 10, Gold = 15, Platinum = 30)
- **Obstacle Colors** (Pastel Purple `#C793C4`, Light Mint Green `#B4F0D0`)
- **Physics & Difficulty Parameters** (jump velocities, gravity, gap widths, vertical spacing, drift unlock score)
- **Store Rating URLs** (`androidStoreUrl`, `iosStoreUrl`)

## 5. Project Structure
- `Assets/Scripts/Config/GameConfig.cs` — ScriptableObject configuration
- `Assets/Scripts/Core/` — `GameManager.cs`, `GameStateManager.cs`, `ScoreManager.cs`, `DifficultyManager.cs`, `CameraFollow.cs`
- `Assets/Scripts/Player/` — `PlayerController.cs`, `PlayerPhysics.cs`
- `Assets/Scripts/Obstacles/` — `ObstacleManager.cs`, `ObstacleSpawner.cs`, `ObstacleMovement.cs`, `ObstacleGate.cs`
- `Assets/Scripts/UI/` — `MainMenuController.cs`, `TutorialController.cs`, `GameOverController.cs`, `MedalSpriteSet.cs`
- `Assets/Scripts/Audio/AudioManager.cs` — SFX & looping BGM management
- `Assets/Scripts/Persistence/SaveManager.cs` — Offline JSON + PlayerPrefs persistence
- `Assets/Scripts/Mobile/` — `ShareManager.cs`, `MobileSafeArea.cs`
- `Assets/Plugins/iOS/AmazingBricksNativeShare.mm` — Native iOS `UIActivityViewController` bridge
- `Assets/Editor/` — `AmazingBricksProjectSetup.cs`, `AmazingBricksBuildPipeline.cs`, `AmazingBricksVisualVerifier.cs`
- `Assets/Tests/EditMode/` & `Assets/Tests/PlayMode/` — Automated NUnit test suites
