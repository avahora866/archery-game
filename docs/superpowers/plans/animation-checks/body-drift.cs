// While moving, the character's body stays over the player's capsule instead of walking ahead of it
// and snapping back each step (clips imported with their forward travel baked into the pose).
// Checks standing walk, crouch walk and sprint. Run in Play mode; ~10 s.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-body-drift.result");

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        var player = GameObject.Find("Player");
        var move = player.GetComponent<PlayerMovement>();
        var anim = player.GetComponentInChildren<Animator>();
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");

        string[] names = { "walking", "crouch walking", "sprinting" };
        int mode = 0;
        double start = EditorApplication.timeSinceStartup;
        var offsets = new List<float>();
        bool toggled = false;

        GamepadState Stick(int m)
        {
            var s = new GamepadState { leftStick = new Vector2(0f, 1f) };
            return m == 2 ? s.WithButton(GamepadButton.LeftStick) : s;
        }
        InputSystem.QueueStateEvent(pad, Stick(0));

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - start;
            bool wantCrouch = mode == 1;
            // Toggle crouch with a press-release when the state is wrong.
            if (move.IsCrouching != wantCrouch && !toggled && el > 0.05) { InputSystem.QueueStateEvent(pad, Stick(mode).WithButton(GamepadButton.East)); toggled = true; }
            else if (toggled && el > 0.15 && el < 0.3) { InputSystem.QueueStateEvent(pad, Stick(mode)); }

            if (el > 1.3) offsets.Add(player.transform.InverseTransformPoint(hips.position).z);
            if (el < 3.0) return;

            float range = offsets.Max() - offsets.Min();
            bool rightState = move.IsCrouching == wantCrouch && (mode != 2 || move.IsSprinting);
            sb.AppendLine(((range < 0.4f && rightState) ? "PASS " : "FAIL ") + "body stays over the capsule while " + names[mode] +
                string.Format(" (hips swing {0:F2} m forward and back at {1:F1} m/s{2})", range, move.HorizontalSpeed, rightState ? "" : ", wrong movement state"));
            mode++; offsets.Clear(); toggled = false; start = EditorApplication.timeSinceStartup;
            if (mode < names.Length) { InputSystem.QueueStateEvent(pad, Stick(mode)); return; }

            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.RemoveDevice(pad);
            EditorApplication.update -= tick;
            System.IO.File.WriteAllText(ResultPath, sb.ToString());
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
