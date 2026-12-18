using UnityEngine;
using UnityEngine.InputSystem;

namespace Hollowstring
{
    /// <summary>
    /// All player input, built on the Input System. Actions are created in code so they are
    /// rebindable. Keyboard and mouse and a gamepad work side by side; the mouse-only actions
    /// (look, aim, fire) are kept separate from the gamepad ones so that only the mouse waits
    /// for the cursor to be locked.
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        InputActionMap map;
        InputAction move, look, sprint, crouch, jump, roll, aim, fire, arrowCount, nextType, prevType, restart, help, staminaToggle, debugToggle, unlockCursor;
        InputAction padMove, padLook, padSprint, padAim, padFire, padArrowUp, padArrowDown, padAny;

        public Vector2 Move { get; private set; }
        /// <summary>Mouse delta this frame, in pixels.</summary>
        public Vector2 Look { get; private set; }
        /// <summary>Right stick, -1..1 per axis. The camera turns it into degrees per second.</summary>
        public Vector2 LookStick { get; private set; }
        /// <summary>True when the gamepad was the last device used, for on-screen prompts.</summary>
        public bool UsingGamepad { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchPressed { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool RollPressed { get; private set; }
        public bool AimHeld { get; private set; }
        public bool FirePressed { get; private set; }
        /// <summary>Aim (right mouse / LT) was let go this frame: that looses the drawn arrow.</summary>
        public bool AimReleased { get; private set; }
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
        bool padSprintToggled;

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
            roll = map.AddAction("Roll", InputActionType.Button, "<Keyboard>/leftAlt");
            roll.AddBinding("<Keyboard>/v");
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

            // ---- Gamepad. Sticks get the Input System's default dead zone.
            padMove = map.AddAction("PadMove", InputActionType.Value, "<Gamepad>/leftStick");
            padLook = map.AddAction("PadLook", InputActionType.Value, "<Gamepad>/rightStick");
            padSprint = map.AddAction("PadSprint", InputActionType.Button, "<Gamepad>/leftStickPress");
            padAim = map.AddAction("PadAim", InputActionType.Button, "<Gamepad>/leftTrigger");
            padFire = map.AddAction("PadFire", InputActionType.Button, "<Gamepad>/rightTrigger");
            padArrowUp = map.AddAction("PadArrowCountUp", InputActionType.Button, "<Gamepad>/dpad/up");
            padArrowDown = map.AddAction("PadArrowCountDown", InputActionType.Button, "<Gamepad>/dpad/down");
            crouch.AddBinding("<Gamepad>/buttonEast");
            jump.AddBinding("<Gamepad>/buttonSouth");
            roll.AddBinding("<Gamepad>/buttonWest");
            nextType.AddBinding("<Gamepad>/rightShoulder");
            nextType.AddBinding("<Gamepad>/dpad/right");
            prevType.AddBinding("<Gamepad>/leftShoulder");
            prevType.AddBinding("<Gamepad>/dpad/left");
            restart.AddBinding("<Gamepad>/select");
            help.AddBinding("<Gamepad>/start");

            // Any face button, only used to notice the gamepad is being used.
            padAny = map.AddAction("PadAny", InputActionType.PassThrough);
            foreach (var b in new[] { "buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder", "start", "select", "dpad" })
                padAny.AddBinding("<Gamepad>/" + b);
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

            Vector2 keyMove = move.ReadValue<Vector2>();
            Vector2 stickMove = padMove.ReadValue<Vector2>();
            Vector2 mouse = look.ReadValue<Vector2>();
            Vector2 stickLook = padLook.ReadValue<Vector2>();

            // Track the last device used so prompts can show the right buttons.
            if (stickMove.sqrMagnitude > 0.09f || stickLook.sqrMagnitude > 0.09f || padAny.WasPressedThisFrame() ||
                padAim.IsPressed() || padFire.IsPressed())
                UsingGamepad = true;
            else if (keyMove.sqrMagnitude > 0f || mouse.sqrMagnitude > 4f || aim.IsPressed() || fire.IsPressed() || sprint.IsPressed())
                UsingGamepad = false;

            Move = Vector2.ClampMagnitude(keyMove + stickMove, 1f);
            Look = active ? mouse : Vector2.zero;
            LookStick = stickLook;

            // Click the left stick to sprint; it stays on until the stick is released.
            if (padSprint.WasPressedThisFrame()) padSprintToggled = !padSprintToggled;
            if (stickMove.sqrMagnitude < 0.04f) padSprintToggled = false;
            SprintHeld = sprint.IsPressed() || padSprintToggled;

            CrouchPressed = crouch.WasPressedThisFrame();
            JumpPressed = jump.WasPressedThisFrame();
            RollPressed = roll.WasPressedThisFrame();
            AimHeld = (active && aim.IsPressed()) || padAim.IsPressed();
            FirePressed = (active && !swallowClick && fire.WasPressedThisFrame()) || padFire.WasPressedThisFrame();
            AimReleased = (active && aim.WasReleasedThisFrame()) || padAim.WasReleasedThisFrame();

            float scroll = arrowCount.ReadValue<float>();
            ArrowCountStep = scroll > 0.01f ? 1 : scroll < -0.01f ? -1 : 0;
            if (padArrowUp.WasPressedThisFrame()) ArrowCountStep = 1;
            else if (padArrowDown.WasPressedThisFrame()) ArrowCountStep = -1;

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
