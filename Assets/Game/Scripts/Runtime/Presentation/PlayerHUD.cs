using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerHUD : MonoBehaviour
{
    private PlayerStats stats;
    private EmotionSystem moodSystem;
    private ControlManager controlManager;

    [Header("HUD")]
    [SerializeField, Min(0.1f)] private float hudScale = 1.5f;
    [SerializeField] private TMP_FontAsset koreanFont;

    private TMP_Text levelText;
    private TMP_Text hpText;
    private TMP_Text manaText;
    private TMP_Text expText;

    private TMP_Text controlText;

    void Start()
    {
        if (GetComponent<RpgUI>() != null) return;
        stats = GetComponent<PlayerStats>();
        moodSystem = GetComponent<EmotionSystem>();
        controlManager = GetComponent<ControlManager>();

        if (stats == null || moodSystem == null || controlManager == null)
        {
            Debug.LogError("PlayerHUD requires PlayerStats, EmotionSystem, and ControlManager on the same GameObject.");
            enabled = false;
            return;
        }

        BuildUI();

        stats.OnStatsChanged += UpdateStats;
        controlManager.OnAITakeover += HandleAITakeover;
        controlManager.OnPlayerRestored += HandlePlayerRestored;

        UpdateStats();
        UpdateControlLabel(true);
    }

    void BuildUI()
    {
        var canvasGO = new GameObject("PlayerHUD_Canvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();

        // ── 스탯 패널 ──
        var statsPanel = MakePanel(canvasGO.transform, Scale(new Vector2(15f, -15f)), Scale(new Vector2(220f, 120f)));
        levelText = MakeText(statsPanel, Scale(new Vector2(12f, -10f)), "Lv. 1", Scale(18f), FontStyles.Bold);
        hpText    = MakeText(statsPanel, Scale(new Vector2(12f, -38f)), "HP   100 / 100", Scale(15f));
        manaText  = MakeText(statsPanel, Scale(new Vector2(12f, -62f)), "MP   50 / 50", Scale(15f));
        expText   = MakeText(statsPanel, Scale(new Vector2(12f, -86f)), "EXP  0 / 100", Scale(15f));

        // ── 기분 패널 ──
        var moodPanel = MakePanel(canvasGO.transform, Scale(new Vector2(15f, -145f)), Scale(new Vector2(220f, 70f)));

        controlText = MakeText(moodPanel, Scale(new Vector2(12f, -8f)), "제어권: 플레이어", Scale(14f), FontStyles.Bold);

    }

    RectTransform MakePanel(Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("Panel");
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.55f);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    TMP_Text MakeText(RectTransform parent, Vector2 pos, string text, float size, FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (text.StartsWith("NPC "))
            text = "페르소나";
        tmp.text = text;
        if (koreanFont != null)
            tmp.font = koreanFont;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = Color.white;
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(0f, Scale(24f));
        return tmp;
    }

    float Scale(float value) => value * hudScale;

    Vector2 Scale(Vector2 value) => value * hudScale;

    void UpdateStats()
    {
        levelText.text = $"Lv. {stats.Level}";
        hpText.text    = $"HP   {stats.HP:0} / {stats.MaxHP:0}";
        manaText.text  = $"MP   {stats.Mana:0} / {stats.MaxMana:0}";
        expText.text   = $"EXP  {stats.EXP:0} / {stats.MaxEXP:0}";
    }


    void UpdateControlLabel(bool isPlayer)
    {
        controlText.text = isPlayer ? "제어권: 플레이어" : "제어권: AI";
        controlText.color = isPlayer ? Color.white : new Color(1f, 0.4f, 0.4f);
    }

    void HandleAITakeover() => UpdateControlLabel(false);

    void HandlePlayerRestored() => UpdateControlLabel(true);

    void OnDestroy()
    {
        if (stats != null) stats.OnStatsChanged -= UpdateStats;
        if (controlManager != null)
        {
            controlManager.OnAITakeover -= HandleAITakeover;
            controlManager.OnPlayerRestored -= HandlePlayerRestored;
        }
    }
}
