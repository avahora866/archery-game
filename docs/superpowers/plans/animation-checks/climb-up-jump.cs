// Climbing up onto boxes: jump at a crate too tall to vault (Step Crate 1, Keep Crate Low) and she
// climbs onto it with the ClimbUp animation, ending stood on top, without floating (her hips no
// higher above her than about standing height). Pulling up off the top of the
// scaffold ladder plays ClimbUp too. A standing jump peaks at about 1.5 m. Play mode; ~15 s.
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-climb-up.result");

    class Case { public string name; public Vector3 start; public float yaw; public float jumpWhenWithin; public Vector3 face; public float topY; public float duration = 3f; }

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        foreach (var b in Object.FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
        var player = GameObject.Find("Player");
        var move = player.GetComponent<PlayerMovement>();
        var anim = player.GetComponentInChildren<Animator>();
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        var sb = new StringBuilder();

        var cases = new List<Case>
        {
            new Case { name = "Step Crate 1 (1.4 m): jump at it while walking", start = new Vector3(10f, 0.05f, -6f), yaw = 0f, face = new Vector3(10f, 0f, -2.4f), jumpWhenWithin = 1.0f, topY = 1.4f },
            new Case { name = "Keep Crate Low (1.4 m): jump at it while walking", start = new Vector3(38f, 0.05f, 25f), yaw = 270f, face = new Vector3(34.6f, 0f, 25f), jumpWhenWithin = 1.0f, topY = 1.4f },
            new Case { name = "scaffold ladder: pull up off the top", start = new Vector3(-38f, 0.05f, -68f), yaw = 90f, face = new Vector3(-36.55f, 0f, -68f), jumpWhenWithin = -1f, topY = 4f, duration = 6f },
        };

        int index = -1, phase = 0; double t0 = 0; bool jumped = false, climbUp = false; float hipSum = 0f; int hipCount = 0;
        float peak = 0f, baseY = 0f;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - t0;
            if (phase == 0)
            {
                index++;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                if (index >= cases.Count)
                {
                    // Standing jump on open ground.
                    move.SetState(MovementState.Grounded); move.SetPosition(new Vector3(-42f, 0.05f, -60f));
                    phase = 10; t0 = EditorApplication.timeSinceStartup; return;
                }
                var c = cases[index];
                move.SetState(MovementState.Grounded); move.SetPosition(c.start);
                player.transform.rotation = Quaternion.Euler(0f, c.yaw, 0f);
                typeof(ThirdPersonCamera).GetProperty("Yaw").SetValue(cam, c.yaw);
                jumped = climbUp = false; hipSum = 0f; hipCount = 0; phase = 1; t0 = EditorApplication.timeSinceStartup; return;
            }
            if (phase == 1) { if (el < 0.4) return; phase = 2; t0 = EditorApplication.timeSinceStartup; return; }
            if (phase == 2)
            {
                var cs = cases[index];
                Vector3 toFace = cs.face - player.transform.position; toFace.y = 0f;
                float dist = toFace.magnitude - 0.3f;
                var s = new GamepadState { leftStick = new Vector2(0f, 1f) };
                if (!jumped && cs.jumpWhenWithin > 0f && dist <= cs.jumpWhenWithin) { s = s.WithButton(GamepadButton.South); jumped = true; }
                bool done = move.IsGrounded && player.transform.position.y > cs.topY - 0.3f;
                if (done) s = new GamepadState();
                InputSystem.QueueStateEvent(pad, s);
                if (anim.GetCurrentAnimatorStateInfo(0).IsName("ClimbUp") || anim.GetNextAnimatorStateInfo(0).IsName("ClimbUp")) climbUp = true;
                if (anim.GetCurrentAnimatorStateInfo(0).IsName("ClimbUp") && !anim.IsInTransition(0))
                {
                    hipSum += anim.GetBoneTransform(HumanBodyBones.Hips).position.y - player.transform.position.y; hipCount++;
                }
                if (el < cs.duration && !(done && el > 1.2)) return;
                bool onTop = move.IsGrounded && Mathf.Abs(player.transform.position.y - cs.topY) < 0.3f;
                float hips = hipCount > 0 ? hipSum / hipCount : 0f;
                bool notFloating = hipCount > 0 && hips < 1.15f;   // standing hips are about 0.98 m
                sb.AppendLine((climbUp && onTop && notFloating ? "PASS " : "FAIL ") + cs.name + string.Format(" (ClimbUp animation {0}, ended {1} at height {2:F2}, hips {3:F2} m above her while climbing up)", climbUp ? "played" : "never played", move.State, player.transform.position.y, hips));
                phase = 0; return;
            }
            if (phase == 10)
            {
                if (el < 0.5) return;
                baseY = player.transform.position.y; peak = baseY;
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                phase = 11; t0 = EditorApplication.timeSinceStartup; return;
            }
            if (phase == 11)
            {
                if (el > 0.1) InputSystem.QueueStateEvent(pad, new GamepadState());
                peak = Mathf.Max(peak, player.transform.position.y);
                if (el < 1.5) return;
                float h = peak - baseY;
                sb.AppendLine((h > 1.35f && h < 1.65f ? "PASS " : "FAIL ") + "standing jump peaks at about 1.5 m (" + h.ToString("F2") + " m)");
                InputSystem.RemoveDevice(pad);
                EditorApplication.update -= tick;
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
