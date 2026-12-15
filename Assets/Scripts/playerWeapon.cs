using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(5)]
public class playerWeapon : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private playerCombat combat;
    [SerializeField] private Transform swingPivot;
    [SerializeField] private Transform gripSocket;
    [SerializeField] private Material fallbackMaterial;

    [Header("当たり判定")]
    [SerializeField] private LayerMask hitLayerMask = ~0;
    [SerializeField, Min(4f)] private float maxStepAngleDeg = 12f;

    [Header("スイング・姿勢設定")]
    [SerializeField] private Vector3 pivotLocalOffset = new Vector3(0f, 0.15f, 0.15f);
    [SerializeField] private float swingArmReach = 0.45f; //武器を振るときに腕を前に出す距離
    [SerializeField, Range(0.2f, 1f)] private float activeDurRatio = 0.65f;
    [SerializeField] private float minSwingSec = 0.10f;
    [SerializeField] private float maxSwingSec = 0.28f;
    [SerializeField] private float poseLerpSpeed = 18f;

    private readonly HashSet<enemyBase> hitEnemies = new HashSet<enemyBase>();
    private readonly List<enemyBase> pendingHitEnemies = new List<enemyBase>();
    private readonly Collider[] overlapBuffer = new Collider[16];

    private weaponData equippedData;
    private GameObject currentModelInstance;
    private weaponHitbox activeHitBox;
    private Material runtimeFallbackMat;

    private bool isSwinging;
    private bool inFollowThrough;
    private bool isRiposting;
    private double swingStartDsp;
    private double swingActiveSec;
    private double lastSwingEndDsp = double.NegativeInfinity;
    private double riposteStartDsp;
    private double riposteDurSec;

    private int swingSide = 1; //+1: 左振り, -1: 右振り
    private float lastEvaluatedT = 1f;
    private float currentDmg;
    private bool waitingDmgResolve;

    private void Awake()
    {
        if (combat == null) combat = GetComponent<playerCombat>();
        EnsureSockets();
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

    private void EnsureSockets()
    {
        if (swingPivot == null)
        {
            GameObject pivotGo = new GameObject("weaponSwingPivot");
            swingPivot = pivotGo.transform;
            swingPivot.SetParent(transform, false);
            swingPivot.localPosition = pivotLocalOffset;
            swingPivot.localRotation = Quaternion.identity;
            swingPivot.localScale = Vector3.one;
        }


    }

    void Update()
    {
        
    }
}
