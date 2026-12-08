using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>Single-file player/quest snapshot; legacy files are read, never removed by migration.</summary>
public static class SaveSystem
{
#if UNITY_EDITOR
    public static string VerificationDirectory;
    public static Action VerificationBeforeCommit;
#endif
    public static string LastError { get; private set; }
    public static event Action<string> OnSaveFailed;
    public const int SlotCount = 3;
    public static int ActiveSlot { get; private set; } = 1;
    /// <summary>
    /// 세이브·기억(Memory)·기록 CSV 가 놓이는 폴더. 에디터에서 "테스트 세이브로 플레이" 를 켜면
    /// 실제 세이브를 복사한 사본 폴더를 쓴다(TestSaveMode). 자동 검증의 VerificationDirectory 가 가장 먼저다.
    /// </summary>
    static string RootDirectory
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(VerificationDirectory)) return VerificationDirectory;
            if (UnityEditor.EditorPrefs.GetBool(TestSavePref)) return TestSaveDirectory;
#endif
            return Application.persistentDataPath;
        }
    }
    public static string DirectoryPath => ActiveSlot == 1 ? RootDirectory : Path.Combine(RootDirectory, "Slot" + ActiveSlot);

    static string SlotDirectory(int slot)
    {
        if (slot < 1 || slot > SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        return slot == 1 ? RootDirectory : Path.Combine(RootDirectory, "Slot" + slot);
    }

    static IEnumerable<string> SlotFiles(int slot)
    {
        string directory = SlotDirectory(slot);
        // 로그와 다른 칸의 폴더는 보존한다. 백업부터 지워 삭제한 기록이 복구되지 않게 한다.
        foreach (string suffix in new[] { ".tmp", ".bak", "" })
            foreach (string name in new[] { "player_save.json", "quest_save.json", "npc_memory.zip", "mr_smith_memory.zip" })
                yield return Path.Combine(directory, name + suffix);
    }

    public static bool HasSlotData(int slot)
    {
        foreach (string path in SlotFiles(slot))
            if (File.Exists(path)) return true;
        return false;
    }

    /// <summary>명시적으로 확인한 한 칸만 삭제한다. 현재 자동 저장 칸은 바꾸지 않는다.</summary>
    public static bool TryDeleteSlot(int slot)
    {
        try
        {
            // 잠긴 파일 때문에 중간에 멈추는 흔한 경우는 삭제 전에 감지한다.
            // 여러 파일 삭제가 원자적이지는 않으므로 실제 삭제 오류도 아래에서 보고한다.
            foreach (string path in SlotFiles(slot))
            {
                if (!File.Exists(path)) continue;
                if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
                    throw new IOException("읽기 전용 기록 파일을 삭제할 수 없습니다.");
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) { }
            }
            foreach (string path in SlotFiles(slot))
                if (File.Exists(path)) File.Delete(path);
            LastError = null;
            return true;
        }
        catch (Exception e)
        {
            LastError = e.Message;
            Debug.LogWarning("[SaveSystem] 기록 삭제 실패: " + LastError);
            return false;
        }
    }

    public static void SelectSlot(int slot)
    {
        if (slot < 1 || slot > SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
        ActiveSlot = slot;
    }

    public static bool TryReadSlot(int slot, out PlayerSaveData data, out bool occupied)
    {
        int original = ActiveSlot;
        try
        {
            SelectSlot(slot);
            occupied = File.Exists(SavePath) || File.Exists(SavePath + ".bak");
            return TryLoadPlayer(out data);
        }
        finally { SelectSlot(original); }
    }

    public static bool SaveToSlot(int slot, PlayerStats stats, bool overwrite)
    {
        if (stats == null) return false;
        if (!TryReadSlot(slot, out _, out bool occupied)) return false;
        if (occupied && !overwrite) return false;
        if (!TryLoadPlayer(out var source)) return false;
        int original = ActiveSlot;
        SelectSlot(slot);
        bool saved = SaveGame(stats, QuestManager.Instance, null, Vector3.zero, null, source, true);
        if (!saved) SelectSlot(original);
        return saved;
    }
#if UNITY_EDITOR
    public const string TestSavePref = "AINPC.PlayWithTestSave";
    public static string TestSaveDirectory => Path.Combine(Application.persistentDataPath, "EditorTestSave");
#endif
    static string SavePath => Path.Combine(DirectoryPath, "player_save.json");

    public static bool HasSave
    {
        get
        {
            if (!TryLoadPlayer(out var data) || data == null)
                return false;

            return (data.hasProgress && !string.IsNullOrEmpty(data.sceneName)) ||
                   (data.hasCheckpoint && !string.IsNullOrEmpty(data.checkpointScene));
        }
    }

    public static void SavePlayer(PlayerStats stats) => SaveGame(stats, QuestManager.Instance);

    public static bool SaveGame(PlayerStats stats, QuestManager manager = null)
        => SaveGame(stats, manager, null, Vector3.zero, null);

    public static bool SaveProgress(PlayerStats stats, string sceneName, Vector3 position, IEnumerable<string> flags)
    {
        if (string.IsNullOrEmpty(sceneName) || !Finite(position.x) || !Finite(position.y))
            return false;

        return SaveGame(stats, QuestManager.Instance, sceneName, position, flags);
    }

    static bool SaveGame(PlayerStats stats, QuestManager manager, string sceneName, Vector3 position, IEnumerable<string> flags,
                         PlayerSaveData source = null, bool savingToSlot = false)
    {
        try
        {
            // Refuse to overwrite an unreadable slot with a new-game default.
            var target = ReadExisting();
            var previous = savingToSlot ? source : target;
            var data = stats != null ? Capture(stats) : previous;
            if (data == null) throw new InvalidOperationException("플레이어 준비 전에는 통합 저장할 수 없습니다.");
            if (data.flags == null) data.flags = previous?.flags;
            // 2~4지역처럼 StoryChoiceManager 가 없는 씬에서 저장해도 이전 선택을 지우지 않는다.
            if (data.storyChoices == null) data.storyChoices = previous?.storyChoices;
            data.npcAffinity = NPCInteraction.CaptureAffinity(previous?.npcAffinity);
            data.quests = manager != null && manager.IsSaveReady
                ? QuestSaveSystem.Capture(manager, previous?.quests ?? QuestSaveSystem.ReadLegacy())
                : previous?.quests ?? QuestSaveSystem.ReadLegacy();
            if (!string.IsNullOrEmpty(sceneName))
            {
                data.hasProgress = true;
                data.sceneName = sceneName;
                data.posX = position.x;
                data.posY = position.y;
                data.flags = CopyFlags(flags);
            }
            data.snapshotVersion = 3;
            data.revision = checked((target?.revision ?? 0) + 1);
            Validate(data);
            Directory.CreateDirectory(DirectoryPath);
            string temporary = SavePath + ".tmp";
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            // Verify what was actually written before replacing the committed snapshot.
            ReadValidated(temporary);
#if UNITY_EDITOR
            VerificationBeforeCommit?.Invoke();
#endif
            if (File.Exists(SavePath))
            {
                // An invalid primary must never replace a healthy recovery backup.
                bool primaryValid;
                try { ReadValidated(SavePath); primaryValid = true; }
                catch { primaryValid = false; }
                if (primaryValid)
                    File.Replace(temporary, SavePath, SavePath + ".bak");
                else
                {
                    // File.Replace with a null backup is not supported consistently on Windows.
                    // The known-good .bak remains untouched while an already invalid primary is repaired.
                    File.Delete(SavePath);
                    File.Move(temporary, SavePath);
                }
            }
            else File.Move(temporary, SavePath);
            LastError = null;
            return true;
        }
        catch (Exception e)
        {
            LastError = e.Message;
            Debug.LogWarning("[SaveSystem] 저장 실패 (기존 저장 유지): " + LastError);
            OnSaveFailed?.Invoke(LastError);
            return false;
        }
    }

    static PlayerSaveData Capture(PlayerStats stats) => new PlayerSaveData
    {
        hasProgress = true, sceneName = stats.gameObject.scene.path,
        posX = stats.transform.position.x, posY = stats.transform.position.y,
        flags = UnityEngine.Object.FindFirstObjectByType<GameFlow>()?.FlagList(),
        level = stats.Level, hp = stats.HP, maxHP = stats.BaseMaxHP,
        mana = stats.Mana, maxMana = stats.BaseMaxMana, exp = stats.EXP, maxEXP = stats.MaxEXP,
        progressionVersion = 1, statPoints = stats.StatPoints, skillPoints = stats.SkillPoints,
        attributeRanks = (int[])stats.AttributeRanks.Clone(), skillRanks = (int[])stats.SkillRanks.Clone(),
        hasCheckpoint = true, checkpointScene = stats.CheckpointScene,
        checkpointPosition = stats.CheckpointPosition,
        hasEmotions = stats.GetComponent<EmotionSystem>() != null,
        emotions = stats.GetComponent<EmotionSystem>() != null ? stats.GetComponent<EmotionSystem>().Capture() : null,
        storyChoices = StoryChoiceManager.Instance != null ? StoryChoiceManager.Instance.Capture() : null,
        inventory = stats.GetComponent<PlayerInventory>() != null
            ? stats.GetComponent<PlayerInventory>().Capture()
            : Array.Empty<InventorySaveEntry>(),
        equipped = stats.GetComponent<PlayerInventory>() != null ? stats.GetComponent<PlayerInventory>().CaptureEquipped() : null
    };

    static List<string> CopyFlags(IEnumerable<string> source)
    {
        if (source == null)
            return new List<string>();

        var copied = new List<string>();
        foreach (string flag in source)
            if (!string.IsNullOrEmpty(flag))
                copied.Add(flag);
        return copied;
    }

    public static PlayerSaveData LoadPlayer()
    {
        TryLoadPlayer(out var data);
        return data;
    }

    // A missing slot is a successful read with null data; corruption is a failure.
    public static bool TryLoadPlayer(out PlayerSaveData data)
    {
        data = null;
        try { data = ReadExisting(); LastError = null; return true; }
        catch (Exception e)
        {
            LastError = e.Message;
            Debug.LogWarning("[SaveSystem] 저장 복구 실패 (원본 보존): " + LastError);
            return false;
        }
    }

    static PlayerSaveData ReadExisting()
    {
        bool primary = File.Exists(SavePath), backup = File.Exists(SavePath + ".bak");
        if (!primary && !backup) return null;
        try { if (primary) return ReadValidated(SavePath); }
        catch (NotSupportedException) { throw; }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] 주 저장 손상, 백업 확인: " + e.Message); }
        if (backup) return ReadValidated(SavePath + ".bak");
        throw new InvalidDataException("주 저장을 읽을 수 없고 복구 백업이 없습니다.");
    }

    static PlayerSaveData ReadValidated(string path)
    {
        var data = JsonUtility.FromJson<PlayerSaveData>(File.ReadAllText(path));
        Validate(data);
        return data;
    }

    static void Validate(PlayerSaveData data)
    {
        if (data != null && data.snapshotVersion > 3)
            throw new NotSupportedException("더 최신 버전의 저장입니다. 덮어쓰지 않습니다.");
        if (data == null || data.level < 1 || !Positive(data.maxHP) || !Positive(data.maxMana) ||
            !Positive(data.maxEXP) || !Finite(data.hp) || !Finite(data.mana) || !Finite(data.exp) ||
            data.snapshotVersion < 0 || data.snapshotVersion > 3 || data.revision < 0)
            throw new InvalidDataException("유효하지 않거나 지원하지 않는 저장 데이터");
        if (data.hasCheckpoint && (!Finite(data.checkpointPosition.x) || !Finite(data.checkpointPosition.y) || !Finite(data.checkpointPosition.z)))
            throw new InvalidDataException("체크포인트 좌표 오류");
        if (data.hasMood && (!Finite(data.mood) || data.mood < 0f || data.mood > 100f))
            throw new InvalidDataException("Mood 저장값 오류");
        if (data.hasEmotions && (data.emotions == null || data.emotions.Length != 5 ||
                                 Array.Exists(data.emotions, v => !Finite(v) || v < 0f || v > 100f)))
            throw new InvalidDataException("감정 저장값 오류");
        if (!data.hasEmotions && data.innerEmotions is { version: > 0 } legacy)
        {
            if (legacy.version > 1)
                throw new NotSupportedException("더 최신 버전의 감정 저장입니다. 덮어쓰지 않습니다.");
            if (Array.Exists(new[] { legacy.anger, legacy.fear, legacy.trust, legacy.grief },
                             v => !Finite(v) || v < 0f || v > 100f))
                throw new InvalidDataException("이전 감정 저장값 오류");

            data.emotions = new[] { legacy.anger, legacy.fear, legacy.trust, EmotionRules.StartCalm, legacy.grief };
            data.hasEmotions = true;
        }
        if (data.snapshotVersion >= 1) QuestSaveSystem.Validate(data.quests);
        StoryChoiceManager.Validate(data.storyChoices);
        if (data.snapshotVersion >= 2) PlayerInventory.Validate(data.inventory, data.equipped);
        if (data.hasProgress && (!Finite(data.posX) || !Finite(data.posY)))
            throw new InvalidDataException("씬 진행 저장값 오류");
    }
    static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    static bool Positive(float value) => Finite(value) && value > 0f;

    // Explicit reset API only. Reset both halves together; remove backups to prevent resurrection.
    public static void DeleteSave()
    {
        foreach (string name in new[] { "player_save.json", "quest_save.json" })
            foreach (string suffix in new[] { "", ".bak", ".tmp" })
            {
                string path = Path.Combine(DirectoryPath, name + suffix);
                if (File.Exists(path)) File.Delete(path);
            }
    }
}
