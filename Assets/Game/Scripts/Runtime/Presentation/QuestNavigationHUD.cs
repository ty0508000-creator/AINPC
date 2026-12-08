using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Read-only quest guidance. Owned by the player; never changes quest/save state.</summary>
[DisallowMultipleComponent]
public sealed class QuestNavigationHUD : MonoBehaviour
{
    GameObject root;
    TMP_Text instruction, marker;
    RectTransform markerRect;
    Transform target;
    string objective;
    bool viaPortal;
    bool findingFirstSword;
    string destinationName;
    float nextRefresh;
    Player_Attack attack;

    void Start()
    {
        attack = GetComponent<Player_Attack>();
        root = new GameObject("QuestNavigation_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 101;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        instruction = Label("Current destination", new Vector2(.5f, 1), new Vector2(0, -34), new Vector2(780, 90), 22);
        marker = Label("Destination marker", new Vector2(.5f, .5f), Vector2.zero, new Vector2(270, 65), 22);
        markerRect = marker.rectTransform;
        var buttonGO = new GameObject("아이템 [I]", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGO.transform.SetParent(root.transform, false);
        var rect = buttonGO.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = new Vector2(-28, 28); rect.sizeDelta = new Vector2(160, 44);
        buttonGO.GetComponent<Image>().color = new Color(.10f, .13f, .13f, .95f);
        var caption = Label("Open inventory", Vector2.zero, Vector2.zero, Vector2.zero, 21);
        caption.transform.SetParent(buttonGO.transform, false);
        caption.rectTransform.anchorMin = Vector2.zero; caption.rectTransform.anchorMax = Vector2.one;
        caption.rectTransform.offsetMin = caption.rectTransform.offsetMax = Vector2.zero;
        caption.text = "아이템 [I]";
        buttonGO.GetComponent<Button>().onClick.AddListener(() =>
        {
            var window = FindFirstObjectByType<InventoryWindow>();
            if (window == null) { GameFlow.Instance.ShowNotice("이 씬에 아이템창이 연결되지 않았습니다."); return; }
            if (InventoryWindow.IsOpen) window.Close(); else window.Open();
        });
    }

    TMP_Text Label(string name, Vector2 anchor, Vector2 offset, Vector2 size, float fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(root.transform, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        text.fontSize = fontSize; text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, .86f, .52f); text.raycastTarget = false;
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = anchor;
        text.rectTransform.anchoredPosition = offset; text.rectTransform.sizeDelta = size;
        return text;
    }

    void Update()
    {
        if (root == null) return;
        bool hidden = DialogueManager.IsDialogueOpen || StoryConversationUI.IsOpen || InnerVoiceManager.IsOpen ||
            StoryChoiceManager.Instance?.IsChoosing == true || InventoryWindow.IsOpen || RpgUI.IsOpen || PauseMenuUI.IsOpen;
        instruction.enabled = marker.enabled = !hidden;
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + .35f;
            target = null; objective = ""; destinationName = "";
            bool inCave = gameObject.scene.name == GameFlow.TutorialScene;
            findingFirstSword = inCave && attack != null && !attack.HasWeapon &&
                GameFlow.Instance?.HasFlag(GameFlow.TutorialClearedFlag) != true;
            if (inCave)
            {
                if (findingFirstSword)
                {
                    objective = "무기를 주워 장착하세요 · [Ctrl] 줍기 · [I] 아이템";
                    destinationName = "낡은 검";
                    foreach (var pickup in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None))
                        if (pickup.ItemId == "cave_sword") { target = pickup.transform; break; }
                }
                else
                {
                    target = OpenExit(GameFlow.FirstStageScene, transform.position);
                    objective = "다음 목적지 · 동굴 출구";
                    destinationName = "동굴 출구";
                }
            }
            else if (QuestManager.Instance is QuestManager quests && quests.IsSaveReady)
            {
                Vector2 player = transform.position;
                if (!TryNext(quests, player, true, out target, out objective))
                {
                    if (gameObject.scene.name == GameFlow.FirstStageScene && quests.IsCompleted(HubStoryIds.Ending))
                    {
                        target = OpenExit("Stage2", player);
                        if (target != null)
                        {
                            objective = "다음 목적지 · 북쪽 문을 지나 2지역으로 이동";
                            destinationName = "2지역 입구";
                        }
                    }
                    if (target == null) TryNext(quests, player, false, out target, out objective);
                }
                if (target != null && target.TryGetComponent<HubStoryActor>(out var actor))
                    destinationName = actor.displayName;
            }
            viaPortal = false;
            if (target != null)
            {
                var routed = Route(transform.position, target);
                viaPortal = routed != null && (routed.GetComponent<ZonePortal>() != null ||
                    routed.GetComponent<ScenePortal>() != null);
                target = routed;
            }
        }
        instruction.text = objective;
        if (target == null || Camera.main == null) { marker.enabled = false; return; }
        var delta = (Vector2)(target.position - transform.position);
        var viewport = Camera.main.WorldToViewportPoint(target.position);
        var rect = (RectTransform)root.transform;
        // Clamp the real target projection to the screen, leaving room for existing corner HUDs.
        var position = new Vector2((viewport.x - .5f) * rect.rect.width, (viewport.y - .5f) * rect.rect.height);
        position.x = Mathf.Clamp(position.x, -rect.rect.width * .5f + 150, rect.rect.width * .5f - 150);
        position.y = Mathf.Clamp(position.y + 55, -rect.rect.height * .5f + 150, rect.rect.height * .5f - 160);
        markerRect.anchoredPosition = position;
        string direction = Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? (delta.x > 0 ? "→" : "←") : (delta.y > 0 ? "↑" : "↓");
        string label = !string.IsNullOrWhiteSpace(destinationName)
            ? (viaPortal && target.GetComponent<ZonePortal>() != null ? destinationName + " 방향 문" : destinationName)
            : viaPortal ? "이동 입구" : "목표";
        marker.text = delta.magnitude <= 1.8f ? $"◆ {label} 지점" : $"{direction} {label} {delta.magnitude:0}칸";
        if (findingFirstSword && delta.magnitude <= 1.8f) marker.text = "◆ 낡은 검\n[Ctrl] 줍기";
    }

    static bool TryNext(QuestManager quests, Vector2 player, bool main, out Transform destination, out string description)
    {
        foreach (var quest in quests.ActiveQuests())
            if (quest.Data.isMainQuest == main && TryResolve(quest, player, out destination, out description))
                return true;

        destination = null;
        description = "";
        foreach (var actor in FindObjectsByType<HubStoryActor>(FindObjectsSortMode.None))
        {
            var offer = actor.AvailableOffer(quests, main);
            if (offer == null || !Nearest(actor.transform, player, ref destination)) continue;
            description = $"다음 의뢰 · {offer.Data.title} · {actor.displayName}에게 [E]";
        }
        return destination != null;
    }

    static Transform OpenExit(string scene, Vector2 player)
    {
        Transform destination = null;
        foreach (var portal in FindObjectsByType<ScenePortal>(FindObjectsSortMode.None))
            if (portal.DestinationScene == scene && portal.IsUnlocked)
                Nearest(portal.transform, player, ref destination);
        return destination;
    }

    public static bool TryResolve(QuestRuntime quest, Vector2 player, out Transform destination, out string description)
    {
        destination = null; description = "";
        for (int i = 0; i < quest.Data.objectives.Length; i++)
        {
            var obj = quest.Data.objectives[i];
            if (obj.hidden || quest.Progress[i] >= obj.requiredCount) continue;
            description = obj.description;
            foreach (var actor in FindObjectsByType<HubStoryActor>(FindObjectsSortMode.None))
                if ((obj.type == ObjectiveType.Talk && actor.actorId == obj.targetId) ||
                    (obj.type == ObjectiveType.Collect && actor.collectId == obj.targetId) ||
                    (obj.type == ObjectiveType.Choice && actor.rescueChoice == obj.targetId))
                    Nearest(actor.transform, player, ref destination);
            if (obj.type == ObjectiveType.Reach)
                foreach (var area in FindObjectsByType<HubAreaEntry>(FindObjectsSortMode.None))
                    if (area.areaId == obj.targetId) Nearest(area.transform, player, ref destination);
            if (obj.type == ObjectiveType.Kill)
            {
                foreach (var monster in FindObjectsByType<MonsterBase>(FindObjectsSortMode.None))
                    if (!monster.IsDead && monster.Data != null && monster.Data.MonsterName == obj.targetId)
                        Nearest(monster.transform, player, ref destination);
                if (destination == null)
                    foreach (var area in FindObjectsByType<MonsterSpawnArea>(FindObjectsSortMode.None))
                        if (area.Data != null && area.Data.MonsterName == obj.targetId) Nearest(area.transform, player, ref destination);
            }
            if (destination == null)
                foreach (var zone in FindObjectsByType<QuestTriggerZone>(FindObjectsSortMode.None))
                    if (zone.TargetId == obj.targetId) Nearest(zone.transform, player, ref destination);
            if (destination == null && (obj.targetId == "hub_boss_arena" || obj.targetId == "AshKing"))
                destination = OpenExit(HubStoryIds.BossScene, player);
            if (destination == null && obj.type == ObjectiveType.Talk && quest.Data.questId == HubStoryIds.Ending)
                destination = OpenExit(GameFlow.FirstStageScene, player);
            // Never point to a later report while the current combat/collection is unfinished.
            return true;
        }
        return false;
    }

    public static Transform Route(Vector2 player, Transform destination)
    {
        if (destination.gameObject.scene.name != GameFlow.FirstStageScene) return destination;
        int from = 0, to = 0;
        foreach (var area in FindObjectsByType<HubAreaEntry>(FindObjectsSortMode.None))
        {
            if (area.gameObject.scene != destination.gameObject.scene ||
                !area.TryGetComponent<Collider2D>(out var boundary)) continue;
            for (int hunt = 1; hunt <= 4; hunt++)
            {
                if (area.areaId != HubStoryIds.Area(hunt)) continue;
                if (boundary.OverlapPoint(player)) from = hunt;
                if (boundary.OverlapPoint(destination.position) || destination == area.transform) to = hunt;
                break;
            }
        }
        if (from == to) return destination;
        string nextSpawn = from != 0 ? HubStoryIds.ReturnSpawn(from) : HubStoryIds.HuntSpawn(to);
        foreach (var portal in FindObjectsByType<ZonePortal>(FindObjectsSortMode.None))
            if (portal.gameObject.scene == destination.gameObject.scene &&
                portal.DestinationSpawn == nextSpawn && portal.IsUnlocked)
                return portal.transform;
        return null;
    }

    static bool Nearest(Transform candidate, Vector2 player, ref Transform best)
    {
        if (best != null && Vector2.SqrMagnitude((Vector2)candidate.position - player) >=
            Vector2.SqrMagnitude((Vector2)best.position - player)) return false;
        best = candidate;
        return true;
    }

    void OnEnable() { if (root != null) root.SetActive(true); nextRefresh = 0; }
    void OnDisable() { if (root != null) root.SetActive(false); }
    void OnDestroy() { if (root != null) Destroy(root); }
}
