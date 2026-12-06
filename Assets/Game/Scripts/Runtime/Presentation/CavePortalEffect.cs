using UnityEngine;

/// <summary>Shared artwork and pixel motes for scene and zone portals.</summary>
public sealed class CavePortalEffect : MonoBehaviour
{
    readonly SpriteRenderer[] motes = new SpriteRenderer[6];
    Behaviour portal;
    System.Func<bool> isUnlocked;
    SpriteRenderer previousArtwork;
    SpriteRenderer artwork;
    Color originalColor;
    Sprite pixel;
    float openedAt;
    bool wasOpen;

    public static void Attach(Behaviour portal, System.Func<bool> isUnlocked)
    {
        var sprite = Resources.Load<Sprite>("CaveExitPortal");
        if (sprite == null) return;
        var root = new GameObject("Portal artwork and effect");
        root.SetActive(false);
        root.transform.SetParent(portal.transform, true);
        var trigger = portal.GetComponent<Collider2D>();
        root.transform.position = trigger != null ? trigger.bounds.center : portal.transform.position;
        var effect = root.AddComponent<CavePortalEffect>();
        effect.portal = portal;
        effect.isUnlocked = isUnlocked;
        var artwork = root.AddComponent<SpriteRenderer>();
        artwork.sprite = sprite;
        var floorSort = YSortRenderer.Attach(root, 2f);
        artwork.sortingOrder = floorSort.baseOrder -
            Mathf.RoundToInt((root.transform.position.y + floorSort.sortPointY) * floorSort.precision);
        effect.artwork = artwork;
        effect.originalColor = Color.white;
        if (portal.TryGetComponent<SpriteRenderer>(out var previous) && previous.enabled)
            effect.previousArtwork = previous;
        effect.pixel = Sprite.Create(Texture2D.whiteTexture,
            new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
            new Vector2(.5f, .5f), Texture2D.whiteTexture.width);
        for (int i = 0; i < effect.motes.Length; i++)
        {
            var mote = new GameObject("Portal mote");
            mote.transform.SetParent(root.transform, false);
            var renderer = mote.AddComponent<SpriteRenderer>();
            renderer.sprite = effect.pixel;
            renderer.sortingOrder = YSortRenderer.WorldOverlayOrder - 1;
            renderer.enabled = false;
            effect.motes[i] = renderer;
        }
        root.SetActive(true);
        effect.LateUpdate();
    }

    void LateUpdate()
    {
        bool visible = portal != null && portal.isActiveAndEnabled;
        artwork.enabled = visible;
        if (previousArtwork != null) previousArtwork.enabled = !visible;
        bool open = visible && isUnlocked();
        if (open && !wasOpen) openedAt = Time.time;
        wasOpen = open;
        float age = Time.time - openedAt;
        float pulse = .5f + .5f * Mathf.Sin(age * 3f);
        artwork.color = originalColor * (open ? Color.Lerp(new Color(.76f, .89f, .91f), Color.white, pulse)
            : new Color(.44f, .57f, .60f));

        for (int i = 0; i < motes.Length; i++)
        {
            var mote = motes[i];
            mote.enabled = open;
            if (!open) continue;
            float phase = Mathf.Repeat(age * (.55f + i * .035f) + i / (float)motes.Length, 1f);
            float x = (i - 2.5f) * .19f + Mathf.Sin(phase * 5f + i) * .08f;
            mote.transform.localPosition = new Vector3(x, -.12f + phase * .84f, 0f);
            mote.transform.localScale = Vector3.one * (i % 2 == 0 ? .045f : .032f);
            mote.color = new Color(.48f, .96f, .88f, Mathf.Sin(phase * Mathf.PI) * .72f);
        }
    }

    void OnDisable()
    {
        if (previousArtwork != null) previousArtwork.enabled = true;
        if (artwork != null) artwork.color = originalColor;
        foreach (var mote in motes) if (mote != null) mote.enabled = false;
        wasOpen = false;
    }

    void OnDestroy()
    {
        if (pixel == null) return;
        if (Application.isPlaying) Destroy(pixel);
        else DestroyImmediate(pixel);
    }
}
