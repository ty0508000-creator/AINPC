using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class VillageCastSetup
{
    const string Sheet = "Assets/Art/Characters/VillageCast/VillageCast.png";
    static readonly int[] RowTop = { 90,340,595,860 };
    static readonly int[] RowBottom = { 316,572,832,1094 };
    static Texture2D LoadPixels(string path)
    {
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
        texture.LoadImage(File.ReadAllBytes(path));
        return texture;
    }
    static RectInt Bounds(Texture2D texture,RectInt area)
    {
        int minX=area.xMax,minY=area.yMax,maxX=area.xMin,maxY=area.yMin;
        for(int y=area.yMin;y<area.yMax;y++)
        for(int x=area.xMin;x<area.xMax;x++)
            if(texture.GetPixel(x,y).a>.8f){minX=Mathf.Min(minX,x);minY=Mathf.Min(minY,y);maxX=Mathf.Max(maxX,x);maxY=Mathf.Max(maxY,y);}
        if(maxX<=minX||maxY<=minY)throw new Exception("Empty sprite cell");
        return new RectInt(minX,minY,maxX-minX+1,maxY-minY+1);
    }
    static Sprite[] Import()
    {
        var texture=LoadPixels(Sheet);
        var slices=new SpriteMetaData[20];
        for(int i=0;i<20;i++)
        {
            int col=i%5,row=i/5;
            var cell=new RectInt(col*texture.width/5,texture.height-RowBottom[row],(col+1)*texture.width/5-col*texture.width/5,RowBottom[row]-RowTop[row]);
            var rect=Bounds(texture,cell);
            slices[i]=new SpriteMetaData{name="Village_"+i.ToString("D2"),rect=new Rect(rect.x,rect.y,rect.width,rect.height),alignment=9,pivot=new Vector2(.5f,0)};
        }
        UnityEngine.Object.DestroyImmediate(texture);
        var importer=(TextureImporter)AssetImporter.GetAtPath(Sheet);
        importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit=128;importer.filterMode=FilterMode.Point;importer.mipmapEnabled=false;
        importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;
#pragma warning disable CS0618
        importer.spritesheet=slices;
#pragma warning restore CS0618
        importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().OrderBy(s=>s.name).ToArray();
    }
    static long Id(UnityEngine.Object obj)
    {
        string guid;long id;
        if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out guid,out id)) id=(long)GlobalObjectId.GetGlobalObjectIdSlow(obj).targetObjectId;
        return id;
    }
    public static void Prepare()
    {
        AssetDatabase.Refresh();
        var sprites=Import();
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        var playerRenderer=prefab.GetComponentInChildren<SpriteRenderer>(true);
        var pixels=LoadPixels(AssetDatabase.GetAssetPath(playerRenderer.sprite));
        var r=playerRenderer.sprite.rect;
        float playerHeight=Bounds(pixels,new RectInt((int)r.x,(int)r.y,(int)r.width,(int)r.height)).height/playerRenderer.sprite.pixelsPerUnit*Mathf.Abs(playerRenderer.transform.lossyScale.y);
        UnityEngine.Object.DestroyImmediate(pixels);
        var changes=new List<object>();
        var summary=new List<string>();
        for(int stage=1;stage<=4;stage++)
        {
            string path="Assets/Scenes/Main/Stage"+stage+".unity";
            var scene=EditorSceneManager.OpenScene(path);
            var roots=scene.GetRootGameObjects();
            var assigned=new HashSet<SpriteRenderer>();
            Action<SpriteRenderer,int,VillageResident> add=(renderer,index,resident)=>{
                if(renderer==null||!assigned.Add(renderer))return;
                float ratio=index==2?.74f:index==15?.78f:index==3?1.08f:1f;
                float parentScale=renderer.transform.parent!=null?Mathf.Abs(renderer.transform.parent.lossyScale.y):1f;
                float scale=playerHeight*ratio/(sprites[index].rect.height/sprites[index].pixelsPerUnit)/Mathf.Max(.0001f,parentScale);
                string guid;long spriteId;AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprites[index],out guid,out spriteId);
                changes.Add(new { path, renderer=Id(renderer), transform=Id(renderer.transform), scale, spriteId, guid, resident=resident!=null?Id(resident):0, index, name=renderer.name });
            };
            var residents=roots.SelectMany(g=>g.GetComponentsInChildren<VillageResident>(true)).OrderBy(a=>a.residentName,StringComparer.Ordinal).ToArray();
            if(stage==1&&residents.Length!=16)throw new Exception("Expected 16 residents");
            for(int i=0;i<residents.Length;i++)
            {
                var resident=residents[i];
                string name=resident.residentName;
                int index=name.Contains("짐꾼")?4:name.Contains("약초")?5:name.Contains("농부")?6:name.Contains("직공")?7:name.Contains("순덕")?8:name.Contains("나무꾼")?9:name.Contains("은서")?10:name.Contains("행상")?11:name.Contains("우물")?12:name.Contains("수련생")?13:name.Contains("훈장")?14:name.Contains("단이")?15:name.Contains("곡물")?16:name.Contains("재봉")?17:name.Contains("종수")?18:19;
                add(resident.GetComponent<SpriteRenderer>(),index,resident);
            }
            foreach(var actor in roots.SelectMany(g=>g.GetComponentsInChildren<HubStoryActor>(true)))
            {
                int index=actor.actorId==HubStoryIds.Elder?0:actor.actorId==HubStoryIds.Hayeon?1:
                    actor.actorId=="hub_soyun"||!string.IsNullOrEmpty(actor.rescueChoice)?2:-1;
                if(index>=0)add(actor.GetComponentInChildren<SpriteRenderer>(true),index,null);
            }
            foreach(var npc in roots.SelectMany(g=>g.GetComponentsInChildren<NPCInteraction>(true)))
            {
                int index=npc.name.Contains("Smith")?3:npc.name=="Kaguya"?7:-1;
                if(index>=0)add(npc.GetComponentInChildren<SpriteRenderer>(true),index,null);
            }
            summary.Add("Stage"+stage+": "+assigned.Count+" visual bindings");
        }
        Directory.CreateDirectory("VerificationResults/VillageCast");
        File.WriteAllText("VerificationResults/VillageCast/changes.json",JsonConvert.SerializeObject(changes,Formatting.Indented));
        File.WriteAllText("VerificationResults/VillageCast/summary.txt","Visible player height="+playerHeight+"\n"+string.Join("\n",summary));
        EditorApplication.Exit(0);
    }
    public static void Verify()
    {
        var plan=Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText("VerificationResults/VillageCast/changes.json"));
        int checkedCount=0;
        foreach(var group in plan.GroupBy(x=>(string)x["path"]))
        {
            var scene=EditorSceneManager.OpenScene(group.Key);
            var renderers=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<SpriteRenderer>(true)).ToArray();
            foreach(var row in group)
            {
                var renderer=renderers.Single(r=>Id(r)==(long)row["renderer"]);
                if(renderer.sprite.name!="Village_"+((int)row["index"]).ToString("D2"))throw new Exception("Wrong sprite "+renderer.name);
                float ratio=(int)row["index"]==2?.74f:(int)row["index"]==15?.78f:(int)row["index"]==3?1.08f:1;
                if(Mathf.Abs(renderer.bounds.size.y-1.2363636f*ratio)>.015f)throw new Exception("Wrong height "+renderer.name+" "+renderer.bounds.size.y);
                var animator=renderer.GetComponent<Animator>();
                if(animator!=null&&animator.enabled)throw new Exception("Animator overrides sprite "+renderer.name);
                var resident=renderer.GetComponent<VillageResident>();
                if(resident!=null&&(resident.idleFrames.Length!=1||resident.idleFrames[0]!=renderer.sprite))throw new Exception("Wrong idle "+renderer.name);
                checkedCount++;
            }
        }
        var sprites=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().OrderBy(x=>x.name).ToArray();
        var preview=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("PreviewCamera").AddComponent<Camera>();camera.transform.position=new Vector3(5.5f,2.8f,-10);camera.orthographic=true;camera.orthographicSize=4.2f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.12f,.15f,.16f);
        for(int i=0;i<20;i++)
        {
            var r=new GameObject(sprites[i].name).AddComponent<SpriteRenderer>();r.sprite=sprites[i];r.transform.position=new Vector3(i%5*2.7f,5-i/5*1.65f,0);
            float ratio=i==2?.74f:i==15?.78f:i==3?1.08f:1;r.transform.localScale=Vector3.one*(1.2363636f*ratio/r.sprite.bounds.size.y);
        }
        var rt=new RenderTexture(1600,1000,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();File.WriteAllBytes("VerificationResults/VillageCast/preview.png",image.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(image);
        File.WriteAllText("VerificationResults/VillageCast/result.txt","PASS: "+checkedCount+" NPC visual bindings, player-relative heights, idle frames, disabled old animator. 20 authored sprites.");
        HubStoryVerification.Run();
        EditorApplication.Exit(0);
    }
}
