# Amazing Bricks — UI Asset Pack Manifest (v5 HD)

Every visual asset is original vector artwork. Each PNG is rasterised natively at 2×–2.67× Ultra-HD from its SVG master in `Assets/Art/Vectors/` (50 PNG + 50 SVG). PNGs have transparent backgrounds, except the opaque store icon `AppIcon_1024` and `AppIcon_Background`.

**Import settings** (applied automatically by *Amazing Bricks › Setup Complete Project*): Sprite (Single), Full Rect mesh, Clamp, no mipmaps, `ignoreMipmapLimit = true`, `anisoLevel = 4`, uncompressed `RGBA32` on Desktop/Android/iOS (`ASTC_4x4` only on 4K brand lockups), Bilinear (`WhiteSquare`: Point). App icons import as Default textures with mipmaps.

**PPU notes:** UI sprites import at 200 PPU (2× Retina density with 2× 9-slice borders) so layout metrics stay identical while doubling sharpness. Obstacle bricks use 768 PPU (512×512) so 9-sliced world bricks keep crisp bevels. UI images that use the bricks set `pixelsPerUnitMultiplier = 0.45`. Capsule sprites set `pixelsPerUnitMultiplier = baseHeight / rectHeight`.
## Art

### UI

| File | Size (px) | PPU | 9-slice (L T R B) | Purpose |
|---|---|---|---|---|
| `Art/UI/SoftCardSurface.png` + `Art/Vectors/UI/SoftCardSurface.svg` | 256 × 256 | 100 | 56 56 56 56 | Elevated card surface (9-slice) |
| `Art/UI/SoftCardShadow.png` + `Art/Vectors/UI/SoftCardShadow.svg` | 256 × 256 | 100 | 100 100 100 100 | Ambient card/button shadow (9-slice) |
| `Art/UI/TactilePillFace.png` + `Art/Vectors/UI/TactilePillFace.svg` | 320 × 128 | 100 | 64 0 64 0 | Tintable tactile pill face with satin sheen (9-slice) |
| `Art/UI/TactilePillShadow.png` + `Art/Vectors/UI/TactilePillShadow.svg` | 320 × 128 | 100 | 64 0 64 0 | Tintable 3D bevel ledge under pill buttons (9-slice) |
| `Art/UI/AccentBar.png` + `Art/Vectors/UI/AccentBar.svg` | 256 × 24 | 100 | 12 0 12 0 | Capsule accent line (9-slice) |
| `Art/UI/RoundedSquareBrick.png` + `Art/Vectors/UI/RoundedSquareBrick.svg` | 128 × 128 | 100 | 28 28 28 28 | Tintable decorative brick (9-slice) |
| `Art/UI/BadgePill.png` + `Art/Vectors/UI/BadgePill.svg` | 256 × 96 | 100 | 48 0 48 0 | Capsule badge / HUD chip (9-slice) |
| `Art/UI/CircleButtonFill.png` + `Art/Vectors/UI/CircleButtonFill.svg` | 256 × 256 | 100 | — | Elevated circular icon button with baked shadow |
| `Art/UI/IconButtonSurface.png` + `Art/Vectors/UI/IconButtonSurface.svg` | 192 × 192 | 100 | — | Brick-shaped (squircle) icon button with baked shadow |
| `Art/UI/CircleDisc.png` + `Art/Vectors/UI/CircleDisc.svg` | 256 × 256 | 100 | — | Tintable disc |
| `Art/UI/Dot.png` + `Art/Vectors/UI/Dot.svg` | 64 × 64 | 100 | — | Trajectory dot / confetti |
| `Art/UI/DiamondShape.png` + `Art/Vectors/UI/DiamondShape.svg` | 256 × 256 | 100 | — | Tintable diamond silhouette (ghost diamonds, HUD, confetti) |
| `Art/UI/Sparkle.png` + `Art/Vectors/UI/Sparkle.svg` | 128 × 128 | 100 | — | Four-point sparkle for medal / new-best celebration |
| `Art/UI/ShineSweep.png` + `Art/Vectors/UI/ShineSweep.svg` | 128 × 512 | 100 | — | Diagonal shine band swept across medals |
| `Art/UI/IconPlay.png` + `Art/Vectors/UI/IconPlay.svg` | 256 × 256 | 100 | — | Icon: Play |
| `Art/UI/IconPause.png` + `Art/Vectors/UI/IconPause.svg` | 256 × 256 | 100 | — | Icon: Pause |
| `Art/UI/IconRestart.png` + `Art/Vectors/UI/IconRestart.svg` | 256 × 256 | 100 | — | Icon: Restart |
| `Art/UI/IconStar.png` + `Art/Vectors/UI/IconStar.svg` | 256 × 256 | 100 | — | Icon: Star |
| `Art/UI/IconCrown.png` + `Art/Vectors/UI/IconCrown.svg` | 256 × 256 | 100 | — | Icon: Crown |
| `Art/UI/IconHome.png` + `Art/Vectors/UI/IconHome.svg` | 256 × 256 | 100 | — | Icon: Home |
| `Art/UI/IconShare.png` + `Art/Vectors/UI/IconShare.svg` | 256 × 256 | 100 | — | Icon: Share |
| `Art/UI/IconSettings.png` + `Art/Vectors/UI/IconSettings.svg` | 256 × 256 | 100 | — | Icon: Settings |
| `Art/UI/IconHelp.png` + `Art/Vectors/UI/IconHelp.svg` | 256 × 256 | 100 | — | Icon: Help |
| `Art/UI/IconSpeakerOn.png` + `Art/Vectors/UI/IconSpeakerOn.svg` | 256 × 256 | 100 | — | Icon: SpeakerOn |
| `Art/UI/IconSpeakerOff.png` + `Art/Vectors/UI/IconSpeakerOff.svg` | 256 × 256 | 100 | — | Icon: SpeakerOff |
| `Art/UI/IconMusicOn.png` + `Art/Vectors/UI/IconMusicOn.svg` | 256 × 256 | 100 | — | Icon: MusicOn |
| `Art/UI/IconMusicOff.png` + `Art/Vectors/UI/IconMusicOff.svg` | 256 × 256 | 100 | — | Icon: MusicOff |
| `Art/UI/RedArrowLeft.png` + `Art/Vectors/UI/RedArrowLeft.svg` | 128 × 128 | 100 | — | Coral left direction cue |
| `Art/UI/RedArrowRight.png` + `Art/Vectors/UI/RedArrowRight.svg` | 128 × 128 | 100 | — | Coral right direction cue |

### Medals

| File | Size (px) | PPU | 9-slice (L T R B) | Purpose |
|---|---|---|---|---|
| `Art/Medals/MedalNone.png` + `Art/Vectors/Medals/MedalNone.svg` | 512 × 512 | 100 | — | Reward medal: None |
| `Art/Medals/MedalBronze.png` + `Art/Vectors/Medals/MedalBronze.svg` | 512 × 512 | 100 | — | Reward medal: Bronze |
| `Art/Medals/MedalSilver.png` + `Art/Vectors/Medals/MedalSilver.svg` | 512 × 512 | 100 | — | Reward medal: Silver |
| `Art/Medals/MedalGold.png` + `Art/Vectors/Medals/MedalGold.svg` | 512 × 512 | 100 | — | Reward medal: Gold |
| `Art/Medals/MedalPlatinum.png` + `Art/Vectors/Medals/MedalPlatinum.svg` | 512 × 512 | 100 | — | Reward medal: Platinum |

### Gameplay

| File | Size (px) | PPU | 9-slice (L T R B) | Purpose |
|---|---|---|---|---|
| `Art/Gameplay/Diamond.png` + `Art/Vectors/Gameplay/Diamond.svg` | 256 × 256 | 256 | — | Faceted diamond player character |
| `Art/Gameplay/WhiteSquare.png` + `Art/Vectors/Gameplay/WhiteSquare.svg` | 128 × 128 | 128 | — | Solid tintable unit square |
| `Art/Gameplay/PurpleBrick.png` + `Art/Vectors/Gameplay/PurpleBrick.svg` | 256 × 256 | 384 | 44 44 44 44 | Obstacle brick (Purple), 9-slice |
| `Art/Gameplay/MintBrick.png` + `Art/Vectors/Gameplay/MintBrick.svg` | 256 × 256 | 384 | 44 44 44 44 | Obstacle brick (Mint), 9-slice |
| `Art/Gameplay/Particle.png` + `Art/Vectors/Gameplay/Particle.svg` | 64 × 64 | 256 | — | Tintable burst particle |
| `Art/Gameplay/JumpTrail.png` + `Art/Vectors/Gameplay/JumpTrail.svg` | 256 × 64 | 256 | — | Soft trail strip for TrailRenderer |

### Brand

| File | Size (px) | PPU | 9-slice (L T R B) | Purpose |
|---|---|---|---|---|
| `Art/Brand/Logo_Wordmark.png` + `Art/Vectors/Brand/Logo_Wordmark.svg` | 2400 × 1220 | 100 | — | AMAZING BRICKS wordmark (outlined Manrope) |
| `Art/Brand/LogoMark.png` + `Art/Vectors/Brand/LogoMark.svg` | 1024 × 1024 | 100 | — | Diamond brand mark |
| `Art/Brand/Logo_Lockup.png` + `Art/Vectors/Brand/Logo_Lockup.svg` | 2400 × 1710 | 100 | — | Mark + wordmark stacked lockup |
| `Art/Brand/AppIcon_Background.png` + `Art/Vectors/Brand/AppIcon_Background.svg` | 1024 × 1024 | icon | — | Android adaptive icon background |
| `Art/Brand/AppIcon_Foreground.png` + `Art/Vectors/Brand/AppIcon_Foreground.svg` | 1024 × 1024 | icon | — | Android adaptive icon foreground |
| `Art/Brand/AppIcon_1024.png` + `Art/Vectors/Brand/AppIcon_1024.svg` | 1024 × 1024 | icon | — | iOS / store app icon (flattened, opaque) |


### Fonts

| File | Purpose |
|---|---|
| `Fonts/Manrope/Manrope-{Light,Regular,Medium,SemiBold,Bold,ExtraBold}.ttf` | Source fonts (SIL Open Font License, `OFL.txt`) |
| `Fonts/Manrope/SDF/Manrope-{weight} SDF.asset` | TMP dynamic SDF font assets (SDFAA, 128 pt, 2048² atlas, `_Sharpness = 0.28`) |

### Theme and configuration

| File | Purpose |
|---|---|
| `Resources/UITheme.asset` | `UIThemeConfig`: colour, type, spacing, metrics and motion tokens |
| `Resources/GameConfig.asset` | Gameplay tuning and reward thresholds (Bronze 5 · Silver 10 · Gold 15 · Platinum 30) |
| `Art/Materials/JumpTrail.mat` | Trail material (Sprites/Default + `JumpTrail.png`) |

### Prefabs

| Folder | Prefabs |
|---|---|
| `Prefabs/UI/Components/` | PrimaryButton · SecondaryButton · IconButton · ScoreCard · BestScoreCard · RewardCard · MedalBadge · NewBestBadge · SoundToggle · MusicToggle |
| `Prefabs/UI/Screens/` | MainMenuPanel · TutorialPanel · GameplayHUD · PauseOverlay · GameOverPanel |

### Scenes

| Scene | Purpose |
|---|---|
| `Scenes/AmazingBricks.unity` | Playable game (build index 0) |
| `Scenes/MainMenu.unity` · `Tutorial.unity` · `Gameplay.unity` · `Pause.unity` · `GameOver.unity` | Standalone screen previews with sample data (in Build Settings, disabled) |

### Verification renders (`Builds/Verification/`)

Each of the 5 screen scenes is rendered at 1080 × 1920, 1179 × 2556 (iPhone 15 Pro safe area) and 1536 × 2048 (iPad), plus the runtime scene: 16 PNGs, regenerated by *Amazing Bricks › Capture Visual Verification Screenshots*.