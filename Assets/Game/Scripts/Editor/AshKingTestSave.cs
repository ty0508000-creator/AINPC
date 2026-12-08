using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Starts an armed boss practice session with a fresh isolated snapshot.</summary>
[InitializeOnLoad]
public static class AshKingTestSave
{
    const string Menu = "Tools/AINPC/재의 왕 테스트 바로 시작";
    const string Session = "AINPC.AshKingTestSave.Path";
    const string Arena = "Assets/Scenes/Main/AshKingArena.unity";

    static AshKingTestSave()
    {
        string path = SessionState.GetString(Session, "");
        if (path.Length != 0) SaveSystem.VerificationDirectory = path;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            string practicePath = SessionState.GetString(Session, "");
            if (practicePath.Length == 0) return;
            if (SaveSystem.VerificationDirectory == practicePath) SaveSystem.VerificationDirectory = null;
            SaveSystem.SelectSlot(SessionState.GetInt(Session + ".Slot", 1));
            SessionState.EraseString(Session);
        };
    }

    [MenuItem(Menu, true)]
    static bool CanStart() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        string.IsNullOrEmpty(SaveSystem.VerificationDirectory);

    [MenuItem(Menu)]
    public static void Run()
    {
        if (!CanStart() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string directory = CreateSnapshot();
        EditorSceneManager.OpenScene(Arena);
        SessionState.SetInt(Session + ".Slot", SaveSystem.ActiveSlot);
        SessionState.SetString(Session, directory);
        SaveSystem.VerificationDirectory = directory;
        SaveSystem.SelectSlot(1);
        EditorApplication.EnterPlaymode();
    }

    public static string CreateSnapshot()
    {
        var spawn = new Vector3(0f, -15f, 0f);
        var data = new PlayerSaveData
        {
            hasProgress = true, sceneName = Arena, posX = spawn.x, posY = spawn.y,
            hasCheckpoint = true, checkpointScene = Arena, checkpointPosition = spawn,
            flags = new List<string> { GameFlow.TutorialClearedFlag, FirstCombatTakeover.SeenFlag },
            level = 4, hp = 220, maxHP = 220, mana = 80, maxMana = 80, maxEXP = 150,
            snapshotVersion = 3, revision = 1, progressionVersion = 1,
            attributeRanks = new[] { 5, 6, 3, 0 },
            skillRanks = new[] { 2, 1, 0, 1, 0, 0, 1, 0, 0, 0 },
            quests = new QuestSaveData(),
            inventory = Array.Empty<InventorySaveEntry>(),
            equipped = new[]
            {
                new InventorySaveEntry { itemId = "cave_sword", displayName = "낡은 검", quantity = 1, slotIndex = -1, options = Array.Empty<ItemOption>() },
                new InventorySaveEntry { itemId = "", slotIndex = -1, options = Array.Empty<ItemOption>() },
                new InventorySaveEntry { itemId = "", slotIndex = -1, options = Array.Empty<ItemOption>() }
            }
        };
        foreach (string id in new[] { HubStoryIds.OpeningRescue, HubStoryIds.OpeningEscort, HubStoryIds.Arrival,
            HubStoryIds.Testimony, HubStoryIds.Hunt(1), HubStoryIds.Hunt(2), HubStoryIds.Hunt(3),
            HubStoryIds.Hunt(4), HubStoryIds.Boss, HubStoryIds.Ending })
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestData>($"Assets/Game/Data/HubStory/{id}.asset");
            if (quest == null) throw new InvalidOperationException("테스트 의뢰 에셋을 찾을 수 없습니다: " + id);
            var state = id == HubStoryIds.Boss ? QuestState.Active :
                id == HubStoryIds.Ending ? QuestState.Locked : QuestState.Completed;
            var progress = new int[quest.objectives.Length];
            if (state == QuestState.Completed)
                for (int i = 0; i < progress.Length; i++) progress[i] = quest.objectives[i].requiredCount;
            data.quests.entries.Add(new QuestSaveEntry { questId = id, state = state, progress = progress });
        }
        string directory = Path.GetFullPath(Path.Combine("VerificationResults", "AshKingPractice", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "player_save.json"), JsonUtility.ToJson(data, true));
        return directory;
    }
}
