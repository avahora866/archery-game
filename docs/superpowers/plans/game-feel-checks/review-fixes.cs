// Review-fix check: far targets still take the crosshair, shake leaves the aim ray alone,
// trails and impact bursts render transparent. Play mode; results ~2 s later.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/Documents/Programming/archery-game/.superpowers/sdd/2026-12-18-game-feel-pass/checks/review-fixes.result";

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var bow = Object.FindFirstObjectByType<BowController>();
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        var player = GameObject.Find("Player");
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });

        // Pick a world object 55-90 m from the player to aim at.
        Vector3 p = player.transform.position + Vector3.up * 1.5f;
        var far = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)
            .Where(c => !c.isTrigger && ((1 << c.gameObject.layer) & GameLayers.PlayerArrowMask) != 0)
            .Where(c => { float d = Vector3.Distance(p, c.bounds.center); return d > 55f && d < 90f; })
            .Where(c => c.bounds.size.y > 2f && c.bounds.size.x > 2f)
            .OrderBy(c => Vector3.Distance(p, c.bounds.center))
            .FirstOrDefault();
        Check("found a far target", far != null, far != null ? far.name : "none");

        // Trail material on a fresh arrow.
        var type = Resources.LoadAll<ArrowType>("ArrowTypes").OrderBy(t => t.sortOrder).First();
        var a = Arrow.Spawn(type, new Vector3(-45f, 1.35f, -55f), new Vector3(0f, 0f, 40f), 10f, player, GameLayers.PlayerArrowMask);
        var trailMat = a.GetComponent<TrailRenderer>().sharedMaterial;
        Check("trail material is transparent", trailMat.renderQueue >= 3000, trailMat.shader.name + " q=" + trailMat.renderQueue);

        double start = EditorApplication.timeSinceStartup;
        int phase = 0;
        Vector3 rayBefore = Vector3.zero;
        float maxDrift = 0f, maxViewShake = 0f;
        float expected = 0f;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - start;
            if (phase == 0 && el > 0.3)
            {
                // Fire an impact straight at the wall and look at its burst in the same frame.
                var wall = GameObject.Find("Wall North").GetComponent<Collider>();
                Vector3 from = wall.bounds.center + Vector3.forward * -5f;
                ParticleSystemRenderer burst = null;
                if (wall.Raycast(new Ray(from, (wall.bounds.center - from).normalized), out RaycastHit wh, 20f))
                {
                    ImpactFx.Play(wh, (wall.bounds.center - from).normalized);
                    burst = Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None).FirstOrDefault();
                }
                Check("impact burst material is transparent", burst != null && burst.sharedMaterial.renderQueue >= 3000,
                    burst == null ? "no burst" : burst.sharedMaterial.shader.name + " q=" + burst.sharedMaterial.renderQueue);
                if (far != null)
                {
                    Vector3 eye = cam.transform.position;
                    Vector3 to = far.bounds.center - eye;
                    float horiz = new Vector2(to.x, to.z).magnitude;
                    typeof(ThirdPersonCamera).GetProperty("Yaw").SetValue(cam, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                    typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, -Mathf.Atan2(to.y, horiz) * Mathf.Rad2Deg);
                }
                phase = 1;
            }
            else if (phase == 1 && el > 1.0)
            {
                Ray r = cam.AimRay;
                bool reach = Physics.Raycast(r, out RaycastHit h, 500f, GameLayers.PlayerArrowMask, QueryTriggerInteraction.Ignore);
                expected = reach ? Vector3.Distance(player.transform.position, h.point) : 0f;
                Check("crosshair is on something past 45 m", reach && expected > 45f, reach ? h.collider.name + " " + expected.ToString("F0") + " m" : "miss");
                Check("far target counts as a hit", bow.AimHitSomething, "dist " + bow.AimDistance.ToString("F1"));
                rayBefore = cam.AimRay.direction;
                cam.AddShake(5f);
                phase = 2;
            }
            else if (phase == 2)
            {
                maxDrift = Mathf.Max(maxDrift, Vector3.Angle(rayBefore, cam.AimRay.direction));
                maxViewShake = Mathf.Max(maxViewShake, Vector3.Angle(cam.transform.forward, cam.AimRay.direction));
                if (el > 1.15)
                {
                    Check("shake leaves the aim ray alone", maxDrift < 0.05f, maxDrift.ToString("F2") + " deg");
                    Check("the view still shakes", maxViewShake > 0.5f, maxViewShake.ToString("F2") + " deg");
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    InputSystem.RemoveDevice(pad);
                    EditorApplication.update -= tick;
                    System.IO.File.WriteAllText(ResultPath, sb.ToString());
                    Debug.Log("REVIEW FIX CHECK\n" + sb);
                }
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
