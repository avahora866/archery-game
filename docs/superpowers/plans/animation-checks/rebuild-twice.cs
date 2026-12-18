// Rebuilding the Mixamo character twice in a row must leave the prefab linked to its controller.
// Run in edit mode (not Play mode).
using UnityEngine;
using UnityEditor;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        EditorApplication.ExecuteMenuItem("Hollowstring/Rebuild Mixamo Character");
        EditorApplication.ExecuteMenuItem("Hollowstring/Rebuild Mixamo Character");
        var p = Resources.Load<GameObject>("MixamoCharacter");
        var rc = p.GetComponent<Animator>().runtimeAnimatorController;
        result.Log(rc != null ? "PASS controller linked after two rebuilds" : "FAIL controller lost after two rebuilds");
    }
}
