using UnityEngine;
using UnityEngine.InputSystem;

public class Player_Controller : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;

    public float MoveSpeed => moveSpeed;
    public Vector2 LastMoveDir { get; private set; } = Vector2.right;
    public bool IsActionLocked => Time.time < actionLockUntil || playerAttack?.IsSwinging == true;
    private float actionLockUntil;

    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private Vector2 moveInput;
    private InputAction moveAction;
    private bool ownsMoveAction;
    private Player_Attack playerAttack;
    private ControlManager controlManager;
    private PlayerStats stats;

    void OnEnable()
    {
        moveAction = InputSystem.actions?.FindAction("Player/Move");
        ownsMoveAction = moveAction != null && !moveAction.enabled;
        if (ownsMoveAction) moveAction.Enable();
    }

    void OnDisable()
    {
        if (ownsMoveAction) moveAction?.Disable();
        ownsMoveAction = false;
        moveAction = null;
        moveInput = Vector2.zero;
        ClearActionLock();
    }

    public static Vector2 AimDirection(Vector3 origin, Vector2 fallback)
    {
        var camera = Camera.main;
        if (camera == null || Mouse.current == null) return fallback;

        var cursor = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
        var gameplayPlane = new Plane(Vector3.forward, origin);
        if (!gameplayPlane.Raycast(cursor, out float distance)) return fallback;
        Vector2 direction = cursor.GetPoint(distance) - origin;
        return direction.sqrMagnitude > .001f ? direction.normalized : fallback;
    }

    public void FaceAction(Vector2 direction, float seconds)
    {
        if (direction.sqrMagnitude > .001f)
        {
            LastMoveDir = direction.normalized;
            if (spriteRenderer != null && Mathf.Abs(direction.x) > .001f)
                spriteRenderer.flipX = direction.x < 0f;
        }
        actionLockUntil = Mathf.Max(actionLockUntil, Time.time + seconds);
        moveInput = Vector2.zero;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (animator != null) animator.SetFloat("Speed", 0f);
    }

    public void ClearActionLock() => actionLockUntil = 0f;

    void Start()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        playerAttack = GetComponent<Player_Attack>();
        controlManager = GetComponent<ControlManager>();
        stats = GetComponent<PlayerStats>();
    }

    void Update()
    {
        bool isAIControlled = controlManager != null && !controlManager.IsPlayerControlled;
        bool blocked =
            IsActionLocked || CombatReaction.Frozen(this) ||
            (playerAttack != null && playerAttack.IsInvincible) ||
            DialogueManager.IsDialogueOpen || PauseMenuUI.IsOpen || RpgUI.IsOpen || InventoryWindow.IsOpen || (stats != null && stats.HP <= 0f);

        if (blocked)
        {
            moveInput = Vector2.zero;
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
        else if (isAIControlled)
        {
            moveInput = Vector2.zero;
        }
        else
        {
            moveInput = moveAction?.ReadValue<Vector2>() ?? Vector2.zero;
            if (moveInput != Vector2.zero)
                LastMoveDir = moveInput.normalized;
        }

        float speed = isAIControlled && rb != null
            ? rb.linearVelocity.magnitude
            : moveInput.magnitude;
        animator.SetFloat("Speed", speed);

        if (!isAIControlled && moveInput.x < 0)
            spriteRenderer.flipX = true;
        else if (!isAIControlled && moveInput.x > 0)
            spriteRenderer.flipX = false;
    }

    void FixedUpdate()
    {
        bool isAIControlled = controlManager != null && !controlManager.IsPlayerControlled;
        if (IsActionLocked || CombatReaction.Frozen(this) || (playerAttack != null && playerAttack.IsInvincible) ||
            DialogueManager.IsDialogueOpen || PauseMenuUI.IsOpen || RpgUI.IsOpen || InventoryWindow.IsOpen || (stats != null && stats.HP <= 0f))
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        if (isAIControlled)
            return;

        float gearSpeed = GetComponent<PlayerInventory>()?.Stats[ItemStat.MoveSpeed] ?? 0f;
        rb.linearVelocity = moveInput.normalized * moveSpeed * (1f + gearSpeed);
    }
}
