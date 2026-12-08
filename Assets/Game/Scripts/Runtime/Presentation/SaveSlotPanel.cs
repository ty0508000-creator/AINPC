using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>슬롯 선택 UI의 Canvas와 정지 시간을 소유하며 닫힐 때 함께 정리한다.</summary>
public sealed class SaveSlotPanel : MonoBehaviour
{
    static SaveSlotPanel current;
    public static bool IsOpen => current != null;
    public static int LastClosedFrame { get; private set; } = -1;
    bool saving;
    string firstScene;
    PlayerStats player;
    Action saved;
    Action closed;
    float previousTimeScale;
    Transform window;
    TMP_FontAsset font;
    TMP_Text message;
    GameObject confirmation;
    Button[] slots = new Button[SaveSystem.SlotCount];
    TMP_Text[] slotTitles = new TMP_Text[SaveSystem.SlotCount];
    TMP_Text[] slotMarkers = new TMP_Text[SaveSystem.SlotCount];
    TMP_Text[] slotDetails = new TMP_Text[SaveSystem.SlotCount];
    Button[] deleteButtons = new Button[SaveSystem.SlotCount];
    Button titleBack;
    int deletingSlot;
    static readonly Color Ivory = new(.87f, .83f, .74f);

    public static void OpenLoad(string firstScene, RectTransform titleCanvas, Action closed)
    {
        if (current != null) return;
        var owner = new GameObject("Save slot selection", typeof(RectTransform));
        owner.transform.SetParent(titleCanvas, false);
        var panel = owner.AddComponent<SaveSlotPanel>();
        current = panel;
        panel.firstScene = firstScene;
        panel.closed = closed;
        panel.previousTimeScale = Time.timeScale;
        panel.BuildTitleRecords();
    }
    public static void OpenSave(PlayerStats player, Action saved) => Open(true, null, player, saved);

    static void Open(bool saving, string firstScene, PlayerStats player, Action saved)
    {
        if (current != null || (saving && player == null)) return;
        var owner = new GameObject("Save slot selection", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var panel = owner.AddComponent<SaveSlotPanel>();
        current = panel;
        panel.saving = saving; panel.firstScene = firstScene; panel.player = player; panel.saved = saved;
        panel.previousTimeScale = Time.timeScale;
        Time.timeScale = 0;
        panel.Build();
    }

    void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        var shade = Box(transform, "Shade", new Vector2(1920,1080), Vector2.zero, new Color(.02f,.025f,.04f,.88f));
        var sr = (RectTransform)shade.transform;
        sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
        window = Box(transform, "Slots", new Vector2(1000,700), Vector2.zero, new Color(.10f,.11f,.15f)).transform;
        Text(window, saving ? "어느 칸에 저장할까요?" : "기록 선택", new Vector2(0,280), new Vector2(900,60), 42);
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            bool readable = SaveSystem.TryReadSlot(slot, out var data, out bool occupied);
            string body = !readable ? "읽을 수 없는 기록" : !occupied ? "빈 기록 · 새 게임" :
                $"Lv. {data.level}   {SceneName(data)}";
            if (saving && readable && !occupied) body = "빈 기록";
            if (slot == SaveSystem.ActiveSlot && occupied) body += "   · 현재 기록";
            slots[i] = Button(window, $"기록 {slot}   {body}", new Vector2(0,160-i*135), new Vector2(880,104),
                () => Select(slot));
            slots[i].interactable = readable;
        }
        message = Text(window, "", new Vector2(0,-205), new Vector2(900,80), 25);
        Button(window, "돌아가기", new Vector2(0,-292), new Vector2(280,60), Close);
        confirmation = Box(window, "Overwrite confirmation", new Vector2(920,520), Vector2.zero, new Color(.12f,.13f,.18f)).gameObject;
        confirmation.SetActive(false);
    }

    void BuildTitleRecords()
    {
        var root = (RectTransform)transform;
        Place(root, Vector2.zero, Vector2.one);
        font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        TitleText(root, "기록 선택", .595f, .650f, 46);

        Button first = null, active = null;
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            bool readable = SaveSystem.TryReadSlot(slot, out var data, out bool occupied);
            float top = .572f - i * .115f;
            var button = TitleButton($"기록 {slot}", top - .100f, top, () => Select(slot));
            Place((RectTransform)button.transform, new Vector2(.080f, top - .100f), new Vector2(.315f, top));
            slots[i] = button;
            button.interactable = readable;
            string title = !readable ? "읽을 수 없는 기록" : occupied ? TitleSceneName(data) : "새 여정 시작";
            slotTitles[i] = TitleText(button.transform, title, .46f, 1f, 43, readable ? Ivory : new Color(.6f, .57f, .54f));
            string details = occupied && readable ? $"기록 {slot} · Lv. {data.level}" : $"기록 {slot}";
            if (occupied && readable && slot == SaveSystem.ActiveSlot) details += " · 현재 기록";
            slotDetails[i] = TitleText(button.transform, details, 0f, .48f, 28, new Color(.63f, .59f, .54f));
            var delete = TitleButton($"기록 {slot} 삭제", top - .085f, top - .015f, () => ConfirmDelete(slot));
            Place((RectTransform)delete.transform, new Vector2(.325f, top - .085f), new Vector2(.39f, top - .015f));
            TitleText(delete.transform, "삭제", 0f, 1f, 27, new Color(.85f, .47f, .40f));
            delete.interactable = SaveSystem.HasSlotData(slot);
            deleteButtons[i] = delete;
            var marker = TitleText(button.transform, "▶", .46f, 1f, 27, new Color(.79f, .31f, .25f));
            var markerRect = (RectTransform)marker.transform;
            markerRect.anchorMin = new Vector2(0f, .46f);
            markerRect.anchorMax = new Vector2(0f, 1f);
            markerRect.offsetMin = new Vector2(-39f, 0f);
            markerRect.offsetMax = Vector2.zero;
            marker.gameObject.SetActive(false);
            slotMarkers[i] = marker;
            if (!readable) continue;
            first ??= button;
            if (slot == SaveSystem.ActiveSlot) active = button;
        }

        message = TitleText(root, "", .10f, .167f, 26, new Color(.94f, .60f, .52f));
        var back = TitleButton("돌아가기", .190f, .245f, Close);
        titleBack = back;
        TitleText(back.transform, "Esc 돌아가기", 0f, 1f, 32);
        confirmation = Box(root, "Delete confirmation", Vector2.zero, Vector2.zero, new Color(.055f,.06f,.075f,.98f)).gameObject;
        Place((RectTransform)confirmation.transform, new Vector2(.055f,.22f), new Vector2(.43f,.65f));
        confirmation.SetActive(false);
        (active ?? first ?? back).Select();
        UpdateTitleFocus();
    }

    Button TitleButton(string name, float bottom, float top, UnityEngine.Events.UnityAction action)
    {
        var image = Box(transform, name, Vector2.zero, Vector2.zero, Color.clear);
        Place((RectTransform)image.transform, new Vector2(.080f, bottom), new Vector2(.39f, top));
        var button = image.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(action);
        var hover = image.gameObject.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ => { if (button.interactable) button.Select(); });
        hover.triggers.Add(entry);
        return button;
    }

    TMP_Text TitleText(Transform parent, string value, float bottom, float top, float size, Color? tint = null)
    {
        var text = Text(parent, value, Vector2.zero, Vector2.zero, size);
        bool onCanvas = parent == transform;
        Place((RectTransform)text.transform, new Vector2(onCanvas ? .080f : 0f, bottom),
            new Vector2(onCanvas ? .39f : 1f, top));
        text.color = tint ?? Ivory;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        return text;
    }

    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    void UpdateTitleFocus()
    {
        var selected = EventSystem.current?.currentSelectedGameObject;
        for (int i = 0; i < slots.Length; i++)
        {
            bool deleteFocused = deleteButtons[i] != null && deleteButtons[i].gameObject == selected;
            bool focused = slots[i].gameObject == selected || deleteFocused;
            if (slotMarkers[i].gameObject.activeSelf != focused) slotMarkers[i].gameObject.SetActive(focused);
            if (slots[i].interactable) slotTitles[i].color = focused ? new Color(1f, .95f, .83f) : Ivory;
            if (deleteButtons[i] != null) deleteButtons[i].GetComponent<Image>().color = deleteFocused ? new Color(.36f,.13f,.10f,.65f) : Color.clear;
        }
    }

    static string TitleSceneName(PlayerSaveData data)
    {
        string scene = data.hasProgress ? data.sceneName : data.checkpointScene;
        if (string.IsNullOrEmpty(scene)) return "진행 기록";
        return GameFlow.ResolveSavedScene(scene, out _).ToLowerInvariant() switch
        {
            "cave" => "튜토리얼 동굴",
            "stage1" or "mapstory1" => "첫 번째 섬",
            "stage2" => "두 번째 섬",
            "stage3" => "세 번째 섬",
            "stage4" => "네 번째 섬",
            "ashkingarena" => "재의 왕 전투터",
            "finalboss" => "최종 전투터",
            _ => "진행 기록",
        };
    }

    static string SceneName(PlayerSaveData data)
    {
        string scene = data.hasProgress ? data.sceneName : data.checkpointScene;
        if (string.IsNullOrEmpty(scene)) return "진행 기록";
        string name = System.IO.Path.GetFileNameWithoutExtension(scene);
        return name == "Cave" ? "튜토리얼 동굴" : name == "Title" ? "타이틀" : name;
    }

    void Select(int slot)
    {
        if (confirmation != null && confirmation.activeSelf) return;
        if (!SaveSystem.TryReadSlot(slot, out var data, out bool occupied))
        { message.text = "기록을 읽을 수 없습니다. 기존 파일을 보존했습니다."; return; }
        if (saving)
        {
            if (occupied) ConfirmOverwrite(slot);
            else Save(slot, false);
            return;
        }
        SaveSystem.SelectSlot(slot);
        if (occupied)
        {
            if (!GameFlow.Instance.Continue()) { message.text = "기록을 이어갈 수 없습니다."; return; }
        }
        else GameFlow.Instance.NewGame(firstScene);
        Close();
    }

    void ConfirmOverwrite(int slot)
    {
        foreach (Transform child in confirmation.transform) Destroy(child.gameObject);
        confirmation.SetActive(true);
        Text(confirmation.transform, $"기록 {slot}에 이미 저장된 내용이 있습니다.\n현재 진행으로 덮어쓸까요?", new Vector2(0,90), new Vector2(850,150), 34);
        Button(confirmation.transform, "덮어쓰기", new Vector2(-190,-90), new Vector2(300,72), () => Save(slot, true));
        Button(confirmation.transform, "취소", new Vector2(190,-90), new Vector2(300,72), () => confirmation.SetActive(false));
    }

    void ConfirmDelete(int slot)
    {
        if (saving || GameFlow.Instance.IsLoading || confirmation.activeSelf || !SaveSystem.HasSlotData(slot)) return;
        deletingSlot = slot;
        foreach (Transform child in confirmation.transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        confirmation.SetActive(true);
        foreach (var button in slots) button.interactable = false;
        foreach (var button in deleteButtons) button.interactable = false;
        titleBack.interactable = false;
        Text(confirmation.transform, $"기록 {slot}을 삭제할까요?\n\n저장된 진행과 NPC 기억이 함께 삭제됩니다.\n삭제한 기록은 되돌릴 수 없습니다.",
            new Vector2(0,55), new Vector2(640,240), 29);
        var confirm = Button(confirmation.transform, "삭제하기", new Vector2(-155,-135), new Vector2(250,65), DeleteConfirmed);
        var cancel = Button(confirmation.transform, "취소", new Vector2(155,-135), new Vector2(250,65), CancelDelete);
        var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = cancel, selectOnRight = cancel, selectOnUp = cancel, selectOnDown = cancel };
        confirm.navigation = nav;
        nav.selectOnLeft = nav.selectOnRight = nav.selectOnUp = nav.selectOnDown = confirm;
        cancel.navigation = nav;
        cancel.Select();
    }

    void DeleteConfirmed()
    {
        if (saving || deletingSlot < 1 || GameFlow.Instance.IsLoading || !confirmation.activeSelf) return;
        int slot = deletingSlot;
        bool success = SaveSystem.TryDeleteSlot(slot);
        string error = SaveSystem.LastError;
        CancelDelete();
        message.text = success ? $"기록 {slot}을 삭제했습니다." : "삭제하지 못했습니다. " + error;
    }

    void CancelDelete()
    {
        int slot = deletingSlot;
        deletingSlot = 0;
        confirmation.SetActive(false);
        for (int i = 0; i < slots.Length; i++)
        {
            bool readable = SaveSystem.TryReadSlot(i + 1, out var data, out bool occupied);
            slots[i].interactable = readable;
            slotTitles[i].text = !readable ? "읽을 수 없는 기록" : occupied ? TitleSceneName(data) : "새 여정 시작";
            slotTitles[i].color = readable ? Ivory : new Color(.6f,.57f,.54f);
            slotDetails[i].text = occupied && readable ? $"기록 {i + 1} · Lv. {data.level}" +
                (i + 1 == SaveSystem.ActiveSlot ? " · 현재 기록" : "") : $"기록 {i + 1}";
            deleteButtons[i].interactable = SaveSystem.HasSlotData(i + 1);
        }
        titleBack.interactable = true;
        if (slot >= 1 && slot <= slots.Length)
            (deleteButtons[slot - 1].interactable ? deleteButtons[slot - 1] : slots[slot - 1]).Select();
    }

    void Save(int slot, bool overwrite)
    {
        if (!SaveSystem.SaveToSlot(slot, player, overwrite))
        {
            confirmation.SetActive(false);
            message.text = "저장하지 못했습니다. " + SaveSystem.LastError;
            return;
        }
        var callback = saved;
        Close();
        callback?.Invoke();
    }

    void Update()
    {
        if (!saving) UpdateTitleFocus();
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (confirmation != null && confirmation.activeSelf)
        {
            if (saving) confirmation.SetActive(false);
            else CancelDelete();
        }
        else Close();
    }

    public void Close()
    {
        if (current != this) return;
        current = null;
        LastClosedFrame = Time.frameCount;
        Time.timeScale = previousTimeScale;
        gameObject.SetActive(false);
        closed?.Invoke();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (current != this) return;
        current = null;
        LastClosedFrame = Time.frameCount;
        Time.timeScale = previousTimeScale;
    }

    static Image Box(Transform parent, string name, Vector2 size, Vector2 position, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent,false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        rect.sizeDelta = size; rect.anchoredPosition = position;
        var image = go.GetComponent<Image>(); image.color = color;
        return image;
    }

    TMP_Text Text(Transform parent, string value, Vector2 position, Vector2 size, float fontSize)
    {
        var go = new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));
        go.transform.SetParent(parent,false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        var text = go.GetComponent<TextMeshProUGUI>();
        text.font = font; text.text = value; text.fontSize = fontSize;
        text.color = new Color(.88f,.85f,.77f); text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    Button Button(Transform parent, string label, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        var image = Box(parent,label,size,position,new Color(.19f,.21f,.27f));
        var button = image.gameObject.AddComponent<Button>();
        Text(image.transform,label,Vector2.zero,size-new Vector2(25,10),29);
        button.onClick.AddListener(action);
        return button;
    }
}
