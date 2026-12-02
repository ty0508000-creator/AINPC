using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Collections;
using UnityEngine.Rendering;
using UnityEngine.U2D;

/// <summary>Foot-anchored breathing for the authored village cast; owns its temporary sprite frames.</summary>
[DisallowMultipleComponent]
public sealed class VillageIdleMotion : MonoBehaviour
{
    const int FrameCount = 12;
    SpriteRenderer target;
    Sprite source;
    Sprite[] frames;
    float phase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachInLoadedScenes();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachInLoadedScenes();

    public static void AttachInLoadedScenes()
    {
        foreach (var renderer in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (renderer.sprite == null || !renderer.sprite.name.StartsWith("Village_", System.StringComparison.Ordinal) ||
                renderer.sprite.texture.name != "VillageCast" || renderer.GetComponent<VillageIdleMotion>() != null) continue;
            renderer.gameObject.AddComponent<VillageIdleMotion>();
        }
    }

    // Geometry must be prepared inside the player loop, not during scene loading/Awake.

    void Initialize()
    {
        if (frames != null) return;
        target = GetComponent<SpriteRenderer>();
        if (target == null || target.sprite == null) return;
        source = target.sprite;
        phase = Mathf.Abs(GetInstanceID() % 997) / 997f;
        frames = new Sprite[FrameCount];
        var vertices = source.vertices;
        float bottom = source.bounds.min.y;
        float height = source.bounds.size.y;
        for (int i = 0; i < FrameCount; i++)
        {
            float cycle = i * Mathf.PI * 2 / FrameCount;
            var deformed = new Vector2[vertices.Length];
            for (int v = 0; v < vertices.Length; v++)
            {
                float upper = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bottom + height * .25f, bottom + height, vertices[v].y));
                float breath = 1 - Mathf.Cos(cycle);
                // Stay inside the source rect: Unity rejects geometry beyond its texture rectangle.
                deformed[v] = vertices[v] + new Vector2(
                    -(vertices[v].x - source.bounds.center.x) * breath * .006f * upper,
                    -breath * height * .004f * upper);
                // Imported geometry can round a boundary slightly beyond rect after pixel conversion.
                deformed[v].x = Mathf.Clamp(deformed[v].x, -source.pivot.x / source.pixelsPerUnit + .00001f,
                    (source.rect.width - source.pivot.x) / source.pixelsPerUnit - .0001f);
                deformed[v].y = Mathf.Clamp(deformed[v].y, -source.pivot.y / source.pixelsPerUnit + .00001f,
                    (source.rect.height - source.pivot.y) / source.pixelsPerUnit - .0001f);
                // OverrideGeometry takes rect pixels, unlike Sprite.vertices (local world units).
                deformed[v] = deformed[v] * source.pixelsPerUnit + source.pivot;
            }
            frames[i] = Sprite.Create(source.texture, source.rect,
                new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height),
                source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            frames[i].name = source.name + "_Idle_" + i;
            frames[i].hideFlags = HideFlags.HideAndDontSave;
            frames[i].OverrideGeometry(deformed, source.triangles);
            // Keep the original image mapped to moving vertices instead of cropping its top edge.
            using (var uv = new NativeArray<Vector2>(source.uv, Allocator.Temp))
                frames[i].SetVertexAttribute(VertexAttribute.TexCoord0, uv);
        }
    }

    void LateUpdate() => Sample(Time.time);

    public void Sample(float gameTime)
    {
        Initialize();
        if (frames == null || !isActiveAndEnabled) return;
        int frame = Mathf.FloorToInt(Mathf.Repeat(gameTime / 3.2f + phase, 1f) * FrameCount);
        // VillageResident updates its legacy idleFrames in Update, so reapply even for the same frame.
        target.sprite = frames[frame];
    }

    void OnDisable()
    {
        if (target != null && source != null) target.sprite = source;
    }

    void OnDestroy()
    {
        if (target != null && source != null) target.sprite = source;
        if (frames == null) return;
        foreach (var frame in frames)
        {
            if (frame == null) continue;
            if (Application.isPlaying) Destroy(frame); else DestroyImmediate(frame);
        }
        frames = null;
    }
}
