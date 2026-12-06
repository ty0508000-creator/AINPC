using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>산길의 소윤 구조 전투에서 슬롯당 한 번 조작권 강탈을 체험한다. 이전 슬롯의 숲 전투도 유지한다.</summary>
[RequireComponent(typeof(EmotionSystem))]
public class FirstCombatTakeover : MonoBehaviour
{
    public const string SeenFlag = "tutorial.first_combat_takeover";
    public const float Duration = 10f;
    EmotionSystem emotions;
    PlayerStats player;
    float retryAt;
    GameObject warnings;
    readonly List<MonsterBase> reinforcements = new();
    bool conversationPending;
    bool finished;
    bool returnDialoguePending;
    bool readyToSave;
    static readonly string[] EncounterLines =
    {
        "어둠: 저 기척…… 기억나나? 그날도 이렇게 시작됐지.",
        "주인공: 옛날 일이야. 지금은 내가 움직인다.",
        "어둠: 그날도 네가 판단했어. 그리고 우린 모두 잃었지.",
        "주인공: 멈춰. 내 몸에 손대지 마.",
        "어둠: 또 잃고 나서 후회할 생각은 없어.",
        "주인공은 검을 쥔 손을 붙잡았다. 하지만 손끝은 뜻대로 움직이지 않았다."
    };
    static readonly string[] ReturnLines =
    {
        "주인공: ……내가 막으려 했는데도 몸이 움직였어.",
        "어둠: 네가 늦으면, 내가 움직인다.",
        "주인공: 다음에도 순순히 빼앗길 거라 생각하지 마.",
        "전투 중 압박이 높아지면 어둠이 조작권을 가져갈 수 있습니다. 신뢰가 높으면 먼저 허락을 요청합니다.",
        "주인공: ……내 안의 목소리가 몸까지 빼앗을 줄은 몰랐군. 지금은 눈앞의 사람부터 지킨다."
    };

    void Awake()
    {
        emotions = GetComponent<EmotionSystem>();
        player = GetComponent<PlayerStats>();
    }

    void OnEnable()
    {
        if (player != null) player.OnDied += Interrupt;
    }

    void Update()
    {
        if (Time.time < retryAt || player == null || !player.IsAlive) return;
        var flow = GameFlow.Instance;
        if (flow == null || flow.IsLoading || flow.HasFlag(SeenFlag)) return;
        if (finished)
        {
            if (emotions.IsAIControlled || Time.timeScale <= 0f) return;
            if (readyToSave)
            {
                SaveCompletion(flow);
                return;
            }

            if (!returnDialoguePending && TryGetComponent<InnerVoiceManager>(out var returnVoice))
                returnDialoguePending = returnVoice.TryOpenIntroductoryDialogue(ReturnLines, _ => AfterReturn());
            return;
        }

        if (conversationPending || !CanEncounter()) return;
        var inner = GetComponent<InnerVoiceManager>();
        if (inner == null) return;
        conversationPending = true;
        if (!inner.TryOpenIntroductoryDialogue(EncounterLines, AfterConversation)) conversationPending = false;
    }

    void AfterConversation(bool answered)
    {
        conversationPending = false;
        retryAt = Time.time + 8f;
        // 고정 대화를 끝까지 읽기 전에 닫았다면 강탈하지 않는다.
        if (!answered || !isActiveAndEnabled || !CanEncounter()) return;

        var flow = GameFlow.Instance;
        finished = emotions.BeginIntroductoryTakeover(Duration);
        if (finished)
        {
            retryAt = 0f;
            flow.ShowNotice("포위됐다 · 어둠이 몸을 빼앗았다", Duration);
            StartCoroutine(Ambush());
        }
    }

    void AfterReturn()
    {
        returnDialoguePending = false;
        if (!finished || !player.IsAlive) return;
        readyToSave = true;
        SaveCompletion(GameFlow.Instance);
    }

    void SaveCompletion(GameFlow flow)
    {
        if (flow == null || flow.IsLoading) return;
        var flags = flow.FlagList();
        flags.Add(SeenFlag);
        if (!SaveSystem.SaveProgress(player, SceneManager.GetActiveScene().name, player.transform.position, flags))
        {
            retryAt = Time.time + 8f;
            return;
        }
        flow.RestoreFlags(flags);
        QuestManager.Instance?.ReportReach(SeenFlag);
        reinforcements.Clear();
    }

    IEnumerator Ambush()
    {
        var zone = EncounterZone();
        if (zone == null) yield break;
        var area = zone.GetComponentInChildren<MonsterSpawnArea>();
        if (area == null || !area.isActiveAndEnabled) yield break;
        warnings = new GameObject("Rescue ambush warnings");
        var ground = GetComponent<SpriteRenderer>();
        // 각 파동은 서로 마주 보는 두 방향에서 등장한다.
        var spots = new Vector2[2];
        for (int wave = 0; wave < 4 && emotions.IsIntroductoryTakeover && player.IsAlive; wave++)
        {
            int count = 0;
            for (int side = 0; side < 2; side++)
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    float angle = (wave * 47f + side * 180f + attempt * 16f) * Mathf.Deg2Rad;
                    Vector2 pos = (Vector2)transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 4.5f;
                    if (Vector2.Distance(zone.transform.position, pos) > 38f || !ClearSpot(pos)) continue;
                    spots[count++] = pos;
                    var mark = new GameObject("포위 · 출현 예고");
                    mark.transform.SetParent(warnings.transform);
                    mark.transform.position = pos;
                    MartialSkillVfx.Attach(mark, "Ambush", ground, 2.4f, .8f);
                    Destroy(mark, .8f);
                    break;
                }
            }
            yield return new WaitForSeconds(.65f);
            if (!emotions.IsIntroductoryTakeover || !player.IsAlive) break;
            for (int i = 0; i < count; i++)
            {
                if (area == null || !ClearSpot(spots[i])) continue;
                var reinforcement = area.SpawnReinforcement(spots[i]);
                if (reinforcement != null) reinforcements.Add(reinforcement);
            }
            yield return new WaitForSeconds(1.6f);
        }
        if (warnings != null) Destroy(warnings);
    }

    static bool ClearSpot(Vector2 position)
    {
        foreach (var hit in Physics2D.OverlapCircleAll(position, .65f))
            if (!hit.isTrigger || hit.GetComponentInParent<ZonePortal>() != null) return false;
        return true;
    }

    bool CanEncounter()
    {
        if (emotions == null || player == null || !player.IsAlive || Time.timeScale <= 0f ||
            SceneManager.GetActiveScene().name != GameFlow.FirstStageScene ||
            !emotions.InCombat || emotions.IsAIControlled ||
            DialogueManager.IsDialogueOpen || InnerVoiceManager.IsOpen || PauseMenuUI.IsOpen ||
            RpgUI.IsOpen || InventoryWindow.IsOpen) return false;
        var flow = GameFlow.Instance;
        var quests = QuestManager.Instance;
        if (flow.IsLoading || flow.HasFlag(SeenFlag) || quests == null || !quests.IsSaveReady) return false;
        bool opening = quests.GetState(HubStoryIds.OpeningRescue) == QuestState.Active;
        bool legacyForest = quests.IsCompleted(HubStoryIds.OpeningEscort) &&
            !OpeningStoryRules.SoyunSaved && quests.GetState(HubStoryIds.Hunt(1)) == QuestState.Active;
        if (!opening && !legacyForest) return false;
        var zone = EncounterZone();
        if (zone == null || Vector2.Distance(transform.position, zone.transform.position) > 40f) return false;
        foreach (var enemy in FindObjectsByType<MonsterBase>(FindObjectsSortMode.None))
            if (!enemy.IsDead && Vector2.Distance(transform.position, enemy.transform.position) <= 8f)
                return true;
        return false;
    }

    static GameObject EncounterZone() => GameObject.Find(QuestManager.Instance != null &&
        QuestManager.Instance.GetState(HubStoryIds.OpeningRescue) == QuestState.Active
        ? HubStoryIds.MountainZone : HubStoryIds.Zone(1));

    void Interrupt()
    {
        StopAllCoroutines();
        if (warnings != null) Destroy(warnings);
        if ((conversationPending || returnDialoguePending) && TryGetComponent<InnerVoiceManager>(out var inner))
            inner.CloseForDeath();
        conversationPending = returnDialoguePending = finished = readyToSave = false;
        foreach (var reinforcement in reinforcements)
        {
            if (reinforcement == null) continue;
            reinforcement.gameObject.SetActive(false);
            Destroy(reinforcement.gameObject);
        }
        reinforcements.Clear();
        if (emotions != null) emotions.EndIntroductoryTakeover();
    }

    void OnDisable()
    {
        if (player != null) player.OnDied -= Interrupt;
        Interrupt();
    }
}
