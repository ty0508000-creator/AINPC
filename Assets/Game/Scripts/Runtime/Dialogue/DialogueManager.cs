using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using LLMUnity;
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

public class DialogueManager : MonoBehaviour
{
    static bool llmDialogueOpen;
    public static bool IsDialogueOpen { get => llmDialogueOpen || StoryConversationUI.IsOpen; private set => llmDialogueOpen = value; }
    /// <summary>LLM 대화창만 열려 있는가 (의뢰 대화창 제외).</summary>
    public static bool IsChatOpen => llmDialogueOpen;

    static int requestsInFlight;
    /// <summary>NPC 응답을 기다리는 중인가. 창을 닫아도 요청은 끝날 때까지 LLMAgent 를 쓴다.</summary>
    public static bool IsRequestInFlight => requestsInFlight > 0;

    [Header("UI References")]
    public GameObject dialoguePanel;
    public TMP_Text npcText;
    public TMP_InputField playerInputField;
    public Button sendButton;

    [Header("Runtime UI Style")]
    [SerializeField] private TMP_FontAsset runtimeFont;

    [Header("LLM References")]
    [SerializeField] private LLMAgent llmAgent;
    [Tooltip("응답 글자가 이 시간(초) 동안 하나도 오지 않으면 끊고 대화를 마무리 (멈춤 방지). 느려도 글자가 나오는 동안은 기다린다.")]
    [SerializeField] private float llmTimeout = 20f;
    [Tooltip("NPC 대사의 샘플링 온도. LLMAgent 를 내면 대화와 같이 쓰므로 요청마다 이 값으로 맞춘다.")]
    [SerializeField, Range(0f, 2f)] private float temperature = 0.2f;

    [Header("Fallback")]
    [Tooltip("(A-3) LLM 응답 파싱 실패 시 화면에 대신 띄울 대사. 원문은 절대 노출하지 않는다.")]
    [SerializeField] private string parseFailFallbackLine = "흠...";

    [Header("Legacy Memory (사용 안 함 — 기존 연결 보존용)")]
    [SerializeField] private MemoryManager memory;

    [Header("Mr.Smith Memory")]
    [SerializeField] private MrSmithLongTermMemory mrSmithMemory;

    [Header("어둠 제어 중 NPC 공포 반응")]
    [SerializeField] private string[] fearLines =
    {
        "히익...! 그 눈빛은 뭐야...",
        "오, 오지 마! 너... 너 뭔가 이상해.",
        "저리 가... 제발...",
    };

    private string currentNPCName;
    private string currentPersonality;
    private string baseSystemPrompt;
    private NPCInteraction currentNPC;
    private MrSmithLongTermMemory currentMrSmithMemory;
    private bool isMrSmith;
    private bool isProcessing = false;
    private bool acceptStream = false;
    private bool blocked = false;
    private Task preloadTask;
    private float lastStreamProgress;
    private float requestStartedAt, firstTokenAt = -1f;
    /// <summary>마지막 요청에서 첫 글자가 오기까지 걸린 시간(초). 프롬프트를 읽는 시간이다. 글자가 안 왔으면 NaN.</summary>
    private double FirstTokenSeconds => firstTokenAt < 0f ? double.NaN : firstTokenAt - requestStartedAt;
    private ControlManager controlManager;
    private string lastMrSmithInput = "";
    private int repeatedMrSmithInputCount = 0;


    void Start()
    {
        EnsureUI();

        if (dialoguePanel == null || npcText == null || playerInputField == null || sendButton == null)
        {
            Debug.LogError("DialogueManager: UI 요소들이 할당되지 않았습니다!");
            return;
        }

        dialoguePanel.SetActive(false);
        ApplyRuntimeFont();
        sendButton.onClick.RemoveListener(OnSendButtonClick);
        sendButton.onClick.AddListener(OnSendButtonClick);

        if (llmAgent == null)
            llmAgent = FindFirstObjectByType<LLMAgent>();

        controlManager = FindFirstObjectByType<ControlManager>();

        if (mrSmithMemory == null)
            mrSmithMemory = FindFirstObjectByType<MrSmithLongTermMemory>();
    }

    void Update()
    {
        if (IsDialogueOpen && Input.GetKeyDown(KeyCode.Escape))
            CloseDialogue();
    }

    /// <summary>LLM 대화에 쓸 LLMAgent 가 있는가 (LLMServices 가 떠 있는가).</summary>
    public bool HasLLM { get { ResolveReferences(); return LLMServices.CanChat(llmAgent); } }

    /// <param name="opener">NPC 의 첫 대사. 비우면 기본 인사.</param>
    public void OpenDialogue(string name, string personality, NPCInteraction npc = null, string opener = null)
    {
        // 내면 세계가 열려 있으면 LLMAgent 의 시스템 프롬프트를 내면이 쓰고 있다
        if (StoryConversationUI.IsOpen || InnerVoiceManager.IsOpen) return;
        var player = FindFirstObjectByType<PlayerStats>();
        if (player != null && !player.IsAlive) return;
        EnsureUI();
        ResolveReferences();

        currentNPCName = name;
        personality += VillageSocialDialogue.AiContext(npc);
        currentPersonality = personality;
        currentNPC = npc;
        isMrSmith = IsMrSmith(npc, name);
        if (isMrSmith)
        {
            lastMrSmithInput = "";
            repeatedMrSmithInputCount = 0;
        }

        currentMrSmithMemory = isMrSmith
            ? ResolveMrSmithMemory(npc)
            : null;
        IsDialogueOpen = true;
        dialoguePanel.SetActive(true);

        // 어둠이 몸을 제어 중이면 NPC는 대화 대신 공포에 질린다 (실제 대가)
        if (controlManager != null && !controlManager.IsPlayerControlled)
        {
            blocked = true;
            string fear = (fearLines != null && fearLines.Length > 0)
                ? fearLines[UnityEngine.Random.Range(0, fearLines.Length)]
                : "...";
            npcText.text = $"{name}: {fear}";

            // 이 사건은 Mr.Smith 전용 기억에만 남긴다.
            if (currentMrSmithMemory != null)
                _ = currentMrSmithMemory.RememberEvent(
                    $"[어둠 출현] 플레이어 안의 어둠이 드러났을 때, 나({name})는 두려워 떨며 대화를 거부했다.");
            return;
        }

        if (!LLMServices.CanChat(llmAgent))
        {
            blocked = true;
            npcText.text = $"{name}: 지금은 자유 대화 모델을 사용할 수 없습니다.";
            return;
        }

        blocked = false;
        baseSystemPrompt = isMrSmith
            ? BuildMrSmithPrompt(personality, "", "", "", AffinityLine())
            : BuildDefaultPrompt(name, personality) + "\n" + AffinityLine();
        llmAgent.systemPrompt = baseSystemPrompt;

        npcText.text = $"{name}: {(!string.IsNullOrWhiteSpace(opener) ? opener : isMrSmith ? "무슨 일이야." : "안녕.")}";
        playerInputField.text = "";
        playerInputField.ActivateInputField();
        // E 키로 연 경우 같은 프레임의 'e' 가 입력창에 들어가므로 한 프레임 뒤에 비운다
        StartCoroutine(ClearInputNextFrame());

        preloadTask = PreloadLLMAgent();
    }

    private System.Collections.IEnumerator ClearInputNextFrame()
    {
        yield return null;
        if (playerInputField != null && playerInputField.text.Length <= 1) playerInputField.text = "";
    }

    private async Task PreloadLLMAgent()
    {
        int maxRetries = 60;
        requestsInFlight++;
        try
        {
            for (int i = 0; i < maxRetries; i++)
            {
                try
                {
                    // 대사를 만들지 않고(numPredict 0) 시스템 프롬프트만 캐시에 올린다. Chat("") 은 버릴 응답을 통째로 생성했다.
                    await llmAgent.Warmup("");
                    return;
                }
                catch (System.Exception ex) when (ex.Message.Contains("LLM caller not initialized"))
                {
                    await Task.Delay(500);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"LLM 초기화 중 예외: {ex.Message}");
                    break;
                }
            }
        }
        finally { requestsInFlight--; }
    }

    void OnSendButtonClick()
    {
        if (!blocked && !string.IsNullOrEmpty(playerInputField.text) && !isProcessing)
        {
            string question = playerInputField.text;
            playerInputField.text = "";
            _ = AskNPC(question);
        }
    }

    private async Task AskNPC(string question)
    {
        isProcessing = true;
        requestsInFlight++;   // 기억 검색(await)부터 세어야 그 사이 내면이 프롬프트를 덮지 않는다
        npcText.text = "생각 중...";
        sendButton.interactable = false;

        try
        {
            // 예열 중에는 Warmup 이 공용 에이전트의 numPredict 를 0 으로 바꿔 두므로, 끝나기 전에 보내면 빈 응답이 온다
            if (preloadTask != null) await preloadTask;

            bool addToHistory = true;
            if (isMrSmith)
            {
                if (ShouldSmithDismiss(question))
                {
                    string dialogue = "흠...";
                    npcText.text = $"{currentNPCName}: {dialogue}";
                    currentNPC?.ChangeAffinity(-1);

                    if (currentMrSmithMemory != null)
                        _ = currentMrSmithMemory.RememberExchange(question, dialogue);

                    return;
                }

                string recent = currentMrSmithMemory != null
                    ? currentMrSmithMemory.GetRecentConversationBlock()
                    : "";
                string related = currentMrSmithMemory != null
                    ? await currentMrSmithMemory.Recall(question)
                    : "";

                llmAgent.systemPrompt = BuildMrSmithPrompt(
                    currentPersonality,
                    recent,
                    related,
                    question,
                    AffinityLine());
                addToHistory = false;
            }
            else
            {
                // LLMAgent 는 내면·다른 NPC 와 공용이라 히스토리 대신 이 NPC 의 최근 대화를 프롬프트에 넣는다
                llmAgent.systemPrompt = BuildNpcPrompt(currentNPCName, currentPersonality, AffinityLine(),
                    currentNPC != null ? currentNPC.RecentTurns : null);
                addToHistory = false;
            }

            string raw;
            int promptChars = llmAgent.systemPrompt != null ? llmAgent.systemPrompt.Length : 0;
            var llmStopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                raw = await ChatStreaming(question, addToHistory);
                llmStopwatch.Stop();
            }
            catch (System.Exception ex)
            {
                llmStopwatch.Stop();
                ResearchLog.Turn("npc_turn", currentNPCName, llmStopwatch.Elapsed.TotalSeconds, "", default, promptChars, error: ex.Message, firstTokenSeconds: FirstTokenSeconds);
                throw;
            }

            // (A-3) 파싱에 실패해도 원문을 화면에 흘리지 않는다. 화면에는 페르소나 폴백 대사, 실패 사실은 로그에만 남긴다.
            var parsed = LLMResponseParser.Parse(raw, parseFailFallbackLine);
            if (raw != null)
                // (A-2) mood_delta는 이미 -20~+20으로 클램프된 값이다.
                //       NPC 대화의 mood_delta 는 그 NPC 의 호감도다. 어둠의 감정(EmotionSystem)은 건드리지 않는다.
                currentNPC?.ChangeAffinity(parsed.MoodDelta);
            ResearchLog.Turn("npc_turn", currentNPCName, llmStopwatch.Elapsed.TotalSeconds, raw, parsed, promptChars,
                currentNPC != null ? currentNPC.Affinity : float.NaN, firstTokenSeconds: FirstTokenSeconds);

            if (raw == null)
            {
                npcText.text = $"{currentNPCName}: ...";   // 타임아웃
            }
            else if (!string.IsNullOrEmpty(raw))
            {
                npcText.text = $"{currentNPCName}: {parsed.Dialogue}";

                if (!parsed.ParseOk)
                {
                    Debug.LogWarning(
                        $"[Dialogue] JSON 파싱 실패({parsed.FailureReason}) npc={currentNPCName} raw={Truncate(raw, 300)}");
                }
                else if (parsed.MoodDeltaRaw != parsed.MoodDelta)
                {
                    Debug.LogWarning(
                        $"[Dialogue] mood_delta 클램프 {parsed.MoodDeltaRaw} → {parsed.MoodDelta} (npc={currentNPCName})");
                }

                // 파싱에 실패한 턴은 기억에 남기지 않는다. 폴백 대사를 사실처럼 기억하면 다음 턴이 오염된다.
                if (parsed.ParseOk && isMrSmith && currentMrSmithMemory != null)
                    _ = currentMrSmithMemory.RememberExchange(question, parsed.Dialogue);
                else if (parsed.ParseOk && !isMrSmith)
                    currentNPC?.RememberTurn(question, parsed.Dialogue);
            }
            else
            {
                npcText.text = "응답을 받지 못했습니다.";
            }
        }
        catch (System.Exception ex)
        {
            npcText.text = $"오류: {ex.Message}";
            Debug.LogError($"Chat 오류: {ex.Message}");
        }
        finally
        {
            isProcessing = false;
            requestsInFlight--;
            sendButton.interactable = true;
        }
    }

    private static string Truncate(string text, int max)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= max) return text;
        return text.Substring(0, max) + "…";
    }

    private async Task<string> ChatWithRetry(string question, bool addToHistory)
    {
        LLMServices.UseGrammar(llmAgent, LLMResponseParser.JsonGrammar);   // 내면 대화가 다른 문법을 걸어 두었을 수 있다
        int maxRetries = 3;
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                return await llmAgent.Chat(question, OnStreamPartial, addToHistory: addToHistory);
            }
            catch (System.Exception ex) when (ex.Message.Contains("LLM caller not initialized") && i < maxRetries - 1)
            {
                await Task.Delay(2000);
            }
        }
        return await llmAgent.Chat(question, OnStreamPartial, addToHistory: addToHistory);
    }

    private bool ShouldSmithDismiss(string input)
    {
        string normalized = NormalizeSmithInput(input);
        if (string.IsNullOrEmpty(normalized))
            return true;

        bool repeated = normalized == lastMrSmithInput;
        repeatedMrSmithInputCount = repeated ? repeatedMrSmithInputCount + 1 : 1;
        lastMrSmithInput = normalized;

        if (repeatedMrSmithInputCount >= 3)
            return true;

        if (normalized.Length <= 1)
            return true;

        if (Regex.IsMatch(normalized, "^(ㅋ+|ㅎ+|ㅇ+|ㄴ+|ㅁㄴㅇㄹ)$"))
            return true;

        return false;
    }

    private static string NormalizeSmithInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        return Regex.Replace(input.ToLowerInvariant(), @"[\s\p{P}\p{S}]+", "");
    }

    // 응답을 스트리밍으로 받되, llmTimeout 초 동안 한 글자도 오지 않으면 끊고 null 반환.
    // 전체 시간이 아니라 '진행 없음' 기준이라, 느린 PC 에서도 글자가 나오는 동안은 기다린다 (InnerVoiceManager 와 같은 규칙).
    private async Task<string> ChatStreaming(string question, bool addToHistory = true)
    {
        acceptStream = true;
        lastStreamProgress = requestStartedAt = Time.realtimeSinceStartup;
        firstTokenAt = -1f;
        llmAgent.temperature = temperature;

        Task<string> chatTask = ChatWithRetry(question, addToHistory);
        while (!chatTask.IsCompleted)
        {
            if (this == null) return null;
            if (Time.realtimeSinceStartup - lastStreamProgress > llmTimeout)
            {
                acceptStream = false;            // 늦게 도착하는 토큰 무시
                llmAgent.CancelRequests();       // 붙잡힌 요청이 내면 대화의 슬롯을 막지 않게 끊는다
                Debug.LogWarning($"[Dialogue] {llmTimeout:0}초 동안 응답이 없어 끊었습니다.");
                return null;
            }
            await Task.Delay(200);
        }

        acceptStream = false;
        return await chatTask;
    }

    // 누적 부분 응답 콜백 (메인 스레드) — JSON 중 dialogue 값만 타자기처럼 표시
    private void OnStreamPartial(string partial)
    {
        lastStreamProgress = Time.realtimeSinceStartup;
        if (firstTokenAt < 0f && !string.IsNullOrEmpty(partial)) firstTokenAt = lastStreamProgress;
        if (!acceptStream || string.IsNullOrEmpty(partial)) return;

        string d = ExtractStreamingDialogue(partial);
        if (!string.IsNullOrEmpty(d))
            npcText.text = $"{currentNPCName}: {d}";
    }

    // 아직 닫히지 않은 부분 JSON에서 dialogue 문자열만 뽑아냄
    private string ExtractStreamingDialogue(string partial)
    {
        var m = Regex.Match(partial, "\"dialogue\"\\s*:\\s*\"");
        if (!m.Success) return null;

        var sb = new StringBuilder();
        for (int i = m.Index + m.Length; i < partial.Length; i++)
        {
            char c = partial[i];
            if (c == '\\' && i + 1 < partial.Length) { sb.Append(partial[++i]); continue; }
            if (c == '"') break;       // 값 종료
            sb.Append(c);
        }
        return sb.ToString();
    }

    public void CloseDialogue()
    {
        IsDialogueOpen = false;
        acceptStream = false;
        isProcessing = false;
        blocked = false;
        currentNPC = null;
        currentMrSmithMemory = null;
        isMrSmith = false;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    void OnDestroy()
    {
        IsDialogueOpen = false;
    }

    private void EnsureUI()
    {
        if (dialoguePanel != null && npcText != null && playerInputField != null && sendButton != null)
            return;

        var canvasGO = new GameObject("DialogueCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();

        dialoguePanel = new GameObject("DialoguePanel");
        dialoguePanel.transform.SetParent(canvasGO.transform, false);
        var panelImage = dialoguePanel.AddComponent<Image>();
        panelImage.color = new Color(0.05f, 0.05f, 0.07f, 0.92f);
        var panelRect = dialoguePanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 36f);
        panelRect.sizeDelta = new Vector2(1100f, 300f);

        npcText = CreateText(dialoguePanel.transform, "NPCText", new Vector2(0.5f, 0.66f),
            new Vector2(980f, 136f), 36f, TextAlignmentOptions.Left);
        npcText.text = "";

        playerInputField = CreateInput(dialoguePanel.transform);
        sendButton = CreateButton(dialoguePanel.transform, "SendButton", "말하기",
            new Vector2(0.84f, 0.22f), new Vector2(160f, 66f));

        var closeButton = CreateButton(dialoguePanel.transform, "CloseButton", "닫기",
            new Vector2(0.94f, 0.86f), new Vector2(96f, 50f));
        closeButton.onClick.AddListener(CloseDialogue);
    }

    private void ResolveReferences()
    {
        if (llmAgent == null)
            llmAgent = FindFirstObjectByType<LLMAgent>();

        if (controlManager == null)
            controlManager = FindFirstObjectByType<ControlManager>();

        if (mrSmithMemory == null)
            mrSmithMemory = FindFirstObjectByType<MrSmithLongTermMemory>();
    }

    public static string BuildDefaultPrompt(string name, string personality)
    {
        return
            $"당신은 {name}입니다. {personality}\n\n" +
            "반드시 다음 JSON 형식으로만 응답하세요 (다른 텍스트 없이):\n" +
            "{\"dialogue\":\"대사 내용\",\"mood_delta\":0}\n\n" +
            "mood_delta 규칙 (-20 ~ +20):\n" +
            "- 플레이어가 무례하거나 불쾌한 말 → -15 ~ -20\n" +
            "- 어색하거나 의미없는 말 → -5 ~ -10\n" +
            "- 평범한 대화 → -3 ~ +3\n" +
            "- 호감가는 말이나 칭찬 → +10 ~ +20";
    }

    /// <summary>스미스가 아닌 NPC 의 질문 때 시스템 프롬프트. 연구용 실험과 학습 데이터 생성기도 같은 원문을 쓰도록 따로 뺐다.</summary>
    /// <param name="recentTurns">NPCInteraction.TurnLine 꼴의 최근 대화. 없으면 null.</param>
    public static string BuildNpcPrompt(string name, string personality, string affinityLine, System.Collections.Generic.IReadOnlyList<string> recentTurns) =>
        BuildDefaultPrompt(name, personality) + "\n" + affinityLine +
        (recentTurns != null && recentTurns.Count > 0 ? "\n[최근 대화]\n" + string.Join("\n", recentTurns) : "");

    /// <summary>지금 대화 중인 NPC 의 호감도를 프롬프트에 알린다. 말투가 호감도에 따라 달라지게 한다.</summary>
    private string AffinityLine()
    {
        if (currentNPC == null) return "";
        return AffinityLine(currentNPC.Affinity);
    }

    /// <summary>호감도 줄의 원문. 연구용 실험도 게임과 같은 프롬프트를 쓰도록 따로 뺐다.</summary>
    public static string AffinityLine(float affinity) =>
        $"[플레이어에 대한 호감도] {affinity:0}/100 (낮을수록 차갑고 경계하며, 높을수록 조금 누그러진다)";

    public static string BuildMrSmithPrompt(string personality, string recentConversation, string relatedMemories, string currentUserInput, string affinityLine)
    {
        string character = string.IsNullOrWhiteSpace(personality)
            ? "Mr.Smith는 무뚝뚝하고 말수가 적은 마을 대장장이다. 플레이어에게는 반말을 쓰며, 속을 쉽게 드러내지 않는다. 쓸데없는 말이나 반복되는 말을 들으면 대답 대신 \"흠...\"이라고 짧게 넘긴다."
            : personality;

        return
            "[캐릭터 설정]\n" +
            character + "\n\n" +
            "[응답 규칙]\n" +
            "플레이어에게 반드시 반말을 쓴다.\n" +
            "말수는 적게 유지한다. 보통 1문장, 길어도 2문장만 말한다.\n" +
            "대장장이답게 무기, 철, 불, 망치, 수리, 광석에 관한 감각을 자연스럽게 드러낸다.\n" +
            "친절하게 설명하려 들지 말고, 필요한 말만 한다.\n" +
            "플레이어가 같은 말을 지나치게 반복하거나 의미 없는 말을 하면 dialogue를 정확히 \"흠...\"으로만 응답한다.\n" +
            "관련 과거 기억이 있으면 자연스럽게 반영하되, 기억 목록을 그대로 읽지 않는다.\n" +
            "반드시 다음 JSON 형식으로만 응답한다: {\"dialogue\":\"대사 내용\",\"mood_delta\":0}\n" +
            "mood_delta 는 이번 말로 플레이어에 대한 너의 호감이 얼마나 변했는지다 (-20 ~ +20).\n\n" +
            (string.IsNullOrEmpty(affinityLine) ? "" : affinityLine + "\n\n") +
            "[최근 대화]\n" +
            (string.IsNullOrWhiteSpace(recentConversation) ? "없음" : recentConversation) + "\n\n" +
            "[관련 과거 기억]\n" +
            (string.IsNullOrWhiteSpace(relatedMemories) ? "없음" : relatedMemories) + "\n\n" +
            "[현재 유저 입력]\n" +
            (string.IsNullOrWhiteSpace(currentUserInput) ? "없음" : currentUserInput);
    }

    public static bool IsMrSmith(NPCInteraction npc, string name)
    {
        if (npc != null && npc.GetComponent<MrSmithLongTermMemory>() != null) return true;
        if (npc != null && npc.gameObject.name == "Mr.Smith") return true;
        return name == "Mr.Smith" || name == "스미스";
    }

    private MrSmithLongTermMemory ResolveMrSmithMemory(NPCInteraction npc)
    {
        if (npc != null)
        {
            var onNpc = npc.GetComponent<MrSmithLongTermMemory>();
            if (onNpc != null) return onNpc;
        }

        if (mrSmithMemory != null) return mrSmithMemory;
        return FindFirstObjectByType<MrSmithLongTermMemory>();
    }

    private void EnsureEventSystem()
    {
        var existing = FindFirstObjectByType<EventSystem>();
        if (existing == null)
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            return;
        }

        // 새 Input System 환경에서 옛 StandaloneInputModule 이면 입력이 안 먹으므로 교체
        if (existing.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
        {
            var old = existing.GetComponent<StandaloneInputModule>();
            if (old != null) Destroy(old);
            existing.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }
    }

    private TMP_Text CreateText(Transform parent, string name, Vector2 anchor, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        if (runtimeFont != null) text.font = runtimeFont;
        text.color = Color.white;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        return text;
    }

    private TMP_InputField CreateInput(Transform parent)
    {
        var go = new GameObject("PlayerInputField");
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = new Color(0.12f, 0.12f, 0.16f, 1f);
        var input = go.AddComponent<TMP_InputField>();
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.42f, 0.22f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(720f, 66f);

        var textArea = new GameObject("TextArea");
        textArea.transform.SetParent(go.transform, false);
        textArea.AddComponent<RectMask2D>();
        var textAreaRect = textArea.GetComponent<RectTransform>();
        Stretch(textAreaRect, new Vector4(16f, 8f, 16f, 8f));

        var placeholder = CreateChildText(textArea.transform, "Placeholder", "말을 입력하세요...", 28f, new Color(1f, 1f, 1f, 0.42f));
        placeholder.fontStyle = FontStyles.Italic;

        var text = CreateChildText(textArea.transform, "Text", "", 28f, Color.white);

        input.textViewport = textAreaRect;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.onSubmit.AddListener(_ => OnSendButtonClick());
        return input;
    }

    private TMP_Text CreateChildText(Transform parent, string name, string value, float fontSize, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = fontSize;
        if (runtimeFont != null) text.font = runtimeFont;
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        Stretch(go.GetComponent<RectTransform>(), Vector4.zero);
        return text;
    }

    private Button CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = new Color(0.32f, 0.34f, 0.42f, 1f);
        var button = go.AddComponent<Button>();
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;

        var text = CreateChildText(go.transform, "Text", label, 26f, Color.white);
        text.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private void ApplyRuntimeFont()
    {
        if (runtimeFont == null) return;

        if (npcText != null) npcText.font = runtimeFont;
        if (playerInputField != null)
        {
            if (playerInputField.textComponent != null)
                playerInputField.textComponent.font = runtimeFont;
            if (playerInputField.placeholder is TMP_Text placeholder)
                placeholder.font = runtimeFont;
        }

        if (sendButton != null)
        {
            TMP_Text buttonText = sendButton.GetComponentInChildren<TMP_Text>();
            if (buttonText != null) buttonText.font = runtimeFont;
        }
    }

    private static void Stretch(RectTransform rect, Vector4 padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(padding.x, padding.w);
        rect.offsetMax = new Vector2(-padding.z, -padding.y);
    }
}
