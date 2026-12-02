using System;
using UnityEngine;

[CreateAssetMenu(menuName = "AINPC/Audio library")]
public sealed class GameAudioLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Cue
    {
        public string name;
        public AudioClip[] clips;
    }
    public Cue[] cues = Array.Empty<Cue>();

    public AudioClip Pick(string name)
    {
        foreach (var cue in cues)
            if (cue.name == name && cue.clips != null && cue.clips.Length > 0)
                return cue.clips[UnityEngine.Random.Range(0, cue.clips.Length)];
        return null;
    }
}
