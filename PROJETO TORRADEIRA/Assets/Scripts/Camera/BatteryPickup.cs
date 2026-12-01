using UnityEngine;

public class BatteryPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private int amount = 1;

    private PhotoCamera playerCamera;

    private void Start()
    {
        FindPlayerCamera();
    }

    private void OnEnable()
    {
        FindPlayerCamera();
    }

    public bool CanInteract()
    {
        FindPlayerCamera();

        return playerCamera != null;
    }

    public string GetInteractionMessage()
    {
        FindPlayerCamera();

        if (playerCamera == null)
        {
            return string.Empty;
        }

        if (playerCamera.IsBatteryFull())
        {
            return "Bateria cheia";
        }

        return "E para coletar";
    }

    public void Interact()
    {
        FindPlayerCamera();

        if (playerCamera == null)
        {
            return;
        }

        if (playerCamera.IsBatteryFull())
        {
            UiSound.Play(UiSound.Kind.Denied, 0.5f);
            return;
        }

        playerCamera.AddBattery(amount);
        UiSound.Play(UiSound.Kind.Battery);

        if (InteractionUI.Instance != null)
        {
            InteractionUI.Instance.Hide();
        }

        gameObject.SetActive(false);
    }

    private void FindPlayerCamera()
    {
        if (playerCamera == null)
        {
            playerCamera = FindFirstObjectByType<PhotoCamera>();
        }
    }
}
