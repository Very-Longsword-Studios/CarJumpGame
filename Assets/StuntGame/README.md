# Stunt Yard — Driving Test Plane (Phase 1)

Open `Assets/StuntGame/Scenes/CarTestPlane.unity` and press **Play**.

## Controls
| Action | Keys |
| --- | --- |
| Throttle | **W** / **Up** |
| Brake / reverse | **S** / **Down** |
| Steer | **A** / **D** or **Left** / **Right** |
| Powerslide / drift | Hold **Space** |
| Reset to start | **R** |

## PolyTrack-style handling
The controller follows the supplied Unity vehicle specification:

- **Raycast suspension** — four spring/damper rays, grounded at 2+ wheels.
- **Acceleration curve** — strong launch reaching roughly `47 m/s` (169 km/h) on the flat test plane; `maxSpeed` in the config is the curve's ceiling.
- **Progressive braking** — S brakes hard while moving, then engages reverse once nearly stopped.
- **Speed-sensitive steering** — 30° at low speed narrowing to 12° at top speed, with a steering-rack slew rate for smooth turn-in.
- **Stable yaw** — steering forces are clamped per wheel and yaw is damped/capped, so holding a turn at speed produces a controlled arc instead of a permanent spin.
- **Powerslide** — Space drops rear grip to 1.2 (front stays 3.6). Releasing Space mid-turn snaps rear grip to 4.4 and redirects part of the slide into forward velocity for a clean exit.
- **Frictionless body collider** — the car body uses a zero-friction physics material, so only the raycast tires generate grip and braking; the body cannot act as an invisible brake when it grazes the road.
- **Local downforce** — scales with speed along the car's own up axis (ready for loops/wall-rides).
- **Air control** — W/S pitch, A/D roll + yaw; angular damping rises when inputs are neutral.
- **Landing penalty** — tilted landings scrub horizontal speed based on surface alignment.

## Script layout
`Assets/StuntGame/Scripts/`
- `VehicleInputHandler.cs` — raw input polling, no smoothing.
- `VehicleConfig.cs` — ScriptableObject holding every tuning value.
- `RaycastWheel.cs` — one wheel's spring/damper, tire friction and drive force.
- `ArcadeCarController.cs` — Rigidbody orchestrator.
- `ChaseCamera.cs` — chase camera.

Tune handling by editing `Assets/StuntGame/VehicleConfig.asset` in the Inspector — no code changes needed.

## Test area
- 600 × 600 m stylised platform, 64 × 420 m main road, with solid walls on all four edges.
- 110 × 92 m open asphalt drift pad with cyan edges and a 7-cone slalom (visual only).
- Three ramps side by side, all starting at `z = 15`, arranged small → large from left to right:
  - Yellow **Small Ramp** (x = -20): 2.5 m rise over 20 m.
  - Cyan **Medium Ramp** (x = 0): 5 m rise over 24 m.
  - Purple **Large Ramp** (x = 20): 7.5 m rise over 28 m.
- W/S air pitch is disabled for now. A/D still roll and yaw in the air, and total air spin is capped; the chase camera stays level while the car is airborne.

No on-screen text or HUD is rendered — the view is clean for gameplay capture.

## Rebuilding
`Tools > Stunt Yard > Build Car Test Plane` regenerates the scene and config. It also rebuilds automatically if the scene is missing or `Assets/StuntGame/.rebuild` exists.
