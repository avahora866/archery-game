// Task 3 check: bow draw sound and the sky-aim fallback. Run in Play mode; results land ~2 s later.
using UnityEngine;
using UnityEditor;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/Documents/Programming/archery-game/.superpowers/sdd/2026-12-18-game-feel-pass/checks/task3.result";

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        var bow = Object.FindFirstObjectByType<BowController>();
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        Check("fallback distance is 40", Mathf.Approximately(bow.aimFallbackDistance, 40f));

        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
        double start = EditorApplication.timeSinceStartup;
        int phase = 0;
        int savedAmmo = 0;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - start;
            if (phase == 0 && el > 0.6)
            {
                Check("draw sound plays while drawing", bow.IsDrawing && bow.DrawSoundPlaying, "drawing=" + bow.IsDrawing);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                phase = 1;
            }
            else if (phase == 1 && el > 0.75)
            {
                Check("draw sound stops when the draw is cancelled", !bow.DrawSoundPlaying);
                savedAmmo = bow.GetAmmo(bow.CurrentType);
                bow.SetAmmo(bow.CurrentType, 0);
                InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
                phase = 2;
            }
            else if (phase == 2 && el > 1.4)
            {
                Check("no draw sound with no ammo", bow.IsAiming && !bow.DrawSoundPlaying, "aiming=" + bow.IsAiming);
                typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, -30f);
                phase = 3;
            }
            else if (phase == 3 && el > 1.7)
            {
                Check("sky aim hits nothing", !bow.AimHitSomething);
                Check("sky aim falls back to about 40 m", bow.AimDistance > 39f && bow.AimDistance < 45f, bow.AimDistance.ToString("F1"));
                bow.SetAmmo(bow.CurrentType, savedAmmo);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                InputSystem.RemoveDevice(pad);
                EditorApplication.update -= tick;
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
                Debug.Log("TASK3 CHECK\n" + sb);
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
