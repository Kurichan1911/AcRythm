using System.Collections.Generic;
using UnityEditor.UI;
using UnityEngine;

public class statusHud : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private playerCombat combat;
    [SerializeField] private Camera worldCamera; //空欄なら自動でCamera.mainを使う
    [SerializeField] private targetLock lockOn;

    [Header("プレイヤーHPバー")]
    [SerializeField] private Vector2 playerBarPos = new Vector2(28f, 24f);
    [SerializeField] private Vector2 playerBarSize = new Vector2(380f, 22f);
    [SerializeField] private float borderSize = 2f;

    [Header("敵のHP頭上バー")]
    [SerializeField] private bool showEnemyBars = true;
    [SerializeField] private Vector2 enemyBarSize = new Vector2(120f, 12f);
    [SerializeField] private float enemyStaggerBarHeight = 5f;
    [SerializeField] private float enemyHeadOffset = 0.35f; //敵コライダー上からの高さ(m)
    [SerializeField] private float enemyMaxDistance = 25f; //この距離以内の敵のみ表示 あとでターゲットorダメージを与えた敵のみに変える

    [Header("ダメージ減衰アニメーション")]
    [SerializeField] private float chipDeleySeconds = 0.35f; //減衰アニメーションが始まるまでの時間(s)
    [SerializeField] private float chipShrinkSpeed = 0.8f; //1秒当たりのアニメーションの早さ(最大HPの何割ずつ減るか)

    [Header("色")]
    [SerializeField] private Color frameColor = new Color(0.08f, 0.08f, 0.08f, 0.9f);
    [SerializeField] private Color backColor = new Color(0.2f, 0.2f, 0.2f, 0.85f);
    [SerializeField] private Color playerHpColor = new Color(0.78f, 0.16f, 0.16f, 1f);
    [SerializeField] private Color enemyHpColor = new Color(0.85f, 0.22f, 0.18f, 0.95f);
    [SerializeField] private Color chipColor = new Color(0.95f, 0.8f, 0.2f, 0.95f);
    [SerializeField] private Color staggerColor = new Color(0.25f, 1f, 0.45f, 0.95f);
    [SerializeField] private Color lockMarkerColor = new Color(1f, 0.92f, 0.3f, 0.95f);

    private class chipTracker
    {
        public float lastHp = -1f;
        public float chipHp = -1f;
        public float deleyTimer;
    }

    private readonly chipTracker playerChip = new chipTracker();
    private readonly Dictionary<enemyBase, chipTracker> enemyChips = new Dictionary<enemyBase, chipTracker>();

    private GUIStyle infoStyle;
    private GUIStyle hpNumStyle;

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
    }

    void Start()
    {
        
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (combat != null)
            TickChip(playerChip, combat.hp, combat.maximumHp, dt);

        if (showEnemyBars)
        {
            foreach (enemyBase e in enemyBase.all)
            {
                if (e == null || e.isDown) continue;
                if (!enemyChips.TryGetValue(e, out chipTracker tracker))
                {
                    tracker = new chipTracker();
                    enemyChips[e] = tracker;
                }
                TickChip(tracker, e.currentHp, e.maximumHp, dt);
            }
        }
    }

    private void TickChip(chipTracker t, float currentHp, float maxHp, float dt)
    {
        if (t.chipHp < 0f || currentHp >= t.chipHp)
        {
            t.chipHp = currentHp;
            t.lastHp = currentHp;
            t.deleyTimer = 0f;
            return;
        }
        if (currentHp < t.lastHp - 0.01f)
        {
            t.deleyTimer = chipDeleySeconds;
            t.lastHp = currentHp;
        }

        if (t.deleyTimer > 0f)
            t.deleyTimer -= dt;

        else
            t.chipHp = Mathf.MoveTowards(t.chipHp, currentHp, Mathf.Max(1f, maxHp) * chipShrinkSpeed * dt);
    }

    private void OnGUI()
    {
        if (combat == null) return;

        Color prevColor = GUI.color;
        float uiScale = Mathf.Max(0.5f, Screen.height / 1080f);
        EnsureStyles(Mathf.RoundToInt(22f * uiScale), Mathf.RoundToInt(16f * uiScale));

        //1. 敵の頭上バーを先に描画する(左上UIよりも後ろになるように)
        if (showEnemyBars)
            DrawEnemyBars(uiScale);
        DrawLockMarker(uiScale);

        //2. プレイヤーのHPバーと装備・状態情報を描画
        DrawPlayerHud(uiScale);

        GUI.color = prevColor;
    }

    private void DrawPlayerHud(float uiScale)
    {
        float x = playerBarPos.x * uiScale;
        float y = playerBarPos.y * uiScale;
        float w = playerBarSize.x * uiScale;
        float h = playerBarSize.y * uiScale;
        float border = Mathf.Max(1f, borderSize * uiScale);

        float maxHp = Mathf.Max(1f, combat.maximumHp);
        float hpRatio = Mathf.Clamp01(combat.hp / maxHp);
        float chipRatio = Mathf.Clamp01((playerChip.chipHp < 0f ? combat.hp : playerChip.chipHp) / maxHp);

        DrawGauge(x, y, w, h, border, hpRatio, chipRatio, frameColor, playerHpColor);

        //HP数値
        GUI.color = Color.white;
        GUI.Label(new Rect(x + w + 10f * uiScale, y - 2f * uiScale, 200f * uiScale, h + 6f * uiScale),
            $"{combat.hp:0} / {combat.maximumHp:0}", hpNumStyle);

        //武器・射程表示(後で消す)
        float infoY = y + h + 10f * uiScale;
        string weaponLabel = combat.weapon != null ? combat.weapon.weaponName : "なし";
        DrawShadowLabel(new Rect(x, infoY, 480f * uiScale, 32f * uiScale),
            $"武器: {weaponLabel}  Range: {combat.currentAttackRange:0.0}m", infoStyle, Color.white);

        //サブチャージ段階バー
        float stateY = infoY + 32f * uiScale;
        if (combat.action == playerAction.SubCharging)
        {
            int maxC = combat.weapon != null ? Mathf.Max(1, combat.weapon.maxSubChargeCount) : 3;
            int count = combat.currentSubChargeCount;
            float boxW = 36f * uiScale;
            float boxH = 14f * uiScale;
            float gap = 6f * uiScale;

            for (int i = 0; i < maxC; i++)
            {
                float bx = x + i * (boxW + gap);
                DrawRect(bx - border, stateY + 6f * uiScale - border, boxW + border * 2f, boxH + border * 2f, frameColor);
                Color fill = i < count ? new Color(1f, 0.65f, 0.1f, 1f) : backColor;
                DrawRect(bx, stateY + 6f * uiScale, boxW, boxH, fill);
            }

            float labelX = x + maxC * (boxW + gap) + 8f * uiScale;
            string maxTag = count >= maxC ? "MAX!" : "";
            DrawShadowLabel(new Rect(labelX, stateY, 360f * uiScale, 32f * uiScale),
                $"CHARGE{maxTag} (Power: {combat.currentSubChargePower:0.0})", infoStyle, new Color(1f, 0.9f, 0.2f));
        }
        else if (combat.isCounterReady)
        {
            DrawShadowLabel(new Rect(x, stateY, 360f * uiScale, 32f * uiScale),
                $"* COUNTER READY!", infoStyle, new Color(0.35f, 1f, 0.45f));
        }
        else if (combat.isCounterAttack)
        {
            DrawShadowLabel(new Rect(x, stateY, 360f * uiScale, 32f * uiScale),
                "* COUNTER ATTACK!", infoStyle, new Color(0.8f, 0.45f, 1f));
        }
    }

    private void DrawEnemyBars(float uiScale)
    {
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) return;

        float w = enemyBarSize.x * uiScale;
        float h = enemyBarSize.y * uiScale;
        float border = Mathf.Max(1f, borderSize * uiScale);

        foreach (enemyBase e in enemyBase.all)
        {
            if (e == null || e.isDown) continue;

            float dist = Vector3.Distance(combat.transform.position, e.transform.position);
            if (dist > enemyMaxDistance) continue;

            Vector3 worldPos = new Vector3(e.transform.position.x, e.topWorldY + enemyHeadOffset, e.transform.position.z);
            Vector3 screenPos = worldCamera.WorldToScreenPoint(worldPos);
            if (screenPos.z <= 0f) continue; //カメラの後ろの敵は描画しない

            float sx = screenPos.x - w * 0.5f;
            float sy = Screen.height - screenPos.y -h * 0.5f;

            float maxHp = Mathf.Max(1f, e.maximumHp);
            float hpRatio = Mathf.Clamp01(e.currentHp / maxHp);

            float chipHp = e.currentHp;
            if (enemyChips.TryGetValue(e, out chipTracker tracker) && tracker.chipHp >= 0f)
                chipHp = tracker.chipHp;
            float chipRatio = Mathf.Clamp01(chipHp / maxHp);

            Color fCol = e.isStaggered ? staggerColor : frameColor;
            DrawGauge(sx, sy, w, h, border, hpRatio, chipRatio, fCol, enemyHpColor);

            //崩れ中は下に致命攻撃の残り時間ゲージを表示
            if (e.isStaggered && e.staggerDurationSec > 0.0)
            {
                double remain = e.staggerEndDsp - AudioSettings.dspTime;
                float staggerRatio = Mathf.Clamp01((float)(remain / e.staggerDurationSec));
                float sh = enemyStaggerBarHeight * uiScale;
                float staggerY = sy + h + border + 2f * uiScale;

                DrawRect(sx - border, staggerY - border, w + border * 2f, sh + border * 2f, frameColor);
                DrawRect(sx, staggerY, w, sh, backColor);
                DrawRect(sx, staggerY, w * staggerRatio, sh, staggerColor);
            }
        }
    }

    private void DrawGauge(float x, float y, float w, float h, float border, float hpRatio, float chipRatio, Color fColor, Color barColor)
    {
        DrawRect(x - border, y - border, w + border * 2f, h + border * 2f, fColor);
        DrawRect(x, y, w, h, backColor);
        if (chipRatio > hpRatio)
            DrawRect(x, y, w * chipRatio, h, chipColor);
        DrawRect(x, y, w * hpRatio, h, barColor);
    }

    private void DrawRect(float x, float y, float w, float h, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
    }

    private void DrawShadowLabel(Rect rect, string text, GUIStyle style, Color textColor)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
        GUI.color = textColor;
        GUI.Label(rect, text, style);
    }

    private void EnsureStyles(int mainFontSize, int smallFontSize)
    {
        if (infoStyle == null)
        {
            infoStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            infoStyle.normal.textColor = Color.white;
        }
        if (hpNumStyle == null)
        {
            hpNumStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            hpNumStyle.normal.textColor = Color.white;
        }
        infoStyle.fontSize = mainFontSize;
        hpNumStyle.fontSize = smallFontSize;
    }

    private void DrawLockMarker(float uiScale)
    {
        if (lockOn == null || !lockOn.isLockedOn) return;
        if (worldCamera == null) worldCamera = Camera.main;
        if (worldCamera == null) return;

        Vector3 screenPos = worldCamera.WorldToScreenPoint(lockOn.targetWorldPos);
        if (screenPos.z <= 0f) return;

        float cx = screenPos.x;
        float cy = Screen.height - screenPos.y;
        float dot = 6f * uiScale;
        float gap = 8f * uiScale;
        float len = 10f * uiScale;
        float thick = 3f * uiScale;
        float outline = Mathf.Max(1f, 1.5f * uiScale);

        DrawOuilineRect(cx - dot * 0.5f, cy - dot * 0.5f, dot, dot, outline, lockMarkerColor);
        DrawOuilineRect(cx - thick * 0.5f, cy - gap - len, thick, len, outline, lockMarkerColor);
        DrawOuilineRect(cx - thick * 0.5f, cy - gap, thick, len, outline, lockMarkerColor);
        DrawOuilineRect(cx - gap - len, cy - thick * 0.5f, len, thick, outline, lockMarkerColor);
        DrawOuilineRect(cx + gap, cy - thick * 0.5f, len, thick, outline, lockMarkerColor);
    }

    private void DrawOuilineRect(float x, float y, float w, float h, float border, Color fillColor)
    {
        DrawRect(x - border, y - border, w + border * 2f, h + border * 2f, frameColor);
        DrawRect(x, y, w, h, fillColor);
    }
}
