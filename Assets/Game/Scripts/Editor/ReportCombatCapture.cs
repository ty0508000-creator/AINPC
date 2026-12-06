using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Report-only fixture. Does not save scenes, alter prefab assets, or use player saves.
[InitializeOnLoad]
public static class ReportCombatCapture
{
    const string Pending="ReportCombatCapture.Pending";
    static readonly string Dir=Path.GetFullPath("VerificationResults/ReportCombatCapture");
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static PlayerStats player;
    static AIController ai;
    static EmotionSystem mood;
    static MonsterBase enemy;
    static Camera camera;
    static TextMeshProUGUI label;
    static int trial, phase;
    static float began;
    static readonly List<Vector3> path=new List<Vector3>();
    static LineRenderer trail;
    static readonly List<string> rows=new List<string>();
    static ReportCombatCapture()
    {
        EditorApplication.playModeStateChanged+=Changed;
        if(SessionState.GetBool(Pending,false)) SaveSystem.VerificationDirectory=Path.Combine(Dir,"Saves");
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    static void SuppressModelBoot()
    {
        if(!SessionState.GetBool(Pending,false))return;
        SaveSystem.VerificationDirectory=Path.Combine(Dir,"Saves");
        // Establish the service sentinel before its normal prefab bootstrap; no model is needed here.
        new GameObject("Report fixture no LLM").AddComponent<LLMServices>();
    }
    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        SessionState.SetBool(Pending,true);
        SaveSystem.VerificationDirectory=Path.Combine(Dir,"Saves");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            Application.runInBackground=true;Time.timeScale=1;UnityEngine.Random.InitState(42);
            camera=new GameObject("Report camera").AddComponent<Camera>();camera.tag="MainCamera";
            camera.orthographic=true;camera.orthographicSize=5;
            camera.transform.position=new Vector3(0,0,-10);camera.backgroundColor=new Color(.14f,.21f,.19f);
            camera.clearFlags=CameraClearFlags.SolidColor;
            var canvas=new GameObject("Report capture labels").AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var scaler=canvas.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1440,900);
            var go=new GameObject("Measured state",typeof(RectTransform));go.transform.SetParent(canvas.transform,false);
            label=go.AddComponent<TextMeshProUGUI>();label.font=Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
            label.fontSize=27;label.color=Color.white;label.alignment=TextAlignmentOptions.TopLeft;
            var rt=label.rectTransform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=new Vector2(40,30);rt.offsetMax=new Vector2(-40,-30);
            rows.Clear();rows.Add("style,time,player_x,player_y,enemy_x,enemy_y,distance,hp,attacks,dashes,retreats");
            trial=phase=0;Begin();EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending,false);SaveSystem.VerificationDirectory=null;EditorApplication.Exit(0);
        }
    }
    static void Set(object o,string key,object val)=>o.GetType().GetField(key,Flags).SetValue(o,val);
    static void Begin()
    {
        SaveSystem.VerificationDirectory=Path.Combine(Dir,"Saves-"+Guid.NewGuid().ToString("N"));
        ItemDatabase.Instance=ScriptableObject.CreateInstance<ItemDatabase>();
        ItemDatabase.Instance.hideFlags=HideFlags.HideAndDontSave;
        UnityEngine.Random.InitState(42);
        var data=Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/Game/Data/HubStory/Enemy3.asset"));
        Set(data,"expReward",0f);Set(data,"dropTier",0);
        var choices=new GameObject("Fixture choice").AddComponent<StoryChoiceManager>();
        choices.enabled=false;
        var map=(Dictionary<string,StoryChoiceEntry>)typeof(StoryChoiceManager).GetField("choices",Flags).GetValue(choices);
        string choice=trial==0?HubStoryIds.Rescue:HubStoryIds.RescueLeft;
        map[choice]=new StoryChoiceEntry{choiceId=choice};
        var p=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"),Vector3.zero,Quaternion.identity);
        p.name="Report Player";
        foreach(var c in p.GetComponents<MonoBehaviour>())
            if(c is InnerVoiceManager || c is RpgUI || c is RpgSkillController || c is MemoryManager || c.GetType().Namespace=="LLMUnity")c.enabled=false;
        player=p.GetComponent<PlayerStats>();player.BaseMaxHP=100;
        ai=p.GetComponent<AIController>();mood=p.GetComponent<EmotionSystem>();
        Set(ai,"enemyLayer",(LayerMask)(1<<6));Set(mood,"enemyLayer",(LayerMask)(1<<6));
        Set(p.GetComponent<Player_Attack>(),"enemyLayer",(LayerMask)(1<<6));
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/RegionalEnemies/Stage1_Skeleton.prefab");
        enemy=Object.Instantiate(prefab,new Vector3(3.5f,0,0),Quaternion.identity).GetComponent<MonsterBase>();enemy.Initialize(data,null);
        trail=new GameObject("Actual player path").AddComponent<LineRenderer>();trail.positionCount=0;
        trail.startWidth=trail.endWidth=.045f;trail.material=new Material(Shader.Find("Sprites/Default"));
        trail.startColor=trail.endColor=trial==0?new Color(.3f,.9f,.8f):new Color(1,.7f,.2f);
        trail.sortingOrder=100;path.Clear();phase=0;began=Time.time;
    }
    static void Tick()
    {
        try
        {
            if(player==null)return;
            if(phase==0 && Time.time-began>.65f)
            {
                player.GetComponent<Rigidbody2D>().position=Vector2.zero;
                player.transform.position=Vector3.zero;
                enemy.GetComponent<Rigidbody2D>().position=new Vector2(3.5f,0);
                enemy.transform.position=new Vector3(3.5f,0,0);
                enemy.Initialize(enemy.Data,null);
                Physics2D.SyncTransforms();
                typeof(PlayerStats).GetProperty("HP").GetSetMethod(true).Invoke(player,new object[]{player.MaxHP*.4f});
                mood.SetAll(trial==0?20f:85f,trial==0?85f:20f,30f,50f,40f);began=Time.time;phase=1;
            }
            if(phase==0)return;
            Vector3 pos=player.transform.position;pos.z=-.1f;
            if(path.Count==0 || Vector3.Distance(pos,path[path.Count-1])>.04f){path.Add(pos);trail.positionCount=path.Count;trail.SetPositions(path.ToArray());}
            float elapsed=Time.time-began;
            if(phase==1 && elapsed>=.02f){Capture("start",elapsed);phase=2;}
            if(phase==2 && elapsed>=.65f)
            {
                Capture("reaction",elapsed);
                foreach(var m in Object.FindObjectsByType<MonsterBase>(FindObjectsSortMode.None))Object.DestroyImmediate(m.gameObject);
                Object.DestroyImmediate(player.gameObject);Object.DestroyImmediate(StoryChoiceManager.Instance.gameObject);
                Object.DestroyImmediate(trail.material);Object.DestroyImmediate(trail.gameObject);
                trial++;
                if(trial<2)Begin();else
                {
                    File.WriteAllLines(Path.Combine(Dir,"measurements.csv"),rows);
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();
                }
            }
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Dir,"error.txt"),e.ToString());EditorApplication.Exit(1);}
    }
    static void Capture(string suffix,float elapsed)
    {
        float d=Vector2.Distance(player.transform.position,enemy.transform.position);
        int attacks=(int)typeof(AIController).GetField("sessionAttacks",Flags).GetValue(ai);
        int dashes=(int)typeof(AIController).GetField("sessionDashes",Flags).GetValue(ai);
        int retreats=(int)typeof(AIController).GetField("sessionRetreats",Flags).GetValue(ai);
        string style=trial==0?"보호형 구조 선택":"공격형 외면 선택";
        label.text=$"동일 조건 실제 실행 | {style}\n시작 HP 40% · 분노/두려움 성향 고정 · 동일 해골 1마리 · 시작 거리 3.5\n경과 {elapsed:F2}초  현재 거리 {d:F2}  HP {player.HP:F0}/{player.MaxHP:F0}\n공격 {attacks}  대시 {dashes}  후퇴 {retreats}\n\n별도 검증 장면 · 선은 실제 플레이어 이동 궤적\n\n\n\n\n\n\n\n\n\n\n\n\n\n백발 무사 = AI가 조작하는 주인공 / 해골 = 동일 적";
        Canvas.ForceUpdateCanvases();
        var rt=new RenderTexture(1440,900,24);camera.targetTexture=rt;camera.Render();
        var prior=RenderTexture.active;RenderTexture.active=rt;
        var image=new Texture2D(1440,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1440,900),0,0);image.Apply();
        File.WriteAllBytes(Path.Combine(Dir,(trial==0?"protective":"aggressive")+"_"+suffix+".png"),image.EncodeToPNG());
        rows.Add($"{ai.Style},{elapsed:F3},{player.transform.position.x:F3},{player.transform.position.y:F3},{enemy.transform.position.x:F3},{enemy.transform.position.y:F3},{d:F3},{player.HP:F1},{attacks},{dashes},{retreats}");
        RenderTexture.active=prior;camera.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);
        if((trial==0 && ai.Style!=CombatStyle.Guardian)||(trial==1 && ai.Style!=CombatStyle.Aggressive))throw new Exception("Wrong AI style");
    }
}
