# Billiard Sling (prototype)

Top-down 2D "billiard combat + sling" action prototype. Unity 6000.6.11f1, URP 2D, Input System.

Single-screen levels, fixed camera, physics-driven (Rigidbody2D) characters, placeholder flat-colored shapes.

## Features

- **Player movement** — the player (blue circle) follows the mouse cursor. Fast acceleration, low top speed, slows down on approach and settles on the cursor without jittering or orbiting.
- **Level obstacles** — Level01 is enclosed by walls along the edges of the screen and has four static obstacles (two boxes, two circles) to bank off and take cover behind.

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
  Prefabs/ObstacleBox.prefab     gray square, BoxCollider2D, Obstacle layer (walls + box obstacles)
  Prefabs/ObstacleCircle.prefab  gray circle, CircleCollider2D, Obstacle layer
  Sprites/Circle.png          white circle, 128 px at 128 PPU = 1 world unit; tinted by SpriteRenderer
  Sprites/Square.png          white square, same size/PPU as Circle.png
  Physics/Bouncy.physicsMaterial2D  shared billiard-like material (walls, obstacles; enemies later)
  Tests/PlayMode/             PlayMode tests, assembly "BilliardSling.Tests.PlayMode"
  Settings/                   URP / renderer / input action assets from the template
```

### Scene: Level01

- **Main Camera** — orthographic, size 5, at (0, 0, -10). Never moves. Visible area is 10 units tall (about 17.8 x 10 at 16:9).
- **Global Light 2D** — from the template.
- **Player** — prefab instance at the origin.
- **Level** — parent of all walls and obstacles (see below).

### Level geometry (Level01)

Walls and obstacles are instances of the obstacle prefabs, sized by transform scale. All are on the **`Obstacle`** layer (user layer 6) so later steering code can raycast/circlecast against them, and all are static colliders (no Rigidbody2D). Their colliders use the **Bouncy** physics material (set on both obstacle prefabs), see below.

| Object | Prefab | Center | Size |
|---|---|---|---|
| Wall_Top | ObstacleBox | (0, 4.75) | 17.78 x 0.5 |
| Wall_Bottom | ObstacleBox | (0, -4.75) | 17.78 x 0.5 |
| Wall_Left | ObstacleBox | (-8.64, 0) | 0.5 x 10 |
| Wall_Right | ObstacleBox | (8.64, 0) | 0.5 x 10 |
| Obstacle_Box_A | ObstacleBox | (-5, 1.5) | 1.5 x 1.5 |
| Obstacle_Box_B | ObstacleBox | (5, -1.5) | 1.5 x 1.5 |
| Obstacle_Circle_A | ObstacleCircle | (-2.5, -2.5) | diameter 1.5 |
| Obstacle_Circle_B | ObstacleCircle | (2.5, 2.5) | diameter 1.5 |

- The walls' outer edges are exactly the camera view at **16:9** (±8.89 x ±5); the walls sit inside the view, so the playable area is ±8.39 x ±4.5. The layout is fixed: at a narrower aspect (e.g. 16:10 or Free Aspect in a narrow Game view) the side walls are partly off screen; at a wider one there is empty space outside them. Set the Game view to 16:9.
- Obstacles are point-symmetric about the origin; nothing is within 2 units of the player spawn, and every gap (obstacle to wall, obstacle to obstacle) is wider than the player (1 unit).

### Physics

- Top-down: `Physics2D.gravity` is (0, 0) (Project Settings > Physics 2D), and bodies also use `gravityScale = 0`.
- Physics materials (`Assets/Physics/`), all values tunable in the assets:

  | Asset | Used by | `friction` | `bounciness` | Combine (friction / bounce) |
  |---|---|---|---|---|
  | `Bouncy.physicsMaterial2D` | walls and obstacles (via the ObstacleBox/ObstacleCircle prefabs); enemies later | 0 | 0.85 | Mean / Multiply |
  | `Player.physicsMaterial2D` | Player prefab's CircleCollider2D | 0 | 0 | Mean / Multiply |

  - Bounce is multiplied: two Bouncy bodies bank at 0.85 x 0.85 ≈ 0.72 of the normal speed; the player (bounciness 0) doesn't bounce, so it rests against walls/obstacles without jitter. Friction 0 lets bodies slide along walls instead of sticking.
  - A collider with **no** material uses Unity's default (friction 0.4, bounciness 0, bounce combine Maximum); Maximum outranks Multiply, so such a body bounces off walls at 0.85. Give every body one of the materials above.
  - Bounces only happen above `Physics2D.bounceThreshold` (default 1 unit/s).

### Input

- `MouseInput` reads `Mouse.current` directly (no action asset) and converts the cursor to a world point on z = 0 through the camera. Mouse buttons for later features should be read from `Mouse.current` the same way.
- Player Settings > Active Input Handling: Input System Package (New) (template default).

### Player (Player.prefab)

- Tag `Player`. Components: SpriteRenderer (Circle, light blue), Rigidbody2D (Dynamic, gravity scale 0, no damping, Interpolate, Continuous collision, rotation frozen), CircleCollider2D (radius 0.5, `Player` physics material), PlayerMovement.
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

PlayMode tests in `Assets/Tests/PlayMode/` (Window > General > Test Runner > PlayMode).

`PlayerMovementTests.cs`:

- accelerates to max speed in the expected number of physics steps and never exceeds it;
- reaches a fixed target and stays on it (no drift, near-zero velocity) for a second;
- follows a target circling faster than the player can, never exceeding max speed, then settles when it stops.

`LevelBoundsTests.cs` (loads Level01):

- the walls' outer edges match the camera view at 16:9, and every collider under `Level` is on the Obstacle layer, static, inside the view and clear of the spawn;
- the player driven into each of the four walls reaches it, never passes it, and then rests against it (no drift, near-zero velocity);
- the player driven into a box and a circle obstacle reaches it and never enters it.
