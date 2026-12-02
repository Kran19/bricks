# Amazing Bricks — UI/UX Design System (v4)

Unity 6 (`6000.3.x`) · uGUI + TextMeshPro · Portrait · Android + iOS · Reference resolution 1080 × 1920

The brand, wordmark, icons, medals and gameplay sprites were all drawn as original vector art for this project. No screenshots are used, traced or upscaled anywhere. Each PNG is rasterised from its SVG master, so the two always match.

---

## 1. Design principles

| Principle | In practice |
|---|---|
| **Gameplay first** | The HUD has only three elements: pause, score and a BEST chip. Everything else lives on the menu, pause and game-over screens. |
| **Soft, tactile geometry** | Squircle cards, capsule buttons with a darker 3D lip (the "ledge"), and soft ambient shadows tinted with `Shadow #2A2238` instead of black. |
| **Pastel identity** | Purple `#C793C4` and mint `#B4F0D0` bricks appear in gameplay, in the floating decor and as paired accent lines on every card. |
| **One hero per screen** | PLAY, CONTINUE, RESUME and PLAY AGAIN are always the only 600 × 136 green primary button. |
| **Tokens, not values** | Components ask the `UIThemeConfig` asset for colour, type, metrics and motion tokens. Nothing is hard-coded. |

---

## 2. Brand

| Asset | File | Notes |
|---|---|---|
| Wordmark | `Assets/Art/Brand/Logo_Wordmark.png` (+ SVG) | "AMAZING" in Manrope Light with wide tracking over "BRICKS" in Manrope ExtraBold. Glyphs are converted to outlines, so the SVG needs no font. A purple/mint accent pair with a small diamond sits underneath. |
| Brand mark | `LogoMark.png` | Faceted charcoal diamond: 5 facets with highlight and shadow planes. |
| Lockup | `Logo_Lockup.png` | Mark stacked above the wordmark, for splash screens and store art. |
| App icon | `AppIcon_1024.png` (iOS/store, opaque) · `AppIcon_Foreground.png` + `AppIcon_Background.png` (Android adaptive) | The diamond sits inside the 66 % adaptive safe zone, between a purple brick and a mint brick. |

Clear space: keep at least the height of the mark's centre facet on every side. Minimum wordmark width is 360 px at 1080 reference.

---

## 3. Colour tokens (`ColorToken`)

| Token | Hex | Use |
|---|---|---|
| `Background` | `#FCFBFD` | Screen and camera background |
| `BackgroundSecondary` | `#F5F1F8` | Progress tracks, pressed or "off" toggles |
| `Surface` | `#FFFFFF` | Cards, icon buttons, TAP pill |
| `SurfaceShade` | `#DCD6E3` | Ledge under white buttons (HOME on pause) |
| `Hairline` | `#ECE8F1` | Dividers |
| `TextPrimary` | `#232129` | Titles, numbers, dark glyphs |
| `TextSecondary` | `#888391` | Labels, captions |
| `TextOnAction` | `#FFFFFF` | Text and icons on coloured buttons |
| `BrickPurple` / `BrickPurpleDeep` | `#C793C4` / `#B07DAD` | Purple bricks, left trajectory |
| `BrickMint` / `BrickMintDeep` | `#B4F0D0` / `#8FDDB6` | Mint bricks, right trajectory |
| `Coral` / `CoralShade` | `#F06462` / `#CF4B4A` | RATE button, direction arrows |
| `ActionPrimary` / `…Shade` | `#78C864` / `#5AA84A` | PLAY, CONTINUE, RESUME, PLAY AGAIN |
| `ActionSecondary` / `…Shade` | `#7A9BF5` / `#5A7AD8` | HOME, RESTART |
| `ActionShare` / `…Shade` | `#5EC2F2` / `#3B9FD1` | SHARE |
| `Reward` / `RewardShade` | `#F7B928` / `#D7961A` | NEW BEST badge, crown, reward progress |
| `Disabled` / `DisabledShade` | `#DCD8E2` / `#C2BDCA` | Disabled buttons |
| `Scrim` | `#FCFBFD` @ 82 % | Pause overlay (gameplay stays faintly visible) |
| `Shadow` | `#2A2238` | Tint for every shadow sprite |
| `PlayerInk` | `#232129` | Diamond trail and shatter particles |

Contrast: `TextPrimary` on `Background` is 15.6 : 1. `TextSecondary` on `Surface` is 3.6 : 1, which is why it is only used for uppercase labels of 24 px and up. White button labels are Bold 34–46 px.

---

## 4. Typography (Manrope, OFL; TMP SDF)

Six weights live in `Assets/Fonts/Manrope/` (TTF) and `Assets/Fonts/Manrope/SDF/` (TMP font assets: dynamic SDFAA, 90 pt sampling, 1024² atlas).

| Style token | Weight | Size (px @1080) | Tracking | Case | Used for |
|---|---|---|---|---|---|
| `Display` | Light | 128 | 2 | UPPER | Large display headings |
| `ScreenTitle` | Medium | 76 | 6 | UPPER | HOW TO PLAY, PAUSED, GAME OVER |
| `ScoreHero` | ExtraBold | 168 | −2 | — | Game-over score |
| `HudScore` | ExtraBold | 136 | −2 | — | In-game score |
| `Score` | Bold | 92 | −1 | — | Best score on cards |
| `Body` | Medium | 38 | 0 | Sentence | Tutorial instruction |
| `Label` | SemiBold | 26 | 14 | UPPER | Section labels (SCORE, REWARD) |
| `Button` | Bold | 46 | 6 | UPPER | Primary buttons |
| `ButtonSmall` | Bold | 34 | 6 | UPPER | Secondary buttons |
| `Caption` | SemiBold | 24 | 10 | UPPER | Captions, toggle labels |
| `Badge` | ExtraBold | 28 | 10 | UPPER | NEW BEST, BEST chip |

`ThemedText` applies the style token, font weight, colour and case at edit time and at runtime, so changing the theme asset restyles every screen.

---

## 5. Spacing, radius and metrics

- **Spacing scale:** `XS 8 · S 16 · M 24 · L 32 · XL 48 · XXL 64`
- **Radius:** cards 40 · buttons 64 (full capsule) · icon buttons (squircle) 36
- **Components (`ComponentMetrics`):**

| Component | Size | Ledge | Icon |
|---|---|---|---|
| PrimaryButton | 600 × 136 | 10 px | 46 px |
| SecondaryButton | 300 × 112 | 8 px | 36 px |
| IconButton | 120 × 120 | baked shadow | 52 px glyph |
| Card (half width) | 428 × 340 | soft shadow | — |
| ScoreCard | 880 × 380 | soft shadow | — |

Capsule 9-slices set an explicit `pixelsPerUnitMultiplier` (texture height ÷ rect height) so the round ends stay perfectly circular at any width.

---

## 6. Components (`Assets/Prefabs/UI/Components/`)

| Prefab | Script | States |
|---|---|---|
| `PrimaryButton` | `ThemedButton` + `UIButtonJuice` | Normal · Pressed (face sinks onto its ledge, scale 0.96) · Disabled (`Disabled` tokens, 60 % label) · optional idle pulse |
| `SecondaryButton` | `ThemedButton` + `UIButtonJuice` | Same as above; colour set per instance through tokens |
| `IconButton` | `ThemedButton` | Normal · Pressed · Disabled |
| `SoundToggle` / `MusicToggle` | `ThemedIconToggle` | On (white, dark glyph) · Off (`BackgroundSecondary`, crossed glyph, muted) · Pressed |
| `ScoreCard` | `ScoreCountUp` | Count-up animation |
| `BestScoreCard` | — | Static |
| `RewardCard` | `MedalBadgeView` | Medal, caption, progress bar to next medal ("PLATINUM AT 30") |
| `MedalBadge` | `MedalBadgeView` + `MedalReveal` | None / Bronze / Silver / Gold / Platinum, plus reveal state |
| `NewBestBadge` | `PulseScale` | Hidden · Pop-in · Idle pulse |

Screen prefabs (`Assets/Prefabs/UI/Screens/`): `MainMenuPanel`, `TutorialPanel`, `GameplayHUD`, `PauseOverlay`, `GameOverPanel`.

---

## 7. Screens

Verification renders of every screen are in `Builds/Verification/`.

### 01 Main Menu — `MainMenuController`
Help button (top left); sound and music toggles (top right); floating faceted diamond with a ground shadow; wordmark with accent pair; **PLAY** hero; RATE (coral) and SHARE (sky) row; BEST SCORE card and REWARD card with progress toward the next medal. Pastel decor bricks float in the margins and stay clear of the controls.

### 02 How To Play — `TutorialController`
- **Phase 1, instructions:** HOW TO PLAY title; purple gate with mint bricks; two dotted jump arcs (purple left, mint right) with a dot travelling along them; ghost diamonds at the landing points; pulsing coral ←/→ arrows labelled LEFT/RIGHT; animated **TAP** pill; the line *"Tap to jump. Time your moves. Beat your best score."*; **CONTINUE** button.
- **Phase 2, ready cue:** a smaller arc illustration and a "Tap left or right to start" hint. The first tap starts the run in that direction.

### 03 Gameplay — `GameplayHudController`
Pause icon button; `HudScore` counter that pops on each point; BEST chip with crown (switches to a gold **NEW BEST** state); difficulty toasts ("FASTER!", "MOVING BRICKS!"). Obstacles use 9-sliced bevelled purple or mint bricks, swapping colour band every 2 gates. The diamond leaves a soft trail and shatters into pooled particles on impact.

### 04 Pause — `PauseMenuController`
An 82 % ivory scrim keeps the paused run faintly visible. The card holds an accent pair, PAUSED and "TAKE A BREATH", **RESUME**, RESTART (periwinkle) and HOME (white), a divider, then SOUND and MUSIC toggles with labels. `Time.timeScale = 0` while paused. The game also auto-pauses when the app loses focus.

### 05 Game Over — `GameOverController`
GAME OVER title; ScoreCard with count-up; **NEW BEST** badge with confetti burst; BEST card; REWARD card with medal reveal (scale-in, shine sweep, sparkles); **PLAY AGAIN**; HOME and SHARE.

---

## 8. Motion (`MotionTokens`)

| Animation | Script | Timing |
|---|---|---|
| Floating diamond idle | `FloatingDecorAnimator` | sine bob ±10 px, ~2.4 s |
| Decor brick drift | `FloatingDecorAnimator` | ±7–11 px, phase-offset |
| Panel entrance (fade + rise + stagger) | `UIPanelAnimator` | fade 0.24 s, element 0.36 s, stagger 0.06 s |
| Button press | `UIButtonJuice` / `ThemedButton` | spring 20, face drops onto ledge |
| Score pop | `GameplayHudController` | 0.22 s overshoot |
| Score count-up | `ScoreCountUp` | 0.45–1.1 s (scales with score), ease-out |
| Medal reveal | `MedalReveal` | 0.55 s back-out + shine sweep |
| New best | `CelebrationBurst` + `PulseScale` | confetti in brand colours |
| Trajectory | `TrajectoryDotsAnimator` | travelling dot along the arc |
| Game-over entrance | `GameOverController` | delay 0.4 s, then staggered |

All animations use unscaled time where needed (pause), allocate nothing per frame, and have no dependency on DOTween.

---

## 9. Responsive rules

- `CanvasScaler`: Scale With Screen Size at 1080 × 1920. `ResponsiveCanvasScaler` matches **width** on tall phones (aspect < 9:16) and **height** on wider screens and tablets.
- `MobileSafeArea` insets `SafeAreaRoot` to `Screen.safeArea` (notches and home indicator).
- Elements are anchored to the edge they belong to: corner buttons to corners, HUD to the top centre, content to the centre.
- `CameraFollow.ComputeOrthographicSize` keeps the 5.625-unit playfield width constant on every aspect ratio.
- Verified at **1080 × 1920** (9:16), **1179 × 2556** (iPhone 15 Pro, with safe area) and **1536 × 2048** (iPad 3:4): no overlaps, cropping or distortion.

---

## 10. Unity architecture

```
Assets/
  Art/{UI,Medals,Gameplay,Brand}/     PNG sprites (import settings applied by setup)
  Art/Vectors/{UI,Medals,Gameplay,Brand}/   editable SVG masters
  Fonts/Manrope/ (+ SDF/)             TTF + TMP font assets
  Resources/UITheme.asset             UIThemeConfig (all tokens)
  Resources/GameConfig.asset          gameplay + reward thresholds
  Prefabs/UI/{Components,Screens}/
  Scenes/AmazingBricks.unity          playable game (build index 0)
  Scenes/{MainMenu,Tutorial,Gameplay,Pause,GameOver}.unity   standalone screen previews
  Scripts/UI/{Theme,Components,Animation,Preview}/
  Editor/                             project setup, screen builder, visual verifier
```

- **UI is separate from gameplay.** Screen controllers only expose events (`OnPlayClicked`, `OnResumeClicked`, …) and display methods. `GameManager` owns the flow: `MainMenu → Tutorial → Playing ⇄ Paused → GameOver`.
- **Re-theming:** edit `Assets/Resources/UITheme.asset`. `ThemedGraphic` and `ThemedText` refresh live through `UIThemeConfig.ThemeChanged`.
- **Rebuilding:** **Amazing Bricks › Setup Complete Project** regenerates the theme, fonts, import settings, every prefab and all six scenes. **Amazing Bricks › Capture Visual Verification Screenshots** renders all screens on three devices.
- **CI / batch mode:** `Unity.exe -batchmode -projectPath . -executeMethod AmazingBricks.Editor.AmazingBricksCI.SetupAndVerify -logFile setup.log`

See [UI_ASSET_PACK.md](UI_ASSET_PACK.md) for the full file manifest.
