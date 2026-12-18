// Task 4 check: hit-stop, hit marker, dummy wobble, restart safety. Run in Play mode; results land ~3 s later.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/Documents/Programming/archery-game/.superpowers/sdd/2026-12-18-game-feel-pass/checks/task4.result";

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var type = Resources.LoadAll<ArrowType>("ArrowTypes").OrderBy(t => t.sortOrder).First();
        GameObject Player() => GameObject.Find("Player");
        void Shoot(Vector3 from, Vector3 to) => Arrow.Spawn(type, from, (to - from).normalized * 40f, 10f, Player(), GameLayers.PlayerArrowMask);

        var hud = Object.FindFirstObjectByType<HUD>();
        var dummy30 = GameObject.Find("Dummy 30m").GetComponent<TargetDummy>();
        Quaternion rest = dummy30.visualRoot.localRotation;

        // Headshot on Dummy 10m (head at y 1.98).
        Shoot(new Vector3(-45f, 1.98f, -55f), new Vector3(-45f, 1.98f, -53f));
        double start = EditorApplication.timeSinceStartup;
        float minScale = 1f;
        bool sawMarker = false, sawHitStopFlag = false;
        int phase = 0;
        double mark = 0;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - start;
            minScale = Mathf.Min(minScale, Time.timeScale);
            sawHitStopFlag |= FeelDirector.InHitStop;
            if (hud != null) sawMarker |= hud.HitMarkerVisible;

            if (phase == 0 && el > 0.1)
            {
                var h = GameObject.Find("Dummy 20m").GetComponent<Health>();
                h.TakeDamage(new DamageInfo { amount = 5f, isDamageOverTime = true });
                phase = 1;
            }
            else if (phase == 1 && el > 0.45)
            {
                Check("headshot slows time", minScale < 0.5f, minScale.ToString("F2"));
                Check("hit-stop flag was set", sawHitStopFlag);
                Check("time back to normal", Time.timeScale == 1f, Time.timeScale.ToString("F2"));
                Check("hit marker showed", sawMarker);
                Check("hit marker gone after 0.25 s", hud != null && !hud.HitMarkerVisible);
                minScale = 1f; sawHitStopFlag = false;
                Shoot(new Vector3(-38f, 1.35f, -35f), new Vector3(-38f, 1.35f, -33f));
                mark = el; phase = 2;
            }
            else if (phase == 2 && el > mark + 0.15)
            {
                Check("body hit wobbles the dummy", Quaternion.Angle(dummy30.visualRoot.localRotation, rest) > 1f,
                    Quaternion.Angle(dummy30.visualRoot.localRotation, rest).ToString("F1"));
                phase = 3;
            }
            else if (phase == 3 && el > mark + 0.8)
            {
                Check("wobble settles", Quaternion.Angle(dummy30.visualRoot.localRotation, rest) < 1f,
                    Quaternion.Angle(dummy30.visualRoot.localRotation, rest).ToString("F1"));
                Check("body hit and poison tick cause no hit-stop", minScale == 1f && !sawHitStopFlag, minScale.ToString("F2"));
                Shoot(new Vector3(-45f, 1.98f, -55f), new Vector3(-45f, 1.98f, -53f));
                phase = 4;
            }
            else if (phase == 4 && Time.timeScale < 1f)
            {
                GameManager.Instance.Restart();
                mark = el; phase = 5;
            }
            else if (phase == 4 && el > mark + 2.0)
            {
                Check("second headshot slowed time before restart", false);
                phase = 6;
            }
            else if (phase == 5 && el > mark + 1.5)
            {
                Check("restart during hit-stop leaves time normal", Time.timeScale == 1f, Time.timeScale.ToString("F2"));
                phase = 6;
            }
            else if (phase == 6)
            {
                EditorApplication.update -= tick;
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
                Debug.Log("TASK4 CHECK\n" + sb);
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
