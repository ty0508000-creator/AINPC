using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class RpgSkillController : MonoBehaviour
{
    PlayerStats stats;
    Player_Attack attack;
    ControlManager control;
    readonly float[] readyAt = new float[RpgSkillCatalog.All.Length];
    FlyingSwordUltimate ultimate;
    SkillVfxAnchor visualAnchor;
    public float UltimateRemaining => ultimate != null ? ultimate.Remaining : 0f;
    float guardUntil;
    int recoveryFrame = -1;
    readonly List<GameObject> visualEffects = new List<GameObject>();
    static readonly Dictionary<string, Sprite[]> effectFrames = new Dictionary<string, Sprite[]>();
    [Serializable] class EffectManifest { public int[] pivot; public int[] source_size; public EffectFrame[] frames; }
    [Serializable] class EffectFrame { public EffectRect sheet; }
    [Serializable] class EffectRect { public int x; public int y; public int width; public int height; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearEffectCache()
    {
        foreach (var frames in effectFrames.Values)
            foreach (var frame in frames) if (frame != null) Destroy(frame);
        effectFrames.Clear();
    }

    static Sprite[] LoadEffectFrames(string name)
    {
        if (effectFrames.TryGetValue(name, out var cached)) return cached;
        string path = "Effects/PVFX/" + name;
        var texture = Resources.Load<Texture2D>(path);
        var json = Resources.Load<TextAsset>(path);
        if (texture == null || json == null) return Array.Empty<Sprite>();
        var manifest = JsonUtility.FromJson<EffectManifest>(json.text);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var frames = new Sprite[manifest.frames.Length];
        var pivot = new Vector2((float)manifest.pivot[0] / manifest.source_size[0],
            1f - (float)manifest.pivot[1] / manifest.source_size[1]);
        for (int i = 0; i < frames.Length; i++)
        {
            var rect = manifest.frames[i].sheet;
            frames[i] = Sprite.Create(texture, new Rect(rect.x, texture.height - rect.y - rect.height,
                rect.width, rect.height), pivot, 32f, 0, SpriteMeshType.FullRect);
            frames[i].name = name + "_" + i.ToString("D2");
        }
        effectFrames[name] = frames;
        return frames;
    }
    public event Action<string> OnFeedback;
    public float GuardRemaining => Mathf.Max(0f, guardUntil - Time.time);
    public float DamageMultiplier => GuardRemaining > 0f ? 0.65f - stats.SkillRanks[3] * 0.08f : 1f;
    /// <summary>공격속도를 반영한 재사용 대기시간.</summary>
    public float CooldownFor(int id) => RpgSkillCatalog.All[id].Cooldown / (GetComponent<PlayerStats>()?.AttackSpeed ?? 1f);
    public float Remaining(int id) => id >= 0 && id < readyAt.Length ? Mathf.Max(0f, readyAt[id] - Time.time) : 0f;
    // WASD 주변 키. E는 상호작용, R은 사망 상태에서만 재도전으로 사용한다.
    public static Key Hotkey(int id) => id == 0 ? Key.Q : id == 3 ? Key.R : id == 6 ? Key.F : id == RpgSkillCatalog.Ultimate ? Key.Z : Key.None;
    public static string HotkeyLabel(int id) => Hotkey(id) == Key.None ? "" : Hotkey(id).ToString();

    public void ResetForRecovery()
    {
        recoveryFrame = Time.frameCount;
        Array.Clear(readyAt, 0, readyAt.Length);
        guardUntil = 0f;
        CancelVisuals();
    }

    void Start()
    {
        stats = GetComponent<PlayerStats>(); attack = GetComponent<Player_Attack>(); control = GetComponent<ControlManager>();
        visualAnchor = SkillVfxAnchor.Get(transform);
    }

    void OnEnable()
    {
        stats = GetComponent<PlayerStats>();
        if (stats != null) stats.OnDied += CancelVisuals;
    }

    void Update()
    {
        if (Keyboard.current == null || stats == null || !stats.IsAlive || recoveryFrame == Time.frameCount || RpgUI.LastClosedFrame == Time.frameCount || RpgUI.IsOpen || InventoryWindow.IsOpen || DialogueManager.IsDialogueOpen || PauseMenuUI.IsOpen || Time.timeScale == 0f) return;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>() != null) return;
        foreach (int id in RpgSkillCatalog.Hotbar)
            if (Keyboard.current[Hotkey(id)].wasPressedThisFrame) TryCast(id);
        if (Keyboard.current[Hotkey(RpgSkillCatalog.Ultimate)].wasPressedThisFrame) TryCast(RpgSkillCatalog.Ultimate);
    }

    public bool TryCast(int id)
    {
        if (stats == null || id < 0 || id >= RpgSkillCatalog.All.Length || !RpgSkillCatalog.All[id].Active) return false;
        if (RpgUI.IsOpen || InventoryWindow.IsOpen || DialogueManager.IsDialogueOpen || PauseMenuUI.IsOpen || Time.timeScale == 0f || stats.HP <= 0f) return false;
        if (control != null && !control.IsPlayerControlled) return Fail("지금은 몸을 제어할 수 없습니다.");
        if ((id == 0 || id == RpgSkillCatalog.Ultimate) && attack != null && !attack.HasWeapon)
            return Fail("먼저 무기를 주워 장착하세요. [Ctrl] 줍기 · [I] 아이템");
        if (stats.SkillRanks[id] == 0) return Fail("무공창 [K]에서 먼저 습득하세요.");
        if (Remaining(id) > 0f) return Fail("아직 재사용 대기 중입니다.");
        if (id == 0 && (attack == null || attack.IsInvincible)) return Fail("지금은 검술을 사용할 수 없습니다.");
        if (id == RpgSkillCatalog.Ultimate && attack == null) return Fail("검을 사용할 수 없습니다.");
        if (id == 6 && stats.HP >= stats.MaxHP) return Fail("체력이 이미 가득 찼습니다.");
        var skill = RpgSkillCatalog.All[id];
        if (!stats.TrySpendMana(skill.ManaCost)) return Fail("내력이 부족합니다.");
        readyAt[id] = Time.time + CooldownFor(id);
        if (id == 0)
        {
            var mover = GetComponent<Player_Controller>();
            Vector2 direction = mover != null ? mover.LastMoveDir : Vector2.right;
            if (Camera.main != null && Mouse.current != null &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                direction = (Vector2)(Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue()) - transform.position);
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.right;
            direction.Normalize();
            float radius = 2f + stats.SkillRanks[2] * 0.4f;
            Vector2 center = (Vector2)transform.position + direction * radius * 0.6f;
            var struck = new HashSet<MonsterBase>();
            foreach (var hit in Physics2D.OverlapCircleAll(center, radius, attack.EnemyLayer))
            {
                var monster = hit.GetComponentInParent<MonsterBase>();
                if (monster != null && struck.Add(monster))
                    stats.DealDamage(monster, Mathf.RoundToInt(attack.AttackPower * (1.8f + (stats.SkillRanks[0] - 1) * 0.4f)),1.8f);
            }
            PlayMotion("MoonSlash", direction);
            StartCoroutine(SkillEffect("MoonSlash", center, radius * 2.5f, direction, 0.45f, false));
        }
        else if (id == 3)
        {
            guardUntil = Time.time + 6f;
            PlayMotion("GuardCast", Vector2.zero);
            StartCoroutine(SkillEffect("GuardAura", transform.position, 2.8f, Vector2.zero, 6f, true));
        }
        else if (id == 6)
        {
            stats.Heal(stats.MaxHP * (0.2f + (stats.SkillRanks[6] - 1) * 0.08f + stats.SkillRanks[8] * 0.05f));
            PlayMotion("RecoverCast", Vector2.zero);
            StartCoroutine(SkillEffect("RecoveryAura", transform.position, 2.1f, Vector2.zero, 1.28f, true));
        }
        else if (id == RpgSkillCatalog.Ultimate)
        {
            if (ultimate == null) ultimate = gameObject.AddComponent<FlyingSwordUltimate>();
            ultimate.Begin(attack.EnemyLayer, Mathf.Max(1, Mathf.RoundToInt(attack.AttackPower * 0.35f)));
            PlayMotion("GuardCast", Vector2.zero);
        }
        GameAudio.Play(id == 6 ? "heal" : id == 0 ? "swing" : id == RpgSkillCatalog.Ultimate ? "ultimate" : "guard");
        OnFeedback?.Invoke(skill.Name); return true;
    }

    bool Fail(string message) { OnFeedback?.Invoke(message); return false; }

    void PlayMotion(string trigger, Vector2 direction)
    {
        var animator = GetComponent<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (direction.x != 0 && GetComponent<SpriteRenderer>() is SpriteRenderer renderer)
            renderer.flipX = direction.x < 0;
        foreach (var parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == trigger)
            { animator.SetTrigger(trigger); return; }
    }

    void CancelVisuals()
    {
        if (ultimate != null) ultimate.Cancel();
        StopAllCoroutines();
        foreach (var effect in visualEffects) if (effect != null) { effect.SetActive(false); Destroy(effect); }
        visualEffects.Clear();
        var animator = GetComponent<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (var parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger &&
                    (parameter.name == "MoonSlash" || parameter.name == "GuardCast" || parameter.name == "RecoverCast"))
                    animator.ResetTrigger(parameter.name);
            if (animator.HasState(0, Animator.StringToHash("Base Layer.Idle"))) animator.Play("Base Layer.Idle");
            if (GetComponent<SpriteRenderer>() is SpriteRenderer renderer) renderer.color = Color.white;
        }
    }

    void OnDisable()
    {
        if (stats != null) stats.OnDied -= CancelVisuals;
        CancelVisuals();
    }

    IEnumerator SkillEffect(string name, Vector3 center, float width, Vector2 direction, float duration, bool followPlayer)
    {
        var frames = LoadEffectFrames(name);
        if (frames.Length == 0)
        {
            Debug.LogWarning("Missing imported skill effect: " + name, this);
            yield break;
        }
        var effect = new GameObject("Skill effect " + name);
        effect.transform.SetParent(transform, true);
        if (visualAnchor == null) visualAnchor = SkillVfxAnchor.Get(transform);
        Vector3 visualCenter = followPlayer ? visualAnchor.Feet : center + visualAnchor.BodyCenter - transform.position;
        effect.transform.position = visualCenter;
        float scale = width / frames[0].bounds.size.x;
        effect.transform.localScale = new Vector3(scale / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x)),
            scale / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.y)), 1f);
        if (direction.sqrMagnitude > 0f)
            effect.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        visualEffects.Add(effect);
        var renderer = effect.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        var ownerSprite = GetComponent<SpriteRenderer>();
        MartialSkillVfx.Attach(effect, name, ownerSprite, width, duration);
        try
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (effect == null) yield break;
                effect.transform.position = followPlayer ? visualAnchor.Feet : visualCenter;
                float progress = Mathf.Clamp01(elapsed / duration);
                int frame = name == "MoonSlash" ? Mathf.Min(frames.Length - 1, (int)(progress * frames.Length)) :
                    (int)(elapsed / (name == "GuardAura" ? 0.06f : 0.08f)) % frames.Length;
                renderer.sprite = frames[frame];
                float fadeIn = Mathf.Clamp01(elapsed / 0.06f);
                float fadeOut = Mathf.Clamp01((duration - elapsed) / (name == "GuardAura" ? 0.35f : 0.12f));
                Color tint = name == "GuardAura" ? new Color(1f, .88f, .58f) :
                    name == "RecoveryAura" ? new Color(.65f, 1f, .83f) : new Color(.84f, .95f, 1f);
                tint.a = (name == "GuardAura" ? .62f : .9f) * fadeIn * fadeOut;
                renderer.color = tint;
                renderer.sortingLayerID = ownerSprite != null ? ownerSprite.sortingLayerID : 0;
                renderer.sortingOrder = ownerSprite != null ? ownerSprite.sortingOrder + 1 : 40;
                elapsed += Time.deltaTime;
                yield return null;
            }
        }
        finally
        {
            visualEffects.Remove(effect);
            if (effect != null) Destroy(effect);
        }
    }
}
