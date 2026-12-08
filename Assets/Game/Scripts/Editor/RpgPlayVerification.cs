using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RpgPlayVerification
{
    const string Pending = "RpgPlayVerification.Pending";
    const string DirectoryKey = "RpgPlayVerification.Directory";
    static PlayerStats stats;
    static RpgSkillController skills;
    static Player_Attack attack;
    static double due;
    static int count;
    static bool running;

    static RpgPlayVerification()
    {
        EditorApplication.playModeStateChanged += StateChanged;
        if (SessionState.GetBool(Pending, false)) SaveSystem.VerificationDirectory = SessionState.GetString(DirectoryKey, "");
    }

    public static void Run()
    {
        count = 0;
        string directory = Path.GetFullPath("VerificationResults/RpgPlayVerification/" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        SessionState.SetString(DirectoryKey, directory); SessionState.SetBool(Pending, true);
        SaveSystem.VerificationDirectory = directory;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Pending, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            // 장비 없는 전투·회복 공식만 본다. 시작 장비는 EquipmentVerification 이 검사한다.
            ItemDatabase.Instance = ScriptableObject.CreateInstance<ItemDatabase>();
            ItemDatabase.Instance.hideFlags = HideFlags.HideAndDontSave;   // NewScene 의 미사용 에셋 정리에 지워지지 않게
            var player = new GameObject("Combat verification player");
            player.AddComponent<SpriteRenderer>();
            var animation = player.AddComponent<Animator>();
            animation.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Characters/Samurai/ElderSamurai.controller");
            var rb = player.AddComponent<Rigidbody2D>(); rb.gravityScale = 0;
            player.AddComponent<Player_Controller>();
            player.AddComponent<EmotionSystem>();
            player.AddComponent<ControlManager>();
            player.AddComponent<AIController>();
            attack = player.AddComponent<Player_Attack>();
            Set(attack, "enemyLayer", (LayerMask)(1 << 8));
            stats = player.AddComponent<PlayerStats>(); skills = player.GetComponent<RpgSkillController>();
            // Combat-formula fixture: an equipped zero-stat training weapon, not an unarmed tutorial player.
            var trainingWeapon = ScriptableObject.CreateInstance<ItemDefinition>();
            trainingWeapon.itemId = "verification_training_sword"; trainingWeapon.maxStack = 1;
            trainingWeapon.category = ItemCategory.Weapon;
            trainingWeapon.hideFlags = HideFlags.HideAndDontSave;
            ItemDatabase.Instance.items.Add(trainingWeapon);
            var inventory = player.GetComponent<PlayerInventory>();
            inventory.TryAdd(trainingWeapon); inventory.Equip(inventory.Items[0].slotIndex);
            Set(player.GetComponent<RpgUI>(), "koreanFont", Resources.Load<TMPro.TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF"));
            player.GetComponent<RpgUI>().BakeSceneUI();
            due = Time.time + 0.75;
            running = true; EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending, false); SaveSystem.VerificationDirectory = null;
            // 일괄 실행에서만 종료한다. 열린 에디터에서 돌리면 결과만 남기고 에디터는 그대로 둔다
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt("RpgPlayVerification.Exit", 1));
        }
    }

    static void CheckMotion(string state)
    {
        var animator = stats.GetComponent<Animator>();
        animator.Update(0.02f);
        animator.Update(0.02f);
        Check(animator.GetCurrentAnimatorStateInfo(0).IsName(state), state + " animation plays on successful cast");
        string effectName = state == "MoonSlash" ? "MoonSlash" : state == "GuardCast" ? "GuardAura" : "RecoveryAura";
        var effect = stats.transform.Find("Skill effect " + effectName);
        Check(effect != null && effect.GetComponent<SpriteRenderer>() != null &&
            effect.GetComponent<SpriteRenderer>().sprite != null, state + " imported sprite effect is owned by player");
    }

    static void Tick()
    {
        if (!running || Time.time < due) return;
        running = false; EditorApplication.update -= Tick;
        try
        {
            var isWithinSpawnRange = typeof(MonsterSpawnArea).GetMethod("IsWithinCameraSpawnRange", BindingFlags.Static | BindingFlags.NonPublic);
            Check((bool)isWithinSpawnRange.Invoke(null, new object[] { Vector3.zero, new Vector3(17f, 9f, 0f), 5f, 16f / 9f, 2f }),
                "spawn range includes two camera viewports");
            Check(!(bool)isWithinSpawnRange.Invoke(null, new object[] { Vector3.zero, new Vector3(18f, 0f, 0f), 5f, 16f / 9f, 2f }),
                "spawn range delays distant points");
            var lifecycleMood = stats.GetComponent<EmotionSystem>();
            var lifecycleControl = stats.GetComponent<ControlManager>();
            var lifecycleAI = stats.GetComponent<AIController>();
            lifecycleAI.enabled = false;
            typeof(ControlManager).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(lifecycleControl, null);
            typeof(EmotionSystem).GetProperty("IsAIControlled").GetSetMethod(true).Invoke(lifecycleMood, new object[] { true });
            typeof(ControlManager).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(lifecycleControl, null);
            Check(!lifecycleControl.IsPlayerControlled, "late control subscription synchronizes current mood state");
            lifecycleAI.enabled = true;
            var routine = typeof(AIController).GetField("behaviorCoroutine", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(routine.GetValue(lifecycleAI) != null, "reenabled AI synchronizes current control state");
            lifecycleAI.enabled = false;
            Check(routine.GetValue(lifecycleAI) == null, "disabled AI stops behavior coroutine");
            lifecycleMood.ReleaseControlForRecovery();
            lifecycleAI.enabled = true;
            Check(stats.LearnSkill(0) && stats.LearnSkill(3) && stats.LearnSkill(6), "learn active skills");
            var weaponInventory = stats.GetComponent<PlayerInventory>();
            Check(weaponInventory.Unequip(ItemCategory.Weapon) && !attack.HasWeapon, "unequipping weapon locks attacks");
            float unarmedMana = stats.Mana;
            Check(!skills.TryCast(0) && !skills.TryCast(RpgSkillCatalog.Ultimate) &&
                stats.Mana == unarmedMana && skills.Remaining(0) == 0 && skills.UltimateRemaining == 0,
                "unarmed offensive skills consume no mana or cooldown and create no ultimate");
            float unarmedAttackTime = (float)typeof(Player_Attack).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(attack);
            attack.ForceAttack(Vector2.right); attack.ForceDash(Vector2.right, 2);
            Check(!attack.IsInvincible && (float)typeof(Player_Attack).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(attack) == unarmedAttackTime,
                "unarmed AI attack and dash APIs are blocked");
            Check(weaponInventory.Equip(weaponInventory.Items[0].slotIndex) && attack.HasWeapon, "re-equipping unlocks attacks");
            var mover = stats.GetComponent<Player_Controller>();
            var body = stats.GetComponent<Rigidbody2D>();
            var sprite = stats.GetComponent<SpriteRenderer>();
            body.linearVelocity = Vector2.right * 4f;
            attack.ForceAttack(Vector2.left);
            Check(mover.IsActionLocked && sprite.flipX && body.linearVelocity == Vector2.zero,
                "basic attack faces its target and stops existing movement");
            Set(mover, "moveInput", Vector2.right);
            mover.SendMessage("FixedUpdate");
            Check(body.linearVelocity == Vector2.zero && sprite.flipX, "opposite movement cannot override the attack pose");
            var animator = stats.GetComponent<Animator>();
            animator.Update(.02f);
            attack.SendMessage("LateUpdate");
            animator.Update(.24f);
            mover.SendMessage("FixedUpdate");
            Check(animator.GetCurrentAnimatorStateInfo(0).IsName("Attack") && mover.IsActionLocked &&
                body.linearVelocity == Vector2.zero && !skills.TryCast(0),
                "basic attack still locks movement and skills past the old 0.18s limit");
            Check(GameObject.Find("Dash range preview") == null, "AI basic attack displays no range box");
            animator.Update(.4f);
            animator.Update(.02f);
            attack.SendMessage("LateUpdate");
            mover.SendMessage("FixedUpdate");
            Check(!mover.IsActionLocked && body.linearVelocity.x > 0f, "movement resumes when the attack animation exits");

            attack.SendMessage("NormalAttack");
            Check(GameObject.Find("Dash range preview") == null, "manual basic attack displays no range box");
            attack.CancelActions();
            animator.ResetTrigger("Attack");

            Set(attack, "isCharging", true);
            Set(attack, "chargeTime", .75f);
            Set(attack, "dashDir", Vector2.left);
            attack.SendMessage("ShowDashRange");
            var range = GameObject.Find("Dash range preview")?.GetComponent<SpriteRenderer>();
            Check(range != null && range.enabled && range.color == new Color(1f, 1f, 1f, .22f) &&
                Vector2.Distance(range.transform.position, body.position + Vector2.left * 2f) < .001f &&
                range.transform.localScale == new Vector3(1f, 4f, 1f) &&
                Vector2.Distance(range.transform.up, Vector2.left) < .001f,
                "half-charged dash previews a translucent white box four units in the aimed direction");
            var wall = new GameObject("Dash preview verification wall");
            wall.transform.position = body.position + Vector2.left * 3f;
            wall.AddComponent<BoxCollider2D>();
            Physics2D.SyncTransforms();
            attack.SendMessage("ShowDashRange");
            Check(Mathf.Abs(range.transform.localScale.y - 1.96f) < .01f,
                "dash preview stops at the same wall clearance as the dash");
            wall.SetActive(false);
            UnityEngine.Object.Destroy(wall);
            attack.SendMessage("ReleaseDashCharge");
            Check(!range.enabled && attack.IsInvincible, "right-button release hides the box before dashing");
            attack.CancelActions();
            animator.ResetTrigger("Dash");
            stats.TakeDamage(40);
            float protectedHp=stats.HP;
            stats.TakeDamage(40,Vector2.left,"검증 연속타");
            Check(stats.HP==protectedHp && stats.InvulnerabilityRemaining>0,
                "hit invulnerability blocks overlapping damage");
            float hp = stats.HP, mana = stats.Mana;
            Check(skills.TryCast(6), "healing skill casts");
            CheckMotion("RecoverCast");
            Check(Mathf.Approximately(stats.HP, hp + 20), "healing changes real HP");
            Check(Mathf.Approximately(stats.Mana, mana - 20), "healing mana consumption");
            float remainingMana = stats.Mana;
            Check(!skills.TryCast(6) && stats.Mana == remainingMana, "cooldown rejects repeated cast without mana loss");
            Check(stats.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("RecoverCast"), "rejected cast preserves current motion");
            Check(skills.Remaining(6) > 9, "cooldown timer starts");
            Check(skills.TryCast(3), "guard casts");
            CheckMotion("GuardCast");
            Set(stats,"protectedUntil",0f);
            hp = stats.HP; stats.TakeDamage(20,Vector2.left,"검증 방어 공격");
            Check(stats.LastDamageCause=="검증 방어 공격","accepted hit records the damage source");
            Check(hp - stats.HP < 20 && hp - stats.HP > 0, "guard mitigates actual damage");
            stats.RestoreMana(100);
            var data = ScriptableObject.CreateInstance<MonsterData>();
            Set(data, "maxHP", 100f); Set(data, "attackDamage", 0); Set(data, "expReward", 0f); Set(data, "aggroRange", 0f);
            var target = new GameObject("Two-collider target"); target.layer = 8; target.transform.position = new Vector3(1, 0, 0);
            target.AddComponent<BoxCollider2D>(); target.AddComponent<CircleCollider2D>();
            var enemy = target.AddComponent<MushroomMonster>(); target.GetComponent<Rigidbody2D>().gravityScale = 0;
            enemy.Initialize(data, null); Physics2D.SyncTransforms();
            mover.FaceAction(Vector2.right, 0f);
            sprite.flipX = true;
            body.linearVelocity = Vector2.left * 4f;
            Check(skills.TryCast(0), "offensive skill casts");
            Check(mover.IsActionLocked && !sprite.flipX && body.linearVelocity == Vector2.zero,
                "MoonSlash faces the damage direction and stops movement");
            CheckMotion("MoonSlash");
            float currentHP = (float)typeof(MonsterBase).GetField("currentHP", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(enemy);
            Check(Mathf.Approximately(currentHP, 100 - Mathf.RoundToInt(attack.AttackPower * 1.8f)), "MoonSlash damage applied once across multiple colliders");
            remainingMana = stats.Mana;
            Check(!skills.TryCast(0) && stats.Mana == remainingMana, "attack cooldown prevents repeated damage");
            var ui = stats.GetComponent<RpgUI>(); ui.Open(true);
            Check(RpgUI.IsOpen && !skills.TryCast(3), "menu blocks gameplay skill input");
            typeof(RpgUI).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
            Check(!RpgUI.IsOpen, "menu releases input");
            stats.SetCheckpoint(new Vector3(9, 7, 0));
            var mood = stats.GetComponent<EmotionSystem>();
            mood.Apply(new EmotionDelta(trust: -9f), "verification");
            float preservedTrust = mood.Trust;
            var control = stats.GetComponent<ControlManager>();
            typeof(ControlManager).GetMethod("HandleAITakeover", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(control, null);
            Check(!control.IsPlayerControlled, "AI control enabled before lethal damage");
            int deaths = 0;
            stats.OnDied += () => deaths++;
            var ai = stats.GetComponent<AIController>();
            Set(ai, "enemyLayer", (LayerMask)(1 << 8));
            Set(ai, "recklessDamage", 100000);
            var reckless = (System.Collections.IEnumerator)typeof(AIController).GetMethod("RecklessLoop", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ai, null);
            reckless.MoveNext(); // first iteration waits; step the real damage path without waiting a second
            reckless.MoveNext();
            Set(stats,"protectedUntil",0f);
            stats.TakeDamage(100000,Vector2.right,"검증 치명타");
            Check(stats.LastDamageCause=="검증 치명타","lethal hit retains death cause");
            Check(deaths == 1 && stats.State == PlayerStats.LifeState.Dead, "lethal damage during AI control emits one death");
            Check(stats.GetComponent<Rigidbody2D>().linearVelocity == Vector2.zero, "death immediately stops movement");
            Check(!skills.TryCast(6), "dead player cannot cast healing");
            float enemyHP = (float)typeof(MonsterBase).GetField("currentHP", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(enemy);
            attack.ForceAttack(Vector2.right); attack.ForceDash(Vector2.right, 1);
            Check(!attack.IsInvincible && (float)typeof(MonsterBase).GetField("currentHP", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(enemy) == enemyHP,
                "dead AI attack and dash APIs do nothing");
            Check(SaveSystem.LoadPlayer().hp == 0, "death persisted as recoverable state");
            Check(stats.Respawn() && control.IsPlayerControlled, "retry restores manual control");
            Check(stats.transform.position == new Vector3(9, 7, 0) && stats.HP == stats.MaxHP && stats.Mana == stats.MaxMana, "retry restores checkpoint and vitals");
            Check(mood.Trust == preservedTrust, "retry preserves trust (relationship layer)");
            Check(skills.Remaining(0) == 0 && skills.Remaining(6) == 0 && skills.GuardRemaining == 0, "retry resets cooldowns and guard");
            Check(stats.GetComponent<SpriteRenderer>().color == Color.white &&
                System.Array.TrueForAll(stats.GetComponentsInChildren<LineRenderer>(), line => !line.gameObject.activeInHierarchy) &&
                System.Array.TrueForAll(stats.GetComponentsInChildren<SpriteRenderer>(true), sprite =>
                    !sprite.name.StartsWith("Skill effect ") || !sprite.gameObject.activeSelf),
                "retry clears skill effects and restores sprite tint");
            stats.TakeDamage(100000);
            Check(stats.IsAlive && stats.HP == stats.MaxHP, "respawn protection blocks immediate damage");
            string output = Path.GetFullPath("VerificationResults/RpgPlayVerification/result.txt");
            File.WriteAllText(output, $"PASS: {count} play-mode combat assertions\n");
            Debug.Log($"RPG_PLAY_VERIFY_PASS: {count}");
            SessionState.SetInt("RpgPlayVerification.Exit", 0);
        }
        catch (Exception e)
        {
            Debug.LogException(e); SessionState.SetInt("RpgPlayVerification.Exit", 1);
            File.WriteAllText(Path.GetFullPath("VerificationResults/RpgPlayVerification/result.txt"), "FAIL: " + e);
        }
        EditorApplication.ExitPlaymode();
    }

    static void Check(bool result, string name) { if (!result) throw new Exception(name); count++; Debug.Log("RPG_PLAY_CHECK: " + name); }
    static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
