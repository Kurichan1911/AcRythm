using JetBrains.Annotations;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Analytics;

[Serializable]
public struct weaponPose
{
    public Vector3 gripPos;
    public Vector3 gripEuler;

    public weaponPose(float px, float py, float pz, float rx, float ry, float rz)
    {
        gripPos = new Vector3(px, py, pz);
        gripEuler = new Vector3(rx, ry, rz);
    }
}

[DefaultExecutionOrder(5)]
public class playerWeapon : MonoBehaviour
{
    private const string previewObjName = "__preview_weapon__";

    //Animationステート名ハッシュ(矢印不要・つくりたいステートだけAnimatorに置けば自動で再生される)
    private static readonly int hashIdle = Animator.StringToHash("Idle");
    private static readonly int hashHold = Animator.StringToHash("Hold");
    private static readonly int hashHoldCounter = Animator.StringToHash("HoldCounter");
    private static readonly int hashIaiHold = Animator.StringToHash("IaiHold");
    private static readonly int hashSubCharge = Animator.StringToHash("SubCharge");
    private static readonly int hashAttackR = Animator.StringToHash("Attack_R");
    private static readonly int hashAttackL = Animator.StringToHash("Attack_L");
    private static readonly int hashGuard = Animator.StringToHash("Guard");
    private static readonly int hashParry = Animator.StringToHash("Parry");
    private static readonly int hashRecovery = Animator.StringToHash("Recovery");
    private static readonly int hashRiposte = Animator.StringToHash("Riposte");
    private static readonly int hashDown = Animator.StringToHash("Down");
    private static readonly int hashChargeRatio = Animator.StringToHash("ChargeRatio");

    [Header("参照")]
    [SerializeField] private playerCombat combat;
    [SerializeField] private Transform rigRoot;
    [SerializeField] private Transform swingPivot;
    [SerializeField] private Transform gripSocket;
    [SerializeField] private Material fallbackMaterial;

    [Header("Unity Animation(Animator) 連携")]
    [SerializeField] private bool useAnimator = true;
    [SerializeField] private Animator motionAnimator;
    [SerializeField, Min(0f)] private float animBlendSec = 0.08f;

    [Header("当たり判定")]
    [SerializeField] private LayerMask hitLayerMask = ~0;
    [SerializeField, Min(4f)] private float maxStepAngleDeg = 12f;

    [Header("スイング・姿勢設定規定値")]
    [SerializeField] private Vector3 pivotLocalOffset = new Vector3(0f, 0.15f, 0.15f);
    [SerializeField] private float swingArmReach = 0.45f; //武器を振るときに腕を前に出す距離
    [SerializeField, UnityEngine.Range(0.2f, 1f)] private float activeDurRatio = 0.65f;
    [SerializeField] private float minSwingSec = 0.10f;
    [SerializeField] private float maxSwingSec = 0.28f;
    [SerializeField] private float poseLerpSpeed = 18f;

    [Header("構えポーズ調整(Animationにないステートはこの数値で動かす)")]
    [SerializeField] private weaponPose idlePose = new weaponPose(0.36f, -0.10f, 0.12f, -35f, -12f, -10f);
    [SerializeField] private weaponPose holdPose = new weaponPose(0.40f, 0.08f, 0.02f, -55f, 48f, 20f);
    [SerializeField] private weaponPose holdCounterPose = new weaponPose(0.42f, 0.14f, -0.02f, -68f, 58f, 24f);
    [SerializeField] private weaponPose iaiHoldPose = new weaponPose(-0.28f, -0.14f, 0.08f, 8f, -72f, 0f);
    [SerializeField] private weaponPose subChargeStartPose = new weaponPose(0.38f, 0.16f, 0.00f, 75f, 40f, 25f);
    [SerializeField] private weaponPose guardPose = new weaponPose(0.26f, 0.02f, 0.35f, -20f, -70f, -55f);
    [SerializeField] private weaponPose parryPose = new weaponPose(0.10f, 0.16f, 0.45f, -30f, -55f, 35f);
    [SerializeField] private weaponPose recoveryPose = new weaponPose(0.46f, -0.24f, 0.12f, 25f, 45f, -30f);
    [SerializeField] private weaponPose downPose = new weaponPose(0.35f, -0.38f, 0.12f, 70f, 10f, 0f);

    private readonly HashSet<enemyBase> hitEnemies = new HashSet<enemyBase>();
    private readonly List<enemyBase> pendingHitEnemies = new List<enemyBase>();
    private readonly Collider[] overlapBuffer = new Collider[16];

    private RuntimeAnimatorController defaultController;
    private weaponData equippedData;
    private GameObject currentModelInstance;
    private weaponHitbox activeHitbox;
    private Material runtimeFallbackMat;

    private bool hasAnimIdle, hasAnimHold, hasAnimHoldCounter, hasAnimIaiHold, hasAnimSubCharge;
    private bool hasAnimAttackR, hasAnimAttackL, hasAnimGuard, hasAnimParry, hasAnimRecovery, hasAnimRiposte, hasAnimDown;
    private bool hasChargeRatioParam;
    private int activeSwingAnimHash;
    private int currentLoopAnimHash;

    private bool isSwinging;
    private bool inFollowThrough;
    private bool isRiposting;
    private double swingStartDsp;
    private double swingActiveSec;
    private double lastSwingEndDsp = double.NegativeInfinity;
    private double riposteStartDsp;
    private double riposteDurSec;

    private int swingSide = 1; //+1: 左振り, -1: 右振り
    private float lastEvaluatedT = -1f;
    private float currentDmg;
    private bool waitingDmgResolve;

    private void Awake()
    {
        if (combat == null) combat = GetComponent<playerCombat>();
        EnsureSockets();
        ClearEditorPreviewWeapon();

        if (motionAnimator != null)
            defaultController = motionAnimator.runtimeAnimatorController;
    }

    private void Start()
    {
        if (combat != null)
            SyncWeapon(combat.weapon);
    }

    public void OnDestroy()
    {
        if (currentModelInstance != null)
            Destroy(currentModelInstance);
        if (runtimeFallbackMat != null)
            Destroy(runtimeFallbackMat);
    }

    [ContextMenu("1．武器ソケットをシーン上に作成・揃える")]
    public void SetupSocketInScene()
    {
        if (combat == null) combat = GetComponent<playerCombat>();
        EnsureSockets();
        swingPivot.localPosition = pivotLocalOffset;
        swingPivot.localRotation = Quaternion.identity;
        gripSocket.localPosition = idlePose.gripPos;
        gripSocket.localRotation = Quaternion.Euler(idlePose.gripEuler);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    [ContextMenu("2．現在の武器モデルをシーン上でプレビュー表示する")]
    public void SpawnEditorPreviewWeapon()
    {
        SetupSocketInScene();
        ClearEditorPreviewWeapon();

        weaponData data = combat != null ? combat.weapon : null;
        if (data == null || data.weaponPrefab == null)
        {
            Debug.LogWarning("playerWeapon: playerCombatのCurrent Weapon、またはWeapon Prefabが未設定です。");
            return;
        }

        GameObject preview = Instantiate(data.weaponPrefab, gripSocket);
        preview.name = previewObjName;
        preview.transform.localPosition = Vector3.zero;
        preview.transform.localRotation = Quaternion.identity;
        preview.transform.localScale = Vector3.one;
    }

    [ContextMenu("3．プレビュー用モデルを消す")]
    public void ClearEditorPreviewWeapon()
    {
        if (gripSocket == null) return;
        for (int i = gripSocket.childCount - 1; i >= 0; i--)
        {
            Transform child = gripSocket.GetChild(i);
            if (child != null && child.name == previewObjName)
                DestroySafe(child.gameObject);
        }
    }

    private void EnsureSockets()
    {
        if (rigRoot == null)
        {
            Transform foundRig = transform.Find("weaponRigRoot");
            if (foundRig != null) rigRoot = foundRig;
            else
            {
                GameObject rigGo = new GameObject("weaponRigRoot");
                rigRoot = rigGo.transform;
                rigRoot.SetParent(transform, false);
                rigRoot.localPosition = Vector3.zero;
                rigRoot.localRotation = Quaternion.identity;
                rigRoot.localScale = Vector3.one;
            }
        }

        if (motionAnimator == null && rigRoot != null)
        {
            motionAnimator = rigRoot.GetComponent<Animator>();
            if (motionAnimator == null && !Application.isPlaying)
                motionAnimator = rigRoot.gameObject.AddComponent<Animator>();
        }

        if (swingPivot == null)
        {
            Transform foundPivot = rigRoot.Find("weaponSwingPivot");
            if (foundPivot != null) swingPivot = foundPivot;
            else
            {
                GameObject pivotGo = new GameObject("weaponSwingPivot");
                swingPivot = pivotGo.transform;
                swingPivot.SetParent(transform, false);
                swingPivot.localPosition = pivotLocalOffset;
                swingPivot.localRotation = Quaternion.identity;
                swingPivot.localScale = Vector3.one;
            }
        }

        if (gripSocket == null)
        {
            Transform foundGrip = swingPivot.Find("weaponGripSocket");
            if (foundGrip != null) gripSocket = foundGrip;
            else
            {
                GameObject gripGo = new GameObject("weaponGripSocket");
                gripSocket = gripGo.transform;
                gripSocket.SetParent(swingPivot, false);
                gripSocket.localPosition = new Vector3(0.36f, -0.10f, 0.12f);
                gripSocket.localRotation = Quaternion.identity;
                gripSocket.localScale = Vector3.one;
            }
        }
    }

    public void BeginSwing(
        double startDsp,
        double attackDurSec,
        float dmg,
        bool waitDmgResolve = false,
        double minActiveSec = 0.0)
    {
        if (combat != null && equippedData != combat.weapon)
            SyncWeapon(combat.weapon);

        int firstSide = (equippedData != null && equippedData.firstSwingFromLeft) ? -1 : 1;
        if (startDsp - lastSwingEndDsp > 0.7)
            swingSide = firstSide;
        else
            swingSide = -swingSide;

        float ratio = equippedData != null ? equippedData.swingDurRatio : activeDurRatio;
        float minS = equippedData != null ? equippedData.minSwingSec : minSwingSec;
        float maxS = equippedData != null ? Mathf.Max(minS, equippedData.maxSwingSec) : maxSwingSec;

        double rawActive = attackDurSec * ratio;
        double clampedActive = Math.Max(minS, Math.Min(minS, rawActive));
        swingActiveSec = Math.Max(clampedActive, minActiveSec);

        activeSwingAnimHash = 0;
        if (useAnimator && motionAnimator != null)
        {
            if (swingSide < 0 && hasAnimAttackL) activeSwingAnimHash = hashAttackL;
            else if (hasAnimAttackR) activeSwingAnimHash = hashAttackR;
            else if (hasAnimAttackL) activeSwingAnimHash = hashAttackL;
        }

        currentLoopAnimHash = 0;
        swingStartDsp = startDsp;
        lastSwingEndDsp = startDsp + swingActiveSec;
        currentDmg = dmg;
        waitingDmgResolve = waitDmgResolve;
        lastEvaluatedT = -1f;

        hitEnemies.Clear();
        pendingHitEnemies.Clear();

        isRiposting = false;
        inFollowThrough = false;
        isSwinging = true;
    }

    public void ResolvePendingDmg(float resolvedDmg)
    {
        currentDmg = resolvedDmg;
        waitingDmgResolve = false;

        for (int i = 0; i < pendingHitEnemies.Count; i++)
        {
            enemyBase e = pendingHitEnemies[i];
            if (e != null && !e.isDown)
                e.TakeDamage(currentDmg);
        }
        pendingHitEnemies.Clear();
    }

    public void BeginRiposte(double startDsp, double durSec)
    {
        CancelSwing();
        currentLoopAnimHash = 0;
        isRiposting = true;
        riposteStartDsp = startDsp;
        riposteDurSec = Math.Max(0.15, durSec);
    }

    public void CancelSwing()
    {
        isSwinging = false;
        inFollowThrough = false;
        isRiposting = false;
        waitingDmgResolve = false;
        activeSwingAnimHash = 0;
        pendingHitEnemies.Clear();
        hitEnemies.Clear();
        if (activeHitbox != null) activeHitbox.isActive = false;
    }

    private void Update()
    {
        if (combat == null) return;

        //inspector上で武器を差し替えた場合もリアルタイムでモデルを更新する
        if (equippedData != combat.weapon || currentModelInstance == null)
            SyncWeapon(combat.weapon);

        double now = AudioSettings.dspTime;

        if (isSwinging)
        {
            UpdateActiveSwing(now);
            return;
        }

        if (activeHitbox != null && activeHitbox.isActive)
            activeHitbox.isActive = false;

        if (isRiposting)
        {
            if (combat.action != playerAction.Riposte || now >= riposteStartDsp + riposteDurSec)
                isRiposting = false;
            else
            {
                ApplyRipostePose(now);
                return;
            }
        }

        if (inFollowThrough)
        {
            if (combat.action == playerAction.Attack)
            {
                EvaluateSwingAt(1f);
                return;
            }
            inFollowThrough = false;
        }

        UpdateActionPose(Time.deltaTime);
    }

    private void UpdateActiveSwing(double now)
    {
        double elapsed = Math.Max(0.0, now - swingStartDsp);
        float t = swingActiveSec > 1e-4 ? Mathf.Clamp01((float)(elapsed / swingActiveSec)) : 1f;
        float arc = equippedData != null ? equippedData.swingArcDeg : 120f;

        float fromT = lastEvaluatedT < 0f ? 0f : lastEvaluatedT;
        float angleDelta = Mathf.Abs(EvaluateCurve(t) - EvaluateCurve(fromT)) * arc;
        int angleSteps = Mathf.CeilToInt(angleDelta / Mathf.Max(4f, maxStepAngleDeg));
        int timeSteps = Mathf.CeilToInt(Mathf.Abs(t - fromT) / 0.08f);
        int steps = Mathf.Max(1, Mathf.Max(angleSteps, timeSteps));

        float hitStart = equippedData != null ? equippedData.hitStartNorm : 0.05f;
        float hitEnd = equippedData != null ? Mathf.Max(hitStart, equippedData.hitEndNorm);

        for (int s = 1; s <= steps; s++)
        {
            float subT = (lastEvaluatedT < 0f && steps == 1) ? t : Mathf.Lerp(fromT, t, (float)s / steps);
            EvaluateSwingAt(subT);

            bool inWindow = subT >= hitStart && subT <= hitEnd;
            if (inWindow && activeHitbox != null)
            {
                activeHitbox.isActive = true;
                Physics.SyncTransforms();
                activeHitbox.CheckHits(transform, overlapBuffer, hitLayerMask, hitEnemies, OnEnemyHit);
            }
        }

        if (activeHitbox != null) activeHitbox.isActive = (t >= hitStart && t <= hitEnd) && (elapsed < swingActiveSec);

        lastEvaluatedT = t;

        if (elapsed >= swingActiveSec)
        {
            isSwinging = false;
            if (activeHitbox != null) activeHitbox.isActive = false;
            inFollowThrough = true;
        }
    }

    private void EvaluateSwingAt(float normT)
    {
        if (activeSwingAnimHash != 0 && motionAnimator != null)
        {
            if (!motionAnimator.enabled) motionAnimator.enabled = true;
            motionAnimator.speed = 0f;
            motionAnimator.Play(activeSwingAnimHash, 0, Mathf.Clamp01(normT));
            motionAnimator.Update(0f);
            return;
        }

        if (motionAnimator != null && motionAnimator.enabled)
            motionAnimator.enabled = false;

        float curved = EvaluateCurve(normT);
        float arcDeg = equippedData != null ? equippedData.swingArcDeg : 120f;
        float tiltDeg = equippedData != null ? equippedData.slashTiltDeg : 15f;

        float halfArc = arcDeg * 0.5f;
        float yaw = Mathf.Lerp(halfArc * swingSide, -halfArc * swingSide, curved);
        float planeTilt = tiltDeg * swingSide;

        swingPivot.localPosition = pivotLocalOffset;
        swingPivot.localRotation = Quaternion.Euler(0f, 0f, planeTilt) * Quaternion.Euler(0f, yaw, 0f);
        gripSocket.localPosition = new Vector3(0f, 0f, swingArmReach);
        gripSocket.localRotation = Quaternion.identity;
    }

    private float EvaluateCurve(float normT)
    {
        float clamped = Mathf.Clamp01(normT);
        if (equippedData != null && equippedData.swingCurve != null && equippedData.swingCurve.length > 0)
            return equippedData.swingCurve.Evaluate(clamped);

        float inv = 1f - clamped;
        return 1f - inv * inv * inv;
    }

    private void OnEnemyHit(enemyBase enemy)
    {
        if (enemy == null || enemy.isDown) return;

        if (waitingDmgResolve)
        {
            pendingHitEnemies.Add(enemy);
            return;
        }

        enemy.TakeDamage(currentDmg);
    }

    private void ApplyRipostePose(double now)
    {
        float u = Mathf.Clamp01((float)((now - riposteStartDsp) / riposteDurSec));

        if (useAnimator && motionAnimator != null && hasAnimRiposte)
        {
            if (!motionAnimator.enabled) motionAnimator.enabled = true;
            motionAnimator.speed = 0f;
            motionAnimator.Play(hashRiposte, 0, u);
            motionAnimator.Update(0f);
            return;
        }

        if (motionAnimator != null && motionAnimator.enabled)
            motionAnimator.enabled = false;

        float thrustT = u < 0.35f ? (1f - Mathf.Pow(1f - u / 0.35f, 3f)) : 1f - Mathf.Clamp01((u - 0.35f) / 0.65f) * 0.45f;
        float reachZ = Mathf.Lerp(0.20f, swingArmReach + 0.35f, thrustT);

        swingPivot.localPosition = pivotLocalOffset;
        swingPivot.localRotation = Quaternion.identity;
        gripSocket.localPosition = new Vector3(0.12f, 0f, reachZ);
        gripSocket.localRotation = Quaternion.identity;
    }

    private void UpdateActionPose(float dt)
    {
        Vector3 targetGripPos = new Vector3(0.36f, -0.10f, 0.12f);
        Quaternion targetGripRot = Quaternion.Euler(-35f, -12f, -10f);

        switch (combat.action)
        {
            case playerAction.Holding:
                if (equippedData != null && equippedData.counterType == counterTrigger.OnRelease)
                {
                    //太刀: 左腰に引き絞る抜刀(居合)構え
                    targetGripPos = new Vector3(-0.28f, -0.14f, 0.08f);
                    targetGripRot = Quaternion.Euler(8f, -72f, 0f);
                }
                else if (combat.isCounterReady)
                {
                    //盾剣押しカウンター成立中: 深く引き絞る反撃準備構え
                    targetGripPos = new Vector3(0.42f, 0.14f, -0.02f);
                    targetGripRot = Quaternion.Euler(-68f, 58f, 24f);
                }
                else
                {
                    //直剣・盾剣ホールド: 右肩へ引き絞る構え
                    targetGripPos = new Vector3(0.40f, 0.08f, 0.02f);
                    targetGripRot = Quaternion.Euler(-55f, 48f, 20f);
                }
                break;

            case playerAction.Guard:
                targetGripPos = new Vector3(0.26f, 0.02f, 0.35f);
                targetGripRot = Quaternion.Euler(-20f, -70f, -55f);
                break;

            case playerAction.Parry:
                targetGripPos = new Vector3(0.10f, 0.16f, 0.45f);
                targetGripRot = Quaternion.Euler(-30f, -55f, -35f);
                break;

            case playerAction.Recovery:
                targetGripPos = new Vector3(0.46f, -0.24f, 0.12f);
                targetGripRot = Quaternion.Euler(25f, 45f, -30f);
                break;

            case playerAction.Down:
                targetGripPos = new Vector3(0.35f, -0.38f, 0.12f);
                targetGripRot = Quaternion.Euler(70f, 10f, 0f);
                break;
        }

        float lerp = 1f - Mathf.Exp(-poseLerpSpeed * dt);
        swingPivot.localPosition = Vector3.Lerp(swingPivot.localPosition, pivotLocalOffset, lerp);
        swingPivot.localRotation = Quaternion.Slerp(swingPivot.localRotation, Quaternion.identity, lerp);
        gripSocket.localPosition = Vector3.Lerp(gripSocket.localPosition, targetGripPos, lerp);
        gripSocket.localRotation = Quaternion.Slerp(gripSocket.localRotation, targetGripRot, lerp);
    }

    private bool TryGetActionAnimHash(out int hash)
    {
        hash = 0;
        switch (combat.action)
        {
            case playerAction.Free:
                if (hasAnimIdle) { hash = hashIdle; return true; }
                return false;

            case playerAction.Holding:
                if (equippedData != null && equippedData.counterType == counterTrigger.OnRelease && hasAnimIaiHold) { hash = hashIaiHold; return true; }
                if (combat.isCounterReady && hasAnimHoldCounter) { hash = hashHoldCounter; return true; }
                if (hasAnimHold) { hash = hashHold; return true; }
                return false;

            case playerAction.SubCharging:
                if (hasAnimSubCharge) { hash = hashSubCharge; return true; }
                return false;

            case playerAction.Guard:
                if (hasAnimGuard) { hash = hashGuard; return true; }
                return false;

            case playerAction.Parry:
                if (hasAnimParry) { hash = hashParry; return true; }
                return false;

            case playerAction.Recovery:
                if (hasAnimRecovery) { hash = hashRecovery; return true; }
                return false;

            case playerAction.Down:
                if (hasAnimDown) { hash = hashDown; return true; }
                return false;
        }
        return false;
    }

    public void SyncWeapon(weaponData data)
    {
        EnsureSockets();
        ClearEditorPreviewWeapon();
        CancelSwing();

        if (currentModelInstance != null)
        {
            Destroy(currentModelInstance);
            currentModelInstance = null;
            activeHitbox = null;
        }

        equippedData = data;
        ApplyAnimatorForWeapon(data);

        if (data != null && data.weaponPrefab != null)
        {
            currentModelInstance = Instantiate(data.weaponPrefab, gripSocket);
            currentModelInstance.transform.localPosition = Vector3.zero;
            currentModelInstance.transform.localRotation = Quaternion.identity;
            currentModelInstance.transform.localScale = Vector3.one;

            activeHitbox = currentModelInstance.GetComponent<weaponHitbox>();
            if (activeHitbox == null)
                activeHitbox = currentModelInstance.GetComponentInChildren<weaponHitbox>();
            if (activeHitbox == null)
                activeHitbox = currentModelInstance.AddComponent<weaponHitbox>();
        }
        else
        {
            currentModelInstance = BuildFallbackModel(data);
        }
    }

    private void ApplyAnimatorForWeapon(weaponData data)
    {
        hasAnimIdle = hasAnimHold = hasAnimHoldCounter = hasAnimIaiHold = hasAnimSubCharge = false;
        hasAnimAttackR = hasAnimAttackL = hasAnimGuard = hasAnimParry = hasAnimRecovery = hasAnimRiposte = hasAnimDown = false;
        hasChargeRatioParam = false;
        currentLoopAnimHash = 0;

        if (motionAnimator == null) return;

        RuntimeAnimatorController ctrl = (data != null && data.animatorOverride != null)
            ? data.animatorOverride : defaultController;

        motionAnimator.runtimeAnimatorController = ctrl;
        if (!useAnimator || ctrl == null)
        {
            motionAnimator.enabled = false;
            return;
        }

        motionAnimator.enabled = true;
        motionAnimator.Rebind();

        hasAnimIdle = motionAnimator.HasState(0, hashIdle);
        hasAnimHold = motionAnimator.HasState(0, hashHold);
        hasAnimHoldCounter = motionAnimator.HasState(0, hashHoldCounter);
        hasAnimIaiHold = motionAnimator.HasState(0, hashIaiHold);
        hasAnimSubCharge = motionAnimator.HasState(0, hashSubCharge);
        hasAnimAttackR = motionAnimator.HasState(0, hashAttackR);
        hasAnimAttackL = motionAnimator.HasState(0, hashAttackL);
        hasAnimGuard = motionAnimator.HasState(0, hashGuard);
        hasAnimParry = motionAnimator.HasState(0, hashParry);
        hasAnimRecovery = motionAnimator.HasState(0, hashRecovery);
        hasAnimRiposte = motionAnimator.HasState(0, hashRiposte);
        hasAnimDown = motionAnimator.HasState(0, hashDown);

        AnimatorControllerParameter[] parameters = motionAnimator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].nameHash == hashChargeRatio && parameters[i].type == AnimatorControllerParameterType.Float)
            {
                hasChargeRatioParam = true;
                break;
            }
        }
    }

    private GameObject BuildFallbackModel(weaponData data)
    {
        float length = data != null ? Mathf.Max(0.25f, data.bladeLength) : 1.0f;
        GameObject root = new GameObject(data != null ? $"auto_{data.weaponName}" : "auto_weapon");
        root.transform.SetParent(gripSocket, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blade.name = "blade";
        blade.transform.SetParent(root.transform, false);
        blade.transform.localPosition = new Vector3(0f, 0f, length * 0.5f);
        blade.transform.localScale = new Vector3(0.08f, 0.035f, length);

        Collider col = blade.GetComponent<Collider>();
        if (col != null) { col.enabled = false; Destroy(col); }

        Material mat = GetOrCreateFallbackMaterial();
        if (mat != null)
        {
            Renderer r = blade.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0f, length * 0.5f);
        box.size = new Vector3(0.28f, 0.35f, length);

        activeHitbox = root.AddComponent<weaponHitbox>();
        activeHitbox.SetupFallbackCollider(box);
        return root;
    }

    private Material GetOrCreateFallbackMaterial()
    {
        if (fallbackMaterial != null) return fallbackMaterial;
        if (runtimeFallbackMat != null) return runtimeFallbackMat;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        if (sh != null)
        {
            runtimeFallbackMat = new Material(sh);
            runtimeFallbackMat.color = new Color(0.82f, 0.85f, 0.90f, 1f);
        }
        return runtimeFallbackMat;
    }

    private static void DestroySafe(UnityEngine.Object @object)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }
}
