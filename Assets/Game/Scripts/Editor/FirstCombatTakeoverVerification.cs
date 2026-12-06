using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>실제 Stage1의 고정 대화·강탈·반환·저장 표시를 별도 슬롯에서 확인한다.</summary>
[InitializeOnLoad]
public static class FirstCombatTakeoverVerification
{
    const string Key = "FirstCombatTakeoverVerification";
    const string Output = "VerificationResults/FirstCombatTakeover";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int stage, checks, page;
    static double due, deadline;
    static PlayerStats player;
    static InnerVoiceManager inner;
    static EmotionSystem emotions;
    static bool retriedAfterDeath, sawTakeover, sawWarning, sawLaterWarning;
    static readonly System.Collections.Generic.HashSet<int> reinforcements = new();
    static float began;

    static FirstCombatTakeoverVerification()
    {
        EditorApplication.playModeStateChanged += State;
        if (SessionState.GetBool(Key, false)) SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".save", "");
    }

    public static void Run()
    {
        Directory.CreateDirectory(Output);
        string slot = Path.GetFullPath(Output + "/Save-" + Guid.NewGuid().ToString("N"));
        SessionState.SetString(Key + ".save", slot);
        SessionState.SetBool(Key, true);
        SaveSystem.VerificationDirectory = slot;
        EditorSceneManager.OpenScene("Assets/Scenes/Main/Stage1.unity");
        EditorApplication.EnterPlaymode();
    }

    static void State(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            stage = checks = page = 0;
            retriedAfterDeath = sawTakeover = sawWarning = sawLaterWarning = false;
            reinforcements.Clear();
            due = EditorApplication.timeSinceStartup + 3;
            deadline = due + 90;
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false);
            SaveSystem.VerificationDirectory = null;
            if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(Key + ".exit", 1));
        }
    }

    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
        checks++;
        Debug.Log("[FirstCombat PASS] " + message);
    }
    static void Next() => Field<Button>(inner, "sendButton").onClick.Invoke();

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup > deadline) { Finish(false, "timeout stage=" + stage); return; }
        if (EditorApplication.timeSinceStartup < due) return;
        try
        {
            if (stage == 0)
            {
                var quests = QuestManager.Instance;
                if (quests == null || !quests.IsSaveReady || GameFlow.Instance.IsLoading) return;
                player = UnityEngine.Object.FindFirstObjectByType<PlayerStats>();
                inner = player.GetComponent<InnerVoiceManager>();
                emotions = player.GetComponent<EmotionSystem>();
                var inventory = player.GetComponent<PlayerInventory>();
                if (!player.GetComponent<Player_Attack>().HasWeapon)
                {
                    inventory.TryAdd(AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/Game/Items/CaveSword.asset"));
                    inventory.Equip(inventory.Items.Last(x => x.itemId == "cave_sword").slotIndex);
                }
                Check(quests.GetState(HubStoryIds.OpeningRescue) == QuestState.Active, "opening rescue starts before village quests");
                foreach (var spawn in UnityEngine.Object.FindObjectsByType<MonsterSpawnArea>(FindObjectsSortMode.None)) spawn.enabled = false;
                foreach (var enemy in UnityEngine.Object.FindObjectsByType<MonsterBase>(FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(enemy.gameObject);
                var point = GameObject.Find(HubStoryIds.MountainZone).transform.position + new Vector3(0, -5, 0);
                player.transform.position = point;
                player.GetComponent<Rigidbody2D>().position = point;
                var target = new GameObject("Intro verification target"); target.layer = 6; target.transform.position = point + Vector3.right * 3;
                target.AddComponent<BoxCollider2D>();
                var monster = target.AddComponent<MushroomMonster>();
                target.GetComponent<Rigidbody2D>().gravityScale = 0;
                var data = ScriptableObject.CreateInstance<MonsterData>();
                foreach (var setting in new[] { "maxHP", "aggroRange", "moveSpeed" })
                    typeof(MonsterData).GetField(setting, Private).SetValue(data, setting == "maxHP" ? 10000f : 0f);
                monster.Initialize(data, null);
                typeof(PlayerStats).GetField("protectedUntil", Private).SetValue(player, Time.time + 60);
                Physics2D.SyncTransforms();
                stage = 1; return;
            }
            if (stage == 1)
            {
                if (!InnerVoiceManager.IsOpen || Field<bool>(inner, "isTransitioning")) return;
                Check(Time.timeScale == 0 && !emotions.IsAIControlled, "fixed dialogue pauses before takeover");
                Check(!Field<TMP_InputField>(inner, "inputField").gameObject.activeSelf, "free input hidden for fixed dialogue");
                inner.SendMessage("EndDialogue"); stage = 2; due = EditorApplication.timeSinceStartup + 1; return;
            }
            if (stage == 2)
            {
                Check(!emotions.IsAIControlled && !GameFlow.Instance.HasFlag(FirstCombatTakeover.SeenFlag), "closing early does not take over or mark seen");
                stage = 3; return;
            }
            if (stage == 3)
            {
                if (!InnerVoiceManager.IsOpen || Field<bool>(inner, "isTransitioning")) return;
                if (page == 0)
                    GameObject.Find(HubStoryIds.MountainZone).GetComponentInChildren<MonsterSpawnArea>().enabled = true;
                int total = Field<string[]>(inner, "introductoryLines").Length;
                if (page < total) { Next(); page++; if (page == total) stage = 4; due = EditorApplication.timeSinceStartup + .1; return; }
                stage = 4; return;
            }
            if (stage == 4)
            {
                if (!emotions.IsIntroductoryTakeover) return;
                Check(!player.GetComponent<ControlManager>().IsPlayerControlled, "finishing dialogue transfers actual control");
                Check(!GameFlow.Instance.HasFlag(FirstCombatTakeover.SeenFlag) &&
                    !SaveSystem.LoadPlayer().flags.Contains(FirstCombatTakeover.SeenFlag), "active tutorial has no completion flag");
                if (!retriedAfterDeath)
                {
                    Vector2 fightPosition = player.transform.position;
                    typeof(PlayerStats).GetField("protectedUntil", Private).SetValue(player, 0f);
                    player.TakeDamage(100000);
                    Check(!player.IsAlive && !emotions.IsIntroductoryTakeover, "death interrupts the tutorial");
                    Check(!SaveSystem.LoadPlayer().flags.Contains(FirstCombatTakeover.SeenFlag), "death save leaves tutorial eligible");
                    Check(player.Respawn(), "player can retry the first encounter");
                    player.transform.position = fightPosition;
                    player.GetComponent<Rigidbody2D>().position = fightPosition;
                    Physics2D.SyncTransforms();
                    typeof(PlayerStats).GetField("protectedUntil", Private).SetValue(player, Time.time + 60);
                    retriedAfterDeath = true;
                    page = 0;
                    stage = 3;
                    return;
                }
                Check(player.GetComponent<AIController>().enabled, "AI controller available");
                sawTakeover = true; began = Time.time; stage = 5; return;
            }
            if (stage == 5)
            {
                if (emotions.IsIntroductoryTakeover)
                {
                    bool warning = GameObject.Find("포위 · 출현 예고") != null;
                    sawWarning |= warning;
                    sawLaterWarning |= warning && Time.time - began > 4;
                    var origin = typeof(MonsterBase).GetField("spawnPoint", Private);
                    foreach (var monster in UnityEngine.Object.FindObjectsByType<RegionalMonster>(FindObjectsSortMode.None))
                        if (monster.Data?.MonsterName == HubStoryIds.MountainEnemy && origin.GetValue(monster) == null)
                            reinforcements.Add(monster.GetInstanceID());
                    return;
                }
                if (!InnerVoiceManager.IsOpen || Field<bool>(inner, "isTransitioning")) return;
                Check(sawWarning && sawLaterWarning && reinforcements.Count >= 3, "repeated warnings and live mountain reinforcements");
                Check(sawTakeover && Time.time - began >= FirstCombatTakeover.Duration - .5f && Time.time - began <= FirstCombatTakeover.Duration + 1, "short takeover returns on time");
                Check(player.GetComponent<ControlManager>().IsPlayerControlled, "player control restored");
                Check(Field<string[]>(inner, "introductoryLines").Last().Contains("눈앞의 사람"), "return dialogue reconnects to rescue objective");
                page = 0; stage = 6; return;
            }
            if (stage == 6)
            {
                int total = Field<string[]>(inner, "introductoryLines").Length;
                if (page < total) { Next(); page++; if (page == total) { stage = 7; due = EditorApplication.timeSinceStartup + 1; } else due = EditorApplication.timeSinceStartup + .1; return; }
                stage = 7; due = EditorApplication.timeSinceStartup + 1; return;
            }
            Check(GameFlow.Instance.HasFlag(FirstCombatTakeover.SeenFlag) &&
                SaveSystem.LoadPlayer().flags.Contains(FirstCombatTakeover.SeenFlag), "completion persists after control returns and dialogue closes");
            var session = File.ReadLines(ResearchLog.FilePath).Last(line => line.Contains(",ai_session,")).Split(',');
            Check(int.TryParse(session[session.Length - 2], out int hits) && hits > 0 &&
                float.TryParse(session.Last(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                    out float damage) && damage > 0f, "AI confirmed hits and actual damage appear in CSV");
            Check(!InnerVoiceManager.IsOpen && Time.timeScale == 1, "return dialogue restores time");
            Check(Field<TMP_InputField>(inner, "inputField").gameObject.activeSelf, "normal input restored");
            var intro = player.GetComponent<FirstCombatTakeover>(); intro.enabled = false; intro.enabled = true;
            Check(!InnerVoiceManager.IsOpen && !emotions.IsAIControlled, "completed intro does not repeat on reenable");
            Finish(true, "");
        }
        catch (Exception ex) { Debug.LogException(ex); Finish(false, ex.Message); }
    }

    static void Finish(bool success, string detail)
    {
        EditorApplication.update -= Tick;
        File.WriteAllText(Output + "/result.txt", (success ? "PASS " : "FAIL ") + checks + " checks " + detail);
        SessionState.SetInt(Key + ".exit", success ? 0 : 1);
        Time.timeScale = 1;
        EditorApplication.ExitPlaymode();
    }
}
