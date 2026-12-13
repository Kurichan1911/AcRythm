using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class musicInportMenu : MonoBehaviour
{
    [Header("表示テキスト(Legacy Text)")]
    [SerializeField] private Text statusText;
    [SerializeField] private Text songListText;

    [Header("一覧表示設定")]
    [SerializeField, Min(1)] private int maxVisibleItem = 8;

    private List<customSongEntry> entries = new List<customSongEntry>();
    private int cursorIndex = 0;
    private string lastMessage = "";

    private void OnEnable()
    {
        lastMessage = "";
        RefreshList();
    }

    public void OnClickAddFile()
    {
#if UNITY_EDITOR
        string path = UnityEditor.EditorUtility.OpenFilePanel("カスタム曲を選択(wav / ogg)", "", "wav,ogg");
        if (string.IsNullOrEmpty(path)) return;

        if (!customSongSession.TryCopyIntoFolder(path, out string destPath, out string error))
        {
            lastMessage = error;
            UpdateUI();
            return;
        }

        lastMessage = $"「{Path.GetFileName(destPath)}」を追加しました。";
        RefreshList(destPath);
#else
        customSongSession.OpenCustomSongsFolder();
        lastMessage = "フォルダに .wav / .ogg を入れたあと、「一覧を更新」を押してください。";
        UpdateUI();
#endif
    }

    public void OnClickOpenFolder()
    {
        customSongSession.OpenCustomSongFolder();
        lastMessage = "カスタム局フォルダを開きました。 .wav / .ogg を入れたら「一覧を更新」を押してください。";
        UpdateUI();
    }

    public void OnClickRescan()
    {
        RefreshList();
        lastMessage = $"再スキャン: {entries.Count}曲";
        UpdateUI();
    }

    public void OnClickPrevSong()
    {
        if (entries.Count == 0)
        {
            lastMessage = "選択できる曲がありません。";
            UpdateUI();
            return;
        }

        cursorIndex = (cursorIndex - 1 + entries.Count) % entries.Count;
        lastMessage = "";
        UpdateUI();
    }

    public void OnClickNextSong()
    {
        if (entries.Count == 0)
        {
            lastMessage = "選択できる曲がありません。";
            UpdateUI();
            return;
        }

        cursorIndex = (cursorIndex + 1) % entries.Count;
        lastMessage = "";
        UpdateUI();
    }

    public void OnClickUseSelected()
    {
        if (entries.Count == 0 || cursorIndex < 0 || cursorIndex >= entries.Count)
        {
            lastMessage = "曲が見つかりません。先に .wav / .ogg を追加してください。";
            UpdateUI();
            return;
        }

        customSongEntry target = entries[cursorIndex];
        customSongSession.Select(target);
        lastMessage = $"「{target.displayTitle}」を本編の再生曲にセットしました。 Back → GameStart で再生されます。";
        UpdateUI();
    }

    public void OnClickUseDefault()
    {
        customSongSession.ClearSelection();
        lastMessage = "曲をデフォルトにしました。";
        UpdateUI();
    }

    private void RefreshList(string focusFilePath = null)
    {
        string prevPath = focusFilePath;
        if (string.IsNullOrEmpty(prevPath) && customSongSession.hasSelectedSong)
            prevPath = customSongSession.selectedSong.filePath;
        else if (string.IsNullOrEmpty(prevPath) && entries.Count > 0 && cursorIndex >= 0 && cursorIndex < entries.Count)
            prevPath = entries[cursorIndex].filePath;

        entries = customSongSession.ScanCustomSongs();

        if (entries.Count == 0)
            cursorIndex = 0;
        else
        {
            int found = -1;
            if (!string.IsNullOrEmpty(prevPath))
            {
                string fullPrev = Path.GetFullPath(prevPath);
                for (int i = 0; i < entries.Count; i++)
                {
                    if (string.Equals(Path.GetFullPath(entries[i].filePath), fullPrev, StringComparison.OrdinalIgnoreCase))
                    {
                        found = i;
                        break;
                    }
                }
            }

            cursorIndex = found >= 0 ? found : Mathf.Clamp(cursorIndex, 0, entries.Count - 1);
        }

        UpdateUI();
    }

    private void UpdateUI()
    {
        if (statusText != null)
        {
            StringBuilder sb = new StringBuilder();
            if (customSongSession.hasSelectedSong)
            {
                customSongEntry sel = customSongSession.selectedSong;
                string bpmNote = sel.hasAnalyzed ? $"BPM: {sel.bpm:0.##}" : $"仮BPM {sel.bpm:0.##}";
                sb.AppendLine($"現在の設定: カスタム [{sel.displayTitle}]({bpmNote})");
            }
            else
            {
                sb.AppendLine("現在の設定: デフォルト");
            }

            if (!string.IsNullOrEmpty(lastMessage))
                sb.AppendLine(lastMessage);

            sb.Append($"保有フォルダ: {customSongSession.customSongFolder}");
            statusText.text = sb.ToString();
        }

        if (songListText != null)
        {
            if (entries.Count == 0)
            {
                songListText.text = "曲がありません。\n 「ファイルを追加」または「ファイルを開く」から .wav / .ogg を入れてください。";
                return;
            }

            int total = entries.Count;
            int visible = Math.Min(maxVisibleItem, total);
            int start = Mathf.Clamp(cursorIndex - visible / 2, 0, Math.Max(0, total - visible));

            string activeFullPath = customSongSession.hasSelectedSong ? Path.GetFullPath(customSongSession.selectedSong.filePath) : null;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"曲一覧 ({cursorIndex + 1} / {total})");
            for (int i = start; i < start + visible; i++)
            {
                customSongEntry e = entries[i];
                string cursor = (i == cursorIndex) ? "> " : "  ";
                string ext = Path.GetExtension(e.filePath).ToLowerInvariant();
                bool isActive = !string.IsNullOrEmpty(activeFullPath) && string.Equals(Path.GetFullPath(e.filePath), activeFullPath, StringComparison.OrdinalIgnoreCase);
                string mark = isActive ? "[使用中]" : "";
                sb.AppendLine($"{cursor}{i + 1}. {e.displayTitle} ({ext}{mark})");
            }

            songListText.text = sb.ToString();
        }
    }
}
