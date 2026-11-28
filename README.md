# Billiard Sling (prototype)

Top-down 2D "billiard combat + sling" action prototype. Unity 6000.6.11f1, URP 2D, Input System.

Single-screen levels, fixed camera, physics-driven (Rigidbody2D) characters, placeholder flat-colored shapes.

## Features

- **Player movement** — the player (blue circle) follows the mouse cursor. Fast acceleration, low top speed, slows down on approach and settles on the cursor without jittering or orbiting.

## Controls

| Input | Action |
|---|---|
| Mouse position | Player moves toward the point under the cursor |

## Project layout

```
Assets/
  Scenes/Level01.unity        the only scene (only entry in Build Settings)
  Scripts/                    runtime code, assembly "BilliardSling" (namespace BilliardSling)
    Input/MouseInput.cs       the one place the mouse is read (new Input System, Mouse.current)
    Player/PlayerMovement.cs  cursor-following steering on the player's Rigidbody2D
  Prefabs/Player.prefab
  Sprites/Circle.png          white circle, 128 px at 128 PPU = 1 world unit; tinted by SpriteRenderer
  Tests/PlayMode/             PlayMode tests, assembly "BilliardSling.Tests.PlayMode"
  Settings/                   URP / renderer / input action assets from the template
```

### Scene: Level01

- **Main Camera** — orthographic, size 5, at (0, 0, -10). Never moves. Visible area is 10 units tall (about 17.8 x 10 at 16:9).
- **Global Light 2D** — from the template.
- **Player** — prefab instance at the origin.

### Physics

- Top-down: `Physics2D.gravity` is (0, 0) (Project Settings > Physics 2D), and bodies also use `gravityScale = 0`.

### Input

- `MouseInput` reads `Mouse.current` directly (no action asset) and converts the cursor to a world point on z = 0 through the camera. Mouse buttons for later features should be read from `Mouse.current` the same way.
- Player Settings > Active Input Handling: Input System Package (New) (template default).

### Player (Player.prefab)

- Tag `Player`. Components: SpriteRenderer (Circle, light blue), Rigidbody2D (Dynamic, gravity scale 0, no damping, Interpolate, Continuous collision, rotation frozen), CircleCollider2D (radius 0.5), PlayerMovement.
- `PlayerMovement` runs in `FixedUpdate`. Each step it computes a desired velocity toward the target (full `maxSpeed`, scaled down linearly inside `arrivalRadius`, zero inside `stopRadius`) and applies an impulse that moves the current velocity toward it by at most `acceleration * fixedDeltaTime`. Because the desired velocity never exceeds `maxSpeed`, the steering never pushes the player past `maxSpeed`; if something else (a collision) does, steering brings it back down at the acceleration rate.
- Tests (and only tests) can replace the cursor target with `SetTargetOverride(Vector2?)`; `null` goes back to the cursor.

#### Tunable values (PlayerMovement, on the prefab)

| Field | Default | Meaning |
|---|---|---|
| `maxSpeed` | 6 | Top speed, units/s |
| `acceleration` | 60 | Max velocity change, units/s² (0 → top speed in 0.1 s) |
| `arrivalRadius` | 1.5 | Distance at which the player starts slowing down |
| `stopRadius` | 0.01 | Distance treated as "arrived" |
| `worldCamera` | (empty = Camera.main) | Camera used to convert the cursor to world space |

## Tests

PlayMode tests in `Assets/Tests/PlayMode/PlayerMovementTests.cs` (Window > General > Test Runner > PlayMode):

- accelerates to max speed in the expected number of physics steps and never exceeds it;
- reaches a fixed target and stays on it (no drift, near-zero velocity) for a second;
- follows a target circling faster than the player can, never exceeding max speed, then settles when it stops.
