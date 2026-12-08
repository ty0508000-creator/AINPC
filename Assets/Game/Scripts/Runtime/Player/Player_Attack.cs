using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player_Attack : MonoBehaviour
{
    const float SwingStartTimeout = .5f;
    static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");
    // A bare test actor has no inventory; real players must equip a weapon.
    public bool HasWeapon => GetComponent<PlayerInventory>() is not PlayerInventory inventory ||
        inventory.GetEquipped(ItemCategory.Weapon) != null;
    [Header("Normal Attack (LMB)")]
    [SerializeField] private int attackDamage = 6;   // 낡은 검(+4)을 끼면 장비 도입 전과 같은 10
    [SerializeField] private float attackRange = 1f;
    [SerializeField] private float attackWidth = 1f;
    [SerializeField] private float attackCooldown = 0.8f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Dash Attack (RMB)")]
    [SerializeField] private float maxChargeTime = 1.5f;
    [SerializeField] private float minDashDistance = 1f;
    [SerializeField] private float maxDashDistance = 7f;
    [SerializeField] private int minDashDamage = 5;
    [SerializeField] private int maxDashDamage = 25;
    [SerializeField] private float dashSpeed = 20f;
    [SerializeField] private float dashCooldown = 5f;

    [Header("Audio")]
    [SerializeField] private AudioClip swingSfx;   // 휘두르는 소리
    [SerializeField] private AudioClip hitSfx;     // 적에 명중하는 타격음
    [SerializeField] private AudioClip dashSfx;    // 대시 소리
    [SerializeField] private float pitchVariation = 0.1f;

    public bool IsInvincible { get; private set; }
    public bool IsSwinging => swingEntered ? IsAttackMotionPlaying() : Time.time < swingStartDeadline;
    public int AttackPower => attackDamage + (GetComponent<PlayerStats>()?.AttackBonus ?? 0);
    public LayerMask EnemyLayer => enemyLayer;
    float SpeedMultiplier => GetComponent<PlayerStats>()?.AttackSpeed ?? 1f;
    /// <summary>공격속도를 반영한 기본 공격 간격.</summary>
    public float AttackInterval => attackCooldown / SpeedMultiplier;
    /// <summary>공격속도를 반영한 돌진 쿨타임.</summary>
    public float DashInterval => dashCooldown / SpeedMultiplier;

    // 치명타·보스 피해·흡혈은 PlayerStats.DealDamage 가 처리한다.
    internal event System.Action<int, float> DamageBatchResolved;
    internal bool ResolvingDamageBatch { get; private set; }

    float Hit(IDamageable target, int damage)
    {
        if (!HasWeapon) return 0f;
        var monster = target as MonsterBase;
        float hpBefore = monster != null ? monster.CurrentHP : 0f;
        var stats = GetComponent<PlayerStats>();
        if (stats != null) stats.DealDamage(target, damage, damage>AttackPower?1.8f:1f);
        else target.TakeDamage(damage);
        return monster != null ? Mathf.Max(0f, hpBefore - monster.CurrentHP) : 0f;
    }

    private Player_Controller playerController;
    private Animator animator;
    private Rigidbody2D rb;
    private AudioSource audioSource;
    private SpriteRenderer rangeDisplay;
    private Sprite rangeSprite;
    private readonly List<Collider2D> dashColliders = new();
    private readonly List<RaycastHit2D> dashObstructions = new();
    private bool swingEntered;
    private float swingStartDeadline;

    private float lastAttackTime = -99f;
    private float lastDashTime = -99f;

    private bool isCharging = false;
    private float chargeTime = 0f;
    private Vector2 dashDir = Vector2.right;

    void Start()
    {
        if (GetComponent<QuestNavigationHUD>() == null) gameObject.AddComponent<QuestNavigationHUD>();
        playerController = GetComponent<Player_Controller>();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    void PlayClip(AudioClip clip)
    {
        if (clip == null || audioSource == null) return;
        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        audioSource.PlayOneShot(clip);
    }

    void Update()
    {
        if (DialogueManager.IsDialogueOpen || PauseMenuUI.IsOpen || RpgUI.IsOpen || InventoryWindow.IsOpen || Time.timeScale == 0f ||
            (GetComponent<PlayerStats>() != null && GetComponent<PlayerStats>().HP <= 0f) ||
            Mouse.current == null || (GetComponent<ControlManager>() != null && !GetComponent<ControlManager>().IsPlayerControlled) ||
            (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
        {
            CancelCharge();
            return;
        }

        if (!HasWeapon)
        {
            CancelCharge();
            if (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)
                GameFlow.Instance.ShowNotice("무기를 장착하세요. [I] 아이템");
            return;
        }

        if (IsInvincible || IsSwinging || playerController?.IsActionLocked == true)
        {
            CancelCharge();
            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && Time.time - lastAttackTime >= AttackInterval)
        {
            NormalAttack();
            CancelCharge();
            return;
        }

        HandleDashCharge();
    }

    void NormalAttack()
    {
        if (!HasWeapon) return;
        lastAttackTime = Time.time;
        Vector2 dir = Player_Controller.AimDirection(transform.position, playerController?.LastMoveDir ?? Vector2.right);
        BeginSwing(dir);

        float angle = Vector2.SignedAngle(Vector2.up, dir);
        Vector2 center = rb.position + dir * attackRange;
        Vector2 boxSize = new Vector2(attackWidth * 1.5f, attackWidth * 2f);

        if (swingSfx != null) PlayClip(swingSfx); else GameAudio.Play("swing");

        Collider2D[] hits = Physics2D.OverlapBoxAll(center, boxSize, angle, enemyLayer);
        var damaged = new HashSet<IDamageable>();
        bool hitAny = false;
        foreach (var hit in hits)
        {
            var damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable != null && damaged.Add(damageable))
            {
                Hit(damageable, AttackPower);
                hitAny = true;
            }
        }
        if (hitAny) { if (hitSfx != null) PlayClip(hitSfx); else GameAudio.Play("hit"); }
    }

    void BeginSwing(Vector2 direction)
    {
        playerController?.FaceAction(direction, 0f);
        swingEntered = false;
        swingStartDeadline = Time.time + SwingStartTimeout;
        TrySetTrigger("Attack");
    }

    bool IsAttackMotionPlaying()
    {
        return animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null &&
            (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == AttackState ||
                (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == AttackState));
    }

    void LateUpdate()
    {
        if (!swingEntered && Time.time >= swingStartDeadline) return;

        if (IsAttackMotionPlaying())
        {
            swingEntered = true;
            swingStartDeadline = 0f;
        }
        else if (swingEntered)
            swingEntered = false;
    }

    void ShowDashRange()
    {
        float distance = GetDashTravelDistance(Mathf.Clamp01(chargeTime / maxChargeTime), dashDir);
        Vector2 center = rb.position + dashDir * (distance * .5f);
        float angle = Vector2.SignedAngle(Vector2.up, dashDir);
        if (rangeDisplay == null)
        {
            var display = new GameObject("Dash range preview");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(display, gameObject.scene);
            rangeDisplay = display.AddComponent<SpriteRenderer>();
            var texture = Texture2D.whiteTexture;
            rangeSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), texture.width);
            rangeDisplay.sprite = rangeSprite;
            rangeDisplay.sortingOrder = YSortRenderer.WorldOverlayOrder;
            rangeDisplay.color = new Color(1f, 1f, 1f, .22f);
        }

        rangeDisplay.transform.SetPositionAndRotation(
            new Vector3(center.x, center.y, transform.position.z), Quaternion.Euler(0f, 0f, angle));
        rangeDisplay.transform.localScale = new Vector3(attackWidth, distance, 1f);
        rangeDisplay.enabled = distance > 0f;
    }

    void HideDashRange()
    {
        if (rangeDisplay != null) rangeDisplay.enabled = false;
    }

    Vector2 GetMouseDirection()
    {
        if (Camera.main == null || Mouse.current == null) return dashDir;
        Vector2 mouseWorld = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 dir = mouseWorld - rb.position;
        return dir.sqrMagnitude > 0.001f ? dir.normalized : dashDir;
    }

    void HandleDashCharge()
    {
        if (Mouse.current.rightButton.isPressed && Time.time - lastDashTime < DashInterval)
            return;

        if (Mouse.current.rightButton.isPressed)
        {
            isCharging = true;
            chargeTime = Mathf.Min(chargeTime + Time.deltaTime, maxChargeTime);
            dashDir = GetMouseDirection();
            ShowDashRange();
        }
        else if (isCharging)
            ReleaseDashCharge();
    }

    void ReleaseDashCharge()
    {
        float ratio = Mathf.Clamp01(chargeTime / maxChargeTime);
        CancelCharge();
        lastDashTime = Time.time;
        StartCoroutine(DashCoroutine(ratio, dashDir));
    }

    void CancelCharge()
    {
        if (!isCharging) return;

        isCharging = false;
        chargeTime = 0f;
        HideDashRange();
    }

    float GetDashTravelDistance(float ratio, Vector2 dir)
    {
        float dashDistance = Mathf.Lerp(minDashDistance, maxDashDistance, ratio);
        // 전투터의 벽이나 닫힌 문 앞에서 대시를 멈춘다.
        Collider2D shape = null;
        GetComponents(dashColliders);
        foreach (var candidate in dashColliders)
            if (candidate.enabled && (shape == null || !candidate.isTrigger)) shape = candidate;
        Vector2 castCenter = shape != null ? (Vector2)shape.bounds.center : rb.position;
        Vector2 castSize = shape != null ? (Vector2)shape.bounds.size : Vector2.one * attackWidth;
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.BoxCast(castCenter, castSize, 0f, dir, filter, dashObstructions, dashDistance + .04f);
        foreach (var hit in dashObstructions)
        {
            var collider = hit.collider;
            if (collider == null || collider.attachedRigidbody == rb || collider.GetComponentInParent<MonsterBase>() != null) continue;
            dashDistance = Mathf.Min(dashDistance, Mathf.Max(0, hit.distance - .04f));
        }
        return dashDistance;
    }

    IEnumerator DashCoroutine(float ratio, Vector2 dir)
    {
        if (!HasWeapon) yield break;
        IsInvincible = true;
        TrySetTrigger("Dash");
        if (dashSfx != null) PlayClip(dashSfx); else GameAudio.Play("dash");

        float dashDistance = GetDashTravelDistance(ratio, dir);
        int damage = Mathf.RoundToInt(Mathf.Lerp(minDashDamage, maxDashDamage, ratio)) + (GetComponent<PlayerStats>()?.AttackBonus ?? 0);

        RaycastHit2D[] hits = Physics2D.BoxCastAll(
            rb.position, new Vector2(attackWidth, attackWidth), 0f,
            dir, dashDistance, enemyLayer);

        HashSet<IDamageable> hitSet = new HashSet<IDamageable>();
        bool hitAny = false;
        int confirmedHits = 0;
        float damageDealt = 0f;
        ResolvingDamageBatch = true;
        foreach (var hit in hits)
        {
            var damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && hitSet.Add(damageable))
            {
                float removed = Hit(damageable, damage);
                if (removed > 0f) confirmedHits++;
                damageDealt += removed;
                hitAny = true;
            }
        }
        ResolvingDamageBatch = false;
        DamageBatchResolved?.Invoke(confirmedHits, damageDealt);
        if (hitAny) { if (hitSfx != null) PlayClip(hitSfx); else GameAudio.Play("hit"); }

        Vector2 destination = rb.position + dir * dashDistance;
        float finishBy = Time.time + dashDistance / Mathf.Max(1f,dashSpeed) + .35f;
        while (Vector2.Distance(rb.position, destination) > 0.05f && Time.time < finishBy)
        {
            rb.MovePosition(Vector2.MoveTowards(rb.position, destination, dashSpeed * Time.fixedDeltaTime));
            yield return new WaitForFixedUpdate();
        }

        if (Vector2.Distance(rb.position, destination) <= .05f) rb.MovePosition(destination);
        rb.linearVelocity = Vector2.zero;
        IsInvincible = false;
    }

    // ── AI용 인터페이스 ───────────────────────────────────────────
    public bool DashReady => !IsSwinging && playerController?.IsActionLocked != true && Time.time - lastDashTime >= DashInterval;

    /// <summary>일반 공격 쿨타임이 돌았는가. AI 가 치고 빠지는 박자를 맞추는 데 쓴다.</summary>
    public bool AttackReady => !IsInvincible && !IsSwinging && playerController?.IsActionLocked != true &&
        Time.time - lastAttackTime >= AttackInterval;
    public float MaxDashRange => maxDashDistance;
    public float NormalAttackRange => attackRange;

    // AI가 직접 호출하는 대시 공격. desiredDistance(적까지 거리)로 충전량을 맞춘다.
    public void ForceDash(Vector2 direction, float desiredDistance)
    {
        if (!HasWeapon) return;
        if (GetComponent<PlayerStats>() is PlayerStats stats && !stats.IsAlive) return;
        if (DialogueManager.IsDialogueOpen) return;
        if (IsInvincible || !DashReady) return;

        lastDashTime = Time.time;
        float ratio = Mathf.Clamp01(Mathf.InverseLerp(minDashDistance, maxDashDistance, desiredDistance));
        StartCoroutine(DashCoroutine(ratio, direction.normalized));
    }

    // AI가 직접 호출하는 공격 메서드
    public void ForceAttack(Vector2 direction)
    {
        if (!HasWeapon) return;
        if (GetComponent<PlayerStats>() is PlayerStats stats && !stats.IsAlive) return;
        if (DialogueManager.IsDialogueOpen) return;
        if (!AttackReady) return;
        lastAttackTime = Time.time;
        Vector2 dir = direction.sqrMagnitude > .001f ? direction.normalized : playerController?.LastMoveDir ?? Vector2.right;
        BeginSwing(dir);
        float angle = Vector2.SignedAngle(Vector2.up, dir);
        Vector2 center = rb.position + dir * attackRange;
        Vector2 boxSize = new Vector2(attackWidth * 1.5f, attackWidth * 2f);

        if (swingSfx != null) PlayClip(swingSfx); else GameAudio.Play("swing");

        Collider2D[] hits = Physics2D.OverlapBoxAll(center, boxSize, angle, enemyLayer);
        var damaged = new HashSet<IDamageable>();
        bool hitAny = false;
        int confirmedHits = 0;
        float damageDealt = 0f;
        ResolvingDamageBatch = true;
        foreach (var hit in hits)
        {
            var damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable != null && damaged.Add(damageable))
            {
                float removed = Hit(damageable, AttackPower);
                if (removed > 0f) confirmedHits++;
                damageDealt += removed;
                hitAny = true;
            }
        }
        ResolvingDamageBatch = false;
        DamageBatchResolved?.Invoke(confirmedHits, damageDealt);
        if (hitAny) { if (hitSfx != null) PlayClip(hitSfx); else GameAudio.Play("hit"); }
    }

    void TrySetTrigger(string triggerName)
    {
        if (animator == null) return;
        foreach (var param in animator.parameters)
        {
            if (param.type == AnimatorControllerParameterType.Trigger && param.name == triggerName)
            {
                animator.SetTrigger(triggerName);
                return;
            }
        }
    }

    public void CancelActions()
    {
        StopAllCoroutines();
        ClearSwing();
        CancelCharge();
        IsInvincible = false;
        playerController?.ClearActionLock();
        lastAttackTime = lastDashTime = -99f;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    void OnDisable()
    {
        ClearSwing();
        CancelCharge();
    }

    void ClearSwing()
    {
        swingEntered = false;
        swingStartDeadline = 0f;
    }

    void OnDestroy()
    {
        if (rangeSprite != null) Destroy(rangeSprite);
        if (rangeDisplay != null) Destroy(rangeDisplay.gameObject);
    }
}
