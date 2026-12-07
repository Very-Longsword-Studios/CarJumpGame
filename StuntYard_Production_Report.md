# STUNT YARD
## Single-Player Ramp Stunt Car Game — Production Report

**Document:** Game Design Document + Technical Design + Development Pipeline
**Version:** 1.0
**Date:** 2026-11-19
**Status:** PRE-PRODUCTION — AWAITING APPROVAL
**Target:** Unity 6.3 LTS (6000.3.24f1), URP 17.3, Windows standalone / Editor

---

## 1. Executive Summary

**Stunt Yard** is a short-session, single-player arcade stunt game built around the Kenney Car Kit already present in this project. The player drives a stylised race car around a compact looping circuit, launches off oversized ramps, and scores points for airtime, flips, rolls, spins, clean landings, rings, boosts and smashed cones. A 120-second timer creates a simple, repeatable score-attack loop.

The prototype is intentionally **code-first**: a small set of focused C# scripts plus an editor-side builder generate a fully editable Unity scene. This avoids hand-authoring complex scene YAML and keeps every tuning value exposed in the Inspector.

**Why this concept fits the assets:** the pack contains 50 vehicle models in FBX/GLB/OBJ, wheels as separate mesh groups, cones and debris — enough for a complete stunt toy without external art. The car model was verified from its OBJ data: nose along **+Z**, wheel axle along **X**, wheel radius ≈ 0.3 units at native scale.

**Project state at time of writing:** clean Unity 6 URP template. Only `SampleScene`, default URP settings, the new Input System and the Kenney pack are present. No game code or generated assets exist yet.

---

## 2. Project Context & Asset Audit

| Item | Finding | Implication |
| --- | --- | --- |
| Unity version | 6000.3.24f1 | Use `Rigidbody.linearVelocity`, not legacy `velocity` |
| Render pipeline | URP 17.3 | `Universal Render Pipeline/Lit` shader for materials |
| Input | New Input System only (`activeInputHandler: 1`) | Use `Keyboard.current` / `Gamepad.current`; legacy `Input` would throw |
| Scene | `Assets/Scenes/SampleScene.unity` only | New scene will be generated, not edited by hand |
| Kenney Car Kit | `Assets/kenney_car-kit/`, 527 files, ~14.26 MB | 50 models per format; textures, preview, license included |
| Chosen models | `race.fbx`, `wheel-default.fbx`, `cone.fbx`, 3 debris FBX | All references resolved via `AssetDatabase` at build time |
| Car geometry | Width 1.3, length 2.56, nose +Z; wheels separate groups | Hide model wheels; animate separate Kenney wheels |
| Editor refresh | Unity only reimports on window focus in this environment | Focus editor after file writes to trigger compilation |

**Asset risk:** the Kenney pack is left untouched. All generated content lives under `Assets/StuntGame/`.

---

## 3. Product Definition

### 3.1 Vision statement
> A pick-up-and-play arcade stunt sandbox where hitting a ramp feels immediately rewarding, every jump tells a story through trick call-outs, and beating your own score is one more run away.

### 3.2 Design pillars
1. **Zero-friction fun** — Play → countdown → driving within 3 seconds. No menus, no loading, no tutorials beyond an on-screen control strip.
2. **Exaggerated physicality** — Soft suspension, big air, forgiving air control and dramatic camera FOV shifts. Fun beats realism.
3. **Readable reward** — Every trick produces an instant, colour-coded text pop-up and a score change. The player always knows what they earned.
4. **Stylised clarity** — Flat saturated colours, bold silhouettes, uncluttered geometry. No photorealism, no visual noise.

### 3.3 Target session
- **Length:** 120 seconds plus a 3-second countdown.
- **Loop:** drive → hit ramp → perform trick → land → bank combo → repeat.
- **Failure:** no game-over. Falling or flipping simply respawns the car with a small time cost.

### 3.4 Success criteria (prototype)
- A tester can drive, jump and score without instruction beyond the HUD hint.
- At least three distinct trick types are achievable within the first minute.
- No runtime exceptions, missing scripts, or stuck-state soft locks.
- The whole scene is regenerable from one menu command.

---

## 4. Game Design Document

### 4.1 Core gameplay loop

```
Countdown → Drive circuit → Boost → Hit ramp → Airborne
     ↑                                            ↓
Restart ← Time up ← Score banked ← Landing/combo ← Tricks (flip/roll/spin/airtime)
```

### 4.2 Driving model

| Subsystem | Design |
| --- | --- |
| Suspension | Four downward raycasts from mount points; spring + damper force at each contact. Soft, bouncy, tolerant of landing angles. |
| Drive | Per-wheel forward force, speed-capped; rear-wheel braking/reverse; AWD bias for stability. |
| Steering | Front-wheel force direction rotated by up to 30°, plus speed-scaled yaw assist for tight, arcade turns. |
| Grip | Lateral velocity damped per wheel; handbrake cuts rear grip to 22% for drifts. |
| Downforce | Scales with speed so high-speed landings stay planted. |
| Boost | Pad boost (temporary, strong) and manual Shift boost (refilling meter). Raises speed cap and adds FOV kick. |
| Air control | W/S = pitch, A/D = roll, Q/E = yaw. Deliberately generous torque so players can rotate a car in 1–2 seconds. |
| Recovery | Auto-upright after 1.5 s inverted; respawn at start if below y = -20; R key manual reset. |

### 4.3 Trick & scoring system

| Event | Base points | Notes |
| --- | --- | --- |
| Airtime | 90 / second | Paid on landing; scaled by combo |
| Front / back flip | 750 | One full 360° pitch rotation |
| Barrel roll | 700 | One full 360° roll |
| 360 spin | 550 | One full 360° yaw |
| Big air | 900 | Airborne > 2.0 s, once per jump |
| Clean landing | 300 | Upright on touchdown (up·worldUp > 0.55) |
| Boost pad | 250 | Each activation, 1.5 s cooldown |
| Score ring | 500 | Drive through floating ring |
| Cone smash | 100 | Spawns Kenney debris with simple physics |

**Combo rules:** each trick during one airborne segment increments the combo counter. Landing payouts are multiplied by the combo. A rough landing forfeits the multiplier. The counter resets at the start of the next jump. Slow rotational drift is filtered out so points cannot be farmed on slopes.

### 4.4 Level design

**Layout:** two 16 m-wide straights at x = 0 and x = 36, joined by 180° arc turns (radius 18 m) at each end — a continuous closed loop. Ground is a 230 m grass plane; road top at y ≈ 0.23. Camera clear colour + linear fog replace a skybox.

| Feature | Position | Size / height | Purpose |
| --- | --- | --- | --- |
| Ramp A — Warm Up | straight A, z = -6 | 12 × 12 m, 3.2 m high | Teach jumping |
| Ramp B — Big Air | straight A, z = 19 | 12 × 14 m, 5 m high | Big-air / big combos |
| Ramp C — Reverse | straight B, z = 8, facing -Z | 12 × 13 m, 4.2 m high | Variety on return lane |
| Ramp D — Kicker | straight B, z = -24, facing -Z | 10 × 10 m, 2.6 m high | Quick style points |
| Boost strips | before each ramp | 11 × 3.2 m | Build launch speed |
| Score rings | above ramps A, B, C | radius 2.6 m | Aim target mid-air |
| Cone slaloms | both straights | 16 cones total | Optional risk/reward |
| Gantry signs | start / finish | 3D text "STUNT YARD" / "GO BIG!" | Landmarks |

**Flow notes:** ramps have yellow side rails and slope stripes for readability. Turns are wide enough to carry speed without requiring braking. No hazards that can hard-stop the player.

### 4.5 Game modes & session structure

- **Mode:** single-player timed score attack (only mode in v1).
- **States:** `Countdown → Playing → Finished`.
- **HUD:** score (top-left), time (top-right), speed + boost meter (bottom-left), combo banner (top-centre), trick pop-ups (right), control strip (bottom-centre).
- **Results:** dark overlay with final score and "Press Enter to run it back".

### 4.6 Feedback & juice

- Speed-sensitive FOV: 62° cruising → 76° at top speed, +7° while boosting.
- Camera pulls back and up with speed, with obstacle raycast to avoid clipping.
- Trick pop-ups rise and fade in colour-coded text (cyan flips, green landings, pink combos).
- Boost pads use emissive cyan material; rings alternate pink/yellow segments.
- Cone impacts scatter Kenney debris with random velocities.

### 4.7 Art direction

Flat-shaded, saturated URP Lit materials: grass green, charcoal road, orange ramps with yellow rails, cyan boost, pink/purple/blue scenery. Low-poly hills, grouped sphere clouds, grandstands and flood lights create a toy-like "stunt yard" atmosphere. No textures beyond the Kenney colormap on the car.

### 4.8 Audio (v2 / optional)
Not in v1 scope. Recommended later additions: engine loop with pitch mapped to speed, boost whoosh, landing thud, trick chime, countdown beeps, UI confirm. No audio assets currently exist in the project.

---

## 5. Technical Design

### 5.1 Architecture

```
Input (StuntInput)──┐
                    ├─→ ArcadeCarController (physics + wheels + recovery) ─→ Rigidbody
GameManager ────────┘            │                                        │
   │                             ├─→ StuntCamera (follow + FOV)            ├─→ Physics
   ├─→ trick detection ←─────────┘                                        │
   ├─→ score / combo / timer                                              │
   ├─→ OnGUI HUD                                                          │
   └─← TrackFeatures (BoostPad, ScoreRing, BreakableProp) ←── triggers ───┘

Editor: StuntSceneBuilder ──→ Materials + Scene + Build Settings
```

### 5.2 File plan

```
Assets/StuntGame/
  Scenes/StuntYard.unity
  Materials/                      generated .mat assets
  Scripts/
    StuntInput.cs                 input abstraction (new Input System + legacy fallback)
    ArcadeCarController.cs        car physics, boost, recovery
    StuntCamera.cs                chase camera
    StuntGameManager.cs           state, scoring, trick detection, HUD
    BoostPad.cs                   trigger boost strip
    BreakableProp.cs              smashable cone + debris
    ScoreRing.cs                  ring trigger
  Editor/
    StuntSceneBuilder.cs          menu-driven procedural scene builder
  README.md                       controls + edit points
```

**Constraint:** one `MonoBehaviour` per file. Unity cannot reliably serialize multiple MonoBehaviour classes from a single source file; doing so produces "referenced script is missing" warnings on scene reload.

### 5.3 Key technical decisions

| Decision | Rationale |
| --- | --- |
| Raycast suspension instead of WheelCollider | Simpler tuning, more arcade feel, naturally supports flips and big landings |
| Runtime-generated scene via editor script | Avoids hand-editing Unity YAML; scene remains fully editable afterwards |
| OnGUI for HUD | No UGUI prefabs or font assets required; fast and reliable |
| `ForceMode.Force` with car mass = 1 | Avoids API differences between force modes in `AddForceAtPosition` |
| Materials saved as `.mat` assets | Recolourable in Inspector; survive scene rebuilds |
| Builder runs only when scene missing or `.rebuild` flag present | Manual scene edits are never silently overwritten |
| Car on layer 2 (Ignore Raycast) | Suspension rays ignore the car body; physics collisions still work |

### 5.4 Performance budget
Target 60 FPS on a mid-range laptop. The scene contains ~335 GameObjects, ~243 MeshFilters and ~26 MonoBehaviours — well within budget. No runtime mesh generation, no per-frame allocation-heavy code, no dynamic lights.

---

## 6. Development Pipeline

### 6.1 Phase overview

| Phase | Goal | Exit criteria |
| --- | --- | --- |
| **0 — Pre-production** | Approve this document; freeze scope | Signed-off GDD and task list |
| **1 — Vertical slice** | One drivable car on one ramp with scoring | Car drives, jumps, flips, scores; camera follows; HUD readable |
| **2 — Content complete** | Full loop, all ramps, features, props | Complete playable 120 s run with all scoring events |
| **3 — Polish** | Tuning, feedback, visual consistency | Feel approved; no visual glitches; README written |
| **4 — QA & hand-off** | Verification and documentation | Zero known blockers; clean project state |

### 6.2 Task breakdown

| # | Task | Phase | Depends on | Deliverable |
| --- | --- | --- | --- | --- |
| T1 | Input abstraction (`StuntInput`) | 1 | — | Script |
| T2 | Car controller: suspension, drive, steering, grip | 1 | T1 | Script + Inspector fields |
| T3 | Air control, boost, recovery | 1 | T2 | Script |
| T4 | Chase camera | 1 | T2 | Script |
| T5 | Game manager: state, timer, scoring, tricks | 1 | T2 | Script |
| T6 | OnGUI HUD | 1 | T5 | Script |
| T7 | Materials + lighting setup in builder | 2 | — | Editor script |
| T8 | Road loop + ramps + start gantries | 2 | T7 | Scene geometry |
| T9 | Kenney car rig (body + animated wheels) | 2 | T2, T7 | Scene rig |
| T10 | Boost pads, rings, breakable cones | 2 | T5, T7 | Scripts + scene objects |
| T11 | Scenery: clouds, hills, grandstands, lights | 2 | T7 | Scene props |
| T12 | Build settings + auto-open generated scene | 2 | T8 | Editor script |
| T13 | Compile verification, missing-script audit | 2 | T1–T12 | Clean console |
| T14 | Play-mode smoke test | 3 | T13 | Exception-free run |
| T15 | Physics & scoring tuning | 3 | T14 | Updated Inspector defaults |
| T16 | README + final cleanup | 4 | T15 | Documentation |

### 6.3 Milestone schedule (relative working days)

- **Day 1:** Phase 0 approval; T1–T6 (vertical slice scripts).
- **Day 2:** T7–T12 (builder + full level); first playable scene.
- **Day 3:** T13–T15 (verification, smoke test, tuning).
- **Day 4:** T16, final QA and hand-off.

*Estimate assumes a single developer with Unity familiarity and no scope changes.*

### 6.4 Definition of Done
- Scripts compile with zero errors.
- Generated scene contains zero missing-script references.
- Play mode runs for a full 120 s with no exceptions or soft locks.
- Car can drive both lanes, clear all four ramps, trigger every scoring type.
- All public tuning values documented in README.
- `Assets/kenney_car-kit/` unmodified.
- Unity left on `StuntYard.unity` with no unsaved changes.

---

## 7. Risk Register

| Risk | Likelihood | Impact | Mitigation |
| --- | --- | --- | --- |
| Unity does not auto-refresh changed files | High | Medium | Focus editor window after each file batch to force reimport |
| Multiple MonoBehaviours in one file | Medium | High | Strict one-class-per-file rule; GUID audit after scene build |
| Unity 6 API differences (`shadowDistance`, `velocity`) | Medium | Medium | Verified during first build; omit unsupported properties |
| Car feels floaty or uncontrollable | Medium | High | Expose suspension/grip values; tuning phase after smoke test |
| Ramps too steep / jumps unreachable | Medium | Medium | Ramp angles ≤ 22°; rings sized with generous trigger volumes |
| Auto-builder overwrites manual edits | Low | Medium | Rebuild only on missing scene or explicit `.rebuild` flag |
| Missing font on non-Windows machines | Low | Low | Fallback font list in HUD and 3D signs |

---

## 8. QA & Test Plan

1. **Static:** compile check; scene script-GUID audit; verify no files written inside `kenney_car-kit`.
2. **Smoke:** enter Play, wait through countdown, confirm HUD appears and car settles on ground.
3. **Driving:** accelerate, brake, steer both directions, handbrake turn, boost; confirm camera follows without clipping.
4. **Stunts:** hit each ramp; attempt flip, roll, spin; confirm pop-ups and score changes.
5. **Features:** drive through ring, over boost pad, into cone; confirm scoring and debris.
6. **Recovery:** flip car and wait for auto-upright; drive off edge and confirm respawn; press R.
7. **Session:** let timer expire; confirm results overlay and Enter restart.
8. **Regression:** rebuild scene from menu and confirm all references still resolve.

---

## 9. Scope Management

**MVP (committed):** items T1–T16 above.
**Nice-to-have (only if MVP is smooth):** engine audio, particle trails, skid marks, second car skin, checkpoint split times.
**Explicitly out of scope:** multiplayer, AI opponents, mobile controls, leaderboards, damage/destruction beyond cones, procedural levels, cinematics.

---

## 10. Open Decisions for Approval

| # | Question | Recommended default |
| --- | --- | --- |
| D1 | 120-second timer or untimed free roam? | 120-second score attack |
| D2 | Car model? | Kenney `race.fbx` |
| D3 | Level shape? | Looping two-lane circuit |
| D4 | Manual boost meter included? | Yes |
| D5 | Audio in v1? | No — v2 |
| D6 | Generate scene automatically on first compile? | Yes, with rebuild flag |

---

## 11. Approval Gate

Implementation has **not started**. On approval (and answers to D1–D6, or "use recommended defaults"), work begins at Phase 1 Task T1. Any change to the scope table above should be agreed before Phase 2.

**End of report.**
