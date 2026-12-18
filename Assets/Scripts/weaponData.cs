using UnityEngine;

public enum weaponInputType
{
    Tap,        //短剣などタップ系武器
    Hold,       //直剣、太刀などホールド系武器
    SubCharge   //大剣や大槌など複ボタン系武器
}

public enum counterTrigger
{
    None,       //カウンター判定なし
    OnPress,    //押す瞬間にカウンター判定
    OnRelease   //離す瞬間にカウンター判定
}

[CreateAssetMenu(menuName = "Rhythm/Weapon Data", fileName = "newWeaponData")]
public class weaponData : ScriptableObject
{
    [Header("基本")]
    public string weaponName = "直剣";
    public weaponInputType inputType = weaponInputType.Hold;
    public bool canParry = true; //パリィ可否(大剣と太刀は false )

    [Header("攻撃性能")]
    public float damageMultiplier = 1.0f; //通常攻撃力の倍率
    public float attackRange = 2.0f; //攻撃距離
    public beatTime attackDuration = new beatTime { beat = 1, subdivision = 1, subIndex = 0 }; //攻撃動作の長さ
    public float riposteMultiplier = 1.0f; //致命攻撃の倍率

    [Header("リズム／ホールド")]
    public beatTime rhythmStep = new beatTime { beat = 1, subdivision = 1, subIndex = 0 }; //判定の基準になる刻み(4分=拍, 8分=subdivision:2 subIndex=1)
    public beatTime holdLength = new beatTime { beat = 1, subdivision = 1, subIndex = 0 }; //ホールド系の長押しの長さ(直剣1拍)
    [Range(0f, 1f)] public float pressWeight = 0.5f;    //ホールド判定の押す側の重み(離す側はholdLengthから自動計算)
    public bool allowStepDoubling = true;               //高BPMで最短入力間隔を下回ったら2倍の長さで判定するかどうか
    public float minIntervalMs = 150f;                  //最短入力間隔の目安(ms)
    [Min(0.1f)] public float timingWindowMul = 1.0f;    //タイミング判定の許容幅倍率(1.0が標準で、小さいほど厳しく大きいほど緩い)

    [Header("カウンター(調整前)")]
    public counterTrigger counterType = counterTrigger.None;
    public float counterEarlyMs = 40f;      //着弾よりも速く押した場合の猶予(ms)
    public float counterLateMs = 50f;       //着弾よりも遅く押した場合の猶予(ms)
    public float counterDamageMultiplier = 2.0f; //カウンター成功時の攻撃倍率
    [Range(0f, 1f)] public float counterTakenDmgMul = 0.15f; //カウンター成功時の被ダメージ倍率

    [Header("サブチャージ")]
    [Min(1)] public int maxSubChargeCount = 3; //最大蓄積回数
    public float subChargeStackMul = 0.8f;　//蓄積一回当たりの威力係数
    [Min(1f)] public float subChargeReleaseMaxBonus = 1.5f; //解放を拍の頭に合わせたときの最大ボーナス係数
    [Range(0f, 1f)] public float subChargeTakenDmgMul = 0.8f; //チャージ中の被ダメージ倍率(0.8 = 20%軽減)
    [Min(0f)] public float subChargePoise = 20f;　//チャージ中のひるみ耐久値(受けたダメージがこれを超えるとひるむ)

    [Header("モデル・当たり判定")]
    public GameObject weaponPrefab;
    [Min(0.2f)] public float bladeLength = 1.0f;

    [Header("武器ごとのモーション調整")]
    //UnityのAnimationを使う場合
    [Range(40f, 200f)] public float swingArcDeg = 120f; //スイング時の振り幅角度(°)
    [Range(-90f, 90f)] public float slashTiltDeg = 15f; //斬撃の傾き(0=水平, +25=右上→左下袈裟, +85=縦叩き付け, -25=斬り上げ)
    public bool firstSwingFromLeft = false; //trueにすると初段を左から斬る
    [Range(0.15f, 1.5f)] public float swingDurRatio = 0.65f; //attackDurationに対するスイング動作の長さ割合
    [Min(0.05f)] public float minSwingSec = 0.10f; //高BPM時の最短スイング秒数
    [Min(0.05f)] public float maxSwingSec = 0.30f; //低BPM時の最長スイング秒数
    public AnimationCurve swingCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2.5f), new Keyframe(1f, 1f, 0f, 0f)); //スイング速度カーブ(横0~1: 時間, 縦0~1: 振り進み具合)
    [Range(0f, 1f)] public float hitEndDown = 0.90f; //スイングの何割目で当たり判定をオフにするか(0~1)

    public float releaseWeight => 1f - pressWeight;


    ///<summary>
    ///最短入力間隔ルールを適用した実行の値を返す。
    ///高BPMで、minIntervalMs未満になる場合は2倍ずつ伸ばす。
    /// </summary>
    public double GetEffectiveBeats(beatTime baseLength, double secPerBeat)
    {
        double beats = baseLength.ToBeats();
        if (!allowStepDoubling || beats <= 0.0 || minIntervalMs <= 0f || secPerBeat <= 0.0)
            return beats;

        while (beats * secPerBeat * 1000.0 < minIntervalMs)
            beats *= 2.0;

        return beats;
    }

    private void OnValidate()
    {
        if (!attackDuration.IsValid)
            Debug.LogWarning($"{name}: attackDuration の分割数は{beatTime.ticksPerBeat}を割り切れる数にしてください。", this);
        if (!rhythmStep.IsValid)
            Debug.LogWarning($"{name}: rhythmStep の分割数は{beatTime.ticksPerBeat}を割り切れる数にしてください。", this);
        if (inputType == weaponInputType.Hold && !holdLength.IsValid)
            Debug.LogWarning($"{name}: holdLength の分割数は{beatTime.ticksPerBeat}を割り切れる数にしてください。", this);
    }
}