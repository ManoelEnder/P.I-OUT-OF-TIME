using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class AlbumController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject albumPanel;
    [SerializeField] private Transform photoContainer;
    [SerializeField] private GameObject photoPrefab;
    [SerializeField] private GameObject crosshair;

    [Header("Delete Confirmation")]
    [SerializeField] private GameObject deleteConfirmationPanel;
    [SerializeField] private TMP_Text deleteConfirmationText;
    [SerializeField] private float deletedMessageDuration = 2f;

    [Header("Input")]
    [SerializeField] private Key albumKey = Key.F;

    [Header("Input Lock")]
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PhotoCamera photoCamera;

    [Header("Other Scripts")]
    [SerializeField] private MonoBehaviour pauseMenuScript;

    [Header("Album Settings")]
    [SerializeField] private int maxPhotos = 4;

    [Header("Album Layout")]
    [SerializeField] private int columns = 2;
    [SerializeField] private int rows = 2;

    private readonly List<AlbumPhoto> photos =
        new List<AlbumPhoto>();

    private readonly List<AlbumPhotoSlot> slots =
        new List<AlbumPhotoSlot>();

    private int selectedIndex = -1;

    private FieldJournal journal;
    public FieldJournal Journal => journal;
    private int currentPage;

    private bool confirmingDelete;
    private Coroutine deletedMessageCoroutine;

    public IReadOnlyList<AlbumPhoto> Photos =>
        photos;

    public int SelectedIndex =>
        selectedIndex;

    public bool IsAlbumOpen =>
        albumPanel != null &&
        albumPanel.activeSelf;

    private int PhotosPerPage =>
        columns * rows;

    void Start()
    {
        journal = GetComponent<FieldJournal>();
        if (journal == null)
            journal = gameObject.AddComponent<FieldJournal>();

        TMP_FontAsset font = deleteConfirmationText != null ? deleteConfirmationText.font : null;
        journal.Init(albumPanel, photoContainer, font);

        GridLayoutGroup grid = photoContainer != null ? photoContainer.GetComponent<GridLayoutGroup>() : null;
        if (grid != null && photoContainer is RectTransform area)
        {
            Canvas.ForceUpdateCanvases();
            Vector2 size = area.rect.size;
            if (size.x < 10f || size.y < 10f)
                size = new Vector2(640f, 520f);
            grid.padding = new RectOffset(0, 0, 124, 64);
            Vector2 spacing = new Vector2(Mathf.Max(28f, size.x * 0.06f), Mathf.Max(24f, size.y * 0.06f));
            float w = (size.x - spacing.x - grid.padding.horizontal) / columns;
            float h = (size.y - spacing.y - grid.padding.vertical) / rows;

            float cardW = Mathf.Min(w, h / 0.78f);
            grid.cellSize = new Vector2(AlbumFx.Snap(cardW), AlbumFx.Snap(cardW * 0.78f));
            grid.spacing = new Vector2(AlbumFx.Snap(spacing.x), AlbumFx.Snap(spacing.y));
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.childAlignment = TextAnchor.MiddleCenter;
        }

        if (albumPanel != null)
            albumPanel.SetActive(false);

        if (deleteConfirmationPanel != null)
            deleteConfirmationPanel.SetActive(false);

        SetCrosshairVisible(true);
        SetGameInputLocked(false);
    }

    private static bool CanOpenNow()
    {
        if (PauseMenu.IsPaused || DefeatController.IsDefeated || LoadingScreen.IsLoading || Time.timeScale <= 0f)
            return false;
        if (AssemblyStation.Instance != null && AssemblyStation.Instance.Running)
            return false;
        return !RadioMessageUI.CameraOpen;
    }

    void Update()
    {
        if (Keyboard.current == null)
            return;

        if (!IsAlbumOpen && !CanOpenNow())
            return;

        if (
            IsAlbumOpen &&
            confirmingDelete
        )
        {
            HandleDeleteConfirmation();
            return;
        }

        if (
            IsAlbumOpen &&
            GameInput.Pressed(GameInput.Pause)
        )
        {
            CloseAlbum();
            return;
        }

        if (
            GameInput.Pressed(GameInput.Album)
        )
        {
            if (!IsAlbumOpen && FirstRoomLock.Deny())
                return;
            ToggleAlbum();
            return;
        }

        if (!IsAlbumOpen)
            return;

        float wheel = UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y : 0f;
        if (Mathf.Abs(wheel) > 0.01f)
        {
            TurnPage(wheel < 0f ? 1 : -1);
            return;
        }
        if (Keyboard.current.pageDownKey.wasPressedThisFrame) { TurnPage(1); return; }
        if (Keyboard.current.pageUpKey.wasPressedThisFrame) { TurnPage(-1); return; }

        HandleAlbumNavigation();

        if (
            GameInput.Pressed(GameInput.Delete)
        )
        {
            StartDeleteConfirmation();
        }
    }

    public void ToggleAlbum()
    {
        if (IsAlbumOpen)
        {
            CloseAlbum();
        }
        else
        {
            OpenAlbum();
        }
    }

    public void OpenAlbum()
    {
        OpenAlbum(0);
    }

    public void OpenMissions()
    {
        OpenAlbum(1);
    }

    public void OpenAlbum(int page)
    {
        if (albumPanel == null)
            return;

        if (PauseMenu.IsPaused)
            return;

        if (
            photoCamera != null &&
            (photoCamera.IsCameraMode || photoCamera.IsTransitioning)
        )
        {
            return;
        }

        Time.timeScale = 0f;

        albumPanel.SetActive(true);
        AlbumFx.DressBook(albumPanel.transform as RectTransform);
        AlbumFx.PlayOpen(albumPanel);

        if (pauseMenuScript != null)
            pauseMenuScript.enabled = false;

        SetCrosshairVisible(false);
        SetGameInputLocked(true);

        confirmingDelete = false;

        if (deleteConfirmationPanel != null)
            deleteConfirmationPanel.SetActive(false);

        if (
            selectedIndex < 0 &&
            photos.Count > 0
        )
        {
            selectedIndex = 0;
        }

        UpdatePageFromSelection();

        if (journal != null)
            journal.OnOpened(page);
    }

    public void CloseAlbum()
    {
        Time.timeScale = 1f;

        if (albumPanel != null)
            AlbumFx.PlayClose(albumPanel, () => { if (albumPanel != null) albumPanel.SetActive(false); });
        RemoveStamp();

        if (deleteConfirmationPanel != null)
            deleteConfirmationPanel.SetActive(false);

        confirmingDelete = false;

        if (deletedMessageCoroutine != null)
        {
            StopCoroutine(
                deletedMessageCoroutine
            );

            deletedMessageCoroutine = null;
        }

        if (pauseMenuScript != null)
            pauseMenuScript.enabled = true;

        SetCrosshairVisible(true);
        SetGameInputLocked(false);
    }

    void HandleAlbumNavigation()
    {
        if (photos.Count == 0)
            return;

        if (selectedIndex < 0)
        {
            SelectPhoto(0);
            return;
        }

        int newIndex = selectedIndex;

        // ←/→ andam foto a foto e, na borda da página, viram a página
        if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
        {
            if (selectedIndex + 1 >= photos.Count || (selectedIndex + 1) / PhotosPerPage != currentPage) { TurnPage(1); return; }
            newIndex++;
        }

        if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
        {
            if (selectedIndex <= 0 || (selectedIndex - 1) / PhotosPerPage != currentPage) { TurnPage(-1); return; }
            newIndex--;
        }

        if (
            Keyboard.current.downArrowKey.wasPressedThisFrame
        )
        {
            int targetIndex =
                selectedIndex + columns;

            if (targetIndex < photos.Count)
                newIndex = targetIndex;
        }

        if (
            Keyboard.current.upArrowKey.wasPressedThisFrame
        )
        {
            int targetIndex =
                selectedIndex - columns;

            if (targetIndex >= 0)
                newIndex = targetIndex;
        }

        if (newIndex != selectedIndex)
            SelectPhoto(newIndex);
    }

    void StartDeleteConfirmation()
    {
        if (!IsValidIndex(selectedIndex))
            return;

        if (deletedMessageCoroutine != null)
        {
            StopCoroutine(
                deletedMessageCoroutine
            );

            deletedMessageCoroutine = null;
        }

        confirmingDelete = true;

        RemoveStamp();
        AlbumPhotoSlot target = SlotAt(selectedIndex);
        if (target != null)
        {
            stamp = AlbumFx.Stamp((RectTransform)target.transform, ConfirmDelete, CancelDelete);
            return;
        }

        if (deleteConfirmationPanel != null)
            deleteConfirmationPanel.SetActive(true);

        if (deleteConfirmationText != null)
        {
            deleteConfirmationText.text =
                "Deseja apagar a foto?\n\n[Y] SIM     [N] NÃO";
        }
    }

    void HandleDeleteConfirmation()
    {
        if (
            GameInput.Pressed(GameInput.Confirm)
        )
        {
            ConfirmDelete();
            return;
        }

        if (
            GameInput.Pressed(GameInput.Cancel) ||
            GameInput.Pressed(GameInput.Pause)
        )
        {
            CancelDelete();
        }
    }

    void ConfirmDelete()
    {
        int indexToRemove =
            selectedIndex;

        confirmingDelete = false;
        RemoveStamp();

        AlbumPhotoSlot target = SlotAt(indexToRemove);
        if (target != null)
            AlbumFx.Rip((RectTransform)target.transform, () => RemovePhoto(indexToRemove));
        else
            RemovePhoto(indexToRemove);
    }

    void CancelDelete()
    {
        confirmingDelete = false;
        RemoveStamp();

        if (deleteConfirmationPanel != null)
            deleteConfirmationPanel.SetActive(false);
    }

    void ShowPhotoDeletedMessage()
    {
        if (
            deleteConfirmationPanel == null ||
            deleteConfirmationText == null
        )
        {
            return;
        }

        if (deletedMessageCoroutine != null)
        {
            StopCoroutine(
                deletedMessageCoroutine
            );
        }

        deleteConfirmationPanel.SetActive(true);

        deleteConfirmationText.text =
            "FOTO APAGADA";

        deletedMessageCoroutine =
            StartCoroutine(
                HideDeletedMessage()
            );
    }

    IEnumerator HideDeletedMessage()
    {
        yield return new WaitForSecondsRealtime(
            deletedMessageDuration
        );

        if (deleteConfirmationPanel != null)
            deleteConfirmationPanel.SetActive(false);

        deletedMessageCoroutine = null;
    }

    // Sem limite de fotos: o álbum ganha páginas novas conforme enche.
    public bool IsFull => false;

    public int Count => photos.Count;
    public int Max => int.MaxValue;
    public int Page => currentPage;
    public int PageCount => Mathf.Max(1, Mathf.CeilToInt(photos.Count / (float)PhotosPerPage));

    public void TurnPage(int dir)
    {
        int target = Mathf.Clamp(currentPage + dir, 0, PageCount - 1);
        if (target == currentPage || AlbumFx.Turning)
        {
            if (target == currentPage && !AlbumFx.Turning)
            {
                // fim do álbum: batida de capa e o livro treme para o lado em que tentou ir
                UiSound.Play(UiSound.Kind.PageBump, 0.8f);
                if (shakeRoutine != null) StopCoroutine(shakeRoutine);
                shakeRoutine = StartCoroutine(Shake(dir));
            }
            return;
        }
        int keep = selectedIndex - currentPage * PhotosPerPage;
        int sel = Mathf.Clamp(target * PhotosPerPage + (dir > 0 ? 0 : Mathf.Max(0, keep)), 0, photos.Count - 1);
        if (dir < 0) sel = Mathf.Min(target * PhotosPerPage + PhotosPerPage - 1, photos.Count - 1);
        RectTransform panelRect = albumPanel != null ? albumPanel.transform as RectTransform : null;
        if (panelRect != null && albumPanel.activeInHierarchy)
            AlbumFx.PageTurn(panelRect, dir > 0, () => SelectPhoto(sel));
        else
            SelectPhoto(sel);
    }

    private Coroutine shakeRoutine;
    private Vector2 shakeHome;
    private bool shaking;

    private IEnumerator Shake(int dir)
    {
        RectTransform rt = albumPanel != null ? albumPanel.transform as RectTransform : null;
        if (rt == null) yield break;
        if (!shaking) shakeHome = rt.anchoredPosition;
        shaking = true;
        const float duration = 0.38f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            float decay = (1f - k) * (1f - k);
            float x = (Mathf.Sin(k * Mathf.PI * 7f) * 16f + dir * 10f * Mathf.Sin(k * Mathf.PI)) * decay * GameSettings.ShakeScale;
            rt.anchoredPosition = shakeHome + new Vector2(x, 0f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -dir * 1.2f * decay * Mathf.Sin(k * Mathf.PI * 5f) * GameSettings.ShakeScale);
            yield return null;
        }
        rt.anchoredPosition = shakeHome;
        rt.localRotation = Quaternion.identity;
        shaking = false;
        shakeRoutine = null;
    }

    public bool AddPhoto(Texture2D texture)
    {
        if (texture == null)
            return false;

        AlbumPhoto photo =
            new AlbumPhoto(texture);

        photos.Add(photo);

        selectedIndex =
            photos.Count - 1;

        UpdatePageFromSelection();
        return true;
    }

    public void SelectPhoto(int index)
    {
        if (!IsValidIndex(index))
            return;

        selectedIndex = index;

        int previousPage =
            currentPage;

        currentPage =
            selectedIndex / PhotosPerPage;

        if (previousPage != currentPage)
        {
            RebuildCurrentPage();
        }
        else
        {
            UpdateSelectionVisual();
        }
    }

    void UpdatePageFromSelection()
    {
        if (photos.Count == 0)
        {
            currentPage = 0;

            ClearSlots();

            return;
        }

        if (selectedIndex < 0)
            selectedIndex = 0;

        currentPage =
            selectedIndex / PhotosPerPage;

        RebuildCurrentPage();
    }

    void RebuildCurrentPage()
    {
        ClearSlots();

        if (
            photoPrefab == null ||
            photoContainer == null
        )
        {
            return;
        }

        int startIndex =
            currentPage * PhotosPerPage;

        int endIndex =
            Mathf.Min(
                startIndex + PhotosPerPage,
                photos.Count
            );

        for (
            int i = startIndex;
            i < endIndex;
            i++
        )
        {
            CreateSlot(
                photos[i],
                i
            );
        }

        for (int i = endIndex - startIndex; i < PhotosPerPage; i++)
            emptySlots.Add(AlbumFx.EmptySlot(photoContainer));

        UpdateSelectionVisual();
    }

    void CreateSlot(
        AlbumPhoto photo,
        int index
    )
    {
        GameObject slotObject =
            Instantiate(
                photoPrefab,
                photoContainer,
                false
            );

        AlbumPhotoSlot slot =
            slotObject.GetComponent<
                AlbumPhotoSlot
            >();

        if (slot == null)
        {
            slot =
                slotObject.AddComponent<
                    AlbumPhotoSlot
                >();
        }

        slot.Initialize(
            photo,
            this,
            index
        );

        slots.Add(slot);
    }

    void ClearSlots()
    {
        foreach (
            AlbumPhotoSlot slot
            in slots
        )
        {
            if (slot != null)
            {
                Destroy(
                    slot.gameObject
                );
            }
        }

        slots.Clear();

        foreach (GameObject e in emptySlots)
            if (e != null) Destroy(e);
        emptySlots.Clear();
    }

    private readonly List<GameObject> emptySlots = new List<GameObject>();
    private GameObject stamp;

    private void RemoveStamp()
    {
        if (stamp != null) Destroy(stamp);
        stamp = null;
    }

    public void RequestDelete(int index)
    {
        if (confirmingDelete) return;
        SelectPhoto(index);
        StartDeleteConfirmation();
    }

    private AlbumPhotoSlot SlotAt(int index)
    {
        foreach (AlbumPhotoSlot s in slots)
            if (s != null && s.Index == index) return s;
        return null;
    }

    void UpdateSelectionVisual()
    {
        foreach (
            AlbumPhotoSlot slot
            in slots
        )
        {
            if (slot == null)
                continue;

            slot.SetSelected(
                slot.Index == selectedIndex
            );
        }
    }

    public void RemovePhoto(int index)
    {
        if (!IsValidIndex(index))
            return;

        AlbumPhoto photo =
            photos[index];

        photos.RemoveAt(index);

        photo.Destroy();

        if (photos.Count == 0)
        {
            selectedIndex = -1;
            currentPage = 0;

            ClearSlots();

            return;
        }

        if (selectedIndex >= photos.Count)
        {
            selectedIndex =
                photos.Count - 1;
        }

        UpdatePageFromSelection();
    }

    public List<Sprite> GetSprites()
    {
        List<Sprite> result =
            new List<Sprite>();

        foreach (
            AlbumPhoto photo
            in photos
        )
        {
            result.Add(
                photo.Sprite
            );
        }

        return result;
    }

    public List<Color> GetColors()
    {
        List<Color> result =
            new List<Color>();

        foreach (
            AlbumPhoto photo
            in photos
        )
        {
            result.Add(
                photo.Color
            );
        }

        return result;
    }

    public bool HasPhotos()
    {
        return photos.Count > 0;
    }

    bool IsValidIndex(int index)
    {
        return
            index >= 0 &&
            index < photos.Count;
    }

    void OnDestroy()
    {
        if (IsAlbumOpen)
            Time.timeScale = 1f;
        if (GameInput.AlbumOnly)
        {
            GameInput.AlbumOnly = false;
            AudioListener.pause = false;
        }

        foreach (AlbumPhoto photo in photos)
            photo.Destroy();

        photos.Clear();
    }

    void SetCrosshairVisible(bool visible)
    {
        if (crosshair != null)
            crosshair.SetActive(visible);
    }

    void SetGameInputLocked(bool locked)
    {
        // álbum aberto: só ele funciona e o mundo pausa (som do jogo e legendas param junto)
        GameInput.AlbumOnly = locked;
        AudioListener.pause = locked;

        if (playerMovement != null)
            playerMovement.enabled = !locked;

        if (photoCamera != null)
            photoCamera.enabled = !locked;

        if (locked)
        {
            Cursor.visible = true;

            Cursor.lockState =
                CursorLockMode.None;
        }
        else
        {
            Cursor.visible = false;

            Cursor.lockState =
                CursorLockMode.Locked;
        }
    }
}
