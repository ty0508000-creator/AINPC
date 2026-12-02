using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Player-owned local map. Scene changes destroy its canvas, camera and render target.</summary>
public sealed class MinimapHUD : MonoBehaviour
{
    Camera mapCamera;
    RenderTexture texture;
    GameObject canvasRoot;
    Transform player;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    static void Install(Scene scene, LoadSceneMode mode)
    {
        foreach (var stats in FindObjectsByType<PlayerStats>(FindObjectsSortMode.None))
            if (stats.gameObject.scene == scene && stats.GetComponent<MinimapHUD>() == null)
                stats.gameObject.AddComponent<MinimapHUD>();
    }

    void Start()
    {
        player = transform;
        var source = Camera.main;
        if (source == null || !source.orthographic) { enabled = false; return; }
        texture = new RenderTexture(256, 256, 16) { name = "Local minimap", filterMode = FilterMode.Bilinear };
        texture.Create();
        var cameraRoot = new GameObject("Minimap camera", typeof(Camera));
        cameraRoot.transform.SetParent(transform, false);
        mapCamera = cameraRoot.GetComponent<Camera>();
        mapCamera.CopyFrom(source);
        mapCamera.tag = "Untagged";
        mapCamera.targetTexture = texture;
        mapCamera.rect = new Rect(0, 0, 1, 1);
        mapCamera.orthographic = true;
        mapCamera.orthographicSize = 24;
        mapCamera.aspect = 1;
        mapCamera.allowHDR = false;
        mapCamera.allowMSAA = false;
        mapCamera.cullingMask &= ~(1 << 5); // World-space UI must not obscure the terrain.
        mapCamera.depth = source.depth - 1;
        mapCamera.transform.rotation = Quaternion.identity;

        canvasRoot = new GameObject("Minimap canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 98; // Dialogue and menus cover it naturally.
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        var frame = Box("Minimap frame", canvasRoot.transform, new Vector2(224, 246), new Color(.39f, .38f, .32f));
        frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one;
        frame.anchoredPosition = new Vector2(-24, -78);
        Box("Inner border", frame, new Vector2(220, 242), new Color(.055f, .065f, .07f));
        var map = new GameObject("Map view", typeof(RectTransform), typeof(RawImage));
        map.transform.SetParent(frame, false);
        var mapRect = map.GetComponent<RectTransform>();
        mapRect.sizeDelta = new Vector2(212, 212);
        mapRect.anchoredPosition = new Vector2(0, -11);
        var image = map.GetComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        Box("Player marker border", map.transform, new Vector2(10, 10), new Color(.04f, .04f, .04f));
        Box("Player marker", map.transform, new Vector2(6, 6), new Color(1f, .85f, .4f));
        var labelRoot = new GameObject("Map heading", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelRoot.transform.SetParent(frame, false);
        var label = labelRoot.GetComponent<TextMeshProUGUI>();
        label.font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        label.text = "주변 지도         ↑ 북";
        label.fontSize = 17;
        label.color = new Color(.85f, .82f, .72f);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(214, 24);
        label.rectTransform.anchoredPosition = new Vector2(0, 108);
        LateUpdate();
    }

    static RectTransform Box(string name, Transform parent, Vector2 size, Color color)
    {
        var node = new GameObject(name, typeof(RectTransform), typeof(Image));
        node.transform.SetParent(parent, false);
        var image = node.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = size;
        return image.rectTransform;
    }

    void LateUpdate()
    {
        if (mapCamera == null) return;
        mapCamera.transform.position = new Vector3(player.position.x, player.position.y, player.position.z - 10);
        mapCamera.enabled = !InnerVoiceManager.IsOpen;
    }

    void OnEnable()
    {
        if (canvasRoot != null) canvasRoot.SetActive(true);
    }

    void OnDisable()
    {
        if (mapCamera != null) mapCamera.enabled = false;
        if (canvasRoot != null) canvasRoot.SetActive(false);
    }

    void OnDestroy()
    {
        if (mapCamera != null)
        {
            mapCamera.targetTexture = null;
            Destroy(mapCamera.gameObject);
        }
        if (canvasRoot != null) Destroy(canvasRoot);
        if (texture != null) { texture.Release(); Destroy(texture); }
    }
}
