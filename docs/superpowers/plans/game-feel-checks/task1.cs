// Task 1 check: GameAudio clips and pool. Run in Play mode through Unity_RunCommand.
using UnityEngine;
using UnityEditor;
using System.Text;
using Hollowstring;

internal class CommandScript : IRunCommand
{
    const string ResultPath = "C:/Users/avaho/Documents/Programming/archery-game/.superpowers/sdd/2026-12-18-game-feel-pass/checks/task1.result";
    readonly StringBuilder sb = new StringBuilder();
    void Check(string name, bool ok, string detail = "") => sb.AppendLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " (" + detail + ")" : ""));

    public void Execute(ExecutionResult result)
    {
        Check("in play mode", EditorApplication.isPlaying);
        Check("ten names", GameAudio.Names != null && GameAudio.Names.Length == 10);
        foreach (var n in GameAudio.Names)
        {
            var clip = GameAudio.Get(n);
            if (clip == null) { Check(n + " exists", false); continue; }
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            double sum = 0; float peak = 0;
            foreach (var s in data) { sum += s * s; peak = Mathf.Max(peak, Mathf.Abs(s)); }
            float rms = (float)System.Math.Sqrt(sum / Mathf.Max(1, data.Length));
            Check(n + " length", clip.length >= 0.1f && clip.length <= 4.5f, clip.length.ToString("F2") + "s");
            Check(n + " not silent", rms > 0.01f, "rms " + rms.ToString("F3"));
            Check(n + " peak", peak <= 1f, "peak " + peak.ToString("F2"));
        }
        Check("unknown name is null", GameAudio.Get("nope") == null);
        for (int i = 0; i < 20; i++) GameAudio.PlayAt("impact_stone", Vector3.zero);
        var root = GameObject.Find("Game Audio");
        Check("pool of 16", root != null && root.GetComponentsInChildren<AudioSource>().Length == 16,
            root == null ? "no root" : root.GetComponentsInChildren<AudioSource>().Length.ToString());
        System.IO.File.WriteAllText(ResultPath, sb.ToString());
        result.Log(sb.ToString());
    }
}
