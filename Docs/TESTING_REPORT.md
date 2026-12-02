# Amazing Bricks — Testing Report

Automated tests were executed against Unity `6000.3.29f1` in batchmode. Raw NUnit XML outputs are saved in `Builds/Performance/results_EditMode.xml` and `Builds/Performance/results_PlayMode.xml`.

## Summary

| Suite | Passed | Failed | Skipped | Duration |
|---|---:|---:|---:|---:|
| EditMode (`AmazingBricks.EditModeTests`) | 74 / 74 | 0 | 0 | 28.25 s |
| PlayMode (`AmazingBricks.PlayModeTests`) | 13 / 13 | 0 | 0 | 66.35 s |
| **Total** | **87 / 87** | **0** | **0** | **94.60 s** |

## EditMode Tests (74)
- **Reference-Accurate Brick Placement System (`BrickPlacementSystemTests` — 10 tests):**
  - `BrickPlacement_RectangularBricksHaveVariedWidthsAndConsistentThickness` — verifies varied rectangular widths across formations and consistent thin thickness (`0.50 u`).
  - `BrickPlacement_SmallSquaresAppearBetweenFormationsAtVariedPositions` — verifies Level 1 ease (clean horizontal formations), Level 2–3 compact small squares introduced between formations, Level 7–10+ combined dual squares, and varied horizontal grid columns.
  - `BrickPlacement_FormationsAreStaggeredAndNeverIdenticalOrUniform` — verifies Left, Right, Center, and Asymmetric Split staggered formations with zero consecutive duplicate styles and varied passage positions.
  - `BrickPlacement_AllFormationsPass7PointValidationAndExhaustiveBFS` (4 seeds × 7 score probes) — proves 7-point safe-passage validation (`PatternValidator.ValidateFormation`) and exhaustive BFS reachability (`PatternValidator.IsReachable`).
  - `PatternValidator_RejectsBlockedNarrowOverlappingAndTooFastFormations` — rejects blocked formations, narrow passages, brick overlap, and over-speed motion.
  - `BrickPlacement_UsesPastelBluePurpleMintPaletteAndPureWhiteBackground` — verifies pastel Purple/Mint/Blue palette and `#FFFFFF` background.
  - `BrickPoolManager_PrewarmsAcquiresFreezesAndRecyclesWithoutRuntimeAllocations` — verifies zero runtime GameObject instantiations.
- **Score-Based Progression & Balancing (`GameBalancingTests`, `GameplaySystemsTests`, `AmazingBricksEditModeTests` — 64 tests):**
  - Full score-band boundaries, smooth monotonic curve, anti-repetition, 9,000 analytic validations, 432 BFS reachability proofs, forgiving hitboxes, state machine, persistence (`SaveManager` v3 checksum + `.bak`), audio, haptics, safe area, camera scaling, UI theme tokens, and prefab/scene integrity.

## PlayMode Tests (13)
1. `Flow_MenuHowToPlayPlayPauseResumeScoreGameOverRestartHome`
2. `Input_KeyboardAndTouchDriveDirectionalJumpsWithDebounce`
3. `Collision_TriggersGameOverExactlyOnce`
4. `Restart_StartsACleanSessionAndResetsDifficulty`
5. `Difficulty_TransitionGivesFeedbackAndSpeedsUpPlayer`
6. `Mechanics_DisappearingAndRotatingBricksBehaveAndResetCleanly`
7. `Balancing_NovicePlayerSurvivesLevel1Easily` (novice autoplay bot cleanly clears opening staggered formations on the live `BrickPatternGenerator` scene into Score `11+`)
8. `Collision_RecordsDeathCauseClearly`
9. `Lifecycle_AppInterruptionPausesRunAndFlushesBestScore`
10. `Persistence_BestScoreSurvivesApplicationRestart`
11. `UI_EveryButtonWorks`
12. `Scenes_AllPreviewScenesLoadWithoutErrors`
13. `Soak_AutoplayRecyclesObstaclesWithoutCreatingObjectsOrLeaking` (40-second soak confirming 0 runtime obstacle allocations and bounded managed heap)
