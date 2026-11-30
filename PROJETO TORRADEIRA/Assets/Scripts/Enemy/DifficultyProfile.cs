using UnityEngine;

// Valores do Enemy por dificuldade (Resources/Difficulty/Easy, Normal, Hard).
// Trocar a dificuldade nas opcoes aplica na hora.
[CreateAssetMenu(menuName = "OUT OF TIME/Dificuldade", fileName = "Difficulty")]
public class DifficultyProfile : ScriptableObject
{
    [Header("Velocidade")]
    public float chaseSpeed = 4.6f;
    public float roamingSpeed = 2.2f;
    public float searchSpeed = 3.2f;

    [Header("Visao")]
    public float visionDistance = 16f;
    public float visionAngle = 120f;
    public float peripheralDistance = 6f;
    public float reactionTime = 0.25f;
    public float loseSightGrace = 1.2f;
    [Tooltip("Com a lanterna ligada, a visao dele alcanca esta vezes mais longe.")]
    public float flashlightVisionMultiplier = 1.6f;

    [Header("Audicao")]
    public float hearWalk = 3f;
    public float hearSprint = 11f;

    [Header("Busca")]
    public float searchDuration = 8f;
    [Tooltip("Chance de abrir o esconderijo quando viu o jogador entrando.")]
    [Range(0f, 1f)] public float hideCheckChance = 0.5f;

    public static DifficultyProfile Current
    {
        get
        {
            string name = GameSettings.Difficulty.ToString();
            if (cached == null || cachedName != name)
            {
                cached = Resources.Load<DifficultyProfile>("Difficulty/" + name);
                cachedName = name;
                if (cached == null) cached = CreateInstance<DifficultyProfile>();
            }
            return cached;
        }
    }

    private static DifficultyProfile cached;
    private static string cachedName;
}
