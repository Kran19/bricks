# AMAZING BRICKS — Build & Release Instructions

## 1. Automated Verification Before Building
Run EditMode and PlayMode tests before creating release artifacts:

```powershell
# EditMode Tests
& "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
  -batchmode -projectPath "d:\Games\bricks" `
  -runTests -testPlatform EditMode `
  -testResults "d:\Games\bricks\Logs\editmode-results.xml" `
  -logFile "d:\Games\bricks\Logs\editmode.log"

# PlayMode Tests
& "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
  -batchmode -projectPath "d:\Games\bricks" `
  -runTests -testPlatform PlayMode `
  -testResults "d:\Games\bricks\Logs\playmode-results.xml" `
  -logFile "d:\Games\bricks\Logs\playmode.log"
```

Capture visual verification screenshots across mobile & tablet aspect ratios:
```powershell
& "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath "d:\Games\bricks" `
  -executeMethod AmazingBricks.Editor.AmazingBricksVisualVerifier.CaptureAllVerificationScreenshots `
  -logFile "d:\Games\bricks\Logs\visual-verify.log"
```
Screenshots are saved to `Builds/Verification/`.

---

## 2. Android Builds (APK & AAB)

### Keeping Gradle & Temp Caches on `D:`
If `C:` has limited space, set environment variables before building:
```powershell
$env:GRADLE_USER_HOME = "D:\Tools\Temp\gradle"
$env:TEMP = "D:\Tools\Temp"
$env:TMP = "D:\Tools\Temp"
```

### Android Development APK
- **Unity Editor**: **`Amazing Bricks → Build → Android Development APK`**
- **CLI**:
  ```powershell
  & "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
    -batchmode -quit -projectPath "d:\Games\bricks" -buildTarget Android `
    -executeMethod AmazingBricks.Editor.AmazingBricksBuildPipeline.BuildAndroidDevApk `
    -logFile "d:\Games\bricks\Logs\build-android-apk.log"
  ```
- **Output**: `Builds/Android/AmazingBricks-Dev.apk`

### Android Release AAB (Google Play)
1. Configure your release keystore in **Project Settings → Player → Android → Publishing Settings** (`keystoreName`, `keyaliasName`, passwords).
2. Increment `PlayerSettings.Android.bundleVersionCode` and `PlayerSettings.bundleVersion`.
3. Build via **Unity Editor**: **`Amazing Bricks → Build → Android Release AAB`**, or CLI:
   ```powershell
   & "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
     -batchmode -quit -projectPath "d:\Games\bricks" -buildTarget Android `
     -executeMethod AmazingBricks.Editor.AmazingBricksBuildPipeline.BuildAndroidReleaseAab `
     -logFile "d:\Games\bricks\Logs\build-android-aab.log"
   ```
- **Output**: `Builds/Android/AmazingBricks-Release.aab`
- Configured for **IL2CPP** with **ARM64 + ARMv7**, **Min API 24**, **Portrait**, and **Render Outside Safe Area** (handled by `MobileSafeArea`).

---

## 3. iOS Build (Xcode Project Export & App Store Archive)

### Step A — Export Xcode Project from Unity (Windows or macOS)
- **Unity Editor**: **`Amazing Bricks → Build → iOS Xcode Project`**
- **CLI**:
  ```powershell
  & "D:\Tools\Unity\Editors\6000.3.29f1\Editor\Unity.exe" `
    -batchmode -quit -projectPath "d:\Games\bricks" -buildTarget iOS `
    -executeMethod AmazingBricks.Editor.AmazingBricksBuildPipeline.BuildIOSXcodeProject `
    -logFile "d:\Games\bricks\Logs\build-ios.log"
  ```
- **Output**: `Builds/iOS/AmazingBricks-Xcode/Unity-iPhone.xcodeproj`

### Step B — Compile, Sign & Archive on macOS
1. Copy `Builds/iOS/AmazingBricks-Xcode` to a Mac running **Xcode 15+**.
2. Open `Unity-iPhone.xcodeproj` in Xcode.
3. Select the **`Unity-iPhone`** target → **Signing & Capabilities**:
   - Choose your Apple Developer **Team**
   - Verify Bundle Identifier (`com.amazingbricks.game`)
   - Verify Orientation is **Portrait** only and Deployment Info supports **iPhone** and **iPad** (iOS 13.0+)
4. Run on a connected iPhone/iPad or iOS Simulator to verify touch controls, safe area, audio, persistence, and native `UIActivityViewController` Share sheet.
5. Select **Any iOS Device (arm64)** → **Product → Archive** → **Distribute App** to App Store Connect / TestFlight.
