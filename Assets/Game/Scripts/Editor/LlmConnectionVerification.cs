using System;
using System.IO;
using System.Text;
using LLMUnity;
using UnityEditor;
using UnityEngine;

/// <summary>실행 모델 연결과 감정 규칙을 검사한다. 실제 생성 검증과 파일 존재 검사를 구분한다.</summary>
public static class LlmConnectionVerification
{
    [MenuItem("Tools/AINPC/검증/LLM 연결 사전 검사")]
    public static void Run()
    {
        string previous = SaveSystem.VerificationDirectory;
        string directory = Path.GetFullPath("VerificationResults/LlmConnection");
        Directory.CreateDirectory(directory);
        var report = new StringBuilder();
        report.AppendLine("LLM connection verification " + DateTime.UtcNow.ToString("O"));
        try
        {
            SaveSystem.VerificationDirectory = directory;
            var prefab = Resources.Load<GameObject>("LLMServices");
            if (prefab == null) throw new Exception("Resources/LLMServices prefab missing");
            int missing = 0;
            foreach (var server in prefab.GetComponentsInChildren<LLM>(true))
            {
                string path = Path.Combine(Application.streamingAssetsPath, server.model);
                bool exists = File.Exists(path);
                if (!exists) missing++;
                report.AppendLine(server.name + ": model=" + server.model +
                    ", exists=" + exists + ", bytes=" + (exists ? new FileInfo(path).Length : 0));
            }
            report.AppendLine(EmotionVerification.Run());
            report.AppendLine("LIVE_GENERATION: NOT_RUN (this is a preflight and rule verification)");
            report.AppendLine(missing > 0 ? "CONNECTION_BLOCKED: missing model files=" + missing :
                "PREFLIGHT_PASS: run live dialogue and embedding verification next");
        }
        catch (Exception ex)
        {
            report.AppendLine("VERIFICATION_FAILED: " + ex);
            throw;
        }
        finally
        {
            SaveSystem.VerificationDirectory = previous;
            File.WriteAllText(Path.Combine(directory, "report.txt"), report.ToString());
            Debug.Log(report.ToString());
        }
    }

    public static void RunBatch() => Run();
}
