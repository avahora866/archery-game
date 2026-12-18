// Bow draw and recoil: aiming plays the draw clip in step with the bow's charge (her hands spread as
// it fills), full draw holds the overdraw pose, a shot plays the recoil, she draws the next arrow,
// and lowering the bow drops the upper body back to the legs' pose. The bow arm still lines up with
// the crosshair at full draw. Play mode; about 8 s.
using UnityEngine;
using UnityEditor;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-bow-draw.result");

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        foreach (var b in Object.FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
        var player = GameObject.Find("Player");
        var move = player.GetComponent<PlayerMovement>();
        var bow = player.GetComponent<BowController>();
        var anim = player.GetComponentInChildren<Animator>();
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        move.SetState(MovementState.Grounded); move.SetPosition(new Vector3(-42f, 0.05f, -67f));
        player.transform.rotation = Quaternion.identity;
        typeof(ThirdPersonCamera).GetProperty("Yaw").SetValue(cam, 0f);
        typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, 0f);

        const int Upper = 1;
        bool In(string state) => anim.GetCurrentAnimatorStateInfo(Upper).IsName(state) || (anim.IsInTransition(Upper) && anim.GetNextAnimatorStateInfo(Upper).IsName(state));
        float Hands() => Vector3.Distance(anim.GetBoneTransform(HumanBodyBones.LeftHand).position, anim.GetBoneTransform(HumanBodyBones.RightHand).position);

        var sb = new StringBuilder();
        int phase = 0; double t0 = EditorApplication.timeSinceStartup, phaseStart = t0;
        bool sawDraw = false, sawAimAtFull = false, sawRecoil = false, sawRedraw = false, sawEmpty = false;
        float handsLow = -1f, handsHigh = -1f, armOff = -1f;
        double fullAt = -1, firedAt = -1, releasedAt = -1;
        EditorApplication.CallbackFunction tick = null;
        void Finish()
        {
            sb.AppendLine((sawDraw ? "PASS " : "FAIL ") + "aiming plays the Draw state");
            bool spread = handsLow > 0f && handsHigh > 0f && handsHigh - handsLow > 0.2f;
            sb.AppendLine((spread ? "PASS " : "FAIL ") + string.Format("her hands spread as the charge fills ({0:F2} m apart at low charge, {1:F2} m near full)", handsLow, handsHigh));
            sb.AppendLine((sawAimAtFull ? "PASS " : "FAIL ") + "full draw holds the overdraw (Aim) pose");
            sb.AppendLine((armOff >= 0f && armOff < 15f ? "PASS " : "FAIL ") + string.Format("bow arm lines up with the crosshair at full draw ({0:F1} deg off)", armOff));
            sb.AppendLine((sawRecoil ? "PASS " : "FAIL ") + "a shot plays the Recoil state");
            sb.AppendLine((sawRedraw ? "PASS " : "FAIL ") + "after the recoil she draws the next arrow");
            sb.AppendLine((sawEmpty ? "PASS " : "FAIL ") + "lowering the bow drops the upper body pose");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.RemoveDevice(pad);
            EditorApplication.update -= tick;
            System.IO.File.WriteAllText(ResultPath, sb.ToString());
        }
        tick = () =>
        {
            double now = EditorApplication.timeSinceStartup, el = now - t0, inPhase = now - phaseStart;
            if (el > 12) { sb.AppendLine("FAIL timed out in phase " + phase); Finish(); return; }
            if (phase == 0) { InputSystem.QueueStateEvent(pad, new GamepadState()); if (el > 0.5) { phase = 1; phaseStart = now; } return; }

            var s = new GamepadState { leftTrigger = phase <= 3 ? 1f : 0f };
            if (phase == 1)
            {
                // Drawing: watch the Draw state and how far apart her hands get as the charge fills.
                if (In("Draw")) sawDraw = true;
                if (anim.GetCurrentAnimatorStateInfo(Upper).IsName("Draw") && !anim.IsInTransition(Upper))
                {
                    // First reading once the blend into the draw has finished (it covers the first ~0.15 s).
                    if (bow.Charge > 0.02f && bow.Charge < 0.4f && handsLow < 0f) handsLow = Hands();
                    if (bow.Charge > 0.8f && bow.Charge < 0.97f) handsHigh = Hands();
                }
                if (bow.Charge >= 1f && fullAt < 0) fullAt = now;
                if (fullAt > 0 && now - fullAt > 0.5)
                {
                    sawAimAtFull = anim.GetCurrentAnimatorStateInfo(Upper).IsName("Aim") && !anim.IsInTransition(Upper);
                    Vector3 arm = anim.GetBoneTransform(HumanBodyBones.LeftHand).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                    armOff = Vector3.Angle(arm, move.ViewCamera.AimRay.direction);
                    s.rightTrigger = 1f; firedAt = now; phase = 2; phaseStart = now;
                }
            }
            else if (phase == 2)
            {
                // Just fired: the recoil should start straight away.
                if (inPhase > 0.05) s.rightTrigger = 0f; else s.rightTrigger = 1f;
                if (In("Recoil")) sawRecoil = true;
                if (inPhase > 0.3) { phase = 3; phaseStart = now; }
            }
            else if (phase == 3)
            {
                // Next arrow: back into the draw (or straight to the hold if it fills quickly).
                if (anim.GetCurrentAnimatorStateInfo(Upper).IsName("Draw") || anim.GetCurrentAnimatorStateInfo(Upper).IsName("Aim")) sawRedraw = true;
                if (inPhase > 1.0) { phase = 4; phaseStart = now; releasedAt = now; }
            }
            else if (phase == 4)
            {
                // Bow lowered.
                if (anim.GetCurrentAnimatorStateInfo(Upper).IsName("Empty") && !anim.IsInTransition(Upper)) sawEmpty = true;
                if (sawEmpty || inPhase > 1.0) { Finish(); return; }
            }
            InputSystem.QueueStateEvent(pad, s);
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
