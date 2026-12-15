using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;


[Serializable]
public class customSongEntry
{
    public string filePath;
    public string title;
    public AudioType audioType = AudioType.UNKNOWN;
    public double bpm = 120.0;
    public double firstBeatOffset = 0.0;
    public float volume = 1.0f;
    public bool loop = true;
    public bool hasAnalyzed = false;
    public float confidence = 0f;

    public string displayTitle => !string.IsNullOrEmpty(title) ? title : Path.GetFileNameWithoutExtension(filePath);
}

public static class customSongsSession
{
    public static customSongEntry selectedSong { get; private set; }
    public static bool hasSelectedSong => selectedSong != null && !string.IsNullOrEmpty(selectedSong.filePath);

    public static string customSongFolder
    {
        get
        {
            string dir = Path.Combine(Application.persistentDataPath, "CustomSongs");
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static void Select(customSongEntry entry)
    {
        if (entry == null || string.IsNullOrEmpty(entry.filePath))
        {
            selectedSong = null;
            return;
        }

        selectedSong = new customSongEntry
        {
            filePath = entry.filePath,
            title = entry.displayTitle,
            audioType = entry.audioType,
            bpm = Math.Max(1.0, entry.bpm),
            firstBeatOffset = entry.firstBeatOffset,
            volume = Mathf.Clamp01(entry.volume),
            loop = entry.loop,
            hasAnalyzed = entry.hasAnalyzed,
            confidence = entry.confidence
        };
    }

    public static void ClearSelection()
    {
        selectedSong = null;
    }

    public static void SaveToCache(customSongEntry entry)
    {
        if (entry == null || string.IsNullOrEmpty(entry.filePath)) return;

        customSongCache.Set(entry);

        if (hasSelectedSong && string.Equals(
            Path.GetFullPath(selectedSong.filePath),
            Path.GetFullPath(entry.filePath),
            StringComparison.OrdinalIgnoreCase))
        {
            selectedSong.bpm = Math.Max(1.0, entry.bpm);
            selectedSong.firstBeatOffset = entry.firstBeatOffset;
            selectedSong.confidence = entry.confidence;
            selectedSong.hasAnalyzed = entry.hasAnalyzed;
        }
    }

    public static bool TryGetAudioType(string path, out AudioType audioType)
    {
        audioType = AudioType.UNKNOWN;
        if (string.IsNullOrEmpty(path)) return false;

        string ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".wav")
        {
            audioType = AudioType.WAV;
            return true;
        }
        if (ext == ".ogg")
        {
            audioType = AudioType.OGGVORBIS;
            return true;
        }
        return false;
    }

    public static List<customSongEntry> ScanCustomSongs()
    {
        List<customSongEntry> list = new List<customSongEntry>();
        string dir = customSongFolder;
        string[] files = Directory.GetFiles(dir);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (string path in files)
        {
            if (!TryGetAudioType(path, out AudioType type)) continue;

            bool cached = customSongCache.TryGet(path, out double cachedBpm, out double cachedOffset, out float cachedConf);

            list.Add(new customSongEntry
            {
                filePath = path,
                title = Path.GetFileNameWithoutExtension(path),
                audioType = type,
                bpm = cached ? cachedBpm : 120.0,
                firstBeatOffset = cached ? cachedOffset : 0.0,
                volume = 1.0f,
                loop = true,
                hasAnalyzed = cached,
                confidence = cached ? cachedConf : 0f
            });
        }

        return list;
    }

    public static bool TryCopyIntoFolder(string sourcePath, out string destPath, out string errorMessage)
    {
        destPath = null;
        errorMessage = null;

        if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
        {
            errorMessage = "選択されたファイルが見つかりません";
            return false;
        }

        if (!TryGetAudioType(sourcePath, out _))
        {
            errorMessage = "対応形式は[.wav]または[.ogg]のみです";
            return false;
        }

        try
        {
            string fileName = Path.GetFileName(sourcePath);
            destPath = Path.Combine(customSongFolder, fileName);

            string fullSrc = Path.GetFullPath(sourcePath);
            string fullDst = Path.GetFullPath(destPath);
            if (!string.Equals(fullSrc, fullDst, StringComparison.OrdinalIgnoreCase))
                File.Copy(fullSrc, fullDst, overwrite: true);

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"ファイルのコピーに失敗しました: {ex.Message}";
            return false;
        }
    }

    public static void OpenCustomSongFolder()
    {
        Application.OpenURL(ToFileUri(customSongFolder));
    }

    public static string ToFileUri(string filePath)
    {
        return new Uri(Path.GetFullPath(filePath)).AbsoluteUri;
    }

    ///<summary>
    /// ローカルの wav / ogg ファイルを UnityWebRequestMultimedia で読み込む。
    /// 本再生時は streamAudio = true (省メモリストリーミング)、BPM解析時は false (DecompressOnLoad)を使う。
    /// </summary>
    public static IEnumerator LoadAudioClipCoroutine(string filePath, AudioType audioType, bool streamAudio, Action<AudioClip, string> onCompleted)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            onCompleted?.Invoke(null, "ファイルが見つかりません");
            yield break;
        }

        if (audioType == AudioType.UNKNOWN && !TryGetAudioType(filePath, out audioType))
        {
            onCompleted?.Invoke(null, "非対応のファイル形式です。(.wav / .ogg のみ対応)");
            yield break;
        }

        string uri = ToFileUri(filePath);
        using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, audioType))
        {
            DownloadHandlerAudioClip handler = req.downloadHandler as DownloadHandlerAudioClip;
            if (handler != null)
                handler.streamAudio = streamAudio;

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onCompleted?.Invoke(null, req.error);
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
            if (clip == null)
            {
                onCompleted?.Invoke(null, "AudioClipの生成に失敗しました");
                yield break;
            }

            clip.name = Path.GetFileNameWithoutExtension(filePath);
            onCompleted?.Invoke(clip, null);
        }
    }
}