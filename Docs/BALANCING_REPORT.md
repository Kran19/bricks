# Amazing Bricks — Reference-Accurate Brick Placement & Balancing Guide

Configured via ScriptableObjects [BrickPatternConfig.asset](file:///D:/Games/bricks/Assets/Resources/BrickPatternConfig.asset), [DifficultyConfig.asset](file:///D:/Games/bricks/Assets/Resources/DifficultyConfig.asset), and [GameConfig.asset](file:///D:/Games/bricks/Assets/Resources/GameConfig.asset).

---

## 1. Brick Types & Visual Accuracy

- **Pure white background (`#FFFFFF`):** configured in `GameConfig.backgroundColor` and `Main Camera`.
- **Black faceted diamond player:** `PlayerController` + `PlayerPhysics` with forgiving `0.78×` inner hitbox.
- **Horizontal rectangular bricks (`BrickObstacleType.HorizontalRectangle`):**
  - Clean flat pastel geometry (zero heavy 3D bevels or drop shadows) in **Pastel Purple (`#C793C4`)**, **Pastel Mint (`#B4F0D0`)**, and **Pastel Blue (`#8AB4F8`)**.
  - Consistent thin visual thickness (`0.50 u`) with varied widths placed on an 8-column virtual grid (`LeftHorizontal`, `RightHorizontal`, `CenterHorizontal`, `SplitAsymmetric`, `ThreeSection`).
- **Compact small square bricks (`BrickObstacleType.SmallSquare`):**
  - `0.42 × 0.42 u` flat geometric squares positioned neatly on virtual grid columns **between** horizontal rectangular formations, strictly outside the validated flight corridor.

---

## 2. Decoupled Architecture

| Class | Responsibility |
|---|---|
| `BrickPatternConfig` | ScriptableObject holding virtual grid columns/rows, thin rectangular thickness, small square size, pastel blue/purple/mint palette, safe-passage floors, and per-level placement rules. |
| `BrickPatternGenerator` | Virtual-grid staggered placement algorithm generating varied-width Left, Right, Center, Asymmetric Split, and Three-Section formations + between-formation small squares. |
| `BrickFormation` | Formation data model (`BrickFormationData`) and pooled runtime formation container managing 3 horizontal + 2 square `BrickObstacle` children. |
| `BrickObstacle` | Clean geometric sprite rendering, forgiving inset 2D collider sizing, and collision hazard tagging. |
| `BrickMovement` | Decoupled smooth horizontal oscillation, telegraphed disappearing/blinking, smooth rotation, dual-harmonic Master timing, and `FreezeInPlace()`. |
| `BrickPoolManager` | Dedicated pre-warmed object pool for `BrickFormation` instances (0 runtime GameObject allocations during gameplay). |
| `PatternValidator` | 7-point mathematical safe-passage & zero-overlap validator + exhaustive BFS `IsReachable(...)` solver. |
| `DifficultyManager` | Progressive level & score difficulty controller enforcing physical gap and reaction-time floors. |

---

## 3. Level Progression

| Level | Score | Placement Behavior |
|---|---:|---|
| **Level 1** | 0–2 | Few bricks, large gaps (`62–72%`), simple staggered Left / Right / Asymmetric horizontal formations, slow tempo, easy avoidance. |
| **Level 2–3** | 3–6 | Introduces compact small square obstacles between formations + floating Center horizontal bricks while keeping generous passages (`58–68%`). |
| **Level 4–6** | 7–14 | Alternates Left, Right, Center, and Split positions with visibly varied horizontal brick widths (`54–64%`). |
| **Level 7–10** | 15–24 | Combines horizontal rectangular formations with single and staggered dual small square obstacles (`48–58%`). |
| **Level 11+** | 25+ | Gradually introduces moving small squares, moving horizontal rectangular bricks (`Score 41+`), telegraphed disappearing bricks (`Score 61+`), and dynamic Master timing (`Score 101+`), always keeping mathematically validated avoidance routes (`≥ 38%` floor). |

---

## 4. Verification Summary

- **EditMode (`74 / 74 passed`, 28.25 s):** verifies varied widths, consistent `0.50 u` thickness, small squares between formations at varied columns, staggered non-uniform placement, 7-point `PatternValidator` checks, exhaustive BFS reachability, pastel Blue/Purple/Mint palette on pure white `#FFFFFF`, and 0-allocation `BrickPoolManager` reuse.
- **PlayMode (`13 / 13 passed`, 66.35 s):** verifies live gameplay in `AmazingBricks.unity` with `BrickPatternGenerator` enabled, novice survival clearing Level 1–6 cleanly into Score `11+`, full input/collision/pause/restart/persistence flows, and 40-second soak pooling stability.
