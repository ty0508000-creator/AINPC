using System;
using UnityEngine;

/// <summary>A boss-owned crescent travels down its warned lane; swept hits prevent tunnelling.</summary>
public sealed class AshKingSwordWave : MonoBehaviour
{
    public const float Speed = 24f;
    PlayerStats target;
    Vector2 origin, direction;
    float distance, travelled, halfWidth;
    Action<Vector2> hit;
    bool hitTarget;
    public float Travelled => travelled;
    public float Range => distance;

    public static AshKingSwordWave Launch(Transform owner, PlayerStats target, Vector2 origin, Vector2 direction,
        float range, float halfWidth, Action<Vector2> onHit)
    {
        var node = new GameObject("재의 왕 · 날아가는 검기");
        node.transform.SetParent(owner, true);
        node.transform.position = origin;
        var wave = node.AddComponent<AshKingSwordWave>();
        wave.target = target;
        wave.origin = origin;
        wave.direction = direction.normalized;
        wave.distance = range;
        wave.halfWidth = halfWidth;
        wave.hit = onHit;
        EnemyAttackVfx.SwordFront(node.transform, origin, wave.direction, halfWidth * 2.15f);
        return wave;
    }

    void FixedUpdate()
    {
        if (target == null || !target.IsAlive) { Retire(); return; }
        Vector2 previous = origin + direction * travelled;
        travelled = Mathf.Min(distance, travelled + Speed * Time.fixedDeltaTime);
        Vector2 next = origin + direction * travelled;
        transform.position = next;
        Vector2 segment = next - previous;
        float t = Mathf.Clamp01(Vector2.Dot((Vector2)target.transform.position - previous, segment) /
            Mathf.Max(.00001f, segment.sqrMagnitude));
        if (!hitTarget && Vector2.Distance(target.transform.position, previous + segment * t) <= halfWidth)
        {
            hitTarget = true;
            hit?.Invoke(origin);
        }
        if (travelled >= distance) Retire();
    }

    public void Retire()
    {
        hit = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void OnDisable() => hit = null;
}
