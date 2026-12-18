// Roll: pressing roll (gamepad X / Square here; Left Alt or V on keyboard) while moving rolls about
// 4 m in the move direction in about 0.7 s, plays the Roll clip, blocks aiming while it lasts, and
// can't be started in the air. With no stick input the roll goes the way the character faces.
// Run in Play mode with the player standing on open ground; ~6 s.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-roll.result");

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var player = GameObject.Find("Player");
        var move = player.GetComponent<PlayerMovement>();
        var anim = player.GetComponentInChildren<Animator>();
        var rolling = typeof(PlayerMovement).GetProperty("IsRolling");
        if (rolling == null) { System.IO.File.WriteAllText(ResultPath, "FAIL PlayerMovement has no IsRolling\n"); return; }
        bool IsRolling() => (bool)rolling.GetValue(move);
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");

        // Face +X, then roll sideways (stick left in camera space) with no aim.
        Vector3 start = Vector3.zero; Vector3 rollDir = Vector3.zero;
        double t0 = EditorApplication.timeSinceStartup; int phase = 0;
        bool sawRollClip = false, aimBlocked = true; double rollStart = 0, rollEnd = 0;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - t0;
            switch (phase)
            {
                case 0: // settle
                    if (el < 0.5) return;
                    start = player.transform.position;
                    InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f) }.WithButton(GamepadButton.West));
                    phase = 1; return;
                case 1: // press registered: rolling, aim held to prove it's blocked
                    if (el < 0.6) return;
                    InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(1f, 0f), leftTrigger = 1f });
                    rollStart = el; phase = 2; return;
                case 2:
                    if (IsRolling())
                    {
                        if (rollDir == Vector3.zero && move.HorizontalSpeed > 1f) rollDir = new Vector3(move.Velocity.x, 0f, move.Velocity.z).normalized;
                        sawRollClip |= anim.GetCurrentAnimatorClipInfo(0).Any(c => c.clip.name == "Roll" && c.weight > 0.5f);
                        aimBlocked &= !move.AimMode;
                        return;
                    }
                    rollEnd = el;
                    Vector3 travel = player.transform.position - start; travel.y = 0f;
                    Check("roll starts on the button", rollEnd - rollStart > 0.3);
                    Check("roll lasts about 0.7 s", rollEnd - rollStart > 0.5 && rollEnd - rollStart < 0.9, (rollEnd - rollStart + 0.1).ToString("F2") + " s");
                    Check("roll covers about 4 m", travel.magnitude > 3.2f && travel.magnitude < 5f, travel.magnitude.ToString("F2") + " m");
                    var camYaw = Object.FindFirstObjectByType<ThirdPersonCamera>().Yaw;
                    Vector3 expected = Quaternion.Euler(0f, camYaw, 0f) * Vector3.right;
                    Check("roll goes the way the stick points", Vector3.Angle(rollDir, expected) < 20f, Vector3.Angle(rollDir, expected).ToString("F0") + " deg off");
                    Check("Roll clip plays", sawRollClip);
                    Check("can't aim while rolling", aimBlocked);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    t0 = EditorApplication.timeSinceStartup; phase = 3; return;
                case 3: // in the air: jump, then press roll at the top
                    if (el < 0.4) return;
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                    phase = 4; return;
                case 4:
                    if (el < 0.6) return;
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    phase = 5; return;
                case 5:
                    if (el < 0.75) return;
                    Check("no roll in the air", !IsRolling() && move.State == MovementState.Airborne, "state " + move.State);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    t0 = EditorApplication.timeSinceStartup; phase = 6; return;
                case 6: // standing still: roll goes forward
                    if (el < 1.2) return;
                    start = player.transform.position;
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    phase = 7; return;
                case 7:
                    if (el < 1.3) return;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    phase = 8; return;
                case 8:
                    if (el < 2.3) return;
                    Vector3 d = player.transform.position - start; d.y = 0f;
                    Check("roll with no input goes forward", d.magnitude > 3f && Vector3.Angle(d, player.transform.forward) < 20f, d.magnitude.ToString("F2") + " m");
                    InputSystem.RemoveDevice(pad);
                    EditorApplication.update -= tick;
                    System.IO.File.WriteAllText(ResultPath, sb.ToString());
                    return;
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
