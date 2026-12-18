using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hollowstring.EditorTools
{
    /// <summary>
    /// Turns Mixamo downloads into a ready-to-use character. Drop the FBX files into
    /// Assets/Hollowstring/Characters/Mixamo (see the README there for names) and this:
    /// 1. imports every FBX as a Humanoid rig, with clips set to loop and stay in place;
    /// 2. builds an Animator Controller whose parameters match <see cref="CharacterAnimator"/>;
    /// 3. saves Resources/MixamoCharacter.prefab, which the prototype uses for the player and guards.
    /// It runs automatically when files in the folder change, or from Hollowstring > Rebuild Mixamo Character.
    /// </summary>
    public class MixamoCharacterSetup : AssetPostprocessor
    {
        public const string Folder = "Assets/Hollowstring/Characters/Mixamo";
        const string GeneratedFolder = Folder + "/Generated";
        const string ResourcesFolder = "Assets/Hollowstring/Resources";
        public const string PrefabPath = ResourcesFolder + "/MixamoCharacter.prefab";

        enum Slot { None, Character, Idle, Walk, Run, CrouchIdle, CrouchWalk, Jump, Fall, Land, Climb, Hang, Aim, Roll, Vault, Ladder, Rope, ClimbUp, Draw, Recoil,
                    AimWalkForward, AimWalkBack, AimWalkLeft, AimWalkRight }

        static readonly Dictionary<string, Slot> FileNames = new Dictionary<string, Slot>
        {
            { "character", Slot.Character },
            { "idle", Slot.Idle }, { "breathingidle", Slot.Idle },
            { "walk", Slot.Walk }, { "walking", Slot.Walk },
            { "run", Slot.Run }, { "running", Slot.Run },
            { "crouchidle", Slot.CrouchIdle }, { "crouchingidle", Slot.CrouchIdle }, { "crouching", Slot.CrouchIdle },
            { "crouchwalk", Slot.CrouchWalk }, { "crouchwalking", Slot.CrouchWalk }, { "crouchedwalking", Slot.CrouchWalk }, { "sneakwalk", Slot.CrouchWalk },
            { "jump", Slot.Jump }, { "jumping", Slot.Jump },
            { "fall", Slot.Fall }, { "falling", Slot.Fall }, { "fallingidle", Slot.Fall },
            { "climb", Slot.Climb }, { "climbing", Slot.Climb },
            { "hang", Slot.Hang }, { "hanging", Slot.Hang }, { "hangingidle", Slot.Hang },
            { "aim", Slot.Aim }, { "aiming", Slot.Aim }, { "bowaim", Slot.Aim },
            // Mixamo's longbow pack, under the names it downloads with.
            { "standingidle01", Slot.Idle }, { "standingidle", Slot.Idle },
            { "standingaimoverdraw", Slot.Aim },
            { "standingdrawarrow", Slot.Draw }, { "drawarrow", Slot.Draw }, { "bowdraw", Slot.Draw },
            { "standingaimrecoil", Slot.Recoil }, { "recoil", Slot.Recoil }, { "bowrecoil", Slot.Recoil },
            { "standingwalkforward", Slot.Walk }, { "standingrunforward", Slot.Run },
            { "standingaimwalkforward", Slot.AimWalkForward }, { "standingaimwalkback", Slot.AimWalkBack },
            { "standingaimwalkleft", Slot.AimWalkLeft }, { "standingaimwalkright", Slot.AimWalkRight },
            { "standingdiveforward", Slot.Roll }, { "roll", Slot.Roll }, { "diveroll", Slot.Roll },
            { "fallaloop", Slot.Fall },
            { "climbingladder", Slot.Ladder }, { "ladder", Slot.Ladder }, { "ladderclimb", Slot.Ladder },
            { "climbingarope", Slot.Rope }, { "climbingrope", Slot.Rope }, { "rope", Slot.Rope }, { "ropeclimb", Slot.Rope },
            { "vault", Slot.Vault }, { "vaultoverbox", Slot.Vault }, { "jumpover", Slot.Vault }, { "runningjump", Slot.Vault },
            { "sprinttowallclimb", Slot.ClimbUp }, { "climbup", Slot.ClimbUp }, { "climbingtotop", Slot.ClimbUp }, { "bracedhangtocrouch", Slot.ClimbUp },
            { "land", Slot.Land }, { "landing", Slot.Land },
            { "fallalandtostandingidle01", Slot.Land }, { "fallalandtostandingidle02", Slot.Land },
        };

        /// <summary>
        /// Clips that win when two files fill the same slot: the longbow pack's idle holds the bow,
        /// so it beats a plain Idle.fbx.
        /// </summary>
        static readonly HashSet<string> Preferred = new HashSet<string>
        {
            "standingidle01", "standingidle", "standingaimoverdraw", "standingwalkforward", "standingrunforward"
        };

        static string KeyOf(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            return new string(name.Where(char.IsLetterOrDigit).ToArray());
        }

        /// <summary>
        /// Clips that are a move into a pose rather than the pose itself, and how far through
        /// (0 to 1) the pose is reached. Only the part from there on is imported and looped.
        /// Mixamo's "Crouching" sinks from standing to a crouch over its first 60%, so looping
        /// the whole clip made the character stand up and crouch again every 4 seconds.
        /// </summary>
        static readonly Dictionary<string, float> HoldFrom = new Dictionary<string, float>
        {
            { "crouching", 0.65f },
        };

        /// <summary>
        /// Clips cut down to the part the game uses, as fractions of the clip: the female pack's jump
        /// spends its first third crouching to take off and ends standing back up, so only the leap
        /// itself is kept (about 0.6 s, matching the game's jump).
        /// </summary>
        static readonly Dictionary<string, (float from, float to)> TrimRange = new Dictionary<string, (float, float)>
        {
            { "jump", (0.33f, 0.72f) },
            // Mixamo's "Vault Over Box" runs up for 0.35 s and stands about for 2 s after landing: keep the hop.
            { "vaultoverbox", (0.10f, 0.425f) },
            // Mixamo's "Sprint To Wall Climb" sprints at the wall for its first 0.45 s: keep the climb up and over.
            { "sprinttowallclimb", (0.25f, 1.0f) },
            // Mixamo's "standing draw arrow" reaches over the shoulder for an arrow first: keep the pull
            // from arrow-on-the-bow to full draw, which the bow's charge scrubs through.
            { "standingdrawarrow", (0.54f, 1.0f) },
        };

        static readonly HashSet<Slot> Climbing = new HashSet<Slot> { Slot.Climb, Slot.Ladder, Slot.Rope, Slot.ClimbUp };

        static readonly HashSet<Slot> Looping = new HashSet<Slot>
        {
            Slot.Idle, Slot.Walk, Slot.Run, Slot.CrouchIdle, Slot.CrouchWalk, Slot.Fall, Slot.Climb, Slot.Hang, Slot.Aim, Slot.Ladder, Slot.Rope,
            Slot.AimWalkForward, Slot.AimWalkBack, Slot.AimWalkLeft, Slot.AimWalkRight
        };

        static Slot SlotOf(string path) => FileNames.TryGetValue(KeyOf(path), out Slot slot) ? slot : Slot.None;

        static bool IsSourceFbx(string path)
        {
            path = path.Replace('\\', '/');
            return path.StartsWith(Folder + "/") && !path.StartsWith(GeneratedFolder + "/") &&
                   path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        // ---------------------------------------------------------------- import settings

        // Unity re-imports a clip only when the clip changes or this number does. Bump it whenever
        // the import settings below change, or clips already in the folder keep the old settings
        // (as happened when root motion stopped being baked: walk, run and sneak kept walking ahead
        // of the character and snapping back every step).
        public override uint GetVersion() => 15;

        void OnPreprocessModel()
        {
            if (!IsSourceFbx(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = SlotOf(assetPath) != Slot.Character;
        }

        void OnPreprocessAnimation()
        {
            if (!IsSourceFbx(assetPath)) return;
            Slot slot = SlotOf(assetPath);
            if (slot == Slot.None || slot == Slot.Character) return;

            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            HoldFrom.TryGetValue(KeyOf(assetPath), out float holdFrom);
            foreach (var clip in clips)
            {
                if (TrimRange.TryGetValue(KeyOf(assetPath), out var trim))
                {
                    float first = clip.firstFrame, last = clip.lastFrame;
                    clip.firstFrame = Mathf.Round(Mathf.Lerp(first, last, trim.from));
                    clip.lastFrame = Mathf.Round(Mathf.Lerp(first, last, trim.to));
                }
                if (holdFrom > 0f)
                {
                    clip.firstFrame = Mathf.Round(Mathf.Lerp(clip.firstFrame, clip.lastFrame, holdFrom));
                    clip.loopPose = true;
                }
                clip.name = slot.ToString();
                clip.loopTime = Looping.Contains(slot);
                // Keep every clip in place: the CharacterController moves the character, not the animation.
                // Rotation and height are baked into the pose (no drift, keeps the vertical bob).
                // Horizontal movement is NOT baked, so it becomes root motion, which is ignored because
                // the Animator has applyRootMotion off. That keeps clips without "In Place" (such as
                // pack downloads) from walking away from the character and snapping back each loop.
                clip.lockRootRotation = true;
                // Climbing clips are lined up by the way the body faces, since some (Mixamo's
                // "Climbing Ladder") are recorded facing away from their root and would climb backwards.
                clip.keepOriginalOrientation = !Climbing.Contains(slot);
                // Climbing clips rise as they play; that height comes from the controller instead, so
                // it isn't baked in (it would climb above the hands and snap back down each loop).
                // The vault's hop over the box is left out too: the vault move itself carries her up and over.
                clip.lockRootHeightY = !Climbing.Contains(slot) && slot != Slot.Vault;
                // Ladder, rope and climb-up clips are recorded part-way up (feet on a rung, off the floor on
                // the rope, or trimmed to start on the wall); kept at that height she would hang up to a
                // metre above where she really is. They are lined up by her feet instead.
                bool byFeet = slot == Slot.Ladder || slot == Slot.Rope || slot == Slot.ClimbUp;
                clip.keepOriginalPositionY = !byFeet;
                clip.heightFromFeet = byFeet;
                clip.lockRootPositionXZ = false;
            }
            importer.clipAnimations = clips;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsSourceFbx))
            {
                // Remembered across a script reload: clips imported together with a script change
                // otherwise lose the queued build when the reload clears delayCall.
                SessionState.SetBool(BuildPendingKey, true);
                EditorApplication.delayCall -= BuildAutomatically;
                EditorApplication.delayCall += BuildAutomatically;
            }
        }

        const string BuildPendingKey = "Hollowstring.MixamoBuildPending";

        [InitializeOnLoadMethod]
        static void ResumePendingBuild()
        {
            if (SessionState.GetBool(BuildPendingKey, false)) EditorApplication.delayCall += BuildAutomatically;
        }

        static void BuildAutomatically()
        {
            EditorApplication.delayCall -= BuildAutomatically;
            // Never rebuild in play mode: replacing the controller there leaves the playing
            // character with no animations. Wait until play mode ends (the flag stays set).
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= BuildAfterPlay;
                EditorApplication.playModeStateChanged += BuildAfterPlay;
                return;
            }
            SessionState.SetBool(BuildPendingKey, false);
            Build(false);
        }

        static void BuildAfterPlay(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= BuildAfterPlay;
            EditorApplication.delayCall -= BuildAutomatically;
            EditorApplication.delayCall += BuildAutomatically;
        }

        [MenuItem("Hollowstring/Rebuild Mixamo Character")]
        static void BuildFromMenu() => Build(true);

        // ---------------------------------------------------------------- build

        static void Build(bool verbose)
        {
            var paths = AssetDatabase.FindAssets("t:Model", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(IsSourceFbx)
                .OrderBy(p => p)
                .ToList();

            string characterPath = paths.FirstOrDefault(p => SlotOf(p) == Slot.Character);
            if (characterPath == null)
            {
                // No file called Character.fbx: use the first unrecognised FBX that has a skinned mesh.
                characterPath = paths.FirstOrDefault(p => SlotOf(p) == Slot.None &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(p)?.GetComponentInChildren<SkinnedMeshRenderer>(true) != null);
            }
            if (characterPath == null)
            {
                if (verbose || paths.Count > 0)
                    Debug.LogWarning($"Mixamo setup: no character found. Put your character (downloaded With Skin, T-pose) in {Folder} as Character.fbx.");
                return;
            }

            var clips = new Dictionary<Slot, AnimationClip>();
            foreach (var path in paths.OrderBy(p => Preferred.Contains(KeyOf(p)) ? 0 : 1))
            {
                Slot slot = SlotOf(path);
                if (slot == Slot.None || slot == Slot.Character || clips.ContainsKey(slot)) continue;
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip != null) clips[slot] = clip;
            }

            var avatar = AssetDatabase.LoadAllAssetsAtPath(characterPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogError($"Mixamo setup: {characterPath} didn't import as a valid Humanoid. Check its Rig tab and the Console for avatar errors.");
                return;
            }

            EnsureFolder(GeneratedFolder);
            EnsureFolder(ResourcesFolder);

            var controller = BuildController(clips);
            BuildPrefab(characterPath, avatar, controller);

            var missing = Enum.GetValues(typeof(Slot)).Cast<Slot>()
                .Where(s => s != Slot.None && s != Slot.Character && !clips.ContainsKey(s)).ToList();
            Debug.Log($"Mixamo setup: built {PrefabPath} from {Path.GetFileName(characterPath)} with clips: " +
                      $"{string.Join(", ", clips.Keys)}." +
                      (missing.Count > 0 ? $" Missing (optional unless Idle/Walk/Run): {string.Join(", ", missing)}." : ""));
        }

        public const string RunReferenceParameter = "RunReferenceSpeed";
        public const string AimWalkReferenceParameter = "AimWalkReferenceSpeed";
        const float WalkThreshold = 1.6f;
        const float RunThreshold = 3.6f;

        /// <summary>
        /// How fast a clip travels on its own (m/s), from its root motion, so the blend points sit where
        /// the feet don't slide. Clips downloaded "In Place" have none; those get the fallback.
        /// </summary>
        static float PaceOf(AnimationClip clip, float fallback)
        {
            if (clip == null) return fallback;
            Vector3 v = clip.averageSpeed;
            float pace = new Vector2(v.x, v.z).magnitude;
            return pace > 0.3f ? pace : fallback;
        }

        static AnimatorController BuildController(Dictionary<Slot, AnimationClip> clips)
        {
            clips.TryGetValue(Slot.Walk, out var walkClip);
            clips.TryGetValue(Slot.Run, out var runClip);
            float walkThreshold = PaceOf(walkClip, WalkThreshold);
            float runThreshold = Mathf.Max(PaceOf(runClip, RunThreshold), walkThreshold + 0.5f);
            clips.TryGetValue(Slot.AimWalkForward, out var aimForwardClip);
            float aimWalkSpeed = PaceOf(aimForwardClip, 1.1f);

            string path = GeneratedFolder + "/MixamoCharacter.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MotionSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Bool);
            controller.AddParameter("FreeFall", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Aiming", AnimatorControllerParameterType.Bool);
            // Bow: how far the draw clip has got (0 to 1, driven by the bow's charge), full draw, and a shot.
            controller.AddParameter("DrawAmount", AnimatorControllerParameterType.Float);
            controller.AddParameter("FullDraw", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Release", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Climbing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Hanging", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Rolling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Landing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("RollSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Vaulting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("OnLadder", AnimatorControllerParameterType.Bool);
            controller.AddParameter("OnRope", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VaultSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("ClimbingUp", AnimatorControllerParameterType.Bool);
            controller.AddParameter("ClimbUpSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("AimMotionSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter(AimWalkReferenceParameter, AnimatorControllerParameterType.Float);
            // Read by CharacterAnimator: above this speed the run clip is played faster instead of sliding.
            controller.AddParameter(RunReferenceParameter, AnimatorControllerParameterType.Float);
            // Playback rate of the climb and hang clips, so they pause when the player holds still.
            controller.AddParameter("ClimbSpeed", AnimatorControllerParameterType.Float);
            var parameters = controller.parameters;
            foreach (var p in parameters)
            {
                if (p.name == "MotionSpeed" || p.name == "RollSpeed" || p.name == "VaultSpeed" || p.name == "ClimbUpSpeed" || p.name == "AimMotionSpeed") p.defaultFloat = 1f;
                if (p.name == RunReferenceParameter) p.defaultFloat = runThreshold;
                if (p.name == AimWalkReferenceParameter) p.defaultFloat = aimWalkSpeed;
                if (p.name == "Grounded") p.defaultBool = true;
            }
            controller.parameters = parameters;

            AnimationClip Get(params Slot[] preference)
            {
                foreach (var s in preference)
                    if (clips.TryGetValue(s, out var c)) return c;
                return null;
            }

            var sm = controller.layers[0].stateMachine;

            // Locomotion: idle → walk → run by speed (m/s). The thresholds are roughly the speeds
            // Mixamo's walk and run clips actually cover, so the feet don't slide; faster than the
            // run threshold (sprinting) the clip is sped up through MotionSpeed.
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            AddChild(tree, Get(Slot.Idle, Slot.Walk, Slot.Run), 0f);
            AddChild(tree, Get(Slot.Walk, Slot.Run, Slot.Idle), walkThreshold);
            AddChild(tree, Get(Slot.Run, Slot.Walk, Slot.Idle), runThreshold);
            locomotion.speedParameter = "MotionSpeed";
            locomotion.speedParameterActive = true;
            sm.defaultState = locomotion;

            AnimatorState crouch = null;
            if (clips.ContainsKey(Slot.CrouchIdle) || clips.ContainsKey(Slot.CrouchWalk))
            {
                crouch = controller.CreateBlendTreeInController("Crouch", out BlendTree crouchTree, 0);
                crouchTree.blendType = BlendTreeType.Simple1D;
                crouchTree.blendParameter = "Speed";
                crouchTree.useAutomaticThresholds = false;
                AddChild(crouchTree, Get(Slot.CrouchIdle, Slot.CrouchWalk), 0f);
                AddChild(crouchTree, Get(Slot.CrouchWalk, Slot.CrouchIdle), 1.9f);
            }

            AnimatorState jump = AddClipState(sm, "Jump", Get(Slot.Jump, Slot.Fall));
            AnimatorState fall = AddClipState(sm, "Fall", Get(Slot.Fall, Slot.Jump));
            AnimatorState climb = AddClipState(sm, "Climb", Get(Slot.Climb));
            AnimatorState hang = AddClipState(sm, "Hang", Get(Slot.Hang, Slot.Climb));
            if (climb != null) { climb.speedParameter = "ClimbSpeed"; climb.speedParameterActive = true; }
            // Ladders and ropes: their own clips, or the wall climb in their place. Play while moving.
            AnimatorState ladder = AddClipState(sm, "Ladder", Get(Slot.Ladder, Slot.Climb));
            AnimatorState rope = AddClipState(sm, "Rope", Get(Slot.Rope, Slot.Ladder, Slot.Climb));
            foreach (var s in new[] { ladder, rope })
                if (s != null) { s.speedParameter = "ClimbSpeed"; s.speedParameterActive = true; }
            // A dedicated hang clip is an idle loop and plays normally; the climb clip stood in for it pauses.
            if (hang != null && !clips.ContainsKey(Slot.Hang)) { hang.speedParameter = "ClimbSpeed"; hang.speedParameterActive = true; }

            // Roll: the dive clip, sped up or slowed to fit the roll's length (RollSpeed).
            AnimatorState roll = AddClipState(sm, "Roll", Get(Slot.Roll));
            if (roll != null) { roll.speedParameter = "RollSpeed"; roll.speedParameterActive = true; }
            // Vault: played over the vault's length (VaultSpeed). Without a vault clip the jump's leap stands in.
            AnimatorState vault = AddClipState(sm, "Vault", Get(Slot.Vault, Slot.Jump));
            if (vault != null) { vault.speedParameter = "VaultSpeed"; vault.speedParameterActive = true; }
            // Climbing up onto a ledge or box (a mantle, or stepping off the top of a ladder or rope):
            // the pull-up, played over the move's length (ClimbUpSpeed). The wall climb stands in without one.
            AnimatorState climbUp = AddClipState(sm, "ClimbUp", Get(Slot.ClimbUp, Slot.Climb));
            if (climbUp != null) { climbUp.speedParameter = "ClimbUpSpeed"; climbUp.speedParameterActive = true; }
            // Landing from a long fall: the start of the land-to-idle clip, cut short by CharacterAnimator.
            AnimatorState land = AddClipState(sm, "Land", Get(Slot.Land));

            // Moving while aiming: the body faces the camera, so the legs strafe. A 2D blend on the
            // velocity relative to the character (MoveX right, MoveZ forward, m/s), each clip placed
            // at its own pace; faster than that the blend is sped up through AimMotionSpeed.
            AnimatorState aimMove = null;
            if (clips.ContainsKey(Slot.AimWalkForward) && clips.ContainsKey(Slot.AimWalkLeft) && clips.ContainsKey(Slot.AimWalkRight))
            {
                aimMove = controller.CreateBlendTreeInController("AimMove", out BlendTree strafe, 0);
                strafe.blendType = BlendTreeType.FreeformDirectional2D;
                strafe.blendParameter = "MoveX";
                strafe.blendParameterY = "MoveZ";
                if (Get(Slot.Idle) != null) strafe.AddChild(Get(Slot.Idle), Vector2.zero);
                strafe.AddChild(clips[Slot.AimWalkForward], new Vector2(0f, aimWalkSpeed));
                if (clips.TryGetValue(Slot.AimWalkBack, out var back)) strafe.AddChild(back, new Vector2(0f, -PaceOf(back, aimWalkSpeed)));
                strafe.AddChild(clips[Slot.AimWalkLeft], new Vector2(-PaceOf(clips[Slot.AimWalkLeft], aimWalkSpeed), 0f));
                strafe.AddChild(clips[Slot.AimWalkRight], new Vector2(PaceOf(clips[Slot.AimWalkRight], aimWalkSpeed), 0f));
                aimMove.speedParameter = "AimMotionSpeed";
                aimMove.speedParameterActive = true;
            }

            // Any State transitions with mutually exclusive conditions, in priority order.
            const AnimatorConditionMode T = AnimatorConditionMode.If, F = AnimatorConditionMode.IfNot;
            if (climb != null) AnyTo(sm, climb, (T, "Climbing"));
            if (ladder != null) AnyTo(sm, ladder, (T, "OnLadder"));
            if (rope != null) AnyTo(sm, rope, (T, "OnRope"));
            if (hang != null) AnyTo(sm, hang, (T, "Hanging"));
            if (roll != null) AnyTo(sm, roll, (T, "Rolling"), (F, "Climbing"), (F, "Hanging"));
            if (vault != null) AnyTo(sm, vault, (T, "Vaulting"));
            if (climbUp != null) AnyTo(sm, climbUp, (T, "ClimbingUp"));
            if (jump != null) AnyTo(sm, jump, (T, "Jump"), (F, "Climbing"), (F, "Hanging"), (F, "Rolling"));
            if (fall != null) AnyTo(sm, fall, (T, "FreeFall"), (F, "Climbing"), (F, "Hanging"), (F, "Rolling"));
            var grounded = new List<(AnimatorConditionMode, string)> { (T, "Grounded"), (F, "Jump"), (F, "FreeFall"), (F, "Climbing"), (F, "Hanging"), (F, "Rolling"), (F, "Vaulting"), (F, "ClimbingUp"), (F, "OnLadder"), (F, "OnRope") };
            (AnimatorConditionMode, string)[] With(params (AnimatorConditionMode, string)[] more) => grounded.Concat(more).ToArray();
            if (land != null) AnyTo(sm, land, With((T, "Landing"), (F, "Crouch")));
            if (land != null) grounded.Add((F, "Landing"));
            if (crouch != null) AnyTo(sm, crouch, With((T, "Crouch")));
            // Without crouch clips, crouching just stays in locomotion (a slower walk).
            if (crouch != null) grounded.Add((F, "Crouch"));
            if (aimMove != null) AnyTo(sm, aimMove, With((T, "Aiming")));
            if (aimMove != null) grounded.Add((F, "Aiming"));
            AnyTo(sm, locomotion, grounded.ToArray());

            // Upper-body aim layer, so the bow comes up while walking.
            if (clips.TryGetValue(Slot.Aim, out var aimClip))
            {
                var mask = new AvatarMask { name = "UpperBody" };
                var upper = new HashSet<AvatarMaskBodyPart>
                {
                    AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                    AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK
                };
                foreach (AvatarMaskBodyPart part in Enum.GetValues(typeof(AvatarMaskBodyPart)))
                    if (part != AvatarMaskBodyPart.LastBodyPart) mask.SetHumanoidBodyPartActive(part, upper.Contains(part));
                string maskPath = GeneratedFolder + "/UpperBody.mask";
                AssetDatabase.DeleteAsset(maskPath);
                AssetDatabase.CreateAsset(mask, maskPath);

                controller.AddLayer("Upper Body");
                var layers = controller.layers;
                layers[1].defaultWeight = 1f;
                layers[1].avatarMask = mask;
                controller.layers = layers;

                var usm = controller.layers[1].stateMachine;
                var empty = usm.AddState("Empty");
                var aim = usm.AddState("Aim");
                aim.motion = aimClip;
                usm.defaultState = empty;

                if (clips.TryGetValue(Slot.Draw, out var drawClip))
                {
                    // Drawing: the draw clip scrubbed by DrawAmount, so the string comes back as the bow
                    // charges; at full draw it hands over to the overdraw hold (Aim).
                    var draw = usm.AddState("Draw");
                    draw.motion = drawClip;
                    draw.timeParameter = "DrawAmount";
                    draw.timeParameterActive = true;
                    Transition(empty.AddTransition(draw), (T, "Aiming"), (F, "FullDraw"));
                    Transition(empty.AddTransition(aim), (T, "Aiming"), (T, "FullDraw"));
                    Transition(draw.AddTransition(aim), (T, "FullDraw"));
                    Transition(aim.AddTransition(draw), (F, "FullDraw"));
                    Transition(draw.AddTransition(empty), (F, "Aiming"));

                    if (clips.TryGetValue(Slot.Recoil, out var recoilClip))
                    {
                        // A shot: the string hand follows through. Only the first half of the clip plays
                        // (the rest lowers the bow), about the bow's re-nock time; then she draws the next
                        // arrow if still aiming, or lowers the bow if the shot was made by letting go.
                        var recoil = usm.AddState("Recoil");
                        recoil.motion = recoilClip;
                        var shot = usm.AddAnyStateTransition(recoil);
                        shot.hasExitTime = false;
                        shot.duration = 0.05f;
                        shot.canTransitionToSelf = true;
                        shot.AddCondition(T, 0f, "Release");
                        var next = recoil.AddTransition(draw);
                        next.hasExitTime = true;
                        next.exitTime = 0.5f;
                        next.duration = 0.12f;
                        next.AddCondition(T, 0f, "Aiming");
                        var lower = recoil.AddTransition(empty);
                        lower.hasExitTime = true;
                        lower.exitTime = 0.5f;
                        lower.duration = 0.25f;
                        lower.AddCondition(F, 0f, "Aiming");
                    }
                }
                else
                {
                    Transition(empty.AddTransition(aim), (T, "Aiming"));
                }
                Transition(aim.AddTransition(empty), (F, "Aiming"));
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static void BuildPrefab(string characterPath, Avatar avatar, AnimatorController controller)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);
            var instance = Object.Instantiate(model);
            instance.name = "MixamoCharacter";

            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            // The controller was deleted and re-created at the same path, so the editor's loaded copy
            // of the prefab can still point at the old, destroyed controller (seen after two rebuilds in
            // a row). Re-importing reloads it from disk, where the link is right.
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
        }

        // ---------------------------------------------------------------- helpers

        static void AddChild(BlendTree tree, AnimationClip clip, float threshold)
        {
            if (clip != null) tree.AddChild(clip, threshold);
        }

        static AnimatorState AddClipState(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            if (clip == null) return null;
            var state = sm.AddState(name);
            state.motion = clip;
            return state;
        }

        static void AnyTo(AnimatorStateMachine sm, AnimatorState target, params (AnimatorConditionMode mode, string parameter)[] conditions)
        {
            var t = sm.AddAnyStateTransition(target);
            t.canTransitionToSelf = false;
            Transition(t, conditions);
        }

        static void Transition(AnimatorStateTransition t, params (AnimatorConditionMode mode, string parameter)[] conditions)
        {
            t.hasExitTime = false;
            t.duration = 0.15f;
            foreach (var c in conditions) t.AddCondition(c.mode, 0f, c.parameter);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
