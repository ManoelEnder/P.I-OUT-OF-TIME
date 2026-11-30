using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Save de progresso da cena Principal (para o "CONTINUAR" do menu).
// Salva sozinho: quando algo muda (foto, peca, local, bateria, album), a cada 45 s, ao voltar
// ao menu pela pausa e ao fechar o jogo. Nunca salva durante a intro nem morto.
// Guarda: posicao do jogador, missoes, pecas e baterias coletadas, bateria da camera,
// fotos do album (PNG) e quantas vezes o cientista ja te salvou.
// Ao terminar o jogo (entregar as pecas) o save e apagado.
public class GameSave : MonoBehaviour
{
    [Serializable]
    private class Data
    {
        public int version = 2;
        public long savedAt;           // DateTime.Ticks (UTC) do ultimo save
        public int piecesRequired, photosRequired;
        public float px, py, pz, ry;
        public int photos, pieces, battery = -1, photoCount, deaths;
        public List<string> locations = new List<string>();
        public List<string> collectedPieces = new List<string>();
        public List<string> collectedBatteries = new List<string>();
        public List<string> album = new List<string>(); // PNG em base64
        public List<int> tapes = new List<int>();       // fitas VHS encontradas
    }

    private const string GameScene = "Principal";
    // ---------- Slots ----------
    // 3 slots: progresso_1.json ... progresso_3.json. O save antigo (progresso.json, um slot so)
    // vira o slot 1 na primeira vez (migracao, versao 1 -> 2).
    public const int SlotCount = 3;
    public static int ActiveSlot { get; set; } = 1;

    private static string SlotPath(int slot) => Path.Combine(Application.persistentDataPath, "progresso_" + slot + ".json");
    private static string FilePath => SlotPath(ActiveSlot);
    private static string LegacyPath => Path.Combine(Application.persistentDataPath, "progresso.json");

    public static bool SlotExists(int slot) { Migrate(); return File.Exists(SlotPath(slot)); }

    public static bool Exists
    {
        get
        {
            for (int i = 1; i <= SlotCount; i++)
                if (SlotExists(i)) return true;
            return false;
        }
    }

    public static bool Continuing { get; private set; }

    public struct SlotInfo
    {
        public bool used;
        public int photos, photosRequired, pieces, piecesRequired;
        public DateTime savedAt;
    }

    public static SlotInfo Peek(int slot)
    {
        SlotInfo info = new SlotInfo();
        if (!SlotExists(slot)) return info;
        try
        {
            Data d = JsonUtility.FromJson<Data>(File.ReadAllText(SlotPath(slot)));
            info.used = d != null;
            if (d == null) return info;
            info.photos = d.photos;
            info.pieces = d.pieces;
            info.photosRequired = d.photosRequired;
            info.piecesRequired = d.piecesRequired;
            info.savedAt = d.savedAt > 0 ? new DateTime(d.savedAt, DateTimeKind.Utc).ToLocalTime() : File.GetLastWriteTime(SlotPath(slot));
        }
        catch (Exception e) { Debug.LogWarning("GameSave: slot " + slot + " invalido: " + e.Message); }
        return info;
    }

    public static int MostRecentSlot()
    {
        int best = -1;
        DateTime when = DateTime.MinValue;
        for (int i = 1; i <= SlotCount; i++)
        {
            SlotInfo s = Peek(i);
            if (s.used && s.savedAt > when) { when = s.savedAt; best = i; }
        }
        return best;
    }

    private static bool migrated;

    private static void Migrate()
    {
        if (migrated) return;
        migrated = true;
        try
        {
            if (File.Exists(LegacyPath) && !File.Exists(SlotPath(1)))
                File.Move(LegacyPath, SlotPath(1));
        }
        catch (Exception e) { Debug.LogWarning("GameSave: migracao falhou: " + e.Message); }
    }

    public static void ContinueGame(int slot)
    {
        ActiveSlot = slot;
        Continuing = true;
        LoadingScreen.Load(GameScene);
    }

    // Novo jogo no slot (apaga o que tinha): abre a cutscene de abertura.
    public static void NewGame(int slot)
    {
        ActiveSlot = slot;
        Continuing = false;
        Delete(slot);
        LoadingScreen.Load("IntroCutsceneVideo");
    }

    public static void Delete(int slot)
    {
        try { if (File.Exists(SlotPath(slot))) File.Delete(SlotPath(slot)); }
        catch (Exception e) { Debug.LogWarning("GameSave: " + e.Message); }
    }

    private static GameSave instance;
    private float nextPeriodic;
    private string lastSignature;
    private bool ready;

    // ---------- API ----------
    // Continuar = slot salvo mais recentemente.
    public static void ContinueGame()
    {
        int slot = MostRecentSlot();
        if (slot > 0) ContinueGame(slot);
    }

    public static void Delete()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); }
        catch (Exception e) { Debug.LogWarning("GameSave: " + e.Message); }
    }

    public static void SaveNow()
    {
        if (instance != null) instance.Save(false);
    }

    // ---------- Instalacao ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded += (s, m) => TryInstall(s);
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void TryInstall(Scene s)
    {
        if (s.name != GameScene)
        {
            Continuing = false;
            return;
        }
        if (FindFirstObjectByType<GameSave>() != null) return;
        new GameObject("GameSave").AddComponent<GameSave>();
    }

    private IEnumerator Start()
    {
        instance = this;
        // Espera os sistemas da cena iniciarem (eles zeram os contadores no Start).
        yield return null;
        yield return null;
        if (Continuing)
        {
            Load();
            Continuing = false;
        }
        lastSignature = Signature();
        nextPeriodic = Time.unscaledTime + 45f;
        ready = true;
    }

    private float nextCheck;

    private void Update()
    {
        if (!ready || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 1f;
        if (!CanSave()) return;
        string sig = Signature();
        if (sig != lastSignature || Time.unscaledTime >= nextPeriodic)
            Save(sig != lastSignature);
    }

    private void OnApplicationQuit()
    {
        if (ready) Save(false);
    }

    private static bool CanSave()
    {
        if (DefeatController.IsDefeated || PauseMenu.IsPaused) return false;
        MissionSystem m = FindFirstObjectByType<MissionSystem>();
        if (m != null && m.Delivered) return false;
        TimeTravelIntro intro = FindFirstObjectByType<TimeTravelIntro>();
        if (intro != null && intro.enabled && Time.timeScale <= 0f) return false;
        return FindFirstObjectByType<PlayerMovement>() != null;
    }

    // Resumo do progresso: se mudou, salva na hora.
    private static string Signature()
    {
        MissionSystem m = FindFirstObjectByType<MissionSystem>();
        AlbumController a = FindFirstObjectByType<AlbumController>();
        CameraBattery b = FindFirstObjectByType<CameraBattery>();
        int pieces = 0, batteries = 0;
        foreach (TemporalObjectPickup p in FindObjectsByType<TemporalObjectPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.IsCollected) pieces++;
        foreach (BatteryPickup p in FindObjectsByType<BatteryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!p.gameObject.activeSelf) batteries++;
        return (m != null ? m.GetPhotoCount() + "/" + m.GetPieceCount() + "/" + m.GetLocationCount() : "-") + "|" +
               pieces + "|" + batteries + "|" + (a != null ? a.Count : 0) + "|" + (b != null ? b.Current : 0) + "|" + VhsTape.CollectedCount;
    }

    // ---------- Salvar ----------
    private void Save(bool showIndicator)
    {
        if (!CanSave()) return;
        try
        {
            Data d = new Data();
            PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
            Vector3 p = player.transform.position;
            d.px = p.x; d.py = p.y; d.pz = p.z;
            d.ry = player.transform.eulerAngles.y;

            MissionSystem m = FindFirstObjectByType<MissionSystem>();
            if (m != null)
            {
                d.photos = m.GetPhotoCount();
                d.pieces = m.GetPieceCount();
                d.locations.AddRange(m.PhotographedLocationIds);
                d.piecesRequired = m.PiecesRequired;
                d.photosRequired = m.PhotosRequired;
            }
            foreach (TemporalObjectPickup t in FindObjectsByType<TemporalObjectPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.IsCollected) d.collectedPieces.Add(Id(t.transform));
            foreach (BatteryPickup t in FindObjectsByType<BatteryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!t.gameObject.activeSelf) d.collectedBatteries.Add(Id(t.transform));

            CameraBattery b = FindFirstObjectByType<CameraBattery>();
            if (b != null) d.battery = b.Current;
            CameraPhotoData pd = FindFirstObjectByType<CameraPhotoData>();
            if (pd != null) d.photoCount = pd.PhotoCount;
            AlbumController a = FindFirstObjectByType<AlbumController>();
            if (a != null)
                foreach (AlbumPhoto ph in a.Photos)
                    if (ph != null && ph.Texture != null && ph.Texture.isReadable)
                        d.album.Add(Png(ph.Texture));
            d.deaths = PlayerRespawn.Deaths;
            d.tapes.AddRange(VhsTape.Collected);

            d.savedAt = DateTime.UtcNow.Ticks;
            string json = JsonUtility.ToJson(d);
            string path = FilePath;
            // Escrever no disco fora da thread principal (sem engasgo ao salvar).
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    string tmp = path + ".tmp";
                    File.WriteAllText(tmp, json);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
                }
                catch (Exception e) { Debug.LogWarning("GameSave: " + e.Message); }
            });
            lastSignature = Signature();
            nextPeriodic = Time.unscaledTime + 45f;
            if (showIndicator) SaveIndicator.Show();
        }
        catch (Exception e)
        {
            Debug.LogWarning("GameSave: nao foi possivel salvar: " + e.Message);
        }
    }

    // ---------- Carregar ----------
    private void Load()
    {
        Data d;
        try { d = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)); }
        catch (Exception e) { Debug.LogWarning("GameSave: save invalido: " + e.Message); return; }
        if (d == null) return;

        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(d.px, d.py, d.pz), Quaternion.Euler(0f, d.ry, 0f));
            if (cc != null) cc.enabled = true;
            Physics.SyncTransforms();
        }

        HashSet<string> pieces = new HashSet<string>(d.collectedPieces);
        foreach (TemporalObjectPickup t in FindObjectsByType<TemporalObjectPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (pieces.Contains(Id(t.transform))) t.RestoreCollected();
        HashSet<string> batteries = new HashSet<string>(d.collectedBatteries);
        foreach (BatteryPickup t in FindObjectsByType<BatteryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (batteries.Contains(Id(t.transform))) t.gameObject.SetActive(false);

        MissionSystem m = FindFirstObjectByType<MissionSystem>();
        if (m != null) m.RestoreProgress(d.photos, d.pieces, d.locations);

        CameraBattery b = FindFirstObjectByType<CameraBattery>();
        if (b != null && d.battery >= 0) b.SetCurrent(d.battery);
        CameraPhotoData pd = FindFirstObjectByType<CameraPhotoData>();
        if (pd != null) pd.SetPhotoCount(d.photoCount);

        AlbumController a = FindFirstObjectByType<AlbumController>();
        if (a != null)
            foreach (string png in d.album)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(Convert.FromBase64String(png), false))
                {
                    tex.filterMode = FilterMode.Point;
                    a.AddPhoto(tex);
                }
            }

        PlayerRespawn.RestoreDeaths(d.deaths);
        if (d.tapes != null) VhsTape.Restore(d.tapes);

        // O inimigo comeca longe e com um tempinho antes de cacar.
        TemporalEraserController enemy = FindFirstObjectByType<TemporalEraserController>();
        if (enemy != null) enemy.ResetToStart(6f);
    }

    // PNG de cada foto so e gerado uma vez (antes era a cada save).
    private static readonly Dictionary<Texture2D, string> pngCache = new Dictionary<Texture2D, string>();

    private static string Png(Texture2D tex)
    {
        if (!pngCache.TryGetValue(tex, out string b64))
        {
            b64 = Convert.ToBase64String(tex.EncodeToPNG());
            pngCache[tex] = b64;
        }
        return b64;
    }

    // Identificador estavel: nome + posicao inicial (as pecas e baterias nao se movem).
    private static string Id(Transform t)
    {
        Vector3 p = t.position;
        return t.name + "@" + Mathf.RoundToInt(p.x * 10f) + "," + Mathf.RoundToInt(p.y * 10f) + "," + Mathf.RoundToInt(p.z * 10f);
    }
}

// "● SALVANDO" pequeno no canto, estilo OSD de fita.
public class SaveIndicator : MonoBehaviour
{
    private CanvasGroup group;
    private float t;

    public static void Show()
    {
        SaveIndicator old = FindFirstObjectByType<SaveIndicator>();
        if (old != null) { old.t = 0f; return; }

        GameObject go = new GameObject("SaveIndicator", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 31100;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.matchWidthOrHeight = 0.5f;
        SaveIndicator s = go.AddComponent<SaveIndicator>();
        s.group = go.AddComponent<CanvasGroup>();
        s.group.alpha = 0f;

        TextMeshProUGUI text = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(go.transform, false);
        LoadingScreenArt art = Resources.Load<LoadingScreenArt>("LoadingScreenArt");
        if (art != null && art.font != null) text.font = art.font;
        text.text = "<color=#D23A32>●</color> SALVANDO";
        text.fontSize = 28f;
        text.alignment = TextAlignmentOptions.BottomRight;
        text.outlineWidth = 0.12f;
        text.outlineColor = new Color32(0, 0, 0, 230);
        text.raycastTarget = false;
        RectTransform r = text.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
        r.anchoredPosition = new Vector2(-40f, 36f);
        r.sizeDelta = new Vector2(400f, 40f);
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        bool blink = !FlashSettings.Enabled || Mathf.Repeat(t * 2f, 1f) < 0.7f;
        group.alpha = t < 1.6f ? (blink ? 1f : 0.35f) : 1f - (t - 1.6f) / 0.4f;
        if (t > 2f) Destroy(gameObject);
    }
}
