# Hollowstring (working title): prototype

A third-person stealth archery prototype in Unity 6 (URP). It tests the three things the design doc's prototype scope sets out to prove:

1. **Shooting feels good:** you draw and charge the bow, arrows fly as physics objects and stick where they land, and you can nock 1, 2 or 3 arrows at once.
2. **Sneaking past an enemy works:** enemies have vision cones, a detection meter and Unaware → Suspicious → Searching → Alerted states, and they react to noise.
3. **Climbing is smooth:** you can climb marked surfaces, grab ledges, shimmy round corners, pull up, and vault or mantle low obstacles.

## Running it

1. Open the `Archery/` folder with **Unity 6000.3.1f1** (or a later Unity 6 version).
2. Open `Assets/Scenes/Prototype.unity`.
3. Press **Play**.

You don't need to bake or set anything up first. The `Prototype Bootstrap` object in the scene builds the greybox level, bakes the NavMesh, and spawns the player, camera, enemies and HUD at runtime. All of it is defined in code, so the whole prototype is version controlled.

## Using the Unity robot character (Starter Assets)

The player and guards are built from simple shapes until you import Unity's free **Starter Assets – Third Person** package. After that, the game picks up its robot automatically and uses it for everyone: the player in its normal colours, guards tinted red and the tower archer tinted blue. The player's robot animates idle, walk, run, jump and fall, and the guards walk and run from their NavMesh movement. Guards carry a sword in the right hand and the archer a bow in the left. The weapons follow the robot's hand bones, and guards raise the sword and chop when they attack. The package isn't committed to this repo, because the Asset Store licence doesn't allow redistributing it.

1. Add **Starter Assets – Third Person** to your Unity account from the Asset Store (it's free). In Unity 6 it may be listed as *Starter Assets: Character Controllers | URP*.
2. In Unity, open **Window → Package Manager → My Assets**, find the package, then **Download** and **Import**. If Unity asks to install dependencies (Input System, Cinemachine), say yes.
3. Press Play. The bootstrap finds the `PlayerArmature` prefab, strips its own controller and camera scripts, and drives its Animator from this prototype's movement.

To use a different character, such as a Mixamo prefab, drag it onto **Character Prefab** on the `Prototype Bootstrap` object in the scene. Use **Enemy Character Prefab** to give the guards a different model from the player. You'll need that assignment for standalone builds as well, because the automatic search only works in the editor. The animator driver also sets `Crouch`, `Aiming`, `Climbing` and `Hanging` parameters if your Animator Controller has them, so Mixamo clips can be added later without code changes. Starter Assets has no crouch, climb or bow animations, so the robot uses its idle pose for those for now.

## Controls

| Action | Keys |
| --- | --- |
| Move / sprint | WASD / Shift |
| Crouch (toggle) | Ctrl or C |
| Jump / climb / mantle | Space (jump at a **brown** surface to climb it) |
| Aim and draw | Hold right mouse |
| Release arrow | Left mouse while aiming |
| Arrows to nock (1 / 2 / 3) | Mouse wheel while aiming |
| Cycle arrow type | Q / E |
| While climbing | WASD moves, Space jumps off, Ctrl lets go |
| Hanging on a ledge | A / D shimmy, W or Space pulls up, S drops |
| Restart | R |
| Help / climbing stamina / debug overlay | F1 / F2 / F3 |
| Free the mouse | Esc (click to resume) |

Walk over a stuck standard arrow to pick it back up.

## The level

- **Target range** (where you spawn): dummies at 10, 20, 30 and 40 m, plus one moving target at about 40 m. The HUD shows the distance to whatever is under the crosshair. Headshots do double damage. A "killed" dummy falls over and stands back up.
- **Cliff** (brown rock to the east of the range): climb it to scout. From the top you can see the whole compound.
- **Compound:** stone walls with a gate on the south side and a low breach in the west wall that you can mantle. There are two climbable towers. An archer stands on the north-west tower.
- **Keep:** the relic (the objective) is on the roof. To get up, climb the vines on the north face or mantle the crate steps on the east side.
- **Guards:** three patrol (one in the courtyard, one outside the south wall, one around the keep), plus the tower archer.
- **Tall grass:** crouch in it to become very hard to see.

Colour key: brown = climbable, green = vines (also climbable), grey = stone. You can't climb stone, but you can still grab its ledges and pull yourself up.

**Done when:** a five-minute run from the cliff to the relic is fun if you sneak, and still possible if you go in loud. The HUD tells you at the end whether you were spotted.

## How the code maps to the design doc

All scripts are in `Archery/Assets/Hollowstring/Scripts/`:

| Design doc | Script | Notes |
| --- | --- | --- |
| `PlayerMovement` | `Player/PlayerMovement.cs` | CharacterController with walk, sprint, crouch toggle, jump, fall damage and footstep noise. Its state enum is Grounded, Crouching, Airborne, Climbing, Hanging and Vaulting. |
| `ClimbController` | `Player/ClimbController.cs` | Raycast climbing on `Climbable` surfaces, ledge grab, shimmy (round inside and outside corners), pull-up, vault and mantle. Optional climbing stamina (toggle with F2). |
| `BowController` | `Player/BowController.cs` | Draw timer, charge, 1/2/3-arrow multishot (spread 0.5°/3°/6°, draw 0.8/1.0/1.2 s, damage 100/80/70%), sway after holding at full draw, and spread penalties for moving, being airborne or being hurt. |
| `Arrow` | `Combat/Arrow.cs` | Rigidbody flight with a swept raycast each physics step (a reliable form of continuous collision detection for thin, fast objects). Arrows rotate to face their velocity, stick on impact, deal damage and apply effects, and make noise when they miss. |
| `ArrowType` (ScriptableObject) | `Combat/ArrowType.cs` | The `Standard` and `Poison` assets live in `Resources/ArrowTypes/`. To add an arrow, create a new asset there. You don't need to write code. |
| `StatusEffect` / `PoisonEffect` | `Combat/StatusEffect.cs`, `Combat/PoisonEffect.cs` | Damage over time. A poison kill is silent. |
| `Health` | `Core/Health.cs` | Shared by the player, enemies and dummies. `Hitbox` routes hits on a collider to a `Health`, with a damage multiplier and a head flag. |
| `StealthVisibility` | `Player/StealthVisibility.cs` | Gives a 0 to 1 visibility value from stance, speed, tall grass and whether the player is in the sun's shadow. `ambientLightMultiplier` is a hook for a light-level system later. |
| `EnemyPerception` | `AI/EnemyPerception.cs` | Vision cone plus a line-of-sight raycast that fills a detection meter. It fills faster up close and slower in peripheral vision or when you are above the enemy. Enemies also notice bodies. |
| `EnemyBrain` | `AI/EnemyBrain.cs` | A state machine (Unaware, Suspicious, Searching, Alerted) that drives a NavMeshAgent. Enemies hear noise, raise the alarm with a shout, make melee attacks, or shoot if they are archers. Each search leaves them more watchful. |
| Camera | `Player/ThirdPersonCamera.cs` | An orbit camera that blends to an over-the-shoulder view while you aim. Aiming always uses the camera's centre ray, so a first-person view can be added later without changing the bow code. |
| Input | `Player/PlayerInputHandler.cs` | Input System actions built in code, so they can be rebound and a controller scheme can be added later. |
| HUD | `UI/HUD.cs` | Crosshair (its gap shows the current spread), draw charge, arrows, health, stamina, a visibility meter, a compass, enemy awareness icons and floating damage numbers. |
| Level | `Level/PrototypeLevelBuilder.cs` | Builds the greybox from boxes and bakes the NavMesh at runtime. |
| Game loop | `Game/GameManager.cs`, `Game/PrototypeBootstrap.cs` | Tracks the objective, detection and kills, and restarts the run on death or when you press R. |

Most tuning numbers are public fields, so you can change them in the Inspector during Play mode.

### Deviations from the recommended setup, and why

- **No Cinemachine or Starter Assets yet.** Starter Assets has to be imported through the Asset Store, so a small custom camera rig and controller stand in for them, built to the same plan. Either can be swapped in later.
- **No Mixamo animations or Animation Rigging yet.** The player uses the Starter Assets robot once you import it (see above) and so do the guards. The bow arm follows the camera pitch while you aim, as a stand-in for upper-body IK.
- **The HUD uses IMGUI.** That keeps it to one script with no scene setup. Move it to uGUI or UI Toolkit when the art pass begins.
- **The level is built in code rather than with ProBuilder.** This keeps the prototype diffable. Once the layout settles, you can rebuild it with ProBuilder.

## Milestone status

The features below are implemented. Nobody has played them in the Unity editor yet: the scripts were compile-checked against Unity reference assemblies, but the first real test is pressing Play.

- [x] M1 Movement and camera: run, jump and crouch.
- [x] M2 Shooting: aim mode, draw and charge, arrow physics, multishot spread, dummies with `Health`, Standard and Poison `ArrowType`s.
- [x] M3 Stealth: patrols, vision cone, line of sight and detection meter, visibility from stance and speed, awareness states and icons, reactions to noise.
- [x] M4 Climbing: climbable surfaces, ledge hang, shimmy and pull-up, vault and mantle.
- [x] M5 Put it together: the compound, the HUD, restarting on death.
- [ ] Playtest and tune the numbers.
- [ ] Stretch goal: dagger takedowns.
