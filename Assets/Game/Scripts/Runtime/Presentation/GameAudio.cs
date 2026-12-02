using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GameAudio : MonoBehaviour
{
    static GameAudio instance;
    readonly Dictionary<string, float> lastPlayed = new();
    AudioSource music;
    AudioSource effects;
    GameAudioLibrary library;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        instance = new GameObject("Game audio").AddComponent<GameAudio>();
        DontDestroyOnLoad(instance.gameObject);
    }

    void Awake()
    {
        library = Resources.Load<GameAudioLibrary>("Audio/GameAudioLibrary");
        music = gameObject.AddComponent<AudioSource>();
        effects = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = effects.playOnAwake = false;
        music.loop = true;
        music.volume = 0.3f;
        effects.volume = 0.6f;
        SceneManager.sceneLoaded += SceneLoaded;
        SetMusic(SceneManager.GetActiveScene().name);
    }

    void SceneLoaded(Scene scene, LoadSceneMode mode) => SetMusic(scene.name);

    void SetMusic(string scene)
    {
        if (library == null) return;
        string theme = scene.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0 ||
            scene.IndexOf("Arena", StringComparison.OrdinalIgnoreCase) >= 0 ? "boss"
            : scene.IndexOf("Hunt", StringComparison.OrdinalIgnoreCase) >= 0 ? "field"
            : scene.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 ? "title" : "village";
        var clip = library.Pick(theme);
        if (clip == music.clip && music.isPlaying) return;
        music.clip = clip;
        if (clip != null) music.Play();
    }

    public static void Play(string cue)
    {
        if (instance == null || instance.library == null) return;
        if (instance.lastPlayed.TryGetValue(cue, out float time) && Time.unscaledTime - time < 0.07f) return;
        var clip = instance.library.Pick(cue);
        if (clip == null) return;
        instance.lastPlayed[cue] = Time.unscaledTime;
        instance.effects.PlayOneShot(clip);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        if (instance == this) instance = null;
    }
}
