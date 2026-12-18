// The crouched standing pose stays crouched: the clip filling the CrouchIdle slot never brings the
// hips back up to standing height (Mixamo's "Crouching" is a stand-to-crouch move, which looped
// as a stand-up / crouch-down cycle). Edit mode or Play mode.
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Hollowstring/Characters/Mixamo/Generated/MixamoCharacter.controller");
        var crouch = controller.layers[0].stateMachine.states.Select(s => s.state).First(s => s.name == "Crouch");
        var clip = (AnimationClip)((BlendTree)crouch.motion).children[0].motion;

        var go = (GameObject)Object.Instantiate(Resources.Load<GameObject>("MixamoCharacter"));
        go.transform.position = new Vector3(0f, -500f, 0f);
        var hips = go.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i <= 40; i++)
        {
            clip.SampleAnimation(go, clip.length * i / 40f);
            float h = hips.position.y - go.transform.position.y;
            min = Mathf.Min(min, h); max = Mathf.Max(max, h);
        }
        Object.DestroyImmediate(go);

        bool ok = max < 0.65f && max - min < 0.1f;
        result.Log((ok ? "PASS" : "FAIL") + string.Format(" crouched pose stays crouched (hips {0:F2} to {1:F2} m over {2:F2} s; standing is about 1.0 m)", min, max, clip.length));
    }
}
