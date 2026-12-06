using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>별도 저장에서 실제 동굴 출구·산길 전투·동행·의뢰·재로드를 확인한다.</summary>
[InitializeOnLoad]
public static class OpeningStoryVerification
{
    const string Key = "OpeningStoryVerification", Output = "VerificationResults/OpeningStory";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int stage, checks;
    static double due, deadline;
    static bool sawTakeover;
    static Vector3 companionBefore;
    static string resultText;
    // 보스/사냥터 전용 검증의 선행 조건. 도입 자체는 Run의 실제 플레이로 검사한다.
    public static void CompleteOpeningForFixture(QuestManager q)
    {
        q.ReportReach(HubStoryIds.MountainArea);
        for (int i = 0; i < 3; i++) q.ReportKill(HubStoryIds.MountainEnemy);
        q.ReportReach(FirstCombatTakeover.SeenFlag);
        StoryChoiceManager.Instance.Choose(new StoryChoiceOption { choiceId = HubStoryIds.Rescue, memoryLine = "검증용 산길 구조" });
        q.ReportTalk(HubStoryIds.Soyun); q.ReportReach(HubStoryIds.VillageGate); q.ReportTalk(HubStoryIds.Hayeon);
    }
    static OpeningStoryVerification()
    {
        EditorApplication.playModeStateChanged += State;
        if (SessionState.GetBool(Key, false)) SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".slot", "");
    }
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("다른 플레이 검증이 실행 중입니다.");
        Directory.CreateDirectory(Output);
        SessionState.SetString(Key + ".restore", SceneManager.GetActiveScene().path);
        SessionState.SetString(Key + ".slot", Path.GetFullPath(Output + "/Save-" + Guid.NewGuid().ToString("N")));
        SessionState.SetBool(Key, true); SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".slot", "");
        EditorSceneManager.OpenScene("Assets/Scenes/Main/Cave.unity"); EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            Application.runInBackground = true;
            stage = checks = 0; sawTakeover = false; resultText = null;
            due = EditorApplication.timeSinceStartup + 2; deadline = due + 180;
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false); SaveSystem.VerificationDirectory = null;
            var restore = SessionState.GetString(Key + ".restore", "");
            if (!string.IsNullOrEmpty(restore)) EditorSceneManager.OpenScene(restore);
        }
    }
    static void Check(bool ok, string message)
    { if (!ok) throw new Exception(message); checks++; Debug.Log("[Opening PASS] " + message); }
    static void Move(PlayerStats p, Vector3 point)
    { p.transform.position = point; var b = p.GetComponent<Rigidbody2D>(); if (b != null) { b.position = point; b.linearVelocity = Vector2.zero; } Physics2D.SyncTransforms(); }
    static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, Private).GetValue(obj);
    static void Wait(double seconds = .4) => due = EditorApplication.timeSinceStartup + seconds;
    static void Tick()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup > deadline) { Finish(false, "timeout stage=" + stage); return; }
        if (EditorApplication.timeSinceStartup < due || GameFlow.Instance.IsLoading) return;
        try
        {
            var p = Object.FindFirstObjectByType<PlayerStats>();
            if (p == null) return;
            if (stage == 0)
            {
                Check(SceneManager.GetActiveScene().name == GameFlow.TutorialScene, "new opening still starts in the cave");
                var pickup = Object.FindFirstObjectByType<ItemPickup>();
                Move(p, pickup.transform.position); stage = 1; Wait(); return;
            }
            if (stage == 1)
            {
                var pickup = Object.FindFirstObjectByType<ItemPickup>();
                if (Field<PlayerInventory>(pickup, "toucher") == null) { Move(p, pickup.transform.position); Wait(.5); return; }
                Check(pickup.TryPickUp(), "actual cave sword pickup succeeds");
                Check(p.GetComponent<Player_Attack>().HasWeapon, "sword equipped before rescue combat");
                var portal = Object.FindObjectsByType<ScenePortal>(FindObjectsSortMode.None).First(x => x.DestinationScene == GameFlow.FirstStageScene);
                Move(p, portal.transform.position); stage = 2; Wait(2); return;
            }
            var q = QuestManager.Instance;
            if (q == null || !q.IsSaveReady) return;
            var d = Object.FindFirstObjectByType<OpeningStoryDirector>();
            if (d == null) return;
            if (stage == 2)
            {
                // 씬 전환 코루틴이 IsLoading을 내린 프레임의 다음 런타임 Update를 기다린다.
                if (!d.HasPlayedEntranceCry) { Wait(.1); return; }
                Check(SceneManager.GetActiveScene().name == GameFlow.FirstStageScene, "actual cave exit reaches Stage1");
                Check(Vector2.Distance(p.transform.position, SpawnPoint.Find("cave_exit").transform.position) < 2, "cave exit places player on mountain path");
                Check(Vector2.Distance(p.transform.position, SpawnPoint.Find(GameFlow.DefaultSpawn).transform.position) > 60, "cave exit is outside village centre");
                Check(d.HasPlayedEntranceCry, "help subtitle appears immediately at the cave exit");
                Check(d.GetComponent<AudioSource>() == null, "opening subtitle adds no voice or audio source");
                Check(q.GetState(HubStoryIds.OpeningRescue) == QuestState.Active && q.GetState(HubStoryIds.Arrival) == QuestState.Locked, "rescue precedes arrival and elder testimony");
                Check(!q.StartQuest(HubStoryIds.Hunt(1)), "village hunt cannot bypass opening rescue");
                Check(d.soyun.Interact(), "endangered Soyun dialogue opens"); Object.FindFirstObjectByType<StoryConversationUI>().Confirm();
                Check(!q.IsCompleted(HubStoryIds.OpeningRescue) && !OpeningStoryRules.SoyunSaved, "talking before combat does not rescue Soyun");
                typeof(PlayerStats).GetField("protectedUntil", Private).SetValue(p, Time.time + 150f);
                Move(p, d.encounter.position - Vector3.right * 4);
                stage = 3; Wait(.3); return;
            }
            if (stage == 3)
            {
                var emotions = p.GetComponent<EmotionSystem>();
                sawTakeover |= emotions.IsIntroductoryTakeover;
                var inner = p.GetComponent<InnerVoiceManager>();
                if (InnerVoiceManager.IsOpen && !Field<bool>(inner, "isTransitioning"))
                {
                    Check(!Field<TMP_InputField>(inner, "inputField").gameObject.activeSelf, "opening story works without free LLM input");
                    Field<Button>(inner, "sendButton").onClick.Invoke(); Wait(.08); return;
                }
                if (!GameFlow.Instance.HasFlag(FirstCombatTakeover.SeenFlag)) return;
                Check(sawTakeover, "real first takeover happens during mountain rescue");
                foreach (var m in Object.FindObjectsByType<MonsterBase>(FindObjectsSortMode.None))
                    if (!m.IsDead && m.Data != null && m.Data.MonsterName == HubStoryIds.MountainEnemy) m.TakeDamage(100000);
                Check(q.Get(HubStoryIds.OpeningRescue).Progress[1] >= 3, "real mountain monster deaths advance rescue");
                Check(d.soyun.Interact(), "Soyun safety confirmation opens after combat"); Object.FindFirstObjectByType<StoryConversationUI>().Confirm();
                Check(q.IsCompleted(HubStoryIds.OpeningRescue) && OpeningStoryRules.SoyunSaved, "mandatory Soyun rescue commits without abandon choice");
                Check(q.GetState(HubStoryIds.OpeningEscort) == QuestState.Active, "rescue starts escort automatically");
                stage = 4; Wait(.5); return;
            }
            if (stage == 4)
            {
                Check(!d.rescueBarrier.enabled && !d.enemies.enabled, "rescue opens road and stops mountain respawns");
                companionBefore = d.soyun.transform.position;
                Move(p, p.transform.position + Vector3.right); stage = 5; Wait(.1); return;
            }
            if (stage == 5)
            {
                Move(p, p.transform.position + Vector3.right); stage = 6; Wait(.1); return;
            }
            if (stage == 6)
            {
                Move(p, p.transform.position + Vector3.right); stage = 7; Wait(.6); return;
            }
            if (stage == 7)
            {
                Move(p, p.transform.position + Vector3.right); stage = 11; Wait(.6); return;
            }
            if (stage == 11)
            {
                Check(Vector2.Distance(companionBefore, d.soyun.transform.position) > .2f, "Soyun follows walked footsteps");
                Move(p, d.gate.position); stage = 8; Wait(.8); return;
            }
            if (stage == 8)
            {
                Check(q.Get(HubStoryIds.OpeningEscort).Progress[0] == 1, "arrival with Soyun reaches village gate");
                Check(d.hayeon.Interact(), "Hayeon handoff dialogue opens"); Object.FindFirstObjectByType<StoryConversationUI>().Confirm();
                Check(q.IsCompleted(HubStoryIds.OpeningEscort), "handoff completes escort");
                Move(p, SpawnPoint.Find(GameFlow.DefaultSpawn).transform.position); stage = 9; Wait(.6); return;
            }
            if (stage == 9)
            {
                Check(q.IsCompleted(HubStoryIds.Arrival), "entering village after handoff advances arrival");
                var elder = Object.FindObjectsByType<HubStoryActor>(FindObjectsSortMode.None).Single(a => a.actorId == HubStoryIds.Elder);
                Check(elder.Interact(), "elder testimony follows rescue and handoff"); Object.FindFirstObjectByType<StoryConversationUI>().Confirm();
                Check(q.IsCompleted(HubStoryIds.Testimony), "elder confirmation unlocks investigation");
                elder.Interact(); Object.FindFirstObjectByType<StoryConversationUI>().Confirm();
                Check(q.GetState(HubStoryIds.Hunt(1)) == QuestState.Active, "forest quest remains playable after new introduction");
                Check(!StoryChoiceManager.Remembers(HubStoryIds.ResidentRescue) && !StoryChoiceManager.Remembers(HubStoryIds.ResidentLeft), "mandatory Soyun rescue does not decide later resident choice");
                var saved = SaveSystem.LoadPlayer();
                Check(saved.storyChoices.entries.Any(e => e.choiceId == HubStoryIds.Rescue), "Soyun rescue persists in unified save");
                Check(saved.quests.entries.Any(e => e.questId == HubStoryIds.OpeningEscort && e.state == QuestState.Completed), "escort completion persists");
                SceneManager.LoadScene(GameFlow.FirstStageScene); stage = 10; Wait(2); return;
            }
            if (stage == 10)
            {
                Check(q.IsCompleted(HubStoryIds.OpeningRescue) && q.IsCompleted(HubStoryIds.OpeningEscort), "reloaded opening does not restart");
                Check(OpeningStoryRules.SoyunSaved && d.soyun.gameObject.activeSelf, "saved Soyun remains in village after reload");
                Check(!d.enemies.enabled && !d.rescueBarrier.enabled, "reloaded cleared mountain stays safe");
                Check(GameFlow.Instance.HasFlag(FirstCombatTakeover.SeenFlag), "first takeover remains once per save");
                Finish(true, "cave → mountain rescue → escort → village → elder → reload");
            }
        }
        catch (Exception e) { Debug.LogException(e); Finish(false, "stage=" + stage + " " + e.Message); }
    }
    static void Finish(bool pass, string message)
    {
        EditorApplication.update -= Tick; Time.timeScale = 1;
        resultText = (pass ? "PASS " : "FAIL ") + checks + " checks: " + message;
        File.WriteAllText(Output + "/play-result.txt", resultText); Debug.Log(resultText);
        EditorApplication.ExitPlaymode();
    }
}
