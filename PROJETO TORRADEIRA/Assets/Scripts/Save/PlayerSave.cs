using UnityEngine;

// Save antigo (F5/F9 e salvamento a cada 3 min) foi substituido pelo GameSave.
// O componente continua na cena so para nao virar "Missing Script"; ele se desliga sozinho.
public class PlayerSave : MonoBehaviour
{
    private void Awake()
    {
        enabled = false;
    }
}
