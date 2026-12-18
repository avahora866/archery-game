// While aiming, the bow arm (left shoulder to left hand) points along the crosshair, looking level,
// up and down; and the bow stays in the hand. Run in Play mode; ~4 s.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    static readonly string ResultPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollowstring-aim-arm.result");

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var player = GameObject.Find("Player");
        var anim = player.GetComponentInChildren<Animator>();
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        var handBow = player.GetComponentsInChildren<WeaponAttachment>(true).FirstOrDefault();
        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });

        float[] pitches = { 0f, -15f, 12f };
        string[] names = { "level", "looking up", "looking down" };
        int i = 0;
        double next = EditorApplication.timeSinceStartup + 1.3;
        typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, pitches[0]);

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (EditorApplication.timeSinceStartup < next) return;
            Vector3 arm = anim.GetBoneTransform(HumanBodyBones.LeftHand).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            float angle = Vector3.Angle(arm, cam.AimRay.direction);
            Check("bow arm follows the crosshair, " + names[i], angle < 8f, angle.ToString("F1") + " deg");
            if (handBow != null)
                Check("bow still in hand, " + names[i], Vector3.Distance(handBow.transform.position, anim.GetBoneTransform(HumanBodyBones.LeftHand).position) < 0.35f);
            i++;
            if (i < pitches.Length)
            {
                typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, pitches[i]);
                next = EditorApplication.timeSinceStartup + 0.8;
                return;
            }
            InputSystem.QueueStateEvent(pad, new GamepadState());
            next = EditorApplication.timeSinceStartup + 0.8;
            EditorApplication.update -= tick;
            EditorApplication.CallbackFunction after = null;
            after = () =>
            {
                if (EditorApplication.timeSinceStartup < next) return;
                // Not aiming: the arm is left to the animation (no correction).
                Vector3 hips = anim.GetBoneTransform(HumanBodyBones.Hips).position;
                Check("arm relaxes when not aiming", anim.GetBoneTransform(HumanBodyBones.LeftHand).position.y - hips.y < 0.3f,
                    (anim.GetBoneTransform(HumanBodyBones.LeftHand).position.y - hips.y).ToString("F2"));
                typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, 10f);
                InputSystem.RemoveDevice(pad);
                EditorApplication.update -= after;
                System.IO.File.WriteAllText(ResultPath, sb.ToString());
            };
            EditorApplication.update += after;
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
