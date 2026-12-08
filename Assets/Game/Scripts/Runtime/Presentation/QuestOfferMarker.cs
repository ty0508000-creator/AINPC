using UnityEngine;

/// <summary>Pixel-art quest marker anchored to the visible NPC sprite.</summary>
public sealed class QuestOfferMarker : MonoBehaviour
{
    static Sprite icon;
    SpriteRenderer body;

    public static QuestOfferMarker Create(Transform owner, SpriteRenderer body)
    {
        if (icon == null) icon = Resources.Load<Sprite>("Quest/QuestQuestion");
        if (icon == null) return null;

        var node = new GameObject("의뢰 물음표");
        node.transform.SetParent(owner, false);
        Vector3 scale = owner.lossyScale;
        node.transform.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
            1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
        var sprite = node.AddComponent<SpriteRenderer>();
        sprite.sprite = icon;
        sprite.sortingOrder = YSortRenderer.WorldOverlayOrder + 2;
        var marker = node.AddComponent<QuestOfferMarker>();
        marker.body = body;
        marker.LateUpdate();
        return marker;
    }

    void LateUpdate()
    {
        if (body == null) return;
        Bounds bounds = body.bounds;
        transform.position = new Vector3(bounds.center.x, bounds.max.y + .36f, body.transform.position.z);
    }
}
