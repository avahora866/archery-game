# Game-feel Pass Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add sound, impact effects, hit feedback, a predictable sky-aim fallback and stealth audio cues to the Hollowstring prototype without changing any gameplay numbers.

**Architecture:** A static `GameAudio` service makes placeholder clips in code and prefers `Resources/Audio/<name>` files. Arrows report hits through a static event that the HUD, a `FeelDirector` (hit-stop and shake) and `ImpactFx` (surface sound and dust) use. `StealthAudio` reads `EnemyBrain.All` each frame.

**Tech Stack:** Unity 6000.3.1f1, URP 17.3, C#, built-in AudioSource/ParticleSystem/TrailRenderer. Everything is set up in code (no scenes or prefabs edited).

**Spec:** `docs/superpowers/specs/2026-12-18-game-feel-pass-design.md`

## Global Constraints

- Change no damage, detection, movement or draw-time numbers.
- No scene, prefab or asset setup: everything is created in code at runtime.
- Sound names are fixed (they are listed in the user's to-do doc): `bow_draw`, `bow_release`, `arrow_whoosh`, `impact_wood`, `impact_stone`, `impact_flesh`, `impact_ground`, `headshot`, `detect_tension`, `spotted_sting`.
- A file at `Resources/Audio/<name>` (any Unity audio type) replaces the placeholder with that name.
- Hit-stop and shake only on headshots and kills, never on every hit.
- Sky-aim fallback distance: 40 m.
- New code lives under `Archery/Assets/Hollowstring/Scripts/`, namespace `Hollowstring`.

## Review Focus

- Restarting (R) or dying during a hit-stop must leave `Time.timeScale` at 1.
- Poison damage-over-time ticks and kills must not show hit markers or trigger hit-stop (only the arrow impact does).
- Enemy archer arrows hitting the player or the world play impact sounds, but must not show the player's hit marker.
- A 3-arrow multishot hitting at once must play all impacts without errors (AudioSource pool exhausted reuses the oldest).
- Drawing with no ammo of the current type must not play the draw creak.

## How tests run

The project has no test assembly. Each test is a C# `CommandScript` run in the open editor through the Unity MCP `Unity_RunCommand` tool (Play mode where stated), logging `PASS`/`FAIL` lines. Each task's test lives in `docs/superpowers/plans/game-feel-checks/taskN.cs` so it can be re-run. A compile error shows in `Unity_GetConsoleLogs`.

---

### Task 1: GameAudio service and placeholder sounds

**Files:**
- Create: `Archery/Assets/Hollowstring/Scripts/Core/GameAudio.cs`
- Create: `Archery/Assets/Hollowstring/Scripts/Core/SoundSynth.cs`
- Test: `docs/superpowers/plans/game-feel-checks/task1.cs`

**Interfaces:**
- Produces:
  - `static AudioClip GameAudio.Get(string name)` — cached; `Resources.Load<AudioClip>("Audio/" + name)` first, else `SoundSynth.Make(name)`; null for unknown names.
  - `static AudioSource GameAudio.PlayAt(string name, Vector3 position, float volume = 1f, float pitchJitter = 0.06f)` — 3D one-shot from a pool of 16 sources under a `DontDestroyOnLoad`-free "Game Audio" object; reuses the oldest when all are busy.
  - `static AudioSource GameAudio.Play2D(string name, float volume = 1f)`
  - `static string[] GameAudio.Names` — the ten names from Global Constraints.
  - `static AudioClip SoundSynth.Make(string name)` — 44.1 kHz mono clips built from sample arrays.

- [ ] **Step 1: Write the failing check** — for each name in `GameAudio.Names`: clip not null, `length` between 0.1 and 4.5 s, RMS of samples > 0.01, peak ≤ 1. `GameAudio.Get("nope")` is null. In Play mode, 20 calls to `PlayAt("impact_stone", Vector3.zero)` in one frame log no errors and leave 16 pooled sources.
- [ ] **Step 2: Run it** — expected: compile error, `GameAudio` doesn't exist.
- [ ] **Step 3: Implement both files.** Placeholder recipes (the builder tunes them by ear): draw = band-passed noise creak with a rising 2–6 Hz grain over 0.8 s; release = decaying 110 Hz pluck with harmonics plus a noise thump, 0.35 s; whoosh = swept band-passed noise, 0.35 s; wood = 180→90 Hz pitch-dropping sine plus a click, 0.25 s; stone = high-passed noise burst plus a 2.2 kHz ring, 0.2 s; flesh = 90 Hz thud plus muffled noise, 0.2 s; ground = low-passed noise thud, 0.2 s; headshot = 880 + 1320 Hz bell with decay over a thud, 0.5 s; detect_tension = 55 + 82.5 Hz drone, exactly 2 s with whole cycles so it loops cleanly; spotted_sting = rising detuned saw chord, 0.9 s. Normalise each to a 0.8 peak. Reset statics with `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` like `MaterialLibrary`.
- [ ] **Step 4: Run the check** — expected: all `PASS`.
- [ ] **Step 5: Commit** — `Add GameAudio service with placeholder sounds made in code`.

### Task 2: Arrow impacts, trail and player-hit event

**Files:**
- Create: `Archery/Assets/Hollowstring/Scripts/Combat/ImpactFx.cs`
- Modify: `Archery/Assets/Hollowstring/Scripts/Combat/Arrow.cs`
- Test: `docs/superpowers/plans/game-feel-checks/task2.cs`

**Interfaces:**
- Consumes: `GameAudio.PlayAt`.
- Produces:
  - `enum SurfaceKind { Wood, Stone, Flesh, Ground }`
  - `static SurfaceKind ImpactFx.Classify(Collider c)` — owner `Health` with no `TargetDummy` → Flesh; `TargetDummy` or `GameLayers.Climbable` layer → Wood; collider named "Ground" or its parent "Ground" → Ground; else Stone.
  - `static void ImpactFx.Play(RaycastHit hit, Vector3 direction)` — sound (`impact_*`; `headshot` is not played here) plus a 0.3 s particle burst coloured by surface (wood brown, stone grey, flesh dark red, ground earth).
  - `static event Action<PlayerHitInfo> Arrow.PlayerHit` and `struct PlayerHitInfo { Vector3 point; bool headshot; bool killed; }` — raised in `ApplyDamage` only when the owner is the player and damage was applied.
- Arrow trail: `TrailRenderer` added in `Spawn`, time 0.25 s, width 0.025 → 0, white at 35% alpha fading to 0, disabled (`emitting = false`) on stick.

- [ ] **Step 1: Write the failing check** — in Play mode: `Classify` on Dummy 20m's Body collider = Wood, on the Level "Ground" = Ground, on a "Wall North" collider = Stone, on a guard's body hitbox = Flesh. Subscribe to `Arrow.PlayerHit`, spawn a player-owned arrow (`Arrow.Spawn` with owner = Player) aimed straight at Dummy 10m's body from 2 m away; after 0.5 s exactly one event with `headshot == false`. Spawn one owned by the tower archer at the same dummy: no event. A spawned arrow has an emitting `TrailRenderer`; once stuck it has `emitting == false`.
- [ ] **Step 2: Run it** — expected: compile error.
- [ ] **Step 3: Implement** `ImpactFx` and the `Arrow` changes. Call `ImpactFx.Play` at the top of `OnHit`. The particle material uses `Universal Render Pipeline/Particles/Unlit`, falling back to `Sprites/Default`; cache it.
- [ ] **Step 4: Run the check** — expected: all `PASS`, no console errors.
- [ ] **Step 5: Commit** — `Add arrow impact sounds and dust, trails, and a player-hit event`.

### Task 3: Bow sounds and sky-aim fallback

**Files:**
- Modify: `Archery/Assets/Hollowstring/Scripts/Player/BowController.cs`
- Test: `docs/superpowers/plans/game-feel-checks/task3.cs`

**Interfaces:**
- Consumes: `GameAudio.Get`, `GameAudio.PlayAt`.
- Produces: `public float aimFallbackDistance = 40f;` on `BowController`; `public bool DrawSoundPlaying` (read-only property) for checks.

- [ ] **Step 1: Write the failing check** — Play mode with the virtual gamepad (`InputSystem.AddDevice<Gamepad>`): hold left trigger; within 0.5 s after the nock (0.35 s) `DrawSoundPlaying` is true; release the trigger before full draw, next frame it is false. Set the current type's ammo to 0 (reflection on the `ammo` dictionary) and hold: `DrawSoundPlaying` stays false. Point the camera at the sky (pitch −30°) while aiming: `AimDistance` is within 0.5 of 40 plus the camera-to-player skip, i.e. `AimHitSomething == false` and `AimDistance < 45`.
- [ ] **Step 2: Run it** — expected: compile error (`aimFallbackDistance` missing).
- [ ] **Step 3: Implement.** A dedicated 3D `AudioSource` on the bow plays `bow_draw` when `IsDrawing` turns true, `pitch = clip.length / setting.drawTime` clamped 0.6–1.6; stop it in `ResetDraw` and on fire. On fire: `bow_release` and `arrow_whoosh` at the muzzle. Pass `aimFallbackDistance` instead of `500f` to `GetAimPoint`.
- [ ] **Step 4: Run the check** — expected: all `PASS`.
- [ ] **Step 5: Commit** — `Add bow draw and release sounds; aim at 40 m when the crosshair hits nothing`.

### Task 4: Hit marker, hit-stop, camera shake and dummy wobble

**Files:**
- Create: `Archery/Assets/Hollowstring/Scripts/Game/FeelDirector.cs`
- Modify: `Archery/Assets/Hollowstring/Scripts/Player/ThirdPersonCamera.cs`, `Archery/Assets/Hollowstring/Scripts/UI/HUD.cs`, `Archery/Assets/Hollowstring/Scripts/Level/TargetDummy.cs`, `Archery/Assets/Hollowstring/Scripts/Game/PrototypeBootstrap.cs`, `Archery/Assets/Hollowstring/Scripts/Game/GameManager.cs`
- Test: `docs/superpowers/plans/game-feel-checks/task4.cs`

**Interfaces:**
- Consumes: `Arrow.PlayerHit`, `PlayerHitInfo`, `GameAudio.Play2D`.
- Produces:
  - `public void ThirdPersonCamera.AddShake(float amount)` — rotational shake in degrees, decaying over about 0.25 s.
  - `FeelDirector : MonoBehaviour` added to the "Game" object in `PrototypeBootstrap`; `public void Init(ThirdPersonCamera cam)`; `public static bool InHitStop`. On a headshot or kill: `Time.timeScale = 0.05` for 0.06 s of real time, `AddShake(0.6f)`, and `headshot` sound (2D) for headshots. Restores `timeScale` to 1 in `OnDisable` and before any restart.
  - HUD: diagonal X marker for 0.25 s of real time after `PlayerHit`; white for body hits, red for headshot or kill.
  - `TargetDummy`: on `Damaged` (not damage-over-time), a 0.35 s decaying wobble of `visualRoot` around its X axis, skipped while it is falling.

- [ ] **Step 1: Write the failing check** — Play mode: invoke the hit path by raising a fake hit through a player arrow fired point-blank at Dummy 10m's head. Within the next frames `Time.timeScale < 1`, and 0.3 s of real time later it is exactly 1. Start a hit-stop, then call `GameManager.Instance.Restart()` (what R calls) and confirm `Time.timeScale == 1` after the reload. Apply a poison tick (`DamageInfo { isDamageOverTime = true }`) to Dummy 20m: no `PlayerHit` and no hit-stop. A body hit on Dummy 30m: its `visualRoot` local rotation differs from rest 0.1 s later and returns within 1° of rest after 0.6 s.
- [ ] **Step 2: Run it** — expected: compile error.
- [ ] **Step 3: Implement** the five changes above.
- [ ] **Step 4: Run the check** — expected: all `PASS`; screenshot the HUD hit marker once to confirm it draws.
- [ ] **Step 5: Commit** — `Add hit marker, headshot hit-stop, camera shake and dummy wobble`.

### Task 5: Stealth tension and spotted sting

**Files:**
- Create: `Archery/Assets/Hollowstring/Scripts/Game/StealthAudio.cs`
- Modify: `Archery/Assets/Hollowstring/Scripts/Game/PrototypeBootstrap.cs`
- Test: `docs/superpowers/plans/game-feel-checks/task5.cs`

**Interfaces:**
- Consumes: `EnemyBrain.All`, `EnemyBrain.Meter`, `EnemyBrain.State`, `EnemyBrain.IsDead`, `GameAudio.Get`, `GameAudio.Play2D`.
- Produces: `StealthAudio : MonoBehaviour` on the "Game" object; `public float TensionLevel` (0–1, the highest meter among living, non-Alerted enemies, smoothed); `public int StingCount` for checks. A looping 2D source plays `detect_tension` with `volume = 0.5 * TensionLevel` and `pitch = 0.9 + 0.3 * TensionLevel`; silent below 0.05. When any living enemy changes to `Alerted`, play `spotted_sting` once, at most every 4 s.

- [ ] **Step 1: Write the failing check** — Play mode: set the Courtyard guard's perception `Meter` to 0.6 each frame for 1 s: `TensionLevel` > 0.4 and the tension source's volume > 0.2. Set it back to 0 for 2 s: volume < 0.02. Force one guard to Alerted (raise its meter to 1): `StingCount` goes from 0 to 1; force a second guard to Alerted within 4 s: still 1.
- [ ] **Step 2: Run it** — expected: compile error.
- [ ] **Step 3: Implement** `StealthAudio` and add it in `PrototypeBootstrap`.
- [ ] **Step 4: Run the check** — expected: all `PASS`.
- [ ] **Step 5: Commit** — `Add stealth tension tone and spotted sting`.

### Task 6: README and to-do doc

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Update the README** — a "Game feel" paragraph listing the new feedback, the `Resources/Audio/` override rule with the ten names, the 40 m sky-aim fallback, and the hit-stop only on headshots and kills.
- [ ] **Step 2: Update the Hollowstring to-do list doc** — tick nothing; add any tuning questions that came up during the checks to "Things to playtest and tune by feel".
- [ ] **Step 3: Commit** — `README: document the game-feel pass`.
