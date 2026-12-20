# Billiard Sling (prototype)

Top-down 2D "billiard combat + sling" action prototype. Unity 6000.6.11f1, URP 2D, Input System.

Single-screen levels, fixed camera, physics-driven (Rigidbody2D) characters, placeholder flat-colored shapes.

## Features

- **Player movement** — the player (blue circle) follows the mouse cursor. Fast acceleration, low top speed, slows down on approach and settles on the cursor without jittering or orbiting.
- **Level obstacles** — Level01 is enclosed by walls along the edges of the screen and has four static obstacles (two boxes, two circles) to bank off and take cover behind.
- **Base enemy** — red circles spawned at random free spots that chase the player, steering around obstacles and each other. They have health (bar above them) and are always grabbable by the tether. While moving faster than their walk speed (thrown, slung or knocked flying) their AI pauses, so they coast freely, and it resumes once they slow to walk speed. Death knocks them out for good (dark blue, inert) and they are removed some time after. The non-lethal knock-out ("stun") from a single big hit is disabled (code kept, see [Behaviour](#behaviour)).
- **Quick hit** (disabled) — the `PlayerQuickHit` component is disabled on the Player prefab, so it never fires (left click now belongs to the tether); the code, the `Flash` child and the tuned values are kept. When enabled, left click hits everything on the Enemy layer in a circle around the player: each enemy is damaged once and knocked back a little, away from the player. A white circle flashes over the hit area. Short cooldown.
- **Tether / sling** — hold LMB to shoot a tether; it aims itself: at the closest enemy within reach (every enemy is grabbable), else the closest projectile within reach, else the closest grabbable thing anywhere, and only with no enemies and nothing to grab at the cursor (see [Tether](#tether-on-the-player) for the full rules). If the auto-aimed target is grabbable and within the tether's reach (`maxDistance`, centre distance), it is grabbed instantly on press, even with obstacles in between; only the drawn tip still travels out to it at `tipSpeed`. Otherwise the tip flies as a real projectile: it reels back on release, at max distance, or when it hits anything that can't be grabbed. Hitting a grabbable target (an enemy or an inanimate grabbable) attaches it if it is within the tether's reach (`maxDistance`), on a slack rope of its own length (`ropeLength`), wherever it was grabbed: it goes taut only at that length (a target grabbed farther away is pulled in to it), so move away to pull and swing it. While it is at or above the speed threshold it is damaging (momentum-based damage) and the line turns red. Release LMB to throw it; a fast throw gets the target's throw effect (base enemy: twice the speed, double damage).
- **Score** — starts at 0, shown as a number at the top centre of the screen. A damaging sling hit (any slung or thrown body: enemy or inanimate grabbable) on a living enemy scores 5; a hit that kills it scores 15 (5 + 10, one gain). A number pops up where it happened, coloured by the amount, rises and fades out. See [Score](#score).
- **Inanimate grabbables** — four ochre squares placed in Level01. Always grabbable by the tether; they deal the same momentum-based damage as a slung enemy (while held and after a fast throw), but have no health, no AI and no throw effect.
- **Targets** (one `TargetGroup` instance placed in Level01, at (12.16, -0.25)) — static level pieces with a green hittable zone and a grey non-hittable frame. Hitting a hittable zone with a damaging projectile (any slung/thrown body, while it would deal damage) scores that zone's value (set per zone on the target's root); the frame only bounces. A **target group** holds several targets, one of them the final target, which scores extra points. Score is raised through `ScoreEvents`.
- **Controls guide** — a list of the controls in the top left, visible at start; Tab hides / shows it. While it is hidden, "Tab: show controls" is shown at the top centre, below the score (see [Controls guide](#controls-guide-controlsguideprefab)).
- **Slow motion** — RMB slows time to a fraction of normal speed at once, keeps it slow for a while, fades back to normal speed, then the ability cools down. "slow-mo available" is shown in the top right while it can be used (see [Slow motion](#slow-motion-slowmotion-in-level01)).

## Controls

Level01 (for the BodySling scene see [Scene: BodySling](#scene-bodysling)):

| Input | Action |
|---|---|
| Mouse position | Player moves toward the point under the cursor |
| Hold LMB | Shoot the tether at the auto-aimed target (no enemies and nothing to grab = toward the cursor); while attached, swing the target by moving |
| Release LMB | Reel the tether back, or throw the attached target |
| Right mouse button | Slow motion (when "slow-mo available" is shown) |
| Tab | Show / hide the controls guide (visible at start; while hidden, "Tab: show controls" is shown below the score) |
| Esc | Load the scene menu (scene `SceneMenu`; in every scene with BaseLevelObjects) |

HUD: the score at the top centre of the screen.

## Project layout

```
Assets/
  Scenes/SceneMenu.unity      scene selection menu (first in the Build Settings scene list: the game starts here)
  Scenes/Level01.unity        tether level (not in the Build Settings list)
  Scenes/BodySling.unity      body sling variation (second in the list)
  Scenes/BodySling Museum.unity  (third in the list)
  Scenes/BullseyeFunnel.unity body sling: bullseye in the right wall behind a slow wall and a funnel (fourth in the list)
  Scenes/GlueSquare.unity     body sling, square arena with two glue puddles (fifth in the list)
  Scenes/PayoffCorners.unity  body sling: square arena with a payoff hole in each corner (sixth in the list)
  Scripts/                    runtime code, assembly "BilliardSling" (namespace BilliardSling)
    Input/MouseInput.cs       the one place the mouse is read (new Input System, Mouse.current)
    Input/EscapeToMenu.cs     Esc loads the scene menu (on BaseLevelObjects/EscapeToMenu)
    Player/PlayerMovement.cs  cursor-following steering on the player's Rigidbody2D
    Player/PlayerQuickHit.cs  left-click AoE hit: damage, knockback, white flash, cooldown (disabled on the prefab)
    Combat/IDamageable.cs     shared contract: anything that takes damage
    Combat/IGrabbable.cs      shared contract: anything the tether can grab
    Combat/InanimateGrabbable.cs  always-grabbable plain object (IGrabbable, no health/AI/throw effect)
    Combat/Health.cs          hit points (IDamageable), Damaged / Died events
    Combat/HealthBar.cs       world-space bar: fill quad scaled by health fraction
    Enemy/Enemy.cs            wires the enemy parts, IGrabbable, despawn after death
    Enemy/EnemyMovement.cs    seek + obstacle avoidance + separation on the Rigidbody2D
    Enemy/KnockOut.cs         knock-out state (death; non-lethal stun disabled in code), timer, dark blue tint, KnockedOut / Recovered events
    Enemy/EnemySpawner.cs     spawns N enemies at random free points on level start
    Enemy/EnemyLayers.cs      layer names ("Obstacle", "Enemy", "SlowWall") and mask helpers
    Tether/                   Tether, TetherAutoAim, TetherMouseInput, SlingDamage, throw-effect strategy, GrabKickSettings
    Score/ScoreEvents.cs      shared score contract: ScoreEvents.Gain(amount, worldPosition) / ScoreGained event
    Score/ScoreKeeper.cs      score total, top-centre text, spawns a popup per gain
    Score/ScorePopup.cs       score popup: colour by amount (gradient), rise, fade, self-destroy
    Targets/                  Target, TargetGroup
    BodySling/BodySlingContract.cs   shared contract of the body sling variation: IBodySlingTarget, BodySlingEvents
    BodySling/BodySlingPlayer.cs     body sling player: walking, drag, launch, flight, enemy hits
    BodySling/BodySlingAimVisual.cs  aim visuals while dragging
    BodySling/BodySlingEnemy.cs         body sling enemy (2D physics engine): wander, launch, walls, impacts, damage
    BodySling/BodySlingEnemySettings.cs ScriptableObject with the tunables shared by those enemies
    BodySling/BodySlingEnemySpawner.cs  keeps 20 of them alive
    BodySling/ComboCounter.cs           bounce counter behind the action
    BodySling/Wall.cs                   rectangular body sling wall; its size sets collider and Visual
    BodySling/PayoffHole.cs             hole that swallows enemies and pays out once at a threshold
    BodySling/BoxSize.cs                keeps a BoxCollider2D and its Visual at one size (Wall, Bullseye)
    BodySling/Bullseye.cs               thin solid rectangle that pays when a flying enemy hits it
    Money/MoneyDrop.cs        gold drop: MoneyDrop.Spawn(prefab, position, amount, pieces), pickup by the player
    Money/MoneyWallet.cs      the scene's money total (gameplay object, one per scene)
    UI/GoldCounterText.cs     top-right "Gold: n" text (reads the MoneyWallet)
    BodySling/BodySlingEnemy.Glue.cs    sticky enemies and stuck groups (partial of BodySlingEnemy; compound group bodies)
    BodySling/BodySlingGroupCollider.cs a member's collider on a stuck group's body (created at runtime)
    BodySling/GluePuddle.cs             glue puddle: glues enemies it touches, cooldown
    UI/PlayerSpeedText.cs     bottom-left "Speed: x.x" text (player Rigidbody2D speed)
    SlowMotion/SlowMotion.cs  RMB slow motion: time scale sequence, cooldown, "available" indicator
    SlowMotion/SlowMotionSettings.cs  ScriptableObject with the slow-motion tunables
    SceneMenu/SceneMenu.cs    scene selection menu: grid of buttons, one per scene reference
    SceneMenu/SceneReference.cs  serializable scene reference (scene asset in the Inspector, path at runtime)
    UI/ControlsGuide.cs       Tab toggles the controls guide; shows the "Tab: show controls" hint while it is hidden
  Prefabs/Player.prefab          physics + logic on the root, sprite on child "Visual"
  Prefabs/BaseLevelObjects.prefab  camera, score keeper and all UI canvases; one instance per level
  Prefabs/ObstacleBox.prefab     gray square (Visual), BoxCollider2D, Obstacle layer (walls + box obstacles)
  Prefabs/ObstacleCircle.prefab  gray circle (Visual), CircleCollider2D, Obstacle layer
  Prefabs/Enemy.prefab           physics + logic on the root, sprite on child "Visual", HealthBar child
  Prefabs/Grabbable.prefab       ochre square (Visual), BoxCollider2D, dynamic body, Grabbable layer
  Prefabs/ScorePopup.prefab      world-space canvas with a legacy Text child, ScorePopup
  Prefabs/Target.prefab          static target: root static Rigidbody2D + zone scores; grey Frame (non-hittable) + green Hittable zone, Obstacle layer
  Prefabs/TargetGroup.prefab     two Target instances, one of them the final target (bonus)
  Prefabs/BodySling/BodySlingPlayer.prefab  player of the body sling variation
  Prefabs/UI/PlayerSpeedText.prefab  bottom-left legacy Text + PlayerSpeedText; parent it under a Screen Space Overlay canvas
  Prefabs/UI/ControlsGuide.prefab  controls guide text + hint text, for a Screen Space Overlay canvas
  Prefabs/BodySling/BodySlingEnemy.prefab  body sling enemy
  Prefabs/BodySling/ComboCounter.prefab    bounce counter (plus its outline shader and two materials)
  Prefabs/BodySling/Wall.prefab            rectangular wall, Obstacle layer, Bouncy
  Prefabs/BodySling/SlowWall.prefab        wall that stops only the player and walking enemies, SlowWall layer
  Prefabs/BodySling/PayoffHole.prefab      payoff hole
  Prefabs/BodySling/Bullseye.prefab        bullseye
  Prefabs/MoneyDrop.prefab       gold drop (GoldNugget sprite)
  Prefabs/UI/SceneButton.prefab  scene menu button: flat grey Image + Button, white legacy Text label
  Prefabs/UI/GoldCounter.prefab  top-right gold counter text, for a Screen Space Overlay canvas
  Sprites/GoldNugget.png      flat two-tone gold nugget (the reference's shape), 0.64 units across
  Prefabs/BodySling/GluePuddle.prefab      glue puddle (makes enemies sticky)
  Sprites/Circle.png          white circle, 128 px at 128 PPU = 1 world unit; tinted by SpriteRenderer
  Sprites/Square.png          white square, same size/PPU as Circle.png
  Physics/Bouncy.physicsMaterial2D  shared billiard-like material (walls, obstacles, enemies)
  Physics/BodySlingEnemy.physicsMaterial2D  body sling enemies' material (restitution 0.45, friction 0)
  Tests/PlayMode/             PlayMode tests, assembly "BilliardSling.Tests.PlayMode"
  Settings/                   URP / renderer / input action assets from the template
  Settings/SlowMotionSettings.asset  slow-motion tunables used by Level01
  Settings/GrabKickSettings.asset    grab-kick tunables, referenced by the Player prefab's Tether
```

### Scene: SceneMenu

`Assets/Scenes/SceneMenu.unity` — the scene selection menu; first in the Build Settings list, so the game starts here. Not a level (no BaseLevelObjects). Root objects:

- **Main Camera** — orthographic, solid dark background.
- **Canvas** — Screen Space Overlay, CanvasScaler (scale with screen size, 1920 x 1080, match 0.5), GraphicRaycaster; child **Grid**: stretched over the canvas with a 60 px margin, `GridLayoutGroup` (cells 400 x 100, spacing 40, flexible columns, middle-centre alignment), so the buttons fill rows left to right and sit centred.
- **EventSystem** — `EventSystem` + `InputSystemUIInputModule` (default UI actions).
- **SceneMenu** — the `SceneMenu` component.

`SceneMenu` (`Assets/Scripts/SceneMenu/SceneMenu.cs`): fields `scenes` (list of `SceneReference`; set to BullseyeFunnel, GlueSquare, PayoffCorners), `grid` (the Grid), `buttonPrefab` (`SceneButton.prefab`). On `Awake` it sets `Time.timeScale` to 1 (a level may be left mid slow motion). On `Start` it instantiates one button per entry under the grid, in list order, labelled with the scene's name (file name); clicking it loads the scene (`SceneManager.LoadScene` by path). Empty entries are skipped; a scene that isn't in the build list is skipped with a console warning (the Inspector also warns on edit). To add a scene: drag it into `scenes` and add it to the Build Settings list. Build Settings order: SceneMenu, BodySling, BodySling Museum, BullseyeFunnel, GlueSquare, PayoffCorners (scenes not in the menu stay in the build).

`SceneReference` (`Assets/Scripts/SceneMenu/SceneReference.cs`): serializable; shown in the Inspector as a plain scene-asset field. It stores the scene asset (Editor only) and its path (used at runtime); the path follows the asset when the scene is renamed or moved (refreshed on serialization).

`Assets/Prefabs/UI/SceneButton.prefab`: root 400 x 100 with `Image` (flat grey 0.25) and `Button` (default colour tint); child `Label`: legacy `Text` (LegacyRuntime font, size 36, white, centred, stretched, not a raycast target).

### Scene: Level01

Root objects are grouped by empty separator objects named `--- <group> ---` (at the origin, no components). They are flat siblings, not parents: each group's objects follow its separator in this order.

- **`--- Base Level Objects ---`**
  - **BaseLevelObjects** — prefab instance at the origin: the camera, the score keeper and every canvas (see [Base level objects](#base-level-objects-baselevelobjectsprefab)).
- **`--- Lighting ---`**
  - **Global Light 2D** — from the template.
- **`--- Level ---`**
  - **Level** — parent of all walls and obstacles (see below).
  - **Grabbables** — parent of the four inanimate grabbables (see [Inanimate grabbables](#inanimate-grabbables-grabbableprefab)). Not under `Level`: `LevelBoundsTests` requires every collider under `Level` to be a static Obstacle.
  - **TargetGroup** — prefab instance at (12.16, -0.25): the group of targets (see [Targets](#targets-targetprefab-targetgroupprefab)).
- **`--- Gameplay ---`**
  - **Player** — prefab instance at the origin.
  - **EnemySpawner** — spawns the enemies on start (see Enemy below).
- **`--- Functionality ---`** (logic objects without UI)
  - **SlowMotion** — the `SlowMotion` component (see [Slow motion](#slow-motion-slowmotion-in-level01)).

### Base level objects (BaseLevelObjects.prefab)

`Assets/Prefabs/BaseLevelObjects.prefab`: the general objects a level needs. Empty root (scale 1, at the origin, no components) with exactly these children:

- **Main Camera** — tag `MainCamera`, orthographic, size 15, at (0, 0, -10), with the AudioListener. Never moves. Visible area is 30 units tall (about 53.3 x 30 at 16:9). The size is the zoom: a plain camera setting; objects keep their world sizes, so a larger size shows them smaller and the arena bigger.
- **ScoreKeeper** — the `ScoreKeeper` component (see [Score](#score)), wired to `ScoreHUD/ScoreText` inside the prefab.
- **ScoreHUD** — canvas with the score text (top centre).
- **SlowMotionCanvas** — canvas with the "slow-mo available" text (top right). Only the text: the `SlowMotion` logic object is not in the prefab.
- **HUDCanvas** — Canvas (Screen Space Overlay), CanvasScaler (scale with screen size, 1920 x 1080, match 0.5); children are linked prefab instances: `PlayerSpeedText` (bottom left, see [Player speed text](#player-speed-text-playerspeedtextprefab)) `ControlsGuide` (guide top left, hint top centre, see [Controls guide](#controls-guide-controlsguideprefab)) and `GoldCounter` (top right, under the "slow-mo available" text, see [Gold counter](#gold-counter-goldcounterprefab)).
- **EscapeToMenu** — functionality object (no UI) with the `EscapeToMenu` component: Esc (`Keyboard.current.escapeKey`) calls `LoadMenu()`, which loads the scene named `menuSceneName` (default `SceneMenu`) with `SceneManager.LoadScene` (single mode). If that scene isn't in the Build Settings list it logs a warning and loads nothing. `EscapeToMenu.LoadSceneOverride` (static, null in the game) is a test seam that receives the scene name instead of loading it. Leaving mid slow motion is safe: `SlowMotion` restores the time scale and fixed timestep when it is destroyed with the scene.

To use it in a new scene: delete the scene's default Main Camera, then place one instance at the origin with scale 1. The scene still needs its own Global Light 2D, level and player (tag `Player`, which the speed text looks up). For slow motion, add an object with `SlowMotion`, set its `settings`, and point `availableIndicator` at the instance's `SlowMotionCanvas/SlowMoAvailableText`; without slow motion, deactivate `SlowMotionCanvas` on the instance, since the text is otherwise always shown.

### Level geometry (Level01)

Walls and obstacles are instances of the obstacle prefabs. Each root has scale 1; the size comes from the instance's `Visual` child scale (the sprite) and its collider size / radius, which are set to match (see [Prefab structure and resizing](#prefab-structure-and-resizing)). All are on the **`Obstacle`** layer (user layer 6) so later steering code can raycast/circlecast against them, and all are static colliders (no Rigidbody2D). Their colliders use the **Bouncy** physics material (set on both obstacle prefabs), see below.

| Object | Prefab | Center | Size |
|---|---|---|---|
| Wall_Top | ObstacleBox | (0, 14.75) | 53.33 x 0.5 |
| Wall_Bottom | ObstacleBox | (0, -14.75) | 53.33 x 0.5 |
| Wall_Left | ObstacleBox | (-26.42, 0) | 0.5 x 30 |
| Wall_Right | ObstacleBox | (26.42, 0) | 0.5 x 30 |
| Obstacle_Box_A | ObstacleBox | (-15, 4.5) | 1.5 x 1.5 |
| Obstacle_Box_B | ObstacleBox | (15, -4.5) | 1.5 x 1.5 |
| Obstacle_Circle_A | ObstacleCircle | (-7.5, -7.5) | diameter 1.5 |
| Obstacle_Circle_B | ObstacleCircle | (7.5, 7.5) | diameter 1.5 |

- The walls' outer edges are exactly the camera view at **16:9** (±26.67 x ±15); the walls sit inside the view, so the playable area is ±26.17 x ±14.5. The layout is fixed: at a narrower aspect (e.g. 16:10 or Free Aspect in a narrow Game view) the side walls are partly off screen; at a wider one there is empty space outside them. Set the Game view to 16:9.
- If you change the camera size, move/resize the walls to the new view edges (half height = size, half width = size x 16/9) and resize the EnemySpawner area to match; `LevelBoundsTests` checks the walls against the camera.
- Obstacles are point-symmetric about the origin; nothing is within 9 units of the player spawn, and every gap (obstacle to wall, obstacle to obstacle) is wider than the player (1 unit).

### Prefab structure and resizing

Every prefab separates physics/logic from visuals:

| Prefab | Root (scale always 1) | `Visual` child (SpriteRenderer) | Other children |
|---|---|---|---|
| Player | Rigidbody2D, CircleCollider2D (r 0.5), PlayerMovement, PlayerQuickHit (disabled), LineRenderer, Tether, TetherAutoAim, TetherMouseInput | Circle, light blue, scale 1 | `Flash` |
| Enemy | Rigidbody2D, CircleCollider2D (r 0.5), Health, KnockOut, EnemyMovement, Enemy, BaseEnemyThrowEffectSource, SlingDamage | Circle, red, scale 1 | `HealthBar` |
| Grabbable | Rigidbody2D, BoxCollider2D (size 1 x 1), InanimateGrabbable, SlingDamage | Square, ochre, scale 1 | |
| Target | Rigidbody2D (Static), Target (no collider) | (none on the root) | `Frame` and `Hittable`, each with its own collider and `Visual` (see [Targets](#targets-targetprefab-targetgroupprefab)) |
| TargetGroup | TargetGroup (no collider) | (none) | Target instances `Target_A`, `Target_Final` |
| ObstacleBox | BoxCollider2D (size 1 x 1) | Square, grey, scale 1 | |
| ObstacleCircle | CircleCollider2D (r 0.5) | Circle, grey, scale 1 | |

`Circle.png` / `Square.png` are 1 world unit, so a `Visual` scale of S draws an object S units across.

**To resize something**, never scale the root. Change two values, on the prefab or on one instance:

- the `Visual` child's scale (the drawn size), and
- the root collider to match: CircleCollider2D `radius` = Visual scale / 2; BoxCollider2D `size` = Visual scale (x, y).

Example: a player twice as big is `Visual` scale (2, 2, 1) and collider radius 1. The quick-hit flash (sized from `radius`), the tether line (drawn between body centres) and the health bar (fixed local offset (0, 0.8) on the enemy) don't depend on the visual size and need no change; move `HealthBar` up yourself if you make an enemy much bigger.

### Physics

- Top-down: `Physics2D.gravity` is (0, 0) (Project Settings > Physics 2D), and bodies also use `gravityScale = 0`.
- Physics materials (`Assets/Physics/`), all values tunable in the assets:

  | Asset | Used by | `friction` | `bounciness` | Combine (friction / bounce) |
  |---|---|---|---|---|
  | `Bouncy.physicsMaterial2D` | walls and obstacles (via the ObstacleBox/ObstacleCircle prefabs), enemies (Enemy.prefab collider), inanimate grabbables (Grabbable.prefab collider) | 0 | 0.85 | Mean / Multiply |
  | `Player.physicsMaterial2D` | Player prefab's CircleCollider2D | 0 | 0 | Mean / Multiply |
  | `BodySlingEnemy.physicsMaterial2D` | BodySlingEnemy.prefab's CircleCollider2D (body sling scene) | 0 | 0.45 | Mean / Mean |

  - Two body sling enemies bounce off each other at 0.45 (Mean of 0.45 and 0.45). Against walls the engine would combine their 0.45 with Bouncy's 0.85 by Multiply, but the enemy script replaces that bounce with its own `wallBounce` (0.65), see [Body sling enemies](#body-sling-enemies-bodyslingenemyprefab).
  - Bounce is multiplied: two Bouncy bodies bank at 0.85 x 0.85 ≈ 0.72 of the normal speed; the player (bounciness 0) doesn't bounce, so it rests against walls/obstacles without jitter. Friction 0 lets bodies slide along walls instead of sticking.
  - A collider with **no** material uses Unity's default (friction 0.4, bounciness 0, bounce combine Maximum); Maximum outranks Multiply, so such a body bounces off walls at 0.85. Give every body one of the materials above.
  - Bounces only happen above `Physics2D.bounceThreshold` (default 1 unit/s).

### Input

- `MouseInput` reads `Mouse.current` directly (no action asset) and converts the cursor to a world point on z = 0 through the camera. Mouse buttons are read from `Mouse.current` the same way (LMB: `TetherMouseInput`, RMB: `SlowMotion`).
- Player Settings > Active Input Handling: Input System Package (New) (template default).

### Player (Player.prefab)

- Tag `Player`. Root components: Rigidbody2D (Dynamic, gravity scale 0, no damping, Interpolate, Continuous collision, rotation frozen), CircleCollider2D (radius 0.5, `Player` physics material), PlayerMovement, PlayerQuickHit (component disabled), LineRenderer, Tether, TetherAutoAim, TetherMouseInput. Children: `Visual` (SpriteRenderer: Circle, light blue, sorting order 0, scale 1) and `Flash` (quick-hit flash, see below).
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

### Enemy (Enemy.prefab)

- Layer `Enemy`. Root components: Rigidbody2D (Dynamic, gravity scale 0, linear damping 0.1 (script/Unity default 0), angular damping 0.05, Interpolate, Continuous, rotation frozen), CircleCollider2D (radius 0.5, material Bouncy so slung enemies bank off walls), Health, KnockOut, EnemyMovement, Enemy, BaseEnemyThrowEffectSource, SlingDamage.
- Child `Visual` (layer Enemy, scale 1): SpriteRenderer (Circle, red, sorting order 0). `KnockOut.spriteRenderer` points at it, so the knock-out tint applies to the body sprite.
- Child `HealthBar` (HealthBar component) at local (0, 0.8) with two Square sprite children: `Background` (dark grey, scale 1 x 0.15, sorting order 1) and `Fill` (green, scale 1 x 0.15, sorting order 2). The fill's X scale is the health fraction and it stays anchored to the left edge. The bar never rotates. No numbers.
- Linear damping (on the Rigidbody2D) is what makes knockback die down; turn it down for a more billiard-ball-like slide.
- Other features hook in through C# events: `Health.Damaged(float amount)`, `Health.Died`, `KnockOut.KnockedOut`, `KnockOut.Recovered`. Damage goes through `IDamageable` (the `Health` component), grabbing through `IGrabbable` (the `Enemy` component).

#### Behaviour

- **Chasing** (`EnemyMovement`, FixedUpdate): finds the object tagged `Player`. Each step it picks a direction: the straight line to the player if a circle cast of `probeRadius` is clear for `lookAhead` units (or up to the player, if closer); otherwise it fans out in `angleStep` increments up to `maxAvoidAngle` on both sides, trying the side that worked last first, and takes the first clear direction (or, if none is clear, the one with the most room). It adds a separation push away from enemies within `separationRadius`. The resulting desired velocity (at most `maxSpeed`) is approached with at most `acceleration` per second, like the player. Purely local steering, no pathfinding: a deep enough dead end can trap an enemy.
- **Health**: `TakeDamage(amount)` lowers health (never below 0) and raises `Damaged`. At 0 the enemy is dead (`Died`), and further damage is ignored.
- **Grabbable**: the base enemy's `CanBeGrabbed` is always true (conscious or dead). It is virtual so enemy subtypes can restrict it.
- **AI paused while fast** (`Enemy.FixedUpdate`, runs before `EnemyMovement` via `[DefaultExecutionOrder(-10)]`): while the body's speed is above `EnemyMovement.maxSpeed + Enemy.FastSpeedTolerance` (a fixed 0.25 u/s in code, not a tunable, so walking at max speed or small shoves don't toggle it) `IsMovingFast` is true and the AI does not drive the body: a thrown, slung or knocked-flying enemy just coasts and slows by its linear damping. Once it is back at or below that speed the AI resumes. No timer, no tint.
- **Knock-out (death)**: death knocks out permanently: the AI stops driving the body (it keeps its physics: it can be hit, pushed and slung) and the sprite is tinted dark blue (distinct from the grey obstacles and the background).
- **Stun (disabled)**: the non-lethal knock-out from a single hit >= `knockOutThreshold` is turned off in code by `KnockOut.StunEnabled = false` (a `static readonly` field, not an Inspector option); the code and the tuned `knockOutThreshold` / `knockOutDuration` values are kept. Set it to true to bring it back: such a hit then knocks out (AI off, dark blue) for `knockOutDuration` seconds (another big hit restarts the timer), after which the colour and AI come back.
- **Grabbed** (`OnGrabbed` .. `OnReleased`): the AI does not drive the body and the knock-out timer (only relevant to the disabled stun) is paused; on release the AI resumes unless the enemy is dead or still moving fast.
- **Despawn**: the enemy GameObject is destroyed `despawnDelay` seconds after death.

#### Spawning (EnemySpawner, object `EnemySpawner` in Level01)

On level start it spawns `count` enemy prefabs, each at a random point in the rectangle `areaCenter` / `areaSize`. A point is rejected if a circle of `clearanceRadius` there overlaps a collider on `blockingMask` (obstacles, walls and already spawned enemies) or if it is closer than `minPlayerDistance` to the player. Each enemy gets `maxAttemptsPerEnemy` tries; if all fail it is skipped with a console warning. No waves, no respawning.

In Level01 the spawner's rectangle is 51 x 28 (centers within ±25.5 x ±14), inside the walls' inner edges (±26.17 x ±14.5); points whose clearance circle would touch the top or bottom wall are simply rejected.

#### Tunable values (as set on Enemy.prefab and in Level01)

| Component | Field | Default | Meaning |
|---|---|---|---|
| Health | `maxHealth` | 100 | Health at spawn |
| KnockOut | `knockOutThreshold` | 5 (script default 30) | Single-hit damage that stuns (stun disabled in code, value kept) |
| KnockOut | `knockOutDuration` | 2 | Seconds a stun lasts (stun disabled in code, value kept) |
| KnockOut | `knockedOutColor` | dark blue (0.08, 0.1, 0.35) | Tint while knocked out (dead) |
| Enemy | `despawnDelay` | 3 | Seconds from death to removal |
| Enemy | `hitScore` | 5 | Score for a damaging sling hit on this enemy |
| Enemy | `killScore` | 10 | Extra score when that hit kills it (killing hit = hitScore + killScore = 15) |
| EnemyMovement | `maxSpeed` | 1 (script default 3) | Top steering speed (walk speed), units/s; above it + 0.25 the AI pauses |
| EnemyMovement | `acceleration` | 20 | Max velocity change, units/s² |
| EnemyMovement | `lookAhead` | 1.5 | How far ahead a direction must be clear |
| EnemyMovement | `probeRadius` | 0.45 | Radius of the avoidance circle cast |
| EnemyMovement | `angleStep` | 20 | Degrees between tried directions |
| EnemyMovement | `maxAvoidAngle` | 160 | Largest deviation tried, degrees |
| EnemyMovement | `avoidMask` | Obstacle, Enemy | Layers steered around (Nothing = these) |
| EnemyMovement | `separationRadius` | 1.2 | Range of the push away from other enemies |
| EnemyMovement | `separationWeight` | 1 | Strength of that push relative to seeking |
| EnemyMovement | `enemyMask` | Enemy | Layers counted for separation (Nothing = this) |
| Rigidbody2D | `linearDamping` | 0.1 | How fast knockback / sling motion decays |
| SlingDamage | `damageMultiplier` | 1 (script default 1; not overridden in Enemy.prefab) | Per-object damage factor of a slung enemy |
| EnemySpawner | `count` | 5 | Enemies spawned |
| EnemySpawner | `areaCenter` / `areaSize` | (0, 0) / (15, 8); Level01: (0, 0) / (51, 28) | Spawn rectangle (enemy centers) |
| EnemySpawner | `clearanceRadius` | 0.6 | Free radius required at a spawn point |
| EnemySpawner | `minPlayerDistance` | 3 | Minimum distance from the player |
| EnemySpawner | `maxAttemptsPerEnemy` | 30 | Random tries per enemy |
| EnemySpawner | `blockingMask` | Level01: Obstacle, Enemy, Grabbable (Nothing = Obstacle, Enemy) | Layers a spawn point must not overlap |

### Quick hit (PlayerQuickHit, on Player.prefab) — disabled

- **Disabled on the Player prefab; code kept.** The component is unchecked (`enabled = false`), so its `Update` never runs and the quick hit never fires (LMB now drives the tether; re-enabling it would make LMB do both); only `Awake` runs, which keeps the `Flash` renderer hidden. The script, the `Flash` child and all values below are unchanged; tick the component on the prefab to turn the quick hit back on. Its tests build their own player, so they still run.
- Left mouse button (`Mouse.current.leftButton.wasPressedThisFrame`) calls `TryHit()`. If the previous hit was less than `cooldown` seconds ago nothing happens.
- Otherwise it finds all colliders on `hitMask` (Enemy) overlapping a circle of `radius` around the player's Rigidbody2D (`Physics2D.OverlapCircle`). The player's own colliders are skipped. For each hit object, once even if it has several colliders:
  - its Rigidbody2D gets an impulse of `knockbackImpulse` directed from the player to it;
  - the first `IDamageable` on the collider or its parents gets `TakeDamage(damage)`.
- The child **Flash** (SpriteRenderer, white `Circle.png`) is scaled to a diameter of `2 * radius`, shown at full alpha, faded linearly to 0 over `flashDuration` and then disabled. It is shown on every hit, even when nothing is in range.
- Tests trigger the hit through `TryHit()` and set `HitMask` / `Flash` from code.

#### Tunable values (PlayerQuickHit, on the prefab)

| Field | Default | Meaning |
|---|---|---|
| `radius` | 3 (script default 1.5) | Hit area radius around the player, units (the flash is 6 units across) |
| `damage` | 10 | Damage per target per hit (enemy: 100 health; the stun at 5 in one hit is disabled) |
| `knockbackImpulse` | 0.2 (script default 2) | Impulse on each target's Rigidbody2D, N·s (1 u/s on a mass-0.2 enemy) |
| `cooldown` | 0.4 | Seconds between hits |
| `flashDuration` | 0.1 | Seconds the white flash is visible (alpha fades 1 → 0) |
| `hitMask` | Enemy | Layers that can be hit |
| `flash` | child "Flash" | SpriteRenderer of the white circle |

### Tether (on the Player)

Setup: Player.prefab has `Tether`, `TetherAutoAim`, `TetherMouseInput` and a `LineRenderer` (material URP `Sprite-Unlit-Default`, width 0.05, sorting order 1, disabled until used). Enemy.prefab has `BaseEnemyThrowEffectSource` and `SlingDamage` next to its `Enemy` (IGrabbable).

Scripts in `Assets/Scripts/Tether/`:

- `Tether` — state machine `Idle -> Extending -> (Retracting | Attached) -> Idle`, stepped in `FixedUpdate`. Input is injected: `Press(Vector2 aimWorld, IGrabbable target)` (or `Press(Vector2 aimWorld)` = no target) / `Release()`.
  - **Instant grab**: on `Press` with a `target` whose `CanBeGrabbed` is true, with a `Body`, and whose centre (`Body` position) is within `maxDistance` of the player (inclusive), it attaches at once (state `Attached` on the same frame: joint, `OnGrabbed()`, `SlingDamage` hold, exactly as below), with no hit detection, so obstacles or other bodies in between don't block it. Only the visual tip travels: it starts at the player and moves toward the grabbed body's current centre at `tipSpeed` each physics step (following it if it moves), and the line goes player -> tip until it reaches the body, then player -> body as for any grab (`VisualTipTravelling` is true meanwhile). Releasing LMB at any time throws as usual (the line just disappears). Any other press (no target, target not grabbable, or out of reach) shoots the tip as below.
  - **Extending**: the tip leaves the player's position at press time in the aim direction at `tipSpeed`. Every physics step a raycast covers exactly the segment the tip travels that step (so thin colliders are never skipped), ignoring the player's own colliders and triggers, against `tipHitMask`.
  - **Reel back** (`Retracting`, tip moves to the player at `reelSpeed`, then `Idle`) when LMB is released, when the tip has travelled `maxDistance`, or when it hits a collider whose `IGrabbable` (looked up with `GetComponentInParent`) is missing or has `CanBeGrabbed == false` (obstacles, walls, anything else).
  - **Attached**: hitting an `IGrabbable` with `CanBeGrabbed == true` calls `OnGrabbed()` and adds a `DistanceJoint2D` on the player connected to `Body` (centre to centre, `maxDistanceOnly`, length = `ropeLength` whatever the grab distance, collision between the two enabled): a slack rope, so a body grabbed closer than `ropeLength` is not pulled until the player moves away and the rope goes taut. A body grabbed farther than `ropeLength` (possible when `ropeLength < maxDistance`) is pulled in to `ropeLength` at once: in Level01 with `ropeLength` 2 and a grab at 4.5, the two bodies close the gap in 4 physics steps (about 0.6 units per step) and end with no leftover velocity, so the snap does not fling anything. The line now goes player -> grabbed body. If the body is destroyed while attached, the tether just goes idle.
  - **Collision immunity while attached** (`TetheredCollisionImmunity`, on the grabbed body's Rigidbody2D GameObject; the tether adds it on the first grab if missing, enables it and hands it the rope joint on attach, disables it on release/detach; no tunables): while the body is held, contacts with any other non-static Rigidbody2D (enemies, projectiles, the player; dynamic or kinematic) don't change its velocity. It records the body's velocity going into each physics step (`FixedUpdate`, execution order -100). After a step in which the body touched another rigidbody, its collision callbacks (`OnCollisionEnter2D` / `OnCollisionStay2D`) replace the velocity with the one it would have had without those contacts: the recorded velocity plus gravity and linear damping, plus the impulses of that step's contacts with colliders without a Rigidbody2D (or with a Static one), then limited by the rope (taut rope: the outward speed relative to the player is removed). Rebuilding from the pre-step velocity, rather than subtracting the reported contact impulses, also drops the extra rope impulse a contact provokes (a hit from the player's side would otherwise make the rope kick the body inward) and continuous-collision impulses that aren't reported. So the body still bounces off walls and obstacles and still follows the rope. The other body keeps its normal collision response (it is pushed / bounced off), and all collision callbacks still fire, so `SlingDamage` damage and self-damage still happen. The contact still moves the held body during the step it happens in (one step of its velocity change, a few hundredths of a unit); in Level01 a 7.5 u/s swing through an enemy overlaps it by about 0.01 units, then the enemy is shoved out of the way (it can leave faster than the held body, up to about 11 u/s in that check), with no sinking. A kinematic or very heavy body is not shoved, so the held body can press into it (expected, not tested). After release the body collides normally again.
  - **Grab kick**: at the moment the tether attaches to an *enemy* (a grabbed body with an `Enemy` component; both the instant grab and a grab by the flying tip; inanimate grabbables never), the enemy's Rigidbody2D gets `AddForce(tangent * kickImpulse, ForceMode2D.Impulse)`, so its velocity changes by `kickImpulse / mass` (with the asset's 0.3 and the prefab's mass 0.2: 1.5 u/s). The two tangents are perpendicular to the rope direction (player -> enemy centre, at attach time); the one with the larger dot product with the player's Rigidbody2D velocity is used (exact tie, i.e. velocity along the rope: the counter-clockwise one). If the player's speed is below `minPlayerSpeed` there is no kick (direction undefined), and none if the Tether has no `grabKickSettings` assigned. Once per grab: nothing more while held; a new grab after a release kicks again. `TetheredCollisionImmunity` is unaffected (it only cancels rigidbody contact impulses). Tunables in `GrabKickSettings` (below).
  - **Throw**: releasing LMB while attached destroys the joint and calls `OnReleased()`; the body keeps its velocity. If it is faster than `fastSpeedThreshold` at that moment, the tether gets an `IThrowEffectSource` from the grabbable's GameObject and applies its `IThrowEffect`.
  - Line: the `LineRenderer` (2 points, world space) is shown while not idle. **Fast indication:** the line uses `fastLineColor` instead of `lineColor` while the grabbed body is faster than `fastSpeedThreshold`.
- `TetherAutoAim` — picks the tether's target; the cursor is used only when there are no enemies and nothing to grab. `TryGetAimTarget(out Vector2 aimPoint, out IGrabbable target)` is evaluated once at press time, from the player's Rigidbody2D position; `target` is the chosen grabbable enemy or projectile (rules 1-3), null for a non-grabbable enemy (rule 4) or the cursor (rule 5); `TryGetAimPoint(out Vector2)` gives the point only. A grabbable target in reach is grabbed instantly (see Tether); otherwise the tip flies in that fixed direction (the target may move away meanwhile). Definitions: *enemy* = any object with an `Enemy` component; *grabbable enemy* = an enemy whose `IGrabbable.CanBeGrabbed` is true (the base enemy: always, so every enemy); *projectile* = an inanimate grabbable, i.e. any other `IGrabbable` (e.g. `InanimateGrabbable`) with `CanBeGrabbed` true (found through the interface with `FindObjectsByType`, no layer needed; an `IGrabbable` on a GameObject that also has an `Enemy` counts as that enemy); *grabbable* = anything the tether can grab right now (grabbable enemies and projectiles); *in range* = target centre (its `Body` position, else its transform) within the tether's `maxDistance` of the player (inclusive); *closest* = smallest straight-line distance to that centre. No line-of-sight check. Rules, in order:
  1. a grabbable enemy in range -> the closest grabbable enemy;
  2. else a projectile in range -> the closest projectile;
  3. else any grabbable exists (any distance) -> the closest grabbable (grabbable enemy or projectile);
  4. else any enemy exists -> the closest enemy (only a non-grabbable enemy can reach this rule; since the base enemy is always grabbable, it is currently unreachable while enemies exist: enemies are handled by rules 1 and 3);
  5. else (no enemies, nothing grabbable) -> the world point under the mouse cursor (`MouseInput` through `Camera.main`), so the tether fires toward the cursor; only with no mouse or camera is there no target (no shot).

  Rules 1-4 alone are also available as the static `TryChoose(from, range, grabbableEnemyCentres, projectileCentres, consciousEnemyCentres, out aimPoint)` (false = nothing to aim at). Tests (and only tests) can replace the rule-5 cursor point with `SetCursorOverride(Vector2?)`; `null` goes back to the cursor. No tunables.
- `TetherMouseInput` — on LMB down calls `Press(aim point, target)` with `TetherAutoAim`'s point and target (no press only when it has no point); `Release()` on LMB up (`Mouse.current.leftButton`); RMB does nothing. Requires `TetherAutoAim`. Tests leave it off.
- `SlingDamage` — on the grabbed body's Rigidbody2D GameObject; the tether adds it on the first grab if it is missing and sets its threshold and damage factor on every grab. The body is *armed* while held, and after a throw at or above the threshold, until the first physics step its speed is below the threshold (that also ends the throw effect: `EffectMultiplier` back to 1). A throw below the threshold is not armed. While armed and at or above the threshold (speed going into the physics step; damaging when speed >= threshold), `OnCollisionEnter2D` with any collider that has an `IDamageable` (in its parents) deals, once per contact (only on contact start):
  `damage = momentum * ConversionFactor * Factor * EffectMultiplier`, with momentum = `mass * |relative velocity|`; ConversionFactor = the tether's `damageFactor` (pushed to `SlingDamage.DamageFactor` on every grab), Factor = the per-object serialized `damageMultiplier` (default 1; 0 = deals no damage), EffectMultiplier = runtime throw-effect multiplier (1 normally). Below the threshold the damage is 0.
  - **Score**: when that hit deals damage > 0 to a living `Enemy` (the target is that enemy's `Health`), it calls `ScoreEvents.Gain(enemy.hitScore (+ enemy.killScore if the hit killed it), enemy position)`: one gain per hit (5, or 15 for a kill with the prefab values). Hits on a dead enemy, hits below the threshold or while unarmed, and the slung body's own self-damage (below) never score.
  - **Self-damage**: whenever that hit deals damage > 0, the slung body itself takes the same amount, once per contact, through its own `IDamageable` (in its parents), if it has one: a slung enemy loses that much `Health` (and can die from it: dead = inert, despawn; the tether lets go once it despawns); an inanimate grabbable has none and is unaffected. No tunables of its own.
- Throw effect (strategy pattern): `IThrowEffect.Apply(Rigidbody2D body, SlingDamage sling)` and `IThrowEffectSource { IThrowEffect ThrowEffect }`. Each enemy subtype gets a source component; the base enemy uses `BaseEnemyThrowEffectSource` -> `DoubleSpeedAndDamageThrowEffect` (velocity x2, `EffectMultiplier` x2, back to 1 when the body slows below the threshold). No source on the target = no effect.

#### Tunable values (Tether, on the Player prefab)

| Field | Default | Meaning |
|---|---|---|
| `tipSpeed` | 50 (script default 25) | Speed of the tip shooting out, units/s |
| `maxDistance` | 5 | Grab reach, units: distance the tip travels before reeling back without a grab |
| `ropeLength` | 5 | Rope length while grabbing, units: the joint's max distance whatever the grab distance (a body grabbed farther is pulled in to it) |
| `reelSpeed` | 30 | Speed of the tip reeling back, units/s |
| `fastSpeedThreshold` | 3.5 | At or above this speed (units/s) a grabbed/thrown body is damaging and a throw gets its effect. With a 5-unit rope and a knocked-out enemy (mass 1), circling swings peak at about 5.7-6.4 u/s, and a straight drag at full player speed reaches about 5.9 u/s when the rope snaps taut (both measured with enemy linear damping 0.5; the prefab now uses 0.1, so swings can be faster) |
| `damageFactor` | 1 | ConversionFactor: damage = mass * impact speed * this * the body's `SlingDamage.damageMultiplier` * the throw-effect `EffectMultiplier` |
| `tipHitMask` | Default, Obstacle, Enemy, Grabbable (prefab; script default Everything) | Layers the tip can hit (the player's own colliders are always skipped) |
| `grabKickSettings` | `Assets/Settings/GrabKickSettings.asset` (script default none = no kick) | Grab-kick tunables (see below) |
| `lineColor` | white | Tether line color |
| `fastLineColor` | (1, 0.3, 0.2) red | Line color while the grabbed body is at or above the threshold |

#### Tunable values (GrabKickSettings.asset; Assets > Create > Billiard Sling > Grab Kick Settings)

| Field | Default | Meaning |
|---|---|---|
| `kickImpulse` | 0.3 N·s | Impulse given to a freshly grabbed enemy along the chosen tangent (velocity change = impulse / mass: 1.5 u/s on a mass-0.2 enemy) |
| `minPlayerSpeed` | 0.1 u/s | Below this player speed at grab time there is no kick |

### Inanimate grabbables (Grabbable.prefab)

- `InanimateGrabbable` (IGrabbable): `CanBeGrabbed` is always true, `Body` is its Rigidbody2D, `OnGrabbed` / `OnReleased` do nothing. No health (not an IDamageable: hits don't hurt it), no AI, no `IThrowEffectSource`, so a fast throw keeps its velocity and `EffectMultiplier` 1.
- Damage comes from its `SlingDamage`, exactly as for a slung enemy: while held, and after a throw at or above the tether's `fastSpeedThreshold` until it slows below it, hitting an `IDamageable` (e.g. an enemy) deals `mass * |relative velocity| * damageFactor * damageMultiplier` (no throw effect, so `EffectMultiplier` 1), once per contact. It has no `IDamageable`, so it takes no self-damage from its hits. Not armed (lying around, or knocked by something else) it deals no damage.
- Layer **`Grabbable`** (user layer 8). Root (scale 1): Rigidbody2D (Dynamic, gravity scale 0, mass 1, linear damping 0.1, Interpolate, Continuous, rotation frozen), BoxCollider2D (size 1 x 1, material Bouncy), InanimateGrabbable, SlingDamage. Child `Visual` (layer Grabbable, scale 1): SpriteRenderer (Square, ochre (0.8, 0.65, 0.2), sorting order 0). Resize like any other prefab (Visual scale + collider size).
- The Player's `tipHitMask` includes Grabbable, and Level01's EnemySpawner `blockingMask` includes it so enemies don't spawn on top of them. Enemy steering does **not** avoid them (its `avoidMask` is still Obstacle + Enemy): enemies chasing the player push into them and shove them around, so during play they drift from their start positions.
- Level01: four instances under the root object `Grabbables`, at fixed positions, point-symmetric about the origin, in open space (more than 9 units from the spawn, clear of the obstacles and walls, and off the paths `LevelBoundsTests` drives the player along):

  | Object | Position |
  |---|---|
  | Grabbable_A | (-20, -9) |
  | Grabbable_B | (20, 9) |
  | Grabbable_C | (-6, 10) |
  | Grabbable_D | (6, -10) |

#### Tunable values (Grabbable.prefab)

| Component | Field | Default | Meaning |
|---|---|---|---|
| Rigidbody2D | `mass` | 1 | Damage scales with it (damage = mass * impact speed * factors) |
| SlingDamage | `damageMultiplier` | 10 (script default 1) | Per-object damage factor (Factor in the formula); 0 = deals no damage |
| Rigidbody2D | `linearDamping` | 0.1 | How fast a thrown / knocked grabbable slows down |
| Visual SpriteRenderer | `color` | ochre (0.8, 0.65, 0.2) | Placeholder colour |

Threshold and conversion factor are the tether's (`fastSpeedThreshold`, `damageFactor`); the tether sets them on the `SlingDamage` on every grab. `damageMultiplier` is the per-object part and lives on the prefab.

## Score

Scripts in `Assets/Scripts/Score/`:

- `ScoreEvents` — shared static contract: every score source calls `ScoreEvents.Gain(int amount, Vector2 worldPosition)`; amounts <= 0 are ignored, others raise `ScoreGained(amount, worldPosition)`. Current sources: `SlingDamage` hits on enemies (see [Tether](#tether-on-the-player)).
- `ScoreKeeper` — subscribes while enabled; `Score` starts at 0, adds each gain, shows the total in its `scoreText` and instantiates `popupPrefab` at the gain's world position (then `Show(amount)`).
- `ScorePopup` — sets its `text` to the amount, coloured `colorByScore.Evaluate(Min(1, amount / bestScoreForColor))`. It rises linearly from where it was created by `riseDistance` world units over its whole life (`unfadedDuration + fadeTime`), stays fully opaque for `unfadedDuration` seconds, then its alpha goes linearly to 0 over `fadeTime` and it destroys itself. Scaled game time (`Time.deltaTime`).

In `BaseLevelObjects.prefab` (one instance in Level01): `ScoreKeeper` — `ScoreKeeper` (`scoreText` = `ScoreHUD/ScoreText`, `popupPrefab` = ScorePopup.prefab). `ScoreHUD` — Canvas (Screen Space Overlay), CanvasScaler (scale with screen size, 1920 x 1080); UI only. Child `ScoreText`: legacy `Text` (built-in LegacyRuntime font, size 56, white, upper centre), anchored top centre, 20 px below the top edge, shows `0` at start. No EventSystem / raycaster (nothing to click).

`ScorePopup.prefab`: root `ScorePopup` (RectTransform 300 x 100, scale 0.01 = 3 x 1 world units) with a World Space Canvas (sorting order 10, drawn over the sprites) and `ScorePopup`; child `Text` (legacy Text, LegacyRuntime font, size 64, centred, stretched over the root).

#### Tunable values

| Where | Field | Default | Meaning |
|---|---|---|---|
| ScorePopup.prefab | `colorByScore` | white -> red (1, 0.3, 0.2) | Colour by amount, evaluated at Min(1, amount / bestScoreForColor) |
| ScorePopup.prefab | `bestScoreForColor` | 15 | Amount that gets the gradient's end colour (and anything above) |
| ScorePopup.prefab | `riseDistance` | 1.5 | World units it rises from where it was created |
| ScorePopup.prefab | `unfadedDuration` | 0.6 | Seconds from creation until it starts fading |
| ScorePopup.prefab | `fadeTime` | 0.4 | Seconds the fade takes; destroyed at the end |
| Enemy.prefab | `hitScore` / `killScore` | 5 / 10 | Score for a damaging hit / extra for a killing hit |

### Targets (Target.prefab, TargetGroup.prefab)

Level01 has one `TargetGroup` instance (root object `TargetGroup`, under the `--- Level ---` group), at (12.16, -0.25); its two Target children are at the prefab-local offsets below. No standalone Target instances are placed.

- **Target.prefab** — static level piece; every object on the **`Obstacle`** layer (user layer 6), so enemies steer around it, the spawner avoids it and the tether tip reels back off it. Colliders use the **Bouncy** material. Root `Target` (scale 1): a **Static** Rigidbody2D (so all child colliders belong to it and their collision callbacks reach the root) and the `Target` component, which holds the scores. Children (each with its own collider and `Visual`, a Square sprite):
  - `Frame` at local (0, -0.25) — **non-hittable** (not in the zone list): BoxCollider2D (size 2 x 0.5); `Visual` grey (0.5, 0.5, 0.55) at local (0, 0.375), scale (1, 0.25). Hitting it only bounces.
  - `Hittable` at local (0, 0.5) — **hittable zone** (score 100): BoxCollider2D (size 1 x 1); `Visual` green (0.3, 0.9, 0.4) at local (0, -0.125), scale (1, 0.25).
  - More hittable zones: add a child with a collider and add it to the root's `hittableZones` with its score. A collider of the target not in the list is non-hittable.
- **Target** (component, root) — `hittableZones`: a list of (zone `Collider2D`, `score`) entries, drawn in the Inspector as one row per zone (collider field | score); Unity can't serialize a Dictionary, so at runtime the list is built into a `Dictionary<Collider2D, int>` (`ZoneScores`; `TryGetZoneScore(collider, out score)`, `SetZoneScore(collider, score)` for building in code). The root receives `OnCollisionEnter2D` for all its colliders and looks up the hit one (`collision.otherCollider`) in the dictionary: when a **projectile** (a body with `SlingDamage`) hits a zone while damaging (`SlingDamage.IsArmed` and `IsFast(impact speed)`, the same condition under which it deals damage: held, or thrown at or above the tether's `fastSpeedThreshold` until it slows below it), it calls `ScoreEvents.Gain(score, contact point)` once per contact, where score = the zone's score + the group's `finalTargetBonus` if this target is the group's final target. Colliders not in the dictionary, slow or unarmed bodies (and bodies without `SlingDamage`, e.g. the player) score nothing. Targets are not consumed or changed by hits.
- **TargetGroup.prefab** — root `TargetGroup` (scale 1, no collider) with the `TargetGroup` component and two nested Target.prefab instances: `Target_A` at local (-2, 0) and `Target_Final` at (2, 0), the final target. The number of targets is not enforced; add more Target instances as children and to `targets`.
- The score total, UI and popups are not part of this (they listen to `ScoreEvents.ScoreGained`).

#### Tunable values

| Component (where) | Field | Default | Meaning |
|---|---|---|---|
| Target (Target.prefab root) | `hittableZones` | `Hittable` -> 100 | Hittable zones (colliders of the target) and the score for one damaging hit on each; other colliders are non-hittable |
| TargetGroup (TargetGroup.prefab root) | `targets` | Target_A, Target_Final | The group's targets |
| TargetGroup | `finalTarget` | Target_Final | The target whose hits add the bonus (must be a child Target of the group) |
| TargetGroup | `finalTargetBonus` | 200 | Extra points added to the zone's score on hits on the final target (so 300 per `Hittable` hit by default) |

### Slow motion (SlowMotion, in Level01)

- RMB press while available: `Time.timeScale` is set to `slowTimeScale` immediately and stays there for `slowDuration`, then fades linearly back to 1 over `fadeBackDuration`. Once it is exactly 1 again the `cooldown` starts; after it the ability is available again. RMB presses while slowed, fading back or cooling down are ignored.
- All these timers run on real (unscaled) time, so the slow motion doesn't stretch its own durations.
- `Time.fixedDeltaTime` is scaled with the time scale (`fixed timestep found on Awake * timeScale`, i.e. 0.02 * scale with the project's Fixed Timestep) so physics keeps stepping smoothly in slow motion; it is restored exactly when time is back to normal, and when the component is disabled or destroyed mid-sequence (disabling also makes the ability available again, no cooldown).
- `TryActivate()` starts it from code (the RMB press calls it); it returns false when not available. `State` (Available / Slow / FadingBack / Cooldown) and `IsAvailable` expose the state.
- UI: "slow-mo available" in the top right, shown only while the ability is available (hidden while active and during cooldown). `SlowMotion.availableIndicator` points at the text object, which is set active/inactive.
- Level01 hierarchy: root `SlowMotion` (Functionality group; SlowMotion, `settings` = `Assets/Settings/SlowMotionSettings.asset`, `availableIndicator` = `BaseLevelObjects/SlowMotionCanvas/SlowMoAvailableText`). `SlowMotionCanvas`, in the `BaseLevelObjects` instance (Canvas, Screen Space Overlay; CanvasScaler, scale with screen size, reference 1920 x 1080, match 0.5) > `SlowMoAvailableText` (legacy uGUI `Text`, built-in LegacyRuntime font, size 36, white, upper-right aligned, anchored to the top-right corner at (-24, -16), 400 x 60, no raycast target). No TextMeshPro, no EventSystem (nothing to click).

#### Tunable values (SlowMotionSettings.asset; Assets > Create > Billiard Sling > Slow Motion Settings)

| Field | Default | Meaning |
|---|---|---|
| `slowTimeScale` | 0.25 | Time scale while slowed (0.25 = quarter speed) |
| `slowDuration` | 2 s | Real seconds at `slowTimeScale` before the fade starts |
| `fadeBackDuration` | 1 s | Real seconds to fade linearly from `slowTimeScale` back to 1 |
| `cooldown` | 5 s | Real seconds after time is back to normal before it can be used again |

## Body sling

A variation in which the player launches their own body, ported from the "BODY SLINGSHOT — MOUSE" mode of the HTML build (28 px = 1 unit). It shares no gameplay code with the tether; Level01 doesn't use it.

### Scene: BodySling

`Assets/Scenes/BodySling.unity`, second in the Build Settings list (not in the SceneMenu list; open it in the Editor).

Controls: the player walks toward the cursor; hold LMB and drag back to aim, release to launch; Tab hides / shows the guide; Esc loads the scene menu.

Same separator convention as Level01:

- **`--- Base Level Objects ---`**
  - **BaseLevelObjects** — instance of the [prefab](#base-level-objects-baselevelobjectsprefab) with three overrides: Main Camera orthographic size 11.43 (the reference's on-screen scale), `SlowMotionCanvas` inactive, and this scene's controls in the `ControlsGuide`'s `Guide` text.
- **`--- Lighting ---`**
  - **Global Light 2D** — same as Level01's.
- **`--- Level ---`**
  - **Level** — parent of `Wall_Top`, `Wall_Bottom`, `Wall_Left`, `Wall_Right`: ObstacleBox instances 0.5 thick whose inner edges enclose 31.43 x 19.29 centred at the origin. If you change it, also change the spawner's `arenaSize`.
  - Test set of the level objects, one linked prefab instance of each with prefab defaults except the walls' `size`:
    - **Wall** — [Wall.prefab](#body-sling-walls-wallprefab-slowwallprefab) at (-9, 4), size 0.5 x 5.
    - **SlowWall** — [SlowWall.prefab](#body-sling-walls-wallprefab-slowwallprefab) at (9, -4), size 0.5 x 5.
    - **GluePuddle** — [GluePuddle.prefab](#glue-puddle-gluepuddleprefab) at (-8, -5).
    - **PayoffHole** — [PayoffHole.prefab](#payoff-hole-payoffholeprefab) at (8, 5.5).
    - **Bullseye** — [Bullseye.prefab](#bullseye-bullseyeprefab) at (12.2, 0), 3.5 in front of the right wall, rotated 90 degrees (standing upright, its long side facing the arena).
- **`--- Gameplay ---`**
  - **BodySlingPlayer** — prefab instance at the origin.
  - **BodySlingEnemySpawner** — the spawner with its default values.
  - **ComboCounter** — prefab instance at the arena's centre.
- **`--- Functionality ---`** (logic objects without UI)
  - **MoneyWallet** — the scene's [money total](#money-moneydropprefab-moneywallet), read by the gold counter in BaseLevelObjects.

Unlike Level01 it has no tether, slow motion, targets or grabbables, and the arena is smaller than the camera view, with empty space around the walls.

### Scene: BullseyeFunnel

`Assets/Scenes/BullseyeFunnel.unity` — a copy of [BodySling](#scene-bodysling) (same BaseLevelObjects overrides, light, arena walls, player, spawner, combo counter, MoneyWallet) without its test set. Instead, under `--- Level ---` (root objects, linked prefab instances, prefab defaults except `size`):

- **Bullseye** — [Bullseye.prefab](#bullseye-bullseyeprefab) at (15.64, 0), rotation 90 (upright), prefab size 0.25 x 0.15: entirely in front of `Wall_Right` (inner edge x = 15.715), its back flush against the wall. Its arena-facing face is at x = 15.565, 0.15 proud of the wall; it spans y = -0.125 .. 0.125.
- **SlowWall** — [SlowWall.prefab](#body-sling-walls-wallprefab-slowwallprefab) at (15.0725, 0), rotation 0, size 0.25 x 3 (x = 14.9475 .. 15.1975, y = -1.5 .. 1.5). Its right face is 0.3675 from the bullseye's face and 0.5175 from the right wall, less than an enemy's diameter (1), so nothing that walks can get between them; flying enemies pass through it.
- **FunnelWall_Top** / **FunnelWall_Bottom** — [Wall.prefab](#body-sling-walls-wallprefab-slowwallprefab) at (12.9555, 2.6945) rotation 45 and (12.9555, -2.6945) rotation -45, size 0.5 x 5. A funnel symmetric about y = 0, wide end toward the arena (inner corners at (11.01, ±4.29)), narrow end at the slow wall: the inner corners there are at (14.5465, ±0.75), so the aperture is 1.5 (1.5 enemy diameters), and the walls' outer corners reach x = 14.9, 0.05 left of the slow wall.

An enemy launched along y ≈ 0 (centre within ±0.25 at the aperture) flies through the aperture and the slow wall and hits the bullseye. The spawner's spawn points (at least `edgeInset` 1.43 from the arena's edge, clear of walls) never fall behind the slow wall.

### Scene: GlueSquare

`Assets/Scenes/GlueSquare.unity`: a copy of the BodySling scene (same Base Level Objects instance and overrides, light, player at the origin, spawner, combo counter, MoneyWallet, separators) without its test set, with a square arena and two glue puddles.

- **Level** — the four arena walls, 0.5 thick, whose inner edges enclose **19.29 x 19.29** centred at the origin (inner edges at x = ±9.645, y = ±9.645):
  - `Wall_Top` / `Wall_Bottom` at (0, ±9.895), size 20.29 x 0.5.
  - `Wall_Left` / `Wall_Right` at (±9.895, 0), size 0.5 x 20.29.
  - Sized like the BodySling arena walls: BoxCollider2D size and `Visual` scale set to the same values.
- **GluePuddle_Left** / **GluePuddle_Right** — [GluePuddle.prefab](#glue-puddle-gluepuddleprefab) instances with prefab defaults at (-4.8225, 0) and (4.8225, 0): the 1/4 and 3/4 points across the arena (±19.29 / 4), placed after `Level` under `--- Level ---`.
- **BodySlingEnemySpawner** — `arenaSize` (19.29, 19.29), all other values default.
- Camera unchanged (orthographic size 11.43); the square fits inside the view.

### Scene: PayoffCorners

`Assets/Scenes/PayoffCorners.unity`: a copy of [BodySling](#scene-bodysling) (same objects, overrides, controls and separators) without its test set, with a square arena and a [payoff hole](#payoff-hole-payoffholeprefab) in each corner.

- **Level** — `Wall_Top` / `Wall_Bottom` at (0, ±9.895), collider size and `Visual` scale 20.29 x 0.5; `Wall_Left` / `Wall_Right` at (±9.895, 0), 0.5 x 20.29. Inner edges enclose **19.29 x 19.29** centred at the origin (BodySling's arena height).
- **BodySlingEnemySpawner** — `arenaSize` (19.29, 19.29); everything else default.
- **PayoffHole_TopLeft / _TopRight / _BottomLeft / _BottomRight** — PayoffHole.prefab instances with prefab defaults (radius 1), at (±8.945, ±8.945): each centre is 0.7 x radius in from both inner edges of its corner, so 81.2 % of the hole's circle lies inside the arena.
- Spawning: the spawner only avoids colliders, and the holes have none, but spawn points stay `edgeInset` (1.43) from the edges, so the closest one to a hole, (±8.215, ±8.215), is 1.03 from its centre: enemies never spawn inside a hole. Walking enemies can wander into one.

### Player (BodySlingPlayer.prefab)

Walk toward the cursor; hold LMB and drag to pull the body back, release to launch it the opposite way. A pull-back shorter than `minDrag` does nothing, and the button is ignored during a flight.

- **Prefab**: root (tag `Player`, scale 1) with a kinematic Rigidbody2D, CircleCollider2D (radius 0.5) and `BodySlingPlayer`; child `Visual` (Circle, light blue, sorting order 4); child `AimVisual` with `BodySlingAimVisual` and its three LineRenderers (sorting order 3: above enemies, below the player). The body and collider exclude the `Enemy` layer, so the player never pushes enemies; the global collision matrix is unchanged.
- **Motion runs in `Update`**, not in the physics step, so the body follows the cursor and launches in the same frame as the input, with no interpolation delay. The result doesn't depend on the frame rate: the flight uses the closed form of the reference's 1/120 s simulation, and walking is substepped at 1/120 s or finer. The script owns the position (moving the transform from outside has no effect while it is enabled) and writes the real velocity to `Rigidbody2D.linearVelocity`.
- **Walls** (static colliders on the `Obstacle` and `SlowWall` layers) are found with circle casts, so nothing tunnels. Walking and dragging slide along them; touching one ends a flight. Power comes from the actual pull-back, so a wall that blocks the drag limits it. Don't place the player overlapping a wall.
- **Hits**: during a flight the path is swept against the `Enemy` layer. Each `IBodySlingTarget` whose `CanBeHit` is true is hit at most once per flight, along the flight direction; the player passes through.
- `BodySlingEvents.FlightStarted` is raised on each launch. Read-only state: `IsInFlight`, `IsDragging`, `Position`, `Power`, `LaunchDirection`, `Anchor`.
- Tests drive it with `SetCursorOverride(Vector2?)`, `Press()` and `Release()`.

#### Tunable values (BodySlingPlayer)

| Field | Default | Meaning |
|---|---|---|
| `walkSpeed` | 8.571 | Top walking speed, units/s |
| `walkAcceleration` | 100 | Velocity change per axis, units/s² |
| `stopDistance` | 0.4286 | No walking within this distance of the cursor |
| `slowDistance` | 1.607 | Speed ramps up to full over this distance beyond `stopDistance` |
| `maxDrag` | 2.4107 | Longest pull-back (full power) |
| `minDrag` | 0.3214 | Shorter pull-backs don't launch |
| `minLaunchSpeed` / `maxLaunchSpeed` | 22.143 / 56.25 | Launch speed at zero / full power, units/s |
| `minFlightDuration` / `maxFlightDuration` | 0.39 / 0.45 | Flight time at zero / full power, s |
| `flightDrag` | 4 | Speed = launch speed x exp(-`flightDrag` x time / duration) |
| `hitMargin` | 0.071 | Extra reach when testing enemy hits |
| `minEnemyLaunchSpeed` / `maxEnemyLaunchSpeed` | 19.286 / 43.572 | Speed given to a hit enemy at zero / full power |
| `minDamage` / `maxDamage` | 7 / 28 | Damage at zero / full power (rounded) |
| `wallMask` / `enemyMask` | Obstacle, SlowWall / Enemy | Layers that block / can be hit (Nothing = these) |
| `worldCamera` | (empty = Camera.main) | Camera used to convert the cursor to world space |

#### Tunable values (BodySlingAimVisual, on `AimVisual`)

Pairs are the values at zero / full power. Alphas are as perceived (gamma space, like the reference); the code converts them for the project's linear blending.

| Field | Default | Meaning |
|---|---|---|
| `pullColor`, `pullAlpha`, `pullWidth` | #7BEEE9, 0.4 / 0.9, 0.0714 / 0.1786 | Dashed line from the drag start to the player |
| `dashLength`, `dashGap` | 0.2143, 0.1786 | Dash pattern |
| `ghostColor`, `ghostAlpha`, `ghostWidth` | #A6FFF1, 0.28 / 0.63, 0.0714 | Player outline at the drag start |
| `launchColor`, `launchAlpha`, `launchWidth` | #B4FFF0, 0.4 / 0.95, 0.1071 | Line in the launch direction |
| `launchMinPower` | 0.06 | The launch line is hidden at or below this power |
| `launchStart`, `launchEnd` | 0.7857, 1.7143 / 3.5714 | Launch line start and end, from the player's centre |

### Body sling enemies (BodySlingEnemy.prefab)

The reference game's enemies, moved by Unity's 2D physics engine: harmless teal circles that wander, fly when the player's body hits them, bank off walls and knock each other into chains.

- **Prefab**: layer `Enemy`; root (scale 1): dynamic Rigidbody2D (mass 1, gravity 0, **linear damping 0.5**: all slowing down, tune it here; rotation frozen, Continuous collision, Interpolate, never sleeps), CircleCollider2D (radius 0.5, `BodySlingEnemy.physicsMaterial2D`: restitution 0.45, friction 0), `Health` (240), `BodySlingEnemy`. Children: `Visual` (Circle, #42c5bd, order 0) and `HealthBar` (orders 1 and 2), which is inactive until the first damage.
- **Contacts**: the collider's own include / exclude layers (not the global matrix) let it touch only `Enemy`, `Obstacle` and, while walking, standing or resting, `SlowWall` colliders; flying enemies pass slow walls. The player's body excludes `Enemy`, so the player and the enemies never push each other. Enemy-to-enemy contacts are resolved by the engine (equal masses, restitution 0.45), so momentum is conserved; there is no custom speed transfer, chain-depth limit or mass rule.
- **Units**: the settings keep the reference's internal speeds; the engine works with visible speeds = internal x `visibleSpeedFactor` (0.75). E.g. a full-power body hit (internal 43.57) launches at 32.7 u/s.
- **Slowing down**: only the Rigidbody2D's linear damping (the engine scales the velocity by 1 / (1 + dt x damping) every physics step: about e^(-0.5 t)). It applies to everything that is not walking: flying, staggered or pushed enemies and glued groups alike, so any speed an enemy or a group gets (a hit, a push, a stick) carries on and fades the same way; nothing sets a velocity to zero. A speed v glides (v - v') / 0.5 units until it is down to v'. A full-power hit flies 55.5 u in the 3.8 s flight (left at 4.9 u/s) and drifts about 10 u more; a launch at internal 19.3 (14.5 u/s) reaches the stop speed just after 3.8 s.
- **States**: *Wander* (walks toward random points: the script sets the walking velocity each physics step; sidesteps and backs off near the object tagged `Player`), *Launched* (flies with the engine; tiers, impacts, passing slow walls), *Stagger* (no steering: it keeps any speed it has and drifts, damped; **AI paused while fast**, the Level01 rule: while faster than `wanderSpeed` + 0.25 (`FastSpeedTolerance`, fixed in code like `Enemy.FastSpeedTolerance`) it only coasts, and the stagger time (`postLaunchStagger` / `impactStagger`) counts from the moment it is that slow), then Wander again, walking on in the direction it drifts (so its velocity doesn't jump; a standing one picks a point as before) (walking sets the velocity: walking enemies are not drifted; the script adds the step's damping back, so they walk at `wanderSpeed`). *Stuck*: member of a glued group at rest (see [Glue puddle](#glue-puddle-gluepuddleprefab)). A launch ends below `stopSpeed` (visible 1.875 u/s) or after `maxLaunchDuration`, followed by `postLaunchStagger`; the enemy keeps its velocity when the launch ends.
- **Walls** (`Obstacle` colliders, also the bullseye): the engine keeps flying enemies from passing them (continuous collision); the script then sets the speed away from the wall to `wallBounce` x the speed into it (friction 0 keeps the sideways speed), and damages the enemy by impact tier (speed into the wall, internal units), at most once per `wallDamageCooldown`.
- **Enemy impacts**: when a launched enemy (or a flying corpse) touches another enemy, the tier comes from their relative speed along the contact before the engine resolved it (internal units: x 1/0.75). At least a bump: the struck enemy takes `impactDamage` (plus the striker's multi-hit bonus), the striker `selfDamageRatio` of it, `BodySlingEvents.Bounced` is raised, and the same pair can't impact again for `pairCooldown`. The struck enemy flies on with the speed the engine gave it (state Launched, `ChainDepth` = striker's + 1) if that is at least the stop speed, otherwise it staggers for `impactStagger` (drifting on with that speed). Walking enemies touching each other are just separated by the engine.
- **Death**: killed while flying, it turns dark blue, keeps flying and hitting others, and is removed when it stops. Otherwise it is removed at once.
- **Score** (`ScoreEvents.Gain`): `hitScore` for damaging a live enemy with the player's body or a launched enemy, `killScore` instead if that kills it. Wall and self-damage never score.
- `HitByBody` (`IBodySlingTarget`) sets the velocity to the launch speed x 0.75 along the flight direction (state Launched, `ChainDepth` 0), then damages. `BodySlingEvents.Bounced` is raised for every wall or enemy impact of at least the bump tier.
- `BodySlingEnemy.WallTouched(enemy, collider)` (static event) is raised from the physics contact whenever a launched enemy (alone or a member of a flying group) touches an `Obstacle` collider (used by the [bullseye](#bullseye-bullseyeprefab)).
- Read-only: `State`, `Position` / `Velocity` (physics; in a rigid group the group's body), `ChainDepth`, `Mass` (1, or the group's), `Active`, `AnyLaunched`.

#### Tunable values (BodySlingEnemySettings.asset; Assets > Create > Billiard Sling > Body Sling Enemy Settings)

Speeds marked internal are multiplied by `visibleSpeedFactor` for the engine.

| Field | Default | Meaning |
|---|---|---|
| `wanderSpeed` | 1.571 | Walking speed, units/s (visible) |
| `wanderDistance` | 2.07 - 5.54 | Distance of a new wander point |
| `wanderInterval` | 1.9 - 3.4 | Seconds until a new point is picked anyway |
| `wanderReachedDistance` | 0.393 | Closer than this counts as reached |
| `arenaMargin` | 0.25 | Gap between wander points (enemy edge) and the arena's edge |
| `sidestepRange` / `sidestepSpeed` | 1.893 - 3.929 / 0.607 | Player distance band for sidestepping / speed at its near end |
| `retreatDistance` / `retreatSpeed` | 1.714 / 0.679 | Backs off from a player closer than this / speed |
| `visibleSpeedFactor` | 0.75 | Visible speed / internal speed |
| `stopSpeed` / `maxLaunchDuration` | 2.5 / 3.8 | A launch ends below this internal speed / after this time (the speed is kept, damping slows it) |
| `postLaunchStagger` | 0.45 | Seconds without steering after a launch, counted once it is down to walk speed + 0.25 |
| `minImpactSpeed` / `bumpMaxSpeed` / `hitMaxSpeed` | 2.143 / 7.857 / 17.143 | Tier limits (internal speed into the surface): none, bump, hit, crash |
| `wallBounce` | 0.65 | Share of the speed into an Obstacle collider that is returned |
| `wallDamage` | 1 / 4 / 10 | By tier (bump / hit / crash) |
| `wallDamageCooldown` | 0.06 | Seconds between two wall damages |
| `impactDamage` | 5 / 17 / 34 | To the struck enemy, by tier |
| `multiHitBonus` / `maxMultiHitBonus` | 0.15 / 0.45 | Extra damage per enemy already hit in this launch / limit |
| `selfDamageRatio` | 0.22 | Share of the impact damage the striker takes |
| `impactStagger` | 0.25 / 0.5 / 0.8 | Stagger of a struck enemy left slower than the stop speed, by tier |
| `pairCooldown` | 0.16 | Seconds before the same two enemies can impact again |
| `hitScore` / `killScore` | 5 / 15 | Score for a damaging hit / for a killing hit (total) |

Enemy-to-enemy restitution (0.45) and friction (0) are on `BodySlingEnemy.physicsMaterial2D`; the slowing down is the prefab Rigidbody2D's `linearDamping` (0.5), which glued groups copy. On the prefab: `Health.maxHealth` 240, `BodySlingEnemy.deadColor` (0.08, 0.1, 0.35).

### Body sling spawner (BodySlingEnemySpawner)

Component for an empty object in the scene. Fills the arena at the start, then tops it up. Spawn points are random, clear of `Obstacle` and `SlowWall` colliders, and away from the object tagged `Player` and other enemies; those two distances relax from preferred to minimum as attempts fail. If none is found, the next refill tries again.

| Field | Default | Meaning |
|---|---|---|
| `enemyPrefab` | none | BodySlingEnemy.prefab |
| `targetCount` | 20 | Enemies kept alive (flying corpses count until they are gone) |
| `refillInterval` / `maxPerRefill` | 0.38 / 9 | Seconds between refills / most enemies per refill |
| `arenaCenter` / `arenaSize` | (0, 0) / (31.43, 19.29) | Arena between the walls' inner edges; also limits wandering |
| `edgeInset` | 1.43 | Distance of spawn points from the arena's edge |
| `wallClearance` | 1.07 | Free radius around a spawn point |
| `playerDistance` | 3.57 - 10 | Minimum - preferred distance to the player |
| `enemyDistance` | 1.07 - 2.857 | Minimum - preferred distance to other enemies |
| `maxAttempts` | 1500 | Random points tried per enemy |

### Body sling walls (Wall.prefab, SlowWall.prefab)

Rectangular walls for the body sling scene (`Assets/Prefabs/BodySling/`). Root (scale 1): BoxCollider2D (static, **Bouncy** material, like the arena walls) and `Wall`; child `Visual` (Square sprite). Rotate the root freely.

- **Resize with `Wall.size`** (width, height in units) on the root: it sets the collider size and the `Visual` scale together, in the Editor as soon as the field changes (prefab or instance) and at runtime (also through the `Size` property). Don't edit the collider or the `Visual` scale by hand. Default 1 x 4.
- **Wall.prefab** — layer `Obstacle`, grey like the arena walls (sorting order 0). Blocks everything: the player (walking, dragging, ends a flight) and enemies (a physics contact for every enemy; launched enemies bounce off it with the arena walls' bounce and damage).
- **SlowWall.prefab** — layer **`SlowWall`** (user layer 9), semi-transparent grey (alpha 0.35, sorting order -1: drawn below enemies). Blocks the player always (in the player's `wallMask`) and enemies that walk, stand or rest in a glued group (their collider includes `SlowWall` then), but launched enemies (and flying groups) exclude it: they fly through at any speed and never bounce off it. An enemy that lands inside one is pushed out by the engine once it stands. The spawner keeps spawn points clear of it.
- The Physics 2D collision matrix is unchanged: the enemies switch `SlowWall` on and off in their own collider's include / exclude layers. No Level01 object is on it, so Level01 is not affected.

### Combo counter (ComboCounter.prefab)

Place it at the arena's centre. A huge faint number counting the bounces since the player's launch. `BodySlingEvents.FlightStarted` starts a chain (nothing shown yet); every `Bounced` adds 1 and pulses the number. The chain ends when no enemy is launched and `maxFlightTime` has passed since the launch: the number flashes white, stays, then fades. Long chains make it bigger and tremble.

World Space Canvas (sorting order -10, behind player and enemies; scale 1/28, so its units are the reference's pixels). `Number` holds three legacy Texts: `Mask` (invisible, stencil), `Outline` (uGUI Outline effect) and `Fill`. Mask and Outline use `ComboNumberOutline.shader`, because a plain Outline effect also covers the inside of a see-through number. Alphas are given as in the reference (gamma blending) and converted for this project's linear blending.

| Field | Default | Meaning |
|---|---|---|
| `maxFlightTime` | 0.45 | Longest player flight: the chain lasts at least this long |
| `endHold` / `fadeTime` | 1 / 0.68 | Seconds the final number stays / fades |
| `chainColor` / `endColor` | #b4f7e6 / white | Number colour during the chain / after it |
| `fillAlpha` / `outlineAlpha` | (0.18, 0.13, 0.70) / (0.14, 0.16, 0.30) | Base alpha, added by a pulse, added by the end flash |
| `pulseTime` / `pulseScale` | 0.22 / 0.08 | Length of a bounce's pulse / scale it adds |
| `growthPerBounce` | 0.021 | Scale added per bounce (at most 35) |
| `tremble` | 1.35 | Constant tremble added per 5 bounces, pixels |

### Money (MoneyDrop.prefab, MoneyWallet)

Port of the reference's gold drops (no upgrades, combo money boost, magnet field or pull animation).

- `MoneyDrop.Spawn(MoneyDrop prefab, Vector2 position, int amount, int pieces)` — the API every money source calls. Pieces start at evenly spaced angles from a random phase (angle = phase + i x 360° / pieces), `spawnDistance` from the point, moving outward at `spawnSpeed`. The first piece carries amount - pieces + 1, the others 1 (pieces is limited to the amount). Each frame a piece moves, its velocity is multiplied by exp(-`drag` x dt), and while it still moves it is pushed out of `wallMask` colliders (also right after spawning). Its centre never crosses a `wallMask` collider: the scatter offset and each frame's movement are raycast and stop at the first wall (the velocity's into-wall part is dropped, so it slides along), so a piece spawned next to a thin wall stays on the payout point's side.
- Pieces then lie on the floor until the centre of the object tagged `Player` is within `pickupRadius`: the value is credited to the scene's `MoneyWallet` at once and the piece is removed (without a wallet the money is lost).
- `MoneyWallet` — component for an empty object in the scene's `--- Functionality ---` group (not in BaseLevelObjects: no UI). `Total`, `Add(amount)`, `Changed` event; `MoneyWallet.Current` is the enabled one.
- Prefab: root (scale 1) with `MoneyDrop`; child `Visual` (GoldNugget sprite, #ffcf59 / #b57a29, sorting order -1: below enemies). No collider.

| Field (MoneyDrop.prefab) | Default | Meaning |
|---|---|---|
| `radius` | 0.25 | Radius against walls |
| `pickupRadius` | 2.321 | Collected when the player's centre is this close |
| `spawnDistance` | 0.286 - 0.714 | Distance of a new piece from the payout point |
| `spawnSpeed` | 0.893 - 2.857 | Its initial speed, outward (units/s) |
| `drag` | 7 | Velocity x exp(-drag x dt) |
| `wallMask` | Obstacle | Pushed out of these |

### Payoff hole (PayoffHole.prefab)

A dark circle on the floor. Every body sling enemy (walking, flying or a flying corpse) whose centre comes within `radius` of its centre is removed (no score, no death) and tallied; the player is never affected. When the tally reaches `threshold` it pays out `payoutAmount` in `payoutPieces` drops at its centre, once, and becomes inactive (dimmer colour): objects then pass over it. Removed enemies leave `BodySlingEnemy.Active` at once and the spawner refills them as usual.

Prefab: root (scale 1) with `PayoffHole` (runs after the enemies each frame); child `Visual` (Circle, sorting order -5, scaled to the radius); child `Counter` (world-space Canvas, sorting order 10 like the score popups, so it stays readable above enemies and the player; legacy `Text`, LegacyRuntime font size 64, white, centred) with `PayoffHoleCounterText`. No collider.

**Counter**: shows the tally against the threshold, e.g. "3/5", centred on the hole. UI only: `PayoffHole` keeps the logic and exposes `Tally`, `Threshold`, `IsActive`, `Radius` and the `TallyChanged` event (raised after each swallow, after the payout on the last one); `PayoffHoleCounterText` refreshes on that event. Its scale is `scalePerRadius` (0.01) x `radius`, so the text fits inside the hole at any radius. After the payout it keeps the final count ("5/5") and takes `inactiveColor` (white at alpha 0.35, like the hole's own dimmed colour).

| Field (PayoffHoleCounterText) | Default | Meaning |
|---|---|---|
| `hole` / `text` | the parent PayoffHole / the Text on `Counter` | |
| `scalePerRadius` | 0.01 | `Counter` scale per unit of the hole's radius |
| `activeColor` / `inactiveColor` | white / white at alpha 0.35 | Text colour while open / after the payout |

| Field (PayoffHole) | Default | Meaning |
|---|---|---|
| `radius` | 1 | Radius of the hole |
| `threshold` | 5 | Enemies swallowed before it pays out and closes |
| `payoutAmount` / `payoutPieces` | 20 / 5 | Money paid out / drops it is split into |
| `dropPrefab` | MoneyDrop.prefab | |
| `visual`, `activeColor` / `inactiveColor` | Visual, (0.03, 0.04, 0.07) / same at alpha 0.35 | |

### Bullseye (Bullseye.prefab)

A small solid target, a thin rectangle 0.25 units long (a quarter of an enemy's diameter) and 0.15 thick. Root (scale 1, layer `Obstacle`): static Rigidbody2D, BoxCollider2D (Bouncy material), `Bullseye`; child `Visual` (Square, sorting order 0). Rotate the root freely; **resize it with `Bullseye.size`** (length, thickness), which sets the collider size and the `Visual` scale together, in the Editor and at runtime (also through the `Size` property), like `Wall.size` (both use `BoxSize`). Don't edit the collider or the `Visual` scale by hand. As an Obstacle, flying enemies bounce off it with the normal wall rules (including wall damage) and the player's flight ends on it. A flying enemy (also a flying corpse) touching it pays out `payoutAmount` in `payoutPieces` drops on the side the enemy came from (`Bullseye.PayoutPoint`: the collider's point closest to the enemy's centre, moved toward the enemy by the drop's `radius` + 0.02, so no piece starts inside the bullseye or a wall it is embedded in, as in [BullseyeFunnel](#scene-bullseyefunnel)) and turns it off for `cooldown` seconds (dimmer colour; it stays solid). Walking enemies pushed against it and the player never pay. Hits are seen through `BodySlingEnemy.WallTouched` (raised whenever a launched enemy touches an Obstacle collider).

| Field (Bullseye) | Default | Meaning |
|---|---|---|
| `size` | 0.25 x 0.15 | Length and thickness (units): collider size and `Visual` scale |
| `payoutAmount` / `payoutPieces` | 5 / 3 | Money per hit / drops it is split into |
| `cooldown` | 3 | Seconds off after a hit |
| `dropPrefab` | MoneyDrop.prefab | |
| `visual`, `activeColor` / `inactiveColor` | Visual, (1, 0.33, 0.27) / (0.4, 0.2, 0.2) | |

### Glue puddle (GluePuddle.prefab)

A flat glue blob on the floor that makes enemies sticky. Code: `GluePuddle.cs` (the puddle), `BodySlingEnemy.Glue.cs` (a partial of `BodySlingEnemy`: sticky enemies and stuck groups, `BodySlingEnemy.GlueGroup`) and `BodySlingGroupCollider.cs` (a member's collider on a group's body, created at runtime).

- **Prefab**: root (scale 1) with `GluePuddle` (all tunables); child `Visual` (Circle, #E8D98A, sorting order -5: below enemies and the player, above the combo counter), scaled to the radius by the script. No collider: contacts are distance tests run in every physics step, so a flying enemy can't skip it.
- **Gluing**: any contact (circles overlapping) with a body sling enemy, walking or flying, alone or in a group, a corpse in flight included. The player never triggers it. An enemy alone gets a group of 1 with capacity `stickCount` (n); a group of k that touches it gets capacity n + k (replacing its old one). The puddle then hides for `cooldown` seconds and returns (if an enemy is on it then, it glues it at once).
- **Stick points** left = capacity - group size (never below 0); stickiness belongs to the whole group. While a group has at least 1 point left, any physics contact between one of its members and another enemy (walking or flying, alone or in a group) merges the two, even beyond the capacity; the merged group keeps the larger capacity of the two. A group with no points left stays together but no longer sticks. Walls never stick.
- **A sticky enemy alone** (group of 1) behaves like any other enemy (wanders, flies, hits) but sticks on contact.
- **Two or more are a rigid group**: one compound dynamic Rigidbody2D (a scene-root object named `GlueGroup`, mass = member count, the enemies' body settings, including their linear damping) carries a copy of each member's collider at its offset (`BodySlingGroupCollider`, forwarding contacts and body hits to the member); the members' own bodies are switched off and their transforms follow (interpolated). So the engine resolves every contact against the whole group's mass: a group of 2 struck head-on by an enemy gets (1 + 0.45) / 3 of its speed, a group of 2 striking an enemy knocks it to (1 + 0.45) x 2/3 of its speed and keeps going forward. Inert (state *Stuck*): no walking or steering, only the damping, so a push by a walker, a hit or a stick carries on after the contact and fades like any enemy's speed (a group pushed at 1.2 u/s glides about 2.4 u once the push ends); it flies (members *Launched*) while it is faster than the stop speed, with the flight rules of a single enemy (damping, `maxLaunchDuration` (after which it doesn't fly again until it has been below the stop speed), wall bounce and tiered wall damage of the touching member with one wall-damage cooldown for the group, impacts and damage by the touching member, `Bounced` events), then rests (inert) and drifts to a stop.
- **A stick replaces the impact**: no damage. The engine has already resolved the contact (a bounce, which conserves momentum); the merged group goes on with the total momentum over the total mass (a flier sticking to a still enemy: half its speed), and one `Bounced` is raised if either part was flying. Below the stop speed it rests (inert), keeping that speed.
- **Body hit** (`HitByBody`, the player flying into any member): the group bursts. Its body is removed, every member gets its own body back and is launched (state *Launched*, chain depth 0) straight away from the group's centre at the burst speed of the puddle that glued it last (x 0.75 for the engine); the member that was hit also takes the body hit's damage and scores as usual. A sticky enemy alone just loses its stickiness and is launched as usual. (Other members the same flight sweeps through afterwards are hit as ordinary enemies.)
- **Walls, bullseye, payoff hole**: a group at rest or flying collides like a single enemy in the same state (rest: `Obstacle` and `SlowWall`; flying: `Obstacle` only, passing slow walls); a flying member touching an `Obstacle` collider raises `BodySlingEnemy.WallTouched`, so a bullseye pays for it. A member removed by a payoff hole (or destroyed any other way) leaves its group with its own body: the rest stays a group (a freed stick point), or the last one goes on alone.
- **Death**: a member killed in flight stays in the group (a corpse) until the group stops, then is removed as usual; a member killed at rest is removed at once. When a group is down to one member, that one goes on alone (a group of 1 that keeps the capacity).
- **Tint**: a glued enemy's `Visual` takes the puddle's colour (its `Visual` sprite colour) while its group has stick points left, a fainter version (halfway to the enemy's own colour) with none left, and its own colour again once it is out of any group (burst, the rest of its group gone). The dead colour wins over the tint.

| Field | Default | Meaning |
|---|---|---|
| `stickCount` | 3 | n: capacity given to an enemy alone (a group of k gets n + k) |
| `cooldown` | 5 | Seconds the puddle is gone after gluing |
| `burstSpeed` | 25 | Internal launch speed of the members when the player bursts a group (visible 18.75) |
| `radius` | 1 | Radius of the puddle, units |
| `visual` | `Visual` | Circle sprite scaled to the radius, hidden during the cooldown |

## UI

### Player speed text (PlayerSpeedText.prefab)

`Assets/Scripts/UI/PlayerSpeedText.cs` — every frame (`Update`) sets its `text` to `"Speed: " + body.linearVelocity.magnitude` with one decimal (e.g. `Speed: 5.3`, invariant culture). Fields: `text` (legacy `Text`; empty = the Text on the same object), `body` (Rigidbody2D; empty = the Rigidbody2D of the object tagged `Player`, looked up until found).

`Assets/Prefabs/UI/PlayerSpeedText.prefab`: one object — RectTransform anchored and pivoted bottom-left, at (20, 20) (20 px margin), 400 x 50; legacy `Text` (built-in LegacyRuntime font, size 32, white, lower left, overflow on, not a raycast target, shows `Speed: 0.0`) and `PlayerSpeedText` (`text` = that Text, `body` empty).

Placement: a child of any Screen Space Overlay canvas (CanvasScaler 1920 x 1080); it sits in the canvas's bottom-left corner. In Level01: instance under `BaseLevelObjects/HUDCanvas`.

### Gold counter (GoldCounter.prefab)

`Assets/Scripts/UI/GoldCounterText.cs` — every frame shows `"Gold: " + MoneyWallet.Current.Total` (e.g. `Gold: 12`); the text is hidden in a scene without a `MoneyWallet` (Level01). UI only: the money is kept by the wallet.

`Assets/Prefabs/UI/GoldCounter.prefab`: one object — RectTransform anchored and pivoted top-right at (-24, -76), 400 x 50 (just under "slow-mo available", which spans 16 - 76 px from the top); legacy `Text` (LegacyRuntime font, size 36, white, upper right, overflow on, not a raycast target, shows `Gold: 0`) and `GoldCounterText`. In BaseLevelObjects: instance under `HUDCanvas`.

### Controls guide (ControlsGuide.prefab)

- `ControlsGuide` (root component): Tab (`Keyboard.current.tabKey`) calls `Toggle()`. It starts visible (`IsVisible` true). `SetVisible(bool)` / `Toggle()` set the `guide` object active while visible and the `hint` object active while hidden.
- `Assets/Prefabs/UI/ControlsGuide.prefab` has no Canvas of its own: place it under a Screen Space Overlay canvas (CanvasScaler 1920 x 1080). Root `ControlsGuide`: RectTransform stretched over the whole canvas, `ControlsGuide` component. Children (legacy uGUI `Text`, built-in LegacyRuntime font, white, no raycast target, overflow on):
  - `Guide` — size 30, upper-left aligned, anchored to the top-left corner at (24, -16), 600 x 240. Text: "Controls", "Mouse position: move", "Hold LMB: tether / swing", "Release LMB: reel back / throw", "RMB: slow motion", "Tab: hide this guide", "Esc: scene menu".
  - `Hint` — "Tab: show controls", size 28, upper centre aligned, anchored top centre at (0, -100), 400 x 40: just below the score text (top centre, 20 px down, 80 high). Inactive in the prefab.
- In Level01: instance under `BaseLevelObjects/HUDCanvas`.

## Tests

PlayMode tests in `Assets/Tests/PlayMode/` (Window > General > Test Runner > PlayMode).

`SceneMenuTests.cs` (loads SceneMenu):

- one button per scene (BullseyeFunnel, GlueSquare, PayoffCorners) labelled with its name, under the GridLayoutGroup; time scale reset to 1 on load;
- each button loads its scene, and that scene's `EscapeToMenu.LoadMenu()` (what Esc calls) returns to SceneMenu;
- empty, null and missing (not in the build list, with its warning) entries are skipped without errors.

`PlayerMovementTests.cs`:

- accelerates to max speed in the expected number of physics steps and never exceeds it;
- reaches a fixed target and stays on it (no drift, near-zero velocity) for a second;
- follows a target circling faster than the player can, never exceeding max speed, then settles when it stops.

`LevelBoundsTests.cs` (loads Level01, with the EnemySpawner disabled and enemies removed so they can't push the player):

- the walls' outer edges match the camera view at 16:9, and every collider under `Level` is on the Obstacle layer, static, inside the view and clear of the spawn;
- the player driven into each of the four walls reaches it, never passes it, and then rests against it (no drift, near-zero velocity);
- the player driven into a box and a circle obstacle reaches it and never enters it.

`EnemyTests.cs` (needs the `Obstacle` and `Enemy` layers):

- damage lowers health and the health bar fill;
- a big (non-lethal) hit above the knock-out threshold does not stun or tint, and the AI keeps running;
- a conscious (also a damaged) enemy is grabbable;
- an enemy flung at 10 u/s has its AI paused (no steering, only damping slows it) until it is back at walk speed, then the AI resumes;
- the AI is off while grabbed and back on after release;
- death is a permanent knock-out (AI off, dark blue tint), ignores further damage, and the enemy is removed after the despawn delay;
- the enemy reaches the player around an obstacle placed between them, never above max speed;
- the spawner places N enemies inside its area, clear of obstacles, of each other and of the player.

`BodySlingPlayerTests.cs` (default values, no mouse; targets are a test double of `IBodySlingTarget`):

- the drag follows the cursor offset and clamps at the maximum; a wall blocks it, limits the power and is slid along; a too short drag doesn't launch;
- at a small, medium and full drag the launch direction, travel and flight time match the HTML build (within 5%);
- a flight hits each target in reach once with the right direction, speed and damage, ignores one that can't be hit, and passes through;
- a thin wall ends a full-power flight; a target behind it isn't hit;
- walking reaches top speed, stops at the stop distance, and slides into and out of a corner.

`PlayerQuickHitTests.cs` (targets are test-only `TestDamageable` objects on the Default layer):

- a hit damages a target inside the radius once, not one outside it, and a target with two colliders only once;
- the knockback pushes a target directly away from the player with the configured impulse, and does not move one outside the radius;
- a second hit during the cooldown does nothing; one after the cooldown works;
- the flash is hidden, shows on a hit at full alpha sized to the radius, and hides after its duration.

`TetherTests.cs` (test-only `TestGrabbable` and the shared `TestDamageable`; objects built far from the origin):

- tip stops exactly at `maxDistance`, reels back and goes idle; releasing LMB mid-flight reels back;
- tip stops on a wall thinner than one step (no tunneling) and reels back; tip stops on an ungrabbable target without grabbing it;
- the tip's reach is `maxDistance` even with a different `ropeLength` (set through reflection in the tests);
- grabs a grabbable at 1.5 units with `ropeLength` 3, at 4 with `ropeLength` 3 and at 4 with `ropeLength` 7 (`maxDistance` 5; OnGrabbed, joint length = `ropeLength` every time, max-distance-only): grabbed inside the rope length the rope is slack (the body stays put), grabbed beyond it the body is pulled in to `ropeLength` without a violent snap; when flung outward the body goes out to `ropeLength` but never past it; release removes the joint and calls OnReleased;
- a fast held body hitting an IDamageable deals one hit of factor * mass * speed (checked for two masses and two speeds); one below the threshold deals none;
- a release at or above the threshold doubles velocity and damage (one hit of 2 * mass * doubled speed), and the effect ends once the body is stopped; a release below the threshold keeps the velocity, no effect, no damage.

`GrabKickTests.cs` (a player Rigidbody2D with a set velocity and its own `GrabKickSettings` instance: impulse 0.3, min speed 0.1; real `Enemy` objects of mass 0.2 with AI off, no gravity or damping, grabbed at 2 units so the rope is slack; built far from the origin):

- the kick is perpendicular to the rope and on the side of the player's velocity: player velocity (1, 2) and (-1, -2) with the enemy on +x, and a diagonal rope; speed change = impulse / mass (1.5 u/s);
- a grab by the flying tip (no instant-grab target) kicks too;
- no kick with the player still or below `minPlayerSpeed`; no kick for a non-enemy grabbable (`TestGrabbable`);
- once per grab: the velocity stays at the kick for 10 held steps; a release and new grab kicks once more.

`ScoreTests.cs` (test-only objects built far from the origin; enemies built in code with the script defaults hitScore 5, killScore 10, max health 100):

- `ScoreKeeper` starts at 0 (text "0"), adds gains (5 + 15 = 20, text "20") and ignores a gain of 0; it spawns one popup per gain at the gain's position showing the amount;
- popup colour = gradient at amount / bestScoreForColor, clamped at 1 above it;
- a popup rises by `riseDistance` linearly over its life, stays opaque until `unfadedDuration`, fades linearly over `fadeTime`, then is destroyed;
- a damaging sling hit on an enemy scores one gain of 5; a killing hit one gain of 15; a hit below the threshold 0; a slung enemy killing itself on a wall (self-damage) 0; a slung enemy hitting another enemy scores only the struck one (one gain of 5, at its position).

`TetheredCollisionImmunityTests.cs` (test-only `TestGrabbable`s and `TestDamageable`; objects built far from the origin):

- a held body hitting another dynamic body off-centre keeps its velocity (within 0.05 u/s every step) while the other body is pushed away;
- a body swinging on a taut rope, hit from the player's side by a body flying outward, keeps its speed (within 0.1 u/s), stays on the rope circle and gets no radial kick;
- a held body still bounces off a static collider (no Rigidbody2D) and doesn't enter it;
- after release the immunity is off and a head-on hit with an equal-mass body slows the released body;
- a fast held body hitting a rigidbody with an `IDamageable` still deals one hit of mass * speed, and keeps its velocity.

`TetherInstantGrabTests.cs` (test-only `TestGrabbable`s; objects built far from the origin, any enemy/grabbable already in the scene deactivated for the test and restored after):

- a grabbable target in reach is attached on the same frame as `Press(aim, target)` (joint, OnGrabbed) with a wall in between; the visual tip starts at the player, advances at `tipSpeed` and reaches the body; it follows a moving body;
- releasing while the visual tip travels throws (joint removed, OnReleased, velocity kept);
- an out-of-reach target, or an ungrabbable one in reach, shoots the tip as before (reels back at `maxDistance` / off the target, no grab);
- through `TetherAutoAim.TryGetAimTarget`: an in-reach projectile behind a wall is exposed as the target and grabbed on press; the cursor fallback exposes no target and the tip flies toward the cursor.

`TargetTests.cs` (instances of Target.prefab / TargetGroup.prefab and test-only projectiles (Rigidbody2D + SlingDamage, thrown by `BeginHold`/`EndHold`), built far from the origin; listens to `ScoreEvents.ScoreGained`):

- the prefabs: Target root has a static Rigidbody2D that all its colliders belong to, all on Obstacle, Bouncy, root scale 1; every zone in the root's dictionary is one of its colliders and at least one collider is not in it; TargetGroup has 2+ targets and a final target among them;
- each zone scores its own value exactly once, at the contact point: the prefab's `Hittable` and a second test-only zone (score 7) added to the same target with `SetZoneScore` (so the root receives both zones' hits and tells them apart);
- a fast thrown projectile on a collider not in the dictionary (the frame) scores nothing (and bounces off);
- a slow projectile, and a fast unarmed one, on a zone score nothing;
- in a group, a hit on the final target's zone scores its score + `finalTargetBonus`, a hit on the other target's zone its plain score.

`InanimateGrabbableTests.cs` (objects built like Grabbable.prefab, far from the origin):

- the tether grabs an InanimateGrabbable (joint to its body, held), releases it, and it stays grabbable;
- a fast held grabbable hitting an IDamageable deals one hit of factor * mass * speed (two masses, two speeds);
- a fast throw applies no effect (velocity not doubled, `EffectMultiplier` stays 1) but is armed and deals one hit of mass * speed.

`TetherAutoAimTests.cs` (real `Enemy` objects built in code with AI off, all grabbable; test-only `TestGrabbable`s as projectiles; objects built far from the origin, and any enemy/grabbable already in the scene is deactivated for the test and restored after):

- rule 1: a conscious enemy is grabbable, and in range it wins over a closer projectile; the closest of several enemies in range is chosen;
- rule 2: a projectile in range wins over an out-of-range enemy; the closest of several projectiles in range is chosen;
- rule 3: with nothing grabbable in range, the closest grabbable at any distance, of either kind (projectile or enemy; a non-grabbable `TestGrabbable` doesn't count);
- rule 4: only on plain lists (unreachable with real enemies, which are always grabbable);
- rule 5: nothing at all aims at the (injected) cursor point and the tether fires toward it;
- pressing at the chosen point grabs that grabbable;
- the static rules on plain lists, incl. a target exactly at `maxDistance` counting as in range.

`ControlsGuideTests.cs` (an instance of ControlsGuide.prefab under a Screen Space Overlay canvas built in code):

- starts with the guide visible and the hint hidden;
- `Toggle()` hides the guide and shows the hint; toggling again restores both.

`EscapeToMenuTests.cs` (no keyboard; scene loads go through `EscapeToMenu.LoadSceneOverride`, cleared in TearDown, so the menu scene doesn't need to exist):

- BaseLevelObjects.prefab has an `EscapeToMenu` child (no Canvas) with the component, scene name `SceneMenu`;
- `LoadMenu()` requests exactly one load of `SceneMenu`;
- a scene name that isn't in the Build Settings list logs a warning, returns false and loads nothing;
- in Level01 and in BodySling the BaseLevelObjects instance has `EscapeToMenu`, the `ScoreKeeper` wired to `ScoreHUD/ScoreText`, the slow-mo indicator (and Level01's `SlowMotion` points at it), and the `ControlsGuide` with its guide and hint, whose guide text includes "Esc: scene menu".

`BodySlingWallTests.cs` (Wall.prefab / SlowWall.prefab with the body sling enemy and player prefabs; a fixed time per frame, reset in TearDown):

- the prefabs: Wall on Obstacle with the Bouncy material, SlowWall on SlowWall; `Size` sets the collider and `Visual` and the root keeps scale 1;
- a wandering enemy penned in by four slow walls never leaves the pen;
- a launched enemy flies through a slow wall about as far as with no wall (within 3 %), with no bounce or damage, and walks on afterwards;
- a Wall returns 0.65 of a launched enemy's speed into it and deals the 'hit' tier damage, like the arena walls;
- a slow wall stops the walking player, limits the drag (and its power), and ends a full-power flight.

`BodySlingEnemyTests.cs` (BodySlingEnemy.prefab with wandering off unless noted; one physics step per frame through `Time.captureDeltaTime`, reset in TearDown):

- the prefab is a dynamic body (mass 1, no gravity, linear damping 0.5, rotation frozen, continuous, interpolated) with restitution 0.45, friction 0, layer Enemy, health 240;
- a body hit at internal 19.286 and 43.572 launches at 0.75 x that and is slowed only by the damping (each step's speed = the last one / 1.01); both flights end at `maxLaunchDuration` (3.8 s) with the distance (v0 - v) / 0.5 (measured 24.60 u, left at 2.16 u/s, and 55.59 u, left at 4.89 u/s), then the enemy coasts, damped and without steering, until it is down to walk speed + 0.25, staggers 0.45 s more and walks again; a full-power hit on a walking enemy coasts after its capped flight and walks on in its drift direction without a jump (1.44 -> 1.57 u/s, change 0.13); a wandering enemy walks at 1.571 u/s;
- a wall returns 0.65 of the speed into it (sideways speed kept), deals its tier's damage and scores nothing; the fastest launch never passes a 0.05-thick wall or an enemy;
- a head-on hit on a still enemy conserves momentum within 5 % with restitution 0.45 (measured 9.71 / 9.87, 0.443), launches it one link deeper, deals the 'hit' tier damage and self damage and scores 5 for the struck enemy only; a soft bump leaves the struck enemy staggering, drifting on with the bump's speed (damped); a full-power launch along a row of 4 chains them at depths 0 - 3;
- an enemy killed in flight keeps flying and hitting, then disappears;
- the health bar shows only once damaged; the collider is found by queries and has no contact with other layers.

`BodySlingSpawnerAndComboTests.cs`:

- the spawner places 20 enemies clear of walls, player and each other, and refills 0, 9, 18, 20 after all are gone;
- the combo counter counts only during a chain, holds, fades and hides; the chain lasts while an enemy is launched; a new flight restarts it.

`SlowMotionTests.cs` (a `SlowMotion` built in code with its own `SlowMotionSettings` instance: factor 0.25, 1 s slow, 1 s fade, 1 s cooldown; `Time.timeScale` / `fixedDeltaTime` restored in TearDown):

- activation sets the time scale to the factor and scales `fixedDeltaTime` immediately; the scale holds for the slow duration, is halfway between factor and 1 mid-fade (rising, `fixedDeltaTime` following it) and exactly 1 (with the original `fixedDeltaTime`) at the end of the fade, then the cooldown runs and the ability is available again; the indicator is shown only while available;
- `TryActivate` is refused while slowed, while fading back and during the cooldown (time scale untouched), and works again after the cooldown;
- disabling or destroying the component mid-slow restores the time scale and `fixedDeltaTime`.

`PlayerSpeedTextTests.cs` (a body far from the origin and an overlay canvas built in code):

- the text shows the assigned body's speed with one decimal: velocity (3, 4) -> `Speed: 5.0`, (0, -2.34) -> `Speed: 2.3`, zero -> `Speed: 0.0`.

`MoneyTests.cs` (MoneyDrop.prefab, PayoffHole.prefab, Bullseye.prefab, GoldCounter.prefab and BodySlingEnemy.prefab with wandering off; a fixed time per frame through `Time.captureDeltaTime`; objects built far from the origin):

- a payout of 20 in 5 pieces is split 16 + 1 + 1 + 1 + 1, the pieces start 0.286 - 0.714 from the point at 72° steps, moving outward at 0.893 - 2.857 u/s, and settle (exp(-7 t)); 2 in 5 pieces gives 2 pieces; pieces spawned against a wall end outside it;
- a piece is not collected with the player 2.4 away, and is collected at 2.3 into the wallet; the gold counter shows "Gold: 12" and is hidden without a wallet;
- the hole removes a walking, a flying and a corpse enemy (no score) and tallies them; it pays 20 in 5 drops exactly when the 5th falls in, then lets enemies pass and never pays again; the spawner refills the removed enemies; the player is unaffected;
- the bullseye is a 0.25 x 0.15 box and `size` resizes its collider and `Visual` together (root scale stays 1); a flying enemy bounces off the face of the upright bullseye and pays 5 in 3 drops; it is off (another flying hit pays nothing) until the 3 s cooldown ends; a walking enemy pushed against it doesn't pay; the player's flight ends on it without paying.

`BodySlingGlueTests.cs` (GluePuddle.prefab and BodySlingEnemy.prefab with wandering off; one physics step per frame; objects built far from the origin):

- the prefab's root holds the tunables (defaults 3, 5 s, 25, radius 1) and the visual matches the radius;
- a walking enemy touching the puddle becomes sticky with capacity n and keeps wandering; the puddle hides, ignores a flyer during the cooldown, then returns and catches a fast flyer (which keeps flying);
- a group of 2 touching it gets capacity n + 2;
- sticking on contact up to the capacity; with no points left a walker doesn't stick and is pushed out, the group hardly moves; a sticky enemy with 1 point sticks to a full group (beyond the capacity), and a merge keeps the larger capacity;
- a group hit by a launched enemy flies as one rigid body (offsets kept), takes the impact, bounces off a wall with 0.65 of the speed into it, then rests, inert, drifting on damped;
- a member killed in flight stays in the group until it stops, then is removed and the survivor goes on alone;
- a flyer sticking to a still sticky enemy deals no damage, raises one Bounced, and the pair goes on at half its speed (momentum within 5 %; measured 10.68 for 21.52), flying on, slowed only by the damping;
- momentum: an enemy striking a group of 2 head-on conserves it within 5 % with restitution 0.45 (measured 9.55 / 9.71, 0.442); a group of 2 striking an enemy conserves it, knocks it to (1 + 0.45) x 2/3 of the group's speed (measured 12.76 for 13.36) and keeps going forward;
- sliding (damping 0.5 for single enemies and groups alike): groups of 2 and 3 given 10 u/s slide exactly as far and as long as one enemy launched at 10 u/s (16.32 u in 3.40 s each, (v0 - v) / 0.5), then rest without walking and drift on, damped; a group of 2 struck by a flyer moves off at (1 + 0.45)/3 of its speed and slides damped (measured 7.94 from 5.82); a pair stuck in flight slides on the same way (9.76 from 6.72 in 2.60 s); a group of 3 sliding into a wall bounces with 0.65 (measured 0.65) and slides on;
- pushes: a standing (staggered) enemy and groups of 2 and 3 pushed by a walker keep gliding when the walker goes, damped (measured from 1.56 / 1.54 / 1.53 u/s: 1.96 / 1.94 / 1.92 u in 2 s); a group given 1.5 u/s glides damped without flying;
- tint: glue colour while sticky, fainter with no points left, own colour after a burst, dead colour for a corpse;
- a body hit bursts a group of 3 radially at the burst speed, clears the stickiness and damages (and scores) only the member hit; a body hit on a sticky enemy alone launches it normally and clears its stickiness;
- a slow wall pushes an inert group out as one body, and lets a flying group through; a flying group's member hitting a bullseye makes it pay (and bounces the group); a payoff hole swallowing one member of a group of 3 leaves a consistent group of 2;
- the player flying over the puddle never triggers it.
