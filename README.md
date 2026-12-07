# Beyond the Blue

Stylized 3D turn-based anime gacha RPG built in **Unity 6 (`6000.6.11f1`, URP)** — original high-adventure fantasy set across **High Blue** (Sky Islands), **Deep Blue** (Underwater Sanctuaries), and **The Meridian Gate**.

## Core Pillars (Step 0 Playable Prototype)
* **4-Pillar Turn-Based Combat:** Action-Value turn queue, shared Squad SP, **Mettle (`MT`) / Temper** coating (`T1/T2` pierces Phase-Class `-80%` intangibility & amplifies Guard Break), and **Out-of-Turn Ultimate Cut-Ins**.
* **Model-C Character + Driftfruit Coexistence:** Complete signature characters paired with **1-of-1 non-dupe swappable Driftfruits** (Paradox / Shift / Phase) — or run Fruitless as **The Unbitten** (`5 Max MT`, `+20%` Guard Break, Null-Brine silence immunity).
* **Custom URP Anime Toon Shader:** `Assets/_Project/Art/Shaders/BTB_AnimeToon.shader` with 2-step warm cel shading, baked smooth vertex-color outlines, Fresnel rim light, and live molten-gold **Temper** coating — wired onto our rigged Humanoid hero **Soraia Kael** (`Prefab_SoraiaKael.prefab`).
* **Offline-First Model-C Gacha Engine:** Unified banner with independent 5★ Character (`70` hard pity) and 5★ Driftfruit (`80` hard pity, strict non-dupe pool) counters persisted via swappable `IEconomyService` (`JsonLocalEconomyService`).

## Quick Start (Unity 6000.6.11f1)
1. Open this folder in **Unity Hub** using **Unity `6000.6.11f1`**.
2. In the top menu bar, click **`Beyond The Blue → 0. Open Step 0 Sky Arena Scene`** (or open `Assets/_Project/Scenes/Step0_SkyArena.unity` in the Project window).
3. Press **Play**.

### Prototype Controls
| Key | Action |
| :--- | :--- |
| `1` / `2` / `3` / `4` | Cast Basic / Signature Style / Driftfruit (or Unbitten Oath) / Burst |
| `Shift` | Toggle **Temper** coating (`0 / 1 / 2 MT` — shatters Boss Phase Veil & Guard) |
| `Q` / `E` / `R` | Trigger **Out-of-Turn Burst Cut-In** for Party Slot 1 / 2 / 3 (works mid-enemy turn!) |
| `F` | Open live **Model-C Fruit Swapper** (swap Fruits / Unbitten on Ren during your turn) |
| `G` | Open **Model-C Dual-Track Gacha Tester** (`1x` / `10x` pulls + local JSON save) |

## Project Layout
```text
Assets/_Project/
├── Art/
│   ├── Characters/Kael/   # Rigged Humanoid FBX (67 bones, 1.65m, smooth outline normals) + 2K maps
│   └── Shaders/           # BTB_AnimeToon.shader (URP 17 cel + outline + live Temper FX)
├── Data/                  # Immutable ScriptableObjects (Characters, Fruits, Skills, Effects, Banners)
├── Prefabs/               # Prefab_SoraiaKael.prefab
├── Scenes/                # Step0_SkyArena.unity
└── Scripts/
    ├── Combat/            # CombatStateMachine, CombatMath, CombatUnitRuntime, ActionQueue, Visuals, Camera
    ├── Core/              # Enums, BattleConstants
    ├── Data/              # ScriptableObject blueprints & Strategy Pattern SkillEffects
    ├── Editor/            # BeyondTheBlueSetupTool (one-click scene/data generator & self-tests)
    ├── Gacha/             # Pure C# Model-C GachaEngine & IEconomyService (local JSON)
    └── UI/                # Step0BattleHUD
```
