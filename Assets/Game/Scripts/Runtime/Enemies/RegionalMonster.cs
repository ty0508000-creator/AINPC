using System.Collections.Generic;
using UnityEngine;

/// <summary>사냥터 전용 예고 공격. 기존 몬스터의 피해·경험치·퀘스트 보고를 재사용한다.</summary>
public sealed class RegionalMonster : MonsterBase
{
    public enum Style { Spores, Volley, Cleave, Rush }
    public enum Phase { Walking, Windup, Striking, Recovering, Staggered }
    [SerializeField] Style style;
    [SerializeField, Min(.2f)] float windup = .8f;
    [SerializeField, Min(.1f)] float recoveryDuration = .55f;
    [SerializeField, Min(1)] float leashDistance = 12;
    public Style AttackStyle => style;
    public Phase CurrentPhase { get; private set; }
    public int AttackCount { get; private set; }
    public bool TelegraphVisible => warning != null && warning.gameObject.activeSelf;
    public Bounds CameraFocusBounds
    {
        get
        {
            var bounds = new Bounds(transform.position, Vector3.one * 3f);
            if (TelegraphVisible)
                for (int i = 0; i < warning.positionCount; i++) bounds.Encapsulate(warning.GetPosition(i));
            return bounds;
        }
    }
    Rigidbody2D body;
    SpriteRenderer renderer;
    PlayerStats player;
    Vector2 home, direction, lockedOrigin, lockedDirection;
    float due, readyAt, rushRemaining;
    bool rushHit;
    bool noticed;
    float noticeReadyAt;
    LineRenderer warning;
    Material material;
    EnemyAttackVfx rushVfx;
    readonly List<RegionalProjectile> projectiles = new List<RegionalProjectile>();
    readonly RaycastHit2D[] hits = new RaycastHit2D[16];

    protected override void Awake()
    {
        base.Awake(); body = GetComponent<Rigidbody2D>(); renderer = GetComponent<SpriteRenderer>();
    }
    public override void Initialize(MonsterData data, MonsterSpawnPoint ownerPoint)
    {
        base.Initialize(data, ownerPoint); home = transform.position; CurrentPhase = Phase.Walking;
        noticed = false; readyAt = Time.time + .7f; AttackCount = 0; player = FindFirstObjectByType<PlayerStats>(); initialized = true;
    }
    public override void TakeDamage(int damage)
    {
        base.TakeDamage(damage);
        if (damage <= 0 || IsDead || Data == null) return;
        ResetAttack();
        CurrentPhase = Phase.Staggered;
        direction = Vector2.zero;
        readyAt = Mathf.Max(readyAt, Time.time + recoveryDuration);
    }

    bool initialized;
    // 씬에 직접 놓인 몬스터(지역 보스)는 출현 지점이 Initialize 를 불러 주지 않는다. 안 부르면 귀환 위치가 원점이 된다.
    protected override void Start()
    {
        base.Start();
        if (!initialized && Data != null) Initialize(Data, null);
    }
    protected override void Update()
    {
        if (IsDead || Data == null || Time.timeScale == 0) return;
        projectiles.RemoveAll(p => p == null);
        if (player == null) player = FindFirstObjectByType<PlayerStats>();
        if (player == null || !player.IsAlive) { ResetAttack(); direction = Vector2.zero; return; }
        if (IsStaggered)
        {
            ResetAttack();
            CurrentPhase = Phase.Staggered;
            direction = Vector2.zero;
            readyAt = Mathf.Max(readyAt, Time.time + recoveryDuration);
            return;
        }
        if (CurrentPhase == Phase.Staggered) CurrentPhase = Phase.Walking;
        Vector2 delta = (Vector2)player.transform.position - body.position;
        if (Vector2.Distance(home, body.position) > leashDistance || Vector2.Distance(home, player.transform.position) > leashDistance + 3)
        {
            noticed = false; ResetAttack(); direction = Vector2.Distance(body.position, home) > .3f ? (home - body.position).normalized : Vector2.zero; return;
        }
        if (CurrentPhase == Phase.Windup)
        {
            direction = Vector2.zero;
            if (Time.time >= due) Strike(); return;
        }
        if (CurrentPhase == Phase.Striking) return;
        if (CurrentPhase == Phase.Recovering)
        {
            direction = Vector2.zero;
            if (Time.time >= due) CurrentPhase = Phase.Walking; return;
        }
        if (delta.magnitude > Data.AggroRange * (noticed ? 1.2f : 1f))
        { noticed = false; direction = Vector2.zero; return; }
        if (!noticed) { noticed = true; noticeReadyAt = Time.time + NoticeDelay; }
        if (Time.time < noticeReadyAt) { direction = Vector2.zero; return; }
        if (Time.time >= readyAt && delta.magnitude <= Data.AttackRange) { BeginAttack(delta); return; }
        // 강가의 박쥐는 근접 플레이어에게서 거리를 벌리며 다음 사격을 준비한다.
        direction = style == Style.Volley && delta.magnitude < 3.5f ? -delta.normalized :
            delta.magnitude > Data.AttackRange * .85f ? delta.normalized : Vector2.zero;
        if (renderer != null && Mathf.Abs(delta.x) > .01f) renderer.flipX = delta.x < 0;
    }
    protected override void FixedUpdate()
    {
        if (!IsDead && CombatReaction.ConsumeMovement(this)) return;
        if (IsDead || Data == null || IsStaggered || player == null || !player.IsAlive) return;
        if (CurrentPhase == Phase.Striking)
        {
            float distance = Mathf.Min(rushRemaining, 9 * Time.fixedDeltaTime);
            float allowed = FreeDistance(lockedDirection, distance);
            Vector2 start = body.position, finish = start + lockedDirection * allowed;
            if (!rushHit && SegmentDistance(player.transform.position, start, finish) <= .85f)
            { player.TakeDamage(Data.AttackDamage,transform.position,Data.MonsterName+" · 돌진"); rushHit = true; }
            body.MovePosition(finish); rushRemaining -= allowed;
            if (allowed < distance - .001f || rushRemaining <= .001f) Recover();
            return;
        }
        if (direction == Vector2.zero) return;
        Vector2 move = Steer(SeparateFromNeighbours(direction));
        float step = Data.MoveSpeed * ApproachSpeedMultiplier * Time.fixedDeltaTime;
        body.MovePosition(body.position + move * FreeDistance(move, step));
    }
    void BeginAttack(Vector2 delta)
    {
        CurrentPhase = Phase.Windup; direction = Vector2.zero; due = Time.time + windup / ApproachSpeedMultiplier;
        lockedOrigin = body.position; lockedDirection = delta.sqrMagnitude > .001f ? delta.normalized : Vector2.right;
        readyAt = due + Data.AttackCooldown;
        ShowWarning();
        if(player!=null)player.GetComponent<CombatReadability>()?.Warn(Data.MonsterName);
    }
    void Strike()
    {
        HideWarning(); AttackCount++;
        if (style == Style.Volley)
        {
            var volleyTargets = new HashSet<PlayerStats>();
            for (int i = -1; i <= 1; i++) Shoot(Quaternion.Euler(0,0,i*14) * lockedDirection, volleyTargets);
        }
        else if (style == Style.Rush)
        {
            CurrentPhase = Phase.Striking; rushRemaining = 4.8f; rushHit = false;
            rushVfx = EnemyAttackVfx.Along(transform, "beam", body.position - lockedDirection * 1.45f,
                body.position + lockedDirection * .6f, .76f, .28f, follow: true);
            return;
        }
        else
        {
            if (style == Style.Spores)
                EnemyAttackVfx.Play(transform, "spores", lockedOrigin, Vector2.one * (Data.AttackRange * 2.35f), .37f);
            else
                EnemyAttackVfx.Slash(transform, lockedOrigin, lockedDirection, Data.AttackRange, new Color(.88f, .66f, 1f));
            Vector2 offset = (Vector2)player.transform.position - lockedOrigin;
            bool inRange = offset.magnitude <= Data.AttackRange;
            bool inArc = style == Style.Spores || offset.sqrMagnitude < .001f || Vector2.Dot(offset.normalized,lockedDirection) >= Mathf.Cos(55*Mathf.Deg2Rad);
            if (inRange && inArc) player.TakeDamage(Data.AttackDamage,lockedOrigin,Data.MonsterName+(style==Style.Spores?" · 포자":" · 휘두르기"));
        }
        Recover();
    }
    void Recover() { StopRushVfx(); CurrentPhase = Phase.Recovering; due = Time.time + recoveryDuration; direction = Vector2.zero; }
    void ResetAttack() { StopRushVfx(); CurrentPhase = Phase.Walking; HideWarning(); }
    void StopRushVfx()
    {
        if (rushVfx == null) return;
        rushVfx.gameObject.SetActive(false);
        Destroy(rushVfx.gameObject);
        rushVfx = null;
    }
    float FreeDistance(Vector2 vector, float distance)
    {
        if (vector == Vector2.zero) return 0;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = body.Cast(vector, filter, hits, distance + .04f);
        float free = distance;
        for (int i = 0; i < count; i++)
        {
            var collider = hits[i].collider;
            if (collider == null || collider.GetComponentInParent<PlayerStats>() != null) continue;
            var other = collider.GetComponentInParent<MonsterBase>();
            if (other != null && Vector2.Dot(body.position - (Vector2)other.transform.position, vector) > 0f) continue;
            free = Mathf.Min(free, Mathf.Max(0,hits[i].distance - .04f));
        }
        return free;
    }
    Vector2 Steer(Vector2 desired)
    {
        if (FreeDistance(desired,.8f) > .6f) return desired;
        foreach (float angle in new[] { 45f,-45f,90f,-90f })
        { Vector2 alternative = Quaternion.Euler(0,0,angle) * desired; if (FreeDistance(alternative,.8f) > .6f) return alternative; }
        return Vector2.zero;
    }
    static float SegmentDistance(Vector2 point, Vector2 a, Vector2 b)
    { Vector2 ab=b-a;return Vector2.Distance(point,a+ab*Mathf.Clamp01(Vector2.Dot(point-a,ab)/Mathf.Max(.00001f,ab.sqrMagnitude))); }
    void EnsureMaterial()
    { if (material == null) material = new Material(Shader.Find("Sprites/Default")); }
    void ShowWarning()
    {
        EnsureMaterial();
        if (warning == null)
        {
            var go = new GameObject("지역 공격 예고");go.transform.SetParent(transform,true);
            warning=go.AddComponent<LineRenderer>();warning.sharedMaterial=material;warning.useWorldSpace=true;
            warning.sortingOrder=YSortRenderer.WorldOverlayOrder;warning.startWidth=warning.endWidth=.045f;
        }
        Color color=style==Style.Volley?new Color(.4f,.9f,1,.85f):style==Style.Spores?new Color(.8f,.9f,.25f,.85f):new Color(1,.45f,.2f,.9f);
        warning.startColor=warning.endColor=color;warning.gameObject.SetActive(true);
        if(style==Style.Rush||style==Style.Volley)
        {
            float length=style==Style.Rush?4.8f:Data.AttackRange+1.6f;
            if (style == Style.Rush)
            {
                Vector2 end = lockedOrigin + lockedDirection * length;
                float heading = Mathf.Atan2(lockedDirection.y, lockedDirection.x);
                warning.loop = true;
                warning.positionCount = 26;
                for (int i = 0; i <= 12; i++)
                {
                    float angle = heading - Mathf.PI * .5f + i * Mathf.PI / 12f;
                    warning.SetPosition(i, end + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .85f);
                    warning.SetPosition(13 + i, lockedOrigin - new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .85f);
                }
            }
            else
            {
                warning.loop = false;
                warning.positionCount = 5;
                warning.SetPosition(0, lockedOrigin + (Vector2)(Quaternion.Euler(0, 0, -14) * lockedDirection) * length);
                warning.SetPosition(1, lockedOrigin);
                warning.SetPosition(2, lockedOrigin + lockedDirection * length);
                warning.SetPosition(3, lockedOrigin);
                warning.SetPosition(4, lockedOrigin + (Vector2)(Quaternion.Euler(0, 0, 14) * lockedDirection) * length);
            }
        }
        else
        {
            bool circle=style==Style.Spores;warning.loop=true;warning.positionCount=circle?36:29;
            float facing=Mathf.Atan2(lockedDirection.y,lockedDirection.x);
            for(int i=0;i<warning.positionCount;i++)
            {
                if(!circle&&i==28){warning.SetPosition(i,lockedOrigin);continue;}
                float angle=circle?i*Mathf.PI*2/36:facing+Mathf.Lerp(-55,55,i/27f)*Mathf.Deg2Rad;
                warning.SetPosition(i,lockedOrigin+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*Data.AttackRange);
            }
        }
    }
    void HideWarning() { if(warning!=null)warning.gameObject.SetActive(false); }
    void Shoot(Vector2 vector, HashSet<PlayerStats> volleyTargets)
    {
        var go=new GameObject("강가 박쥐 탄");go.layer=gameObject.layer;go.transform.position=body.position+vector*.6f;
        EnemyAttackVfx.Along(go.transform, "wisp", go.transform.position,
            (Vector2)go.transform.position + vector * .88f, .76f, .24f, follow: true);
        var rigidbody=go.AddComponent<Rigidbody2D>();rigidbody.gravityScale=0;rigidbody.constraints=RigidbodyConstraints2D.FreezeRotation;rigidbody.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
        var collider=go.AddComponent<CircleCollider2D>();collider.isTrigger=true;collider.radius=.15f;
        var projectile=go.AddComponent<RegionalProjectile>();projectile.Initialize(vector,Data.AttackDamage,5.5f,(Data.AttackRange+1)/5.5f,volleyTargets);projectiles.Add(projectile);
    }
    protected override void OnDisable()
    {
        base.OnDisable();
        StopRushVfx();
        noticed = false;
        direction=Vector2.zero;CurrentPhase=Phase.Walking;HideWarning();
        foreach(var projectile in projectiles)if(projectile!=null){projectile.gameObject.SetActive(false);Destroy(projectile.gameObject);}projectiles.Clear();
        if(warning!=null){warning.gameObject.SetActive(false);Destroy(warning.gameObject);warning=null;}
        if(material!=null){Destroy(material);material=null;}
    }
}

