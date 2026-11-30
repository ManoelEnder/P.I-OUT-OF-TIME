using TMPro;
using UnityEngine;

public class LoadingScreenArt : ScriptableObject
{
    public TMP_FontAsset font;
    public Texture2D tapeDeck;
    public Texture2D tapeReel;

    [Header("Sons")]
    public AudioClip tapeRewind;
    public AudioClip tapeClick;
    public AudioClip radioStatic;
    public AudioClip doorCreak;
    public AudioClip cameraOn;
    public AudioClip cameraOff;
}
