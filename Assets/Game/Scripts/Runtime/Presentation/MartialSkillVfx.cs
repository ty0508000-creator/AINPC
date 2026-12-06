using System.Collections.Generic;
using UnityEngine;

/// <summary>무공의 장식용 검기·법진·기류. 충돌/피해/시간 배율에 관여하지 않으며 효과 루트가 소유한다.</summary>
public sealed class MartialSkillVfx : MonoBehaviour
{
    sealed class Stroke
    {
        public LineRenderer line;
        public Vector3[] points;
        public Color color;
        public float width;
        public int kind, index;
    }

    readonly List<Stroke> strokes = new List<Stroke>();
    Material ink;
    SpriteRenderer owner;
    string style;
    float elapsed, duration, radius;
    static readonly Color Ice = new Color(.55f, .84f, 1f);
    static readonly Color Gold = new Color(1f, .76f, .32f);
    static readonly Color Jade = new Color(.36f, 1f, .72f);

    public static void Attach(GameObject root, string style, SpriteRenderer owner, float width, float seconds)
    {
        var node = new GameObject("Martial aura · " + style);
        node.transform.SetParent(root.transform, false);
        Vector3 scale = root.transform.lossyScale;
        node.transform.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
            1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
        var effect = node.AddComponent<MartialSkillVfx>();
        effect.style = style;
        effect.owner = owner;
        effect.duration = Mathf.Max(.1f, seconds);
        effect.radius = style == "MoonSlash" ? width * .34f : width * .44f;
        effect.Build();
        effect.Draw();
    }

    void Build()
    {
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        ink = new Material(shader) { name = "Martial effect ink", hideFlags = HideFlags.HideAndDontSave };
        Color tone = style == "Ambush" ? new Color(.92f, .28f, .54f) : style == "GuardAura" ? Gold : style == "RecoveryAura" ? Jade : Ice;
        if (style == "MoonSlash")
        {
            Add("Crescent glow", 0, 0, 42, tone, .18f);
            Add("Crescent edge", 0, 1, 42, new Color(.9f, .98f, 1f), .055f);
            Add("Echo cut", 0, 2, 36, tone, .024f);
            for (int i = 0; i < 9; i++) Add("Sword spark", 2, i, 3, tone, .028f);
        }
        else
        {
            Add("Ground halo", 1, 0, 65, tone, .085f);
            Add("Outer seal", 1, 1, 65, tone, .025f);
            Add("Inner seal", 1, 2, 65, tone, .018f);
            int count = style == "RecoveryAura" ? 6 : 8;
            for (int i = 0; i < count; i++) Add(style == "RecoveryAura" ? "Lotus petal" : "Seal mark", 3, i,
                style == "RecoveryAura" ? 19 : 4, tone, .027f);
            for (int i = 0; i < 8; i++) Add("Rising mote", 2, i, 3, tone, .024f);
        }
    }

    void Add(string name, int kind, int index, int count, Color color, float width)
    {
        var node = new GameObject(name);
        node.transform.SetParent(transform, false);
        var line = node.AddComponent<LineRenderer>();
        line.sharedMaterial = ink;
        line.useWorldSpace = false;
        line.positionCount = count;
        line.numCapVertices = 3;
        line.numCornerVertices = 2;
        line.widthCurve = kind == 0 ? new AnimationCurve(new Keyframe(0, .05f), new Keyframe(.35f, 1), new Keyframe(.8f, .65f), new Keyframe(1, 0)) : AnimationCurve.Linear(0, 1, 1, 1);
        strokes.Add(new Stroke { line = line, points = new Vector3[count], color = color, width = width, kind = kind, index = index });
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        elapsed += Time.deltaTime;
        Draw();
    }

    void Draw()
    {
        float progress = Mathf.Clamp01(elapsed / duration);
        float opacity = Mathf.Clamp01(elapsed / .06f) * Mathf.Clamp01((duration - elapsed) / .25f);
        foreach (var stroke in strokes)
        {
            if (stroke.line == null) continue;
            if (stroke.kind == 0) Crescent(stroke, progress);
            else if (stroke.kind == 1) Ring(stroke, progress);
            else if (stroke.kind == 2) Mote(stroke, progress);
            else Mark(stroke);
            stroke.line.SetPositions(stroke.points);
            Color color = stroke.color;
            float strength = stroke.kind == 0 && stroke.index == 0 ? .22f : stroke.kind == 1 && stroke.index == 0 ? .16f : .7f;
            color.a = opacity * strength;
            stroke.line.startColor = stroke.line.endColor = color;
            stroke.line.widthMultiplier = stroke.width;
            stroke.line.sortingLayerID = owner != null ? owner.sortingLayerID : 0;
            stroke.line.sortingOrder = owner != null ? owner.sortingOrder + (stroke.kind == 1 ? -1 : 2) : 40;
        }
    }

    void Crescent(Stroke stroke, float progress)
    {
        float r = radius * (stroke.index == 2 ? .83f : 1f) * Mathf.Lerp(.82f, 1.08f, progress);
        float sweep = Mathf.Lerp(-35f, 20f, progress) + (stroke.index == 2 ? -18f : 0f);
        for (int i = 0; i < stroke.points.Length; i++)
        {
            float t = (float)i / (stroke.points.Length - 1);
            float angle = (Mathf.Lerp(-100f, 100f, t) + sweep) * Mathf.Deg2Rad;
            stroke.points[i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0);
        }
    }

    void Ring(Stroke stroke, float progress)
    {
        float appear = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / .3f), 3);
        float r = radius * (stroke.index == 0 ? 1f : stroke.index == 1 ? .96f : .74f);
        r *= Mathf.Lerp(.65f, 1f, appear) * (1f + .025f * Mathf.Sin(elapsed * 4f));
        if (style == "RecoveryAura") r *= 1f + progress * .15f;
        for (int i = 0; i < stroke.points.Length; i++)
        {
            float angle = i * Mathf.PI * 2 / (stroke.points.Length - 1);
            stroke.points[i] = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * .43f, 0);
        }
    }

    void Mark(Stroke stroke)
    {
        bool lotus = style == "RecoveryAura";
        float angle = stroke.index * Mathf.PI * 2 / (lotus ? 6 : 8) + elapsed * (lotus ? .3f : .55f);
        for (int i = 0; i < stroke.points.Length; i++)
        {
            float t = (float)i / (stroke.points.Length - 1);
            float a = angle + (lotus ? Mathf.Sin(t * Mathf.PI * 2) * .23f : (t - .5f) * .13f);
            float r = radius * (lotus ? .25f + .65f * Mathf.Sin(t * Mathf.PI) : .8f + .16f * (i % 2));
            stroke.points[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .43f, 0);
        }
    }

    void Mote(Stroke stroke, float progress)
    {
        float seed = stroke.index * 2.39996f;
        Vector3 head;
        Vector3 tail;
        if (style == "MoonSlash")
        {
            Vector3 direction = new Vector3(Mathf.Cos(seed) * .5f + .65f, Mathf.Sin(seed), 0).normalized;
            head = direction * radius * (.3f + progress * .95f);
            tail = head - direction * .15f * (1 - progress);
        }
        else
        {
            float rise = Mathf.Repeat(elapsed * .55f + stroke.index / 8f, 1f);
            head = new Vector3(Mathf.Cos(seed + elapsed * .45f) * radius * .68f,
                -.2f + rise * 1.5f + Mathf.Sin(seed) * .12f, 0);
            tail = head - Vector3.up * .09f;
        }
        stroke.points[0] = tail;
        stroke.points[1] = Vector3.Lerp(tail, head, .7f) + Vector3.right * .025f;
        stroke.points[2] = head;
    }

    void OnDisable()
    {
        foreach (var stroke in strokes) if (stroke.line != null) stroke.line.enabled = false;
    }

    void OnDestroy()
    {
        if (ink != null) Destroy(ink);
    }
}
