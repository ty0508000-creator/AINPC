using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HubStoryVerification
{
    public static void RunRegressions()
    {
        RecoverySaveVerification.Run();
        if(!File.ReadAllText("VerificationResults/RecoverySaveVerification/result.txt").StartsWith("PASS"))return;
        RpgVerification.Run();
        if(!File.ReadAllText("VerificationResults/RpgVerification/result.txt").StartsWith("PASS"))return;
        EditorApplication.Exit(0);
    }
    static int count;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); count++; Debug.Log("[HubStory PASS] " + message); }
    static void Invoke(object target, string name) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target,null);
    static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
    public static void Run()
        => RunBranch(false);
    public static void RunLeft()
        => RunBranch(true);
    static void RunBranch(bool leaveResident)
    {
        string output=Path.GetFullPath("VerificationResults/HubStory"); Directory.CreateDirectory(output);
        SaveSystem.VerificationDirectory=Path.Combine(output,"slot-"+Guid.NewGuid().ToString("N")); count=0;
        try {
            foreach (string sceneName in new[]{GameFlow.FirstStageScene}) {
                var scene=EditorSceneManager.OpenScene(StageBuilder.StagePath(1),OpenSceneMode.Single);
                Check(All<QuestManager>().Length==1,"one quest manager: "+sceneName);
                Check(All<PlayerStats>().Length==1 && All<Player_Attack>().Length==1,"complete playable character: "+sceneName);
                Check(All<StoryConversationUI>().Length==1,"baked story UI: "+sceneName);
                Check(All<SpawnPoint>().Any(s=>s.id==GameFlow.DefaultSpawn),"default arrival: "+sceneName);
                // 사냥터는 같은 씬의 Zone_Hunt1~4. 입구·돌아오는 문·순간이동 대상이 모두 있어야 한다.
                for(int n=1;n<=4;n++) Check(GameObject.Find(HubStoryIds.Zone(n))!=null&&All<SpawnPoint>().Any(s=>s.id==HubStoryIds.HuntSpawn(n))&&All<SpawnPoint>().Any(s=>s.id==HubStoryIds.ReturnSpawn(n)),"hunting zone "+n+" in "+sceneName);
                foreach(var zonePortal in All<ZonePortal>().Where(z=>z.gameObject.activeInHierarchy)) { string spawn=(string)typeof(ZonePortal).GetField("targetSpawn",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(zonePortal); Check(All<SpawnPoint>().Any(s=>s.id==spawn&&s.gameObject.activeInHierarchy),"zone portal target exists: "+spawn); }
                foreach(var portal in All<ScenePortal>()) {
                    string target=(string)typeof(ScenePortal).GetField("targetScene",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(portal);
                    Check(EditorBuildSettings.scenes.Any(s=>s.enabled&&Path.GetFileNameWithoutExtension(s.path)==target),"portal target enabled: "+target);
                }
                var camera=All<Camera>().FirstOrDefault(c=>c.CompareTag("MainCamera"));
                if(camera!=null) {
                    Vector3 position=camera.transform.position; float size=camera.orthographicSize;
                    camera.transform.position=new Vector3(0,0,-10); camera.orthographicSize=32;
                    var texture=new RenderTexture(1200,900,24); camera.targetTexture=texture; camera.Render(); RenderTexture.active=texture;
                    var image=new Texture2D(1200,900,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,1200,900),0,0); image.Apply(); File.WriteAllBytes(Path.Combine(output,sceneName+".png"),image.EncodeToPNG());
                    camera.targetTexture=null; RenderTexture.active=null; UnityEngine.Object.DestroyImmediate(image); UnityEngine.Object.DestroyImmediate(texture);
                    camera.transform.position=position; camera.orthographicSize=size;
                }
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var player=new GameObject("verification player").AddComponent<PlayerStats>(); Invoke(player,"Awake");
            var q=new GameObject("verification quests").AddComponent<QuestManager>();
            typeof(QuestManager).GetField("quests",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(q,AssetDatabase.FindAssets("t:QuestData",new[]{"Assets/Game/Data/HubStory"}).Select(g=>AssetDatabase.LoadAssetAtPath<QuestData>(AssetDatabase.GUIDToAssetPath(g))).ToArray());
            Invoke(q,"Awake"); Invoke(q,"Start"); Check(q.IsSaveReady,"isolated save loads");
            var choice=q.gameObject.AddComponent<StoryChoiceManager>(); Invoke(choice,"Awake"); Invoke(choice,"Start");
            var ui=new GameObject("verification story").AddComponent<StoryConversationUI>(); ui.Bake(ui.transform); Invoke(ui,"Start");
            var elder=new GameObject("elder").AddComponent<HubStoryActor>(); elder.actorId=HubStoryIds.Elder; elder.displayName="현묵"; elder.greeting="검증"; elder.offers=new[]{HubStoryIds.Hunt(1),HubStoryIds.Hunt(4)};
            var hayeon=new GameObject("hayeon").AddComponent<HubStoryActor>(); hayeon.actorId=HubStoryIds.Hayeon; hayeon.displayName="하연"; hayeon.offers=new[]{HubStoryIds.Hunt(2),HubStoryIds.Hunt(3)};
            Check(!q.StartQuest(HubStoryIds.Hunt(1)),"rescue gates village quests");
            OpeningStoryVerification.CompleteOpeningForFixture(q);
            q.ReportReach("hub_village"); Check(q.IsCompleted(HubStoryIds.Arrival),"village follows rescue and handoff");
            Check(elder.Interact(),"elder opens testimony"); ui.Close(); Check(!q.IsCompleted(HubStoryIds.Testimony),"closing dialogue does not report talk");
            elder.Interact(); ui.Confirm(); Check(q.IsCompleted(HubStoryIds.Testimony),"confirmed testimony unlocks hunt");
            for(int n=1;n<=4;n++) {
                var actor=n==1||n==4?elder:hayeon;
                Check(actor.Interact(),"offer opens hunt "+n); ui.Confirm(); Check(q.GetState(HubStoryIds.Hunt(n))==QuestState.Active,"accept hunt "+n);
                actor.Interact(); ui.Confirm(); Check(!q.IsCompleted(HubStoryIds.Hunt(n)),"early return cannot complete hunt "+n);
                q.ReportReach(HubStoryIds.Area(n));
                if(n!=2) { q.ReportKill("wrong_region"); Check(q.Get(HubStoryIds.Hunt(n)).Progress[1]==0,"kills scoped to region "+n); for(int i=0;i<(n==4?5:3);i++)q.ReportKill(HubStoryIds.Monster(n)); }
                if(n==2) for(int i=0;i<3;i++) { var fragment=new GameObject("fragment").AddComponent<HubStoryActor>(); fragment.collectQuest=HubStoryIds.Hunt(2);fragment.collectId="hub_fragment_"+(char)('a'+i);fragment.displayName="파편"; Check(fragment.Interact(),"fragment interaction "+i);ui.Confirm();Check(fragment.Collected()&&!fragment.Interact(),"fragment cannot be collected twice "+i); }
                if(n==3) { var child=new GameObject("child").AddComponent<HubStoryActor>();child.rescueQuest=HubStoryIds.Hunt(3);child.rescueChoice=HubStoryIds.ResidentRescue;child.displayName="다친 피난민";Check(child.Interact(),"rescue interaction");Check(GameObject.Find("Choice · "+HubStoryIds.ResidentLeft)!=null,"leave option offered");GameObject.Find("Choice · "+(leaveResident?HubStoryIds.ResidentLeft:HubStoryIds.ResidentRescue)).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();Check(choice.HasChoice(leaveResident?HubStoryIds.ResidentLeft:HubStoryIds.ResidentRescue)&&!choice.IsChoosing,"rescue choice recorded"); }
                if(n==4)q.ReportReach("hub_enemy_camp");
                Check(!q.IsCompleted(HubStoryIds.Hunt(n)),"objectives require return report "+n);
                actor.Interact();ui.Confirm();Check(q.IsCompleted(HubStoryIds.Hunt(n)),"confirmed report completes hunt "+n);
            }
            Check(SaveSystem.SaveGame(player,q),"unified story snapshot commits");
            var saved=SaveSystem.LoadPlayer();Check(saved.quests.entries.Count(e=>e.questId.StartsWith("hub_")&&e.state==QuestState.Completed)==8,"opening and six village quests persist");
            Check(choice.HasChoice(HubStoryIds.Rescue) && choice.HasChoice(leaveResident ? HubStoryIds.ResidentLeft : HubStoryIds.ResidentRescue), "Soyun rescue and resident choice remain separate");
            var legacy = new QuestSaveData(); legacy.entries.Add(new QuestSaveEntry { questId=HubStoryIds.Hunt(1), state=QuestState.Active, progress=new[]{1,2,0} });
            foreach(string id in new[]{HubStoryIds.OpeningRescue,HubStoryIds.OpeningEscort}) { q.Get(id).State=QuestState.Locked; Array.Clear(q.Get(id).Progress,0,q.Get(id).Progress.Length); }
            float xpBefore=player.EXP; int choiceCount=choice.Capture().entries.Count;
            OpeningStoryRules.RestoreLegacyOpening(q,legacy);
            Check(q.IsCompleted(HubStoryIds.OpeningRescue)&&q.IsCompleted(HubStoryIds.OpeningEscort),"legacy village slot skips new opening");
            Check(player.EXP==xpBefore && choice.Capture().entries.Count==choiceCount,"legacy opening grants no reward and invents no choice");
            var fresh=new QuestSaveData(); q.Get(HubStoryIds.OpeningRescue).State=QuestState.Locked;
            OpeningStoryRules.RestoreLegacyOpening(q,fresh);
            Check(q.GetState(HubStoryIds.OpeningRescue)==QuestState.Locked,"fresh cave slot does not skip rescue");
            var underway=new QuestSaveData(); underway.entries.Add(new QuestSaveEntry {questId=HubStoryIds.OpeningRescue,state=QuestState.Active,progress=new[]{1,1,0,0}});
            OpeningStoryRules.RestoreLegacyOpening(q,underway);
            Check(q.GetState(HubStoryIds.OpeningRescue)==QuestState.Locked,"new opening slot is not treated as legacy village progress");
            File.WriteAllText(Path.Combine(output,leaveResident?"left-result.txt":"result.txt"),"PASS "+count+" checks\n"); Debug.Log("[HubStoryVerification] PASS "+count);
        } finally { Time.timeScale=1;SaveSystem.VerificationDirectory=null;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single); }
    }
}
