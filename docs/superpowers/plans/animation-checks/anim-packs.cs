// The Pro Longbow, female locomotion and climbing clips are used: bow-carrying walk and run,
// the female jump, fall loop and landing, wall climb, dive roll, and the four aim-walk clips as a
// strafe blend while aiming. Walk and run thresholds match the clips' own pace. Edit mode.
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;
using System.Text;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        var sb = new StringBuilder();
        void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Hollowstring/Characters/Mixamo/Generated/MixamoCharacter.controller");
        var states = controller.layers[0].stateMachine.states.Select(s => s.state).ToList();
        string File(UnityEngine.Motion m) => m == null ? "none" : System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(m));
        AnimatorState State(string n) => states.FirstOrDefault(s => s.name == n);
        string StateFile(string n) => State(n) == null ? "missing" : File(State(n).motion);

        var loco = (BlendTree)State("Locomotion").motion;
        Check("walk is the longbow walk", File(loco.children[1].motion) == "standing walk forward.fbx", File(loco.children[1].motion));
        Check("run is the longbow run", File(loco.children[2].motion) == "standing run forward.fbx", File(loco.children[2].motion));
        var walkSpeed = ((AnimationClip)loco.children[1].motion).averageSpeed; walkSpeed.y = 0;
        var runSpeed = ((AnimationClip)loco.children[2].motion).averageSpeed; runSpeed.y = 0;
        Check("walk threshold is the walk clip's pace", Mathf.Abs(loco.children[1].threshold - walkSpeed.magnitude) < 0.05f, loco.children[1].threshold.ToString("F2") + " vs " + walkSpeed.magnitude.ToString("F2"));
        Check("run threshold is the run clip's pace", Mathf.Abs(loco.children[2].threshold - runSpeed.magnitude) < 0.05f, loco.children[2].threshold.ToString("F2") + " vs " + runSpeed.magnitude.ToString("F2"));
        Check("jump is the female jump", StateFile("Jump") == "jump.fbx", StateFile("Jump"));
        Check("fall is the fall loop", StateFile("Fall") == "fall a loop.fbx", StateFile("Fall"));
        Check("landing plays the landing clip", StateFile("Land") == "fall a land to standing idle 01.fbx", StateFile("Land"));
        Check("climb is the climbing clip", StateFile("Climb") == "Climbing.fbx", StateFile("Climb"));
        Check("roll is the dive roll", StateFile("Roll") == "standing dive forward.fbx", StateFile("Roll"));

        var aimMove = State("AimMove");
        Check("aim strafe state exists", aimMove != null && aimMove.motion is BlendTree);
        if (aimMove != null && aimMove.motion is BlendTree strafe)
        {
            var files = strafe.children.Select(c => File(c.motion)).ToList();
            foreach (var dir in new[] { "forward", "back", "left", "right" })
                Check("strafe uses aim walk " + dir, files.Contains("standing aim walk " + dir + ".fbx"));
            var left = strafe.children.First(c => File(c.motion) == "standing aim walk left.fbx");
            Check("aim walk left sits on the left", left.position.x < -0.3f && Mathf.Abs(left.position.y) < 0.2f, left.position.ToString());
        }
        foreach (var f in new[] { "standing aim walk forward", "standing aim walk left" })
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Hollowstring/Characters/Mixamo/" + f + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            Check(f + " loops", clip.isLooping);
        }
        result.Log(sb.ToString());
    }
}
