using UnityEngine;
using UnityEngine.InputSystem;

public class followCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float distance = 5f;
    [SerializeField] private float pivotHeight = 1.5f;
    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float stickSensitivity = 120f;
    [SerializeField] private float minPitch = -20f;
    [SerializeField] private float maxPitch = 60f;

    [Header("ターゲット")]
    [SerializeField] private targetLock lockOn;
    [SerializeField] private float lockFollowSpeed = 12f;
    [SerializeField] private float lockPitchOffset = 8f;
    [SerializeField] private float resetYawSpeed = 14f;

    private float yaw;
    private float pitch = 15f;
    private bool isResettingYaw;
    private float resetTargetYaw;

    void Start()
    {
        if (target != null) yaw = target.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked; //lock cursor.
        Cursor.visible = false; //hide cursor.
    }

    private void OnEnable()
    {
        if (lockOn != null) lockOn.OnLockMissed += StartResetBehindTarget;
    }

    private void OnDisable()
    {
        if (lockOn != null) lockOn.OnLockMissed -= StartResetBehindTarget;
    }

    private void StartResetBehindTarget()
    {
        if (target == null) return;
        isResettingYaw = true;
        resetTargetYaw = target.eulerAngles.y;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 pivot = target.position + Vector3.up * pivotHeight;

        if (lockOn != null && lockOn.isLockedOn)
        {
            isResettingYaw = false;
            Vector3 toEnemy = lockOn.targetWorldPos - pivot;
            if (toEnemy.sqrMagnitude > 0.001f)
            {
                Quaternion lockRot = Quaternion.LookRotation(toEnemy.normalized, Vector3.up);
                Vector3 euler = lockRot.eulerAngles;
                float targetYaw = euler.y;
                float targetPitch = euler.x > 180f ? euler.x - 360f : euler.x;
                targetPitch = Mathf.Clamp(targetPitch + lockPitchOffset, minPitch, maxPitch);

                float t = 1f - Mathf.Exp(-lockFollowSpeed * Time.deltaTime);
                yaw = Mathf.LerpAngle(yaw, targetYaw, t);
                pitch = Mathf.Lerp(pitch, targetPitch, t);
            }
        }
        else
        {
            Vector2 look = Vector2.zero;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                if (Mouse.current != null)
                    look += Mouse.current.delta.ReadValue() * mouseSensitivity;
                if (Gamepad.current != null)
                    look += Gamepad.current.rightStick.ReadValue() * stickSensitivity * Time.deltaTime;
            }

            if (look.sqrMagnitude > 0.0001f)
            {
                isResettingYaw = false;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }
            else if (isResettingYaw)
            {
                float t = 1f - Mathf.Exp(-resetYawSpeed * Time.deltaTime);
                yaw = Mathf.LerpAngle(yaw, resetTargetYaw, t);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, resetTargetYaw)) < 0.5f)
                {
                    yaw = resetTargetYaw;
                    isResettingYaw = false;
                }
            }
        }

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        transform.position = pivot - rot * Vector3.forward * distance;
        transform.rotation = rot;
    }

}
