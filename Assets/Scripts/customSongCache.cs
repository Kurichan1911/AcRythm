using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[Serializable]
public class customSongCacheRecord
{
    public string fileName;
    public long fileSize;
    public long lastWriteUtcTicks;
    public double bpm;
    public double firstBeatOffset;
    public float confidence;
}

[Serializable]
public class customSongCacheFile
{
    public List<customSongCacheRecord> items = new List<customSongCacheRecord>();
}

public static class customSongCache
{
    private const string cacheFileName = "bpm_cache.json";
    private static customSongCacheFile cache;
    private static bool isLoaded;

    private static string cacheFilePath => Path.Combine(customSongsSession.customSongFolder, cacheFileName);

    public static bool TryGet(string filePath, out double bpm, out double firstBeatOffset, out float confidence)
    {
        bpm = 120.0;
        firstBeatOffset = 0.0;
        confidence = 0f;

        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;

        EnsureLoaded();
        FileInfo info = new FileInfo(filePath);
        string name = info.Name;

        for (int i = 0; i < cache.items.Count; i++)
        {
            customSongCacheRecord r = cache.items[i];
            if (!string.Equals(r.fileName, name, StringComparison.OrdinalIgnoreCase)) continue;
            if (r.fileSize != info.Length || r.lastWriteUtcTicks != info.LastAccessTimeUtc.Ticks) return false;

            bpm = Math.Max(1.0, r.bpm);
            firstBeatOffset = r.firstBeatOffset;
            confidence = r.confidence;
            return true;
        }

        return false;
    }

    public static void Set(customSongEntry entry)
    {
        if (entry == null || string.IsNullOrEmpty(entry.filePath) || !File.Exists(entry.filePath)) return;

        EnsureLoaded();
        FileInfo info = new FileInfo(entry.filePath);
        string name = info.Name;

        customSongCacheRecord record = null;
        for (int i = 0; i < cache.items.Count; i++)
        {
            if (string.Equals(cache.items[i].fileName, name, StringComparison.OrdinalIgnoreCase))
            {
                record = cache.items[i];
                break;
            }
        }

        if (record == null)
        {
            record = new customSongCacheRecord { fileName = name };
            cache.items.Add(record);
        }

        record.fileSize = info.Length;
        record.lastWriteUtcTicks = info.LastAccessTimeUtc.Ticks;
        record.bpm = Math.Max(1.0, entry.bpm);
        record.firstBeatOffset = entry.firstBeatOffset;
        record.confidence = entry.confidence;

        Save();
    }

    private static void EnsureLoaded()
    {
        if (isLoaded && cache != null) return;
        isLoaded = true;
        cache = new customSongCacheFile();

        string path = cacheFilePath;
        if (!File.Exists(path)) return;

        try
        {
            string json = File.ReadAllText(path);
            customSongCacheFile loaded = JsonUtility.FromJson<customSongCacheFile>(json);
            if (loaded != null && loaded.items != null)
            {
                cache = loaded;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"customSongCache: キャッシュ読み込みに失敗しました。初期化します。({ex.Message})");
            cache = new customSongCacheFile();
        }
    }

    private static void Save()
    {
        if (cache == null) return;

        try
        {
            string json = JsonUtility.ToJson(cache, true);
            File.WriteAllText(cacheFilePath, json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"customSongCache: キャッシュ保存に失敗しました。({ex.Message})");
        }
    }
}
