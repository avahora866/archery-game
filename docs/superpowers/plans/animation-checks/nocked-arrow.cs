// While drawing, an arrow sits on the string: nock at the draw (right) hand, shaft past the bow's
// grip, tipped in the arrow type's colour. A shot leaves from that arrow's tip. Play mode; ~3 s.
// Also saves a picture of the draw to the temp folder (hollowstring-nocked-arrow.png).
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-nocked-arrow.result");

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));
        var player = GameObject.Find("Player");
        var anim = player.GetComponentInChildren<Animator>();
        var nocked = player.GetComponent<HandNockedArrow>();
        var bow = player.GetComponent<BowController>();
        var grip = player.GetComponentsInChildren<WeaponAttachment>(true).First().transform;
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, 0f);
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        Check("the player has a nocked arrow", nocked != null);
        if (nocked == null) { System.IO.File.WriteAllText(ResultPath, sb.ToString()); return; }

        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
        double t0 = EditorApplication.timeSinceStartup; int phase = 0; Vector3 muzzleAtShot = Vector3.zero;
        var before = new System.Collections.Generic.HashSet<Arrow>();
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            double el = EditorApplication.timeSinceStartup - t0;
            if (phase == 0)
            {
                if (el < 1.0) return;
                var arrow = nocked.ShownArrow;
                Check("an arrow shows on the bow while drawing", arrow != null);
                if (arrow != null)
                {
                    Vector3 tip = arrow.position, dir = arrow.forward, nock = tip - dir * Arrow.Length;
                    Vector3 rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand).position;
                    Check("its nock is at the draw hand", Vector3.Distance(nock, rightHand) < 0.15f, Vector3.Distance(nock, rightHand).ToString("F2") + " m");
                    Vector3 g = grip.position - nock;
                    float off = Vector3.Cross(dir, g).magnitude;
                    Check("its shaft passes the bow's grip", off < 0.1f && Vector3.Dot(g, dir) > 0f, off.ToString("F2") + " m off the line");
                    var head = arrow.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Head");
                    Check("its tip has the arrow type's colour", head != null && (head.sharedMaterial.color - bow.CurrentType.color).maxColorComponent < 0.05f);
                    Check("shots start from its tip", Vector3.Distance(bow.muzzle.position, tip) < 0.01f);

                    // A picture from the side and a little in front.
                    var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>();
                    Vector3 focus = (tip + nock) * 0.5f;
                    go.transform.position = focus + player.transform.forward * 1.4f + player.transform.right * 1.2f + Vector3.up * 0.2f;
                    go.transform.LookAt(focus); c.fieldOfView = 45f;
                    var rt = new RenderTexture(640, 480, 24); c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
                    var tex = new Texture2D(640, 480, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); tex.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-nocked-arrow.png"), tex.EncodeToPNG());
                    RenderTexture.active = null; Object.DestroyImmediate(go); Object.DestroyImmediate(rt);
                }
                foreach (var a in Object.FindObjectsByType<Arrow>(FindObjectsSortMode.None)) before.Add(a);
                muzzleAtShot = bow.muzzle.position;
                InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f, rightTrigger = 1f });
                phase = 1; return;
            }
            if (phase == 1)
            {
                var shot = Object.FindObjectsByType<Arrow>(FindObjectsSortMode.None).FirstOrDefault(a => !before.Contains(a));
                if (shot == null && el < 1.5) return;
                if (shot != null)
                {
                    // It has already flown a little: check it is on the line out of the muzzle.
                    Vector3 fromMuzzle = shot.transform.position - muzzleAtShot;
                    float off = Vector3.Cross(shot.transform.forward, fromMuzzle).magnitude;
                    Check("the shot flies out from the bow", off < 0.25f && Vector3.Dot(fromMuzzle, shot.transform.forward) > -0.1f, off.ToString("F2") + " m off the muzzle line");
                }
                else Check("the shot flies out from the bow", false, "no arrow fired");
                InputSystem.QueueStateEvent(pad, new GamepadState());
                InputSystem.RemoveDevice(pad);
                EditorApplication.update -= tick;
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
            }
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
