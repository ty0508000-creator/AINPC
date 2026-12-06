using System.Collections.Generic;
using UnityEngine;

/// <summary>산길의 구조 현장과 소윤의 도보 동행을 관리한다. 씬이 NPC와 지형의 소유자다.</summary>
public sealed class OpeningStoryDirector : MonoBehaviour
{
    public HubStoryActor soyun, hayeon;
    public Transform encounter, gate, villageSoyun, villageHayeon;
    public MonsterSpawnArea enemies;
    public Collider2D rescueBarrier;
    readonly Queue<Vector3> footsteps = new();
    PlayerStats player;
    bool following, parked;
    bool cleaned;
    Vector3 lastStep;
    float nextCry;
    bool entranceCryPlayed;
    public bool HasPlayedEntranceCry => entranceCryPlayed;

    void PlayEntranceCry()
    {
        if (entranceCryPlayed || Time.timeScale <= 0f || DialogueManager.IsDialogueOpen || InnerVoiceManager.IsOpen) return;
        var cave = SpawnPoint.Find("cave_exit");
        if (cave == null || cave.id != "cave_exit" || Vector2.Distance(player.transform.position, cave.transform.position) > 5f) return;
        entranceCryPlayed = true;
        nextCry = Time.time + 18f;
        GameFlow.Instance.ShowNotice("산길 너머: ‘살려 주세요!!’", 5f);
    }

    void Update()
    {
        var quests = QuestManager.Instance;
        if (quests == null || !quests.IsSaveReady || GameFlow.Instance.IsLoading) return;
        if (player == null) player = FindFirstObjectByType<PlayerStats>();
        if (player == null || soyun == null) return;
        bool rescued = quests.IsCompleted(HubStoryIds.OpeningRescue);
        bool escorted = quests.IsCompleted(HubStoryIds.OpeningEscort);
        if (!rescued && quests.GetState(HubStoryIds.OpeningRescue) == QuestState.Active) PlayEntranceCry();
        if (rescueBarrier != null) rescueBarrier.enabled = !rescued;
        if (enemies != null) enemies.enabled = !rescued;
        if (rescued && !cleaned)
        {
            cleaned = true;
            foreach (var enemy in FindObjectsByType<MonsterBase>(FindObjectsSortMode.None))
                if (enemy.Data != null && enemy.Data.MonsterName == HubStoryIds.MountainEnemy)
                { enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
        }
        soyun.gameObject.SetActive(!rescued || OpeningStoryRules.SoyunSaved);
        if (hayeon != null) hayeon.transform.position = escorted ? villageHayeon.position : gate.position + Vector3.right * 2;
        if (!rescued)
        {
            if (Time.time >= nextCry && Vector2.Distance(player.transform.position, encounter.position) < 24f && Time.timeScale > 0)
            {
                GameFlow.Instance.ShowNotice("산길 너머에서 아이의 목소리가 들린다. ‘살려 주세요!’", 4f);
                nextCry = Time.time + 18f;
            }
            if (GameFlow.Instance.HasFlag(FirstCombatTakeover.SeenFlag)) quests.ReportReach(FirstCombatTakeover.SeenFlag);
            return;
        }
        if (!OpeningStoryRules.SoyunSaved) return; // 기존 외면 슬롯을 구조한 것으로 바꾸지 않는다.
        if (escorted)
        {
            if (!parked) { soyun.transform.position = villageSoyun.position; parked = true; }
            return;
        }
        if (!following)
        {
            following = true;
            soyun.transform.position = player.transform.position + Vector3.left;
            lastStep = player.transform.position;
        }
        if (!player.IsAlive || Time.timeScale <= 0f) return;
        var now = player.transform.position;
        // 사망 복귀/저장 위치 복구 뒤에는 동행자도 같은 안전한 위치에서 재개한다.
        if (Vector2.Distance(lastStep, now) > 12f)
        {
            footsteps.Clear(); soyun.transform.position = now + Vector3.left;
        }
        if (Vector2.Distance(lastStep, now) > .45f) { footsteps.Enqueue(now); lastStep = now; }
        while (footsteps.Count > 3)
        {
            var step = footsteps.Peek();
            soyun.transform.position = Vector3.MoveTowards(soyun.transform.position, step, 7f * Time.deltaTime);
            if (Vector2.Distance(soyun.transform.position, step) > .1f) break;
            footsteps.Dequeue();
        }
        if (Vector2.Distance(player.transform.position, gate.position) < 5f &&
            Vector2.Distance(soyun.transform.position, gate.position) < 7f)
            quests.ReportReach(HubStoryIds.VillageGate);
    }

    void OnDisable()
    {
        footsteps.Clear(); following = parked = false;
    }
}
