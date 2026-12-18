# Game-feel pass: bow and stealth feedback

Date: 2026-12-18. Approved in conversation.

## Why

The design doc's first pillar is "the bow feels great": shooting a target has to be fun on its own. Every prototype feature is built, but the game gives almost no feedback. It has no sound at all, no particles, trails or camera shake, and a hit shows only a floating number. Misses are hard to read. This pass adds the feedback that makes shooting and sneaking feel good. It changes no rules of play.

## Goals

- Shooting: draw creak that follows the charge, release thump, arrow whoosh, a faint arrow trail, and impacts that sound and look different on wood, stone, flesh and ground.
- Hits: a crosshair hit marker (red X for a headshot or kill), a short hit-stop on headshots, a small camera kick, and target dummies that wobble when hit.
- Aiming: aiming at empty sky (above a target, to allow for drop) behaves predictably.
- Stealth: a tension tone that rises as an enemy's detection meter fills, and a sting when an enemy spots you.
- Every sound is a placeholder made in code, and a file in `Resources/Audio/` with the same name replaces it with no code change. The file names are listed in the Hollowstring to-do list doc.

## Non-goals

Footstep sounds, music, enemy voice lines, final art, new mechanics, and any change to damage, detection or movement numbers.

## Anti-goals

- Feedback that hides the shot: trails, dust or shake strong enough to make long-range aiming harder.
- Hit-stop or shake on every hit; it is saved for headshots and kills so it stays special.
- Anything that needs scene or prefab setup. The prototype is built in code, and this pass keeps it that way.

## Approaches

1. **Code-only placeholders with file overrides (picked).** Sounds are made in code at startup, so the pass works today. Effects use Unity's particle system and trail renderer, set up in code. Real files dropped in later replace the placeholders by name.
2. **Ship with downloaded audio now.** Better sound straight away, but it needs licence checks and binary files in Git before anything can be tested. Ruled out for now; it becomes the to-do list's job.
3. **Silent visual-only pass.** Simplest, but leaves out sound, the biggest missing piece. Ruled out.

## Design

- `GameAudio` (Core): a static audio service. Makes each placeholder clip once, caches it, and prefers `Resources/Audio/<name>` if present. Plays 3D one-shots at a position from a small pool of AudioSources, and 2D sounds for interface cues.
- `ImpactFx` (Combat): works out the surface an arrow hit (something with Health that isn't a dummy = flesh, a dummy or the Climbable layer = wood, the ground = ground, else stone), plays the matching sound, and spawns a short dust or chip burst in a matching colour.
- `Arrow`: adds a faint, short trail while flying, calls `ImpactFx` on every hit, and raises a "player hit" event (headshot and kill flags) that the HUD and the hit-stop listen to.
- `BowController`: plays the draw creak when the draw starts, timed to the draw length and stopped if the draw is cancelled, and the release and whoosh sounds when firing. Aim fix: when the crosshair ray hits nothing, the aim point falls back to a set distance (40 m) instead of 500 m.
- `ThirdPersonCamera`: a short, decaying shake on top of the existing recoil.
- `FeelDirector` (Game): runs hit-stop (time almost frozen for about 60 ms of real time) and triggers shake on headshots and kills.
- `HUD`: draws the hit marker for 0.25 s after a hit.
- `TargetDummy`: a quick wobble of the dummy on each hit.
- `StealthAudio` (Game): a looping tension tone whose volume and pitch follow the highest detection meter among enemies that haven't spotted you, and a sting (with a cooldown) when any enemy becomes Alerted.

## Calls left to the builder

Exact synthesis of each placeholder sound, particle counts and colours, trail width, and volume levels, tuned by playing.

## How it is checked

The project has no test assembly, and adding one means moving all the game code into its own assembly. That is out of scope. Instead, each piece is checked in the running editor through scripted play: clips exist and aren't silent, the draw sound starts and stops, impacts pick the right surface, hit events fire with the right flags, and the aim fallback sends shots where expected. A person still has to judge whether it feels right; that is on the to-do list.
