using System;
using System.Collections;
using UnityEditorInternal;
using UnityEngine;

public class customSongPreviewer : MonoBehaviour
{
    [Header("試聴設定")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.85f;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 0.7f;
    [SerializeField] private double startDeley = 0.2;

    public bool isPlaying { get; private set; }
    public bool isLoading { get; private set; }
    public string currentFilePath { get; private set; }

    public AudioSource musicSource;
    private AudioSource[] clickSources;
    private int nextClickVoice;

    private AudioClip accectClickClip;
    private AudioClip normalClickClip;
    private AudioClip loadedPreviewClip;
    private Coroutine loadCoroutine;

    private double previewStartDsp;
    private double currentBpm = 120.0;
    private double currentOffset = 0.0;
    private int nextBeatIndex;

    private void Awake()
    {
        musicSource = CreateAudioSource();
        clickSources = new AudioSource[2] { CreateAudioSource(), CreateAudioSource() };

        accectClickClip = CreateAudioClip("previewClickAccent", 1200f, 0.032f);
        normalClickClip = CreateAudioClip("previewClickNormal", 800f, 0.028f);
    }

    private void OnDisable()
    {
        StopPreview();
    }

    private void OnDestroy()
    {
        StopPreview();
        if (accectClickClip != null) Destroy(accectClickClip);
        if (normalClickClip != null) Destroy(normalClickClip);
    }

    public void StartPreview(customSongEntry entry, Action<bool, string> onResult = null)
    {
        StopPreview();
        if (entry == null || string.IsNullOrEmpty(entry.filePath))
        {
            onResult?.Invoke(false, "再生する曲が見つかりませんでした。");
            return;
        }

        currentFilePath = entry.filePath;
        currentBpm = Math.Max(1.0, entry.bpm);
        currentOffset = entry.firstBeatOffset;
        isLoading = true;
        loadCoroutine = StartCoroutine(LoadAndPlayCoroutine(entry, onResult));
    }

    public void UpdateTempo(double bpm, double firstBeatOffset)
    {
        currentBpm = Math.Max(1.0, bpm);
        currentOffset = firstBeatOffset;

        if (!isPlaying) return;

        for (int i = 0; i < clickSources.Length; i++)
        {
            clickSources[i].Stop();
        }

        double secPerBeat = 60.0 / currentBpm;
        double elapsed = AudioSettings.dspTime - previewStartDsp - currentOffset;
        nextBeatIndex = Math.Max(0, (int)Math.Ceiling(elapsed / secPerBeat));
    }

    public void StopPreview()
    {
        if (loadCoroutine != null)
        {
            StopCoroutine(loadCoroutine);
            loadCoroutine = null;
        }

        isLoading = false;
        isPlaying = false;
        currentFilePath = null;

        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.clip = null;
        }
        if (clickSources != null)
        {
            for (int i = 0; i < clickSources.Length; i++)
            {
                if (clickSources[i] != null) clickSources[i].Stop();
            }
        }

        if (loadedPreviewClip != null)
        {
            Destroy(loadedPreviewClip);
            loadedPreviewClip = null;
        }
    }

    private void Update()
    {
        if (!isPlaying) return;

        double now = AudioSettings.dspTime;
        double secPerBeat = 60.0 / Math.Max(1.0, currentBpm);

        while (true)
        {
            double beatDsp = previewStartDsp + currentOffset + nextBeatIndex * secPerBeat;
            if (beatDsp > now + 0.12) break;

            if (beatDsp >= now - 0.01)
            {
                AudioSource src = clickSources[nextClickVoice];
                nextClickVoice = 1 - nextClickVoice;
                src.clip = (nextBeatIndex % 4 == 0) ? accectClickClip : normalClickClip;
                src.volume = clickVolume;
                src.PlayScheduled(Math.Max(now, beatDsp));
            }
            nextBeatIndex++;
        }
    }

    private IEnumerator LoadAndPlayCoroutine(customSongEntry entry, Action<bool, string> onResult)
    {
        AudioClip clip = null;
        string error = null;

        yield return customSongsSession.LoadAudioClipCoroutine(
            entry.filePath,
            entry.audioType,
            streamAudio: true,
            (c, err) =>
            {
                clip = c;
                error = err;
            });

        loadCoroutine = null;
        isLoading = false;

        if (clip == null)
        {
            currentFilePath = null;
            onResult?.Invoke(false, $"試聴の読み込み失敗: {error}");
            yield break;
        }

        loadedPreviewClip = clip;
        musicSource.clip = clip;
        musicSource.volume = Mathf.Clamp01(entry.volume * musicVolume);
        musicSource.loop = true;

        previewStartDsp = AudioSettings.dspTime + Math.Max(0.05, startDeley);
        musicSource.PlayScheduled(previewStartDsp);
        nextBeatIndex = 0;
        isPlaying = true;

        onResult?.Invoke(true, null);
    }

    private AudioSource CreateAudioSource()
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        return src;
    }

    private static AudioClip CreateAudioClip(string clipName, float freq, float durationSec)
    {
        const int samplingRate = 48000;
        int count = Math.Max(1, Mathf.RoundToInt(samplingRate * durationSec));
        float[] data = new float[count];
        
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / samplingRate;
            float env = Mathf.Exp(-t * 90f) * Mathf.Clamp01(t / 0.0015f);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.65f;
        }

        AudioClip clip = AudioClip.Create(clipName, count, 1, samplingRate, false);
        clip.SetData(data, 0);
        return clip;
    }

}
