using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Isolated checks without re-saving or replacing the user's open scene.</summary>
public static class WeaponQuestVerification
{
    public static string Run()
    {
        string previous = SaveSystem.VerificationDirectory;
        var previousDatabase = ItemDatabase.Instance;
        ItemDatabase.Instance = Resources.Load<ItemDatabase>("ItemDatabase");
        string output = Path.GetFullPath("VerificationResults/WeaponQuest");
        Directory.CreateDirectory(output);
        SaveSystem.VerificationDirectory = Path.Combine(output, Guid.NewGuid().ToString("N"));
        GameObject player = null;
        int checks = 0;
        string result;
        try
        {
            void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; }
            player = new GameObject("Weapon gate verification");
            var inventory = player.AddComponent<PlayerInventory>(); inventory.Load(null);
            var attack = player.AddComponent<Player_Attack>();
            Check(!attack.HasWeapon, "new game starts without a weapon");
            Invoke(attack, "NormalAttack");
            attack.ForceAttack(Vector2.right); attack.ForceDash(Vector2.right, 3);
            Check((float)Field(attack, "lastAttackTime") == -99f, "normal and AI attack blocked without consuming cooldown");
            Check((float)Field(attack, "lastDashTime") == -99f && !attack.IsInvincible, "AI dash blocked without invulnerability");
            var sword = ItemDatabase.Instance.Find("cave_sword");
            Check(sword != null && inventory.TryAdd(sword), "real starter sword added");
            Check(!attack.HasWeapon, "carrying but not equipping does not unlock attack");
            int slot = inventory.Items[0].slotIndex;
            Check(inventory.Equip(slot) && attack.HasWeapon, "equipping starter sword unlocks attack");
            var saved = inventory.CaptureEquipped();
            Check(saved[0].itemId == "cave_sword", "weapon state uses existing equipment save");
            var data = new PlayerSaveData { inventory = inventory.Capture(), equipped = saved };
            inventory.Load(data);
            Check(attack.HasWeapon, "equipment reload preserves attack permission");

            // Stage1 is intentionally read-only. All guidance is derived from existing scene references.
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Stage1")
            {
                for (int n = 1; n <= 4; n++)
                {
                    var definition = AssetDatabase.LoadAssetAtPath<QuestData>($"Assets/Game/Data/HubStory/hub_hunt_{n}.asset");
                    var quest = new QuestRuntime(definition);
                    Check(QuestNavigationHUD.TryResolve(quest, Vector2.zero, out var target, out _) && target != null, $"hunt {n} arrival target");
                    for (int step = 1; step < quest.Progress.Length; step++)
                    {
                        quest.Progress[step - 1] = definition.objectives[step - 1].requiredCount;
                        Check(QuestNavigationHUD.TryResolve(quest, Vector2.zero, out target, out _) && target != null, $"hunt {n} objective {step} target");
                    }
                    for (int i = 0; i < quest.Progress.Length - 1; i++) quest.Progress[i] = definition.objectives[i].requiredCount;
                    Check(QuestNavigationHUD.TryResolve(quest, Vector2.zero, out target, out _) && target != null && target.GetComponent<HubStoryActor>() != null, $"hunt {n} report switches to NPC");
                }
                Check(UnityEngine.Object.FindFirstObjectByType<InventoryWindow>(FindObjectsInactive.Include) != null, "Stage1 inventory window exists");
            }
            result = $"PASS {checks} checks";
        }
        catch (Exception e) { result = $"FAIL after {checks}: {e}"; }
        finally
        {
            if (player != null) UnityEngine.Object.DestroyImmediate(player);
            SaveSystem.VerificationDirectory = previous;
            ItemDatabase.Instance = previousDatabase;
        }
        File.WriteAllText(Path.Combine(output, "result.txt"), result);
        return result;
    }

    static object Field(object obj, string name) => obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(obj);
    static void Invoke(object obj, string name) => obj.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(obj, null);
}
