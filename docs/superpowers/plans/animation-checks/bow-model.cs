// With a bow model in Assets/Hollowstring/Models/Bow, the bow in the player's hand, the guards'
// bows and every arrow use it: the bow about 1.44 m tall with its string behind the grip, and each
// arrow 0.8 m long, point at its front, tip tinted the arrow type's colour. Run in Play mode.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static Bounds LocalBounds(Transform root, System.Func<Renderer, bool> which)
    {
        var b = new Bounds(); bool first = true;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true).Where(which))
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            foreach (var v in mesh.vertices)
            {
                Vector3 p = root.InverseTransformPoint(r.transform.TransformPoint(v));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    static bool HasMesh(Transform root, string name) =>
        root.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh != null && f.sharedMesh.name == name);

    public void Execute(ExecutionResult result)
    {
        // Run once the game has played a few frames with the editor in the background allowed
        // (Application.runInBackground = true), or the hand attachment hasn't placed the bow yet.
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        Check("bow model prefab built", Resources.Load<GameObject>("BowModel") != null);
        Check("arrow model prefab built", Resources.Load<GameObject>("ArrowModel") != null);

        var player = GameObject.Find("Player");
        var anim = player.GetComponentInChildren<Animator>();
        var handBow = player.GetComponentsInChildren<WeaponAttachment>(true).FirstOrDefault(w => w.kind == WeaponAttachment.Kind.Bow);
        Check("player holds a bow", handBow != null);
        if (handBow != null)
        {
            var t = handBow.transform;
            Check("player's bow is the model", HasMesh(t, "limb"));
            var all = LocalBounds(t, r => true);
            Check("bow is about 1.44 m tall", Mathf.Abs(all.size.y - 1.44f) < 0.15f, all.size.y.ToString("F2") + " m");
            var str = LocalBounds(t, r => r.GetComponent<MeshFilter>().sharedMesh.name == "string1");
            Check("string sits behind the grip", str.center.z < -0.05f, str.center.z.ToString("F2") + " m");
            Check("bow is in the left hand", Vector3.Distance(t.position, anim.GetBoneTransform(HumanBodyBones.LeftHand).position) < 0.35f);
        }

        var guardBows = Object.FindObjectsByType<WeaponAttachment>(FindObjectsSortMode.None).Where(w => w.kind == WeaponAttachment.Kind.Bow && w.transform.root != player.transform).ToList();
        Check("guard archers carry the model bow", guardBows.Count > 0 && guardBows.All(w => HasMesh(w.transform, "limb")), guardBows.Count + " guard bows");

        var types = Resources.LoadAll<ArrowType>("ArrowTypes");
        foreach (var type in types)
        {
            var arrow = Arrow.Spawn(type, new Vector3(0f, 500f, 0f), Vector3.forward * 0.001f, 0f, player, 0);
            var t = arrow.transform;
            bool model = HasMesh(t, "shaft");
            var b = LocalBounds(t, r => true);
            var head = t.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.GetComponent<MeshFilter>().sharedMesh.name == "Arrow_point");
            Color c = head != null ? head.sharedMaterial.GetColor("_BaseColor") : Color.clear;
            bool tinted = head != null && Mathf.Abs(c.r - type.color.r) < 0.02f && Mathf.Abs(c.g - type.color.g) < 0.02f && Mathf.Abs(c.b - type.color.b) < 0.02f;
            Check(type.displayName + " arrow uses the model, 0.8 m, point forward, tip tinted", model && Mathf.Abs(b.size.z - Arrow.Length) < 0.05f && Mathf.Abs(b.max.z) < 0.05f && tinted,
                string.Format("length {0:F2} m, front at {1:F2} m, tip colour {2}", b.size.z, b.max.z, c));
            Object.DestroyImmediate(arrow.gameObject);
        }

        result.Log(sb.ToString());
    }
}
