using System.Collections.Generic;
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
    public class CharacterAnimator : MonoBehaviour
    {
        public float speedSmoothing = 10f;
        [Tooltip("Seconds airborne before switching to the fall pose.")]
        public float freeFallDelay = 0.15f;

        PlayerMovement move;
        NavMeshAgent agent;
        EnemyBrain brain;
        Health health;
        Animator animator;
        readonly HashSet<int> parameters = new HashSet<int>();
        float blendSpeed;
        float climbRate;
        float airTime;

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
            CacheParameters();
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
        }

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
        }

        void UpdateFromPlayer(float dt)
        {
            bool climbing = move.IsClimbing;
            bool grounded = move.IsGrounded || climbing;
            bool airborne = move.State == MovementState.Airborne;
            airTime = airborne ? airTime + dt : 0f;

            // Vaults keep their running pose rather than snapping to idle mid-leap.
            bool onWall = move.State == MovementState.Climbing || move.State == MovementState.Hanging;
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
            SetBool(ClimbingId, move.State == MovementState.Climbing);
            SetBool(HangingId, move.State == MovementState.Hanging);
            // Climb clip plays while moving on the wall and holds its pose while still.
            float wallSpeed = onWall ? move.Velocity.magnitude : 0f;
            climbRate = Mathf.Lerp(climbRate, Mathf.Clamp(wallSpeed / 1.8f, 0f, 1.4f), 1f - Mathf.Exp(-12f * dt));
            SetFloat(ClimbSpeedId, climbRate);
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
