using System;
using UnityEngine;

public class beatHud : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private beatClock clock;
    [SerializeField] private playerCombat combat;

    [Header("レイアウト(画面の高さ1080基準で自動スケール)")]
    [SerializeField] private float bottomMargin = 90f;      //画面下端からの高さ
    [SerializeField] private float laneHalfWidth = 260f;    //中央から片側のレーン幅
    [SerializeField] private double lookAheadBeats = 2.0;   //何拍先からバーを流すか
    [SerializeField, Min(1)] private int measureBeats = 4;  //小節の拍数
    [SerializeField] private bool showWeaponSubBeats = true;//武器が8分音符や3連符の時に裏拍のバーも出すか

    [Header("サイズ")]
    [SerializeField] private float railHeight = 4f;
    [SerializeField] private Vector2 centerSize = new Vector2(10f, 44f);
    [SerializeField] private float centerPulseScale = 1.45f;
    [SerializeField] private Vector2 mainBarSize = new Vector2(6f, 32f);
    [SerializeField] private Vector2 accentBarSize = new Vector2(8f, 42f);
    [SerializeField] private Vector2 subBarSize = new Vector2(4f, 18f);

    [Header("色")]
    [SerializeField] private Color railColor = new Color(1f, 1f, 1f, 0.2f);
    [SerializeField] private Color centerColor = new Color(1f, 1f, 1f, 0.85f);
    [SerializeField] private Color accentColor = new Color(0.3f, 0.95f, 1f, 1f);//小節頭(4拍ごと)の色
    [SerializeField] private Color beatColor = new Color(1f, 1f, 1f, 0.9f);     //通常拍の色
    [SerializeField] private Color subBeatColor = new Color(1f, 1f, 1f, 0.45f); //裏拍などの色

    [Header("判定ポップ表示")]
    [SerializeField] private float popupOffsetY = 58f; //ビートバーからどれくらい上に出すか
    [SerializeField] private float popupDuration = 0.65f;　//表示が残る秒数

    private string popupTitle;
    private string popupDetail;
    private Color popupColor = Color.white;
    private double popupStartDsp = double.NegativeInfinity;
    private bool popupBig;
    private GUIStyle titleStyle;
    private GUIStyle detailStyle;

    private void OnEnable()
    {
        if (combat != null) combat.OnJudge += HandleJudge;
    }

    private void OnDisable()
    {
        if (combat != null) combat.OnJudge -= HandleJudge;
    }

    private void HandleJudge(judgeInfo info)
    {
        if (string.IsNullOrEmpty(info.title)) return;

        popupTitle = info.title;
        popupDetail = info.detail;
        popupStartDsp = AudioSettings.dspTime;
        popupBig = info.cue == combatCue.AttackJust
            || info.cue == combatCue.ParrySuccess
            || info.cue == combatCue.CounterAttack
            || info.cue == combatCue.Riposte
            || info.cue == combatCue.ChargeRelease;

        switch(info.cue)
        {
            case combatCue.AttackJust:      popupColor = new Color(1f, 0.9f, 0.25f, 1f); break;
            case combatCue.AttackGood:      popupColor = new Color(0.45f, 0.95f, 1f, 1f); break;
            case combatCue.AttackOff:       popupColor = new Color(0.7f, 0.7f, 0.7f, 0.9f); break;
            case combatCue.ChargeTap:       popupColor = new Color(1f, 0.75f, 0.2f, 1f); break;
            case combatCue.ChargeRelease:   popupColor = new Color(1f, 0.45f, 0.15f, 1f); break;
            case combatCue.ParrySuccess:    popupColor = new Color(0.25f, 1f, 1f, 1f); break;
            case combatCue.CounterBlock:    popupColor = new Color(0.35f, 1f, 0.45f, 1f); break;
            case combatCue.CounterAttack:   popupColor = new Color(0.85f, 0.45f, 1f, 1f); break;
            case combatCue.Riposte:         popupColor = new Color(1f, 0.3f, 0.85f, 1f); break;
            case combatCue.Guard:           popupColor = new Color(0.45f, 0.7f, 1f, 1f); break;
            default:                        popupColor = new Color(1f, 0.35f, 0.35f, 1f); break;
        }
    }

    private void OnGUI()
    {
        if (clock == null) return;

        Color prevColor = GUI.color;

        float uiScale = Math.Max(0.5f, Screen.height / 1000f);
        float cx = Screen.width * 0.5f;
        float cy = Screen.height - bottomMargin * uiScale;
        float halfW = laneHalfWidth * uiScale;

        //横レールを描画
        DrawRectCentered(cx, cy, halfW * 2f, railHeight * uiScale, railColor);

        if (clock.isPlaying && lookAheadBeats > 0.0)
        {
            double currentBeat = clock.currentBeat;
            int subDiv = GetSubdivision();

            //左右から中央へ収束するバーを描画
            long startIdx = Math.Max(0L, (long)Math.Ceiling(currentBeat * subDiv));
            long endIdx = (long)Math.Floor((currentBeat + lookAheadBeats) * subDiv);

            for (long idx = startIdx; idx <= endIdx; idx++)
            {
                double beatPos = (double)idx / subDiv;
                double remainBeats = beatPos - currentBeat;
                float t = (float)(remainBeats / lookAheadBeats); //0=中央ぴったり, 1=外側の端
                if (t < 0f || t > 1f) continue;

                bool isMainBeat = (idx % subDiv) == 0;
                long wholeBeat = idx / subDiv;
                bool isAccent = isMainBeat && (wholeBeat % measureBeats == 0);

                Vector2 barSize = isAccent ? accentBarSize : (isMainBeat ? mainBarSize : subBarSize);
                Color baseCol = isAccent ? accentColor : (isMainBeat ? beatColor : subBeatColor);

                //外側の端からフェードインさせる
                float edgeFade = Mathf.Clamp01((1f - t) * 4f);
                Color col = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * edgeFade);

                float offsetX = halfW * t;
                float bw = barSize.x * uiScale;
                float bh = barSize.y * uiScale;

                DrawRectCentered(cx - offsetX, cy, bw, bh, col);
                DrawRectCentered(cx + offsetX, cy, bw, bh, col);
            }

            //中央のターゲットマーカー
            float pulse = 0f;
            bool onAccentBeat = false;
            if (currentBeat >= 0.0)
            {
                long floorBeat = (long)Math.Floor(currentBeat);
                pulse = 1f - (float)(currentBeat - floorBeat);
                onAccentBeat = (floorBeat % measureBeats) == 0;
            }

            float targetMul = onAccentBeat ? centerPulseScale * 1.15f : centerPulseScale;
            float scale = Mathf.Lerp(1f, targetMul, pulse * pulse);
            Color cCol = Color.Lerp(centerColor, accentColor, onAccentBeat ? pulse * pulse : pulse * pulse * 0.4f);

            DrawRectCentered(cx, cy, centerSize.x * uiScale * scale, centerSize.y * uiScale * scale, cCol);
        }
        else DrawRectCentered(cx, cy, centerSize.x * uiScale, centerSize.y * uiScale, centerColor);

        DrawPopup(cx, cy - popupOffsetY * uiScale, uiScale);
        GUI.color = prevColor;
    }

    private int GetSubdivision()
    {
        if (!showWeaponSubBeats || combat == null || combat.weapon == null) return 1;

        double weaponStep = combat.weapon.GetEffectiveBeats(combat.weapon.rhythmStep, clock.secPerBeat);
        if (weaponStep > 0.05 && weaponStep < 0.99)
        {
            int approxDiv = Mathf.RoundToInt((float)(1.0 / weaponStep));
            if (approxDiv >= 2 && approxDiv <= 8) return approxDiv;
        }
        return 1;
    }

    private void DrawRectCentered(float cx, float cy, float w, float h, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h), Texture2D.whiteTexture);
    }

    private void DrawPopup(float cx, float py, float uiScale)
    {
        double age = AudioSettings.dspTime - popupStartDsp;
        if (age < 0.0 || age >= popupDuration || string.IsNullOrEmpty(popupTitle)) return;

        float norm = (float)(age / popupDuration);
        float popT = Mathf.Clamp01((float)(age / 0.10));
        float popScale = Mathf.Lerp(popupBig ? 1.35f : 1.15f, 1f, popT);
        float alpha = norm < 0.65f ? 1f : Mathf.Clamp01((1f - norm) / 0.35f);

        if (titleStyle == null)
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        if (detailStyle == null)
            detailStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };

        titleStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(28f * uiScale * popScale));
        detailStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(16f * uiScale));

        Rect titleRect = new Rect(cx - 260f * uiScale, py - 22f * uiScale, 520f * uiScale, 44f * uiScale);
        GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
        GUI.Label(new Rect(titleRect.x + 2f, titleRect.y + 2f, titleRect.width, titleRect.height), popupTitle, titleStyle);
        GUI.color = new Color(popupColor.r, popupColor.g, popupColor.b, alpha);
        GUI.Label(titleRect, popupTitle, titleStyle);

        if (!string.IsNullOrEmpty(popupDetail))
        {
            Rect detRect = new Rect(cx - 260f * uiScale, py + 14f * uiScale, 520f * uiScale, 28f * uiScale);
            GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
            GUI.Label(new Rect(detRect.x + 1.5f, detRect.y + 1.5f, detRect.width, detRect.height), popupDetail, detailStyle);
            GUI.color = new Color(1f, 1f, 1f, 0.9f * alpha);
            GUI.Label(detRect, popupDetail, detailStyle);
        }
    }
}
