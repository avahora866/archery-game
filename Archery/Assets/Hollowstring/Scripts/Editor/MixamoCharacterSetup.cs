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

        enum Slot { None, Character, Idle, Walk, Run, CrouchIdle, CrouchWalk, Jump, Fall, Climb, Hang, Aim }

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
        };

        /// <summary>
        /// Clips that win when two files fill the same slot: the longbow pack's idle holds the bow,
        /// so it beats a plain Idle.fbx.
        /// </summary>
        static readonly HashSet<string> Preferred = new HashSet<string> { "standingidle01", "standingidle", "standingaimoverdraw" };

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

        static readonly HashSet<Slot> Looping = new HashSet<Slot>
        {
            Slot.Idle, Slot.Walk, Slot.Run, Slot.CrouchIdle, Slot.CrouchWalk, Slot.Fall, Slot.Climb, Slot.Hang, Slot.Aim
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
        public override uint GetVersion() => 3;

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
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = false;
            }
            importer.clipAnimations = clips;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsSourceFbx))
            {
                EditorApplication.delayCall -= BuildAutomatically;
                EditorApplication.delayCall += BuildAutomatically;
            }
        }

        static void BuildAutomatically() => Build(false);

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
        const float WalkThreshold = 1.6f;
        const float RunThreshold = 3.6f;

        static AnimatorController BuildController(Dictionary<Slot, AnimationClip> clips)
        {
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
            controller.AddParameter("Climbing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Hanging", AnimatorControllerParameterType.Bool);
            // Read by CharacterAnimator: above this speed the run clip is played faster instead of sliding.
            controller.AddParameter(RunReferenceParameter, AnimatorControllerParameterType.Float);
            // Playback rate of the climb and hang clips, so they pause when the player holds still.
            controller.AddParameter("ClimbSpeed", AnimatorControllerParameterType.Float);
            var parameters = controller.parameters;
            foreach (var p in parameters)
            {
                if (p.name == "MotionSpeed") p.defaultFloat = 1f;
                if (p.name == RunReferenceParameter) p.defaultFloat = RunThreshold;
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
            AddChild(tree, Get(Slot.Walk, Slot.Run, Slot.Idle), WalkThreshold);
            AddChild(tree, Get(Slot.Run, Slot.Walk, Slot.Idle), RunThreshold);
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
            // A dedicated hang clip is an idle loop and plays normally; the climb clip stood in for it pauses.
            if (hang != null && !clips.ContainsKey(Slot.Hang)) { hang.speedParameter = "ClimbSpeed"; hang.speedParameterActive = true; }

            // Any State transitions with mutually exclusive conditions, in priority order.
            const AnimatorConditionMode T = AnimatorConditionMode.If, F = AnimatorConditionMode.IfNot;
            if (climb != null) AnyTo(sm, climb, (T, "Climbing"));
            if (hang != null) AnyTo(sm, hang, (T, "Hanging"));
            if (jump != null) AnyTo(sm, jump, (T, "Jump"), (F, "Climbing"), (F, "Hanging"));
            if (fall != null) AnyTo(sm, fall, (T, "FreeFall"), (F, "Climbing"), (F, "Hanging"));
            if (crouch != null)
                AnyTo(sm, crouch, (T, "Grounded"), (T, "Crouch"), (F, "Jump"), (F, "FreeFall"), (F, "Climbing"), (F, "Hanging"));
            // Without crouch clips, crouching just stays in locomotion (a slower walk).
            var toLocomotion = new List<(AnimatorConditionMode, string)> { (T, "Grounded"), (F, "Jump"), (F, "FreeFall"), (F, "Climbing"), (F, "Hanging") };
            if (crouch != null) toLocomotion.Add((F, "Crouch"));
            AnyTo(sm, locomotion, toLocomotion.ToArray());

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
                Transition(empty.AddTransition(aim), (T, "Aiming"));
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
