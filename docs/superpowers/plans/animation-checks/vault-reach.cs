// Vaulting Low Wall 1 in the courtyard from the ways a player actually approaches it: jump from
// standing at several distances, jump while walking in (early and late), jump at an angle, and
// sprint into it without jumping. Every one should vault, with the Vault animation state playing. Guards are switched off. Play mode; ~25 s.
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-vault-reach.result");

    class Case { public string name; public float startDist; public float angle; public float jumpAt; public bool sprint; public bool walk; }

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        foreach (var b in Object.FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
        var player = GameObject.Find("Player");
        var move = player.GetComponent<PlayerMovement>();
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        var anim = player.GetComponentInChildren<Animator>();
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        const float wallFace = 11.8f, wallX = 10f; // Low Wall 1 spans x 7..13, its south face at z 11.8

        var cases = new List<Case>
        {
            new Case { name = "jump from standing, 0.6 m from the wall", startDist = 0.6f, jumpAt = 99f },
            new Case { name = "jump from standing, 1.0 m from the wall", startDist = 1.0f, jumpAt = 99f },
            new Case { name = "jump while walking in, at 1.0 m", startDist = 5f, jumpAt = 1.0f, walk = true },
            new Case { name = "jump while walking in, at 1.6 m (early)", startDist = 5f, jumpAt = 1.6f, walk = true },
            new Case { name = "jump while walking in, at 2.2 m (very early)", startDist = 5f, jumpAt = 2.2f, walk = true },
            new Case { name = "jump while walking in at 40 degrees, at 1.0 m", startDist = 5f, angle = 40f, jumpAt = 1.0f, walk = true },
            new Case { name = "jump while sprinting in, at 2.5 m (early)", startDist = 8f, jumpAt = 2.5f, walk = true, sprint = true },
            new Case { name = "sprint into it without jumping", startDist = 8f, jumpAt = -1f, walk = true, sprint = true },
            new Case { name = "jump while walking in, near the wall's end (x 12.6)", startDist = 5f, jumpAt = 1.0f, walk = true, angle = -1f },
        };

        var sb = new StringBuilder();
        int index = -1, phase = 0; double t0 = 0; bool vaulted = false, jumped = false, animated = false;
        Vector3 stick = Vector3.zero;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - t0;
            if (phase == 0)
            {
                index++;
                if (index >= cases.Count)
                {
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    InputSystem.RemoveDevice(pad);
                    EditorApplication.update -= tick;
                    System.IO.File.WriteAllText(ResultPath, sb.ToString());
                    return;
                }
                var c = cases[index];
                float a = c.angle > 0f ? c.angle : 0f;
                float x = c.angle < 0f ? 12.6f : wallX;
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Vector3 start = new Vector3(x, 0.05f, wallFace) - dir * (c.startDist + 0.3f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                move.SetState(MovementState.Grounded);
                move.SetPosition(start);
                player.transform.rotation = Quaternion.LookRotation(dir);
                typeof(ThirdPersonCamera).GetProperty("Yaw").SetValue(cam, a);
                stick = new Vector3(Mathf.Sin(0f), 0f, 1f);
                vaulted = false; jumped = false; animated = false; phase = 1; t0 = EditorApplication.timeSinceStartup;
                return;
            }
            var cs = cases[index];
            float dist = wallFace - (player.transform.position.z + 0.3f);
            if (cs.angle > 0f) dist /= Mathf.Cos(cs.angle * Mathf.Deg2Rad);
            if (phase == 1)
            {
                if (el < 0.4) return;
                phase = 2; t0 = EditorApplication.timeSinceStartup; return;
            }
            if (phase == 2)
            {
                var s = new GamepadState { leftStick = cs.walk ? new Vector2(0f, 1f) : Vector2.zero };
                if (cs.sprint && el < 0.1) s = s.WithButton(GamepadButton.LeftStick);
                bool press = !jumped && cs.jumpAt > 0f && dist <= cs.jumpAt;
                if (press) { s = s.WithButton(GamepadButton.South); jumped = true; }
                InputSystem.QueueStateEvent(pad, s);
                if (move.State == MovementState.Vaulting) vaulted = true;
                if (anim.GetCurrentAnimatorStateInfo(0).IsName("Vault") || anim.GetNextAnimatorStateInfo(0).IsName("Vault")) animated = true;
                bool over = player.transform.position.z > wallFace + 0.6f;
                if (el > 3.0 || (over && move.IsGrounded))
                {
                    bool ok = vaulted && animated;
                    sb.AppendLine((ok ? "PASS " : "FAIL ") + cs.name + (vaulted ? (animated ? "" : " (vaulted, but the Vault animation never played)") : " (ended " + (over ? "past the wall without vaulting" : "in front of the wall") + ", state " + move.State + ")"));
                    phase = 0;
                }
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
