// Fire on release: letting go of aim (right mouse / LT) shoots the drawn arrow; a quick tap below
// the minimum charge lowers the bow without shooting; a shot at half draw is weaker than at full;
// and a shot made by letting go still plays the recoil before the bow comes down.
// Play mode; about 5 s.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-fire-on-release.result");

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        foreach (var b in Object.FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
        var player = GameObject.Find("Player");
        var move = player.GetComponent<PlayerMovement>();
        var bow = player.GetComponent<BowController>();
        var anim = player.GetComponentInChildren<Animator>();
        bool sawRecoil = false;
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        move.SetState(MovementState.Grounded); move.SetPosition(new Vector3(-42f, 0.05f, -67f));
        typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, 0f);
        bow.SetAmmo(bow.CurrentType, 20);
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var seen = new System.Collections.Generic.HashSet<Arrow>(Object.FindObjectsByType<Arrow>(FindObjectsSortMode.None));
        Arrow NewArrow()
        {
            var a = Object.FindObjectsByType<Arrow>(FindObjectsSortMode.None).FirstOrDefault(x => !seen.Contains(x));
            if (a != null) seen.Add(a);
            return a;
        }

        // Steps: (hold aim until this charge, or this many seconds for the tap), then let go and look.
        int step = 0; double stepStart = EditorApplication.timeSinceStartup; bool released = false; double releasedAt = 0;
        int ammoBefore = 0; float chargeAtRelease = 0f; float fullSpeed = -1f, halfSpeed = -1f;
        EditorApplication.CallbackFunction tick = null;
        void Finish()
        {
            InputSystem.QueueStateEvent(pad, new GamepadState()); InputSystem.RemoveDevice(pad);
            EditorApplication.update -= tick;
            System.IO.File.WriteAllText(ResultPath, sb.ToString());
        }
        tick = () =>
        {
            double now = EditorApplication.timeSinceStartup, inStep = now - stepStart;
            if (inStep > 6) { sb.AppendLine("FAIL timed out in step " + step); Finish(); return; }
            if (step == 0) { InputSystem.QueueStateEvent(pad, new GamepadState()); if (inStep > 0.6) { step = 1; stepStart = now; } return; }

            if (!released)
            {
                bool letGo = step == 1 ? bow.Charge >= 1f && inStep > 1.2   // full draw, held a moment
                           : step == 2 ? bow.Charge >= 0.45f                // half draw
                           : inStep > 0.05;                                // a tap
                if (letGo)
                {
                    ammoBefore = bow.GetAmmo(bow.CurrentType); chargeAtRelease = bow.Charge;
                    released = true; releasedAt = now;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    return;
                }
                InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
                return;
            }

            var up = anim.GetCurrentAnimatorStateInfo(1);
            if (up.IsName("Recoil") || (anim.IsInTransition(1) && anim.GetNextAnimatorStateInfo(1).IsName("Recoil"))) sawRecoil = true;
            if (now - releasedAt < 0.3) return;
            var shot = NewArrow();
            int used = ammoBefore - bow.GetAmmo(bow.CurrentType);
            float speed = shot != null ? shot.GetComponent<Rigidbody>().linearVelocity.magnitude : -1f;
            if (step == 1)
            {
                Check("letting go at full draw shoots an arrow", shot != null && used == 1, "arrows used " + used + ", charge " + chargeAtRelease.ToString("F2"));
                fullSpeed = speed;
                Check("letting go plays the recoil", sawRecoil);
            }
            else if (step == 2)
            {
                Check("letting go at half draw shoots an arrow", shot != null && used == 1, "arrows used " + used + ", charge " + chargeAtRelease.ToString("F2"));
                halfSpeed = speed;
                Check("a half-draw shot flies slower than a full one", halfSpeed > 0f && fullSpeed > 0f && halfSpeed < fullSpeed * 0.9f,
                      halfSpeed.ToString("F1") + " vs " + fullSpeed.ToString("F1") + " m/s");
            }
            else
            {
                Check("a quick tap of aim doesn't shoot", shot == null && used == 0, "arrows used " + used + ", charge " + chargeAtRelease.ToString("F2"));
                Check("the bow is lowered afterwards", !bow.IsAiming);
                Finish(); return;
            }
            step++; stepStart = now; released = false;
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
