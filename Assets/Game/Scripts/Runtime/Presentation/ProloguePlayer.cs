using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class ProloguePlayer : MonoBehaviour
{
    const float FadeSeconds = .32f;
    const float VoiceLead = .4f;
    const float EndHold = .65f;
    RawImage artwork;
    AspectRatioFitter framing;
    TMP_Text caption;
    Image curtain;
    AudioSource voice;
    bool nextRequested, skipRequested;
    int shownFrame;

    public static IEnumerator Play()
    {
        var sequence = Resources.Load<PrologueSequence>("Cinematics/Prologue");
        if (sequence == null || sequence.shots == null || sequence.shots.Length == 0)
        {
            Debug.LogWarning("[Prologue] 장면 데이터가 없어 게임 시작을 계속합니다.");
            yield break;
        }
        // This canvas belongs to the title scene. Keep the final blackout until scene unload.
        var root = new GameObject("Opening prologue", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var player = root.AddComponent<ProloguePlayer>();
        player.Build();
        foreach (var shot in sequence.shots)
        {
            if (shot == null || !shot.image) continue;
            yield return player.Show(shot);
            if (player.skipRequested) break;
        }
        player.curtain.color = Color.black;
        player.voice.Stop();
    }

    void Build()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 700;
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0;

        var background = Graphic<Image>("Screen", transform, Vector2.zero, Vector2.one);
        background.color = Color.black;
        artwork = Graphic<RawImage>("Illustration", background.transform, Vector2.zero, Vector2.one);
        artwork.raycastTarget = false;
        framing = artwork.gameObject.AddComponent<AspectRatioFitter>();
        framing.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        var strip = Graphic<Image>("Narration band", transform, Vector2.zero, new Vector2(1, .19f));
        strip.color = new Color(.045f, .045f, .06f, .91f);
        strip.raycastTarget = false;
        var font = Resources.Load<TMP_FontAsset>("Fonts/NeoDunggeunmoPro SDF");
        caption = Label("Narration", strip.transform, font, 37, new Vector2(.055f,.24f), new Vector2(.945f,.96f));
        caption.enableAutoSizing = true;
        caption.fontSizeMin = 20;
        caption.fontSizeMax = 37;
        Label("Advance hint", strip.transform, font, 20, Vector2.zero, new Vector2(1,.26f)).text = "클릭 · Enter   다음";
        var advance = background.gameObject.AddComponent<Button>();
        advance.transition = Selectable.Transition.None;
        advance.navigation = new Navigation { mode = Navigation.Mode.None };
        advance.onClick.AddListener(RequestNext);

        var skip = Graphic<Image>("Skip prologue", transform, Vector2.one, Vector2.one);
        skip.rectTransform.pivot = Vector2.one;
        skip.rectTransform.sizeDelta = new Vector2(205,54);
        skip.rectTransform.anchoredPosition = new Vector2(-30,-26);
        skip.color = new Color(.05f,.05f,.07f,.85f);
        var button = skip.gameObject.AddComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(RequestSkip);
        Label("Skip label", skip.transform, font, 22, Vector2.zero, Vector2.one).text = "건너뛰기  Esc";
        curtain = Graphic<Image>("Fade", transform, Vector2.zero, Vector2.one);
        curtain.color = Color.black;
        curtain.raycastTarget = false;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    IEnumerator Show(PrologueSequence.Shot shot)
    {
        artwork.texture = shot.image;
        framing.aspectRatio = (float)shot.image.width / shot.image.height;
        caption.text = shot.caption;
        nextRequested = false;
        shownFrame = Time.frameCount;
        voice.clip = shot.narration;
        float duration = VoiceLead + (voice.clip ? voice.clip.length : Mathf.Max(4, shot.caption.Length / 6f)) + EndHold;
        float elapsed = 0;
        bool voiceStarted = false;
        float darkness = 1;
        while (elapsed < duration && !nextRequested && !skipRequested)
        {
            darkness = 1 - Mathf.Clamp01(elapsed / FadeSeconds);
            curtain.color = new Color(0,0,0,darkness);
            artwork.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.025f, elapsed / duration);
            if (!voiceStarted && elapsed >= VoiceLead && voice.clip)
            {
                voice.Play();
                voiceStarted = true;
            }
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        voice.Stop();
        while (darkness < 1)
        {
            darkness = Mathf.MoveTowards(darkness, 1, Time.unscaledDeltaTime / FadeSeconds);
            curtain.color = new Color(0,0,0,darkness);
            yield return null;
        }
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame) RequestSkip();
        else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                 keyboard.spaceKey.wasPressedThisFrame) RequestNext();
    }

    void RequestSkip() => skipRequested = true;
    void RequestNext()
    {
        if (Time.frameCount > shownFrame) nextRequested = true;
    }

    static T Graphic<T>(string name, Transform parent, Vector2 min, Vector2 max) where T : Graphic
    {
        var node = new GameObject(name, typeof(RectTransform), typeof(T));
        node.transform.SetParent(parent, false);
        var graphic = node.GetComponent<T>();
        var rect = graphic.rectTransform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return graphic;
    }

    static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, float size, Vector2 min, Vector2 max)
    {
        var label = Graphic<TextMeshProUGUI>(name, parent, min, max);
        label.font = font;
        label.fontSize = size;
        label.color = new Color(.94f,.91f,.83f);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }
}
