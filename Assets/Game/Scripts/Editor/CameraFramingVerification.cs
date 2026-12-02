using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class CameraFramingVerification
{
    const string Pending = "CameraFramingVerification.Pending";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static CameraFramingVerification() => EditorApplication.playModeStateChanged += Changed;

    public static void Run()
    {
        if (EditorApplication.isPlaying) { Verify(false); return; }
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.isDirty) throw new InvalidOperationException("Save scene changes before verification.");
        SessionState.SetString(Pending + ".Scene", scene.path);
        SessionState.SetBool(Pending, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Pending, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode) Verify(true);
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending, false);
            string path = SessionState.GetString(Pending + ".Scene", "");
            if (!string.IsNullOrEmpty(path)) EditorSceneManager.OpenScene(path);
        }
    }

    static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Private).SetValue(obj, value);
    static void Call(object obj, string method) => obj.GetType().GetMethod(method, Private).Invoke(obj, null);
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        checks++;
    }
    static bool InView(Camera camera, Vector3 position)
    {
        Vector3 point = camera.WorldToViewportPoint(position);
        return point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f && point.z > 0f;
    }

    static void Verify(bool exit)
    {
        checks = 0;
        var root = new GameObject("Camera verification owned objects");
        MonsterData data = null;
        string directory = Path.GetFullPath("VerificationResults/CameraFraming");
        Directory.CreateDirectory(directory);
        try
        {
            var world = new Bounds(Vector3.zero, new Vector3(40, 30, 1));
            Vector3 edge = CameraFollow.ClampToMap(new Vector3(100, -100, -10), world, 5, 2);
            Check(edge == new Vector3(10, -10, -10), "viewport extents clamp to map edges");
            Check(CameraFollow.ClampToMap(new Vector3(30, 30, -10), world, 30, 2) == new Vector3(0, 0, -10), "oversized viewport centers on small map");
            Check(Mathf.Approximately(CameraFollow.MaximumMapSize(world, 2), 10), "zoom respects map aspect ratio");
            var playerObject = new GameObject("Inactive test player");
            playerObject.SetActive(false);
            playerObject.transform.SetParent(root.transform);
            var player = playerObject.AddComponent<PlayerStats>();
            typeof(PlayerStats).GetField("<HP>k__BackingField", Private).SetValue(player, 100f);
            player.transform.position = new Vector3(-9, -7, 0);
            var bossObject = new GameObject("Test boss", typeof(SpriteRenderer), typeof(Rigidbody2D));
            bossObject.transform.SetParent(root.transform);
            var boss = bossObject.AddComponent<AshKingBoss>();
            data = ScriptableObject.CreateInstance<MonsterData>();
            boss.Initialize(data, null);
            Set(boss, "player", player);
            var cameraObject = new GameObject("Test camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5;
            var follow = cameraObject.AddComponent<CameraFollow>();
            Set(follow, "target", player.transform);
            Set(follow, "constrainToMap", false);
            Set(follow, "ashKings", new[] { boss });
            Set(follow, "nextScan", float.PositiveInfinity);
            Set(follow, "positioned", true);
            Set(follow, "lastTargetPosition", player.transform.position);
            foreach (float aspect in new[] { 16f / 9f, 4f / 3f, 9f / 16f })
            {
                camera.aspect = aspect;
                for (int i = 0; i < AshKingBoss.Rotation.Length; i++)
                {
                    typeof(AshKingBoss).GetMethod("BeginAttack", Private).Invoke(boss, new object[] { Vector2.right });
                    Bounds focus = boss.CameraFocusBounds;
                    focus.Encapsulate(new Bounds(player.transform.position, Vector3.one * 2));
                    Set(follow, "followPos", focus.center + Vector3.back * 10);
                    camera.orthographicSize = 5;
                    Call(follow, "LateUpdate");
                    Check(InView(camera, player.transform.position) && InView(camera, boss.transform.position), "actors visible " + boss.Pattern + " aspect " + aspect);
                    Check(InView(camera, focus.min) && InView(camera, focus.max), "full warning geometry visible " + boss.Pattern + " aspect " + aspect);
                }
            }
            follow.ShakeStrength = 0;
            follow.Shake(1, 100);
            Call(follow, "LateUpdate");
            Check(camera.transform.position == (Vector3)typeof(CameraFollow).GetField("followPos", Private).GetValue(follow), "zero strength disables shaking");
            follow.ShakeStrength = 1;
            follow.Shake(1, 100);
            Check((float)typeof(CameraFollow).GetField("shakeMagnitude", Private).GetValue(follow) <= 0.15f, "shake magnitude is capped");
            follow.SnapToTarget();
            Check(Mathf.Approximately(camera.orthographicSize, 5) && Vector3.Distance(camera.transform.position, player.transform.position + Vector3.back * 10) < 0.001f, "teleport resets zoom and camera position");
            File.WriteAllText(Path.Combine(directory, "result.txt"), "PASS: " + checks + " camera framing assertions");
            Debug.Log("CAMERA_FRAMING_PASS: " + checks);
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(directory, "result.txt"), "FAIL: " + error);
            Debug.LogException(error);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            if (data != null) UnityEngine.Object.DestroyImmediate(data);
            if (exit) EditorApplication.ExitPlaymode();
        }
    }
}
