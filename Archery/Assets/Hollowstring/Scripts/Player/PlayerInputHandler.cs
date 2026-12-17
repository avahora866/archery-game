using UnityEngine;
using UnityEngine.InputSystem;

namespace Hollowstring
{
    /// <summary>
    /// All player input, built on the Input System. Actions are created in code so they are
    /// rebindable and a controller scheme can be added later without touching gameplay code.
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        InputActionMap map;
        InputAction move, look, sprint, crouch, jump, aim, fire, arrowCount, nextType, prevType, restart, help, staminaToggle, debugToggle, unlockCursor;

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchPressed { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool AimHeld { get; private set; }
        public bool FirePressed { get; private set; }
        /// <summary>+1 / -1 on the frame the wheel scrolls, else 0.</summary>
        public int ArrowCountStep { get; private set; }
        /// <summary>+1 for E, -1 for Q, else 0.</summary>
        public int ArrowTypeStep { get; private set; }
        public bool RestartPressed { get; private set; }
        public bool HelpPressed { get; private set; }
        public bool StaminaTogglePressed { get; private set; }
        public bool DebugTogglePressed { get; private set; }

        /// <summary>The movement direction became "forward" this frame (for pull-ups while hanging).</summary>
        public bool ForwardPressed { get; private set; }
        public bool BackPressed { get; private set; }

        public bool CursorLocked => CursorLockedStatic;
        public static bool CursorLockedStatic => Cursor.lockState == CursorLockMode.Locked;

        float previousMoveY;

        void Awake()
        {
            map = new InputActionMap("Player");

            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            look = map.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            sprint = map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            crouch = map.AddAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            crouch.AddBinding("<Keyboard>/c");
            jump = map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            aim = map.AddAction("Aim", InputActionType.Button, "<Mouse>/rightButton");
            fire = map.AddAction("Fire", InputActionType.Button, "<Mouse>/leftButton");
            arrowCount = map.AddAction("ArrowCount", InputActionType.Value, "<Mouse>/scroll/y");
            nextType = map.AddAction("NextArrowType", InputActionType.Button, "<Keyboard>/e");
            prevType = map.AddAction("PrevArrowType", InputActionType.Button, "<Keyboard>/q");
            restart = map.AddAction("Restart", InputActionType.Button, "<Keyboard>/r");
            help = map.AddAction("Help", InputActionType.Button, "<Keyboard>/f1");
            staminaToggle = map.AddAction("ToggleClimbStamina", InputActionType.Button, "<Keyboard>/f2");
            debugToggle = map.AddAction("ToggleDebug", InputActionType.Button, "<Keyboard>/f3");
            unlockCursor = map.AddAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
        }

        void OnEnable()
        {
            map.Enable();
            LockCursor(true);
        }

        void OnDisable()
        {
            map.Disable();
            LockCursor(false);
        }

        void OnDestroy()
        {
            map?.Dispose();
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (unlockCursor.WasPressedThisFrame()) LockCursor(false);

            bool swallowClick = false;
            if (!CursorLocked && fire.WasPressedThisFrame())
            {
                // First click back into the game window re-locks the cursor and is not a shot.
                LockCursor(true);
                swallowClick = true;
            }

            bool active = CursorLocked;

            Move = move.ReadValue<Vector2>();
            Look = active ? look.ReadValue<Vector2>() : Vector2.zero;
            SprintHeld = sprint.IsPressed();
            CrouchPressed = crouch.WasPressedThisFrame();
            JumpPressed = jump.WasPressedThisFrame();
            AimHeld = active && aim.IsPressed();
            FirePressed = active && !swallowClick && fire.WasPressedThisFrame();

            float scroll = arrowCount.ReadValue<float>();
            ArrowCountStep = scroll > 0.01f ? 1 : scroll < -0.01f ? -1 : 0;

            ArrowTypeStep = nextType.WasPressedThisFrame() ? 1 : prevType.WasPressedThisFrame() ? -1 : 0;
            RestartPressed = restart.WasPressedThisFrame();
            HelpPressed = help.WasPressedThisFrame();
            StaminaTogglePressed = staminaToggle.WasPressedThisFrame();
            DebugTogglePressed = debugToggle.WasPressedThisFrame();

            ForwardPressed = Move.y > 0.5f && previousMoveY <= 0.5f;
            BackPressed = Move.y < -0.5f && previousMoveY >= -0.5f;
            previousMoveY = Move.y;
        }
    }
}
