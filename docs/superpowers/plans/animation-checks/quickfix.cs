// Animation quick-fix check: the longbow pack's own file names are picked up, and in play the bow
// sits in the left hand and the upper body plays the aim clip while aiming. Run in Play mode; ~2 s.
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;
using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/AppData/Local/Temp/claude/s/800250100313/scratchpad/anim/quickfix.result";

    public void Execute(ExecutionResult result)
    {
        System.IO.File.WriteAllText(ResultPath, "FAIL check did not finish\n");
        Application.runInBackground = true;
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Hollowstring/Characters/Mixamo/Generated/MixamoCharacter.controller");
        string Source(UnityEngine.Motion m) => m == null ? "none" : System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(m));
        string ClipFile(string stateName, int child)
        {
            foreach (var layer in controller.layers)
                foreach (var s in layer.stateMachine.states)
                    if (s.state.name == stateName)
                        return s.state.motion is BlendTree bt ? Source(bt.children[child].motion) : Source(s.state.motion);
            return "missing";
        }
        Check("idle holds the bow (standing idle 01)", ClipFile("Locomotion", 0) == "standing idle 01.fbx", ClipFile("Locomotion", 0));
        Check("crouched standing pose (Crouching)", ClipFile("Crouch", 0) == "Crouching.fbx", ClipFile("Crouch", 0));
        Check("crouch walk still Sneak Walk", ClipFile("Crouch", 1) == "Sneak Walk.fbx", ClipFile("Crouch", 1));
        Check("upper-body aim layer exists", controller.layers.Length == 2, controller.layers.Length + " layers");
        Check("aim clip is standing aim overdraw", ClipFile("Aim", 0) == "standing aim overdraw.fbx", ClipFile("Aim", 0));
        Check("walk thresholds match the setup script", controller.layers[0].stateMachine.states
            .Select(s => s.state.motion).OfType<BlendTree>().First().children.Select(c => c.threshold).SequenceEqual(new[] { 0f, 1.6f, 3.6f }));

        var player = GameObject.Find("Player");
        var anim = player.GetComponentInChildren<Animator>();
        var handBow = player.GetComponentsInChildren<WeaponAttachment>(true).FirstOrDefault();
        Check("bow is held in a hand", handBow != null && handBow.kind == WeaponAttachment.Kind.Bow);
        if (handBow != null)
        {
            var leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Check("bow is near the left hand", Vector3.Distance(handBow.transform.position, leftHand.position) < 0.35f,
                Vector3.Distance(handBow.transform.position, leftHand.position).ToString("F2") + " m");
        }

        var pad = InputSystem.GetDevice("CheckPad") as Gamepad ?? InputSystem.AddDevice<Gamepad>("CheckPad");
        // Look level: the bow arm follows the crosshair, so looking down would lower the hand.
        var cam = Object.FindFirstObjectByType<ThirdPersonCamera>();
        typeof(ThirdPersonCamera).GetProperty("Pitch").SetValue(cam, 0f);
        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
        double start = EditorApplication.timeSinceStartup;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (EditorApplication.timeSinceStartup - start < 1.2) return;
            bool layer = anim.layerCount > 1;
            var info = layer ? anim.GetCurrentAnimatorClipInfo(1) : new AnimatorClipInfo[0];
            Check("aiming plays the aim clip on the upper body", info.Any(i => i.clip.name == "Aim" && i.weight > 0.9f),
                layer ? string.Join("+", info.Select(i => i.clip.name)) : "no layer");
            Vector3 lh = anim.GetBoneTransform(HumanBodyBones.LeftHand).position;
            Vector3 hips = anim.GetBoneTransform(HumanBodyBones.Hips).position;
            Check("bow arm is raised while aiming", lh.y - hips.y > 0.35f, (lh.y - hips.y).ToString("F2") + " m above hips");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            InputSystem.RemoveDevice(pad);
            EditorApplication.update -= tick;
            System.IO.File.WriteAllText(ResultPath, sb.ToString());
        };
        EditorApplication.update += tick;
        result.Log("started");
    }
}
