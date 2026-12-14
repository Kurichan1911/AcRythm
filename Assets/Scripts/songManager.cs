using System.Collections;
using System.Collections.Generic;
using Unity.Localization;
using UnityEngine;
using UnityEngine.InputSystem;

public class songManager : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private beatClock clock;
    

    [Header("楽曲リスト")]
    [SerializeField] private List<songData> songs = new List<songData>();
    [SerializeField] private bool playInitialOnStart = true;

    [Header("遷移設定")]
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.35f;

    [Header("テスト用：Mキーで次の曲に遷移")]
    [SerializeField] private bool enableDebugSwitchKey = true;

    public string currentTitle { get; private set; }
    public int currentIndex { get; private set; } = -1;

    private struct pendingRequest
    {
        public bool hasValue;
        public AudioClip clip;
        public string title;
        public double bpm;
        public double offset;
        public float volume;
        public bool loop;
        public int index;
    }

    private pendingRequest pending;
    private bool isFading;
    private double fadeStartDsp;
    private float fadeStartVolume;
    private AudioClip loadedCustomClip;
    private Coroutine loadCustomCoroutine;

    private void Awake()
    {
        if (clock == null) clock = GetComponent<beatClock>();
    }

    void Start()
    {
        if (!playInitialOnStart) return;

        if (customSongsSession.hasSelectedSong)
        {
            PlaySelectedCustomSong(true);
            return;
        }

        if (songs.Count > 0 && songs[0] != null)
            PlayImmediate(songs[0], 0);
    }

    private void OnDestroy()
    {
        if (loadCustomCoroutine != null)
        {
            StopCoroutine(loadCustomCoroutine);
            loadCustomCoroutine = null;
        }
        if (loadedCustomClip != null)
        {
            Destroy(loadedCustomClip);
            loadedCustomClip = null;
        }
    }

    void Update()
    {
        if (enableDebugSwitchKey && Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
                TransitionToNext();
        }

        if (!isFading || clock == null) return;

        double elapsed = AudioSettings.dspTime - fadeStartDsp;
        if (fadeOutSeconds <= 0.001f || elapsed >= fadeOutSeconds)
        {
            isFading = false;
            ApplyPending();
        }
        else
        {
            float t = Mathf.Clamp01((float)(elapsed / fadeOutSeconds));
            clock.volume = Mathf.Lerp(fadeStartVolume, 0f, t);
        }
    }

    public void PlayImmediate(songData song, int index = -1)
    {
        if (song == null || song.clip == null || clock == null) return;
        isFading = false;
        pending.hasValue = false;

        currentIndex = index;
        currentTitle = song.displayTitle;
        clock.PlaySong(song.clip, song.bpm, song.firstBeatOffset, song.loop, song.volume);
        Debug.Log($"楽曲再生[{currentTitle}]: BPM[{song.bpm:0.##}] / Offset[{song.firstBeatOffset:0.000}s]");
    }

    public void TransitionTo(songData song, int index = -1)
    {
        if (song == null || song.clip == null) return;
        QueueTransition(song.clip, song.displayTitle, song.bpm, song.firstBeatOffset, song.volume, song.loop, index);
    }

    public void TransitionToIndex(int index)
    {
        if (index < 0 || index >= songs.Count || songs[index] == null) return;
        TransitionTo(songs[index], index);
    }

    public void TransitionToNext()
    {
        if (songs.Count == 0) return;
        int next = (currentIndex + 1) % songs.Count;
        for (int i = 0; i < songs.Count; i++)
        {
            int idx = (next + i) % songs.Count;
            if (songs[idx] != null && songs[idx].clip != null)
            {
                TransitionTo(songs[idx], idx);
                return;
            }
        }
    }

    public void TransitionToCustom(AudioClip clip, string title, double bpm, double firstBeatOffset, float volume = 1f, bool loop = true, bool immediate = false)
    {
        if (clip == null || clock == null) return;
        string disp = string.IsNullOrEmpty(title) ? clip.name : title;
        if (immediate || fadeOutSeconds <= 0.001f || !clock.isPlaying)
        {
            isFading = false;
            pending.hasValue = false;
            currentIndex = -1;
            currentTitle = disp;
            clock.PlaySong(clip, bpm, firstBeatOffset, loop, volume);
            Debug.Log($"カスタム曲再生[{currentTitle}]: BPM {bpm:0.##} / Offset {firstBeatOffset:0.000}s");
            return;
        }
        QueueTransition(clip, disp, bpm, firstBeatOffset, volume, loop, -1);
    }

    public void PlaySelectedCustomSong(bool immediate = true)
    {
        if (!customSongsSession.hasSelectedSong) return;

        if (loadCustomCoroutine != null)
            StopCoroutine(loadCustomCoroutine);

        loadCustomCoroutine = StartCoroutine(LoadAndPlayCustomCoroutine(customSongsSession.selectedSong, immediate));
    }

    private IEnumerator LoadAndPlayCustomCoroutine(customSongEntry entry, bool immediate)
    {
        AudioClip loaded = null;
        string error = null;

        yield return customSongsSession.LoadAudioClipCoroutine(entry.filePath, entry.audioType, streamAudio: true, (clip, err) =>
        {
            loaded = clip;
            error = err;
        });

        loadCustomCoroutine = null;

        if (loaded == null)
        {
            Debug.LogWarning($"songManager: 曲のストリーミング読み込み失敗({error})。デフォルト曲で実行します。");
            if (songs.Count > 0 && songs[0] != null)
            {
                PlayImmediate(songs[0], 0);
            }
            yield break;
        }

        AudioClip previousClip = loadedCustomClip;
        loadedCustomClip = loaded;
        TransitionToCustom(loaded, entry.displayTitle, entry.bpm, entry.firstBeatOffset, entry.volume, entry.loop, immediate);

        if (!isFading && previousClip != null && previousClip != loadedCustomClip)
            Destroy(previousClip);
    }

    private void QueueTransition(AudioClip clip, string title, double bpm, double offset, float volume, bool loop, int index)
    {
        if (clock == null) return;

        if (fadeOutSeconds <= 0.001f || !clock.isPlaying)
        {
            isFading = false;
            pending.hasValue = false;
            currentIndex = index;
            currentTitle = title;
            clock.PlaySong(clip, bpm, offset, loop, volume);
            Debug.Log($"楽曲再生[{currentTitle}]: BPM {bpm:0.##} / Offset {offset:0.000}s");
            return;
        }

        pending = new pendingRequest
        {
            hasValue = true,
            clip = clip,
            title = title,
            bpm = bpm,
            offset = offset,
            volume = volume,
            loop = loop,
            index = index
        };

        if (!isFading)
        {
            isFading = true;
            fadeStartDsp = AudioSettings.dspTime;
            fadeStartVolume = clock.volume;
        }
    }

    private void ApplyPending()
    {
        if (!pending.hasValue || clock == null) return;
        pendingRequest req = pending;
        pending.hasValue = false;

        currentIndex = req.index;
        currentTitle = req.title;
        clock.PlaySong(req.clip, req.bpm, req.offset, req.loop, req.volume);
        Debug.Log($"楽曲遷移[{currentTitle}]: BPM {req.bpm:0.##} / Offset {req.offset:0.000}s");
    }

}
