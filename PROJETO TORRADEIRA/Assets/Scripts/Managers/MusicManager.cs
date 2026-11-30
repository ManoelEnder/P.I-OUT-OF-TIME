using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MusicManager : MonoBehaviour
{
    public static MusicManager instance;

    private static readonly string[] MusicScenes = { "TelaInicio", "Menu", "Credits", "Agradecimentos" };

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip musica;

    private Coroutine fadeCoroutine;
    private float baseVolume = -1f;
    private float fadeLevel = 1f;

    public static bool IsMusicScene(string sceneName) => System.Array.IndexOf(MusicScenes, sceneName) >= 0;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        if (baseVolume < 0f) baseVolume = audioSource.volume;
        audioSource.ignoreListenerVolume = true;
        audioSource.ignoreListenerPause = true;
        audioSource.clip = musica;
        audioSource.loop = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
    }

    private void Start()
    {
        if (IsMusicScene(SceneManager.GetActiveScene().name)) FadeIn(0.6f);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (IsMusicScene(scene.name))
        {
            if (!audioSource.isPlaying || fadeCoroutine != null) FadeIn(1.2f);
        }
        else if (audioSource.isPlaying)
        {
            FadeOut(0.3f);
        }
    }

    public void OnSceneChangeStarted(string nextScene, float duration)
    {
        if (!IsMusicScene(nextScene) && audioSource.isPlaying) FadeOut(duration);
    }

    private static float MasterVolume => PlayerPrefs.GetFloat("GameVolume", 1f);

    private float TargetVolume => baseVolume * GameSettings.MusicVolume * MasterVolume;

    public void ApplyChannelVolume()
    {
        if (audioSource == null) return;
        if (baseVolume < 0f) baseVolume = audioSource.volume;
        audioSource.volume = TargetVolume * fadeLevel;
    }

    public void FadeIn(float duration)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        if (!audioSource.isPlaying)
        {
            fadeLevel = 0f;
            ApplyChannelVolume();
            audioSource.Play();
        }
        fadeCoroutine = StartCoroutine(FadeTo(1f, duration, false));
    }

    public void FadeOut(float duration)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(FadeTo(0f, duration, true));
    }

    private IEnumerator FadeTo(float target, float duration, bool stopAtEnd)
    {
        float from = fadeLevel;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            fadeLevel = Mathf.Lerp(from, target, t / duration);
            ApplyChannelVolume();
            yield return null;
        }
        fadeLevel = target;
        ApplyChannelVolume();
        if (stopAtEnd) audioSource.Stop();
        fadeCoroutine = null;
    }
}
