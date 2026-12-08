using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class MonsterBase : MonoBehaviour, IDamageable
{
    [SerializeField] private MonsterData monsterData;
    [SerializeField] private Color hitFlashColor = Color.red;
    [SerializeField, Min(0.01f)] private float hitFlashDuration = 0.12f;

    [SerializeField, Min(0f)] private float noticeDuration = 0.25f;
    [SerializeField, Min(0.05f)] private float attackWindup = 0.45f;
    [SerializeField, Min(0f)] private float hitStunDuration = 0.18f;
    [SerializeField, Min(0.1f)] private float separationRadius = 0.9f;
    private static readonly HashSet<MonsterBase> activeMonsters = new HashSet<MonsterBase>();
    private readonly RaycastHit2D[] movementHits = new RaycastHit2D[16];
    private float noticedAt = -1f;
    private float attackDue = -1f;
    private float stunnedUntil;
    private Vector2 attackDirection;
    protected float ApproachSpeedMultiplier { get; private set; } = 1f;
    protected bool IsStaggered => Time.time < stunnedUntil;
    protected float NoticeDelay => noticeDuration;
    public bool IsWindingUp => attackDue >= 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveMonsters() => activeMonsters.Clear();

    protected virtual void OnEnable()
    {
        activeMonsters.Add(this);
        ApproachSpeedMultiplier = 0.88f + Mathf.Abs(GetInstanceID() % 25) * 0.01f;
        noticedAt = attackDue = -1f;
        stunnedUntil = 0f;
    }

    protected virtual void OnDisable()
    {
        activeMonsters.Remove(this);
        moveDirection = Vector2.zero;
        attackDue = noticedAt = -1f;
        if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = null;
        if (spriteRenderer != null) spriteRenderer.color = baseColor;
    }

    // Separation is applied before the body cast, so crowd steering cannot bypass walls.
    protected Vector2 SeparateFromNeighbours(Vector2 desired)
    {
        Vector2 separation = Vector2.zero;
        foreach (var other in activeMonsters)
        {
            if (other == null || other == this || other.IsDead) continue;
            Vector2 offset = (Vector2)transform.position - (Vector2)other.transform.position;
            float distance = offset.magnitude;
            if (distance >= separationRadius) continue;
            Vector2 away = distance > 0.001f ? offset / distance :
                (GetInstanceID() < other.GetInstanceID() ? Vector2.left : Vector2.right);
            separation += away * (1f - distance / separationRadius);
        }
        return Vector2.ClampMagnitude(desired + separation * 1.4f, 1f);
    }

    public MonsterData Data => monsterData;
    public bool IsDead { get; private set; }

    /// <summary>쓰러졌을 때 한 번 불린다. 보스 처치 진행 표시 같은 데 쓴다.</summary>
    public event System.Action<MonsterBase> Died;

    private float currentHP;
    /// <summary>남은 체력. 흡혈이 실제로 깎은 양을 재는 데 쓴다.</summary>
    public float CurrentHP => currentHP;
    private float lastAttackTime = -999f;
    private Vector2 moveDirection;

    private PlayerStats targetStats;
    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private MonsterSpawnPoint spawnPoint;
    private Coroutine hitFlashCoroutine;
    private Color baseColor = Color.white;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
            baseColor = spriteRenderer.color;

        // 맵 소품(나무·집)과 같은 기준으로 앞뒤 정렬 — 없으면 소품 뒤에 통째로 가려진다
        YSortRenderer.Attach(gameObject);
    }

    protected virtual void Start()
    {
        if (currentHP <= 0f)
            ResetHP();

        FindPlayer();
    }

    protected virtual void Update()
    {
        if (IsDead || monsterData == null)
            return;

        if (targetStats == null)
            FindPlayer();

        moveDirection = Vector2.zero;
        if (targetStats == null || !targetStats.IsAlive)
        {
            attackDue = noticedAt = -1f;
            return;
        }
        if (IsStaggered) return;

        Vector2 toPlayer = targetStats.transform.position - transform.position;
        float distance = toPlayer.magnitude;
        if (distance > monsterData.AggroRange * (noticedAt >= 0f ? 1.2f : 1f))
        {
            attackDue = noticedAt = -1f;
            return;
        }
        if (noticedAt < 0f) noticedAt = Time.time;
        if (Time.time < noticedAt + noticeDuration) return;

        if (attackDue >= 0f)
        {
            if (Time.time < attackDue) return;
            attackDue = -1f;
            lastAttackTime = Time.time;
            // A sidestep or leaving the range during anticipation avoids the melee hit.
            if (distance <= monsterData.AttackRange &&
                (distance < 0.001f || Vector2.Dot(toPlayer.normalized, attackDirection) >= 0.5f))
                Attack(targetStats);
            if (spriteRenderer != null) spriteRenderer.color = baseColor;
            return;
        }
        if (distance <= monsterData.AttackRange)
        {
            TryAttack();
            return;
        }
        moveDirection = toPlayer.normalized;
        UpdateFacing(moveDirection);
    }

    protected virtual void FixedUpdate()
    {
        if (!IsDead && CombatReaction.ConsumeMovement(this)) return;
        if (IsDead || monsterData == null || IsStaggered || targetStats == null || !targetStats.IsAlive)
            return;
        Vector2 movement = SeparateFromNeighbours(moveDirection);
        if (noticedAt < 0f || Time.time < noticedAt + noticeDuration || IsWindingUp) movement = Vector2.zero;
        if (movement.sqrMagnitude < 0.0001f) return;
        float step = monsterData.MoveSpeed * ApproachSpeedMultiplier * Time.fixedDeltaTime;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = rb.Cast(movement.normalized, filter, movementHits, step + 0.03f);
        for (int i = 0; i < count; i++)
        {
            var other = movementHits[i].collider.GetComponentInParent<MonsterBase>();
            if (other != null && Vector2.Dot(rb.position - (Vector2)other.transform.position, movement) > 0f)
                continue;
            step = Mathf.Min(step, Mathf.Max(0f, movementHits[i].distance - 0.03f));
        }
        rb.MovePosition(rb.position + movement * step);
    }

    public virtual void Initialize(MonsterData data, MonsterSpawnPoint ownerPoint)
    {
        monsterData = data;
        spawnPoint = ownerPoint;
        IsDead = false;
        noticedAt = attackDue = -1f;
        stunnedUntil = 0f;
        lastAttackTime = -999f;
        ResetHP();
        FindPlayer();
    }

    public virtual void TakeDamage(int damage)
    {
        if (damage <= 0 || IsDead || monsterData == null)
            return;

        currentHP = Mathf.Max(0f, currentHP - damage);
        PlayHitFlash();
        if (!(this is AshKingBoss))
        {
            stunnedUntil = Time.time + hitStunDuration;
            attackDue = -1f;
            lastAttackTime = Time.time;
            moveDirection = Vector2.zero;
        }

        if (currentHP <= 0f)
        {
            Die();
            return;
        }
    }

    protected virtual void Attack(PlayerStats player)
    {
        Vector2 origin = transform.position;
        Vector2 facing = ((Vector2)player.transform.position - origin).normalized;
        if (facing == Vector2.zero) facing = Vector2.down;
        EnemyAttackVfx.Slash(transform, origin, facing, monsterData.AttackRange, new Color(1f, .78f, .7f));
        player.TakeDamage(monsterData.AttackDamage,transform.position,monsterData.MonsterName);
    }

    protected virtual void Die()
    {
        if (IsDead)
            return;

        IsDead = true;
        activeMonsters.Remove(this);
        attackDue = -1f;
        foreach (var collider in GetComponentsInChildren<Collider2D>()) collider.enabled = false;
        moveDirection = Vector2.zero;

        if (targetStats == null)
            FindPlayer();

        if (targetStats != null && monsterData != null)
        {
            targetStats.AddEXP(monsterData.ExpReward);
            targetStats.OnKill();
        }

        if (monsterData != null && monsterData.DropTier > 0)
        {
            bool boss = GetComponent<StageBoss>() != null || this is AshKingBoss;
            float dropRateBonus = targetStats != null ? targetStats.Gear[ItemStat.DropRate] : 0f;
            var drop = ItemDrop.Roll(monsterData.DropTier, boss, dropRateBonus, ItemDatabase.Instance, ItemDrop.Rng);
            if (drop != null) ItemDrop.Spawn(drop, transform.position);
        }

        // 퀘스트 진행 보고 (Kill 목표의 targetId 는 MonsterData 의 monsterName)
        if (monsterData != null)
            QuestManager.Instance?.ReportKill(monsterData.MonsterName);

        Died?.Invoke(this);

        spawnPoint?.Clear(this);
        Destroy(gameObject);
    }

    private void TryAttack()
    {
        if (Time.time - lastAttackTime < monsterData.AttackCooldown)
            return;

        lastAttackTime = Time.time;
        attackDirection = ((Vector2)targetStats.transform.position - rb.position).normalized;
        attackDue = Time.time + attackWindup;
        targetStats.GetComponent<CombatReadability>()?.Warn(monsterData.MonsterName+" · 근접 공격");
        UpdateFacing(attackDirection);
        if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 0.65f, 0.2f);
    }

    private void ResetHP()
    {
        if (monsterData == null)
        {
            currentHP = 0f;
            return;
        }

        currentHP = monsterData.MaxHP;
    }

    private void FindPlayer()
    {
        targetStats = FindFirstObjectByType<PlayerStats>();
    }

    private void UpdateFacing(Vector2 direction)
    {
        if (spriteRenderer == null)
            return;

        if (direction.x < -0.01f)
            spriteRenderer.flipX = true;
        else if (direction.x > 0.01f)
            spriteRenderer.flipX = false;
    }

    private void PlayHitFlash()
    {
        if (spriteRenderer == null || hitFlashDuration <= 0f)
            return;

        if (hitFlashCoroutine != null)
            StopCoroutine(hitFlashCoroutine);

        hitFlashCoroutine = StartCoroutine(HitFlashCoroutine());
    }

    private IEnumerator HitFlashCoroutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);

        if (spriteRenderer != null)
            spriteRenderer.color = IsWindingUp ? new Color(1f, 0.65f, 0.2f) : baseColor;

        hitFlashCoroutine = null;
    }

    private void OnDestroy()
    {
        spawnPoint?.Clear(this);
    }
}
