using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Hollowstring
{
    /// <summary>
    /// Drives a character Animator from <see cref="PlayerMovement"/> (the player) or a NavMeshAgent
    /// (enemies). Matches the parameters of the
    /// Starter Assets controller (Speed, MotionSpeed, Grounded, Jump, FreeFall) and also sets
    /// Crouch, Aiming, Climbing and Hanging if the controller has them, ready for Mixamo clips later.
    /// Lives on the same GameObject as the Animator so it can receive the clips' animation events.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    // Before WeaponAttachment, so the bow follows the corrected hand in the same frame.
    [DefaultExecutionOrder(-10)]
    public class CharacterAnimator : MonoBehaviour
    {
        public float speedSmoothing = 10f;
        [Header("Aim pose (player with an Aim clip)")]
        [Tooltip("The most the chest is turned to line the bow arm up, in degrees.")]
        public float maxAimCorrection = 70f;
        [Tooltip("Seconds airborne before switching to the fall pose.")]
        public float freeFallDelay = 0.15f;
        [Header("Landing (player with a Land clip)")]
        [Tooltip("Seconds in the air before touching down plays the landing.")]
        public float landAfterAirTime = 0.6f;
        [Tooltip("How long the landing holds before standing back up; moving off cuts it short.")]
        public float landHold = 0.45f;

        PlayerMovement move;
        NavMeshAgent agent;
        EnemyBrain brain;
        Health health;
        Animator animator;
        readonly HashSet<int> parameters = new HashSet<int>();
        float blendSpeed;
        float climbRate;
        // How fast each climbing clip itself rises at normal speed (m/s), so it plays in step with the climb.
        float wallClimbPace = WallClimbPace, ladderPace = WallClimbPace, ropePace = WallClimbPace;
        const float WallClimbPace = 1.8f;
        float airTime;
        float landTimer;
        float previousAirTime;
        bool wasAirborne;
        Vector2 localMove;
        float rollClipLength;
        float vaultClipLength;
        float climbUpClipLength;
        ClimbController climb;
        float aimWalkReferenceSpeed;
        bool hasAimLayer;
        static readonly int AimStateId = Animator.StringToHash("Aim");
        static readonly int DrawStateId = Animator.StringToHash("Draw");
        static readonly int RecoilStateId = Animator.StringToHash("Recoil");
        static readonly int DrawAmountId = Animator.StringToHash("DrawAmount");
        static readonly int FullDrawId = Animator.StringToHash("FullDraw");
        static readonly int ReleaseId = Animator.StringToHash("Release");
        BowController bow;
        int shotsSeen;
        const int UpperBodyLayer = 1;
        Transform chest, bowUpperArm, bowHand;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int JumpId = Animator.StringToHash("Jump");
        static readonly int FreeFallId = Animator.StringToHash("FreeFall");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        static readonly int AimingId = Animator.StringToHash("Aiming");
        static readonly int ClimbingId = Animator.StringToHash("Climbing");
        static readonly int HangingId = Animator.StringToHash("Hanging");
        static readonly int ClimbSpeedId = Animator.StringToHash("ClimbSpeed");
        static readonly int RunReferenceId = Animator.StringToHash("RunReferenceSpeed");
        static readonly int RollingId = Animator.StringToHash("Rolling");
        static readonly int OnLadderId = Animator.StringToHash("OnLadder");
        static readonly int OnRopeId = Animator.StringToHash("OnRope");
        static readonly int VaultingId = Animator.StringToHash("Vaulting");
        static readonly int VaultSpeedId = Animator.StringToHash("VaultSpeed");
        static readonly int ClimbingUpId = Animator.StringToHash("ClimbingUp");
        static readonly int ClimbUpSpeedId = Animator.StringToHash("ClimbUpSpeed");
        static readonly int RollSpeedId = Animator.StringToHash("RollSpeed");
        static readonly int LandingId = Animator.StringToHash("Landing");
        static readonly int MoveXId = Animator.StringToHash("MoveX");
        static readonly int MoveZId = Animator.StringToHash("MoveZ");
        static readonly int AimMotionSpeedId = Animator.StringToHash("AimMotionSpeed");
        static readonly int AimWalkReferenceId = Animator.StringToHash("AimWalkReferenceSpeed");

        /// <summary>
        /// Speed the run clip is authored for. Above it, MotionSpeed plays the clip faster so the
        /// feet keep up. 0 leaves MotionSpeed at 1 (the Starter Assets controller has its own idea
        /// of MotionSpeed).
        /// </summary>
        float runReferenceSpeed;
        const float MaxMotionSpeed = 1.8f;

        public void Init(PlayerMovement movement)
        {
            move = movement;
            health = movement.GetComponent<Health>();
            climb = movement.GetComponent<ClimbController>();
            bow = movement.GetComponent<BowController>();
            CacheParameters();
            if (bow != null) shotsSeen = bow.ShotsFired;
        }

        /// <summary>For enemies: animate from the NavMeshAgent's velocity.</summary>
        public void Init(NavMeshAgent navAgent, EnemyBrain enemyBrain, Health enemyHealth)
        {
            agent = navAgent;
            brain = enemyBrain;
            health = enemyHealth;
            CacheParameters();
        }

        void CacheParameters()
        {
            animator = GetComponent<Animator>();
            parameters.Clear();
            foreach (var p in animator.parameters) parameters.Add(p.nameHash);
            runReferenceSpeed = parameters.Contains(RunReferenceId) ? animator.GetFloat(RunReferenceId) : 0f;
            aimWalkReferenceSpeed = parameters.Contains(AimWalkReferenceId) ? animator.GetFloat(AimWalkReferenceId) : 0f;
            var rollClip = animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c != null && c.name == "Roll")
                : null;
            rollClipLength = rollClip != null ? rollClip.length : 0f;
            // The Vault state plays the vault clip, or the jump's leap in its place.
            var vaultClip = Clip("Vault") ?? Clip("Jump");
            vaultClipLength = vaultClip != null ? vaultClip.length : 0f;
            var climbUpClip = Clip("ClimbUp") ?? Clip("Climb");
            climbUpClipLength = climbUpClip != null ? climbUpClip.length : 0f;
            // Ladder and rope states fall back to the next clip down, as the controller does.
            ladderPace = RisePace(Clip("Ladder") ?? Clip("Climb"));
            ropePace = RisePace(Clip("Rope") ?? Clip("Ladder") ?? Clip("Climb"));

            hasAimLayer = animator.isHuman && animator.layerCount > 1;
            if (hasAimLayer)
            {
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
                bowUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                bowHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                hasAimLayer = chest != null && bowUpperArm != null && bowHand != null;
            }
        }

        /// <summary>
        /// The aim clip holds the bow arm wherever its author pointed it (about 20 degrees off for
        /// Mixamo's overdraw) and never looks up or down. After the Animator has posed the body,
        /// turn the chest so the bow arm points along the crosshair. Purely visual: arrows already
        /// fly along the camera's aim.
        /// </summary>
        void LateUpdate()
        {
            if (!hasAimLayer || move == null || !animator.enabled) return;
            var cam = move.ViewCamera;
            if (cam == null) return;
            // The controller can vanish while the editor rebuilds the character mid-play.
            if (animator.runtimeAnimatorController == null || !animator.isInitialized) return;

            // Follow the aim layer's own blend, so the chest only turns as far as the arm has come up.
            float aimWeight = AimPoseWeight();
            if (aimWeight <= 0f) return;

            Vector3 arm = bowHand.position - bowUpperArm.position;
            if (arm.sqrMagnitude < 1e-6f) return;
            Quaternion fix = Quaternion.FromToRotation(arm, cam.AimRay.direction);
            fix.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            angle = Mathf.Clamp(angle, -maxAimCorrection, maxAimCorrection) * aimWeight;
            chest.rotation = Quaternion.AngleAxis(angle, axis) * chest.rotation;
        }

        /// <summary>How fully the upper body has the bow up (drawing, holding or recoiling): 0 to 1,
        /// following its transitions.</summary>
        float AimPoseWeight()
        {
            bool currentIsAim = IsBowUp(animator.GetCurrentAnimatorStateInfo(UpperBodyLayer).shortNameHash);
            if (!animator.IsInTransition(UpperBodyLayer)) return currentIsAim ? 1f : 0f;
            float t = Mathf.Clamp01(animator.GetAnimatorTransitionInfo(UpperBodyLayer).normalizedTime);
            bool nextIsAim = IsBowUp(animator.GetNextAnimatorStateInfo(UpperBodyLayer).shortNameHash);
            if (currentIsAim && nextIsAim) return 1f;
            return nextIsAim ? t : currentIsAim ? 1f - t : 0f;
        }

        static bool IsBowUp(int state) => state == AimStateId || state == DrawStateId || state == RecoilStateId;

        float MotionSpeedFor(float speed) =>
            runReferenceSpeed > 0f ? Mathf.Clamp(speed / runReferenceSpeed, 1f, MaxMotionSpeed) : 1f;

        void Update()
        {
            if (animator == null) return;

            if (health != null && health.IsDead)
            {
                // Freeze the pose; the body topples as a whole.
                animator.enabled = false;
                enabled = false;
                return;
            }

            if (move != null) UpdateFromPlayer(Time.deltaTime);
            else if (brain != null) UpdateFromAgent(Time.deltaTime);
        }

        void UpdateFromAgent(float dt)
        {
            float speed = 0f;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                speed = new Vector3(agent.velocity.x, 0f, agent.velocity.z).magnitude;

            blendSpeed = Mathf.Lerp(blendSpeed, speed, 1f - Mathf.Exp(-speedSmoothing * dt));
            if (blendSpeed < 0.01f) blendSpeed = 0f;

            SetFloat(SpeedId, blendSpeed);
            SetFloat(MotionSpeedId, MotionSpeedFor(blendSpeed));
            SetBool(GroundedId, true);
            SetBool(JumpId, false);
            SetBool(FreeFallId, false);
            SetBool(AimingId, brain.isArcher && brain.State == AwarenessState.Alerted);
            // Guard archers hold the bow at full draw rather than scrubbing the draw clip.
            SetBool(FullDrawId, true);
        }

        void UpdateFromPlayer(float dt)
        {
            bool climbing = move.IsClimbing;
            bool grounded = move.IsGrounded || climbing;
            bool airborne = move.State == MovementState.Airborne;
            airTime = airborne ? airTime + dt : 0f;

            // Vaults keep their running pose rather than snapping to idle mid-leap.
            bool onWall = move.State == MovementState.Climbing || move.State == MovementState.Hanging ||
                          move.State == MovementState.Ladder || move.State == MovementState.Rope;
            float targetSpeed = onWall || GameManager.PlayerIsDead ? 0f : move.HorizontalSpeed;
            blendSpeed = Mathf.Lerp(blendSpeed, targetSpeed, 1f - Mathf.Exp(-speedSmoothing * dt));
            if (blendSpeed < 0.01f) blendSpeed = 0f;

            SetFloat(SpeedId, blendSpeed);
            SetFloat(MotionSpeedId, MotionSpeedFor(blendSpeed));
            SetBool(GroundedId, grounded);
            SetBool(JumpId, airborne && move.Velocity.y > 0.5f);
            SetBool(FreeFallId, airborne && airTime > freeFallDelay && move.Velocity.y <= 0.5f);
            SetBool(CrouchId, move.IsCrouching);
            SetBool(AimingId, move.AimMode);
            // Bow: the draw clip follows the charge, full draw holds the overdraw, each shot recoils.
            if (bow != null)
            {
                SetFloat(DrawAmountId, bow.Charge);
                SetBool(FullDrawId, bow.Charge >= 1f);
                if (bow.ShotsFired != shotsSeen)
                {
                    shotsSeen = bow.ShotsFired;
                    if (parameters.Contains(ReleaseId)) animator.SetTrigger(ReleaseId);
                }
            }
            SetBool(ClimbingId, move.State == MovementState.Climbing);
            SetBool(HangingId, move.State == MovementState.Hanging);
            SetBool(OnLadderId, move.State == MovementState.Ladder);
            SetBool(OnRopeId, move.State == MovementState.Rope);

            // Vault and climb-up (mantles, stepping off a ladder or rope): each clip over the move's length.
            bool vaulting = move.State == MovementState.Vaulting && climb != null && climb.IsVault;
            SetBool(VaultingId, vaulting);
            if (vaulting && vaultClipLength > 0f) SetFloat(VaultSpeedId, vaultClipLength / Mathf.Max(0.1f, climb.ScriptedMoveDuration));
            bool climbingUp = move.State == MovementState.Vaulting && climb != null && !climb.IsVault;
            SetBool(ClimbingUpId, climbingUp);
            if (climbingUp && climbUpClipLength > 0f) SetFloat(ClimbUpSpeedId, climbUpClipLength / Mathf.Max(0.1f, climb.ScriptedMoveDuration));

            // Roll: play the whole dive clip over the roll's length.
            SetBool(RollingId, move.IsRolling);
            if (rollClipLength > 0f) SetFloat(RollSpeedId, rollClipLength / Mathf.Max(0.1f, move.rollDuration));

            // Landing from a long fall while standing still; moving off cuts it short.
            if (airborne) wasAirborne = true;
            else if (wasAirborne)
            {
                wasAirborne = false;
                if (previousAirTime >= landAfterAirTime && !move.IsCrouching && !move.IsRolling) landTimer = landHold;
            }
            previousAirTime = airTime;
            if (move.HorizontalSpeed > 1.5f || move.IsRolling || !grounded) landTimer = 0f;
            landTimer = Mathf.Max(0f, landTimer - dt);
            SetBool(LandingId, landTimer > 0f);

            // Strafing while aiming: velocity relative to the way the character faces (m/s).
            Vector3 local = move.transform.InverseTransformDirection(onWall ? Vector3.zero : move.Velocity);
            localMove = Vector2.Lerp(localMove, new Vector2(local.x, local.z), 1f - Mathf.Exp(-speedSmoothing * dt));
            SetFloat(MoveXId, localMove.x);
            SetFloat(MoveZId, localMove.y);
            float aimSpeed = aimWalkReferenceSpeed > 0f ? Mathf.Clamp(localMove.magnitude / aimWalkReferenceSpeed, 1f, MaxMotionSpeed) : 1f;
            SetFloat(AimMotionSpeedId, aimSpeed);
            // Climb clip plays while moving on the wall and holds its pose while still.
            float wallSpeed = onWall ? move.Velocity.magnitude : 0f;
            float pace = move.State == MovementState.Ladder ? ladderPace : move.State == MovementState.Rope ? ropePace : wallClimbPace;
            float maxRate = move.State == MovementState.Ladder || move.State == MovementState.Rope ? 4f : 1.4f;
            climbRate = Mathf.Lerp(climbRate, Mathf.Clamp(wallSpeed / pace, 0f, maxRate), 1f - Mathf.Exp(-12f * dt));
            SetFloat(ClimbSpeedId, climbRate);
        }

        AnimationClip Clip(string name) => animator.runtimeAnimatorController != null
            ? animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c != null && c.name == name)
            : null;

        // The wall climb clip keeps its old tuned pace; ladder and rope clips go by how far they rise.
        float RisePace(AnimationClip clip)
        {
            if (clip == null || clip.name == "Climb") return wallClimbPace;
            float rise = Mathf.Abs(clip.averageSpeed.y);
            return rise > 0.05f ? rise : wallClimbPace;
        }

        void SetFloat(int id, float value)
        {
            if (parameters.Contains(id)) animator.SetFloat(id, value);
        }

        void SetBool(int id, bool value)
        {
            if (parameters.Contains(id)) animator.SetBool(id, value);
        }

        // Receivers for the Starter Assets clips' animation events. Footstep noise for stealth
        // is already emitted by PlayerMovement, so these only stop "no receiver" errors.
        // Footstep and landing sounds can be played here later.
        void OnFootstep(AnimationEvent animationEvent) { }
        void OnLand(AnimationEvent animationEvent) { }
    }
}
