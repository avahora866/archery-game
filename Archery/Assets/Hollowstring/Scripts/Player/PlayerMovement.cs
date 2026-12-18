using UnityEngine;

namespace Hollowstring
{
    public enum MovementState
    {
        Grounded,
        Crouching,
        Airborne,
        Climbing,
        Hanging,
        Vaulting,
        Ladder,
        Rope
    }

    /// <summary>
    /// Third-person character movement on a CharacterController: walk, sprint, crouch (toggle),
    /// jump, fall damage and footstep noise. Climbing, ledges and vaulting are delegated to
    /// <see cref="ClimbController"/> through the movement state.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Speeds (m/s)")]
        public float walkSpeed = 3.6f;
        public float sprintSpeed = 6.5f;
        public float crouchSpeed = 1.9f;
        public float aimSpeedMultiplier = 0.55f;
        public float groundAcceleration = 30f;
        public float airAcceleration = 6f;
        public float turnSpeed = 600f;

        [Header("Body")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.15f;

        [Header("Jumping and falling")]
        public float jumpHeight = 1.5f;
        public float gravity = -22f;
        public float fallDamageHeight = 4f;
        public float fallDamagePerMeter = 12f;
        [Tooltip("Seconds after running off an edge during which a jump still works.")]
        public float coyoteTime = 0.12f;
        [Tooltip("Seconds a jump press is remembered before landing.")]
        public float jumpBufferTime = 0.12f;
        [Tooltip("Keeps the character on the ground walking down steps and slopes instead of briefly falling.")]
        public float groundSnapDistance = 0.45f;

        [Header("Roll")]
        public float rollDistance = 4f;
        public float rollDuration = 0.7f;
        [Tooltip("Seconds after a roll ends before another can start.")]
        public float rollCooldown = 0.25f;
        public float rollNoise = 5f;

        [Header("Noise radius per footstep (m)")]
        public float walkNoise = 4f;
        public float sprintNoise = 9f;
        public float crouchNoise = 0.8f;
        public float strideLength = 1.6f;

        [Header("Stamina (climbing only, optional)")]
        public bool climbStaminaEnabled = true;
        public float staminaRegenPerSecond = 0.25f;

        public MovementState State { get; private set; } = MovementState.Grounded;
        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        /// <summary>Mid-roll: no aiming or shooting, steering is locked to the roll direction.</summary>
        public bool IsRolling { get; private set; }
        public bool AimMode { get; set; }
        public float Stamina { get; private set; } = 1f;
        public Vector3 Velocity { get; private set; }
        public float HorizontalSpeed => new Vector3(Velocity.x, 0f, Velocity.z).magnitude;
        public bool IsGrounded => State == MovementState.Grounded || State == MovementState.Crouching;
        public bool CanAim => (IsGrounded || State == MovementState.Airborne) && !IsRolling;
        public bool IsClimbing => State == MovementState.Climbing || State == MovementState.Hanging || State == MovementState.Vaulting ||
                                  State == MovementState.Ladder || State == MovementState.Rope;
        public CharacterController Controller => controller;
        public Vector3 CameraPivot => transform.position + Vector3.up * (visualHeight - 0.25f);

        /// <summary>Scaled down while crouching. Assigned by the bootstrap.</summary>
        public Transform visualRoot;

        CharacterController controller;
        PlayerInputHandler input;
        ThirdPersonCamera cam;
        /// <summary>The camera the player aims with.</summary>
        public ThirdPersonCamera ViewCamera => cam;
        ClimbController climb;
        Health health;

        Vector3 horizontalVelocity;
        float verticalVelocity;
        float airPeakY;
        float strideProgress;
        float visualHeight;
        Vector3 lastPosition;
        bool initialized;
        float lastGroundedTime = -1f;
        float jumpBufferedUntil = -1f;
        bool jumpedSinceGrounded;
        float jumpTime = -1f;
        float takeoffY;
        Vector3 rollDirection;
        float rollTimer;
        float rollReadyAt;
        bool crouchedBeforeRoll;

        public void Init(PlayerInputHandler playerInput, ThirdPersonCamera playerCamera, ClimbController climbController, Health playerHealth)
        {
            controller = GetComponent<CharacterController>();
            input = playerInput;
            cam = playerCamera;
            climb = climbController;
            health = playerHealth;

            controller.height = standHeight;
            controller.center = new Vector3(0f, standHeight * 0.5f, 0f);
            visualHeight = standHeight;
            lastPosition = transform.position;
            airPeakY = transform.position.y;
            initialized = true;
        }

        void Update()
        {
            if (!initialized) return;
            float dt = Time.deltaTime;

            if (health.IsDead)
            {
                Velocity = Vector3.zero;
                return;
            }

            if (input.StaminaTogglePressed)
            {
                climbStaminaEnabled = !climbStaminaEnabled;
                Stamina = 1f;
                GameManager.Instance?.ShowMessage(climbStaminaEnabled ? "Climbing stamina ON" : "Climbing stamina OFF", 2f);
            }

            if (IsClimbing)
                climb.Tick(dt);
            else if (IsRolling)
                UpdateRoll(dt);
            else
                UpdateGrounded(dt);

            if (IsGrounded)
                Stamina = Mathf.Min(1f, Stamina + staminaRegenPerSecond * dt);

            UpdateVisuals(dt);

            Velocity = dt > 0f ? (transform.position - lastPosition) / dt : Vector3.zero;
            lastPosition = transform.position;
        }

        void UpdateGrounded(float dt)
        {
            bool grounded = CheckGrounded();

            if (input.CrouchPressed && grounded)
                SetCrouched(!IsCrouching);

            Vector2 m = Vector2.ClampMagnitude(input.Move, 1f);
            Vector3 inputDir = Quaternion.Euler(0f, cam.Yaw, 0f) * new Vector3(m.x, 0f, m.y);

            // Walking into a ladder or rope grabs it.
            if (grounded && climb.TryGrabLine(inputDir, false)) return;

            if (input.RollPressed && grounded && Time.time >= rollReadyAt)
            {
                StartRoll(inputDir);
                return;
            }

            bool wantsSprint = input.SprintHeld && m.y > 0.1f && !AimMode;
            if (wantsSprint && IsCrouching && grounded) SetCrouched(false);
            if (grounded) IsSprinting = wantsSprint && !IsCrouching;

            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            if (AimMode) speed *= aimSpeedMultiplier;

            float accel = grounded ? groundAcceleration : airAcceleration;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, inputDir * speed, accel * dt);

            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (grounded)
            {
                lastGroundedTime = Time.time;
                jumpedSinceGrounded = false;
            }

            // Remember the press briefly (pressed just before landing), and allow it briefly after
            // running off an edge, so jumps don't get eaten by a frame of bad timing.
            if (input.JumpPressed) jumpBufferedUntil = Time.time + jumpBufferTime;
            bool coyote = !grounded && !jumpedSinceGrounded && State == MovementState.Airborne &&
                          Time.time - lastGroundedTime <= coyoteTime;

            if (Time.time <= jumpBufferedUntil && (grounded || coyote))
            {
                jumpBufferedUntil = -1f;

                // Jump at a low obstacle to vault or mantle it, or at a climbable wall to start climbing.
                if (grounded && climb.TryStartFromGround(inputDir)) return;

                if (IsCrouching && grounded)
                {
                    SetCrouched(false);
                }
                else
                {
                    SetCrouched(false);
                    verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
                    grounded = false;
                    jumpedSinceGrounded = true;
                    jumpTime = Time.time;
                    takeoffY = transform.position.y;
                    EnterAirborne();
                }
            }

            // Sprinting into a waist-to-chest-high obstacle vaults or mantles it automatically.
            if (grounded && IsSprinting && climb.TryAutoVault(inputDir)) return;

            verticalVelocity += gravity * dt;
            CollisionFlags flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

            if (grounded && !CheckGrounded() && verticalVelocity <= 0f)
                SnapToGround();

            if (CheckGrounded())
            {
                if (State == MovementState.Airborne) Land();
                State = IsCrouching ? MovementState.Crouching : MovementState.Grounded;
                UpdateFootsteps(dt);
            }
            else
            {
                if (State != MovementState.Airborne) EnterAirborne();
                airPeakY = Mathf.Max(airPeakY, transform.position.y);
                if (climb.TryGrabLine(inputDir, true)) return;
                if (jumpedSinceGrounded && climb.TryAirVault(inputDir, takeoffY, Time.time - jumpTime)) return;
                if (climb.TryAirGrab(inputDir)) return;
            }

            UpdateRotation(dt);
        }

        /// <summary>
        /// A dodge roll along the stick (or the way the character faces): a burst that eases off over
        /// rollDuration, covering rollDistance, with the capsule at crouch height so it fits under
        /// low cover. Makes some noise. Rolling off an edge ends it and the fall takes over.
        /// </summary>
        void StartRoll(Vector3 inputDir)
        {
            Vector3 flat = new Vector3(inputDir.x, 0f, inputDir.z);
            rollDirection = flat.sqrMagnitude > 0.04f ? flat.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(rollDirection);
            crouchedBeforeRoll = IsCrouching;
            SetCrouched(true);
            IsRolling = true;
            IsSprinting = false;
            rollTimer = 0f;
            jumpBufferedUntil = -1f;
            NoiseSystem.Emit(transform.position, rollNoise, NoiseKind.Footstep, gameObject);
        }

        void UpdateRoll(float dt)
        {
            rollTimer += dt;
            float t = Mathf.Clamp01(rollTimer / rollDuration);
            // Speed eases from 1.5x to 0.5x the average, so the roll covers rollDistance and slows into
            // the stand-up instead of stopping dead.
            float speed = rollDistance / rollDuration * Mathf.Lerp(1.5f, 0.5f, t);
            horizontalVelocity = rollDirection * speed;

            if (verticalVelocity > -2f) verticalVelocity = -2f;
            verticalVelocity += gravity * dt;
            controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);

            bool grounded = CheckGrounded();
            if (!grounded) SnapToGround();
            grounded = CheckGrounded();
            if (!grounded)
            {
                EndRoll();
                EnterAirborne();
                return;
            }
            verticalVelocity = -2f;
            if (t >= 1f) EndRoll();
        }

        void EndRoll()
        {
            IsRolling = false;
            rollReadyAt = Time.time + rollCooldown;
            // Stand back up unless the roll started crouched or ended under something low.
            if (!crouchedBeforeRoll) SetCrouched(false);
            horizontalVelocity *= 0.5f;
        }

        bool CheckGrounded()
        {
            if (controller.isGrounded) return true;
            if (verticalVelocity > 0.1f) return false;

            float r = controller.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
            return Physics.SphereCast(origin, r, Vector3.down, out _, 0.12f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Walking off a step or down a slope: stick to the ground below if it's close.</summary>
        void SnapToGround()
        {
            float r = controller.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (r + 0.05f);
            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit, groundSnapDistance + 0.05f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) &&
                Vector3.Angle(hit.normal, Vector3.up) <= controller.slopeLimit)
            {
                controller.Move(Vector3.down * Mathf.Max(0f, hit.distance - 0.03f));
            }
        }

        void EnterAirborne()
        {
            State = MovementState.Airborne;
            airPeakY = transform.position.y;
        }

        void Land()
        {
            float fall = airPeakY - transform.position.y;
            if (fall > fallDamageHeight)
            {
                health.TakeDamage(new DamageInfo
                {
                    amount = (fall - fallDamageHeight) * fallDamagePerMeter,
                    point = transform.position
                });
            }

            if (fall > 0.6f)
            {
                float radius = IsCrouching ? fall * 0.8f : Mathf.Clamp(fall * 1.6f, 1.5f, 12f);
                NoiseSystem.Emit(transform.position, radius, NoiseKind.Landing, gameObject);
            }
            strideProgress = 0f;
        }

        void UpdateFootsteps(float dt)
        {
            float speed = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z).magnitude;
            if (speed < 0.5f)
            {
                strideProgress = 0f;
                return;
            }

            strideProgress += speed * dt;
            if (strideProgress < strideLength) return;
            strideProgress -= strideLength;

            float radius = IsCrouching ? crouchNoise : IsSprinting ? sprintNoise : walkNoise;
            NoiseSystem.Emit(transform.position, radius, NoiseKind.Footstep, gameObject);
        }

        void UpdateRotation(float dt)
        {
            Quaternion targetRotation;
            if (AimMode)
            {
                targetRotation = Quaternion.Euler(0f, cam.Yaw, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * 2f * dt);
                return;
            }

            Vector3 flat = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z);
            if (flat.sqrMagnitude < 0.04f) return;
            targetRotation = Quaternion.LookRotation(flat);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * dt);
        }

        void UpdateVisuals(float dt)
        {
            float targetHeight = controller.height;
            visualHeight = Mathf.MoveTowards(visualHeight, targetHeight, 4f * dt);
            if (visualRoot != null)
                visualRoot.localScale = new Vector3(1f, visualHeight / standHeight, 1f);
        }

        // ----- Shared with ClimbController -----

        public bool SetCrouched(bool crouch)
        {
            if (crouch == IsCrouching) return true;

            if (!crouch && !IsSpaceFree(transform.position, standHeight))
                return false;

            IsCrouching = crouch;
            float h = crouch ? crouchHeight : standHeight;
            controller.height = h;
            controller.center = new Vector3(0f, h * 0.5f, 0f);
            if (IsGrounded) State = crouch ? MovementState.Crouching : MovementState.Grounded;
            return true;
        }

        /// <summary>True if a capsule of the given height standing at feetPosition doesn't overlap level geometry.</summary>
        public bool IsSpaceFree(Vector3 feetPosition, float height)
        {
            float r = controller.radius - 0.02f;
            Vector3 bottom = feetPosition + Vector3.up * (r + 0.06f);
            Vector3 top = feetPosition + Vector3.up * Mathf.Max(r + 0.07f, height - r);
            return !Physics.CheckCapsule(bottom, top, r, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        public void SetState(MovementState state)
        {
            bool holdingOn = state == MovementState.Climbing || state == MovementState.Hanging ||
                             state == MovementState.Ladder || state == MovementState.Rope;
            if (holdingOn && IsCrouching)
            {
                IsCrouching = false;
                controller.height = standHeight;
                controller.center = new Vector3(0f, standHeight * 0.5f, 0f);
            }
            if (holdingOn || state == MovementState.Vaulting)
            {
                horizontalVelocity = Vector3.zero;
                verticalVelocity = 0f;
                IsSprinting = state == MovementState.Vaulting && IsSprinting;
            }
            State = state;
        }

        /// <summary>Teleports the character (the CharacterController must be disabled to move it directly).</summary>
        public void SetPosition(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
        }

        public void LaunchAirborne(Vector3 velocity)
        {
            horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            verticalVelocity = velocity.y;
            EnterAirborne();
        }

        public void FinishClimbMove(bool crouched, Vector3 exitVelocity)
        {
            SetCrouchedForced(crouched);
            horizontalVelocity = new Vector3(exitVelocity.x, 0f, exitVelocity.z);
            verticalVelocity = -2f;
            airPeakY = transform.position.y;
        }

        void SetCrouchedForced(bool crouch)
        {
            IsCrouching = crouch;
            float h = crouch ? crouchHeight : standHeight;
            controller.height = h;
            controller.center = new Vector3(0f, h * 0.5f, 0f);
            State = crouch ? MovementState.Crouching : MovementState.Grounded;
        }

        /// <summary>Spends climbing stamina. Returns true if it ran out.</summary>
        public bool ConsumeStamina(float amount)
        {
            if (!climbStaminaEnabled) return false;
            Stamina = Mathf.Max(0f, Stamina - amount);
            return Stamina <= 0f;
        }
    }
}
