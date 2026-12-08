using System;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class HubStoryActor : MonoBehaviour
{
    const string RescueDilemma = "소윤은 산길에서 구해 마을에 데려다 주었다. 지금 무너진 피난처에서 다친 주민을 발견했다. 길을 막던 적은 물리쳤지만 다시 나타날지 모른다. 이 주민도 도울지, 복수를 서둘러 떠날지 결정하기 전이다. 다친 주민을 지키며 빠져나갈 방법을 검객에게 물어라. 선택은 아직 정해지지 않았다.";
    public string actorId, displayName;
    [TextArea(2, 6)] public string greeting;
    public string[] offers = new string[0];
    public string rescueQuest, rescueChoice, collectQuest, collectId;
    [Tooltip("1지역 진행(야영지·결말)에 따라 바뀌는 촌장·하연의 대기 대사를 쓴다. 2~4지역 NPC 는 끈다.")]
    public bool hubIdleLines = true;
    [Tooltip("이 선택을 하지 않았으면 나타나지 않는다. 예: 소윤은 구했을 때만 따라온다.")]
    public string hideUnlessChoice;
    PlayerStats player;
    QuestOfferMarker questMarker;
    System.Collections.IEnumerator Start()
    {
        player = FindFirstObjectByType<PlayerStats>(); YSortRenderer.Attach(gameObject);
        yield return null;
        while (QuestManager.Instance != null && !QuestManager.Instance.IsSaveReady) yield return null;
        // 2~4지역에는 StoryChoiceManager 가 없어 저장 파일에서 선택을 읽는다
        if (!string.IsNullOrEmpty(hideUnlessChoice) && !StoryChoiceManager.Remembers(hideUnlessChoice)) gameObject.SetActive(false);
    }
    void Update()
    {
        if (!string.IsNullOrEmpty(collectId) && Collected()) { gameObject.SetActive(false); return; }
        UpdateQuestMarker();
        // 잡담 입력창에 'e' 를 쳐도 다시 열리지 않게. 내면 세계가 열려 있을 때도 바깥 NPC 는 반응하지 않는다.
        if (DialogueManager.IsChatOpen || InnerVoiceManager.IsOpen) return;
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame && player != null &&
            Vector2.Distance(player.transform.position, transform.position) <= 1.8f) Interact();
    }

    void UpdateQuestMarker()
    {
        var quests = QuestManager.Instance;
        bool visible = quests != null && quests.IsSaveReady &&
            (string.IsNullOrEmpty(hideUnlessChoice) || StoryChoiceManager.Remembers(hideUnlessChoice)) &&
            (AvailableOffer(quests, true) != null || AvailableOffer(quests, false) != null ||
                CanReceiveReport(quests));
        if (visible && questMarker == null)
        {
            var body = GetComponentInChildren<SpriteRenderer>();
            if (body != null && body.sprite != null) questMarker = QuestOfferMarker.Create(transform, body);
        }
        if (questMarker != null) questMarker.gameObject.SetActive(visible);
    }

    bool OpeningBlocksOffers(QuestManager quests) =>
        quests.Get(HubStoryIds.OpeningRescue) != null && !quests.IsCompleted(HubStoryIds.OpeningEscort) &&
        (actorId == HubStoryIds.Elder || actorId == HubStoryIds.Soyun ||
            (actorId == HubStoryIds.Hayeon && !quests.IsCompleted(HubStoryIds.OpeningRescue)));

    public QuestRuntime AvailableOffer(QuestManager quests, bool main)
    {
        if (!isActiveAndEnabled || !string.IsNullOrEmpty(collectId) || OpeningBlocksOffers(quests) ||
            (!string.IsNullOrEmpty(hideUnlessChoice) && !StoryChoiceManager.Remembers(hideUnlessChoice))) return null;
        foreach (string id in offers)
        {
            var quest = quests.Get(id);
            if (quest != null && quest.State == QuestState.Available && quest.Data.isMainQuest == main) return quest;
        }
        return null;
    }

    bool CanReceiveReport(QuestManager quests)
    {
        if (!string.IsNullOrEmpty(collectId)) return false;
        if (OpeningBlocksOffers(quests) && actorId != HubStoryIds.Soyun) return false;
        foreach (var quest in quests.ActiveQuests())
            if (ReportStatus(quest, out bool ready) && ready) return true;
        return false;
    }

    bool ReportStatus(QuestRuntime quest, out bool ready)
    {
        bool recipient = false;
        ready = true;
        for (int i = 0; i < quest.Data.objectives.Length; i++)
        {
            var objective = quest.Data.objectives[i];
            if (quest.Progress[i] >= objective.requiredCount) continue;
            if (objective.type == ObjectiveType.Talk) recipient |= objective.targetId == actorId;
            else ready = false;
        }
        return recipient;
    }

    void OnDisable()
    {
        if (questMarker != null) questMarker.gameObject.SetActive(false);
    }
    public bool Collected()
    {
        var quest = QuestManager.Instance?.Get(collectQuest);
        if (quest == null || !QuestManager.Instance.IsSaveReady) return false;
        for (int i = 0; i < quest.Data.objectives.Length; i++)
            if (quest.Data.objectives[i].targetId == collectId && quest.Progress[i] >= quest.Data.objectives[i].requiredCount) return true;
        return false;
    }
    public bool Interact()
    {
        var qm = QuestManager.Instance; var ui = FindFirstObjectByType<StoryConversationUI>();
        var stats = player != null ? player : FindFirstObjectByType<PlayerStats>();
        if (InnerVoiceManager.IsOpen || qm == null || !qm.IsSaveReady || ui == null || stats == null || !stats.IsAlive ||
            (stats.GetComponent<ControlManager>() is ControlManager control && !control.IsPlayerControlled)) return false;
        if (qm.Get(HubStoryIds.OpeningRescue) != null && !qm.IsCompleted(HubStoryIds.OpeningEscort))
        {
            if (actorId == HubStoryIds.Soyun)
            {
                var opening = qm.Get(HubStoryIds.OpeningRescue);
                if (opening.State == QuestState.Active)
                {
                    bool safe = true;
                    for (int i = 0; i < opening.Progress.Length; i++)
                        if (opening.Data.objectives[i].type != ObjectiveType.Talk &&
                            opening.Progress[i] < opening.Data.objectives[i].requiredCount) safe = false;
                    return ui.Open(displayName, safe
                        ? "검객님, 저를 구하러 오신 거예요? ……고맙습니다. 하연 언니가 기다리고 있어요. 마을로 가는 길은 이쪽이에요."
                        : "살려 주세요! 저 요물들 때문에 마을로 돌아갈 수가 없어요!", safe ? "소윤과 함께 마을로 간다" : "기다려라", safe ? () =>
                        {
                            var choices = StoryChoiceManager.Instance;
                            if (choices == null) return;
                            if (!choices.HasChoice(HubStoryIds.Rescue) && !choices.Choose(new StoryChoiceOption {
                                choiceId = HubStoryIds.Rescue, memoryLine = "동굴 밖의 도움 요청을 듣고 산길에서 소윤을 구했다. 소윤을 마을까지 데려가기로 했다." })) return;
                            qm.ReportTalk(HubStoryIds.Soyun);
                        } : (Action)null);
                }
                return ui.Open(displayName, "이 길을 따라 내려가면 마을이에요. 입구에서 하연 언니를 찾아 주세요.", "함께 가자", null);
            }
            if (actorId == HubStoryIds.Elder)
                return ui.Open(displayName, "아이와 함께 왔소? 먼저 입구의 하연에게 데려다 주시오. 이야기는 그 뒤에 합시다.", "하연을 찾는다", null);
            if (actorId == HubStoryIds.Hayeon && !qm.IsCompleted(HubStoryIds.OpeningRescue))
                return ui.Open(displayName, "소윤이가 산길에서 돌아오지 않았어요. 도와주세요. 저쪽에서 아이 목소리를 들었어요.", "산길을 살펴본다", null);
        }
        if (!string.IsNullOrEmpty(collectId))
        {
            if (Collected()) return false;
            bool active = qm.GetState(collectQuest) == QuestState.Active;
            return ui.Open(displayName, active ? greeting : "파편이 미약하게 빛난다. 하연에게 먼저 이 흔적에 대해 물어보자.", active ? "흔적 조사" : "알겠다",
                active ? () => { qm.ReportCollect(collectId); if (Collected()) gameObject.SetActive(false); } : (Action)null);
        }
        string currentGreeting = greeting;
        if (!OpeningStoryRules.SoyunSaved && actorId == HubStoryIds.Elder)
            currentGreeting = "낯선 검객이오? 마을에 무슨 볼일이 있소? 불이라니…… 이 마을에 불이 난 적은 없소.";
        else if (!OpeningStoryRules.SoyunSaved && actorId == HubStoryIds.Hayeon)
            currentGreeting = "촌장님은 부정하지만 저는 그 불을 분명히 봤어요. 마을에서 무슨 일이 있었는지 알아야 해요.";
        foreach (string id in offers)
        {
            var quest = qm.Get(id);
            if (quest != null && quest.State == QuestState.Available)
                return ui.Open(displayName, quest.Data.startLine + "\n\n" + quest.Data.summary, "의뢰 수락", () => qm.StartQuest(id));
        }
        foreach (var quest in qm.ActiveQuests())
        {
            if (ReportStatus(quest, out bool ready))
            {
                string line = ready ? (quest.Data.questId == HubStoryIds.Testimony ? currentGreeting : CompleteLine(quest.Data)) : currentGreeting + "\n\n먼저 의뢰의 나머지 목표를 끝내고 돌아와 주세요.";
                string questId = quest.Data.questId;
                return ui.Open(displayName, line, ready ? "대화 확인 / 보고" : "알겠다",
                    ready ? () => ReportToQuestGiver(qm, stats, questId) : (Action)null);
            }
        }
        var rescue = qm.Get(rescueQuest);
        if (rescue != null && rescue.State == QuestState.Active && !string.IsNullOrEmpty(rescueChoice))
        {
            bool safe = true;
            for (int i = 0; i < rescue.Data.objectives.Length; i++)
                if (rescue.Data.objectives[i].type != ObjectiveType.Talk && rescue.Data.objectives[i].type != ObjectiveType.Choice &&
                    rescue.Progress[i] < rescue.Data.objectives[i].requiredCount) safe = false;
            var choices = StoryChoiceManager.Instance;
            bool rescued = choices != null && choices.HasChoice(rescueChoice), left = choices != null && choices.HasChoice(HubStoryIds.ResidentLeft);
            if (safe && !rescued && !left && choices != null)
            {
                if (choices.IsChoosing) return false;
                void OpenRescueChoice(bool heardInnerVoice)
                {
                    if (this == null || !isActiveAndEnabled || stats == null || !stats.IsAlive ||
                        qm == null || choices == null || qm.GetState(rescueQuest) != QuestState.Active ||
                        choices.HasChoice(rescueChoice) || choices.HasChoice(HubStoryIds.ResidentLeft)) return;

                    string body = "다리를 다쳐서 혼자 걸을 수가 없소. 마을까지 갈 수 있도록 도와주시오.";
                    if (!heardInnerVoice) body += "\n\n내면의 목소리: 저 사람을 부축하다 놈들이 돌아오면, 어떻게 지킬 셈이야?";
                    choices.Open(displayName, body, new[] {
                    new StoryChoiceOption { choiceId = rescueChoice, label = "주민을 구한다", description = "다친 주민이 마을로 돌아가도록 돕는다.",
                        moodDelta = 8, memoryLine = "플레이어는 재의 흔적 속에서 살아남은 주민을 구했다." },
                    new StoryChoiceOption { choiceId = HubStoryIds.ResidentLeft, objectiveId = rescueChoice, label = "두고 떠난다", description = "복수를 서두르며 다친 주민을 외면한다.",
                        moodDelta = -8, memoryLine = "플레이어는 소윤을 구했지만 피난처의 다친 주민은 두고 떠났다." } });
                }

                var inner = stats.GetComponent<InnerVoiceManager>();
                if (inner == null || !inner.TryOpenQuestDialogue(RescueDilemma, () => OpenRescueChoice(true)))
                    OpenRescueChoice(false);
                return true;
            }
            return ui.Open(displayName, rescued ? "덕분에 돌아갈 수 있겠소. 하연에게 내가 무사하다고 전해 주시오." : left ? "(다친 주민은 벽에 기댄 채 고개를 떨군다.)" : "길을 막고 있는 적부터 물리쳐 주시오!", "알겠다", null);
        }
        bool leftChild = LeftChild;
        string idle = currentGreeting;
        if (hubIdleLines && actorId == HubStoryIds.Elder && qm.IsCompleted(HubStoryIds.Ending)) idle = leftChild
            ? "재의 왕은 천마의 명을 따랐을 뿐이다. 피난처에 두고 온 사람을 잊지 마라. 복수만으로는 마을을 되찾을 수 없다."
            : "재의 왕은 천마의 명을 따랐을 뿐이다. 소윤을 구한 네 선택을 잊지 마라. 북쪽 문 너머에서 천마의 흔적을 쫓아라.";
        else if (hubIdleLines && actorId == HubStoryIds.Elder && qm.IsCompleted(HubStoryIds.Hunt(4))) idle = leftChild
            ? "내가 진실을 외면했구나. 너도 다친 사람을 외면했지. 남쪽 재의 왕의 문이 열렸다. 그 불을 끝내 다오."
            : "내가 진실을 외면했구나. 남쪽 재의 왕의 문이 열렸다. 정비하고 그 불을 끝내 다오.";
        else if (hubIdleLines && actorId == HubStoryIds.Hayeon && qm.IsCompleted(HubStoryIds.Hunt(3))) idle = leftChild
            ? "그분은 아직 피난처에 있어요. 소윤이를 구했던 당신이라면 다시 도와줄 줄 알았어요."
            : "피난처의 주민도 무사해서 다행이에요. 이제 그 불을 보낸 자를 찾아야 해요.";

        // 처리할 의뢰가 없으면 잡담은 LLM 으로. 대기 대사가 첫 마디가 된다. LLM 이 없으면 예전처럼 대사만 보여 준다.
        var chat = GetComponent<NPCInteraction>();
        var dialogue = chat != null ? FindFirstObjectByType<DialogueManager>() : null;
        if (dialogue != null && dialogue.HasLLM)
        {
            dialogue.OpenDialogue(displayName, chat.personality + ChoiceContext(), chat, idle);
            return true;
        }
        return ui.Open(displayName, idle, "알겠다", null);
    }

    void ReportToQuestGiver(QuestManager quests, PlayerStats stats, string questId)
    {
        quests.ReportTalk(actorId);
        if (!quests.IsCompleted(questId)) return;

        string context = questId == HubStoryIds.Hunt(2)
            ? "흔적의 강가에서 기억 파편 셋을 찾고 하연에게 보고했다. 불탄 마을의 기억이 되살아났다. 검객이 그때의 상실을 떠올리며 지금 무엇을 지키려는지 물어라."
            : questId == HubStoryIds.Hunt(4)
                ? "불씨의 야영지를 조사해 현묵에게 보고했고 재의 왕에게 가는 길이 열렸다. 결투는 아직 시작되지 않았다. 복수를 서두를 때 마을 사람들을 어떻게 지킬 것인지 검객에게 물어라."
                : null;
        if (context != null && stats != null && stats.TryGetComponent<InnerVoiceManager>(out var inner))
            inner.TryOpenQuestDialogue(context);
    }

    static bool LeftChild => OpeningStoryRules.LeftResident || StoryChoiceManager.Remembers(HubStoryIds.RescueLeft);

    /// <summary>LLM 이 플레이어의 지난 선택을 알고 말하도록 인물 설정 뒤에 붙인다.</summary>
    static string ChoiceContext()
    {
        if (OpeningStoryRules.LeftResident) return "\n[플레이어에 대해 아는 것] 산길에서 소윤을 구했지만 피난처의 다친 주민은 두고 떠났다. 소윤을 버렸다고 말하지 않는다.";
        if (StoryChoiceManager.Remembers(HubStoryIds.RescueLeft)) return "\n[이전 기록의 선택] 피난처의 소윤을 두고 떠난 기록이 있다.";
        if (OpeningStoryRules.SoyunSaved) return "\n[플레이어에 대해 아는 것] 소윤을 구했다. 피난처의 다른 주민 구조 여부는 별도로 확인한다.";
        return "";
    }

    /// <summary>소윤을 두고 떠났으면 그 사실을 아는 사람의 보고 대사로 바꾼다.</summary>
    static string CompleteLine(QuestData quest)
    {
        if (quest.questId == HubStoryIds.OpeningEscort)
            return "소윤아! 무사했구나…… 검객님, 아이를 데려다주셔서 고마워요. 먼저 소윤이를 데리고 안으로 갈게요. 마을 안의 촌장 현묵님께 말씀해 보세요.";
        bool left = LeftChild;
        // 이 의뢰의 완료 문장은 두 선택이 같이 쓰는 사실만 담고, 소윤의 생사는 여기서 붙인다.
        if (quest.questId == HubStoryIds.Hunt(3)) return left
            ? "다친 분을 두고 왔다고요? 소윤이를 구했던 당신이라면 그분도 도와줄 줄 알았어요. 그분이 본 불은 자연의 불이 아니었어요."
            : "피난처의 주민도 무사해요. " + quest.completeLine;
        if (!left) return quest.completeLine;
        if (quest.questId == HubStoryIds.Ending) return "재의 왕이 쓰러지고 마을에 기억이 돌아왔다. 하지만 피난처에 두고 온 사람을 잊지 마라.\n\n첫 번째 장 완료\n재의 왕은 사천왕 중 하나였을 뿐, 마을을 태우라 명한 자는 천마다. 복수의 불이 너까지 태우지 않게 조심해라.";
        return quest.completeLine;
    }
}
