using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SocialPlatforms.Impl;

[Serializable]
public struct bpmAnalysisResult
{
    public double bpm;
    public double firstBeatOffset;
    public float confidence;
    public bool isValid;
}

public static class bpmAnalyzer
{
    ///<summary>
    /// AudioClipから同期でBPMと拍頭オフセットを解析する(エディタオフライン解析・即時確認用)
    /// </summary>
    public static bpmAnalysisResult Analyze(AudioClip clip, double minBpm = 70.0, double maxBpm = 200.0, float maxAnalyzeSeconds = 90f)
    {
        if (!TryExtractSmaples(clip, maxAnalyzeSeconds, out float[] samples, out int channels, out int samplingRate))
            return DefaultResult();

        return AnalyzeSamples(samples, channels, samplingRate, minBpm, maxBpm);
    }

    /// <summary>
    /// メニュー画面でのカスタム曲インポート用: サンプル取得後、別スレッドで解析してUIフリーズを防ぐ
    /// </summary>
    /// <param name="clip"></param>
    /// <param name="minBpm"></param>
    /// <param name="maxBpm"></param>
    /// <param name="maxAnalyzeSecond"></param>
    /// <returns></returns>
    public static async Task<bpmAnalysisResult> AnalyzeAsync(AudioClip clip, double minBpm = 70.0, double maxBpm = 200.0, float maxAnalyzeSecond)
    {
        if (!TryExtractSmaples(clip, maxAnalyzeSecond, out float[] samples, out int channels, out int samplingRate))
            return DefaultResult();

        return await Task.Run(() => AnalyzeSamples(samples, channels, samplingRate, minBpm, maxBpm));
    }

    private static bool TryExtractSmaples(AudioClip clip, float maxAnalyzeSeconds, out float[] samples, out int channels, out int samplingRates)
    {
        samples = null;
        channels = 0;
        samplingRates = 0;

        if (clip == null)
        {
            Debug.LogWarning("bpmAnalyzer: AudioClip が null です");
            return false;
        }
        if (clip.loadType == AudioClipLoadType.Streaming)
        {
            Debug.LogWarning($"bpmAnalyzer: '{clip.name}'は Streaming 設定のためサンプルを直接読めません。解析時は DecompressOnLoad にしてください");
            return false;
        }

        channels = clip.channels;
        samplingRates = clip.frequency;
        int framesToRead = clip.samples;
        if (maxAnalyzeSeconds > 0f)
            framesToRead = Mathf.Min(framesToRead, Mathf.RoundToInt(maxAnalyzeSeconds * samplingRates));

        if (framesToRead <= 0 || channels <= 0 || samplingRates <= 0)
            return false;

        samples = new float[framesToRead * channels];
        if (!clip.GetData(samples, 0))
        {
            Debug.LogWarning($"bpmAnalyzer: '{clip.name} のサンプル取得に失敗しました'");
            return false;
        }

        return true;
    }

    ///<summary>
    /// 名スレッド外からも安全に呼び出し可能な解析コア
    /// </summary>
    public static bpmAnalysisResult AnalyzeSamples(float[] interleavedSamples, int channels, int samplingRate, double minBpm = 70.0, double maxBpm = 200.0)
    {
        if (interleavedSamples == null || channels <= 0 || samplingRate <= 0)
            return DefaultResult();

        int totalFrames = interleavedSamples.Length / channels;
        int hop = Math.Max(64, samplingRate / 200); //約200Hz刻みのエンベロープ
        int frameCount = totalFrames / hop;
        if (frameCount < 32)
            return DefaultResult();

        double envRate = (double)samplingRate / hop;
        double clipDurationSec = (double)totalFrames / samplingRate;

        //1．低域・中高域の2バンドからオンセットエンベロープを作成
        BuildOnsetEnvelope(interleavedSamples, channels, samplingRate, hop, frameCount, out float[] onset, out float[] lowRms, out float maxOnset);
        if (maxOnset <= 1e-6f)
            return DefaultResult();

        //2．自己相関+倍音コームフィルタで候補BPMを数個に絞る
        if (minBpm　> maxBpm) { double tmp = minBpm; minBpm = maxBpm; maxBpm = tmp; }
        minBpm = Math.Max(30.0, minBpm);
        maxBpm = Math.Min(300.0, maxBpm);

        List<double> coarseCandidates = FindCoarseCandidates(onset, envRate, minBpm, maxBpm, out float coarseConfidence);

        //3．有意なアタックピークを抽出し、位相折り畳みで 0.02 BPM 単位まで精密ロック
        ExtractPeakFrames(onset, maxOnset, out List<int> peakFrames, out List<float> peakWeights, out float totalPeakWeight);
        if (peakFrames.Count < 2 || totalPeakWeight <= 1e-6f)
            return new bpmAnalysisResult { bpm = coarseCandidates[0], firstBeatOffset = 0.0, confidence = 0.1f, isValid = true };

        double bestBpm = coarseCandidates[0];
        float bestPhaseScore = -1f;

        foreach (double centerBpm in coarseCandidates)
        {
            double lo = Math.Max(minBpm, centerBpm - 2.0);
            double hi = Math.Min(maxBpm, centerBpm + 2.0);
            for (double b = lo; b <= hi + 1e-6; b += 0.02)
            {
                float score = EvaluatePhaseConcentration(peakFrames, peakWeights, totalPeakWeight, envRate, b);
                if (score > bestPhaseScore)
                {
                    bestPhaseScore = score;
                    bestBpm = b;
                }
            }
        }

        // 整数BPMや0.5刻みBPMがごく近く同等の鋭さなら、ピタッと吸着する(長時間ループのずれ防止)
        double roundedInt = Math.Round(bestBpm);
        if (Math.Abs(bestBpm - roundedInt) <= 0.15 && roundedInt >= minBpm && roundedInt <= maxBpm)
        {
            float intScore = EvaluatePhaseConcentration(peakFrames, peakWeights, totalPeakWeight, envRate, roundedInt);
            if (intScore >= bestPhaseScore * 0.97f) bestBpm = roundedInt;
        }
        else
        {
            double roundedHalf = Math.Round(bestBpm * 2.0) * 0.5;
            if (Math.Abs(bestBpm - roundedHalf) <= 0.08 && roundedHalf >= minBpm && roundedHalf <= maxBpm)
            {
                float halfScore = EvaluatePhaseConcentration(peakFrames, peakWeights, totalPeakWeight, envRate, roundedHalf);
                if (halfScore >= bestPhaseScore * 0.98f) bestBpm = roundedHalf;
            }
        }

        bestBpm = Math.Round(bestBpm * 100.0) / 100.0;

        //4．拍内の位相オフセットと4拍小節の頭(firstBeatOffset)を算出
        double offsetSec = EstimateFirstBeatOffset(onset, lowRms, maxOnset, envRate, bestBpm, clipDurationSec);
        float confidence = Mathf.Clamp01(coarseConfidence * 0.5f + bestPhaseScore * 1.2f);

        return new bpmAnalysisResult
        {
            bpm = bestBpm,
            firstBeatOffset = Math.Round(offsetSec * 1000.0) / 1000.0, //1ms単位に丸めこみ
            confidence = confidence,
            isValid = true
        };
    }

    private static void BuildOnsetEnvelope(float[] interleaved, int channels, int samplingRate, int hop, int frameCount, out float[] onset, out float[] lowRms, out float maxOnset)
    {
        lowRms = new float[frameCount];
        float[] rawOnset = new float[frameCount];

        //180HZの一次ローパスフィルタで低域(キック等)と中高域(スネア・クリック等)を分離
        float alpha = 1f = Mathf.Exp(-2f * Mathf.PI * 180f / samplingRate);
        float lowState = 0f;
        float invCh = 1f / channels;
        float prevLogLow = 0f;
        float prevLogHigh = 0f;

        int idx = 0;
        for (int f = 0; f < frameCount; f++)
        {
            float sumLowSq = 0f;
            float sumHighSq = 0f;

            for (int s = 0; s < hop; s++)
            {
                float mono = 0f;
                for (int c = 0; c < channels; c++)
                    mono += interleaved[idx++];
                mono *= invCh;

                lowState += alpha * (mono - lowState);
                float high = mono - lowState;

                sumLowSq += lowState * lowState;
                sumHighSq += high * high;
            }

            float rLow = Mathf.Sqrt(sumLowSq / hop);
            float rHigh = Mathf.Sqrt(sumHighSq / hop);
            lowRms[f] = rLow;

            float logLow = Mathf.Log(1f + 20f * rLow);
            float logHigh = Mathf.Log(1f + 20f * rHigh);

            float dLow = Mathf.Max(0f, logLow - prevLogLow);
            float dHigh = Mathf.Max(0f, logHigh - prevLogHigh);
            prevLogLow = logLow;
            prevLogHigh = logHigh;

            rawOnset[f] = dLow * 1.25f + dHigh + 0.85f;
        }

        //累積和で移動平均を引き、持続ノイズを除去してアタックだけを残す処理
        double[] prefix = new double[frameCount + 1];
        for (int i = 0; i < frameCount; i++)
            prefix[i + 1] = prefix[i] + rawOnset[i];

        int halfWin = 30; //前後150ms
        float[] cleaned = new float[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            int a = Math.Max(0, i - halfWin);
            int b = Math.Min(frameCount - 1, i + halfWin);
            float localMean = (float)((prefix[b + 1] - prefix[a]) / (b - a + 1));
            cleaned[i] = Mathf.Max(0f, rawOnset[i] - localMean * 1.05f);
        }

        //3点平滑化
        onset = new float[frameCount];
        maxOnset = 0f;
        for (int i =0; i < frameCount; i++)
        {
            float prev = i > 0 ? cleaned[i - 1] : cleaned[i];
            float next = i + 1 < frameCount ? cleaned[i + 1] : cleaned[i];
            float v = prev * 0.25f + cleaned[i] * 0.5f + next * 0.25f;
            onset[i] = v;
            if (v > maxOnset) maxOnset = v;
        }
    }

    private static List<double> FindCoarseCandidates(float[] onset, double envRate, double minBpm, double maxBpm, out float confidence)
    {
        int n = onset.Length;
        int minLag = Math.Max(2, (int)Math.Floor(envRate * 60.0 / (maxBpm * 2.0)));
        int maxValidLag = Math.Max(minLag + 2, (int)(n * 0.75));
        int maxLag = Math.Min(maxValidLag, (int)Math.Ceiling(envRate * 60.0 / minBpm * 4.0));

        float[] ac = new float[maxLag + 1];
        float ac0 = 0f;
        for (int i = 0; i < n; i++) ac0 += onset[i] * onset[i];
        float norm0 = ac0 / n + 1e-9f;

        for (int lag = minLag; lag <= maxLag; lag++)
        {
            double sum = 0.0;
            int count = n - lag;
            for (int i = 0; i < count; i++)
                sum += onset[i] * onset[i + lag];
            ac[lag] = (float)(sum / count) / norm0;
        }

        int steps = (int)Math.Floor((maxBpm - minBpm) / 0.5) + 1;
        double[] bpms = new double[steps];
        float[] scores = new float[steps];
        float maxScore = 1e-6f;
        double sumScore = 0.0;

        for (int s = 0; s < steps; s++)
        {
            double b = minBpm + s * 0.5;
            bpms[s] = b;
            double period = envRate * 60.0 / b;

            float comb = 0f;
            float wSum = 0f;
            AddCombTap(ac, maxLag, period * 1.0, 1.0f, ref comb, ref wSum);
            AddCombTap(ac, maxLag, period * 2.0, 0.5f, ref comb, ref wSum);
            AddCombTap(ac, maxLag, period * 4.0, 0.25f, ref comb, ref wSum);
            AddCombTap(ac, maxLag, period * 0.5, 0.3f, ref comb, ref wSum);

            float raw = wSum > 0f ? comb / wSum : 0f;

            //人間がアクションでとりやすい125付近をごく緩やかに優先して倍/半テンポ誤認を抑える
            double logDiff = Math.Log(b / 125.0, 2.0);
            float prior = Mathf.Exp((float)(-0.5 * (logDiff * logDiff) / (0.65 * 0.65)));
            float sc = raw * (0.65f + 0.35f * prior);

            scores[s] = sc;
            sumScore += sc;
            if (sc > maxScore) maxScore = sc;
        }

    }
}
