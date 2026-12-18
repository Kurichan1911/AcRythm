using UnityEngine;
using System;
using TMPro;

public enum playerAction { Free, Holding, SubCharging, Attack, Guard, Parry, Recovery, Riposte, Down }
public enum defenceResult { Hit, Guarded, Parried, Countered }

public enum combatCue
{
    AttackJust, AttackGood, AttackOff,
    ChargeTap, ChargeRelease,
    ParrySwing, ParrySuccess,
    CounterBlock, CounterAttack,
    Riposte, Guard, Damaged
}

public struct judgeInfo
{
    public combatCue cue;
    public string title;
    public string detail;
    public int step;
    public Vector3 pos;
}

public class playerCombat : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private beatClock clock;
    [SerializeField] private playerMove playerMoveScript;
    [SerializeField] private Renderer bodyRenderer; //check status with colour
    [SerializeField] private targetLock lockOn;
    [SerializeField] private playerWeapon weaponRig;

    [Header("武器")]
    [SerializeField] private weaponData currentWeapon;
    public weaponData weapon => currentWeapon;
    public float currentAttackRange => currentWeapon != null ? currentWeapon.attackRange : attackRange;

    [Header("攻撃")]
    [SerializeField] private float attackRange = 2f;
    [SerializeField] private float attackDamage = 1f;
    [SerializeField] private double attackBeats = 1.0; //攻撃動作の長さ
    [SerializeField] private double justMs = 40; //JUST判定のズレ(ミリ秒)
    [SerializeField] private double goodMs = 90; //Good判定のズレ(ミリ秒)
    [SerializeField] private float falloffMs = 200f; //このms以上ズレたら最小倍率
    [SerializeField] private AnimationCurve damageCurve = AnimationCurve.Linear(0f, 2f, 1f, 0.5f); //X: 拍の頭からのズレ(0=ぴったり 1=falloffMs以上) Y:ダメージ倍率
    [SerializeField] private float holdSpeedMul = 0.7f; //構えホールド中の移動速度倍率
    [SerializeField] private float subChargeSpeedMul = 0.5f;
    [SerializeField] private Color subChargeColor = new Color(1f, 0.9f, 0.1f); //サブチャージ中の色

    [Header("致命攻撃")]
    [SerializeField] private float riposteRange = 3f;
    [SerializeField] private double riposteBeats = 1.0f;
    [SerializeField] private float riposteDamage = 2f;

    [Header("パリィ")]
    [SerializeField] private double parryWindow = 0.12; //入力後に判定が続く長さ(秒)
    [SerializeField] private double parryLate = 0.06; //着弾より遅く入力した場合の猶予(秒)
    [SerializeField] private double parryRecovery = 0.4; //判定後の硬直(秒)

    public double parryLateTolerance //敵が「着弾の何秒後に判定を呼ぶか」を知るため
    {
        get
        {
            double counterLate = (currentWeapon != null && currentWeapon.counterType != counterTrigger.None)
                ? currentWeapon.counterLateMs * 0.001
                : 0.0;
            return Math.Max(parryLate, counterLate);
        }
    }

    [Header("防御")]
    [SerializeField] private float guardSpeedMul = 0.4f;

    [Header("体力")]
    [SerializeField] private float maxHp = 200f;
    [SerializeField] private float guardDmgMul = 0.3f;
    public float hp { get; private set; }
    public float maximumHp => maxHp;
    public int currentSubChargeCount => subChargeCount;
    public float currentSubChargePower => subChargePower;
    public bool isCounterReady => action == playerAction.Holding && holdIsCounter;
    public bool isCounterAttack => action == playerAction.Attack && attackIsCounter;

    public playerAction action { get; private set; } = playerAction.Free;
    public event Action<judgeInfo> OnJudge;

    private double stateEndDsp; //攻撃・硬直が終わるdspTime
    private double parryStartDsp = double.NegativeInfinity; //パリィ判定開始dspTime
    private double parryEndDsp; //パリィ判定終了dspTime
    private double holdTgtPressBeat;
    private double holdPressOffsetMs;
    private float holdPressMul;
    private double chainReadyDsp; //次の攻撃・パリィを先行受付できるdspTime
    private double lastTapTargetBeat = double.NegativeInfinity; //直前のタップ攻撃で判定した拍 二重打ち防止用
    private double counterPressDsp = double.NegativeInfinity; //ホールド開始時刻 押しカウンター判定用
    private bool holdIsCounter; //押しカウンターが成立しているか判定用
    private bool pendingReleaseCounter; //離しカウンターの着弾待ち中か
    private double counterReleaseDsp = double.NegativeInfinity;　//ホールド終了時刻 離しカウンター判定用
    private double pendingReleaseResolveDsp; //この時刻まで着弾が無ければ通常攻撃とする
    private float pendingReleaseBaseDmg; //居合の基本ダメージ記憶
    private string pendingReleaseLogInfo; //通常確定時のログ文字列
    private string pendingReleaseRating;
    private string pendingReleaseDetail;
    private bool attackIsCounter; //現在のAttack動作がカウンターか
    private int subChargeCount; //現在のサブチャージ蓄積回数
    private float subChargePower; //蓄積したパワーの合計
    private float subChargePoiseTaken; //今回のサブチャージ中に受けた強靭削り値(ダメージ合計)
    private double lastSubChargeTgtBeat = double.NegativeInfinity; //直前に蓄積判定した拍を記録 連打防止用

    //------入力------
    [Header("入力")]
    [SerializeField] private playerInput input;

    void Start()
    {
        if (weaponRig == null) weaponRig = GetComponent<playerWeapon>();
        hp = maxHp;
        ApplyView();
    }
    void Update()
    {
        double now = AudioSettings.dspTime;
        if (action == playerAction.Down) return;

        bool subPressed = input.sub.pressed;
        bool subHeld = input.sub.held;
        bool attackPressed = input.attack.pressed;
        bool parryPressed = input.parry.pressed;
        bool guardHeld = input.guard.held;

        switch(action)
        {
            case playerAction.Free:
            case playerAction.Guard:
                if (parryPressed && CanParry()) StartParry(now);
                else if (subPressed && IsSubChargeWeapon()) StartSubCharge();
                else if (attackPressed) StartAttackOrRiposte(now);
                else SetAction(guardHeld ? playerAction.Guard : playerAction.Free);
                break;

            case playerAction.Holding:
                if (parryPressed && CanParry()) StartParry(now);
                else if (!input.attack.held) ReleaseHoldAttack(now);
                break;

            case playerAction.SubCharging:
                if (parryPressed && CanParry())
                {
                    ResetSubCharge();
                    StartParry(now);
                }
                else if (!IsSubChargeWeapon())
                {
                    ResetSubCharge();
                    SetAction(guardHeld ? playerAction.Guard : playerAction.Free);
                }
                else if(!subHeld)
                {
                    ReleaseSubChargeAttack(now);
                }
                else if (attackPressed)
                    OnSubChargeAttackPressed(now);
                break;

            case playerAction.Attack:
                if (now >= stateEndDsp)
                    SetAction(playerAction.Free);
                else if (now >= chainReadyDsp)
                {
                    if (parryPressed && CanParry()) StartParry(now);
                    else if (attackPressed) StartAttackOrRiposte(now);
                }
                break;

            case playerAction.Riposte:
                if (now >= stateEndDsp) SetAction(playerAction.Free);
                break;

            case playerAction.Parry:
                if (now > parryEndDsp) SetAction(playerAction.Recovery);
                break;

            case playerAction.Recovery:
                if (now >= stateEndDsp) SetAction(playerAction.Free);
                break;
        }
    }

    private void LateUpdate()
    {
        if (!pendingReleaseCounter) return;
        if (action == playerAction.Down)
        {
            pendingReleaseCounter = false;
            return;
        }
        if (AudioSettings.dspTime >= pendingReleaseResolveDsp)
            FlushPendingReleaseCounter();
    }

    private void FlushPendingReleaseCounter()
    {
        if (!pendingReleaseCounter) return;
        pendingReleaseCounter = false;
        Debug.Log(pendingReleaseLogInfo);
        NotifyJudge(CueFromRating(pendingReleaseRating), pendingReleaseRating, pendingReleaseDetail);
        ResolveWeaponAttack(pendingReleaseBaseDmg);
    }

    private void StartAttackOrRiposte(double now)
    {
        FlushPendingReleaseCounter();
        enemyBase riposteTarget = FindTarget(riposteRange, true);
        if (riposteTarget != null) StartRiposte(now, riposteTarget);
        else if (currentWeapon != null && currentWeapon.inputType == weaponInputType.Hold) StartHold(now);
        else StartAttack(now);
    }

    private void StartAttack(double now)
    {
        double durationBeats = currentWeapon != null ? currentWeapon.GetEffectiveBeats(currentWeapon.attackDuration, clock.secPerBeat) : attackBeats;
        SetAttackState(now, durationBeats);

        //ビートに合わせて最寄り拍とのズレを計算する(+=遅, -=早)
        double stepBeats = currentWeapon != null ? StepBeats() : 1.0;
        if (stepBeats <= 0.0) stepBeats = 1.0;

        double beat = BeatOf(now);
        if (beat < lastTapTargetBeat - stepBeats)
            lastTapTargetBeat = double.NegativeInfinity; //曲の再生し直し対策

        double targetBeat = Math.Round(beat / stepBeats) * stepBeats;
        if (targetBeat < lastTapTargetBeat + stepBeats * 0.5)
            targetBeat = Math.Round((lastTapTargetBeat + stepBeats) / stepBeats) * stepBeats; //同じ刻みでの二重判定を防止
        lastTapTargetBeat = targetBeat;

        double offsetMs = (beat - targetBeat) * clock.secPerBeat * 1000.0;
        double abs = Math.Abs(offsetMs);

        string rating = GetTimingRating(abs);
        float mul = EvaluateTimingMultiplier(abs);
        float weaponMul = currentWeapon != null ? currentWeapon.damageMultiplier : 1f;
        float damage = attackDamage * weaponMul * mul;

        string name = currentWeapon != null ? currentWeapon.weaponName : "なし";
        Debug.Log($"TapAttack [{name}] {rating}({offsetMs:+0;-0}ms) x{mul:0.00} = {damage:0.0}");
        NotifyJudge(CueFromRating(rating), rating, $"{offsetMs:+0;-0}ms");

        BeginWeaponAttack(now, durationBeats, damage);
    }

    private void SetAttackState(double now, double durationBeats, bool isCounter = false)
    {
        double durationSec = durationBeats * clock.secPerBeat;
        double earlyChainSec = Math.Min(goodMs * GetTimingScale() * 0.001, durationSec * 0.5);
        stateEndDsp = now + durationSec;
        chainReadyDsp = stateEndDsp - earlyChainSec;
        attackIsCounter = isCounter;
        if (action == playerAction.Attack) ApplyView();
        else SetAction(playerAction.Attack);
    }

    private void StartHold(double now)
    {
        FaceLockTarget();
        double stepBeats = StepBeats();
        if (stepBeats <= 0.0) stepBeats = 1.0;

        double pressBeat = BeatOf(now);
        holdTgtPressBeat = Math.Round(pressBeat / stepBeats) * stepBeats;
        holdPressOffsetMs = (pressBeat - holdTgtPressBeat) * clock.secPerBeat * 1000.0;
        holdPressMul = EvaluateTimingMultiplier(Math.Abs(holdPressOffsetMs));

        counterPressDsp = now;
        holdIsCounter = false;

        SetAction(playerAction.Holding);
    }

    private void ReleaseHoldAttack(double now)
    {
        if(currentWeapon == null)
        {
            holdIsCounter = false;
            SetAction(playerAction.Free);
            return;
        }

        double holdBeats = currentWeapon.GetEffectiveBeats(currentWeapon.holdLength, clock.secPerBeat);
        double targetReleaseBeat = holdTgtPressBeat + holdBeats;
        double releaseBeat = BeatOf(now);
        double releaseOffsetMs = (releaseBeat - targetReleaseBeat) * clock.secPerBeat * 1000.0;
        float releaseMul = EvaluateTimingMultiplier(Math.Abs(releaseOffsetMs));

        bool isPressCounter = holdIsCounter;
        holdIsCounter = false;

        float timingMul = holdPressMul * currentWeapon.pressWeight + releaseMul * currentWeapon.releaseWeight;
        //float counterMul = isCounter ? currentWeapon.counterDamageMultiplier : 1f;
        //float damage = attackDamage * currentWeapon.damageMultiplier * timingMul * counterMul;
        float baseDmg = attackDamage * currentWeapon.damageMultiplier * timingMul;

        string pressRating = GetTimingRating(Math.Abs(holdPressOffsetMs));
        string releaseRating = GetTimingRating(Math.Abs(releaseOffsetMs));
        string timingInfo = $"[{currentWeapon.weaponName}] 押:{pressRating}({holdPressOffsetMs:+0;-0}ms) / 離:{releaseRating}({releaseOffsetMs:+0;-0}ms)";

        double weightedAbsMs = Math.Abs(holdPressOffsetMs) * currentWeapon.pressWeight + Math.Abs(releaseOffsetMs) * currentWeapon.releaseWeight;
        string holdRating = GetTimingRating(weightedAbsMs);
        string holdDetail = $"押{holdPressOffsetMs:+0;-0} / 離{releaseOffsetMs:+0;-0}ms";

        double durationBeats = currentWeapon.GetEffectiveBeats(currentWeapon.attackDuration, clock.secPerBeat);

        //離しカウンター武器は早押し猶予分だけ着弾を待ってから判定する
        if (currentWeapon.counterType == counterTrigger.OnRelease)
        {
            FlushPendingReleaseCounter();
            SetAttackState(now, durationBeats, false);

            double waitSec = currentWeapon.counterEarlyMs * 0.001 + parryLateTolerance;
            pendingReleaseCounter = true;
            counterReleaseDsp = now;
            pendingReleaseResolveDsp = now + waitSec;
            pendingReleaseBaseDmg = baseDmg;
            pendingReleaseLogInfo = $"HoldAttack {timingInfo} x{timingMul:0.00} = {baseDmg:0.0}";
            pendingReleaseRating = holdRating;
            pendingReleaseDetail = holdDetail;

            BeginWeaponAttack(now, durationBeats, baseDmg, waitDamageResolve: true, minActiveSec: waitSec + 0.05);
            return;
        }

        float counterMul = isPressCounter ? currentWeapon.counterDamageMultiplier : 1f;
        float dmg = baseDmg * counterMul;
        SetAttackState(now, durationBeats, isPressCounter);

        string tag = isPressCounter ? "COUNTER HoldAttack" : "HoldAttack";
        Debug.Log($"{tag}{timingInfo} x {timingMul * counterMul:0.00} = {dmg:0.0}");
        if (isPressCounter)
            NotifyJudge(combatCue.CounterAttack, "COUNTER!!", holdDetail);
        else
            NotifyJudge(CueFromRating(holdRating), holdRating, holdDetail);

        BeginWeaponAttack(now, durationBeats, dmg);
    }

    private void FaceLockTarget()
    {
        if (lockOn == null || !lockOn.isLockedOn || lockOn.currentTarget == null) return;
        Vector3 toTarget = lockOn.currentTarget.transform.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(toTarget);
    }

    private void BeginWeaponAttack(double now, double durationBeats, float damage, bool waitDamageResolve = false, double minActiveSec = 0.0)
    {
        FaceLockTarget();
        if (weaponRig != null)
        {
            weaponRig.BeginSwing(now, durationBeats * clock.secPerBeat, damage, waitDamageResolve, minActiveSec);
            return;
        }

        if (!waitDamageResolve)
            ApplyAttackHit(damage);
    }

    private void ResolveWeaponAttack(float resolvedDamage)
    {
        if (weaponRig != null)
        {
            weaponRig.ResolvePendingDmg(resolvedDamage);
            return;
        }
        ApplyAttackHit(resolvedDamage);
    }

    private void CancelWeaponAttack()
    {
        if (weaponRig != null)
            weaponRig.CancelSwing();
    }

    private void AppluAttackHit(float damage)
    {
        enemyBase hitTarget = FindTarget(currentAttackRange, false);
        if (hitTarget != null) hitTarget.TakeDamage(damage);
    }

    //攻撃の当たり判定(プロトタイプ中は距離で判定している。将来的には武器モデルのコライダー判定に差し替える)
    private void ApplyAttackHit(float damage)
    {
        enemyBase hitTarget = FindTarget(currentAttackRange, false);
        if (hitTarget != null) hitTarget.TakeDamage(damage);
    }

    private float GetTimingScale()
    {
        if (currentWeapon == null || currentWeapon.timingWindowMul <= 0f) return 1f;
        return currentWeapon.timingWindowMul;
    }

    private float EvaluateTimingMultiplier(double absOffsetMs)
    {
        float effectiveFallOff = falloffMs * GetTimingScale();
        float t = Mathf.Clamp01((float)(absOffsetMs / effectiveFallOff));
        return damageCurve.Evaluate(t);
    }

    private string GetTimingRating(double absOffsetMs)
    {
        float scale = GetTimingScale();
        return absOffsetMs <= justMs * scale ? "JUST" : absOffsetMs <= goodMs * scale ? "GOOD" : "OFF";
    }

    private double BeatOf(double dsp)
    {
        return (dsp - clock.BeatToDspTime(0)) / clock.secPerBeat;
    }

    private bool CanParry()
    {
        return currentWeapon == null || currentWeapon.canParry;
    }

    private bool IsSubChargeWeapon()
    {
        return currentWeapon != null && currentWeapon.inputType == weaponInputType.SubCharge;
    }

    private void StartSubCharge()
    {
        FlushPendingReleaseCounter();
        ResetSubCharge();
        SetAction(playerAction.SubCharging);
    }
    
    private void ResetSubCharge()
    {
        subChargeCount = 0;
        subChargePower = 0f;
        subChargePoiseTaken = 0f;
        lastSubChargeTgtBeat = double.NegativeInfinity;
    }

    private void OnSubChargeAttackPressed(double now)
    {
        int maxCount = Mathf.Max(1, currentWeapon.maxSubChargeCount);
        if (subChargeCount >= maxCount)
        {
            Debug.Log($"SubCharge [{currentWeapon.weaponName}] 最大({maxCount}回)まで蓄積 離して解放");
            return;
        }

        double stepBeats = StepBeats();
        if (stepBeats <= 0.0) stepBeats = 1.0;

        double beat = BeatOf(now);
        if (beat < lastSubChargeTgtBeat - stepBeats)
            lastSubChargeTgtBeat = double.NegativeInfinity;

        double targetBeat = Math.Round(beat / stepBeats) * stepBeats;
        //同じ拍で2度押したときの重複判定防止処理
        if (targetBeat < lastSubChargeTgtBeat + stepBeats * 0.5)
            return;
        lastSubChargeTgtBeat = targetBeat;

        double offsetMs = (beat - targetBeat) * clock.secPerBeat * 1000.0;
        double abs = Math.Abs(offsetMs);
        string rating = GetTimingRating(abs);
        float tapMul = EvaluateTimingMultiplier(abs);
        float gain = tapMul * currentWeapon.subChargeStackMul;

        subChargeCount++;
        subChargePower += gain;
        ApplyView();

        Debug.Log($"SubCharge [{currentWeapon.weaponName}] ({subChargeCount}/{maxCount}) {rating}({offsetMs:+0;-0}ms) +{gain:0.00} (合計:{subChargePower:0.00})");
        NotifyJudge(combatCue.ChargeTap, $"CHARGE {subChargeCount}/{maxCount}", $"{rating}({offsetMs:+0;-0}ms)", subChargeCount);
    }

    private void ReleaseSubChargeAttack(double now)
    {
        //一度も溜めずに離した場合はキャンセル
        if (currentWeapon == null || subChargeCount <= 0)
        {
            ResetSubCharge();
            SetAction(input.guard.held ? playerAction.Guard : playerAction.Free);
            return;
        }

        double stepBeats = StepBeats();
        if (stepBeats <= 0.0) stepBeats = 1.0;

        double beat = BeatOf(now);
        double targetBeat = Math.Round(beat / stepBeats) * stepBeats;

        //最後の左クリックと同じ拍で即座に話した場合は、次の拍に対する早離しとして扱う
        if (beat >= lastSubChargeTgtBeat - stepBeats && targetBeat < lastSubChargeTgtBeat + stepBeats * 0.5)
            targetBeat = Math.Round((lastSubChargeTgtBeat + stepBeats) / stepBeats) * stepBeats;
        
        double releaseOffsetMs = (beat - targetBeat) * clock.secPerBeat * 1000.0;
        double absRelease = Math.Abs(releaseOffsetMs);
        string releaseRating = GetTimingRating(absRelease);

        //離す瞬間が拍の頭に近いほど1.0~subChargeRelesaseMaxBonus のボーナス倍率が乗る
        float effectiveFallOff = falloffMs * GetTimingScale();
        float releaseT = Mathf.Clamp01((float)(absRelease / effectiveFallOff));
        float releaseBonus = Mathf.Lerp(currentWeapon.subChargeReleaseMaxBonus, 1f, releaseT);
        
        int count = subChargeCount;
        float power = subChargePower;
        ResetSubCharge();

        float dmg = attackDamage * currentWeapon.damageMultiplier * power * releaseBonus;
        double durationBeats = currentWeapon.GetEffectiveBeats(currentWeapon.attackDuration, clock.secPerBeat);
        SetAttackState(now, durationBeats, false);

        Debug.Log($"SubCharge Release [{currentWeapon.weaponName}] 溜め:{count}回 / 離:{releaseRating}({releaseOffsetMs:+0;-0}ms, x{releaseBonus:0.00} = {dmg:0.0})");
        NotifyJudge(combatCue.ChargeRelease, $"RELEASE ({releaseRating})", $"溜め{count} / {releaseOffsetMs:+0;-0}ms", count);

        BeginWeaponAttack(now, durationBeats, dmg);
    }

    private void StartParry(double now)
    {
        FlushPendingReleaseCounter();
        CancelWeaponAttack();
        holdIsCounter = false;
        parryStartDsp = now;
        parryEndDsp = now + parryWindow;
        stateEndDsp = parryEndDsp + parryRecovery;
        SetAction(playerAction.Parry);
        NotifyJudge(combatCue.ParrySwing, "");
    }

    //範囲内で最も近い敵を探す(requireStaggeredなら崩れている敵だけが対象)
    private enemyBase FindTarget(float range, bool requireStaggered)
    {
        if (lockOn != null && lockOn.isLockedOn)
        {
            enemyBase locked = lockOn.currentTarget;
            if (locked != null && !locked.isDown && (!requireStaggered || locked.isStaggered))
            {
                if (Vector3.Distance(transform.position, locked.transform.position) <= range)
                    return locked;
            }
        }

        enemyBase best = null;
        float bestDist = range;
        foreach(enemyBase e in enemyBase.all)
        {
            if (requireStaggered && !e.isStaggered) continue;
            float d = Vector3.Distance(transform.position, e.transform.position);
            if(d <= bestDist)
            {
                best = e;
                bestDist = d;
            }
        }

        return best;
    }

    private void StartRiposte(double now, enemyBase t)
    {
        CancelWeaponAttack();
        Vector3 toEnemy = t.transform.position - transform.position;
        toEnemy.y = 0f;
        if (toEnemy.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(toEnemy);

        double durSec = riposteBeats * clock.secPerBeat;
        stateEndDsp = now + durSec;
        SetAction(playerAction.Riposte);
        if (weaponRig != null) weaponRig.BeginRiposte(now, durSec);

        Debug.Log("RIPOSTE!");
        NotifyJudge(combatCue.Riposte, "RIPOSTE!");
        float riposteMul = currentWeapon != null ? currentWeapon.riposteMultiplier : 1f;
        t.TakeRiposte(riposteDamage * riposteMul);
    }

    /// <summary>
    /// 敵が攻撃の着弾時に呼ぶメソッド。引数は着弾時のDspTime
    /// </summary>
    /// <param name="impactDspTime"></param>
    /// <returns></returns>
    public defenceResult ReceiveAttack(double impactDspTime, float damage)
    {
        if (action == playerAction.Down) return defenceResult.Hit; //倒れた後は何もしない

        if(impactDspTime >= parryStartDsp - parryLate && impactDspTime <= parryStartDsp + parryWindow)
        {
            double ms = (impactDspTime - parryStartDsp) * 1000.0;
            Debug.Log($"Parry! (入力から着弾まで{ms:0}ms)");
            NotifyJudge(combatCue.ParrySuccess, "PARRY!!", $"{ms:+0;-0}ms");
            parryStartDsp = double.NegativeInfinity;
            SetAction(playerAction.Free);
            return defenceResult.Parried;
        }

        if (action == playerAction.Holding
            && currentWeapon != null
            && currentWeapon.counterType == counterTrigger.OnPress)
        {
            double diffMs = (counterPressDsp - impactDspTime) * 1000.0;
            if(diffMs >= -currentWeapon.counterEarlyMs && diffMs <= currentWeapon.counterLateMs)
            {
                counterPressDsp = double.NegativeInfinity;
                holdIsCounter = true;
                ApplyView();
                float taken = damage * currentWeapon.counterTakenDmgMul;
                Debug.Log($"Counter Block [{currentWeapon.weaponName}] ({diffMs:+0;-0}ms) 被ダメ:[{taken:0.0}]");
                NotifyJudge(combatCue.CounterBlock, "COUNTER READY!", $"{diffMs:+0;-0}ms");
                TakeDamage(taken);
                return defenceResult.Countered;
            }
        }

        if (pendingReleaseCounter
            && currentWeapon != null
            && currentWeapon.counterType == counterTrigger.OnRelease)
        {
            double diffMs = (counterReleaseDsp - impactDspTime) * 1000.0;
            if (diffMs >= -currentWeapon.counterEarlyMs && diffMs <= currentWeapon.counterLateMs)
            {
                pendingReleaseCounter = false;
                counterReleaseDsp = double.NegativeInfinity;

                float counterDmg = pendingReleaseBaseDmg * currentWeapon.counterDamageMultiplier;
                float taken = damage * currentWeapon.counterTakenDmgMul;

                attackIsCounter = true;
                ApplyView();

                Debug.Log($"IAI COUNTER [{currentWeapon.weaponName}] (離しズレ:{diffMs:+0;-0}ms) 被ダメ:[{taken:0.0}] 与ダメ:[{counterDmg:0.0}]");
                NotifyJudge(combatCue.CounterAttack, "COUNTER READY", $"{diffMs:+0;-0}ms");
                TakeDamage(taken);
                if (action != playerAction.Down)
                    ResolveWeaponAttack(counterDmg);
                else
                    CancelWeaponAttack();

                return defenceResult.Countered;
            }
        }

        if(action == playerAction.Guard)
        {
            float taken = damage * guardDmgMul;
            Debug.Log("GUARD");
            NotifyJudge(combatCue.Guard, "GUARD");
            TakeDamage(taken);
            return defenceResult.Guarded;
        }

        if(action == playerAction.SubCharging && currentWeapon != null)
        {
            float taken = damage * currentWeapon.subChargeTakenDmgMul;
            subChargePoiseTaken += taken;

            if (subChargePoiseTaken <= currentWeapon.subChargePoise)
            {
                float remain = currentWeapon.subChargePoise - subChargePoiseTaken;
                Debug.Log($"SubCharge Armor 被ダメ:[{taken:0.0}] (強靭:{remain:0.0})");
                NotifyJudge(combatCue.Damaged, "ARMOR!");
                TakeDamage(taken);
                return defenceResult.Hit;
            }
            else
            {
                Debug.Log($"SubCharge Broken 被ダメ:[{taken:0.0}] (ひるみ チャージ中断)");
                NotifyJudge(combatCue.Damaged, "BROKEN!");
                ResetSubCharge();
                SetAction(playerAction.Free);
                TakeDamage(taken);
                return defenceResult.Hit;
            }
        }

        //Debug.Log("HIT!!");
        if (action == playerAction.Holding)
        {
            holdIsCounter = false;
            SetAction(playerAction.Free);
        }
        NotifyJudge(combatCue.Damaged, "HIT!");
        TakeDamage(damage);
        return defenceResult.Hit;
    }

    private void TakeDamage(float damage)
    {
        hp = Mathf.Max(hp - damage, 0f);
        if(hp <= 0f)
        {
            Debug.Log("PLAYER DOWN");
            pendingReleaseCounter = false;
            CancelWeaponAttack();
            SetAction(playerAction.Down);
        }
    }

    private void SetAction(playerAction next)
    {
        if (action == next) return;
        action = next;
        ApplyView();
    }

    private double StepBeats()
    {
        double stepBeats = currentWeapon.GetEffectiveBeats(currentWeapon.rhythmStep, clock.secPerBeat);
        return stepBeats;
    }

    private void ApplyView()
    {
        switch(action)
        {
            case playerAction.Free:         playerMoveScript.speedMul = 1f; SetColor(Color.white); break;
            case playerAction.SubCharging:
                playerMoveScript.speedMul = subChargeSpeedMul;
                int maxC = currentWeapon != null ? Mathf.Max(1, currentWeapon.maxSubChargeCount) : 3;
                float chargeRatio = Mathf.Clamp01((float)subChargeCount / maxC);
                SetColor(Color.Lerp(subChargeColor, new Color(1f, 0.3f, 0f), chargeRatio)); break;
            case playerAction.Guard:        playerMoveScript.speedMul = guardSpeedMul; SetColor(Color.blue); break;
            case playerAction.Attack:       playerMoveScript.speedMul = 0f; SetColor(attackIsCounter ? new Color(0.65f, 0.2f, 1f) : Color.red); break;
            case playerAction.Holding:      playerMoveScript.speedMul = holdSpeedMul; SetColor(holdIsCounter ? new Color(0.3f, 1f, 0.3f) : new Color(1f, 0.55f, 0f)); break;
            case playerAction.Parry:        playerMoveScript.speedMul = 0f; SetColor(Color.cyan); break;
            case playerAction.Recovery:     playerMoveScript.speedMul = 0f; SetColor(Color.gray); break;
            case playerAction.Riposte:      playerMoveScript.speedMul = 0f; SetColor(Color.magenta); break;
            case playerAction.Down:         playerMoveScript.speedMul = 0f; SetColor(Color.black); break;
        }
    }

    private void SetColor(Color c)
    {
        if (bodyRenderer != null) bodyRenderer.material.color = c;
    }

    private combatCue CueFromRating(string rating)
    {
        if (rating == "JUST") return combatCue.AttackJust;
        if (rating == "GOOD") return combatCue.AttackGood;
        return combatCue.AttackOff;
    }

    private void NotifyJudge(combatCue cue, string title, string detail = "", int step = 0, Vector3? pos = null)
    {
        OnJudge?.Invoke(new judgeInfo 
        { 
            cue = cue,
            title = title,
            detail = detail,
            step = step,
            pos = pos ?? transform.position        
        });
    }
}