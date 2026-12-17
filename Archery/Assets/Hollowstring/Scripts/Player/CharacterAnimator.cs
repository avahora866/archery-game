using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Drives a character Animator from <see cref="PlayerMovement"/>. Matches the parameters of the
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
        Animator animator;
        readonly HashSet<int> parameters = new HashSet<int>();
        float blendSpeed;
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

        public void Init(PlayerMovement movement)
        {
            move = movement;
            animator = GetComponent<Animator>();
            parameters.Clear();
            foreach (var p in animator.parameters) parameters.Add(p.nameHash);
        }

        void Update()
        {
            if (move == null || animator == null) return;
            float dt = Time.deltaTime;

            bool climbing = move.IsClimbing;
            bool grounded = move.IsGrounded || climbing;
            bool airborne = move.State == MovementState.Airborne;
            airTime = airborne ? airTime + dt : 0f;

            float targetSpeed = climbing || GameManager.PlayerIsDead ? 0f : move.HorizontalSpeed;
            blendSpeed = Mathf.Lerp(blendSpeed, targetSpeed, 1f - Mathf.Exp(-speedSmoothing * dt));
            if (blendSpeed < 0.01f) blendSpeed = 0f;

            SetFloat(SpeedId, blendSpeed);
            SetFloat(MotionSpeedId, 1f);
            SetBool(GroundedId, grounded);
            SetBool(JumpId, airborne && move.Velocity.y > 0.5f);
            SetBool(FreeFallId, airborne && airTime > freeFallDelay && move.Velocity.y <= 0.5f);
            SetBool(CrouchId, move.IsCrouching);
            SetBool(AimingId, move.AimMode);
            SetBool(ClimbingId, move.State == MovementState.Climbing);
            SetBool(HangingId, move.State == MovementState.Hanging);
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
