using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class RpgUI
{
    static readonly Color CompactPanel = new Color(.075f, .08f, .095f, .88f);
    static readonly Color CompactText = new Color(.88f, .85f, .77f);
    static readonly Color CompactBorder = new Color(.40f, .40f, .37f, .8f);

    public void ApplyCompactHud()
    {
        if (canvasRoot == null) return;
        var font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        var hud = canvasRoot.transform.Find("Vitals") as RectTransform;
        if (hud == null) return;
        hud.localScale = Vector3.one;
        Place(hud, 24, 22, 340, 65);
        CompactSurface(hud.GetComponent<Image>(), true);
        foreach (var label in hud.GetComponentsInChildren<TMP_Text>(true))
        {
            label.font = font; label.color = CompactText; label.fontStyle = FontStyles.Normal;
            label.gameObject.SetActive(label == identity || label == vitals);
        }
        var portrait = hud.Find("Elder portrait") as RectTransform;
        if (portrait != null) Place(portrait, 8, 7, 45, 48);
        Place(identity.rectTransform, 55, 12, 55, 24);
        identity.fontSize = 14;
        Place((RectTransform)hpFill.transform.parent, 112, 14, 142, 6);
        Place((RectTransform)manaFill.transform.parent, 112, 32, 142, 5);
        hpFill.color = new Color(.68f,.22f,.21f);
        manaFill.color = new Color(.37f,.61f,.50f);
        Place((RectTransform)expFill.transform.parent, 112, 51, 212, 2);
        expFill.color = new Color(.68f,.64f,.52f);
        if (moodFill != null) moodFill.transform.parent.gameObject.SetActive(false);
        Place(vitals.rectTransform, 259, 6, 72, 38);
        vitals.fontSize = 12; vitals.lineSpacing = 0;
        vitals.alignment = TextAlignmentOptions.TopRight;
        var shortcut = (RectTransform)shortcutButton.transform;
        shortcut.anchorMin = shortcut.anchorMax = shortcut.pivot = Vector2.zero;
        shortcut.anchoredPosition = new Vector2(24,22);
        shortcut.sizeDelta = new Vector2(190,28);
        shortcutButton.image.color = Color.clear;
        var shortcutOutline = shortcutButton.GetComponent<Outline>();
        if (shortcutOutline != null) shortcutOutline.enabled = false;
        var shortcutLabel = shortcutButton.GetComponentInChildren<TMP_Text>();
        shortcutLabel.text = "기록 C   무공 K";
        shortcutLabel.font = font; shortcutLabel.fontSize = 14; shortcutLabel.color = CompactText;
        shortcutLabel.alignment = TextAlignmentOptions.Left;

        var bar = canvasRoot.transform.Find("Skill bar") as RectTransform;
        if (bar == null) return;
        bar.localScale = Vector3.one;
        bar.anchorMin = bar.anchorMax = new Vector2(.5f,0);
        bar.pivot = new Vector2(.5f,0);
        bar.sizeDelta = new Vector2(276,65);
        bar.anchoredPosition = new Vector2(0,24);
        bar.GetComponent<Image>().color = Color.clear;
        for (int i = 0; i < hotButtons.Length; i++)
        {
            CompactSkill(hotButtons[i], hotLabels[i], i, font);
            Place((RectTransform)cooldownFills[i].transform.parent, i*70+3, 60, 57, 2);
        }
        if (ultimateButton != null)
        {
            CompactSkill(ultimateButton, ultimateState, 3, font);
            Place((RectTransform)ultimateCooldown.transform.parent, 213,60,57,2);
        }
        Place(guardLabel.rectTransform, -40,-22,356,20);
        guardLabel.font = font; guardLabel.fontSize = 13;
    }

    static void CompactSurface(Image image, bool outlined)
    {
        image.sprite = null;
        image.color = CompactPanel;
        var edge = image.GetComponent<Outline>();
        if (outlined)
        {
            if (edge == null) edge = image.gameObject.AddComponent<Outline>();
            edge.enabled = true; edge.effectColor = CompactBorder; edge.effectDistance = new Vector2(1,-1);
        }
        else if (edge != null) edge.enabled = false;
    }

    void CompactSkill(Button button, TMP_Text state, int index, TMP_FontAsset font)
    {
        Place((RectTransform)button.transform, index*70,0,62,58);
        CompactSurface(button.image,true);
        var icon = button.transform.Find("Skill icon") as RectTransform;
        if (icon != null) Place(icon,7,5,46,40);
        var key = button.transform.Find("Hotkey")?.GetComponent<TMP_Text>();
        if (key != null)
        {
            key.font = font; key.fontSize = 12; key.color = CompactText;
            Place(key.rectTransform,5,41,16,16);
        }
        state.transform.SetParent(button.transform,false);
        state.font = font; state.fontSize = 10; state.color = CompactText;
        state.alignment = TextAlignmentOptions.BottomRight;
        Place(state.rectTransform,22,41,35,16);
    }
}
