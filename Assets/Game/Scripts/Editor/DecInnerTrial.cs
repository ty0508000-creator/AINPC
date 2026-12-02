using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LLMUnity;

public static partial class ResearchExperiments {
    public static async Task<LLMAgent> DecCreateLocalAgent(){
        var created=new List<GameObject>();var template=LLMServices.Instance.GetComponentInChildren<LLMAgent>(true);
        return CreateAgent(await CreateLLM("Models/AINPC-Qwen3-4B-Q4_K_M.gguf",0,2048,4,created),template,created);
    }
}
[InitializeOnLoad]
public static class DecInnerTrial {
    const string Pending="DecInnerTrial.pending",Dir="VerificationResults/FirstIsland-Dec01";
    static DecInnerTrial(){EditorApplication.playModeStateChanged+=Change;if(SessionState.GetBool(Pending,false)) SaveSystem.VerificationDirectory=SessionState.GetString(Pending+"slot","");}
    public static void Run(){SessionState.SetString(Pending+"slot",Path.GetFullPath(Dir+"/inner-"+Guid.NewGuid().ToString("N")));SaveSystem.VerificationDirectory=SessionState.GetString(Pending+"slot","");SessionState.SetBool(Pending,true);EditorSceneManager.OpenScene("Assets/Scenes/Main/Stage1.unity");EditorApplication.EnterPlaymode();}
    static void Change(PlayModeStateChange s){if(!SessionState.GetBool(Pending,false))return;if(s==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=Try;if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Pending,false);SaveSystem.VerificationDirectory=null;EditorApplication.Exit(0);}}
    static FieldInfo F(string n)=>typeof(InnerVoiceManager).GetField(n,BindingFlags.Instance|BindingFlags.NonPublic);
    static void Log(string t)=>File.AppendAllText(Dir+"/alternate-dialogue.txt",Time.realtimeSinceStartup.ToString("F1")+" "+t+"\n");
    static async void Try(){try{
        File.WriteAllText(Dir+"/alternate-dialogue.txt","Test-only model: AINPC-Qwen3-4B-Q4_K_M.gguf\n");await Task.Delay(1200);
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerStats>();var inner=player.GetComponent<InnerVoiceManager>();var mood=player.GetComponent<EmotionSystem>();
        var agent=await ResearchExperiments.DecCreateLocalAgent();F("llmAgent").SetValue(inner,agent);
        var context="무너진 피난처의 적을 물리치고 소윤을 만났다. 아이를 어떻게 지킬 생각인지 물어라.";
        var opened=(bool)typeof(InnerVoiceManager).GetMethod("TryOpenQuestDialogue",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(inner,new object[]{context,null});
        Log("quest dialogue opened "+opened);if(!opened)throw new Exception("unavailable");
        var send=(Button)F("sendButton").GetValue(inner);var input=(TMP_InputField)F("inputField").GetValue(inner);var ai=(TMP_Text)F("aiText").GetValue(inner);
        for(int i=0;i<1000&&!send.interactable;i++){await Task.Delay(150);if(!InnerVoiceManager.IsOpen)break;}
        Log("opening "+ai.text+" ready="+send.interactable+" trust="+mood.Trust);if(!send.interactable)throw new Exception("opening unavailable");
        foreach(var utterance in new[]{"소윤이를 먼저 데리고 나가자. 내가 앞을 막을 테니 넌 아이 옆을 지켜 줘.","네 말은 들을 필요 없어. 소윤은 두고 혼자 쫓아갈 거야."}){
            var before=mood.Trust;var old=ai.text;input.text=utterance;send.onClick.Invoke();
            for(int i=0;i<1200;i++){await Task.Delay(150);if(send.interactable||!InnerVoiceManager.IsOpen||(!(bool)F("isProcessing").GetValue(inner)&&ai.text!=old))break;}
            Log(utterance+" => "+ai.text+" | trust "+before+" -> "+mood.Trust+" fear="+mood.Fear+" anger="+mood.Anger);
            if(!send.interactable)break;
        }
    }catch(Exception e){Log("ERROR "+e);}finally{EditorApplication.ExitPlaymode();}}
}
