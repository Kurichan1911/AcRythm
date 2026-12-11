using UnityEngine;
using System;

public class beatClock : MonoBehaviour
{
    [Header("Play Source")]
    [SerializeField] private AudioSource audioSource;

    [Header("Song Information")]
    [SerializeField] private double bpm = 120;
    [SerializeField] private double firstBeatOffset = 0.0;

    [Header("Play Setting")]
    [SerializeField] private double startDelay = 0.5;
    [SerializeField] private bool playOnStart = true;

    public event Action<int> OnBeat;
    public event Action OnSongChanged;
    public double Bpm => bpm;
    public double FirstBeatOffset => firstBeatOffset;
    public double secPerBeat => 60.0 / bpm;
    public bool isPlaying { get; private set; }
    public float volume
    {
        get => audioSource != null ? audioSource.volume : 1f;
        set { if (audioSource != null) audioSource.volume = Mathf.Clamp01(value); }
    }

    private void Awake()
    {
        if (audioSource != null) audioSource.playOnAwake = false;
    }

    private double startDspTime;
    private int lastBeat = -1;

    public double songTime => AudioSettings.dspTime - startDspTime - firstBeatOffset;

    public double currentBeat => songTime / secPerBeat;

    public double BeatToDspTime(double beat)
    {
        return startDspTime + firstBeatOffset + beat * secPerBeat;
    }

    void Start()
    {
        if (playOnStart) Play();
    }

    public void Play()
    {
        startDspTime = AudioSettings.dspTime + startDelay;
        audioSource.loop = true;
        audioSource.PlayScheduled(startDspTime);
        lastBeat = -1;
        isPlaying = true;
    }

    public void PlaySong(AudioClip clip, double newBpm, double newFirstBeatOffset = 0.0, bool loop = true, float newVolume = 1f)
    {
        if (clip == null) return;

        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.volume = Mathf.Clamp01(newVolume);
        bpm = Math.Max(1.0, newBpm);
        firstBeatOffset = newFirstBeatOffset;

        startDspTime = AudioSettings.dspTime + Math.Max(0.05, startDelay);
        audioSource.loop = loop;
        audioSource.PlayScheduled(startDspTime);
        lastBeat = -1;
        isPlaying = true;

        OnSongChanged?.Invoke();
    }

    [ContextMenu("現在のAudioClipのBPMを解析する")]
    public void AnalyzeCurrentClip()
    {
        if (audioSource == null) return;
        AudioClip clip = audioSource.clip != null ? audioSource.clip : audioSource.resource as AudioClip;
        if (clip == null)
        {
            Debug.LogWarning("beatClock: AudioSource に AudioClip が渡されていません");
            return;
        }

        bpmAnalysisResult res = bpmAnalyzer.Analyze(clip);
        if (!res.isValid) return;

        bpm = res.bpm;
        firstBeatOffset = res.firstBeatOffset;
        if (firstBeatOffset >= 1.0)
            firstBeatOffset =  res.firstBeatOffset % secPerBeat;
        Debug.Log($"BPM解析結果[{clip.name}]: BPM[{res.bpm:0}] / FirstBeatOffset[{res.firstBeatOffset:0.000}s] (信頼度: {res.confidence:0.00})");
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    public void Stop()
    {
        audioSource.Stop();
        isPlaying = false;
    }

    void Update()
    {
        //Debug.Log(currentBeat);
        if (!isPlaying) return;

        int beat = (int)Math.Floor(currentBeat);
        while(lastBeat < beat)
        {
            lastBeat++;
            if (lastBeat >= 0) OnBeat?.Invoke(lastBeat);
        }
    }
}
