using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Player_Attack : MonoBehaviour
{
    [Header("Normal Attack (LMB)")]
    [SerializeField] private int attackDamage = 6;   // 낡은 검(+4)을 끼면 장비 도입 전과 같은 10
    [SerializeField] private float attackRange = 1f;
    [SerializeField] private float attackWidth = 1f;
    [SerializeField] private float attackCooldown = 0.8f;
    [SerializeField] private float attackBoxDuration = 0.15f;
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
    public int AttackPower => attackDamage + (GetComponent<PlayerStats>()?.AttackBonus ?? 0);
    public LayerMask EnemyLayer => enemyLayer;
    float SpeedMultiplier => GetComponent<PlayerStats>()?.AttackSpeed ?? 1f;
    /// <summary>공격속도를 반영한 기본 공격 간격.</summary>
    public float AttackInterval => attackCooldown / SpeedMultiplier;
    /// <summary>공격속도를 반영한 돌진 쿨타임.</summary>
    public float DashInterval => dashCooldown / SpeedMultiplier;

    // 치명타·보스 피해·흡혈은 PlayerStats.DealDamage 가 처리한다.
    void Hit(IDamageable target, int damage)
    {
        var stats = GetComponent<PlayerStats>();
        if (stats != null) stats.DealDamage(target, damage, damage>AttackPower?1.8f:1f);
        else target.TakeDamage(damage);
    }

    private Player_Controller playerController;
    private Animator animator;
    private Rigidbody2D rb;
    private AudioSource audioSource;

    private float lastAttackTime = -99f;
    private float lastDashTime = -99f;

    private bool isCharging = false;
    private float chargeTime = 0f;
    private Vector2 dashDir = Vector2.right;

    private GameObject chargeIndicator;
    private GameObject attackIndicator;

    void Start()
    {
        playerController = GetComponent<Player_Controller>();
        animator = GetComponent<Animator>();
        rb = GetComponent<Rigidbody2D>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        CreateChargeIndicator();
        CreateAttackIndicator();
    }

    void PlayClip(AudioClip clip)
    {
        if (clip == null || audioSource == null) return;
        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        audioSource.PlayOneShot(clip);
    }

    void CreateAttackIndicator()
    {
        attackIndicator = new GameObject("AttackIndicator");

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();

        var sr = attackIndicator.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        sr.color = new Color(1f, 0f, 0f, 0.5f);
        sr.sortingOrder = YSortRenderer.WorldOverlayOrder;

        attackIndicator.SetActive(false);
    }

    void CreateChargeIndicator()
    {
        chargeIndicator = new GameObject("ChargeIndicator");

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();

        var sr = chargeIndicator.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        sr.color = new Color(1f, 1f, 1f, 0.3f);
        sr.sortingOrder = YSortRenderer.WorldOverlayOrder;

        chargeIndicator.SetActive(false);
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

        if (IsInvincible) return;

        if (Mouse.current.leftButton.wasPressedThisFrame && Time.time - lastAttackTime >= AttackInterval)
            NormalAttack();

        HandleDashCharge();

        if (isCharging)
            UpdateChargeIndicator();
    }

    void NormalAttack()
    {
        lastAttackTime = Time.time;
        TrySetTrigger("Attack");

        Vector2 mouseWorld = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Vector2 dir = mouseWorld - rb.position;
        if (dir.sqrMagnitude < 0.001f) dir = playerController.LastMoveDir;
        dir = dir.normalized;

        float angle = Vector2.SignedAngle(Vector2.up, dir);
        Vector2 center = rb.position + dir * attackRange;
        Vector2 boxSize = new Vector2(attackWidth * 1.5f, attackWidth * 2f);

        StartCoroutine(ShowAttackBox(center, boxSize, angle));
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

    IEnumerator ShowAttackBox(Vector2 center, Vector2 size, float angle)
    {
        attackIndicator.transform.position = center;
        attackIndicator.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        attackIndicator.transform.localScale = new Vector3(size.x, size.y, 1f);
        attackIndicator.SetActive(true);
        yield return new WaitForSeconds(attackBoxDuration);
        attackIndicator.SetActive(false);
    }

    Vector2 GetMouseDirection()
    {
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
        }
        else if (isCharging)
        {
            float ratio = Mathf.Clamp01(chargeTime / maxChargeTime);
            chargeIndicator.SetActive(false);
            isCharging = false;
            chargeTime = 0f;
            lastDashTime = Time.time;
            StartCoroutine(DashCoroutine(ratio, dashDir));
        }
    }

    void CancelCharge()
    {
        if (!isCharging) return;

        isCharging = false;
        chargeTime = 0f;
        if (chargeIndicator != null)
            chargeIndicator.SetActive(false);
    }

    void UpdateChargeIndicator()
    {
        float ratio = Mathf.Clamp01(chargeTime / maxChargeTime);
        float dist = Mathf.Lerp(minDashDistance, maxDashDistance, ratio);

        chargeIndicator.transform.position = rb.position + dashDir * (dist * 0.5f);
        chargeIndicator.transform.rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, dashDir));
        chargeIndicator.transform.localScale = new Vector3(attackWidth, dist, 1f);
        chargeIndicator.SetActive(true);
    }

    IEnumerator DashCoroutine(float ratio, Vector2 dir)
    {
        IsInvincible = true;
        TrySetTrigger("Dash");
        if (dashSfx != null) PlayClip(dashSfx); else GameAudio.Play("dash");

        float dashDistance = Mathf.Lerp(minDashDistance, maxDashDistance, ratio);
        // 전투터의 벽이나 닫힌 문 앞에서 대시를 멈춘다.
        Collider2D shape = null;
        foreach (var candidate in GetComponents<Collider2D>())
            if (candidate.enabled && (shape == null || !candidate.isTrigger)) shape = candidate;
        Vector2 castCenter = shape != null ? (Vector2)shape.bounds.center : rb.position;
        Vector2 castSize = shape != null ? (Vector2)shape.bounds.size : Vector2.one * attackWidth;
        var obstruction = Physics2D.BoxCastAll(castCenter, castSize, 0, dir, dashDistance + .04f);
        for (int i = 0; i < obstruction.Length; i++)
        {
            var collider = obstruction[i].collider;
            if (collider == null || collider.isTrigger || collider.attachedRigidbody == rb || collider.GetComponentInParent<MonsterBase>() != null) continue;
            dashDistance = Mathf.Min(dashDistance, Mathf.Max(0, obstruction[i].distance - .04f));
        }
        int damage = Mathf.RoundToInt(Mathf.Lerp(minDashDamage, maxDashDamage, ratio)) + (GetComponent<PlayerStats>()?.AttackBonus ?? 0);

        RaycastHit2D[] hits = Physics2D.BoxCastAll(
            rb.position, new Vector2(attackWidth, attackWidth), 0f,
            dir, dashDistance, enemyLayer);

        HashSet<IDamageable> hitSet = new HashSet<IDamageable>();
        bool hitAny = false;
        foreach (var hit in hits)
        {
            var damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && hitSet.Add(damageable))
            {
                Hit(damageable, damage);
                hitAny = true;
            }
        }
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
    public bool DashReady => Time.time - lastDashTime >= DashInterval;

    /// <summary>일반 공격 쿨타임이 돌았는가. AI 가 치고 빠지는 박자를 맞추는 데 쓴다.</summary>
    public bool AttackReady => Time.time - lastAttackTime >= AttackInterval;
    public float MaxDashRange => maxDashDistance;
    public float NormalAttackRange => attackRange;

    // AI가 직접 호출하는 대시 공격. desiredDistance(적까지 거리)로 충전량을 맞춘다.
    public void ForceDash(Vector2 direction, float desiredDistance)
    {
        if (GetComponent<PlayerStats>() is PlayerStats stats && !stats.IsAlive) return;
        if (DialogueManager.IsDialogueOpen) return;
        if (IsInvincible || Time.time - lastDashTime < DashInterval) return;

        lastDashTime = Time.time;
        float ratio = Mathf.Clamp01(Mathf.InverseLerp(minDashDistance, maxDashDistance, desiredDistance));
        StartCoroutine(DashCoroutine(ratio, direction.normalized));
    }

    // AI가 직접 호출하는 공격 메서드
    public void ForceAttack(Vector2 direction)
    {
        if (GetComponent<PlayerStats>() is PlayerStats stats && !stats.IsAlive) return;
        if (DialogueManager.IsDialogueOpen) return;
        if (Time.time - lastAttackTime < AttackInterval) return;
        lastAttackTime = Time.time;
        TrySetTrigger("Attack");

        Vector2 dir = direction.normalized;
        float angle = Vector2.SignedAngle(Vector2.up, dir);
        Vector2 center = rb.position + dir * attackRange;
        Vector2 boxSize = new Vector2(attackWidth * 1.5f, attackWidth * 2f);

        StartCoroutine(ShowAttackBox(center, boxSize, angle));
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
        CancelCharge();
        IsInvincible = false;
        lastAttackTime = lastDashTime = -99f;
        if (attackIndicator != null) attackIndicator.SetActive(false);
        if (chargeIndicator != null) chargeIndicator.SetActive(false);
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }

    void OnDestroy()
    {
        if (chargeIndicator != null)
            Destroy(chargeIndicator);
        if (attackIndicator != null)
            Destroy(attackIndicator);
    }

    void OnDrawGizmosSelected()
    {
        if (playerController == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(
            (Vector2)transform.position + playerController.LastMoveDir * attackRange,
            new Vector3(attackWidth, attackWidth, 0f));
    }
}
