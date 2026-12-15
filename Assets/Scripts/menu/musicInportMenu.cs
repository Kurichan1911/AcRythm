using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public class musicInportMenu : MonoBehaviour
{
    [Header("表示テキスト(Legacy Text)")]
    [SerializeField] private Text statusText;
    [SerializeField] private Text songListText;
    [SerializeField] private Text detailText;

    [Header("試聴・調整設定")]
    [SerializeField] private customSongPreviewer previewer;
    [SerializeField] private double bpmStep = 1.0;
    [SerializeField] private double offsetStepSeconds = 0.01;

    [Header("一覧表示設定")]
    [SerializeField, Min(1)] private int maxVisibleItem = 8;

    private List<customSongEntry> entries = new List<customSongEntry>();
    private int cursorIndex = 0;
    private string lastMessage = "";

    private bool isAnalyzing;
    private Coroutine analyzeCoroutine;
    private AudioClip analyzingClip;

    private void Awake()
    {
        if (previewer == null) previewer = GetComponent<customSongPreviewer>();
    }

    private void OnEnable()
    {
        lastMessage = "";
        RefreshList();
    }

    private void OnDisable()
    {
        CancelAnalyze();
        if (previewer != null) previewer.StopPreview();
    }

    public void OnClickAddFile()
    {
        if (isAnalyzing) return;
#if UNITY_EDITOR
        string path = UnityEditor.EditorUtility.OpenFilePanel("カスタム曲を選択(wav / ogg)", "", "wav,ogg");
        if (string.IsNullOrEmpty(path)) return;

        if (!customSongsSession.TryCopyIntoFolder(path, out string destPath, out string error))
        {
            lastMessage = error;
            UpdateUI();
            return;
        }

        lastMessage = $"「{Path.GetFileName(destPath)}」を追加しました。";
        RefreshList(destPath);
        StartAnalyzeSelected(false);
#else
        customSongsSession.OpenCustomSongFolder();
        lastMessage = "フォルダに .wav / .ogg を入れたあと、「一覧を更新」を押してください。";
        UpdateUI();
#endif
    }

    public void OnClickOpenFolder()
    {
        customSongsSession.OpenCustomSongFolder();
        lastMessage = "カスタム曲フォルダを開きました。 .wav / .ogg を入れたら「一覧を更新」を押してください。";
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
        if (isAnalyzing) return;
        if (entries.Count == 0)
        {
            lastMessage = "選択できる曲がありません。";
            UpdateUI();
            return;
        }

        if (previewer != null) previewer.StopPreview();
        cursorIndex = (cursorIndex - 1 + entries.Count) % entries.Count;
        lastMessage = "";
        UpdateUI();
    }

    public void OnClickNextSong()
    {
        if (isAnalyzing) return;
        if (entries.Count == 0)
        {
            lastMessage = "選択できる曲がありません。";
            UpdateUI();
            return;
        }

        if (previewer != null) previewer.StopPreview();
        cursorIndex = (cursorIndex + 1) % entries.Count;
        lastMessage = "";
        UpdateUI();
    }

    public void OnClickUseSelected()
    {
        if (isAnalyzing) return;
        if (entries.Count == 0 || cursorIndex < 0 || cursorIndex >= entries.Count)
        {
            lastMessage = "曲が見つかりません。先に .wav / .ogg を追加してください。";
            UpdateUI();
            return;
        }

        customSongEntry target = entries[cursorIndex];
        if (!target.hasAnalyzed)
        {
            lastMessage = $"「{target.displayTitle}」は未解析のためBPMを解析してからセットします。";
            UpdateUI();
            StartAnalyzeSelected(true);
            return;
        }

        customSongsSession.Select(target);
        lastMessage = $"「{target.displayTitle}」を本編の再生曲にセットしました。 Back → GameStart で再生されます。";
        UpdateUI();
    }

    public void OnClickUseDefault()
    {
        customSongsSession.ClearSelection();
        lastMessage = "曲をデフォルトにしました。";
        UpdateUI();
    }

    public void OnClickAnalyze()
    {
        if (isAnalyzing) return;
        if (!TryGetCurrentEntry(out _))
        {
            lastMessage = "解析する曲がありません。";
            UpdateUI();
            return;
        }
        StartAnalyzeSelected(false);
    }

    public void OnClickDoubleBpm()
    {
        if (isAnalyzing || !TryGetCurrentEntry(out customSongEntry target)) return;

        target.bpm = Math.Round(Math.Max(30.0, Math.Min(300.0, target.bpm * 2.0)), 2);
        double spb = 60.0 / target.bpm;
        target.firstBeatOffset = Math.Round(((target.firstBeatOffset % spb) + spb) % spb, 4);
        target.hasAnalyzed = true;

        ApplyManualAdjustment(target, $"BPMを2倍({target.bpm:0.##})にしました。");
    }

    public void OnClickHalfBpm()
    {
        if (isAnalyzing || !TryGetCurrentEntry(out customSongEntry target)) return;

        target.bpm = Math.Round(Math.Max(30.0, Math.Min(300.0, target.bpm * 0.5)), 2);
        target.hasAnalyzed = true;

        ApplyManualAdjustment(target, $"BPMを半分({target.bpm:0.##})にしました。");
    }

    public void OnClickBpmPlus() => AdjustBpm(bpmStep);
    public void OnClickBpmMinus() => AdjustBpm(-bpmStep);
    public void OnClickOffsetPlus() => AdjustOffset(offsetStepSeconds);
    public void OnClickOffsetMinus() => AdjustOffset(-offsetStepSeconds);

    public void OnClickTogglePreview()
    {
        if (isAnalyzing) return;
        if (previewer == null)
        {
            lastMessage = "customSongPreviewerがアサインされていません。";
            UpdateUI();
            return;
        }

        if (previewer.isPlaying || previewer.isLoading)
        {
            previewer.StopPreview();
            lastMessage = "試聴を停止しました。";
            UpdateUI();
            return;
        }

        if (!TryGetCurrentEntry(out customSongEntry target))
        {
            lastMessage = "試聴する曲がありません。";
            UpdateUI();
            return;
        }

        lastMessage = $"「{target.displayTitle}」を試聴準備中...";
        UpdateUI();

        previewer.StartPreview(target, (ok, err) =>
        {
            lastMessage = ok ? $"試聴中: 「{target.displayTitle}」 (クリック音に合わせてBPM・拍アタマを調整できます)" : err;
            UpdateUI();
        });
    }

    private void AdjustBpm(double delta)
    {
        if (isAnalyzing || !TryGetCurrentEntry(out customSongEntry target)) return;

        target.bpm = Math.Round(Math.Max(30.0, Math.Min(300.0, target.bpm + delta)), 2);
        double spb = 60.0 / target.bpm;
        target.firstBeatOffset = Math.Round(((target.firstBeatOffset % spb) + spb) % spb, 4);
        target.hasAnalyzed = true;

        ApplyManualAdjustment(target, $"BPMを{target.bpm:0.##}に変更しました。");
    }

    private void AdjustOffset(double deltaSeconds)
    {
        if (isAnalyzing || !TryGetCurrentEntry(out customSongEntry target)) return;

        double spb = 60.0 / Math.Max(1.0, target.bpm);
        double next = ((target.firstBeatOffset + deltaSeconds) % spb + spb) % spb;
        target.firstBeatOffset = Math.Round(next, 4);
        target.hasAnalyzed = true;

        ApplyManualAdjustment(target, $"拍アタマオフセットを{target.firstBeatOffset * 1000.0:0}msに変更しました。");
    }

    private void ApplyManualAdjustment(customSongEntry target, string message)
    {
        customSongsSession.SaveToCache(target);
        if (previewer != null && previewer.isPlaying)
        {
            previewer.UpdateTempo(target.bpm, target.firstBeatOffset);
        }

        lastMessage = message;
        UpdateUI();
    }

    private bool TryGetCurrentEntry(out customSongEntry entry)
    {
        if (entries.Count > 0 && cursorIndex >= 0 && cursorIndex < entries.Count)
        {
            entry = entries[cursorIndex];
            return true;
        }
        entry = null;
        return false;
    }

    private void StartAnalyzeSelected(bool selectAfter)
    {
        if (!TryGetCurrentEntry(out customSongEntry target)) return;

        CancelAnalyze();
        if (previewer != null) previewer.StopPreview();

        isAnalyzing = true;
        analyzeCoroutine = StartCoroutine(AnalyzeEntryCoroutine(target, selectAfter));
    }

    private IEnumerator AnalyzeEntryCoroutine(customSongEntry target, bool selectAfter)
    {
        lastMessage = $"「{target.displayTitle}」をBPM解析中... しばらくお待ちください";
        UpdateUI();

        AudioClip loaded = null;
        string error = null;

        yield return customSongsSession.LoadAudioClipCoroutine(
            target.filePath,
            target.audioType,
            streamAudio: false,
            (clip, err) =>
            {
                loaded = clip;
                error = err;
            });

        if (loaded == null)
        {
            isAnalyzing = false;
            analyzeCoroutine = null;
            lastMessage = $"解析用の読み込みに失敗しました。";
            UpdateUI();
            yield break;
        }

        analyzingClip = loaded;
        Task<bpmAnalysisResult> task = bpmAnalyzer.AnalyzeAsync(loaded);

        while (!task.IsCompleted)
            yield return null;

        if (analyzingClip != null)
        {
            Destroy(analyzingClip);
            analyzingClip = null;
        }

        isAnalyzing = false;
        analyzeCoroutine = null;

        if (task.IsFaulted || !task.Result.isValid)
        {
            lastMessage = $"「{target.displayTitle}」のBPM解析に失敗しました。手動で調整してください。";
            UpdateUI();
            yield break;
        }

        bpmAnalysisResult res = task.Result;
        target.bpm = Math.Round(Math.Max(1.0, res.bpm), 2);
        double spb = 60.0 / target.bpm;
        double wrapped = ((res.firstBeatOffset % spb) + spb) % spb;
        target.firstBeatOffset = Math.Round(wrapped, 4);
        target.confidence = res.confidence;
        target.hasAnalyzed = true;

        customSongsSession.SaveToCache(target);

        if (selectAfter)
        {
            customSongsSession.Select(target);
            lastMessage = $"解析完了&セットしました: 「{target.displayTitle}」 BPM {target.bpm:0.##} / 拍アタマ {target.firstBeatOffset * 1000.0:0}ms";
        }
        else
        {
            lastMessage = $"解析完了: 「{target.displayTitle}」 BPM {target.bpm:0.##} / 拍アタマ {target.firstBeatOffset * 1000.0:0}ms (信用度 {target.confidence:0.00})";
        }

        UpdateUI();
    }

    private void CancelAnalyze()
    {
        if (analyzeCoroutine != null)
        {
            StopCoroutine(analyzeCoroutine);
            analyzeCoroutine = null;
        }
        if (analyzingClip != null)
        {
            Destroy(analyzingClip);
            analyzingClip = null;
        }
        isAnalyzing = false;
    }

    private void RefreshList(string focusFilePath = null)
    {
        string prevPath = focusFilePath;
        if (string.IsNullOrEmpty(prevPath) && customSongsSession.hasSelectedSong)
            prevPath = customSongsSession.selectedSong.filePath;
        else if (string.IsNullOrEmpty(prevPath) && entries.Count > 0 && cursorIndex >= 0 && cursorIndex < entries.Count)
            prevPath = entries[cursorIndex].filePath;

        entries = customSongsSession.ScanCustomSongs();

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
            if (customSongsSession.hasSelectedSong)
            {
                customSongEntry sel = customSongsSession.selectedSong;
                string bpmNote = sel.hasAnalyzed ? $"BPM: {sel.bpm:0.##}" : $"仮BPM {sel.bpm:0.##}";
                sb.AppendLine($"現在の設定: カスタム [{sel.displayTitle}]({bpmNote})");
            }
            else
            {
                sb.AppendLine("現在の設定: デフォルト");
            }

            if (!string.IsNullOrEmpty(lastMessage))
                sb.AppendLine(lastMessage);

            sb.Append($"保有フォルダ: {customSongsSession.customSongFolder}");
            statusText.text = sb.ToString();
        }

        if (songListText != null)
        {
            if (entries.Count == 0)
            {
                songListText.text = "曲がありません。\n 「ファイルを追加」または「ファイルを開く」から .wav / .ogg を入れてください。";
            }

            else
            {
                int total = entries.Count;
                int visible = Math.Min(maxVisibleItem, total);
                int start = Mathf.Clamp(cursorIndex - visible / 2, 0, Math.Max(0, total - visible));

                string activeFullPath = customSongsSession.hasSelectedSong ? Path.GetFullPath(customSongsSession.selectedSong.filePath) : null;

                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"曲一覧 ({cursorIndex + 1} / {total})");
                for (int i = start; i < start + visible; i++)
                {
                    customSongEntry e = entries[i];
                    string cursor = (i == cursorIndex) ? "> " : "  ";
                    string ext = Path.GetExtension(e.filePath).ToLowerInvariant();
                    bool isActive = !string.IsNullOrEmpty(activeFullPath) && string.Equals(Path.GetFullPath(e.filePath), activeFullPath, StringComparison.OrdinalIgnoreCase);
                    string mark = isActive ? "[使用中]" : "";
                    string bpmTag = e.hasAnalyzed ? $"BPM {e.bpm:0.##}" : "未解析";
                    sb.AppendLine($"{cursor}{i + 1}. {e.displayTitle} ({ext} / {bpmTag}){mark}");
                }

                songListText.text = sb.ToString();
            }
        }

        if (detailText != null)
        {
            if (!TryGetCurrentEntry(out customSongEntry cur))
            {
                detailText.text = "カーソル中の曲: なし";
                return;
            }

            string state = isAnalyzing ? "【解析中】" :
                (previewer != null && previewer.isPlaying ? "【試聴中】" : (cur.hasAnalyzed ? "【解析済・キャッシュ保存済】" : "【未解析】"));

            detailText.text = $"選択中: {cur.displayTitle} {state}\n" +
                $"BPM: {cur.bpm:0.##} / 拍アタマオフセット: {cur.firstBeatOffset * 1000.0:0}ms ({cur.firstBeatOffset:0.000}s) / 信用度: {cur.confidence:0.00}";
        }
    }
}
