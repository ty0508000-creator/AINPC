using System.Text;
using System.Threading.Tasks;
using LLMUnity;
using UnityEngine;

/// <summary>
/// RAG(벡터DB) 기반 장기 기억. 과거 대화를 저장하고, 의미가 비슷한 기억을 검색해
/// 프롬프트에 주입한다. 임베딩/검색 실패는 모두 무시(게임 진행 우선).
///
/// 사용: 씬의 한 GameObject에 붙인다. RAG 컴포넌트는 비워두면 자동 생성하고,
/// 임베딩용 LLM 은 비워두면 씬에서 자동 탐색한다.
/// </summary>
public class MemoryManager : MonoBehaviour
{
    [Header("RAG")]
    [Tooltip("비워두면 같은 오브젝트에 자동 생성")]
    [SerializeField] private RAG rag;
    [Tooltip("임베딩용 LLM. 비워두면 씬에서 자동 탐색")]
    [SerializeField] private LLM llm;
    [SerializeField] private SearchMethods searchMethod = SearchMethods.SimpleSearch;

    [Header("Memory")]
    [SerializeField] private string saveFileName = "npc_memory.zip";
    [SerializeField] private int recallCount = 3;
    [Tooltip("이 거리(0~2) 이하만 관련 기억으로 사용. 작을수록 엄격")]
    [SerializeField] private float maxDistance = 1.0f;
    [SerializeField] private bool autoSaveOnRemember = true;

    public bool Ready { get; private set; }
    private bool initializing;

    // (A-4) StreamingAssets가 아니라 쓰기 가능한 persistentDataPath 아래로 저장한다.
    // Start에서 한 번만 확정하고 Load/Save가 같은 경로를 쓰게 한다.
    private string resolvedSavePath;

    async void Start()
    {
        await Initialize();
    }

    async Task Initialize()
    {
        if (Ready || initializing) return;
        initializing = true;
        try
        {
            if (llm == null) llm = FindEmbeddingLLM();
            llm?.RefreshModelMetadata();

            if (llm == null)
            {
                Debug.LogWarning("[Memory] 임베딩용 LLM을 찾지 못했습니다. 기억 비활성.");
                Ready = false;
                return;
            }

            while (!llm.started && !llm.failed)
            {
                await Task.Yield();
            }

            if (llm.failed)
            {
                Debug.LogWarning($"[Memory] 임베딩용 LLM '{llm.name}' 시작 실패로 기억 비활성. model={llm.model}");
                Ready = false;
                return;
            }

            // 서버 실패 전에 RAG를 만들면 자동 생성된 Embedder가 별도 초기화를
            // 시작하여, 기억 비활성 처리 뒤에도 초기화 예외를 발생시킨다.
            if (rag == null) rag = GetComponent<RAG>();
            if (rag == null) rag = gameObject.AddComponent<RAG>();
            rag.Init(searchMethod, ChunkingMethods.NoChunking, llm);
            resolvedSavePath = MemoryPaths.Resolve(saveFileName);
            await rag.Load(resolvedSavePath);   // 파일 없으면 false, 무시
            Ready = true;
            Debug.Log($"[Memory] 준비됨 (기존 기억 {rag.Count()}개, 저장 경로 {resolvedSavePath})");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Memory] 초기화 실패 → 기억 비활성: {e.Message}");
            Ready = false;
        }
        finally
        {
            initializing = false;
        }
    }

    private LLM FindEmbeddingLLM()
    {
        foreach (LLM candidate in FindObjectsByType<LLM>(FindObjectsSortMode.None))
        {
            if (candidate == null) continue;
            candidate.RefreshModelMetadata();
            if (candidate.name == "Embedding_Server") return candidate;
        }

        foreach (LLM candidate in FindObjectsByType<LLM>(FindObjectsSortMode.None))
        {
            if (candidate == null) continue;
            candidate.RefreshModelMetadata();
            if (candidate.embeddingsOnly) return candidate;
        }

        return null;
    }

    /// <summary>기억 한 줄을 저장. group 으로 화자/맥락을 분리(예: NPC 이름, "inner").</summary>
    public async Task Remember(string text, string group = "")
    {
        if (!Ready || string.IsNullOrWhiteSpace(text)) return;
        try
        {
            await rag.Add(text, group);
            if (autoSaveOnRemember) Persist();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Memory] 저장 실패: {e.Message}");
        }
    }

    /// <summary>query 와 의미가 비슷한 기억들을 묶어 프롬프트용 문자열로 반환. 없으면 "".</summary>
    public async Task<string> Recall(string query, string group = "")
    {
        if (!Ready || string.IsNullOrWhiteSpace(query)) return "";
        try
        {
            var (phrases, distances) = await rag.Search(query, recallCount, group);
            if (phrases == null || phrases.Length == 0) return "";

            var sb = new StringBuilder();
            for (int i = 0; i < phrases.Length; i++)
            {
                if (distances != null && i < distances.Length && distances[i] > maxDistance) continue;
                sb.AppendLine($"- {phrases[i]}");
            }
            return sb.ToString().TrimEnd();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Memory] 검색 실패: {e.Message}");
            return "";
        }
    }

    public void Persist()
    {
        if (!Ready) return;
        try { rag.Save(resolvedSavePath); }
        catch (System.Exception e) { Debug.LogWarning($"[Memory] 파일 저장 실패: {e.Message}"); }
    }

    void OnApplicationQuit() => Persist();
}
