using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Real projectile travel, delayed damage, escape, pause and lifecycle in an isolated slot.</summary>
[InitializeOnLoad]
public static class AshKingSwordWaveVerification
{
    const string Key = "AshKingSwordWaveVerification", Output = "VerificationResults/AshKing/SwordWave";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int stage, checks;
    static double due, deadline;
    static PlayerStats player;
    static AshKingBoss boss;
    static float hp, pausedTravel;
    static AshKingSwordWave tracked;
    static int explosionRound;
    static float roundStarted, explodedAt;
    static Vector2[] previousTargets;

    static AshKingSwordWaveVerification()
    {
        EditorApplication.playModeStateChanged += State;
        if (SessionState.GetBool(Key, false)) SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".slot", "");
    }
    public static void Run()
    {
        if (Application.isPlaying || Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("Run outside play mode with saved scenes.");
        Directory.CreateDirectory(Output);
        SessionState.SetString(Key + ".restore", SceneManager.GetActiveScene().path);
        SessionState.SetString(Key + ".slot", Path.GetFullPath(Output + "/Save-" + Guid.NewGuid().ToString("N")));
        SessionState.SetBool(Key, true);
        SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".slot", "");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    static void State(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            Application.runInBackground = true;
            stage = checks = 0; due = EditorApplication.timeSinceStartup + 1; deadline = due + 50;
            EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Key, false); SaveSystem.VerificationDirectory = null;
            string restore = SessionState.GetString(Key + ".restore", "");
            if (!string.IsNullOrEmpty(restore)) EditorSceneManager.OpenScene(restore);
        }
    }
    static AshKingSwordWave[] Waves() => Object.FindObjectsByType<AshKingSwordWave>(FindObjectsSortMode.None);
    static void Check(bool ok, string message)
    { if (!ok) throw new Exception(message); checks++; Debug.Log("[SwordWave PASS] " + message); }
    static void Move(Vector2 p)
    { player.transform.position = p; player.GetComponent<Rigidbody2D>().position = p; Physics2D.SyncTransforms(); }
    static void Heal()
    { player.Heal(player.MaxHP); typeof(PlayerStats).GetField("protectedUntil", Private).SetValue(player, 0f); hp = player.HP; }
    static void Fire(AshKingBoss.AttackPattern pattern)
    {
        typeof(AshKingBoss).GetField("sequence", Private).SetValue(boss, Array.IndexOf(AshKingBoss.Rotation, pattern));
        typeof(AshKingBoss).GetMethod("BeginAttack", Private).Invoke(boss, new object[] { Vector2.right });
        Check(player.HP == hp, "telegraph is harmless: " + pattern);
        typeof(AshKingBoss).GetMethod("ResolveAttack", Private).Invoke(boss, null);
    }
    static void Wait(double seconds) => due = EditorApplication.timeSinceStartup + seconds;
    static void ContactChecks()
    {
        var mode = Physics2D.simulationMode;
        var rb = player.GetComponent<Rigidbody2D>();
        var bossBody = boss.GetComponent<Rigidbody2D>();
        var wall = new GameObject("Contact verification wall");
        try
        {
            Physics2D.simulationMode = SimulationMode2D.Script;
            Check(bossBody.bodyType == RigidbodyType2D.Kinematic, "boss cannot receive contact impulses");
            Check(!player.GetComponent<Collider2D>().isTrigger, "player retains solid world collider");
            boss.enabled = true; boss.gameObject.SetActive(false); boss.gameObject.SetActive(true); boss.enabled = false;
            foreach (var own in boss.GetComponentsInChildren<Collider2D>())
                foreach (var other in player.GetComponentsInChildren<Collider2D>())
                    Check(Physics2D.GetIgnoreCollision(own, other), "boss reactivation restores player overlap");
            Move(new Vector2(-3,0));
            for (int i=0;i<100;i++) { rb.linearVelocity=Vector2.right*6; Physics2D.Simulate(.01f); }
            Check(rb.position.x > 2.5f, "solid player crosses through boss during physics simulation");
            Check(bossBody.position.sqrMagnitude < .001f && bossBody.linearVelocity.sqrMagnitude < .001f, "contact never launches or drifts boss");
            Check(Physics2D.OverlapBoxAll(bossBody.position, Vector2.one*3, 0).Any(c => c.GetComponentInParent<AshKingBoss>() == boss), "boss remains visible to attack overlap queries");
            wall.transform.position = new Vector2(3,0);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(.5f,8);
            Move(new Vector2(-5,0)); Physics2D.SyncTransforms();
            var stopped = (Vector2)typeof(AshKingBoss).GetMethod("MoveBody", Private).Invoke(boss, new object[]{Vector2.right,10f});
            Check(stopped.x > 0 && stopped.x < 2.75f, "boss scripted charge still stops at solid wall");
            Physics2D.Simulate(.02f);
            Move(Vector2.zero);
            for(int i=0;i<100;i++) { rb.linearVelocity=Vector2.right*6; Physics2D.Simulate(.01f); }
            Check(rb.position.x < 2.75f, "player still collides with solid walls");
        }
        finally
        {
            Object.DestroyImmediate(wall);
            rb.linearVelocity=Vector2.zero; bossBody.linearVelocity=Vector2.zero;
            bossBody.position=Vector2.zero; boss.transform.position=Vector3.zero;
            Physics2D.simulationMode=mode; Physics2D.SyncTransforms();
        }
    }
    static void Capture(string filename = "flying-sword.png")
    {
        var camera = Object.FindFirstObjectByType<Camera>();
        var rt = new RenderTexture(1000, 600, 24);
        camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
        var image = new Texture2D(1000, 600, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1000, 600), 0, 0); image.Apply();
        File.WriteAllBytes(Output + "/" + filename, image.EncodeToPNG());
        camera.targetTexture = null; RenderTexture.active = null; Object.Destroy(image); Object.Destroy(rt);
    }
    static void Tick()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (EditorApplication.timeSinceStartup > deadline) { Finish(false, "timeout stage=" + stage); return; }
        if (EditorApplication.timeSinceStartup < due) return;
        try
        {
            if (stage == 0)
            {
                var camera = new GameObject("Main Camera").AddComponent<Camera>(); camera.tag = "MainCamera";
                camera.orthographic = true; camera.orthographicSize = 4; camera.transform.position = new Vector3(3, 0, -10);
                camera.backgroundColor = new Color(.07f,.08f,.10f); camera.clearFlags = CameraClearFlags.SolidColor;
                camera.gameObject.AddComponent<AudioListener>();
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
                player = go.GetComponent<PlayerStats>(); go.GetComponent<Player_Controller>().enabled = false;
                var input = go.GetComponent<UnityEngine.InputSystem.PlayerInput>(); if (input != null) input.enabled = false;
                boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/AshKing/AshKing.prefab")).GetComponent<AshKingBoss>();
                boss.transform.position = Vector3.zero;
                boss.Initialize(AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/Game/Data/HubStory/AshKing.asset"), null);
                Check(boss.BeginBattle(), "actual boss begins battle"); boss.enabled = false;
                stage = 1; Wait(.3); return;
            }
            if (stage == 1)
            {
                ContactChecks();
                Move(new Vector2(6,0)); Heal(); Fire(AshKingBoss.AttackPattern.Thrust);
                Check(Waves().Length == 1, "straight attack launches one sword wave");
                Check(player.HP == hp, "launch does not hit entire lane immediately");
                tracked = Waves()[0];
                var sprite = tracked.GetComponentInChildren<SpriteRenderer>();
                Check(sprite != null && sprite.sprite != null && sprite.sprite.texture.name == "slash", "wave uses crescent sprite instead of laser");
                Check(sprite.bounds.size.x < 2.5f && sprite.bounds.size.y < 2.5f, "crescent is compact, not stretched across the lane");
                // Sample one physics step deterministically; editor/model startup can stall a wall-clock frame.
                typeof(AshKingSwordWave).GetMethod("FixedUpdate", Private).Invoke(tracked, null);
                Check(tracked.Travelled > 0 && tracked.Travelled < 5, "sword wave advances visibly before impact");
                Check(player.HP == hp, "distant target is not hit before wave arrival");
                Time.timeScale = 0; pausedTravel = tracked.Travelled; Capture(); stage = 3; Wait(.15); return;
            }
            if (stage == 3)
            {
                Check(Mathf.Approximately(tracked.Travelled, pausedTravel), "paused sword wave does not move");
                Time.timeScale = 1; stage = 4; Wait(.5); return;
            }
            if (stage == 4)
            {
                Check(player.HP < hp, "arriving sword wave deals actual damage");
                Check(Waves().Length == 0, "wave retires at its maximum range");
                Move(new Vector2(0,5)); Heal(); Fire(AshKingBoss.AttackPattern.CrossSlash);
                Check(Waves().Length == 4, "cross attack launches four outward sword waves");
                Check(player.HP == hp, "cross damage also waits for travel");
                stage = 5; Wait(.5); return;
            }
            if (stage == 5)
            {
                Check(player.HP < hp, "perpendicular cross wave hits on arrival");
                Check(Waves().Length == 0, "cross waves retire at range");
                Move(new Vector2(5,0)); Heal(); Fire(AshKingBoss.AttackPattern.Thrust); Move(new Vector2(5,3));
                stage = 6; Wait(.5); return;
            }
            if (stage == 6)
            {
                Check(player.HP == hp, "moving aside after launch avoids sword wave");
                Move(new Vector2(6,0)); Heal(); boss.enabled = true; Fire(AshKingBoss.AttackPattern.Thrust); boss.enabled = false;
                Check(Waves().Length == 0, "disabling boss immediately clears owned sword waves");
                Fire(AshKingBoss.AttackPattern.Charge);
                Check(boss.GetComponentsInChildren<EnemyAttackVfx>().All(v => !v.name.Contains("beam")), "charge no longer uses a beam");
                typeof(AshKingBoss).GetMethod("Recover", Private).Invoke(boss, new object[] { 1f });
                Fire(AshKingBoss.AttackPattern.Thrust);
                boss.TakeDamage(Mathf.CeilToInt(boss.MaxHealth * 2));
                Check(boss.IsDead && Waves().Length == 0, "boss death clears sword waves before they hit");
                hp = player.HP; // Death rewards may level up the player and restore health.
                stage = 7; Wait(.5); return;
            }
            if (stage == 7)
            {
                Check(player.HP == hp, "retired waves cause no delayed damage after boss death");
                if (boss != null) Object.Destroy(boss.gameObject);
                boss = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/AshKing/AshKing.prefab")).GetComponent<AshKingBoss>();
                boss.transform.position = Vector3.zero;
                boss.Initialize(AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/Game/Data/HubStory/AshKing.asset"), null);
                Check(boss.BeginBattle(), "explosion test boss begins battle");
                Move(new Vector2(40,40)); Heal();
                FireExplosion(); explosionRound = 1; roundStarted = Time.time; explodedAt = -1;
                previousTargets = boss.ExplosionTargets.ToArray(); ValidateCircles();
                var camera = Object.FindFirstObjectByType<Camera>();
                camera.transform.position = new Vector3(0,0,-10); camera.orthographicSize = 11;
                Capture("six-circle-warning.png");
                stage = 8; return;
            }
            if (stage == 8)
            {
                if (boss.ExplosionDetonations < explosionRound)
                {
                    if (player.HP != hp) throw new Exception("telegraph damaged a player outside circles");
                    return;
                }
                if (explodedAt < 0)
                {
                    Check(Time.time - roundStarted >= 1.44f, "circle warning lasts 1.5 seconds: round " + explosionRound);
                    Check(boss.ExplosionDetonations == explosionRound, "one detonation per round");
                    Check(player.HP == hp, "unmarked area remains safe");
                    explodedAt = Time.time;
                    if (explosionRound == 6)
                    {
                        Check(boss.Phase == AshKingBoss.CombatPhase.Recovering, "sixth round ends bombardment");
                        stage = 9; Wait(.6); return;
                    }
                    Check(boss.Phase == AshKingBoss.CombatPhase.BombardmentInterval, "explosion enters interval instead of next normal attack");
                    Check(!boss.DangerAt(boss.ExplosionTargets[0]), "expired circles do not deal interval damage");
                }
                if (boss.ExplosionRound == explosionRound) return;
                Check(Time.time - explodedAt >= .94f, "at least one-second interval before next warning");
                Check(boss.ExplosionRound == explosionRound + 1, "exactly one new set of six circles");
                Check(boss.ExplosionTargets.Where((p,i) => Vector2.Distance(p,previousTargets[i]) > .1f).Any(), "targets are randomized again each round");
                explosionRound++; roundStarted = Time.time - (1.5f - boss.TelegraphRemaining); explodedAt = -1;
                previousTargets = boss.ExplosionTargets.ToArray(); ValidateCircles(); return;
            }
            Check(boss.ExplosionRound == 6 && boss.ExplosionDetonations == 6, "no seventh explosion");
            boss.enabled = false;
            boss.TakeDamage(Mathf.CeilToInt(boss.MaxHealth * .51f));
            Check(boss.Enraged, "enraged phase active for fixed timing test");
            FireExplosion();
            Check(Mathf.Abs(boss.TelegraphRemaining - 1.5f) < .05f, "enrage preserves requested 1.5-second warning");
            Move(boss.ExplosionTargets[0]); Heal();
            typeof(AshKingBoss).GetMethod("ResolveAttack", Private).Invoke(boss, null);
            Check(player.HP < hp, "marked circle applies real explosion damage");
            boss.enabled = true; boss.enabled = false;
            Check(!boss.GetComponentsInChildren<LineRenderer>().Any(), "disabling boss clears explosion warnings");
            Finish(true, "travelling sword waves; six spaced circles, 1.5s warning, 1s intervals, six rounds");
        }
        catch (Exception e) { Debug.LogException(e); Finish(false, "stage=" + stage + " " + e.Message); }
    }
    static void FireExplosion()
    {
        typeof(AshKingBoss).GetField("sequence", Private).SetValue(boss, Array.IndexOf(AshKingBoss.Rotation, AshKingBoss.AttackPattern.AshExplosion));
        typeof(AshKingBoss).GetMethod("BeginAttack", Private).Invoke(boss, new object[] { Vector2.right });
        Check(player.HP == hp, "explosion warning does not apply immediate damage");
    }
    static void ValidateCircles()
    {
        Check(boss.ExplosionTargets.Count == 6, "exactly six circles in round " + explosionRound);
        foreach (var p in boss.ExplosionTargets)
            Check(Mathf.Abs(p.x) + AshKingBoss.ExplosionRadius <= 12 && Mathf.Abs(p.y) + AshKingBoss.ExplosionRadius <= 9,
                "whole warning circle stays inside arena");
        for (int i = 0; i < 6; i++) for (int j = i + 1; j < 6; j++)
            Check(Vector2.Distance(boss.ExplosionTargets[i],boss.ExplosionTargets[j]) >= AshKingBoss.ExplosionRadius * 2 + .39f,
                "circles have a gap and do not overlap");
    }
    static void Finish(bool pass, string detail)
    {
        EditorApplication.update -= Tick; Time.timeScale = 1;
        File.WriteAllText(Output + "/result.txt", (pass ? "PASS " : "FAIL ") + checks + " checks: " + detail);
        EditorApplication.ExitPlaymode();
    }
}
