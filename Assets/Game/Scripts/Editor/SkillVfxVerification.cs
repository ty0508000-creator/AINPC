using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>무공을 실제 시전해 정지·정리 동작을 검사하고 Unity 렌더 결과를 보존한다.</summary>
[InitializeOnLoad]
public static class SkillVfxVerification
{
    const string Key = "SkillVfxVerification";
    const string Output = "VerificationResults/SkillVfx";
    static PlayerStats player;
    static RpgSkillController skills;
    static Camera camera;
    static int stage, checks;
    static double due;
    static float frozenAge;
    static MartialSkillVfx frozen;

    static SkillVfxVerification()
    {
        EditorApplication.playModeStateChanged += State;
        if (SessionState.GetBool(Key, false)) SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".save", "");
    }

    public static void Run()
    {
        Directory.CreateDirectory(Output);
        SaveSystem.VerificationDirectory = Path.GetFullPath(Output + "/Save-" + Guid.NewGuid().ToString("N"));
        SessionState.SetString(Key + ".save", SaveSystem.VerificationDirectory);
        SessionState.SetBool(Key, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void State(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
            root.transform.position = Vector3.zero;
            player = root.GetComponent<PlayerStats>();
            foreach (var component in root.GetComponents<MonoBehaviour>())
                if (!(component is PlayerStats) && !(component is RpgSkillController)) component.enabled = false;
            root.GetComponent<Rigidbody2D>().gravityScale = 0;
            skills = player.GetComponent<RpgSkillController>();
            player.BaseMaxMana = 1000;
            player.RestoreMana(1000);
            foreach (int id in new[] { 0, 3, 6, 9 }) player.SkillRanks[id] = 1;
            player.TakeDamage(40);
            var cameraObject = new GameObject("Skill showcase camera");
            camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            camera.orthographic = true; camera.orthographicSize = 2.8f;
            camera.transform.position = new Vector3(.8f, .5f, -10);
            camera.backgroundColor = new Color(.035f, .055f, .065f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            stage = checks = 0;
            due = EditorApplication.timeSinceStartup + 1;
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false); SaveSystem.VerificationDirectory = null;
            EditorApplication.Exit(SessionState.GetInt(Key + ".exit", 1));
        }
    }

    static void Check(bool pass, string detail)
    {
        if (!pass) throw new Exception(detail);
        checks++; Debug.Log("[SkillVfx PASS] " + detail);
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < due) return;
        due = EditorApplication.timeSinceStartup + .45;
        try
        {
            switch (stage++)
            {
                case 0:
                    Check(skills.TryCast(0), "MoonSlash casts with unchanged skill API");
                    due = EditorApplication.timeSinceStartup + .15; break;
                case 1:
                    Capture("moon-slash");
                    Check(player.GetComponentInChildren<MartialSkillVfx>() != null, "slash decorations attached to owned effect");
                    skills.ResetForRecovery();
                    Check(skills.TryCast(3), "guard casts"); break;
                case 2:
                    Capture("golden-guard");
                    CheckFootRing();
                    Check(player.GetComponentsInChildren<LineRenderer>().Length <= 32, "guard has bounded stroke count");
                    frozen = player.GetComponentInChildren<MartialSkillVfx>();
                    frozenAge = (float)typeof(MartialSkillVfx).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(frozen);
                    Time.timeScale = 0; break;
                case 3:
                    Check(Mathf.Approximately(frozenAge, (float)typeof(MartialSkillVfx).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(frozen)), "decoration animation freezes with game time");
                    Time.timeScale = 1;
                    skills.ResetForRecovery();
                    // 검증 장비의 무작위 재생 옵션과 배치 프레임 속도에 관계없이 회복 시전 조건을 만든다.
                    typeof(PlayerStats).GetProperty("HP").GetSetMethod(true).Invoke(player, new object[] { player.MaxHP * .5f });
                    Check(skills.TryCast(6), "recovery casts"); break;
                case 4:
                    Capture("jade-recovery");
                    CheckFootRing();
                    skills.ResetForRecovery();
                    Check(skills.TryCast(9), "ultimate casts"); break;
                case 5:
                    Capture("sword-formation");
                    Check(player.transform.Find("이기어검 · Floating swords").childCount == 5, "five-sword ownership preserved");
                    Check(player.transform.Find("Skill effect SwordFormation") != null, "formation aura is player-owned");
                    CheckFootRing();
                    skills.enabled = false; break;
                case 6:
                    Check(player.GetComponentsInChildren<MartialSkillVfx>(true).Length == 0, "disabling controller cleans all decorations");
                    Check(player.GetComponentsInChildren<TrailRenderer>(true).Length == 0, "disabling controller cleans sword trails");
                    Finish(true, ""); break;
            }
        }
        catch (Exception ex) { Debug.LogException(ex); Finish(false, ex.Message); }
    }

    static void Capture(string name)
    {
        var target = new RenderTexture(1200, 800, 24);
        var previous = RenderTexture.active;
        var image = new Texture2D(1200, 800, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0); image.Apply();
            File.WriteAllBytes(Output + "/" + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous;
            UnityEngine.Object.Destroy(target); UnityEngine.Object.Destroy(image);
        }
    }

    static void CheckFootRing()
    {
        var anchor = player.GetComponent<SkillVfxAnchor>();
        LineRenderer ring = null;
        foreach (var line in player.GetComponentsInChildren<LineRenderer>())
            if (line.name == "Outer seal") { ring = line; break; }
        Check(anchor != null && ring != null, "visual foot anchor and ground ring exist");
        Vector3 right = ring.transform.TransformPoint(ring.GetPosition(0));
        Vector3 left = ring.transform.TransformPoint(ring.GetPosition(32));
        Check(Vector2.Distance((right + left) * .5f, anchor.Feet) < .02f,
            "ring center matches visible feet despite padded sprite and player scale");
    }

    static void Finish(bool success, string detail)
    {
        EditorApplication.update -= Tick; Time.timeScale = 1;
        File.WriteAllText(Output + "/result.txt", (success ? "PASS " : "FAIL ") + checks + " checks " + detail);
        SessionState.SetInt(Key + ".exit", success ? 0 : 1);
        EditorApplication.ExitPlaymode();
    }
}
