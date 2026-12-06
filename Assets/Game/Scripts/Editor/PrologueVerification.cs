using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Batch-only: drives the same title/slot buttons as the player, using fresh verification saves.
[InitializeOnLoad]
public static class PrologueVerification
{
    const string Key = "PrologueVerification";
    const string Output = "VerificationResults/Prologue";
    static int path, nextIndex, lastFrame;
    static bool selected, returning;
    static double deadline;
    static readonly HashSet<Texture> seen = new();

    static PrologueVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(Key,false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".saves","");
                deadline = EditorApplication.timeSinceStartup + 180;
                EditorApplication.update += Tick;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(Key,false);
                SaveSystem.VerificationDirectory = null;
                EditorApplication.Exit(SessionState.GetInt(Key + ".code",1));
            }
        };
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run in batch mode.");
        Directory.CreateDirectory(Output);
        string saves = Path.GetFullPath(Path.Combine(Output, Guid.NewGuid().ToString("N")));
        SaveSystem.VerificationDirectory = saves;
        SessionState.SetString(Key + ".saves",saves);
        EditorSceneManager.OpenScene("Assets/Scenes/Main/Title.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Isolate()
    {
        if (SessionState.GetBool(Key,false))
            SaveSystem.VerificationDirectory = SessionState.GetString(Key + ".saves","");
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("path=" + path + " shot=" + nextIndex);
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            var scene = SceneManager.GetActiveScene().name;
            var player = Object.FindFirstObjectByType<ProloguePlayer>();
            if (path == 2 && player) throw new Exception("Continue opened the prologue.");
            if (scene == GameFlow.TitleScene && !GameFlow.Instance.IsLoading && !selected)
            {
                returning = false;
                var title = Object.FindFirstObjectByType<TitleScreenUI>();
                var start = (Button)new SerializedObject(title).FindProperty("newGameButton").objectReferenceValue;
                start.onClick.Invoke();
                var panel = Object.FindFirstObjectByType<SaveSlotPanel>();
                if (!panel) return; // title Start runs on the first player-loop tick
                int slot = path == 1 ? 2 : 1;
                var button = panel.GetComponentsInChildren<Button>().First(b => b.name.StartsWith("기록 " + slot));
                button.onClick.Invoke();
                selected = true;
            }
            else if (player && player.GetComponentInChildren<RawImage>().texture)
            {
                var picture = player.GetComponentInChildren<RawImage>().texture;
                var voice = player.GetComponent<AudioSource>();
                if (voice != null && voice.isPlaying) throw new Exception("Prologue dubbing must be disabled.");
                if (path == 1)
                {
                    player.transform.Find("Skip prologue").GetComponent<Button>().onClick.Invoke();
                    return;
                }
                if (path != 0 || !seen.Add(picture)) return;
                var shot = Resources.Load<PrologueSequence>("Cinematics/Prologue").shots[nextIndex++];
                var caption = player.transform.Find("Narration band/Narration").GetComponent<TMP_Text>();
                if (picture != shot.image || caption.text != shot.caption ||
                    string.IsNullOrWhiteSpace(caption.text)) throw new Exception("Incorrect media on shot " + nextIndex);
                if (nextIndex == 4) ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output + "/playmode.png"));
                // Exercise manual advancement once; let the other recordings advance naturally.
                if (nextIndex == 3) player.transform.Find("Screen").GetComponent<Button>().onClick.Invoke();
            }
            else if (scene == GameFlow.TutorialScene && !GameFlow.Instance.IsLoading && !returning)
            {
                if (player || nextIndex != 8 || SaveSystem.LoadPlayer() == null)
                    throw new Exception("Invalid tutorial arrival on path " + path);
                if (++path == 3) { Finish(true,"PASS: eight images and captions without dubbing; next, automatic ending, skip, saved-slot continue and Cave arrival."); return; }
                returning = true;
                selected = false;
                GameFlow.Instance.ReturnToTitle();
            }
        }
        catch (Exception e) { Finish(false,e.ToString()); }
    }

    static void Finish(bool pass, string result)
    {
        EditorApplication.update -= Tick;
        File.WriteAllText(Output + "/result.txt",result);
        Debug.Log(result);
        SessionState.SetInt(Key + ".code",pass ? 0 : 1);
        EditorApplication.ExitPlaymode();
    }
}
