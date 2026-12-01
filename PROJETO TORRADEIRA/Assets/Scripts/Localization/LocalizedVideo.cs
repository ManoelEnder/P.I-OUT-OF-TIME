using UnityEngine;
using UnityEngine.Video;

// Vídeos com texto desenhado têm uma versão por idioma em Resources/Video/<nome>_<en|es>.mp4.
// Português usa o vídeo original.
public static class LocalizedVideo
{
    public static VideoClip Load(string baseName, VideoClip fallback = null)
    {
        string code = LanguageEggs.Code;
        if (code != "pt")
        {
            VideoClip clip = Resources.Load<VideoClip>("Video/" + baseName + "_" + code);
            if (clip != null) return clip;
        }
        if (fallback != null) return fallback;
        return Resources.Load<VideoClip>("Video/" + baseName);
    }
}
