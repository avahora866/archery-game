// Task 2 check: surface classification, player-hit event, trails. Run in Play mode; results land 1 s later.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/Documents/Programming/archery-game/.superpowers/sdd/2026-12-18-game-feel-pass/checks/task2.result";

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        Collider Col(string path) => GameObject.Find(path).GetComponent<Collider>();
        Check("dummy body is wood", ImpactFx.Classify(GameObject.Find("Dummy 20m").GetComponentsInChildren<Collider>().First(c => c.name == "Body")) == SurfaceKind.Wood);
        Check("ground is ground", ImpactFx.Classify(Col("Ground")) == SurfaceKind.Ground);
        Check("wall is stone", ImpactFx.Classify(Col("Wall North")) == SurfaceKind.Stone);
        Check("guard is flesh", ImpactFx.Classify(Col("Courtyard guard")) == SurfaceKind.Flesh);
        Check("tower is wood", ImpactFx.Classify(Col("Tower SE")) == SurfaceKind.Wood);

        var type = Resources.LoadAll<ArrowType>("ArrowTypes").OrderBy(t => t.sortOrder).First();
        var player = GameObject.Find("Player");
        var archer = GameObject.Find("Tower archer");
        int events = 0; bool anyHeadshot = false;
        System.Action<PlayerHitInfo> onHit = info => { events++; anyHeadshot |= info.headshot; };
        Arrow.PlayerHit += onHit;

        var a1 = Arrow.Spawn(type, new Vector3(-45f, 1.35f, -55f), new Vector3(0f, 0f, 40f), 10f, player, GameLayers.PlayerArrowMask);
        var trail = a1.GetComponent<TrailRenderer>();
        Check("arrow has an emitting trail", trail != null && trail.emitting);
        double start = EditorApplication.timeSinceStartup;
        bool archerFired = false;
        int eventsAfterPlayer = -1;
        Arrow a2 = null;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - start;
            if (!archerFired && el > 0.5)
            {
                eventsAfterPlayer = events;
                Check("one player-hit event", events == 1, events.ToString());
                Check("body hit is not a headshot", !anyHeadshot);
                Check("stuck arrow stops its trail", a1 != null && a1.IsStuck && !a1.GetComponent<TrailRenderer>().emitting);
                a2 = Arrow.Spawn(type, new Vector3(-45f, 1.35f, -55f), new Vector3(0f, 0f, 40f), 10f, archer, GameLayers.EnemyArrowMask);
                archerFired = true;
            }
            else if (archerFired && el > 1.0)
            {
                EditorApplication.update -= tick;
                Arrow.PlayerHit -= onHit;
                Check("archer arrow stuck", a2 != null && a2.IsStuck);
                Check("archer hit raises no player event", events == eventsAfterPlayer, events.ToString());
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
                Debug.Log("TASK2 CHECK\n" + sb);
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
