using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Fault-injection tests. Never writes the real player slot or changes a saved scene.</summary>
public static class RecoverySaveVerification
{
    static int count;
    public static void Run()
    {
        int originalSlot = SaveSystem.ActiveSlot;
        SaveSystem.SelectSlot(1);
        string output = Path.GetFullPath("VerificationResults/RecoverySaveVerification");
        string slot = Path.Combine(output, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(slot);
        SaveSystem.VerificationDirectory = slot;
        count = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string scriptPath in new[] {
                "Assets/Game/Scripts/Runtime/Player/Player_Attack.cs",
                "Assets/Game/Scripts/Runtime/Player/Player_Controller.cs",
                "Assets/Game/Scripts/Runtime/Dialogue/NPCInteraction.cs" })
                Check(AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath)?.GetClass() != null,
                    "renamed MonoBehaviour resolves: " + scriptPath);
            var player = new GameObject("Recovery verification player");
            var mood = player.AddComponent<EmotionSystem>();
            Invoke(mood, "Awake");
            player.transform.position = new Vector3(4, 5, 0);
            var stats = player.AddComponent<PlayerStats>();
            Invoke(stats, "Awake");
            Check(SaveSystem.SaveProgress(stats, "VerificationScene", new Vector3(3, 7, 0), new[] { "intro_complete" }),
                "scene progress commits with the player snapshot");
            var progress = SaveSystem.LoadPlayer();
            Check(SaveSystem.HasSave && progress.sceneName == "VerificationScene" && progress.posX == 3 && progress.posY == 7 &&
                progress.flags.Count == 1 && progress.flags[0] == "intro_complete", "scene progress is readable from the unified snapshot");
            var inventory = player.GetComponent<PlayerInventory>();
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.itemId = "verification_item"; item.displayName = "검증 아이템"; item.maxStack = 3;
            Check(inventory != null && inventory.TryAdd(item, 2) && inventory.Count(item.itemId) == 2, "inventory adds a valid stack");
            Check(!inventory.TryAdd(item, 2) && inventory.Count(item.itemId) == 2, "inventory rejects stack overflow atomically");
            Check(inventory.Remove(item.itemId) && inventory.Count(item.itemId) == 1, "inventory removes an item");
            var reloadedInventory = new GameObject("Inventory reload check").AddComponent<PlayerInventory>();
            reloadedInventory.Load(SaveSystem.LoadPlayer());
            Check(reloadedInventory.Count(item.itemId) == 1, "inventory reloads from the unified snapshot");
            UnityEngine.Object.DestroyImmediate(reloadedInventory.gameObject);
            int deaths = 0;
            stats.OnDied += () => deaths++;
            Check(stats.SetCheckpoint(new Vector3(12, 8, 0)), "checkpoint accepted while alive");
            stats.UpgradeAttribute(RpgAttribute.Strength);
            stats.LearnSkill(0);
            int statPoints = stats.StatPoints;
            stats.TakeDamage(10000);
            stats.TakeDamage(10000);
            Check(stats.State == PlayerStats.LifeState.Dead && deaths == 1, "one death event for repeated damage");
            Check(!stats.TrySpendMana(1) && !stats.UpgradeAttribute(RpgAttribute.Vitality), "dead player cannot cast or invest");
            Check(!stats.SetCheckpoint(Vector3.zero), "dead player cannot overwrite checkpoint");
            stats.AddEXP(100);
            Check(stats.HP == 0 && stats.State == PlayerStats.LifeState.Dead, "posthumous level-up cannot revive player");
            Invoke(stats, "Load");
            Check(stats.State == PlayerStats.LifeState.Dead && stats.CheckpointPosition == new Vector3(12, 8, 0), "dead save reload retains retry state and checkpoint");
            Check(stats.Respawn(), "retry succeeds");
            Check(stats.IsAlive && stats.HP == stats.MaxHP && stats.Mana == stats.MaxMana, "retry restores vitals");
            Check(stats.transform.position == new Vector3(12, 8, 0), "retry teleports to checkpoint");
            Check(stats.StatPoints == statPoints + 3 && stats.SkillRanks[0] == 1, "retry preserves growth");
            Check(!stats.Respawn(), "retry is not repeatable while alive");
            stats.TakeDamage(10000);
            Check(stats.HP == stats.MaxHP, "recovery grants immediate protection");

            var manager = new GameObject("Quest verification").AddComponent<QuestManager>();
            Invoke(manager, "Awake");
            // Only synthetic assets participate; no story side effects or LLM is needed.
            var table = (System.Collections.Generic.Dictionary<string, QuestRuntime>)typeof(QuestManager)
                .GetField("table", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager);
            table.Clear();
            var quest = ScriptableObject.CreateInstance<QuestData>();
            quest.questId = "verification_reward";
            quest.objectives = new[] { new QuestObjective { type = ObjectiveType.Kill, targetId = "test", requiredCount = 1 } };
            quest.onComplete.expReward = 50;
            quest.onComplete.emotion = new EmotionDelta(trust: 7f);
            table.Add(quest.questId, new QuestRuntime(quest));
            Invoke(manager, "Start");
            Check(manager.IsSaveReady && manager.StartQuest(quest.questId), "quest starts with unified save ready");
            float beforeEXP = stats.EXP;
            float beforeTrust = mood.Trust;
            string path = Path.Combine(slot, "player_save.json");
            string committed = File.ReadAllText(path);
            SaveSystem.VerificationBeforeCommit = () => throw new IOException("Injected interruption before atomic replace");
            manager.CompleteQuest(quest.questId);
            Check(File.ReadAllText(path) == committed, "failed commit preserves entire previous snapshot");
            var old = SaveSystem.LoadPlayer();
            Check(old.exp == beforeEXP && old.hasEmotions && old.emotions[2] == beforeTrust && old.quests.entries.Single(e => e.questId == quest.questId).state == QuestState.Active,
                "interrupted reward has neither XP nor terminal marker on disk");
            manager.CompleteQuest(quest.questId);
            Check(stats.EXP == beforeEXP + 50, "repeat completion cannot double live reward");
            SaveSystem.VerificationBeforeCommit = null;
            Invoke(stats, "Load");
            Invoke(mood, "Awake");
            QuestSaveSystem.Load(manager);
            Check(stats.EXP == beforeEXP && manager.GetState(quest.questId) == QuestState.Active, "restart returns to same pre-reward snapshot");
            manager.CompleteQuest(quest.questId);
            var saved = SaveSystem.LoadPlayer();
            Check(saved.exp == beforeEXP + 50 && saved.quests.entries.Single(e => e.questId == quest.questId).state == QuestState.Completed,
                "XP and terminal claim committed together");
            Check(saved.hasEmotions && saved.emotions[2] == mood.Trust && saved.emotions[2] == beforeTrust + 7, "quest emotion is part of the same committed snapshot");
            Invoke(stats, "Load"); QuestSaveSystem.Load(manager);
            manager.CompleteQuest(quest.questId);
            Check(stats.EXP == beforeEXP + 50, "reload then duplicate completion pays once");
            stats.Save(); // ensure backup also has the completed state
            File.Delete(path); // isolated GUID test slot only
            Check(SaveSystem.LoadPlayer().exp == stats.EXP, "missing primary recovers backup");
            stats.Save();
            File.WriteAllText(path, "{}");
            Check(SaveSystem.LoadPlayer().quests.entries.Single(e => e.questId == quest.questId).state == QuestState.Completed,
                "corrupt primary recovers matching player and quest backup");
            Check(SaveSystem.SaveGame(stats, manager), "recovery can repair corrupt primary");
            Check(JsonUtility.FromJson<PlayerSaveData>(File.ReadAllText(path + ".bak")).level > 0,
                "repair preserves healthy backup instead of replacing it with corruption");

            // Available auto-start state must resume if the process ended between commit and callbacks.
            var followup = ScriptableObject.CreateInstance<QuestData>();
            followup.questId = "verification_followup"; followup.autoStart = true;
            followup.prerequisiteQuestIds = new[] { quest.questId };
            followup.objectives = new[] { new QuestObjective { type = ObjectiveType.Kill, targetId = "followup", requiredCount = 1 } };
            table.Add(followup.questId, new QuestRuntime(followup) { State = QuestState.Available });
            stats.Save();
            table[followup.questId].State = QuestState.Locked;
            Invoke(manager, "Start");
            Check(manager.GetState(followup.questId) == QuestState.Active, "restart resumes committed auto-start followup");
            followup.onFail.expReward = 500;
            followup.onFail.moodDelta = -3;
            manager.FailQuest(followup.questId);
            var failed = SaveSystem.LoadPlayer();
            Check(failed.level == stats.Level && failed.exp == stats.EXP && failed.quests.entries.Single(e => e.questId == followup.questId).state == QuestState.Failed,
                "multi-level failure reward and terminal state commit together");
            float failedEXP = stats.EXP; int failedLevel = stats.Level;
            manager.DeclineQuest(followup.questId); manager.FailQuest(followup.questId);
            Check(stats.EXP == failedEXP && stats.Level == failedLevel, "failure and decline cannot reward the same quest again");

            var future = SaveSystem.LoadPlayer(); future.snapshotVersion = 99;
            string futureJson = JsonUtility.ToJson(future);
            File.WriteAllText(path, futureJson);
            Check(!QuestSaveSystem.Load(manager), "future snapshot blocks quest fallback to new game");
            Check(!SaveSystem.SaveGame(stats, manager) && File.ReadAllText(path) == futureJson, "future schema cannot be overwritten using older backup");

            // Old split-save migration in a second isolated slot.
            string legacySlot = Path.Combine(output, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(legacySlot);
            SaveSystem.VerificationDirectory = legacySlot;
            var legacy = new PlayerSaveData { level = 2, hp = 0, maxHP = 120, mana = 30, maxMana = 60, exp = 12, maxEXP = 150 };
            File.WriteAllText(Path.Combine(legacySlot, "player_save.json"), JsonUtility.ToJson(legacy));
            var legacyQuests = new QuestSaveData();
            legacyQuests.entries.Add(new QuestSaveEntry { questId = quest.questId, state = QuestState.Completed, progress = new[] { 1 } });
            string legacyQuestJson = JsonUtility.ToJson(legacyQuests);
            File.WriteAllText(Path.Combine(legacySlot, "quest_save.json"), legacyQuestJson);
            Invoke(stats, "Load"); QuestSaveSystem.Load(manager);
            Check(stats.State == PlayerStats.LifeState.Dead && stats.EXP == 12, "legacy dead save remains recoverable without losing growth");
            Check(stats.Respawn(), "legacy dead save retry succeeds");
            Check(SaveSystem.LoadPlayer().snapshotVersion == 3 && SaveSystem.LoadPlayer().quests.entries[0].state == QuestState.Completed,
                "legacy player and quest migrate together");
            Check(File.ReadAllText(Path.Combine(legacySlot, "quest_save.json")) == legacyQuestJson, "migration preserves legacy quest source");
            // Once unified, stale legacy file cannot override the authoritative snapshot.
            File.WriteAllText(Path.Combine(legacySlot, "quest_save.json"), "{}");
            Check(QuestSaveSystem.Load(manager) && manager.IsCompleted(quest.questId), "unified snapshot ignores stale legacy file");

            File.WriteAllText(Path.Combine(legacySlot, "player_save.json"), "{}");
            File.WriteAllText(Path.Combine(legacySlot, "player_save.json.bak"), "{}");
            Check(!SaveSystem.SaveGame(stats, manager), "unrecoverable slot refuses destructive overwrite");
            Check(!SaveSystem.TryLoadPlayer(out _) && !QuestSaveSystem.Load(manager), "corruption is not a new game");
            var choiceData = new StoryChoiceSaveData();
            choiceData.entries.Add(new StoryChoiceEntry { choiceId = "rescue_villager", moodDelta = 8, memoryLine = "구조했다" });
            StoryChoiceManager.Validate(choiceData);
            Check(choiceData.entries[0].choiceId == "rescue_villager", "choice save data validates explicit choice");
            choiceData.entries.Add(new StoryChoiceEntry { choiceId = "rescue_villager" });
            bool rejectedDuplicateChoice = false;
            try { StoryChoiceManager.Validate(choiceData); } catch { rejectedDuplicateChoice = true; }
            Check(rejectedDuplicateChoice, "duplicate choice save is rejected");
            var otherIsland = new QuestSaveData();
            otherIsland.entries.Add(new QuestSaveEntry { questId = "other_island", state = QuestState.Completed, progress = new[] { 1 } });
            var merged = QuestSaveSystem.Capture(manager, otherIsland);
            Check(merged.entries.Any(e => e.questId == "other_island" && e.state == QuestState.Completed), "partial catalog preserves other island progress");
            merged.entries.Single(e => e.questId == "other_island").progress[0] = 2;
            Check(otherIsland.entries[0].progress[0] == 1, "merged snapshot owns independent progress arrays");
            Check(File.ReadAllText(Path.Combine(legacySlot, "player_save.json")) == "{}", "damaged source retained for manual recovery");

            // 2~4지역처럼 StoryChoiceManager·NPC 가 없는 씬에서 저장해도 선택·호감도·감정 수치가 남아야 한다.
            string regionSlot = Path.Combine(output, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(regionSlot);
            SaveSystem.VerificationDirectory = regionSlot;
            Check(SaveSystem.DirectoryPath == regionSlot && MemoryPaths.Root == Path.Combine(regionSlot, "Memory"),
                "verification slot also redirects memory files");
            var choices = new GameObject("Choice verification").AddComponent<StoryChoiceManager>();
            Invoke(choices, "Awake");
            Check(choices.Choose(new StoryChoiceOption { choiceId = HubStoryIds.RescueLeft, objectiveId = HubStoryIds.Rescue, memoryLine = "검증: 두고 떠났다" }),
                "story choice commits");
            var npc = new GameObject("Affinity verification").AddComponent<NPCInteraction>();
            npc.npcName = "검증 NPC";
            Invoke(npc, "Awake");
            Check(npc.Affinity == 50, "affinity starts at default without save entry");
            npc.ChangeAffinity(-15); npc.ChangeAffinity(float.NaN);
            Check(npc.Affinity == 35, "affinity ignores invalid delta");
            Check(SaveSystem.SaveGame(stats, null), "snapshot with choice manager and NPC commits");
            UnityEngine.Object.DestroyImmediate(choices.gameObject);
            UnityEngine.Object.DestroyImmediate(npc.gameObject);
            Check(SaveSystem.SaveGame(stats, null), "snapshot in a scene without choice manager or NPC commits");
            var region = SaveSystem.LoadPlayer();
            Check(region.storyChoices != null && region.storyChoices.entries.Any(e => e.choiceId == HubStoryIds.RescueLeft),
                "story choice survives a save without StoryChoiceManager");
            Check(StoryChoiceManager.Remembers(HubStoryIds.RescueLeft) && !StoryChoiceManager.Remembers(HubStoryIds.Rescue),
                "choice is readable from the file when no manager exists");
            Check(region.npcAffinity != null && region.npcAffinity.Single(e => e.npcName == "검증 NPC").value == 35,
                "affinity survives a save without the NPC");
            var npcAgain = new GameObject("Affinity reload").AddComponent<NPCInteraction>();
            npcAgain.npcName = "검증 NPC";
            Invoke(npcAgain, "Awake");
            Check(npcAgain.Affinity == 35, "affinity reloads by NPC name in another scene");
            UnityEngine.Object.DestroyImmediate(npcAgain.gameObject);
            Check(region.hasEmotions && region.emotions[2] == mood.Trust, "emotions are part of every snapshot");
            float beforeAnger = mood.Anger;
            mood.ApplyRevenge();
            Check(mood.Anger == Mathf.Min(100f, beforeAnger + 10f), "boss revenge raises anger by 10");

            string emotionMigrationSlot = Path.Combine(output, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(emotionMigrationSlot);
            SaveSystem.VerificationDirectory = emotionMigrationSlot;
            region.hasEmotions = false;
            region.emotions = null;
            region.innerEmotions = new InnerEmotionSaveData { version = 1, anger = 21, grief = 32, fear = 43, trust = 54 };
            File.WriteAllText(Path.Combine(emotionMigrationSlot, "player_save.json"), JsonUtility.ToJson(region));
            var migratedEmotions = SaveSystem.LoadPlayer();
            Check(migratedEmotions != null && migratedEmotions.hasEmotions &&
                migratedEmotions.emotions.SequenceEqual(new[] { 21f, 43f, 54f, EmotionRules.StartCalm, 32f }),
                "local four-emotion snapshot migrates into the new emotion system");

            string originalSnapshot = File.ReadAllText(Path.Combine(emotionMigrationSlot, "player_save.json"));
            Check(SaveSystem.SaveToSlot(2, stats, false) && SaveSystem.ActiveSlot == 2,
                "save to empty slot switches active slot only on success");
            Check(File.ReadAllText(Path.Combine(emotionMigrationSlot, "player_save.json")) == originalSnapshot,
                "saving to another slot preserves source snapshot");
            Check(SaveSystem.TryReadSlot(1, out var slotOne, out bool occupiedOne) && occupiedOne &&
                SaveSystem.ActiveSlot == 2 && slotOne != null, "slot inspection preserves active slot");
            Check(!SaveSystem.SaveToSlot(2, stats, false), "occupied slot requires explicit overwrite");
            Check(SaveSystem.SaveToSlot(2, stats, true), "confirmed overwrite commits");
            SaveSystem.VerificationBeforeCommit = () => throw new IOException("injected slot commit failure");
            Check(!SaveSystem.SaveToSlot(3, stats, false) && SaveSystem.ActiveSlot == 2,
                "failed cross-slot commit preserves active slot");
            SaveSystem.VerificationBeforeCommit = null;
            string damagedSlot = Path.Combine(emotionMigrationSlot, "Slot3", "player_save.json");
            File.WriteAllText(damagedSlot, "broken");
            Check(!SaveSystem.SaveToSlot(3, stats, true) && File.ReadAllText(damagedSlot) == "broken" &&
                SaveSystem.ActiveSlot == 2, "unreadable slot is not overwritten");

            string slotTwoBeforeDelete = File.ReadAllText(Path.Combine(emotionMigrationSlot, "Slot2", "player_save.json"));
            foreach (string name in new[] { "player_save.json", "quest_save.json", "npc_memory.zip", "mr_smith_memory.zip" })
                foreach (string suffix in new[] { "", ".bak", ".tmp" })
                    File.WriteAllText(Path.Combine(emotionMigrationSlot, "Slot3", name + suffix), "deletion fixture");
            Check(SaveSystem.HasSlotData(3), "corrupt slot is available for explicit deletion");
            string lockedBackup = Path.Combine(emotionMigrationSlot, "Slot3", "player_save.json.bak");
            using (File.Open(lockedBackup, FileMode.Open, FileAccess.Read, FileShare.None))
                Check(!SaveSystem.TryDeleteSlot(3) && !string.IsNullOrEmpty(SaveSystem.LastError) && File.Exists(damagedSlot),
                    "locked deletion reports failure before removing primary save");
            Check(!SaveSystem.TryDeleteSlot(0) && SaveSystem.ActiveSlot == 2, "invalid delete slot preserves active slot");
            Check(SaveSystem.TryDeleteSlot(3) && !SaveSystem.HasSlotData(3), "explicit deletion clears corrupt save backups temporary files and NPC memories");
            Check(SaveSystem.ActiveSlot == 2 && File.ReadAllText(Path.Combine(emotionMigrationSlot, "Slot2", "player_save.json")) == slotTwoBeforeDelete &&
                File.ReadAllText(Path.Combine(emotionMigrationSlot, "player_save.json")) == originalSnapshot, "deleting one slot preserves other slots and active selection");
            Check(SaveSystem.TryReadSlot(3, out var deletedData, out bool deletedOccupied) && deletedData == null && !deletedOccupied,
                "deleted slot reads as empty without backup resurrection");
            Check(SaveSystem.TryDeleteSlot(1) && File.Exists(Path.Combine(emotionMigrationSlot, "Slot2", "player_save.json")),
                "deleting root slot does not delete nested slots");
            Check(SaveSystem.TryDeleteSlot(2) && SaveSystem.ActiveSlot == 2 && !SaveSystem.HasSlotData(2), "active slot deletion preserves slot number");
            Check(SaveSystem.TryDeleteSlot(3), "deleting an empty slot is harmless");

            File.WriteAllText(Path.Combine(output, "result.txt"), $"PASS: {count} recovery/save assertions\n");
            Debug.Log($"RECOVERY_SAVE_VERIFY_PASS: {count}");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            File.WriteAllText(Path.Combine(output, "result.txt"), "FAIL: " + e);
            // 명령줄 일괄 실행일 때만 실패 코드로 종료한다. 열려 있는 에디터에서 돌리면 에디터를 끄지 않는다.
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
        finally { SaveSystem.VerificationBeforeCommit = null; SaveSystem.VerificationDirectory = null; SaveSystem.SelectSlot(originalSlot); }
    }
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        count++; Debug.Log("RECOVERY_SAVE_CHECK: " + name);
    }
    static void Invoke(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
