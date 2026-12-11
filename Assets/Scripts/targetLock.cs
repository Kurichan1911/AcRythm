using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class targetLock : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private playerInput input;
    [SerializeField] private Camera viewCamera;

    [Header("ロックオン距離")]
    [SerializeField] private float lockRange = 20f;
    [SerializeField] private float breakDistance = 26f;
    [SerializeField] private bool autoSwitchOnTargetDown = true;

    [Header("ターゲット切り替え")]
    [SerializeField] private float stickSwitchThreshold = 0.6f;
    [SerializeField] private float stickResetThreshold = 0.25f;
    [SerializeField] private bool enableWheelSwitch = true;

    public enemyBase currentTarget { get; private set; }
    public bool isLockedOn => currentTarget != null;
    public Vector3 targetWorldPos => currentTarget != null ? currentTarget.centerWorldPos : transform.position;

    public event Action OnLockMissed;

    private bool stickSwitched;

    private void Awake()
    {
        if (input == null) input = GetComponent<playerInput>();
        if (viewCamera == null) viewCamera = Camera.main;
    }
    void Update()
    {
        if (viewCamera == null) viewCamera = Camera.main;

        //ターゲットがいなくなった時の処理
        if (currentTarget != null)
        {
            if (currentTarget.isDown || !currentTarget.gameObject.activeInHierarchy)
                currentTarget = autoSwitchOnTargetDown ? FindBestInitialTarget() : null;
            else if (Vector3.Distance(transform.position, currentTarget.transform.position) > breakDistance)
                currentTarget = null;
        }

        //ロックオン トグル
        if (input != null && input.lockOn.pressed)
        {
            if (isLockedOn)
                ClearLock();
            else
            {
                enemyBase found = FindBestInitialTarget();
                if (found != null) currentTarget = found;
                else OnLockMissed?.Invoke();
            }
        }

        //ターゲット切り替え
        if (isLockedOn && (input == null || !input.isBlocked))
        {
            int dir = ReadSwitchDirection();
            if (dir != 0)
            {
                enemyBase next = FindSwitchTarget(dir);
                if (next != null) currentTarget = next;
            }
        }
        else stickSwitched = false;
    }

    public void ClearLock()
    {
        currentTarget = null; 
    }

    private enemyBase FindBestInitialTarget()
    {
        if (viewCamera == null) return null;

        enemyBase best = null;
        float bestScore = float.MaxValue;
        float maxDist = Mathf.Max(1f, lockRange);

        foreach (enemyBase e in enemyBase.all)
        {
            if (e == null || e.isDown || !e.gameObject.activeInHierarchy) continue;

            float dist = Vector3.Distance(transform.position, e.transform.position);
            if (dist > lockRange) continue;

            Vector3 vp = viewCamera.WorldToViewportPoint(e.centerWorldPos);
            if (vp.z <= 0f || vp.x < -0.1f || vp.x > 1.1f || vp.y < -0.1f || vp.y > 1.1f) continue;

            //画面中央に近い敵を優先する
            float centerDist = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
            float score = centerDist * 1.5f + (dist / maxDist) * 0.5f;
            if (score < bestScore)
            {
                bestScore = score;
                best = e;
            }
        }

        return best;
    }

    //ターゲットのスイッチ
    private enemyBase FindSwitchTarget(int dir)
    {
        if (currentTarget == null || viewCamera == null) return null;

        Transform camTr = viewCamera.transform;
        Vector3 currLocal = camTr.InverseTransformPoint(currentTarget.centerWorldPos);
        float currAngle = Mathf.Atan2(currLocal.x, currLocal.z) * Mathf.Rad2Deg;

        enemyBase best = null;
        float bestScore = float.MaxValue;
        float maxDist = Mathf.Max(1f, lockRange);

        foreach (enemyBase e in enemyBase.all)
        {
            if (e == null || e == currentTarget || e.isDown || !e.gameObject.activeInHierarchy) continue;

            float dist = Vector3.Distance(transform.position, e.transform.position);
            if (dist > lockRange) continue;

            Vector3 candLocal = camTr.InverseTransformPoint(e.centerWorldPos);
            float candAngle = Mathf.Atan2(candLocal.x, candLocal.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(candAngle) > 80f) continue;

            float deltaAngle = Mathf.DeltaAngle(currAngle, candAngle);
            if (dir > 0 && deltaAngle <= 1.5f) continue;
            if (dir < 0 && deltaAngle >= -1.5f) continue;

            float score = Mathf.Abs(deltaAngle) + (dist / maxDist) * 15f;
            if (score < bestScore)
            {
                bestScore = score;
                best = e;
            }
        }

        return best;
    }

    private int ReadSwitchDirection()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame) return -1;
            if (kb.rightArrowKey.wasPressedThisFrame) return 1;
        }

        if (enableWheelSwitch && Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (scrollY > 0.05f) return -1;
            if (scrollY < -0.05f) return 1;
        }

        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            float sx = pad.rightStick.ReadValue().x;
            if (!stickSwitched)
            {
                if (sx <= -stickSwitchThreshold) { stickSwitched = true; return -1; }
                if (sx >= stickSwitchThreshold) { stickSwitched = true; return 1; }
            }
            else if (Mathf.Abs(sx) <= stickResetThreshold)
                stickSwitched = false;
        }

        return 0;
    }
}
