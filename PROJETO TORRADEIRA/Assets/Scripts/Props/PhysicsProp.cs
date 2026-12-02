using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

// Caixas, livros e fichários com física de verdade: o jogador esbarra ou pisa e eles se mexem.
// Configurado sozinho quando a cena carrega (não precisa mexer na cena).
// Otimização:
// - todos começam DORMINDO: corpo parado não custa nada na física; só acorda quando tocado;
// - BoxCollider (nunca MeshCollider), colisão discreta, sem interpolação;
// - dorme rápido de novo (sleepThreshold maior) e não "explode" se começou encostado em algo;
// - som de impacto com limite global por segundo e só perto do jogador.
public class PhysicsProp : MonoBehaviour
{
    // nomes dos modelos de caixas, livros e fichários usados no mapa
    private static readonly Regex PropName = new Regex(
        @"^(box\d+_|cardboard_box|SM_WoodBox|SM_CardboardBox|books?\d|Books [AB]\b|binders?\d|GenericBook|BookProgramming)",
        RegexOptions.IgnoreCase);

    private const float MaxSize = 1.4f;          // maior que isso é móvel/pilha grande: fica parado
    private const float CardboardDensity = 90f;  // kg/m³ (caixa com alguma coisa dentro)
    private const float BookDensity = 650f;
    private const float SleepThreshold = 0.03f;
    private const float FarSimDistance = 35f;    // longe do jogador: congela (kinematic) por garantia

    private static AudioClip thud;
    private static float soundBudgetReset;
    private static int soundsThisWindow;
    private static Transform player;

    private Rigidbody body;
    private float nextFarCheck;
    private bool frozenFar;

    public static bool IsPropName(string name) => PropName.IsMatch(name);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SetupScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SetupScene(scene);

    private static void SetupScene(Scene scene)
    {
        if (scene.name != "Principal") return;
        player = null;
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                if (TryMakeProp(r)) count++;
        Debug.Log($"PhysicsProp: {count} caixas/livros com física.");
    }

    private static bool TryMakeProp(MeshRenderer r)
    {
        GameObject go = r.gameObject;
        if (!IsPropName(go.name) || go.GetComponent<PhysicsProp>() != null) return false;
        if (go.GetComponentInParent<Rigidbody>() != null) return false;               // já tem física/coletável
        if (go.GetComponentInParent<IInteractable>() != null) return false;           // peças, fitas, etc.
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;

        Bounds local = mf.sharedMesh.bounds;
        Vector3 size = Vector3.Scale(local.size, Abs(go.transform.lossyScale));
        if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > MaxSize) return false;

        // corpo dinâmico precisa de collider convexo: troca o MeshCollider por caixa
        foreach (MeshCollider mc in go.GetComponents<MeshCollider>()) DestroyImmediate(mc); // antes do Rigidbody
        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null || box.isTrigger)
        {
            box = go.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = Vector3.Max(local.size, Vector3.one * 0.01f);
        }

        bool book = Regex.IsMatch(go.name, "book|binder", RegexOptions.IgnoreCase);
        float volume = Mathf.Max(size.x * size.y * size.z, 0.0005f);

        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = Mathf.Clamp(volume * (book ? BookDensity : CardboardDensity), 0.3f, 15f);
        rb.linearDamping = 0.15f;
        rb.angularDamping = 0.4f;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.sleepThreshold = SleepThreshold;
        rb.maxDepenetrationVelocity = 0.5f;
        rb.Sleep();

        go.AddComponent<PhysicsProp>().body = rb;
        return true;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private void Update()
    {
        // só a cada ~1 s e só quando acordado ou congelado: barato mesmo com muitos
        if (Time.time < nextFarCheck) return;
        nextFarCheck = Time.time + Random.Range(0.8f, 1.2f);
        if (!frozenFar && body.IsSleeping()) return;

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }
        bool far = (player.position - transform.position).sqrMagnitude > FarSimDistance * FarSimDistance;
        if (far != frozenFar)
        {
            frozenFar = far;
            body.isKinematic = far;
            if (!far) body.Sleep();
        }
    }

    // Empurrão vindo do jogador (CharacterController não empurra Rigidbody sozinho).
    public static void PushFromPlayer(ControllerColliderHit hit, Vector3 playerVelocity)
    {
        Rigidbody rb = hit.rigidbody;
        if (rb == null || rb.isKinematic || hit.collider.GetComponent<PhysicsProp>() == null) return;

        if (hit.moveDirection.y < -0.5f)
        {
            // pisando em cima: o peso inclina/afunda o objeto
            rb.AddForceAtPosition(Vector3.down * 120f, hit.point, ForceMode.Force);
            return;
        }

        Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        float speed = new Vector3(playerVelocity.x, 0f, playerVelocity.z).magnitude;
        if (dir.sqrMagnitude < 0.0001f || speed < 0.2f) return;
        // força parecida com a de uma pessoa andando: caixa leve voa, pesada só arrasta
        rb.AddForceAtPosition(dir.normalized * Mathf.Min(speed * 45f, 300f), hit.point, ForceMode.Force);
    }

    private void OnCollisionEnter(Collision c)
    {
        float impact = c.relativeVelocity.magnitude;
        if (impact < 1.2f) return;
        if (Time.unscaledTime > soundBudgetReset) { soundBudgetReset = Time.unscaledTime + 0.25f; soundsThisWindow = 0; }
        if (soundsThisWindow >= 2) return;
        if (player != null && (player.position - transform.position).sqrMagnitude > 15f * 15f) return;
        if (thud == null) thud = Resources.Load<AudioClip>("Sfx/camera_drop");
        if (thud == null) return;
        soundsThisWindow++;
        float k = Mathf.Clamp01((impact - 1.2f) / 5f);
        AudioSource.PlayClipAtPoint(thud, c.GetContact(0).point, Mathf.Lerp(0.15f, 0.6f, k) * GameSettings.AmbientVolume);
    }
}
