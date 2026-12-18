// Task 5 check: tension follows detection, sting on being spotted with a cooldown. Play mode; results ~4 s later.
using UnityEngine;
using UnityEditor;
using System.Text;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/Documents/Programming/archery-game/.superpowers/sdd/2026-12-18-game-feel-pass/checks/task5.result";

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var audio = Object.FindFirstObjectByType<StealthAudio>();
        var courtyard = GameObject.Find("Courtyard guard").GetComponent<EnemyPerception>();
        var wall = GameObject.Find("Wall guard").GetComponent<EnemyPerception>();
        Check("stealth audio exists", audio != null);
        Check("starts with no stings", audio != null && audio.StingCount == 0);
        double start = EditorApplication.timeSinceStartup;
        int phase = 0;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - start;
            if (audio == null) { phase = 9; }
            if (phase == 0)
            {
                courtyard.Meter = 0.6f;
                if (el > 1.0)
                {
                    Check("tension rises with the meter", audio.TensionLevel > 0.4f, audio.TensionLevel.ToString("F2"));
                    Check("tension is audible", audio.TensionVolume > 0.2f, audio.TensionVolume.ToString("F2"));
                    phase = 1;
                }
            }
            else if (phase == 1)
            {
                courtyard.Meter = 0f;
                if (el > 3.0)
                {
                    Check("tension fades when the meter empties", audio.TensionVolume < 0.02f, audio.TensionVolume.ToString("F3"));
                    courtyard.Meter = 2f; // above 1, so one frame of decay still leaves it full
                    phase = 2;
                }
            }
            else if (phase == 2 && el > 3.4)
            {
                Check("spotted sting plays once", audio.StingCount == 1, audio.StingCount.ToString());
                wall.Meter = 2f;
                phase = 3;
            }
            else if (phase == 3 && el > 3.8)
            {
                Check("second alert within 4 s has no sting", audio.StingCount == 1, audio.StingCount.ToString());
                phase = 9;
            }
            if (phase == 9)
            {
                EditorApplication.update -= tick;
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
                Debug.Log("TASK5 CHECK\n" + sb);
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
