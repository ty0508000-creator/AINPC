using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public static class TitleArtworkSetup
{
    const string ScenePath = "Assets/Scenes/Main/Title.unity";
    const string ImagePath = "Assets/Art/UI/Title/SimMarokTitle.png";

    [MenuItem("Tools/AINPC/Apply Pixel Title Artwork")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Play 종료 후 실행하세요.");
        AssetDatabase.ImportAsset(ImagePath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(ImagePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();

        var scene = EditorSceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        if (scene.isDirty) throw new InvalidOperationException("Title 씬의 기존 변경을 저장한 뒤 적용하세요.");
        try
        {
            var title = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TitleScreenUI>(true)).Single();
            var so = new SerializedObject(title);
            var root = (GameObject)so.FindProperty("canvasRoot").objectReferenceValue;
            var bg = root.transform.Find("Background").GetComponent<Image>();
            bg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ImagePath);
            bg.color = Color.white;
            bg.raycastTarget = false;
            var aspect = bg.GetComponent<AspectRatioFitter>() ?? bg.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 16f / 9f;
            var font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");

            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                if (text.transform.parent == root.transform) text.gameObject.SetActive(false);
            var start = (Button)so.FindProperty("newGameButton").objectReferenceValue;
            var oldContinue = (Button)so.FindProperty("continueButton").objectReferenceValue;
            var quit = (Button)so.FindProperty("quitButton").objectReferenceValue;
            oldContinue.gameObject.SetActive(false);
            Style(start, "게임시작", -515, font);
            Style(quit, "나가기", -705, font);
            var settings = root.transform.Find("Title settings button")?.GetComponent<Button>();
            if (settings == null)
            {
                var go = new GameObject("Title settings button", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(root.transform, false);
                settings = go.GetComponent<Button>();
                var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(go.transform, false);
            }
            Style(settings, "설정", -610, font);
            so.FindProperty("settingsButton").objectReferenceValue = settings;
            so.FindProperty("gameTitle").stringValue = "심마록";
            so.FindProperty("subtitle").stringValue = "";

            var overlay = root.transform.Find("Title settings");
            if (overlay == null)
            {
                var go = new GameObject("Title settings", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(root.transform, false);
                overlay = go.transform;
                Stretch((RectTransform)overlay);
                go.GetComponent<Image>().color = new Color(.06f,.07f,.10f,.94f);
                var content = new GameObject("Content", typeof(RectTransform), typeof(Image));
                content.transform.SetParent(overlay, false);
                var rect = (RectTransform)content.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
                rect.sizeDelta = new Vector2(780,660);
                content.GetComponent<Image>().color = new Color(.12f,.13f,.17f,1);
                SettingsPanel.Build(rect, font);
                var back = UnityEngine.Object.Instantiate(settings, overlay);
                back.name = "Back";
                Style(back, "돌아가기", -870, font);
                var br = (RectTransform)back.transform;
                br.anchorMin = br.anchorMax = br.pivot = new Vector2(.5f,1);
                br.anchoredPosition = new Vector2(0,-870);
            }
            so.FindProperty("settingsRoot").objectReferenceValue = overlay.gameObject;
            so.FindProperty("closeSettingsButton").objectReferenceValue = overlay.Find("Back").GetComponent<Button>();
            overlay.gameObject.SetActive(false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(title);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (bg.sprite == null || start.GetComponentInChildren<TMP_Text>().text != "게임시작" ||
                overlay.GetComponentInChildren<SceneSettingsView>(true) == null)
                throw new Exception("Title scene verification failed");
            Debug.Log("TITLE_ARTWORK_PASS");
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }

    static void Style(Button button, string label, float y, TMP_FontAsset font)
    {
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
        rect.anchoredPosition = new Vector2(185,y);
        rect.sizeDelta = new Vector2(310,78);
        var image = button.GetComponent<Image>();
        image.sprite = null;
        image.color = Color.clear;
        button.targetGraphic = button.GetComponentInChildren<TMP_Text>(true);
        var text = (TMP_Text)button.targetGraphic;
        text.gameObject.SetActive(true);
        text.text = label;
        text.font = font;
        text.fontSize = 46;
        text.fontStyle = FontStyles.Normal;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = new Color(.87f,.83f,.74f);
        text.raycastTarget = false;
        Stretch((RectTransform)text.transform);
        var colors = button.colors;
        colors.normalColor = new Color(.87f,.83f,.74f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.68f,.58f,.43f);
        button.colors = colors;
        button.interactable = true;
    }
    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
