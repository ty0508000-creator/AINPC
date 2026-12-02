using UnityEngine;
using UnityEngine.Tilemaps;

[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float smoothSpeed = 5f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0f, -10f);
    [SerializeField] private float snapDistance = 30f;
    [SerializeField, Min(0f)] private float lookAhead = 0.8f;
    [SerializeField, Min(0.1f)] private float zoomSpeed = 3f;
    [SerializeField, Min(5f)] private float maximumBossSize = 28f;
    [SerializeField, Range(0.4f, 0.95f)] private float combatFrameFraction = 0.72f;
    [SerializeField] private bool constrainToMap = true;
    [Tooltip("Optional explicit world bounds. Otherwise the smallest Ground tilemap containing the player is used.")]
    [SerializeField] private Collider2D mapBoundary;
    [SerializeField, Range(0f, 1f)] private float shakeStrength = 0.6f;
    [SerializeField, Min(0f)] private float maximumShake = 0.15f;

    private Camera view;
    private float explorationSize;
    private Vector3 followPos, lastTargetPosition;
    private Vector2 lead;
    private bool positioned;
    private Tilemap[] maps;
    private AshKingBoss[] ashKings;
    private StageBoss[] stageBosses;
    private float nextScan;
    private float shakeStarted, shakeUntil, shakeMagnitude;

    public float ShakeStrength { get => shakeStrength; set => shakeStrength = Mathf.Clamp01(value); }

    void Awake()
    {
        view = GetComponent<Camera>();
        explorationSize = view.orthographicSize;
        followPos = transform.position;
    }

    void OnEnable() { positioned = false; nextScan = 0f; }

    void LateUpdate()
    {
        FindTargetIfMissing();
        if (target == null || Time.timeScale == 0f) return;
        ScanScene();
        if (!positioned || Vector3.Distance(lastTargetPosition, target.position) > snapDistance)
            SnapToTarget();

        float dt = Time.deltaTime;
        Vector2 velocity = ((Vector2)target.position - (Vector2)lastTargetPosition) / Mathf.Max(dt, 0.0001f);
        lead = Vector2.Lerp(lead, Vector2.ClampMagnitude(velocity * 0.18f, lookAhead), Blend(4f, dt));
        lastTargetPosition = target.position;
        Bounds focus = new Bounds(target.position, Vector3.one * 2f);
        bool telegraph;
        bool combat = TryCombatBounds(ref focus, out telegraph);
        Vector3 desired = combat ? focus.center + offset : target.position + (Vector3)lead + offset;
        desired.z = target.position.z + offset.z;
        followPos = Vector3.Lerp(followPos, desired, Blend(smoothSpeed, dt));

        Bounds world;
        bool bounded = TryWorldBounds(out world);
        if (view.orthographic)
        {
            float wanted = explorationSize;
            if (combat)
            {
                // Include the current camera center while it catches up with the combat center.
                Vector2 extent = new Vector2(
                    Mathf.Max(Mathf.Abs(focus.min.x - followPos.x), Mathf.Abs(focus.max.x - followPos.x)),
                    Mathf.Max(Mathf.Abs(focus.min.y - followPos.y), Mathf.Abs(focus.max.y - followPos.y)));
                wanted = Mathf.Clamp(Mathf.Max(extent.y, extent.x / Mathf.Max(0.1f, view.aspect)) /
                    combatFrameFraction, explorationSize, maximumBossSize);
            }
            if (bounded) wanted = Mathf.Min(wanted, MaximumMapSize(world, view.aspect));
            wanted = Mathf.Max(0.1f, wanted);
            // Reveal danger immediately, then return to exploration framing gently.
            view.orthographicSize = wanted > view.orthographicSize ? wanted :
                Mathf.Lerp(view.orthographicSize, wanted, Blend(zoomSpeed, dt));
            if (bounded) view.orthographicSize = Mathf.Min(view.orthographicSize, MaximumMapSize(world, view.aspect));
        }
        if (bounded && view.orthographic)
            followPos = ClampToMap(followPos, world, view.orthographicSize, view.aspect);

        Vector3 shake = Vector3.zero;
        if (Time.time < shakeUntil)
        {
            float remaining = Mathf.Clamp01((shakeUntil - Time.time) / Mathf.Max(0.001f, shakeUntil - shakeStarted));
            float amount = shakeMagnitude * shakeStrength * remaining * (telegraph ? 0.25f : 1f);
            shake = new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 89f + 1f), 0f) * amount;
        }
        Vector3 finalPosition = followPos + shake;
        if (bounded && view.orthographic)
            finalPosition = ClampToMap(finalPosition, world, view.orthographicSize, view.aspect);
        transform.position = finalPosition;
    }

    static float Blend(float speed, float dt) => 1f - Mathf.Exp(-Mathf.Max(0f, speed) * dt);

    public static float MaximumMapSize(Bounds bounds, float aspect) =>
        Mathf.Max(0.1f, Mathf.Min(bounds.extents.y, bounds.extents.x / Mathf.Max(0.1f, aspect)));

    public static Vector3 ClampToMap(Vector3 position, Bounds bounds, float size, float aspect)
    {
        float halfWidth = size * Mathf.Max(0.1f, aspect);
        position.x = bounds.size.x <= halfWidth * 2f ? bounds.center.x :
            Mathf.Clamp(position.x, bounds.min.x + halfWidth, bounds.max.x - halfWidth);
        position.y = bounds.size.y <= size * 2f ? bounds.center.y :
            Mathf.Clamp(position.y, bounds.min.y + size, bounds.max.y - size);
        return position;
    }

    void ScanScene()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + 0.5f;
        maps = FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
        ashKings = FindObjectsByType<AshKingBoss>(FindObjectsSortMode.None);
        stageBosses = FindObjectsByType<StageBoss>(FindObjectsSortMode.None);
    }

    bool TryWorldBounds(out Bounds bounds)
    {
        bounds = default;
        if (!constrainToMap) return false;
        if (mapBoundary != null && mapBoundary.enabled && mapBoundary.gameObject.activeInHierarchy)
        { bounds = mapBoundary.bounds; return bounds.size.x > 0f && bounds.size.y > 0f; }
        float smallest = float.PositiveInfinity;
        if (maps == null) return false;
        foreach (var map in maps)
        {
            if (map == null || !map.gameObject.activeInHierarchy || map.name != "Ground") continue;
            var renderer = map.GetComponent<TilemapRenderer>();
            if (renderer == null || !renderer.enabled) continue;
            Bounds candidate = renderer.bounds;
            Vector3 point = target.position; point.z = candidate.center.z;
            float area = candidate.size.x * candidate.size.y;
            if (!candidate.Contains(point) || area <= 0f || area >= smallest) continue;
            smallest = area; bounds = candidate;
        }
        return !float.IsPositiveInfinity(smallest);
    }

    bool TryCombatBounds(ref Bounds focus, out bool telegraph)
    {
        telegraph = false;
        var stats = target.GetComponent<PlayerStats>();
        if (stats != null && !stats.IsAlive) return false;
        AshKingBoss nearest = null;
        float distance = float.PositiveInfinity;
        if (ashKings != null)
            foreach (var boss in ashKings)
            {
                if (boss == null || !boss.isActiveAndEnabled || !boss.Fighting || boss.IsDead) continue;
                float candidate = Vector2.Distance(target.position, boss.transform.position);
                if (candidate >= distance || candidate > 40f) continue;
                nearest = boss; distance = candidate;
            }
        if (nearest != null)
        {
            focus.Encapsulate(nearest.CameraFocusBounds);
            telegraph = nearest.Phase == AshKingBoss.CombatPhase.Telegraph;
            return true;
        }
        if (stageBosses != null)
            foreach (var marker in stageBosses)
            {
                if (marker == null || !marker.isActiveAndEnabled) continue;
                var monster = marker.GetComponent<MonsterBase>();
                if (monster == null || monster.IsDead || monster.Data == null || monster is AshKingBoss) continue;
                if (Vector2.Distance(target.position, monster.transform.position) > monster.Data.AggroRange) continue;
                focus.Encapsulate(new Bounds(monster.transform.position, Vector3.one * 3f));
                var regional = monster as RegionalMonster;
                if (regional != null)
                {
                    focus.Encapsulate(regional.CameraFocusBounds);
                    telegraph |= regional.TelegraphVisible;
                }
                return true;
            }
        return false;
    }

    public void SnapToTarget()
    {
        FindTargetIfMissing();
        if (target == null) return;
        lead = Vector2.zero;
        lastTargetPosition = target.position;
        followPos = target.position + offset;
        positioned = true;
        nextScan = 0f; ScanScene();
        Bounds world;
        if (view != null && view.orthographic)
        {
            view.orthographicSize = explorationSize;
            if (TryWorldBounds(out world))
            {
                view.orthographicSize = Mathf.Min(explorationSize, MaximumMapSize(world, view.aspect));
                followPos = ClampToMap(followPos, world, view.orthographicSize, view.aspect);
            }
        }
        shakeUntil = 0f;
        transform.position = followPos;
    }

    public void Shake(float duration, float magnitude)
    {
        if (duration <= 0f || magnitude <= 0f || !isActiveAndEnabled) return;
        shakeStarted = Time.time;
        shakeUntil = Time.time + Mathf.Min(duration, 0.6f);
        shakeMagnitude = Mathf.Min(magnitude, maximumShake);
    }

    void OnDisable()
    {
        shakeUntil = 0f;
        if (positioned) transform.position = followPos;
        if (view != null && view.orthographic) view.orthographicSize = explorationSize;
    }

    private void FindTargetIfMissing()
    {
        if (target != null) return;
        var player = FindFirstObjectByType<PlayerStats>();
        if (player != null) target = player.transform;
    }
}
