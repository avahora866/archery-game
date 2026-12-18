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

## Characters (Mixamo)

The player and guards are built from simple shapes until you add a character. The supported route is a free [Mixamo](https://www.mixamo.com) character:

1. Download a character and a few animations from Mixamo, following `Archery/Assets/Hollowstring/Characters/Mixamo/README.md`. Only `Character`, `Idle`, `Walk` and `Run` are required. Crouch, jump, fall, climb, hang and bow-aim clips are optional.
2. Drop the FBX files into that folder in Unity.
3. Press Play.

An editor script imports the files as a Humanoid rig with in-place, looping clips. It also builds an Animator Controller and saves `Resources/MixamoCharacter.prefab`. Everyone uses that prefab: the player in its own colours, guards tinted red and the tower archer tinted blue. Guards hold a sword in the right hand and the archer a bow in the left, and both follow the hand bones. If you added the aim clip, the player's bow moves into the left hand and comes up when you aim. Run **Hollowstring → Rebuild Mixamo Character** to rebuild by hand, and after pulling changes to the editor script, so the Animator Controller picks them up. The Mixamo files stay out of Git (see `.gitignore`).

**Other characters:** drag any humanoid prefab onto **Character Prefab** (and optionally **Enemy Character Prefab**) on the `Prototype Bootstrap` object. If you imported Unity's Starter Assets, its `PlayerArmature` robot is still picked up automatically in the editor when there's no Mixamo character.

## Controls

| Action | Keyboard and mouse | Gamepad (Xbox / PlayStation) |
| --- | --- | --- |
| Move / sprint | WASD / hold Shift | Left stick / click left stick (stays on until you let go of the stick) |
| Look | Mouse | Right stick |
| Crouch (toggle) | Ctrl or C | B / Circle |
| Jump / climb / mantle | Space (jump at a **brown** surface to climb it) | A / Cross |
| Aim and draw | Hold right mouse | Hold LT / L2 |
| Release arrow | Let go of right mouse (or left mouse while aiming) | Let go of LT / L2 (or RT / R2 while aiming) |
| Arrows to nock (1 / 2 / 3) | Mouse wheel while aiming | D-pad up / down |
| Cycle arrow type | Q / E | LB / RB, or D-pad left / right |
| While climbing | WASD moves, Space jumps off, Ctrl lets go | Left stick moves, A jumps off, B lets go |
| Hanging on a ledge | A / D shimmy, W or Space pulls up, S drops | Stick left / right shimmy, up or A pulls up, down drops |
| Restart | R | Back / View / Share |
| Help | F1 | Start / Menu / Options |
| Climbing stamina / debug overlay | F2 / F3 | (keyboard only) |
| Free the mouse | Esc (click to resume) | |

Both work at once, and the on-screen prompts switch to whichever you used last. Stick look speed, response curve and Y inversion are on the camera (`ThirdPersonCamera`: `stickYawSpeed`, `stickPitchSpeed`, `stickResponse`, `invertStickY`).

Walk over a stuck standard arrow to pick it back up.

## The level

- **Target range** (where you spawn): dummies at 10, 20, 30 and 40 m, plus one moving target at about 40 m. The HUD shows the distance to whatever is under the crosshair. Headshots do double damage. A "killed" dummy falls over and stands back up.
- **Cliff** (brown rock to the east of the range): climb it to scout. From the top you can see the whole compound.
- **Compound:** stone walls with a gate on the south side and a low breach in the west wall that you can mantle. There are two climbable towers. An archer stands on the north-west tower.
- **Keep:** the relic (the objective) is on the roof. To get up, climb the vines on the north face or mantle the crate steps on the east side.
- **Guards:** three patrol (one in the courtyard, one outside the south wall, one around the keep), plus the tower archer.
- **Tall grass:** crouch in it to become very hard to see.
- **Ladders and ropes:** walk into one (or jump into a rope) to grab it; push forward to climb and you step off at the top. There's a practice scaffold with both a few metres east of where you spawn, a ladder up the keep's south wall, and a rope up the north-west tower. Crouch lets go; jump leaps off.

Colour key: brown = climbable, green = vines (also climbable), grey = stone. You can't climb stone, but you can still grab its ledges and pull yourself up.

**Done when:** a five-minute run from the cliff to the relic is fun if you sneak, and still possible if you go in loud. The HUD tells you at the end whether you were spotted.

## Game feel

Shooting and sneaking give feedback you can hear and see:

- **Bow:** the string creaks as you draw, timed to the draw length, and snaps on release.
- **Arrows:** a faint trail shows each arrow's arc. Impacts sound and look different on wood, stone, flesh and ground, with a small burst of chips or dust.
- **Hits:** a hit marker flashes on the crosshair, white for a body hit and red for a headshot or kill. Target dummies rock back when hit.
- **Headshots and kills:** time nearly freezes for 60 ms, the camera kicks, and headshots ring. Ordinary hits don't do this, so it stays special.
- **Stealth:** a low tone swells as any enemy's detection meter fills, and a sting plays when an enemy spots you (at most once every 4 s).
- **Aiming at open sky:** when the crosshair hits nothing, arrows aim at a point 40 m along it (`BowController.aimFallbackDistance`), so holding over a target behaves predictably.

### Replacing the placeholder sounds

Every sound is a placeholder made in code (`Core/SoundSynth.cs`). To replace one, put an audio file with the same name in `Archery/Assets/Hollowstring/Resources/Audio/`, for example `bow_draw.wav`. The game uses your file and keeps the placeholder for anything missing. The names are:

`bow_draw`, `bow_release`, `arrow_whoosh`, `impact_wood`, `impact_stone`, `impact_flesh`, `impact_ground`, `headshot`, `detect_tension` (loops), `spotted_sting`.

## How the code maps to the design doc

All scripts are in `Archery/Assets/Hollowstring/Scripts/`:

| Design doc | Script | Notes |
| --- | --- | --- |
| `PlayerMovement` | `Player/PlayerMovement.cs` | CharacterController with walk, sprint, crouch toggle, jump, fall damage and footstep noise. Its state enum is Grounded, Crouching, Airborne, Climbing, Hanging, Vaulting, Ladder and Rope. |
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
| Input | `Player/PlayerInputHandler.cs` | Input System actions built in code for keyboard and mouse and for a gamepad. Mouse look, aim and fire wait for the cursor to be locked; the gamepad doesn't. |
| HUD | `UI/HUD.cs` | Crosshair (its gap shows the current spread), draw charge, arrows, health, stamina, a visibility meter, a compass, enemy awareness icons and floating damage numbers. |
| Audio | `Core/GameAudio.cs`, `Core/SoundSynth.cs` | Plays sounds by name from a small pool of AudioSources. A file in `Resources/Audio/` wins; otherwise a placeholder is made in code. |
| Game feel | `Combat/ImpactFx.cs`, `Game/FeelDirector.cs`, `Game/StealthAudio.cs` | Impact sounds and bursts by surface, hit-stop and camera shake on headshots and kills, and the stealth tension tone and spotted sting. |
| Level | `Level/PrototypeLevelBuilder.cs` | Builds the greybox from boxes and bakes the NavMesh at runtime. |
| Game loop | `Game/GameManager.cs`, `Game/PrototypeBootstrap.cs` | Tracks the objective, detection and kills, and restarts the run on death or when you press R. |

Most tuning numbers are public fields, so you can change them in the Inspector during Play mode.

### Deviations from the recommended setup, and why

- **No Cinemachine or Starter Assets yet.** Starter Assets has to be imported through the Asset Store, so a small custom camera rig and controller stand in for them, built to the same plan. Either can be swapped in later.
- **No Animation Rigging yet.** Characters come from Mixamo (see above). The bow arm follows the camera pitch while you aim, as a stand-in for upper-body IK.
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

### Known limitations

- **Strafing while aiming slides.** The locomotion blend is by speed only, so walking sideways or backwards while aiming plays the forward walk. It needs Mixamo strafe clips and a 2D blend tree.
- **No vault, pull-up or bow-draw animations.** Vaults keep the running pose, pull-ups use the hang or climb clip, and the guards' sword swing is procedural.
- **Starter Assets robot:** its controller has no crouch, climb or aim states, so those show as idle.
- **Gamepad has no aim assist** and no rebinding screen; bindings are in `PlayerInputHandler.Awake`.
- [ ] Stretch goal: dagger takedowns.
