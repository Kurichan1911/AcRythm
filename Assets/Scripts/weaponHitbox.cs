using System;
using System.Collections.Generic;
using UnityEngine;

public class weaponHitbox : MonoBehaviour
{
    [Header("当たり判定コライダー")]
    [SerializeField] private BoxCollider hitCollider;

    [Header("Gizmo表示色")]
    [SerializeField] private Color inactiveGizmoColor = new Color(1f, 0.9f, 0.2f, 0.2f);
    [SerializeField] private Color activeGizmoColor = new Color(1f, 0.2f, 0.2f, 0.55f);

    public bool isActive { get; set; }
    public BoxCollider boxCollider => hitCollider;

    private void Awake()
    {
        EnsureCollider();
    }

    public void SetupFallbackCollider(BoxCollider col)
    {
        hitCollider = col;
        EnsureCollider();
    }

    private void EnsureCollider()
    {
        if (hitCollider == null) hitCollider = GetComponent<BoxCollider>();
        if (hitCollider == null) hitCollider = GetComponentInChildren<BoxCollider>();

        if (hitCollider != null)
            hitCollider.isTrigger = true;

        Collider[] allCols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < allCols.Length; i++)
        {
            if (allCols[i] != null && allCols[i] != hitCollider && allCols[i].enabled)
                allCols[i].enabled = false;
        }
    }

    ///<summary>
    /// 現在のBoxColliderの空間範囲に重なっている敵を検索し、この振りで未ヒットの敵のみ通知する
    /// </summary>
    public void CheckHits(
        Transform ownerRoot,
        Collider[] buffer,
        LayerMask hitMask,
        HashSet<enemyBase> alreadyHit,
        Action<enemyBase> onNewHit)
    {
        if (hitCollider == null || buffer == null || alreadyHit == null) return;

        Transform tr = hitCollider.transform;
        Vector3 worldCenter = tr.TransformPoint(hitCollider.center);
        Vector3 lossy = tr.lossyScale;
        Vector3 halfExtents = new Vector3(
            Mathf.Abs(hitCollider.size.x * lossy.x) * 0.5f,
            Mathf.Abs(hitCollider.size.y * lossy.y) * 0.5f,
            Mathf.Abs(hitCollider.size.z * lossy.z) * 0.5f
        );
        Quaternion worldRot = tr.rotation;

        int count = Physics.OverlapBoxNonAlloc(
            worldCenter,
            halfExtents,
            buffer,
            worldRot,
            hitMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider col = buffer[i];
            if (col == null || col == hitCollider) continue;
            if (ownerRoot != null && col.transform.IsChildOf(ownerRoot)) continue;

            enemyBase enemy = col.GetComponentInParent<enemyBase>();
            if (enemy == null || enemy.isDown) continue;

            if (alreadyHit.Add(enemy))
                onNewHit?.Invoke(enemy);
        }
    }

    private void OnDrawGizmos()
    {
        if (!isActive) return;
        DrawHitBoxGizmo();
    }

    private void OnDrawGizmosSelected()
    {
        if (isActive) return;
        DrawHitBoxGizmo();
    }

    private void DrawHitBoxGizmo()
    {
        BoxCollider col = hitCollider != null ? hitCollider : GetComponent<BoxCollider>();
        if (col == null) col = GetComponentInChildren<BoxCollider>();
        if (col == null) return;

        Matrix4x4 prevMatrix = Gizmos.matrix;
        Color prevColor = Gizmos.color;

        Gizmos.matrix = col.transform.localToWorldMatrix;
        Color c = isActive ? activeGizmoColor : inactiveGizmoColor;
        Gizmos.color = c;
        Gizmos.DrawCube(col.center, col.size);
        Gizmos.color = new Color(c.r, c.g, c.b, 0.95f);
        Gizmos.DrawWireCube(col.center, col.size);

        Gizmos.color = prevColor;
        Gizmos.matrix = prevMatrix;
    }
}
