// Ladders and ropes: walk into each one, climb to the top and step off onto what it leads to,
// with the Ladder or Rope clip playing on the way, the body facing the ladder or rope, and the
// clip rising about as fast as she does, her feet level with where she is (not floating), and on ropes her hands on the rope; climb back down the scaffold ladder from its
// top; and grab the scaffold rope by jumping into it. Guards are switched off. Play mode; ~30 s.
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-ladders-ropes.result");

    class Case
    {
        public string name; public Vector3 start; public float yaw; public bool teleport = true;
        public float jumpAfter = -1f;   // seconds after the stick goes forward, or -1
        public float duration;          // seconds to hold the stick
        public float stickY = 1f;
        public MovementState expectState; public string expectClip;
        public float endY = float.NaN;  // feet height expected at the end (on the ground there)
    }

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

        var cases = new List<Case>
        {
            new Case { name = "scaffold ladder: walk in, climb up onto the platform", start = new Vector3(-38f, 0.05f, -68f), yaw = 90f, duration = 6f, expectState = MovementState.Ladder, expectClip = "Ladder", endY = 4f },
            new Case { name = "scaffold ladder: walk off the top, climb back down", teleport = false, yaw = 90f, stickY = -1f, duration = 7f, expectState = MovementState.Ladder, expectClip = "Ladder", endY = 0f },
            new Case { name = "scaffold rope: walk in, climb up onto the platform", start = new Vector3(-30.5f, 0.05f, -69.2f), yaw = 270f, duration = 8f, expectState = MovementState.Rope, expectClip = "Rope", endY = 4f },
            new Case { name = "scaffold rope: jump into it", start = new Vector3(-29.3f, 0.05f, -69.2f), yaw = 270f, jumpAfter = 0.25f, duration = 1.8f, stickY = 1f, expectState = MovementState.Rope, expectClip = "Rope" },
            new Case { name = "keep ladder: up onto the keep roof", start = new Vector3(21f, 0.05f, 19.5f), yaw = 0f, duration = 8f, expectState = MovementState.Ladder, expectClip = "Ladder", endY = 5f },
            new Case { name = "tower rope: up onto the north-west tower", start = new Vector3(-0.5f, 0.05f, 42.2f), yaw = 90f, duration = 18f, expectState = MovementState.Rope, expectClip = "Rope", endY = 10f },
        };

        var sb = new StringBuilder();
        int index = -1, phase = 0; double t0 = 0; bool sawState = false, sawClip = false, jumped = false, released = false;
        float worstFacing = 0f, paceSum = 0f, handSum = 0f, footSum = 0f; int paceCount = 0, handCount = 0, footCount = 0;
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
                InputSystem.QueueStateEvent(pad, new GamepadState());
                if (c.teleport)
                {
                    move.SetState(MovementState.Grounded);
                    move.SetPosition(c.start);
                    player.transform.rotation = Quaternion.Euler(0f, c.yaw, 0f);
                }
                typeof(ThirdPersonCamera).GetProperty("Yaw").SetValue(cam, c.yaw);
                sawState = sawClip = jumped = released = false; worstFacing = 0f; paceSum = 0f; paceCount = 0; handSum = 0f; handCount = 0; footSum = 0f; footCount = 0; phase = 1; t0 = EditorApplication.timeSinceStartup;
                return;
            }
            var cs = cases[index];
            if (phase == 1) { if (el < 0.5) return; phase = 2; t0 = EditorApplication.timeSinceStartup; return; }

            // Once off the ladder or rope at the other end, let go of the stick and stay put.
            if (sawState && move.IsGrounded) released = true;
            var s = new GamepadState { leftStick = released ? Vector2.zero : new Vector2(0f, cs.stickY) };
            if (cs.jumpAfter >= 0f && !jumped && el >= cs.jumpAfter) { s = s.WithButton(GamepadButton.South); jumped = true; }
            InputSystem.QueueStateEvent(pad, s);
            if (move.State == cs.expectState) sawState = true;
            var playing = anim.GetCurrentAnimatorClipInfo(0).FirstOrDefault(i => i.clip.name == cs.expectClip && i.weight > 0.5f);
            if (playing.clip != null)
            {
                sawClip = true;
                // Body facing: shoulders square to the way the root faces (the ladder or rope).
                Vector3 across = anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                Vector3 body = Vector3.Cross(across, Vector3.up); body.y = 0f;
                Vector3 root = player.transform.forward; root.y = 0f;
                if (!anim.IsInTransition(0)) worstFacing = Mathf.Max(worstFacing, Vector3.Angle(body, root));
                // Pace: how fast the clip rises at its current speed, against how fast she climbs.
                float climb = Mathf.Abs(move.Velocity.y);
                // Hands on the rope: how far the wrists are from the rope's line, across the floor.
                var line = player.GetComponent<ClimbController>().CurrentLine;
                if (line != null && line.kind == ClimbLine.Kind.Rope && !anim.IsInTransition(0))
                {
                    foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                    {
                        Vector3 d = anim.GetBoneTransform(bone).position - line.bottom; d.y = 0f;
                        handSum += d.magnitude; handCount++;
                    }
                }
                // Floating: how high her lower foot sits above where the game has her.
                if (move.State == cs.expectState && !anim.IsInTransition(0))
                {
                    float lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, rf = anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y;
                    footSum += Mathf.Min(lf, rf) - player.transform.position.y; footCount++;
                }
                if (climb > 0.3f && move.State == cs.expectState && !anim.IsInTransition(0))
                {
                    float clipRise = Mathf.Abs(playing.clip.averageSpeed.y) * anim.GetCurrentAnimatorStateInfo(0).speed * anim.GetCurrentAnimatorStateInfo(0).speedMultiplier;
                    paceSum += clipRise / climb; paceCount++;
                }
            }
            if (el < cs.duration) return;

            bool endOk = float.IsNaN(cs.endY) || (move.IsGrounded && Mathf.Abs(player.transform.position.y - cs.endY) < 0.3f);
            float pace = paceCount > 0 ? paceSum / paceCount : 0f;
            bool facingOk = worstFacing < 30f, paceOk = paceCount == 0 || (pace > 0.8f && pace < 1.25f);
            float hands = handCount > 0 ? handSum / handCount : 0f;
            bool handsOk = handCount == 0 || hands < 0.12f;
            float feet = footCount > 0 ? footSum / footCount : 0f;
            bool feetOk = footCount == 0 || Mathf.Abs(feet) < 0.25f;
            bool ok = sawState && sawClip && endOk && facingOk && paceOk && handsOk && feetOk;
            sb.AppendLine((ok ? "PASS " : "FAIL ") + cs.name + string.Format(" (grabbed {0}, {1} clip {2}, ended {3} at height {4:F2}, body up to {5:F0} deg off, clip rises at {6:F2}x her speed{7}, lower foot {8:F2} m above her)",
                sawState ? "yes" : "no", cs.expectClip, sawClip ? "played" : "not seen", move.State, player.transform.position.y, worstFacing, pace, handCount > 0 ? string.Format(", hands {0:F2} m from the rope", hands) : "", feet));
            InputSystem.QueueStateEvent(pad, new GamepadState());
            phase = 0;
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
