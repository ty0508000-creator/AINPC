using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class InnerSilhouetteVerification
{
    const string Pending = "InnerSilhouetteVerification.Pending";
    static Image image;
    static Sprite initial;
    static double due;
    static Camera camera;
    static GameObject overlay;

    static InnerSilhouetteVerification()
    {
        EditorApplication.playModeStateChanged += StateChanged;
    }

    public static void Run()
    {
        Directory.CreateDirectory("VerificationResults/InnerSilhouette");
        SessionState.SetBool(Pending, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Pending, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            try
            {
                var owner = new GameObject("Dialogue verification owner");
                owner.SetActive(false);
                var manager = owner.AddComponent<InnerVoiceManager>();
                manager.BakeSceneUI();
                var canvas = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .First(c => c.name == "InnerVoiceCanvas");
                overlay = canvas.transform.Find("InnerWorldOverlay").gameObject;
                var content = overlay.transform.Find("Content");
                InnerSilhouetteAnimation.Attach(content);
                InnerSilhouetteAnimation.Attach(content);
                if (content.GetComponentsInChildren<InnerSilhouetteAnimation>(true).Length != 2)
                    throw new Exception("Duplicate silhouette.");
                overlay.SetActive(true);
                content.GetComponent<CanvasGroup>().alpha = 1;
                image = content.Find("Ink silhouette").GetComponent<Image>();
                initial = image.sprite;
                if (initial == null || image.raycastTarget) throw new Exception("Sprite or raycast configuration.");
                var cam = new GameObject("Verification camera");
                camera = cam.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.25f, .25f, .25f);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                Time.timeScale = 0;
                Capture("frame0");
                due = EditorApplication.timeSinceStartup + 10;
                EditorApplication.update += Tick;
            }
            catch (Exception exception) { Fail(exception); }
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.Exit(SessionState.GetInt(Pending + ".exit", 1));
        }
    }

    static void Tick()
    {
        Time.timeScale = 0;
        EditorApplication.QueuePlayerLoopUpdate();
        if (image != null && image.sprite == initial && EditorApplication.timeSinceStartup < due) return;
        EditorApplication.update -= Tick;
        try
        {
            if (Time.timeScale != 0 || image.sprite == initial) throw new Exception("Unscaled animation failed.");
            Capture("frame3");
            overlay.SetActive(false);
            if (image.gameObject.activeInHierarchy) throw new Exception("Overlay close did not hide animation.");
            Time.timeScale = 1;
            Debug.Log("INNER_SILHOUETTE_VERIFY_PASS: sprite, duplicate guard, unscaled playback, overlay close");
            SessionState.SetInt(Pending + ".exit", 0);
            EditorApplication.ExitPlaymode();
        }
        catch (Exception exception) { Fail(exception); }
    }

    static void Capture(string name)
    {
        Canvas.ForceUpdateCanvases();
        var target = new RenderTexture(1280, 720, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        texture.Apply();
        File.WriteAllBytes("VerificationResults/InnerSilhouette/" + name + ".png", texture.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = previous;
        UnityEngine.Object.Destroy(texture);
        UnityEngine.Object.Destroy(target);
    }

    static void Fail(Exception exception)
    {
        EditorApplication.update -= Tick;
        Time.timeScale = 1;
        Debug.LogException(exception);
        SessionState.SetInt(Pending + ".exit", 1);
        EditorApplication.ExitPlaymode();
    }
}
