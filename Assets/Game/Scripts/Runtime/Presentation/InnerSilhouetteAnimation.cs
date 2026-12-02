using UnityEngine;
using UnityEngine.UI;

/// <summary>Overlay-owned animation, advanced with unscaled time during dialogue.</summary>
public sealed class InnerSilhouetteAnimation : MonoBehaviour
{
    Image image;
    Sprite[] frames;
    float elapsed;
    Transform actor;
    SpriteRenderer actorRenderer;
    RectTransform rect;
    RectTransform content;
    RawImage[] smoke;
    Texture2D smokeTexture;
    Image playerEcho;

    public static void Attach(Transform content, Transform actor = null)
    {
        var existing = content.Find("Ink silhouette");
        if (existing != null)
        {
            if (actor != null) existing.GetComponent<InnerSilhouetteAnimation>().Follow(actor);
            return;
        }
        var node = new GameObject("Ink silhouette", typeof(RectTransform), typeof(Image));
        node.transform.SetParent(content, false);
        var rect = node.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.65f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(300f, 300f);
        var image = node.GetComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;
        node.AddComponent<InnerSilhouetteAnimation>().Follow(actor);
        var previousAvatar = content.Find("Avatar");
        if (previousAvatar != null) previousAvatar.gameObject.SetActive(false);
    }

    void Follow(Transform target)
    {
        actor = target;
        actorRenderer = target != null ? target.GetComponent<SpriteRenderer>() : null;
    }

    void Awake()
    {
        image = GetComponent<Image>();
        rect = (RectTransform)transform;
        content = transform.parent as RectTransform;
        var texture = Resources.Load<Texture2D>("Art/InnerVoice/InkSilhouette");
        if (texture == null) { image.enabled = false; return; }
        frames = new Sprite[8];
        float width = texture.width / 4f, height = texture.height / 2f;
        for (int i = 0; i < frames.Length; i++)
            frames[i] = Sprite.Create(texture,
                new Rect(i % 4 * width, (1 - i / 4) * height, width, height),
                new Vector2(0.5f, 0.5f), 100f);
        image.enabled = frames.Length > 0;
        if (frames.Length > 0) image.sprite = frames[0];
        BuildSmoke();
    }

    void BuildSmoke()
    {
        smokeTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        var pixels = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                float curl = .65f + .35f * Mathf.Sin(x * .7f + Mathf.Sin(y * .55f) * 2f);
                float alpha = Mathf.Pow(Mathf.Clamp01(1 - radius), 1.3f) * curl;
                pixels[y * 32 + x] = new Color(.025f, .025f, .03f, alpha);
            }
        smokeTexture.SetPixels(pixels);
        smokeTexture.Apply();
        smoke = new RawImage[18];
        for (int i = 0; i < smoke.Length; i++)
        {
            var node = new GameObject("Ink wisp " + i, typeof(RectTransform), typeof(RawImage));
            node.transform.SetParent(transform, false);
            smoke[i] = node.GetComponent<RawImage>();
            smoke[i].texture = smokeTexture;
            smoke[i].raycastTarget = false;
        }
    }

    void OnEnable() => elapsed = 0f;

    void Update()
    {
        if (frames == null || frames.Length == 0) return;
        elapsed += Time.unscaledDeltaTime;
        image.sprite = frames[(int)(elapsed * 8f) % frames.Length];
        if (actorRenderer != null && actorRenderer.sprite != null && Camera.main != null && content != null)
        {
            // Renderer bounds can include the transparent padding of a 96px animation cell.
            // The tight sprite mesh describes the visible character instead.
            var vertices = actorRenderer.sprite.vertices;
            var bounds = new Bounds(actorRenderer.transform.TransformPoint(vertices[0]), Vector3.zero);
            foreach (var vertex in vertices)
                bounds.Encapsulate(actorRenderer.transform.TransformPoint(vertex));
            var camera = Camera.main;
            var feet = camera.WorldToViewportPoint(new Vector3(bounds.center.x, bounds.min.y, actor.position.z));
            var top = camera.WorldToViewportPoint(new Vector3(bounds.center.x, bounds.max.y, actor.position.z));
            // Draw only the player's sprite above the opaque inner-world background.
            // The world camera, map renderers and their settings remain untouched.
            if (playerEcho == null)
            {
                var node = new GameObject("Inner player echo", typeof(RectTransform), typeof(Image));
                node.transform.SetParent(content, false);
                playerEcho = node.GetComponent<Image>();
                playerEcho.raycastTarget = false;
            }
            var spriteBounds = actorRenderer.sprite.bounds;
            var bottom = camera.WorldToViewportPoint(actorRenderer.transform.TransformPoint(spriteBounds.min));
            var upper = camera.WorldToViewportPoint(actorRenderer.transform.TransformPoint(spriteBounds.max));
            var echoRect = playerEcho.rectTransform;
            echoRect.anchorMin = echoRect.anchorMax = Vector2.zero;
            echoRect.anchoredPosition = new Vector2((bottom.x + upper.x) * .5f * content.rect.width,
                (bottom.y + upper.y) * .5f * content.rect.height);
            echoRect.sizeDelta = new Vector2(Mathf.Abs(upper.x - bottom.x) * content.rect.width,
                Mathf.Abs(upper.y - bottom.y) * content.rect.height);
            echoRect.localScale = new Vector3(actorRenderer.flipX ? -1 : 1, actorRenderer.flipY ? -1 : 1, 1);
            playerEcho.sprite = actorRenderer.sprite;
            playerEcho.color = actorRenderer.color;
            float bodyHeight = Mathf.Abs(top.y - feet.y) * content.rect.height;
            float side = camera.WorldToViewportPoint(bounds.center + Vector3.right * bounds.size.y * 1.7f).x;
            // The opaque body occupies roughly two thirds of the animation cell;
            // the remaining space belongs to the drifting ink.
            float cellSize = bodyHeight / .66f;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = Vector2.one * cellSize;
            rect.anchoredPosition = new Vector2(side * content.rect.width,
                feet.y * content.rect.height + cellSize * .39f);
        }
        if (smoke == null) return;
        float size = rect.rect.height;
        for (int i = 0; i < smoke.Length; i++)
        {
            float life = Mathf.Repeat(elapsed * .48f + i * .137f, 1f);
            float source = i % 3 == 0 ? -.25f : (i % 3 == 1 ? .12f : .32f);
            var particle = smoke[i];
            particle.rectTransform.anchoredPosition = new Vector2(
                size * (.06f + life * .65f),
                size * (source + life * .2f + Mathf.Sin(elapsed * 1.8f + i) * .035f));
            particle.rectTransform.sizeDelta = new Vector2(size * (.12f + life * .3f), size * (.06f + life * .08f));
            particle.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(elapsed + i) * 22f);
            particle.color = new Color(1, 1, 1, Mathf.Sin(life * Mathf.PI) * .85f);
        }
    }

    void OnDestroy()
    {
        if (playerEcho != null) Destroy(playerEcho.gameObject);
        if (smokeTexture != null) Destroy(smokeTexture);
        if (frames == null) return;
        foreach (var frame in frames) if (frame != null) Destroy(frame);
    }
}
