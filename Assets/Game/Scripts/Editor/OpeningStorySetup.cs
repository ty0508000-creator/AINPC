using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

/// <summary>원본 씬은 다시 저장하지 않고 작업 사본에서 도입 동선의 변경 블록만 추출한다.</summary>
public static class OpeningStorySetup
{
    public const string Stage = "Assets/Scenes/Main/Stage1.unity";
    public const string Working = "Assets/Scenes/Main/OpeningStoryWorking.unity";
    const string Data = "Assets/Game/Data/HubStory/";
    static readonly HashSet<long> changed = new();
    static void Track(Object obj)
    {
        long id = unchecked((long)GlobalObjectId.GetGlobalObjectIdSlow(obj).targetObjectId);
        if (id != 0) changed.Add(id);
        EditorUtility.SetDirty(obj);
    }
    static T[] All<T>(Scene s) where T : Component => s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();
    static QuestObjective Goal(ObjectiveType type, string id, string text, int count = 1, bool hidden = false)
        => new QuestObjective { type = type, targetId = id, description = text, requiredCount = count, hidden = hidden };
    static QuestData Load(string id) => AssetDatabase.LoadAssetAtPath<QuestData>(Data + id + ".asset");
    static QuestData NewQuest(string id, string title, string prior, string line, params QuestObjective[] goals)
    {
        var q = Load(id);
        if (q == null) { q = ScriptableObject.CreateInstance<QuestData>(); AssetDatabase.CreateAsset(q, Data + id + ".asset"); }
        q.questId = id; q.title = title; q.isMainQuest = true; q.autoStart = true;
        q.prerequisiteQuestIds = string.IsNullOrEmpty(prior) ? Array.Empty<string>() : new[] { prior };
        q.objectives = goals; q.summary = string.Join("\n", goals.Where(g => !g.hidden).Select(g => "· " + g.description));
        q.completeLine = line; q.onComplete = new QuestOutcome { memoryLine = line };
        EditorUtility.SetDirty(q); return q;
    }
    static GameObject At(string name, Vector3 p, Transform parent)
    { var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.position = p; return g; }
    static void TextAt(string text, Vector3 p, Transform parent)
    {
        var label = At(text, p, parent).AddComponent<TextMeshPro>();
        label.font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF"); label.text = text;
        label.fontSize = 3; label.alignment = TextAlignmentOptions.Center; label.color = new Color(.94f, .89f, .72f);
        label.rectTransform.sizeDelta = new Vector2(24, 5); label.GetComponent<MeshRenderer>().sortingOrder = 30000;
    }
    static Tilemap Map(string name, Transform parent, int order)
    {
        var g = At(name, Vector3.zero, parent); var m = g.AddComponent<Tilemap>();
        g.AddComponent<TilemapRenderer>().sortingOrder = order; return m;
    }
    static void Set(Object obj, string name, Object value)
    { var s = new SerializedObject(obj); s.FindProperty(name).objectReferenceValue = value; s.ApplyModifiedPropertiesWithoutUndo(); Track(obj); }
    static void String(Object obj, string name, string value)
    { var s = new SerializedObject(obj); s.FindProperty(name).stringValue = value; s.ApplyModifiedPropertiesWithoutUndo(); Track(obj); }
    static void Float(Object obj, string name, float value)
    { var s = new SerializedObject(obj); s.FindProperty(name).floatValue = value; s.ApplyModifiedPropertiesWithoutUndo(); }

    public static string Prepare()
    {
        if (Application.isPlaying) throw new InvalidOperationException("실행 중인 검증이 끝난 뒤 동선을 제작해야 합니다.");
        if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
            throw new InvalidOperationException("저장하지 않은 씬 변경을 보존해야 합니다.");
        if (File.Exists(Working)) throw new InvalidOperationException("이전 작업 씬이 남아 있습니다.");
        changed.Clear();
        Directory.CreateDirectory("VerificationResults/OpeningStory");
        File.Copy(Stage, "VerificationResults/OpeningStory/Stage1.before.unity", true);
        File.Copy(Stage, Working);
        AssetDatabase.ImportAsset(Working, ImportAssetOptions.ForceSynchronousImport);
        var s = EditorSceneManager.OpenScene(Working, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(s);
        if (s.GetRootGameObjects().Any(g => g.name == HubStoryIds.MountainZone))
            throw new InvalidOperationException("이미 산길 도입이 있습니다.");

        var rescue = NewQuest(HubStoryIds.OpeningRescue, "동굴 밖의 목소리", "", "산길의 요물들을 물리치고 도움을 청하던 소윤을 구했다.",
            Goal(ObjectiveType.Reach, HubStoryIds.MountainArea, "도움을 청하는 목소리를 따라 산길로 가기"),
            Goal(ObjectiveType.Kill, HubStoryIds.MountainEnemy, "소윤을 위협하는 요물 처치", 3),
            Goal(ObjectiveType.Reach, FirstCombatTakeover.SeenFlag, "어둠에게서 몸의 조작권을 되찾기", 1, true),
            Goal(ObjectiveType.Talk, HubStoryIds.Soyun, "소윤의 안전 확인하기 · E"));
        var escort = NewQuest(HubStoryIds.OpeningEscort, "아이와 함께 내려가는 길", rescue.questId,
            "소윤과 산길을 내려와 마을 입구에서 하연에게 무사히 인계했다. 촌장 현묵에게 마을의 사정을 묻기로 했다.",
            Goal(ObjectiveType.Reach, HubStoryIds.VillageGate, "소윤과 함께 산길을 내려가 마을 입구로 가기"),
            Goal(ObjectiveType.Talk, HubStoryIds.Hayeon, "마을 입구의 하연에게 소윤 데려다주기 · E"));
        var arrival = Load(HubStoryIds.Arrival); arrival.prerequisiteQuestIds = new[] { escort.questId };
        arrival.completeLine = "소윤을 하연에게 맡기고 마을 안으로 들어왔다. 현묵에게 이곳의 사정을 물어보자.";
        EditorUtility.SetDirty(arrival);
        var fragment = Load(HubStoryIds.Hunt(2));
        fragment.completeLine = "파편 속에는 불타는 마을과 무너진 피난처의 모습이 남아 있었다. 하연은 그곳에 다른 주민이 남아 있다고 말했다.";
        fragment.onComplete.memoryLine = fragment.completeLine; EditorUtility.SetDirty(fragment);
        var later = Load(HubStoryIds.Hunt(3)); later.title = "불길 뒤에 남은 사람";
        later.startLine = "소윤이가 피난처에 다른 주민도 남아 있다고 했어요. 남서쪽 피난처를 찾아봐 주세요. 다친 분이 있을지도 몰라요.";
        later.completeLine = "피난처의 주민이 본 불도 자연의 불이 아니었다. 누군가 마을의 기억까지 태우고 있었다.";
        later.objectives[2].targetId = HubStoryIds.ResidentRescue; later.objectives[2].description = "다친 주민을 도울지 결정하기";
        later.summary = string.Join("\n", later.objectives.Select(g => "· " + g.description));
        later.onComplete.memoryLine = later.completeLine; EditorUtility.SetDirty(later);
        var hunt = Load(HubStoryIds.Hunt(1));
        hunt.startLine = "소윤을 데려다준 일은 고맙소. 하지만 마을에 불이 났다는 말은…… 북서쪽 숲길에도 요물이 모였으니 길을 열어 주시오.";
        EditorUtility.SetDirty(hunt);
        var qm = All<QuestManager>(s).Single();
        var list = new SerializedObject(qm); var arr = list.FindProperty("quests");
        var old = Enumerable.Range(0, arr.arraySize).Select(i => arr.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        arr.arraySize = old.Length + 2; arr.GetArrayElementAtIndex(0).objectReferenceValue = rescue; arr.GetArrayElementAtIndex(1).objectReferenceValue = escort;
        for (int i = 0; i < old.Length; i++) arr.GetArrayElementAtIndex(i + 2).objectReferenceValue = old[i];
        list.ApplyModifiedPropertiesWithoutUndo(); Track(qm);

        var root = new GameObject(HubStoryIds.MountainZone); SceneManager.MoveGameObjectToScene(root, s);
        var terrain = s.GetRootGameObjects().Single(g => g.name == MapGenVillageSetup.GeometryName);
        var ground = terrain.GetComponentsInChildren<Tilemap>().Single(m => m.name == "Ground");
        var path = terrain.GetComponentsInChildren<Tilemap>().Single(m => m.name == "Path");
        var block = terrain.GetComponentsInChildren<Tilemap>().Single(m => m.name == "Blockers");
        var water = terrain.GetComponentsInChildren<Tilemap>().Single(m => m.name == "Water");
        var groundTile = ground.GetTilesBlock(ground.cellBounds).First(t => t != null);
        var pathTile = path.GetTilesBlock(path.cellBounds).First(t => t != null);
        var defaultSpawn = All<SpawnPoint>(s).First(p => p.id == GameFlow.DefaultSpawn && p.gameObject.activeInHierarchy);
        Vector3 center = defaultSpawn.transform.position;
        var parents = Reachable(ground, block, ground.WorldToCell(center));
        var joinCell = parents.Keys.Where(c => ground.GetCellCenterWorld(c).y > 25 && ground.GetCellCenterWorld(c).y < 60)
            .OrderBy(c => ground.GetCellCenterWorld(c).x).First();
        Vector3 join = ground.GetCellCenterWorld(joinCell);
        Vector3 cave = join + new Vector3(-42, 12, 0), battle = cave + new Vector3(14, -4, 0);
        root.transform.position = battle;
        var grid = At("산길 지형", Vector3.zero, root.transform); grid.AddComponent<Grid>();
        var soil = Map("MountainGround", grid.transform, -8); var trail = Map("MountainTrail", grid.transform, -7);
        var corridor = new HashSet<Vector3Int>();
        int steps = Mathf.CeilToInt(Vector3.Distance(cave, join) * 2);
        for (int i = 0; i <= steps; i++)
        {
            Vector3 p = Vector3.Lerp(cave, join, (float)i / steps);
            for (int x = -5; x <= 5; x++) for (int y = -8; y <= 8; y++)
            {
                var cell = soil.WorldToCell(p) + new Vector3Int(x, y);
                soil.SetTile(cell, groundTile);
                if (Mathf.Abs(y) <= 3) { trail.SetTile(cell, pathTile); corridor.Add(block.WorldToCell(soil.GetCellCenterWorld(cell))); }
            }
        }
        // 연결 부위만 물/충돌을 비운다. 건물은 유지하고 산길에 겹치는 나무·소품만 숨긴다.
        foreach (var cell in corridor) { block.SetTile(cell, null); water.SetTile(cell, null); }
        Track(block); Track(water);
        foreach (var collider in terrain.GetComponentsInChildren<Collider2D>())
        {
            if (collider is TilemapCollider2D || collider is CompositeCollider2D) continue;
            if (!corridor.Contains(block.WorldToCell(collider.transform.position))) continue;
            if (collider.transform.GetComponentsInParent<Transform>().Any(t => t.name == "Buildings"))
                throw new InvalidOperationException("산길이 건물과 겹칩니다.");
            Track(collider.gameObject); collider.gameObject.SetActive(false);
        }
        for (var cell = joinCell; ; cell = parents[cell])
        {
            path.SetTile(cell, pathTile);
            if (parents[cell] == cell) break;
        }
        Track(path);
        // 산길 가장자리의 바위/수목과 물리 경계. 통행 폭은 여섯 칸 이상 확보한다.
        var sampleTree = terrain.GetComponentsInChildren<SpriteRenderer>().FirstOrDefault(r => r.transform.parent != null && r.transform.parent.name == "Trees");
        for (int i = 0; i <= 10; i++)
        {
            var p = Vector3.Lerp(cave, join, i / 10f);
            foreach (int side in new[] { -1, 1 })
            {
                var tree = At("산길 수목", p + Vector3.up * (side * 7), root.transform);
                var r = tree.AddComponent<SpriteRenderer>();
                if (sampleTree != null) { r.sprite = sampleTree.sprite; tree.transform.localScale = sampleTree.transform.lossyScale; }
                r.color = new Color(.66f, .72f, .70f); YSortRenderer.Attach(tree);
                var wall = tree.AddComponent<BoxCollider2D>(); wall.size = new Vector2(5, 2);
            }
        }
        var caveSpawn = All<SpawnPoint>(s).Single(p => p.id == "cave_exit");
        Track(caveSpawn.transform); caveSpawn.transform.position = cave;
        TextAt("동굴 입구", cave + new Vector3(-1, 3), root.transform);
        TextAt("산길 · 도움을 청하는 목소리", battle + Vector3.up * 7, root.transform);
        var checkpoint = At("산길 재도전", cave, root.transform); var box = checkpoint.AddComponent<BoxCollider2D>(); box.isTrigger = true; box.size = new Vector2(5, 7);
        Set(checkpoint.AddComponent<PlayerCheckpoint>(), "respawnPoint", caveSpawn.transform);
        var encounter = At("소윤 구조 현장", battle, root.transform); var region = encounter.AddComponent<BoxCollider2D>(); region.isTrigger = true; region.size = new Vector2(22, 14);
        var entry = encounter.AddComponent<HubAreaEntry>(); entry.areaId = HubStoryIds.MountainArea; entry.entrySpawn = "cave_exit";

        var actors = All<HubStoryActor>(s);
        var soyun = actors.Single(a => a.actorId == HubStoryIds.Soyun);
        Track(soyun.transform.parent);
        var resident = Object.Instantiate(soyun, soyun.transform.parent); resident.name = "다친 피난민";
        resident.transform.localScale *= 1.4f;
        resident.actorId = HubStoryIds.Resident; resident.displayName = "다친 피난민";
        resident.rescueChoice = HubStoryIds.ResidentRescue; resident.greeting = "다리를 다쳐서 피난처를 떠날 수가 없소. 도와주시오.";
        foreach (var t in resident.GetComponentsInChildren<TMP_Text>()) t.text = "다친 피난민 · E";
        foreach (var r in resident.GetComponentsInChildren<SpriteRenderer>()) r.color = new Color(.83f, .74f, .65f);
        var residentChat = resident.GetComponent<NPCInteraction>();
        if (residentChat != null) residentChat.npcName = "다친 피난민";
        if (residentChat != null) { residentChat.personality = "너는 무너진 피난처의 다친 성인 주민이다. 소윤과 다른 사람이다. 다리를 다쳐 도움을 기다리고 있다."; }
        soyun.transform.SetParent(root.transform, true); soyun.transform.position = battle + Vector3.right;
        Track(soyun.transform); Track(soyun); soyun.rescueQuest = soyun.rescueChoice = "";
        soyun.greeting = "검객님 덕분에 돌아왔어요. 하연 언니도 무사해서 다행이에요.";
        var soyunChat = soyun.GetComponent<NPCInteraction>();
        if (soyunChat != null) { Track(soyunChat); soyunChat.personality = "너는 동굴 밖 산길에서 요물에게 쫓기다 검객에게 구조된 아이 소윤이다. 하연을 언니라고 부른다. 검객에게 마을로 가는 길을 알려 주었다."; }
        var elder = actors.Single(a => a.actorId == HubStoryIds.Elder);
        Track(elder); elder.greeting = "소윤을 데려다준 검객이 당신이오? 고맙소. 하지만 불이라니…… 이 마을에 불이 난 적은 없소.";
        var hayeon = actors.Single(a => a.actorId == HubStoryIds.Hayeon);
        Track(hayeon); hayeon.greeting = "소윤을 구해 주신 건 고마워요. 촌장님은 부정하지만 저는 그 불을 분명히 봤어요.";
        Vector3 hayeonHome = hayeon.transform.position;
        var gate = At("마을 입구 · 하연", All<SpawnPoint>(s).Single(p => p.id == HubStoryIds.ReturnSpawn(1)).transform.position, root.transform);
        Track(hayeon.transform); hayeon.transform.position = gate.transform.position + Vector3.right * 2;
        var gateArea = gate.AddComponent<BoxCollider2D>(); gateArea.isTrigger = true; gateArea.size = new Vector2(7, 7);
        var gateEntry = gate.AddComponent<HubAreaEntry>(); gateEntry.areaId = HubStoryIds.VillageGate; gateEntry.entrySpawn = HubStoryIds.ReturnSpawn(1);
        TextAt("마을 입구 · 하연에게 소윤 데려다주기", gate.transform.position + Vector3.up * 3, root.transform);
        var director = root.AddComponent<OpeningStoryDirector>(); director.soyun = soyun; director.hayeon = hayeon;
        director.encounter = encounter.transform; director.gate = gate.transform;
        director.villageSoyun = At("소윤의 마을 자리", hayeonHome + Vector3.down * 2, root.transform).transform;
        director.villageHayeon = At("하연의 마을 자리", hayeonHome, root.transform).transform;
        var barrier = At("소윤을 먼저 구한다", battle + Vector3.right * 11, root.transform).AddComponent<BoxCollider2D>();
        barrier.size = new Vector2(1, 14); director.rescueBarrier = barrier;
        var area = At("산길 요물", battle, root.transform).AddComponent<MonsterSpawnArea>(); area.enabled = false;
        var forest = All<MonsterSpawnArea>(s).First(a => a.gameObject.activeInHierarchy && a.Data != null && a.Data.MonsterName == HubStoryIds.Monster(1));
        var forestSettings = new SerializedObject(forest);
        Set(area, "monsterPrefab", forestSettings.FindProperty("monsterPrefab").objectReferenceValue);
        var monster = Object.Instantiate(forest.Data); monster.name = "OpeningMountainEnemy";
        String(monster, "monsterName", HubStoryIds.MountainEnemy);
        Float(monster, "maxHP", 28f); Float(monster, "aggroRange", 8f);
        AssetDatabase.CreateAsset(monster, Data + "OpeningMountainEnemy.asset"); Set(area, "monsterData", monster);
        var points = new[] { new Vector3(0, -1), new Vector3(3, -3), new Vector3(6, 0) };
        var areaSettings = new SerializedObject(area); var spawnPoints = areaSettings.FindProperty("spawnPoints"); spawnPoints.arraySize = points.Length;
        for (int i = 0; i < points.Length; i++) spawnPoints.GetArrayElementAtIndex(i).objectReferenceValue = At("산길 요물 " + i, battle + points[i], area.transform).AddComponent<MonsterSpawnPoint>();
        areaSettings.FindProperty("spawnInterval").floatValue = 12; areaSettings.ApplyModifiedPropertiesWithoutUndo(); director.enemies = area;
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(s);
        // 원래 씬의 개체 중 이 도구가 실제 수정한 것만 병합한다.
        File.WriteAllLines("VerificationResults/OpeningStory/changed-ids.txt", changed.Select(id => id.ToString()));
        EditorSceneManager.CloseScene(s, true);
        return "산길 출구=" + cave + ", 구조 현장=" + battle + ", 마을 연결=" + join + ", 기존 변경 블록=" + changed.Count;
    }

    static Dictionary<Vector3Int, Vector3Int> Reachable(Tilemap ground, Tilemap block, Vector3Int start)
    {
        bool Clear(Vector3Int c)
        {
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            { var p = c + new Vector3Int(x, y); if (!ground.HasTile(p) || block.HasTile(p)) return false; }
            return true;
        }
        var parents = new Dictionary<Vector3Int, Vector3Int> { [start] = start }; var queue = new Queue<Vector3Int>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down })
            { var next = c + d; if (parents.ContainsKey(next) || !Clear(next)) continue; parents[next] = c; queue.Enqueue(next); }
        }
        return parents;
    }
}
