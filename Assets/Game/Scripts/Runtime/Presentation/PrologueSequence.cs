using System;
using UnityEngine;

// Images, captions and recordings stay paired when the order changes.
public sealed class PrologueSequence : ScriptableObject
{
    [Serializable]
    public class Shot
    {
        public Texture2D image;
        public AudioClip narration;
        [TextArea] public string caption;
    }

    public Shot[] shots;
}
