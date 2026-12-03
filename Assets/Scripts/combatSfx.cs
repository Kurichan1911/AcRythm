using System;
using System.ComponentModel.Design.Serialization;
using UnityEngine;

[Serializable]
public class sfxSlot
{
    public AudioClip clip;
    public bool is3D = true;
    [Range(0f, 1.5f)] public float volume = 0.85f;
    [Range(0.5f, 2f)] public float pitch = 1.0f;

    [NonSerialized] public AudioClip fallbackClip;
}

public class combatSfx : MonoBehaviour
{
    public static combatSfx instance { get; private set; }

    [Header("参照")]
    [SerializeField] private playerCombat combat;

    [Header("全体音量")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 0.8f;

    [Header("3Dサウンド設定(初期値)")]
    [SerializeField, Range(0f, 1f)] private float spatialBlend3D = 1.0f; //1.0で完全ステレオ定位
    [SerializeField] private float minDistance3D = 6f; //この距離以内は距離減衰なし
    [SerializeField] private float maxDistance3D = 30f; //減衰しきってこの距離以降は聴こえない
    [SerializeField, Min(2)] private int poolSize3D = 6; //複数の3D音が同時になっても位置が飛ばないためのプール数

    [Header("音源データスロット")]
    [SerializeField] private sfxSlot attackJust = new sfxSlot { is3D = true, volume = 0.9f };
    [SerializeField] private sfxSlot attackGood = new sfxSlot { is3D = true, volume = 0.75f };
    [SerializeField] private sfxSlot attackOff = new sfxSlot { is3D = true, volume = 0.6f };
    [SerializeField] private sfxSlot chargeTap = new sfxSlot { is3D = false, volume = 0.8f };
    [SerializeField] private sfxSlot chargeRelease = new sfxSlot { is3D = true, volume = 1f };
    [SerializeField] private sfxSlot parrySwing = new sfxSlot { is3D = true, volume = 0.5f };
    [SerializeField] private sfxSlot parrySuccess = new sfxSlot { is3D = true, volume = 1f };
    [SerializeField] private sfxSlot counterBlock = new sfxSlot { is3D = true, volume = 0.95f };
    [SerializeField] private sfxSlot counterAttack = new sfxSlot { is3D = true, volume = 1f };
    [SerializeField] private sfxSlot riposte = new sfxSlot { is3D = true, volume = 1f };
    [SerializeField] private sfxSlot guard = new sfxSlot { is3D = true, volume = 0.75f };
    [SerializeField] private sfxSlot damaged = new sfxSlot { is3D = true, volume = 0.85f };
    [SerializeField] private sfxSlot enemyWindup = new sfxSlot { is3D = true, volume = 0.75f };

    private AudioSource uiSourceMain;
    private AudioSource uiSourcePitched;
    private AudioSource[] pool3D;
    private int poolIndex;

    private void Awake()
    {
        instance = this;

        //2D専用の子AudioSource
        uiSourceMain = CreateChildSource("sfx2D_Main", false);
        uiSourcePitched = CreateChildSource("sfx2D_Pitched", false);

        //3D専用の子AudioSourceプール
        int count = Mathf.Max(2, poolSize3D);
        pool3D = new AudioSource[count];
        for (int i = 0; i < count; i++)
            pool3D[i] = CreateChildSource($"sfx3D_{i}", true);

        BuildFallbackClips();
    }

    private void OnEnable()
    {
        if (combat != null) combat.OnJudge += HandleJudge;
        enemyAttacker.OnEnemyWindup += HandleEnemyWindup;
    }

    private void OnDisable()
    {
        if (combat != null) combat.OnJudge -= HandleJudge;
        enemyAttacker.OnEnemyWindup -= HandleEnemyWindup;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;

        DestroyFallback(attackJust);
        DestroyFallback(attackGood);
        DestroyFallback(attackOff);
        DestroyFallback(chargeTap);
        DestroyFallback(chargeRelease);
        DestroyFallback(parrySwing);
        DestroyFallback(parrySuccess);
        DestroyFallback(counterBlock);
        DestroyFallback(counterAttack);
        DestroyFallback(riposte);
        DestroyFallback(guard);        
        DestroyFallback(damaged);        
        DestroyFallback(enemyWindup);        
    }

    private void HandleEnemyWindup(Vector3 enemyWorldPos)
    {
        PlaySlot(enemyWindup, enemyWorldPos);
    }

    private void HandleJudge(judgeInfo info)
    {
        Vector3 pos = info.pos;
        switch(info.cue)
        {
            case combatCue.AttackJust:      PlaySlot(attackJust, pos); break;
            case combatCue.AttackGood:      PlaySlot(attackGood, pos); break;
            case combatCue.AttackOff:       PlaySlot(attackOff, pos); break;
            case combatCue.ChargeTap:
                float stepPitch = 1f + Mathf.Clamp(info.step - 1, 0, 4) * 0.15f;
                PlaySlot(chargeTap, pos, stepPitch);
                break;
            case combatCue.ChargeRelease:   PlaySlot(chargeRelease, pos); break;
            case combatCue.ParrySwing:      PlaySlot(parrySwing, pos); break;
            case combatCue.ParrySuccess:    PlaySlot(parrySuccess, pos); break;
            case combatCue.CounterBlock:    PlaySlot(counterBlock, pos); break;
            case combatCue.CounterAttack:   PlaySlot(counterAttack, pos); break;
            case combatCue.Riposte:         PlaySlot(riposte, pos); break;
            case combatCue.Guard:           PlaySlot(guard, pos); break;
            case combatCue.Damaged:         PlaySlot(damaged, pos); break;
        }
    }

    /// <summary>
    /// スロットの設定に応じて2Dまたは3D座標で再生する
    /// </summary>
    /// <param name="slot"></param>
    /// <param name="worldPos"></param>
    /// <param name="extraPitch"></param>
    public void PlaySlot(sfxSlot slot, Vector3 worldPos, float extraPitch = 1f)
    {
        if (slot == null) return;
        AudioClip c = slot.clip != null ? slot.clip : slot.fallbackClip;
        if (c == null) return;

        float vol = slot.volume * masterVolume;
        float targetPitch = slot.pitch * extraPitch;

        if (slot.is3D)
            PlayAt3D(c, worldPos, vol, targetPitch);
        else
            PlayUi(c, vol, targetPitch);
    }

    /// <summary>
    /// UI系効果音など、ゲーム内の座標にかかわらず2Dで再生する
    /// </summary>
    /// <param name="clip"></param>
    /// <param name="volume"></param>
    /// <param name="pitch"></param>
    public void PlayUi(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        if (Mathf.Approximately(pitch, 1f))
        {
            uiSourceMain.PlayOneShot(clip, volume);
        }
        else
        {
            uiSourcePitched.pitch = pitch;
            uiSourcePitched.PlayOneShot(clip, volume);
        }
    }

    /// <summary>
    /// 指定したワールド座標から3Dポジショニングでステレオ再生する
    /// </summary>
    /// <param name="clip"></param>
    /// <param name="worldPos"></param>
    /// <param name="volume"></param>
    /// <param name="pitch"></param>
    public void PlayAt3D(AudioClip clip, Vector3 worldPos, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || pool3D == null || pool3D.Length == 0) return;

        AudioSource src = pool3D[poolIndex];
        poolIndex = (poolIndex + 1) % pool3D.Length;

        src.transform.position = worldPos;
        src.spatialBlend = spatialBlend3D;
        src.minDistance = minDistance3D;
        src.maxDistance = Mathf.Max(minDistance3D + 0.1f, maxDistance3D);
        src.pitch = pitch;
        src.PlayOneShot(clip, volume);
    }

    private AudioSource CreateChildSource(string objName, bool spatial3D)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        if (spatial3D)
        {
            src.spatialBlend = spatialBlend3D;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDistance3D;
            src.maxDistance = Mathf.Max(minDistance3D + 0.1f, maxDistance3D);
            src.dopplerLevel = 0f; //効果音のピッチがカメラ移動で歪まないように0にする
        }
        else
        {
            src.spatialBlend = 0f;
        }
        return src;
    }

    private void DestroyFallback(sfxSlot slot)
    {
        if (slot != null && slot.fallbackClip != null)
            Destroy(slot.fallbackClip);
    }

    //仮音合成
    private void BuildFallbackClips()
    {
        const int sr = 48000;

        attackJust.fallbackClip = MakeClip("sfx_just", 0.15f, sr, t =>
            (Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.45f) * Mathf.Exp(-t * 24f)
            + HashNoise(t) * 0.35f * Mathf.Exp(-t * 80f));

        attackGood.fallbackClip = MakeClip("sfx_good", 0.10f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(380f, 240f, t * 10f) * t) * 0.7f * Mathf.Exp(-t * 32f)
            + HashNoise(t) * 0.25f * Mathf.Exp(-t * 90f));

        attackOff.fallbackClip = MakeClip("sfx_off", 0.08f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(180f, 110f, t * 12f) * t) * 0.65f * Mathf.Exp(-t * 40f));

        chargeTap.fallbackClip = MakeClip("sfx_chargeTap", 0.16f, sr, t =>
            (Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.35f) * Mathf.Exp(-t * 20f));

        chargeRelease.fallbackClip = MakeClip("sfx_chargeRelease", 0.30f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 70f, t * 3.3f) * t) * 0.7f * Mathf.Exp(-t * 9f)
            + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.35f * Mathf.Exp(-t * 14f)
            + HashNoise(t) * 0.4f * Mathf.Exp(-t * 30f));

        parrySwing.fallbackClip = MakeClip("sfx_parrySwing", 0.07f, sr, t =>
            HashNoise(t) * 0.35f * Mathf.Sin(Mathf.Clamp01(t / 0.07f) * Mathf.PI));

        parrySuccess.fallbackClip = MakeClip("sfx_parrySuccess", 0.32f, sr, t =>
            (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.4f
            + Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * 0.35f
            + Mathf.Sin(2f * Mathf.PI * 2093f * t) * 0.25f
            + Mathf.Sin(2f * Mathf.PI * 2793.8f * t) * 0.2f) * Mathf.Exp(-t * 11f)
            + HashNoise(t) * 0.45f * Mathf.Exp(-t * 30f));

        counterBlock.fallbackClip = MakeClip("sfx_counterBlock", 0.20f, sr, t =>
            (Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.5f
            + Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.4f
            + Mathf.Sin(2f * Mathf.PI * 1568f * t) * 0.3f) * Mathf.Exp(-t * 16f));

        counterAttack.fallbackClip = MakeClip("sfx_counterAttack", 0.26f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(1100f, 180f, Mathf.Clamp01(t * 5f)) * t) * 0.55f * Mathf.Exp(-t * 12f)
            + Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.35f * Mathf.Exp(-t * 15f)
            + HashNoise(t) * 0.4f * Mathf.Exp(-t * 45f));

        riposte.fallbackClip = MakeClip("sfx_riposte", 0.38f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 52f, Mathf.Clamp01(t * 3f)) * t) * 0.75f * Mathf.Exp(-t * 7f)
            + (Mathf.Sin(2f * Mathf.PI * 587.3f * t) + Mathf.Sin(2f * Mathf.PI * 880f * t)) * 0.25f * Mathf.Exp(-t * 12f)
            + HashNoise(t) * 0.45f * Mathf.Exp(-t * 35f));

        guard.fallbackClip = MakeClip("sfx_guard", 0.11f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 90f, t * 9f) * t) * 0.7f * Mathf.Exp(-t * 28f)
            + HashNoise(t) * 0.3f * Mathf.Exp(-t * 70f));

        damaged.fallbackClip = MakeClip("sfx_damaged", 0.16f, sr, t =>
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(145f, 60f, t * 6f) * t) * 0.75f * Mathf.Exp(-t * 20f)
            + HashNoise(t) * 0.45f * Mathf.Exp(-t * 40f));

        enemyWindup.fallbackClip = MakeClip("sfx_Windup", 0.12f, sr, t =>
            (Mathf.Sin(2f * Mathf.PI * 987.8f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1480f * t) * 0.35f) * Mathf.Exp(-t * 26f));
    }

    private AudioClip MakeClip(string clipName, float seconds, int samplingRate, Func<float, float> wave)
    {
        int count = Mathf.Max(64, Mathf.RoundToInt(seconds * samplingRate));
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = (float)i / samplingRate;
            float attack = Mathf.Clamp01(t / 0.002f);
            data[i] = Mathf.Clamp(wave(t) * attack, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create(clipName, count, 1, samplingRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private float HashNoise(float t)
    {
        return Mathf.Sin(t * 12989.8f) * 43758.5453f % 1f * 2f - 1f;
    }

    void Start()
    {
        
    }

    void Update()
    {
        
    }
}
