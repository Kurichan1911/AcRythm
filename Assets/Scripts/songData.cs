using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Rhythm/Song Data", fileName = "newSongData")]
public class songData : ScriptableObject
{
    [Header("曲情報")]
    public string songTitle;
    public AudioClip clip;

    [Header("リズム設定")]
    public double bpm = 120;
    public double firstBeatOffset = 0;

    [Header("再生設定")]
    [Range(0f, 1f)] public float volume = 1.0f;
    public bool loop = true;

    public string displayTitle => !string.IsNullOrEmpty(songTitle) ? songTitle : (clip != null ? clip.name : "No Song");

    private void OnValidate()
    {
        if (bpm < 1.0) bpm = 1.0;
    }

    [ContextMenu("AudioClipからBPM・オフセットを自動解析する")]
    public void AnalyzeClip()
    {
        if (clip == null)
        {
            Debug.LogWarning($"songData[{name}]: AudioClipが設定されていません");
            return;
        }

        bpmAnalysisResult res = bpmAnalyzer.Analyze(clip);
        if (!res.isValid)
        {
            Debug.LogWarning($"songData[{clip.name}]: BPM解析失敗(AudioClipのLoadTypeがDecompress On Loadか確認してください)");
            return;
        }

        bpm = Math.Round(res.bpm, 2);
        double spb = 60.0 / Math.Max(1.0, bpm);
        firstBeatOffset = res.firstBeatOffset >= spb ? res.firstBeatOffset % spb : res.firstBeatOffset;
        firstBeatOffset = Math.Round(firstBeatOffset, 4);

        if (string.IsNullOrEmpty(songTitle))
            songTitle = clip.name;

        Debug.Log($"songData 解析完了[{displayTitle}]: BPM = {bpm:0.##} / FirstBeatOffset = {firstBeatOffset:0.000}s (信頼度:{res.confidence:0.00})");

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("BPMを2倍にする")]
    public void DoubleBpm()
    {
        bpm = Math.Round(Math.Max(1.0, bpm * 2.0), 2);
        double spb = 60.0 / bpm;
        if (firstBeatOffset >= spb) firstBeatOffset = Math.Round(firstBeatOffset % spb, 4);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("BPMを半分にする")]
    public void HalfBpm()
    {
        bpm = Math.Round(Math.Max(1.0, bpm * 0.5), 2);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}
