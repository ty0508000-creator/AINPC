using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using TMPro;

[InitializeOnLoad]
public static class DecIslandPilot {
    const string Pending="DecIslandPilot.active", Dir="VerificationResults/FirstIsland-Dec01";
    static Keyboard keyboard; static Mouse mouse;
    static float nextDiagnostic; static int step; static float actionAt,limit; static Vector2 last; static bool capture=true;
    static string scene => SceneManager.GetActiveScene().name;
    static float now => Time.realtimeSinceStartup;
    static T One<T>() where T:UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();
    static T[] All<T>() where T:UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
    static T Field<T>(object o,string n)=>(T)o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
    static void Note(string s){File.AppendAllText(Dir+"/input-play.txt",now.ToString("F1")+" "+scene+" "+s+"\n");}
    static DecIslandPilot(){EditorApplication.playModeStateChanged+=Change;if(SessionState.GetBool(Pending,false)) SaveSystem.VerificationDirectory=SessionState.GetString("DecIslandPilot.slot","");}
    public static void Run(){Directory.CreateDirectory(Dir); File.WriteAllText(Dir+"/input-play.txt","");SessionState.SetString("DecIslandPilot.slot",Path.GetFullPath(Dir+"/run-"+Guid.NewGuid().ToString("N")));SessionState.SetBool(Pending,true);SaveSystem.VerificationDirectory=SessionState.GetString("DecIslandPilot.slot","");EditorSceneManager.OpenScene("Assets/Scenes/Main/Title.unity");EditorApplication.EnterPlaymode();}
    static void Change(PlayModeStateChange s){if(!SessionState.GetBool(Pending,false))return;
        if(s==PlayModeStateChange.EnteredPlayMode){EditorApplication.update+=Tick;step=0; limit=now+120;actionAt=now+1;keyboard=Keyboard.current??InputSystem.AddDevice<Keyboard>();mouse=Mouse.current??InputSystem.AddDevice<Mouse>();EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();}
        if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);SaveSystem.VerificationDirectory=null;EditorApplication.Exit(0);}}
    static void KeyEvent(params Key[] keys)=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
    static void Click(Button b){UnityEngine.EventSystems.ExecuteEvents.Execute(b.gameObject,new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left},UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);}
    static void Next(float delay=.18f){step++;actionAt=now+delay;limit=now+35;last=new Vector2(-999,-999);}
    static void End(string s){Note(s);KeyEvent();EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
    static bool Walk(Vector2 dest,float radius){var p=One<PlayerStats>();var delta=dest-(Vector2)p.transform.position;if(delta.magnitude<radius){KeyEvent();return true;}
        var keys=new System.Collections.Generic.List<Key>();if(Mathf.Abs(delta.x)>.17f)keys.Add(delta.x>0?Key.D:Key.A);if(Mathf.Abs(delta.y)>.17f)keys.Add(delta.y>0?Key.W:Key.S);KeyEvent(keys.ToArray());return false;}
    static void Snap(string name){if(!capture)return;var cam=Camera.main;if(!cam)return;var rt=new RenderTexture(1280,720,24);var old=cam.targetTexture;var prev=RenderTexture.active;var cs=All<Canvas>().Where(c=>c.isRootCanvas&&c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();var cameras=cs.Select(c=>c.worldCamera).ToArray();var planes=cs.Select(c=>c.planeDistance).ToArray();for(int i=0;i<cs.Length;i++){cs[i].renderMode=RenderMode.ScreenSpaceCamera;cs[i].worldCamera=cam;cs[i].planeDistance=1;}var img=new Texture2D(1280,720,TextureFormat.RGB24,false);
        cam.targetTexture=rt;Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=rt;img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();File.WriteAllBytes(Dir+"/"+name+".png",img.EncodeToPNG());cam.targetTexture=old;RenderTexture.active=prev;for(int i=0;i<cs.Length;i++){cs[i].planeDistance=planes[i];cs[i].worldCamera=cameras[i];cs[i].renderMode=RenderMode.ScreenSpaceOverlay;}UnityEngine.Object.Destroy(img);UnityEngine.Object.Destroy(rt);}
    static void Tick(){if(now<actionAt)return;try{
        var p=One<PlayerStats>();if(now>limit){Snap("stopped-"+step);End("STOP step "+step+" player="+(p?p.transform.position.ToString():"absent")+" timeScale="+Time.timeScale);return;}
        if(GameFlow.Instance.IsLoading)return;
        switch(step){
        case 0:Click(Field<Button>(One<TitleScreenUI>(),"newGameButton"));Note("clicked game start");Next();break;
        case 1:var slots=Field<Button[]>(One<SaveSlotPanel>(),"slots");Note(string.Join(" | ",slots.Select(b=>b.GetComponentInChildren<TMP_Text>().text)));Snap("slots");Click(slots[2]);Next(1);break;
        case 2:if(scene!="Cave"||p==null)return;Note("fresh slot "+SaveSystem.ActiveSlot+" spawn="+p.transform.position+" sword="+One<ItemPickup>().transform.position);Snap("cave");Next();break;
        case 3:if(now>nextDiagnostic){nextDiagnostic=now+4;var act=InputSystem.actions.FindAction("Move");Note("pos="+p.transform.position+" keyboard="+keyboard+" pressed="+keyboard.dKey.isPressed+" move="+act.ReadValue<Vector2>()+" enabled="+act.enabled+" controls="+string.Join(",",act.controls.Select(c=>c.device.name).Distinct())+" controller="+p.GetComponent<Player_Controller>().enabled+" control="+p.GetComponent<ControlManager>().IsPlayerControlled+" focus="+Application.isFocused+" hp="+p.HP);}if(Walk(One<ItemPickup>().transform.position,.6f)){Note("walked to sword "+p.transform.position);Next();}break;
        case 4:KeyEvent(Key.LeftCtrl);Next(.2f);break;
        case 5:KeyEvent();Note("Ctrl; tutorial.cleared="+GameFlow.Instance.HasFlag(GameFlow.TutorialClearedFlag));Next();break;
        case 6:if(scene=="Stage1"){KeyEvent();Note("walked through cave gate");Next(1);break;}Walk(One<ScenePortal>().transform.position,.05f);break;
        case 7:var elder=All<HubStoryActor>().Single(a=>a.actorId==HubStoryIds.Elder);Note("village player="+p.transform.position+" elder="+elder.transform.position);Snap("village");Next();break;
        case 8:if(Walk(All<HubStoryActor>().Single(a=>a.actorId==HubStoryIds.Elder).transform.position,1.4f))Next();break;
        case 9:case 11:case 13:case 15:KeyEvent(Key.E);Next(.18f);break;
        case 10:case 12:case 14:case 16:KeyEvent();Note("E; conversation="+StoryConversationUI.IsOpen+" testimony="+QuestManager.Instance.IsCompleted(HubStoryIds.Testimony)+" hunt="+QuestManager.Instance.GetState(HubStoryIds.Hunt(1)));if(step==10)Snap("elder");Next(.22f);break;
        case 17:var inner=p.GetComponent<InnerVoiceManager>();Note("inner button request; trust before="+p.GetComponent<EmotionSystem>().Trust);Click(Field<Button>(inner,"triggerButton"));Next(.4f);break;
        case 18:var v=p.GetComponent<InnerVoiceManager>();Note("inner open="+InnerVoiceManager.IsOpen+" status="+Field<TMP_Text>(v,"statusText").text+" line="+Field<TMP_Text>(v,"aiText").text);Snap("inner");Next(6);break;
        case 19:var im=p.GetComponent<InnerVoiceManager>();Note("after wait inner open="+InnerVoiceManager.IsOpen+" text="+Field<TMP_Text>(im,"aiText").text+" trust="+p.GetComponent<EmotionSystem>().Trust+" timeScale="+Time.timeScale);End("input run complete");break;
        }
    }catch(Exception e){End("ERROR step "+step+" "+e);}}
}
