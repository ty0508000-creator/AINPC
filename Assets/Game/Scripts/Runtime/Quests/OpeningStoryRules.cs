using System;
using UnityEngine;

/// <summary>도입 구조와 후반 주민 선택을 구분한다. 과거 슬롯의 소윤 선택 ID는 유지한다.</summary>
public static class OpeningStoryRules
{
    public static bool SoyunSaved => StoryChoiceManager.Remembers(HubStoryIds.Rescue);
    public static bool LeftResident => StoryChoiceManager.Remembers(HubStoryIds.ResidentLeft);

    // 새 도입이 없던 슬롯은 진행 중인 마을 의뢰를 그대로 잇는다. 보상/감정/과거 선택을 만들지 않는다.
    public static void RestoreLegacyOpening(QuestManager manager, QuestSaveData saved)
    {
        if (saved?.entries == null || saved.entries.Exists(e => e.questId == HubStoryIds.OpeningRescue)) return;
        if (!saved.entries.Exists(e => e.questId == HubStoryIds.Arrival || e.questId == HubStoryIds.Testimony ||
            e.questId.StartsWith("hub_hunt_", StringComparison.Ordinal))) return;
        foreach (string id in new[] { HubStoryIds.OpeningRescue, HubStoryIds.OpeningEscort })
        {
            var quest = manager.Get(id);
            if (quest == null) continue;
            quest.State = QuestState.Completed;
            for (int i = 0; i < quest.Progress.Length; i++) quest.Progress[i] = quest.Data.objectives[i].requiredCount;
        }
    }
}
