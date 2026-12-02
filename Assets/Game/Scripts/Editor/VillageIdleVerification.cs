using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class VillageIdleVerification
{
    const string Pending="VillageIdleVerification.Pending";
    static Sprite[] originals;
    static VillageIdleMotion[] actors;
    static double due;
    static VillageIdleVerification(){EditorApplication.playModeStateChanged+=StateChanged;}
    public static void Run()
    {
        int count=0;
        for(int stage=1;stage<=4;stage++)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main/Stage"+stage+".unity");
            var motions=UnityEngine.Object.FindObjectsByType<VillageIdleMotion>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(motions.Length!=(stage==1?20:4))throw new Exception("Wrong idle population Stage"+stage+": "+motions.Length);
            VillageIdleMotion.AttachInLoadedScenes();
            if(UnityEngine.Object.FindObjectsByType<VillageIdleMotion>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length!=motions.Length)
                throw new Exception("Missing serialized idle binding Stage"+stage);
            count+=motions.Length;
        }
        SessionState.SetInt("VillageIdleVerification.Bindings",count);
        SessionState.SetBool(Pending,true);
        SaveSystem.VerificationDirectory=Path.GetFullPath("VerificationResults/VillageIdle/Saves");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    static void StateChanged(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            SaveSystem.VerificationDirectory=Path.GetFullPath("VerificationResults/VillageIdle/Saves");
            originals=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/VillageCast/VillageCast.png").OfType<Sprite>().OrderBy(x=>x.name).ToArray();
            actors=new VillageIdleMotion[originals.Length];
            for(int i=0;i<actors.Length;i++)
            {
                var r=new GameObject("IdlePreview"+i).AddComponent<SpriteRenderer>();r.sprite=originals[i];
                r.transform.position=new Vector3(i%5*2.7f,5-i/5*1.65f,0);r.transform.localScale=Vector3.one*(1.2363636f/r.sprite.bounds.size.y);
            }
            VillageIdleMotion.AttachInLoadedScenes();
            for(int i=0;i<actors.Length;i++)actors[i]=GameObject.Find("IdlePreview"+i).GetComponent<VillageIdleMotion>();
            due=EditorApplication.timeSinceStartup+.8;EditorApplication.update+=Tick;
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending,false);SaveSystem.VerificationDirectory=null;
            if(Application.isBatchMode)EditorApplication.Exit(SessionState.GetInt("VillageIdleVerification.Exit",1));
        }
    }
    static void Tick()
    {
        if(EditorApplication.timeSinceStartup<due)return;
        EditorApplication.update-=Tick;
        try
        {
            for(int i=0;i<actors.Length;i++)
            {
                var motion=actors[i];var r=motion.GetComponent<SpriteRenderer>();var pos=motion.transform.position;var scale=motion.transform.localScale;
                motion.Sample(0);var a=r.sprite;motion.Sample(.8f);var b=r.sprite;
                if(a==b||a.vertices.SequenceEqual(b.vertices))throw new Exception("No breathing "+motion.name+" enabled="+motion.isActiveAndEnabled+" a="+a.name+" b="+b.name+" aVertices="+string.Join(";",a.vertices.Select(v=>v.ToString("F6")))+" bVertices="+string.Join(";",b.vertices.Select(v=>v.ToString("F6"))));
                if(pos!=motion.transform.position||scale!=motion.transform.localScale)throw new Exception("Moved actor root");
                if(Mathf.Abs(a.bounds.min.y-originals[i].bounds.min.y)>.0001f)throw new Exception("Feet moved");
                float oldScale=Time.timeScale;Time.timeScale=0;motion.Sample(.8f);if(r.sprite!=b)throw new Exception("Paused frame changes");Time.timeScale=oldScale;
                motion.enabled=false;if(r.sprite!=originals[i])throw new Exception("Did not restore sprite");
                motion.enabled=true;motion.Sample(1.6f);if(r.sprite==originals[i])throw new Exception("Did not resume");
            }
            VillageIdleMotion.AttachInLoadedScenes();
            if(UnityEngine.Object.FindObjectsByType<VillageIdleMotion>(FindObjectsSortMode.None).Length!=20)throw new Exception("Duplicate motion");
            Directory.CreateDirectory("VerificationResults/VillageIdle");Capture();
            File.WriteAllText("VerificationResults/VillageIdle/result.txt","PASS: "+SessionState.GetInt("VillageIdleVerification.Bindings",0)+" scene bindings; 20 NPCs in Play Mode: breathing, fixed feet/root, pause, re-enable, duplicate attachment.");
            SessionState.SetInt("VillageIdleVerification.Exit",0);
        }
        catch(Exception e){Debug.LogException(e);Directory.CreateDirectory("VerificationResults/VillageIdle");File.WriteAllText("VerificationResults/VillageIdle/result.txt","FAIL: "+e);SessionState.SetInt("VillageIdleVerification.Exit",1);}
        EditorApplication.ExitPlaymode();
    }
    static void Capture()
    {
        var camera=new GameObject("Camera").AddComponent<Camera>();camera.transform.position=new Vector3(5.4f,2.8f,-10);camera.orthographic=true;camera.orthographicSize=4.2f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.15f,.16f);
        var rt=new RenderTexture(1000,640,24);camera.targetTexture=rt;var image=new Texture2D(1000,640,TextureFormat.RGB24,false);
        for(int i=0;i<32;i++)
        {
            foreach(var actor in actors)actor.Sample(i*.1f);camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1000,640),0,0);image.Apply();File.WriteAllBytes("VerificationResults/VillageIdle/frame"+i.ToString("D2")+".png",image.EncodeToPNG());
        }
        RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(image);
    }
}
