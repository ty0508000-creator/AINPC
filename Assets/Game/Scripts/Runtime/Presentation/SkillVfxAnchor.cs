using UnityEngine;

/// <summary>투명 셀 여백을 제외한 기준 자세의 발·몸 중심. 시전 모션 중 기준점이 흔들리지 않게 캐시한다.</summary>
[DisallowMultipleComponent]
public sealed class SkillVfxAnchor : MonoBehaviour
{
    SpriteRenderer actor;
    float bottom, top;

    public static SkillVfxAnchor Get(Transform target)
    {
        var anchor = target.GetComponent<SkillVfxAnchor>();
        return anchor != null ? anchor : target.gameObject.AddComponent<SkillVfxAnchor>();
    }

    public Vector3 Feet => actor != null
        ? actor.transform.TransformPoint(new Vector3(0, actor.flipY ? -top : bottom, 0))
        : transform.position;

    public Vector3 BodyCenter => actor != null
        ? actor.transform.TransformPoint(new Vector3(0, (bottom + top) * .5f * (actor.flipY ? -1 : 1), 0))
        : transform.position;

    void Awake()
    {
        actor = GetComponent<SpriteRenderer>();
        if (actor == null) actor = GetComponentInChildren<SpriteRenderer>();
        if (actor == null || actor.sprite == null) return;
        var vertices = actor.sprite.vertices;
        if (vertices.Length == 0) return;
        bottom = top = vertices[0].y;
        foreach (var vertex in vertices)
        {
            bottom = Mathf.Min(bottom, vertex.y);
            top = Mathf.Max(top, vertex.y);
        }
    }
}
