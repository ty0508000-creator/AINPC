using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class EnemyReactionVerification
{
    const string Pending = "EnemyReactionVerification.Pending";
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;

    static EnemyReactionVerification() => EditorApplication.playModeStateChanged += Changed;

    public static void Run()
    {
        if (EditorApplication.isPlaying) { Verify(false); return; }
        if (EditorSceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save scene changes before verification.");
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
            SaveSystem.VerificationDirectory = null;
            EditorSceneManager.OpenScene("Assets/Scenes/Main/Stage1.unity");
        }
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }

    static void Set(object actor, string field, object value) =>
        typeof(MonsterBase).GetField(field, Fields).SetValue(actor, value);
    static void Call(MonsterBase actor, string method) =>
        typeof(MonsterBase).GetMethod(method, Fields).Invoke(actor, null);

    static void Verify(bool exitPlayMode)
    {
        checks = 0;
        string directory = Path.GetFullPath("VerificationResults/EnemyReaction");
        Directory.CreateDirectory(directory);
        string previousDirectory = SaveSystem.VerificationDirectory;
        var root = new GameObject("Enemy verification temporary objects");
        SaveSystem.VerificationDirectory = Path.Combine(directory, "Save");
        MonsterData data = null;
        try
        {
            var playerObject = new GameObject("Reaction verification player");
            playerObject.SetActive(false);
            playerObject.transform.SetParent(root.transform);
            var player = playerObject.AddComponent<PlayerStats>();
            typeof(PlayerStats).GetField("<HP>k__BackingField", Fields).SetValue(player, 100f);
            data = ScriptableObject.CreateInstance<MonsterData>();
            var go = new GameObject("Reaction verification enemy", typeof(SpriteRenderer), typeof(Rigidbody2D));
            go.GetComponent<Rigidbody2D>().gravityScale = 0f;
            go.transform.SetParent(root.transform);
            go.transform.position = Vector3.right * 10000f;
            var enemy = go.AddComponent<GoblinMonster>();
            enemy.Initialize(data, null);
            Set(enemy, "targetStats", player);
            player.transform.position = go.transform.position + Vector3.right * 0.5f;
            Physics2D.SyncTransforms();
            float hp = player.HP;
            Call(enemy, "Update");
            Check(!enemy.IsWindingUp && player.HP == hp, "discovery has a reaction delay");
            Set(enemy, "noticedAt", Time.time - 1f);
            Call(enemy, "Update");
            Check(enemy.IsWindingUp && player.HP == hp, "windup precedes damage");
            Set(enemy, "attackDue", Time.time);
            player.transform.position = go.transform.position + Vector3.left * 0.5f;
            Call(enemy, "Update");
            Check(player.HP == hp, "sidestep behind locked facing avoids attack");
            Set(enemy, "lastAttackTime", -999f);
            Call(enemy, "Update");
            enemy.TakeDamage(1);
            Check(!enemy.IsWindingUp, "hit cancels pending attack");
            Call(enemy, "Update");
            Check(!enemy.IsWindingUp, "stagger prevents immediate reattack");
            Set(enemy, "stunnedUntil", 0f);
            Set(enemy, "lastAttackTime", -999f);
            Call(enemy, "Update");
            Set(enemy, "attackDue", Time.time);
            Call(enemy, "Update");
            Check(player.HP < hp, "unavoided telegraphed attack hits");
            Call(enemy, "Update");
            Check(!enemy.IsWindingUp, "attack has cooldown after impact");

            var second = new GameObject("Neighbour", typeof(Rigidbody2D)).AddComponent<GoblinMonster>();
            second.transform.SetParent(root.transform);
            second.transform.position = go.transform.position;
            second.Initialize(data, null);
            var steer = typeof(MonsterBase).GetMethod("SeparateFromNeighbours", Fields);
            Vector2 firstMove = (Vector2)steer.Invoke(enemy, new object[] { Vector2.zero });
            Vector2 secondMove = (Vector2)steer.Invoke(second, new object[] { Vector2.zero });
            Check(Vector2.Dot(firstMove, secondMove) < 0f, "coincident enemies separate in opposite directions");
            second.gameObject.SetActive(false);
            Check(((Vector2)steer.Invoke(enemy, new object[] { Vector2.zero })).sqrMagnitude == 0f,
                "disabled enemies leave separation registry");
            second.gameObject.SetActive(true);
            Check(((Vector2)steer.Invoke(enemy, new object[] { Vector2.zero })).sqrMagnitude > 0f,
                "reactivated enemies rejoin separation registry");

            var region = new GameObject("Region", typeof(SpriteRenderer), typeof(Rigidbody2D)).AddComponent<RegionalMonster>();
            region.transform.SetParent(root.transform);
            region.transform.position = go.transform.position;
            region.Initialize(data, null);
            typeof(RegionalMonster).GetField("player", Fields).SetValue(region, player);
            typeof(RegionalMonster).GetMethod("BeginAttack", Fields).Invoke(region, new object[] { Vector2.right });
            Check(region.TelegraphVisible, "regional attack displays warning");
            region.TakeDamage(1);
            Check(region.CurrentPhase == RegionalMonster.Phase.Staggered && !region.TelegraphVisible,
                "regional hit immediately cancels warning");
            File.WriteAllText(Path.Combine(directory, "result.txt"), "PASS: " + checks + " enemy reaction assertions");
            Debug.Log("ENEMY_REACTION_PASS: " + checks);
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
            SaveSystem.VerificationDirectory = previousDirectory;
            if (exitPlayMode) EditorApplication.ExitPlaymode();
        }
    }
}
