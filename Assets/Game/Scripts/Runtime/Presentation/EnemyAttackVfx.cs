using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Plays spritefx strips independently of enemy hitboxes and movement.</summary>
public sealed class EnemyAttackVfx : MonoBehaviour
{
    [Serializable]
    sealed class SheetLayout
    {
        public int frameWidth;
        public float anchorX, anchorY;
    }

    const string ResourcePath = "Effects/EnemyPixel/";
    static readonly Dictionary<string, Sprite[]> Clips = new Dictionary<string, Sprite[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetClips() => Clips.Clear();

    SpriteRenderer visual;
    Sprite[] frames;
    float startedAt, duration;
    Vector3 lockedPosition;
    bool looping;

    public static EnemyAttackVfx Play(Transform owner, string clip, Vector2 position, Vector2 size,
        float duration, float angle = 0f, Color? tint = null, bool follow = false)
    {
        Sprite[] frames = Load(clip);
        if (frames.Length == 0) return null;

        var node = new GameObject("픽셀 공격 이펙트 · " + clip);
        node.transform.SetParent(owner, false);
        node.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        Vector3 scale = node.transform.lossyScale;
        float frameAspect = frames[0].rect.height / frames[0].rect.width;
        node.transform.localScale = new Vector3(size.x / Mathf.Max(.001f, Mathf.Abs(scale.x)),
            size.y / (frameAspect * Mathf.Max(.001f, Mathf.Abs(scale.y))), 1f);

        var effect = node.AddComponent<EnemyAttackVfx>();
        effect.visual = node.AddComponent<SpriteRenderer>();
        effect.visual.sortingOrder = YSortRenderer.WorldOverlayOrder + 1;
        effect.visual.color = tint ?? Color.white;
        effect.visual.sprite = frames[0];
        effect.frames = frames;
        effect.startedAt = Time.time;
        effect.duration = duration;
        effect.looping = follow;
        if (!follow)
        {
            // Retain scene ownership and stay at the position locked when the attack fired.
            effect.lockedPosition = node.transform.position;
            Destroy(node, duration);
        }
        return effect;
    }

    public static EnemyAttackVfx Along(Transform owner, string clip, Vector2 from, Vector2 to,
        float width, float duration, Color? tint = null, bool follow = false)
    {
        Vector2 direction = to - from;
        return Play(owner, clip, from, new Vector2(direction.magnitude, width), duration,
            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, tint, follow);
    }

    public static void Slash(Transform owner, Vector2 origin, Vector2 facing, float radius, Color tint)
    {
        // The source crescent faces right and is drawn around the exported pivot.
        Play(owner, "slash", origin, Vector2.one * (radius * 2.28f), .31f,
            Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg, tint);
    }

    /// <summary>Compact crescent, attached to a travelling wave or the front of a charging swordsman.</summary>
    public static EnemyAttackVfx SwordFront(Transform owner, Vector2 origin, Vector2 facing, float height, Color? tint = null)
    {
        var effect = Play(owner, "slash", origin, new Vector2(height * .65f, height), .16f,
            Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg, tint, follow: true);
        if (effect == null) return null;
        // Keep the bright crescent frames while flying, rather than stretching a beam over the whole lane.
        int first = Mathf.Min(2, effect.frames.Length - 1);
        int count = Mathf.Min(3, effect.frames.Length - first);
        var bright = new Sprite[count];
        Array.Copy(effect.frames, first, bright, 0, count);
        effect.frames = bright;
        effect.visual.sprite = bright[0];
        return effect;
    }

    void LateUpdate()
    {
        if (!looping) transform.position = lockedPosition;
        float progress = (Time.time - startedAt) / duration;
        float normalized = looping ? Mathf.PingPong(progress, 1f) : Mathf.Clamp01(progress);
        visual.sprite = frames[Mathf.Min(Mathf.FloorToInt(normalized * frames.Length), frames.Length - 1)];
    }

    static Sprite[] Load(string clip)
    {
        if (Clips.TryGetValue(clip, out Sprite[] frames)) return frames;

        var texture = Resources.Load<Texture2D>(ResourcePath + clip);
        var text = Resources.Load<TextAsset>(ResourcePath + clip + "_layout");
        if (texture == null || text == null)
        {
            Debug.LogError("Enemy pixel VFX sheet missing: " + clip);
            return Clips[clip] = Array.Empty<Sprite>();
        }
        var layout = JsonUtility.FromJson<SheetLayout>(text.text);
        if (layout == null || layout.frameWidth < 1 || texture.width % layout.frameWidth != 0)
        {
            Debug.LogError("Invalid enemy pixel VFX sheet layout: " + clip);
            return Clips[clip] = Array.Empty<Sprite>();
        }
        var pivot = new Vector2(layout.anchorX, layout.anchorY);
        frames = new Sprite[texture.width / layout.frameWidth];
        for (int i = 0; i < frames.Length; i++)
        {
            // Normalize to one unit across each frame before applying the requested world size.
            frames[i] = Sprite.Create(texture, new Rect(i * layout.frameWidth, 0, layout.frameWidth, texture.height),
                pivot, layout.frameWidth, 0, SpriteMeshType.FullRect);
        }
        return Clips[clip] = frames;
    }
}
