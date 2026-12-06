using System;
using TMPro;
using UnityEngine;

/// <summary>World-space sign owned by its portal.</summary>
public sealed class PortalSign : MonoBehaviour
{
    static readonly Color Brass = new Color(.91f, .78f, .53f);
    static readonly Color Muted = new Color(.72f, .69f, .63f);
    static readonly Color Ink = new Color(.12f, .09f, .07f);
    TextMeshPro symbol, caption, shadow, symbolShadow;
    PlayerStats player;
    Func<bool> unlocked;
    Behaviour portal;
    string destination;
    float nextRefresh;

    public static void Attach(Behaviour owner, string destination, Func<bool> unlocked)
    {
        var trigger = owner.GetComponent<Collider2D>();
        var sign = new GameObject("Portal sign").AddComponent<PortalSign>();
        sign.transform.SetParent(owner.transform, true);
        var bounds = trigger.bounds;
        sign.transform.position = new Vector3(bounds.center.x, bounds.max.y + .22f, owner.transform.position.z);
        sign.portal = owner;
        sign.destination = destination;
        sign.unlocked = unlocked;
        sign.symbolShadow = sign.MakeLabel("Direction shadow", "↓", 0, Ink, 2.2f, true);
        sign.symbol = sign.MakeLabel("Direction", "↓", 0, Brass, 2.2f, false);
        sign.shadow = sign.MakeLabel("Name shadow", destination, .52f, Ink, 2f, true);
        sign.caption = sign.MakeLabel("Destination", destination, .52f, Brass, 2f, false);
    }

    TextMeshPro MakeLabel(string name, string value, float height, Color tint, float size, bool isShadow)
    {
        var child = new GameObject(name);
        child.transform.SetParent(transform, true);
        child.transform.position = transform.position + new Vector3(isShadow ? .035f : 0, height - (isShadow ? .045f : 0));
        var label = child.AddComponent<TextMeshPro>();
        var font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        if (font != null) label.font = font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = size;
        label.color = tint;
        label.text = value;
        label.sortingOrder = YSortRenderer.WorldOverlayOrder + (isShadow ? 0 : 1);
        label.rectTransform.sizeDelta = new Vector2(8f, .6f);
        return label;
    }

    void Update()
    {
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .12f;
        if (player == null) player = FindFirstObjectByType<PlayerStats>();
        bool visible = portal != null && portal.isActiveAndEnabled;
        bool nearby = visible && player != null && ((Vector2)(player.transform.position - transform.position)).sqrMagnitude <= 49f;
        bool open = visible && unlocked();
        symbol.enabled = symbolShadow.enabled = visible;
        caption.enabled = shadow.enabled = nearby;
        symbol.color = caption.color = open ? Brass : Muted;
        caption.text = shadow.text = open ? destination : destination + " · 닫힘";
    }

    public static string RegionName(string id, bool scene)
    {
        if (scene)
        {
            return id switch
            {
                "Stage1" => "잿더미 마을",
                "Stage2" => "제2지역",
                "Stage3" => "제3지역",
                "Stage4" => "제4지역",
                "AshKingArena" => "재의 왕 전투터",
                "FinalBoss" => "천마의 전투터",
                _ => "다음 지역"
            };
        }
        return id switch
        {
            "hunt_1" => "잿빛 숲",
            "hunt_2" => "흔적의 강가",
            "hunt_3" => "무너진 피난처",
            "hunt_4" => "불씨의 야영지",
            "hunt1" => "사냥터 1",
            "hunt2" => "사냥터 2",
            "hunt3" => "사냥터 3",
            "hunt4" => "사냥터 4",
            "boss" => "보스 전투터",
            _ => "마을로"
        };
    }
}
