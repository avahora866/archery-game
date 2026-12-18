# Mixamo character: drop the files here

Put your Mixamo downloads in this folder. Unity sets them up automatically: Humanoid rig, clips set to loop and stay in place, an Animator Controller, and `Resources/MixamoCharacter.prefab`. The prototype then uses that prefab for the player and the guards. To run the setup again by hand, use **Hollowstring → Rebuild Mixamo Character**.

## 1. The character

1. Go to [mixamo.com](https://www.mixamo.com) and sign in with a free Adobe account.
2. On the **Characters** tab, pick any character.
3. Click **Download**. Set **Format: FBX for Unity (.fbx)** and **Pose: T-pose**.
4. Save it here as **`Character.fbx`**.

## 2. The animations

For each animation:
1. On the **Animations** tab, search for it.
2. Tick **In Place** if the option is shown.
3. Click **Download**. Set **Format: FBX for Unity (.fbx)** and **Skin: Without Skin**.
4. Rename the file to the name in the left column.

| Save as | Mixamo search (suggestion) | Needed? |
| --- | --- | --- |
| `Idle.fbx` | Idle (or "Breathing Idle") | **Required** |
| `Walk.fbx` | Walking | **Required** |
| `Run.fbx` | Running | **Required** |
| `CrouchIdle.fbx` | Crouching Idle | Optional |
| `CrouchWalk.fbx` | Crouched Walking (or Sneak Walk) | Optional |
| `Jump.fbx` | Jumping | Optional |
| `Fall.fbx` | Falling Idle | Optional |
| `Climb.fbx` | Climbing (Climbing Up Wall) | Optional |
| `Hang.fbx` | Hanging Idle | Optional |
| `Aim.fbx` | Standing Aim Overdraw (from the bow and arrow set) | Optional |
| `Vault.fbx` | Jump Over (or Vault) | Optional; without it a vault plays the jump's leap |
| `Ladder.fbx` | Climbing Ladder | Optional; falls back to `Climb` |
| `Rope.fbx` | Climbing A Rope | Optional; falls back to `Ladder`, then `Climb` |

### Using a pack (for example the longbow pack)

Packs download as a zip with all the settings above, plus **Pose: T-pose**. Unzip it somewhere else first, then copy only the clips you want into this folder. These Mixamo names work as they are, with no renaming:

| Mixamo file | Used as |
| --- | --- |
| `standing aim overdraw.fbx` (longbow pack) | `Aim` |
| `standing draw arrow.fbx` (longbow pack) | `Draw`: pulling the string back as the bow charges (only the pull is used, not the reach for an arrow) |
| `standing aim recoil.fbx` (longbow pack) | `Recoil`: the string hand following through after each shot |
| `standing idle 01.fbx` (longbow pack) | `Idle`, preferred over a plain `Idle.fbx` |
| `Crouching.fbx` | `CrouchIdle` |
| `standing walk forward.fbx` (longbow pack) | `Walk`, preferred over a plain `Walking.fbx` |
| `standing run forward.fbx` (longbow pack) | `Run`, preferred over a plain `Running.fbx` |
| `standing aim walk forward/back/left/right.fbx` (longbow pack) | Strafing while aiming (needs forward, left and right; back is optional) |
| `standing dive forward.fbx` (longbow pack) | `Roll`, the dodge roll |
| `fall a loop.fbx` (longbow pack) | `Fall` |
| `fall a land to standing idle 01.fbx` (longbow pack) | `Land`, after a jump or fall of over 0.6 s while standing still |
| `jump.fbx` (female locomotion pack) | `Jump`; only the leap is used (its takeoff crouch and stand-up are trimmed off) |
| `Climbing.fbx` | `Climb` |
| `Climbing Ladder.fbx` | `Ladder` |
| `Climbing A Rope.fbx` | `Rope` |
| `Vault Over Box.fbx` | `Vault`; only the hop is used (the run-up and the standing about after landing are trimmed off) |
| `Sprint To Wall Climb.fbx` | `ClimbUp`: climbing onto boxes and ledges, and off the top of ladders and ropes; the sprint at the start is trimmed off. Falls back to the wall-climb clip |

Anything else, rename to the names in the table. The walk and run blend points follow each clip's own pace, so the feet match the ground whichever clips you use. Clips without "In Place" are fine: the import keeps them in place. Don't drop the whole pack into this folder, because files with other names are ignored and only add clutter.

If an aim clip is present, the bow moves into the character's left hand and comes up when you aim, and the upper body turns so the bow arm points at the crosshair, looking up or down too. Names aren't case-sensitive, and spaces and underscores are ignored, so `crouch_walk.fbx` also works. The Console lists which clips were found and which are missing.

## Git

The files in this folder and the generated prefab are ignored by Git (see `.gitignore`). Mixamo's terms don't allow redistributing its characters and animations as raw files, so they stay on your machine. If your repository is private and you want to commit them, remove those lines from `.gitignore`.
