using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MusicManager : MonoBehaviour
{
    public static MusicManager instance;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip musica;

    private AudioSource a, b;
    private AudioSource current;
    private string currentTrack;
    private Coroutine fadeCoroutine;
    private float level;

    private const float BaseVolume = 0.55f;

    public static string TrackFor(string sceneName) => sceneName switch
    {
        "TelaInicio" => "music_title",
        "Menu" => "music_menu",
        "Credits" => "music_credits",
        _ => null,
    };

    public static bool IsMusicScene(string sceneName) => TrackFor(sceneName) != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureFor(SceneManager.GetActiveScene().name);
        // Cria tambem quando o jogo comecou numa cena sem musica (ex.: Principal) e depois chega no menu.
        SceneManager.sceneLoaded -= OnAnySceneLoaded;
        SceneManager.sceneLoaded += OnAnySceneLoaded;
    }

    private static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) EnsureFor(scene.name);
    }

    private static void EnsureFor(string sceneName)
    {
        if (instance != null || !IsMusicScene(sceneName)) return;
        new GameObject("MusicManager").AddComponent<MusicManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        a = audioSource != null ? audioSource : gameObject.AddComponent<AudioSource>();
        b = gameObject.AddComponent<AudioSource>();
        foreach (AudioSource s in new[] { a, b })
        {
            s.playOnAwake = false;
            s.Stop();
            s.loop = true;
            s.spatialBlend = 0f;
            s.ignoreListenerVolume = true;
            s.ignoreListenerPause = true;
            s.volume = 0f;
        }
        current = a;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
    }

    private void Start() => PlayFor(SceneManager.GetActiveScene().name, 0.8f);

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) PlayFor(scene.name, 1.2f);
    }

    public void OnSceneChangeStarted(string nextScene, float duration)
    {
        string next = TrackFor(nextScene);
        if (next == null) FadeTo(null, duration);
        else if (next != currentTrack) FadeTo(next, duration * 2f);
    }

    private void PlayFor(string sceneName, float duration)
    {
        string track = TrackFor(sceneName);
        // Se o fade para essa faixa ja esta rodando (comecou no LoadingScreen), nao reinicia:
        // reiniciar trocava para a fonte parada e o menu ficava mudo depois de uma cena sem musica.
        if (track == currentTrack && (track == null || fadeCoroutine != null || current.isPlaying)) return;
        FadeTo(track, duration);
    }

    private AudioClip Load(string track)
    {
        AudioClip clip = Resources.Load<AudioClip>("Music/" + track);
        return clip != null ? clip : musica;
    }

    private void FadeTo(string track, float duration)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(Crossfade(track, duration));
    }

    private IEnumerator Crossfade(string track, float duration)
    {
        AudioSource from = current;
        AudioSource to = null;
        if (track != null && track != currentTrack)
        {
            to = current == a ? b : a;
            to.clip = Load(track);
            to.volume = 0f;
            if (to.clip != null) to.Play();
        }
        else if (track != null)
        {
            to = current;
            from = null;
            if (!to.isPlaying)
            {
                to.clip = Load(track);
                to.volume = 0f;
                level = 0f;
                if (to.clip != null) to.Play();
            }
        }
        currentTrack = track;
        float fromStart = from != null ? from.volume : 0f;
        float startLevel = to == current ? level : 0f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            if (from != null && from != to) from.volume = fromStart * (1f - k);
            if (to != null)
            {
                level = Mathf.Lerp(startLevel, 1f, k);
                to.volume = Target * level;
            }
            yield return null;
        }
        if (from != null && from != to) { from.volume = 0f; from.Stop(); }
        if (to != null) { level = 1f; to.volume = Target; current = to; }
        else level = 0f;
        fadeCoroutine = null;
    }

    public static float Target => BaseVolume * GameSettings.MusicVolume * PlayerPrefs.GetFloat("GameVolume", 1f);

    public void ApplyChannelVolume()
    {
        if (fadeCoroutine == null && current != null && current.isPlaying) current.volume = Target * level;
    }

    public void FadeOut(float duration) => FadeTo(null, duration);
}
