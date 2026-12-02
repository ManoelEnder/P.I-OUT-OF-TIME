using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class TemporalEraserController : MonoBehaviour
{
    private enum State
    {
        Roaming,
        Chasing,
        Searching
    }

    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private TemporalEraserVision vision;

    [Header("Movement")]
    [SerializeField] private float roamingSpeed = 2f;
    [SerializeField] private float chaseSpeed = 4f;
    [SerializeField] private float roamingRadius = 15f;
    [SerializeField] private float destinationTolerance = 1f;
    [SerializeField] private float turnSpeed = 300f;
    [SerializeField] private float acceleration = 8f;

    [Header("Patrulha")]
    [Tooltip("Distancia minima ate o proximo ponto de patrulha (evita andar em circulos).")]
    [SerializeField] private float minRoamDistance = 4f;
    [Tooltip("Pausa ao chegar num ponto de patrulha, parado 'escutando'.")]
    [SerializeField] private Vector2 roamPause = new Vector2(1.2f, 3.2f);

    [Header("Percepcao")]
    [Tooltip("Tempo vendo o jogador antes de comecar a perseguir.")]
    [SerializeField] private float reactionTime = 0.35f;
    [Tooltip("Depois de perder o jogador de vista, ainda corre ate onde o viu por ultimo.")]
    [SerializeField] private float loseSightGrace = 1.2f;
    [SerializeField] private float repathInterval = 0.15f;

    [Header("Inicio")]
    [Tooltip("Segundos de jogo (pausa e intro nao contam) antes de ele comecar a se mover.")]
    [SerializeField] private float activationDelay = 12f;

    [Header("Search")]
    [SerializeField] private float searchDuration = 5f;
    [SerializeField] private float searchRadius = 8f;
    [SerializeField] private int searchAttempts = 3;
    [SerializeField] private float searchSpeed = 3f;

    [Header("Rastro e audicao")]
    [Tooltip("Segundos depois de perder de vista em que o rastro ainda esta 'fresco'.")]
    [SerializeField] private float trailFreshness = 7f;
    [SerializeField] private int trailMaxSteps = 10;
    [Tooltip("Chance de patrulhar um lugar por onde o jogador passou (0..1).")]
    [SerializeField, Range(0f, 1f)] private float trailRoamChance = 0.6f;
    [SerializeField] private float trailMemory = 150f;
    [SerializeField] private float hearSprint = 11f;
    [SerializeField] private float hearWalk = 3.5f;

    private NavMeshAgent agent;
    private State currentState;

    private Vector3 lastKnownPlayerPosition;

    private float searchTimer;
    private int currentSearchAttempt;

    private float sightTimer;
    private float lastSeenTime;
    private float nextRepath;
    private float pauseUntil;
    private float stuckTimer;

    private float activateAt;
    private float stunnedUntil;
    private bool wasStunned;

    private Vector3 startPosition;
    private Quaternion startRotation;

    private readonly System.Collections.Generic.List<Vector3> trail = new System.Collections.Generic.List<Vector3>();
    private readonly System.Collections.Generic.List<float> trailTime = new System.Collections.Generic.List<float>();
    private int trailIndex = -1;
    private int trailSteps;
    private float nextHear;
    private PlayerMovement playerMovement;

    public bool IsChasing => currentState == State.Chasing;
    public bool IsStunned => Time.time < stunnedUntil;

    private float fleeUntil, rageUntil, nextFleePath;
    public bool IsFleeing => Time.time < fleeUntil;
    public bool IsEnraged => Time.time < rageUntil;
    public void Flee(float seconds) { StopAdmiring(); fleeUntil = Time.time + seconds; nextFleePath = 0f; }
    public void Enrage(float seconds) { StopAdmiring(); rageUntil = Time.time + seconds; fleeUntil = 0f; }
    public void ClearPeeStates() { fleeUntil = 0f; rageUntil = 0f; wasFleeing = false; }

    private bool FindFleePoint(out Vector3 best)
    {
        best = transform.position;
        float bestScore = float.MinValue;
        NavMeshPath path = new NavMeshPath();
        Vector3 me = transform.position, pl = player.position;
        for (int i = 0; i < 16; i++)
        {
            Vector2 c = Random.insideUnitCircle.normalized * Random.Range(8f, 18f);
            Vector3 p = me + new Vector3(c.x, 0f, c.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;

            float closest = float.MaxValue;
            foreach (Vector3 corner in path.corners) closest = Mathf.Min(closest, Vector3.Distance(corner, pl));
            if (closest < 1.5f && Vector3.Distance(me, pl) > 3f) continue;
            float score = Vector3.Distance(hit.position, pl) - Vector3.Distance(hit.position, me) * 0.3f;
            if (score > bestScore) { bestScore = score; best = hit.position; }
        }
        return bestScore > float.MinValue;
    }

    private bool wasFleeing;

    private bool UpdateFleeing()
    {
        if (!IsFleeing)
        {
            if (wasFleeing)
            {
                wasFleeing = false;
                agent.speed = searchSpeed;
                lastKnownPlayerPosition = player.position;
                lastSeenTime = Time.time;
                StartSearching();
            }
            return false;
        }
        wasFleeing = true;
        agent.isStopped = false;
        agent.speed = chaseSpeed * 1.15f;

        bool arrived = !agent.pathPending && agent.remainingDistance <= destinationTolerance + 0.5f;
        bool stuck = agent.velocity.sqrMagnitude < 0.05f && Time.time > nextFleePath - 2.4f;
        if (Time.time >= nextFleePath || arrived || stuck)
        {
            nextFleePath = Time.time + 3f;
            if (FindFleePoint(out Vector3 dest))
                agent.SetDestination(dest);
            else
            {
                Vector3 away = transform.position - player.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -transform.forward;
                if (NavMesh.SamplePosition(transform.position + away.normalized * 10f, out NavMeshHit h, 8f, NavMesh.AllAreas))
                    agent.SetDestination(h.position);
            }
        }
        UpdateRotation();
        return true;
    }

    public void Stun(float seconds)
    {
        StopAdmiring();
        stunnedUntil = Time.time + seconds;
        sightTimer = 0f;
        if (player != null)
            lastKnownPlayerPosition = player.position;

        TemporalEraserPresence presence = GetComponent<TemporalEraserPresence>();
        if (presence != null)
            presence.Shock(Mathf.Min(seconds, 1.2f));
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        startPosition = transform.position;
        startRotation = transform.rotation;

        if (vision == null)
            vision = GetComponent<TemporalEraserVision>();

        ApplyThreatTuning();
        GameSettings.Changed += ApplyThreatTuning;
    }

    private void OnDestroy() => GameSettings.Changed -= ApplyThreatTuning;

    private void ApplyThreatTuning()
    {
        DifficultyProfile d = DifficultyProfile.Current;
        chaseSpeed = d.chaseSpeed;
        roamingSpeed = d.roamingSpeed;
        searchSpeed = d.searchSpeed;
        reactionTime = d.reactionTime;
        loseSightGrace = d.loseSightGrace;
        searchDuration = d.searchDuration;
        searchAttempts = Mathf.Clamp(searchAttempts, 2, 4);
        hearSprint = d.hearSprint;
        hearWalk = d.hearWalk;
        activationDelay = Mathf.Min(activationDelay, 3f);
    }

    public string StateName => currentState.ToString();
    public float SightProgress => reactionTime > 0f ? Mathf.Clamp01(sightTimer / reactionTime) : 0f;
    public float HearWalkRange => hearWalk;
    public float HearSprintRange => hearSprint;

    public void HearNoise(Vector3 position, float radius)
    {
        if (!isActiveAndEnabled || IsFleeing || currentState == State.Chasing || admiring) return;
        if (Vector3.Distance(transform.position, position) > radius) return;
        lastKnownPlayerPosition = position;
        lastSeenTime = Time.time;
        StartSearching();
    }

    // ---------- easter egg: para e fica admirando o Miguel depois da foto ----------
    [Header("Admirar o Miguel")]
    [SerializeField] private float admireRange = 22f;
    [SerializeField] private Vector2 admireSeconds = new Vector2(7f, 11f);
    [SerializeField, Range(0f, 1f)] private float admireChance = 0.6f;
    [SerializeField] private float admireCooldown = 240f;
    [Tooltip("Distraído, demora mais para notar o jogador.")]
    [SerializeField] private float admireReactionMultiplier = 2.5f;
    private bool admiring, admireArrived;
    private Vector3 admireTarget;
    private float admireDuration, admireUntil, admireGiveUpAt, nextAdmireAllowed;

    public bool IsAdmiring => admiring;

    // Chamado quando o jogador fotografa o Miguel. Só acontece se ele estiver perto, sem
    // perseguir, e não toda vez (chance + cooldown). force = ignora chance/cooldown/distância (debug).
    public bool TryAdmire(Vector3 target, bool force = false)
    {
        if (!isActiveAndEnabled || agent == null || !agent.isOnNavMesh) return false;
        if (admiring || currentState == State.Chasing || IsStunned || IsFleeing || IsEnraged || Time.time < activateAt) return false;
        if (!force)
        {
            if (Time.time < nextAdmireAllowed) return false;
            if (Vector3.Distance(transform.position, target) > admireRange) return false;
            nextAdmireAllowed = Time.time + admireCooldown * 0.25f; // falhou na sorte: espera um pouco
            if (Random.value > admireChance) return false;
        }

        // um ponto no chão perto do Miguel, de onde dá para olhar para ele
        Vector3 toEnemy = transform.position - target;
        toEnemy.y = 0f;
        Vector3 stand = target + (toEnemy.sqrMagnitude > 0.01f ? toEnemy.normalized : -transform.forward) * 2.2f;
        if (!NavMesh.SamplePosition(stand, out NavMeshHit hit, 3f, NavMesh.AllAreas) &&
            !NavMesh.SamplePosition(target, out hit, 4f, NavMesh.AllAreas))
            return false;

        admiring = true;
        admireArrived = false;
        admireTarget = target;
        admireDuration = Random.Range(admireSeconds.x, admireSeconds.y);
        admireGiveUpAt = Time.time + 20f;
        nextAdmireAllowed = Time.time + admireCooldown;
        sightTimer = 0f;
        currentState = State.Roaming;
        agent.speed = roamingSpeed;
        agent.isStopped = false;
        agent.SetDestination(hit.position);
        return true;
    }

    private void StopAdmiring()
    {
        admiring = false;
        admireArrived = false;
    }

    // true = cuidou do frame inteiro.
    private bool UpdateAdmiring(bool sees)
    {
        if (!admiring) return false;

        if (Notice(sees, reactionTime * admireReactionMultiplier))
        {
            StopAdmiring();
            StartChasing();
            return true;
        }

        if (!admireArrived)
        {
            if (HasReachedDestination() || Time.time > admireGiveUpAt)
            {
                admireArrived = true;
                admireUntil = Time.time + admireDuration;
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            else
            {
                UpdateRotation();
                UpdateStuck();
                return true;
            }
        }

        // parado, virado para o Miguel
        Vector3 look = admireTarget - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), turnSpeed * 0.5f * Time.deltaTime);

        if (Time.time >= admireUntil)
        {
            StopAdmiring();
            ReturnToRoaming();
        }
        return true;
    }

    [Header("Caca")]
    [SerializeField] private float huntInterval = 70f;
    [SerializeField] private float huntRadius = 16f;
    private float nextHunt;
    private Vector3 lastSafePosition;
    private bool hasSafePosition;
    private float lastLockOnTime;

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError($"{name}: Player reference is missing.", this);
            enabled = false;
            return;
        }

        if (vision == null)
        {
            Debug.LogError($"{name}: TemporalEraserVision reference is missing.", this);
            enabled = false;
            return;
        }

        agent.updateRotation = false;
        agent.acceleration = acceleration;
        agent.autoBraking = true;

        if (!EnsureOnNavMesh())
        {
            Debug.LogError($"{name}: NavMeshAgent is not placed on a NavMesh.", this);
            enabled = false;
            return;
        }

        ReturnToRoaming();
        activateAt = Time.time + activationDelay;
        agent.isStopped = true;
    }

    private void Update()
    {
        if (!agent.isActiveAndEnabled)
            return;

        if (!agent.isOnNavMesh && !EnsureOnNavMesh())
            return;

        if (Time.time < activateAt)
        {
            agent.isStopped = true;
            return;
        }

        if (IsStunned)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            wasStunned = true;
            return;
        }

        if (wasStunned)
        {
            wasStunned = false;
            if (!IsFleeing)
                StartSearching();
        }

        RecordTrail();

        if (UpdateFleeing())
            return;

        bool sees = vision.CanSeePlayer() || IsEnraged;

        // admirando o Miguel: não ouve passos, e demora mais para notar o jogador
        if (UpdateAdmiring(sees))
            return;

        if (!sees && currentState != State.Chasing && Hears())
        {
            lastKnownPlayerPosition = player.position + Random.insideUnitSphere * 1.5f;
            lastSeenTime = Time.time;
            StartSearching();
        }

        if (sees)
        {
            lastKnownPlayerPosition = player.position;
            lastSeenTime = Time.time;
        }

        if (currentState == State.Roaming && Time.time >= nextHunt)
        {
            nextHunt = Time.time + Mathf.Max(90f, huntInterval) * Random.Range(0.8f, 1.3f);
            // só "caça" quando o jogador está longe: perto ele já patrulha naturalmente
            if (Time.time > activateAt + 5f && Time.time - lastSeenTime > 45f && Vector3.Distance(player.position, transform.position) > 25f)
            {
                lastKnownPlayerPosition = player.position + Random.insideUnitSphere * huntRadius;
                lastSeenTime = Time.time;
                StartSearching();
            }
        }

        switch (currentState)
        {
            case State.Roaming:
                UpdateRoaming(sees);
                break;

            case State.Chasing:
                UpdateChasing(sees);
                break;

            case State.Searching:
                UpdateSearching(sees);
                break;
        }

        UpdateRotation();
        UpdateStuck();
        UpdateIdleWatchdog();
    }

    private void LateUpdate()
    {
        if (agent == null || !agent.isOnNavMesh) return;
        Vector3 pos = transform.position;
        if (!hasSafePosition) { lastSafePosition = pos; hasSafePosition = true; return; }

        Vector3 delta = pos - lastSafePosition;
        delta.y = 0f;
        if (delta.sqrMagnitude < 0.0001f) return;
        if (delta.sqrMagnitude > 4f) { lastSafePosition = pos; return; }

        float radius = Mathf.Max(0.15f, agent.radius * 0.6f);
        Vector3 from = lastSafePosition + Vector3.up * 0.9f;
        RaycastHit[] hits = Physics.SphereCastAll(from, radius, delta.normalized, delta.magnitude + 0.05f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null || h.distance <= 0f) continue;
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform) || (player != null && t.IsChildOf(player))) continue;
            if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue;
            if (h.collider.GetComponentInParent<Door>() != null) continue;

            agent.Warp(lastSafePosition);
            BlockAt(h.point, h.collider);
            return;
        }
        lastSafePosition = pos;
    }

    private void BlockAt(Vector3 point, Collider c)
    {
        if (c.GetComponent<NavMeshObstacle>() == null && c.bounds.size.magnitude < 12f)
        {
            NavMeshObstacle o = c.gameObject.AddComponent<NavMeshObstacle>();
            o.carving = true;
            o.carveOnlyStationary = true;
            o.shape = NavMeshObstacleShape.Box;
            o.center = c.transform.InverseTransformPoint(c.bounds.center);
            Vector3 s = c.transform.lossyScale;
            o.size = new Vector3(c.bounds.size.x / Mathf.Max(0.001f, Mathf.Abs(s.x)),
                                 c.bounds.size.y / Mathf.Max(0.001f, Mathf.Abs(s.y)),
                                 c.bounds.size.z / Mathf.Max(0.001f, Mathf.Abs(s.z)));
        }
        else
        {
            GameObject g = new GameObject("NavBlock");
            g.transform.position = point;
            NavMeshObstacle o = g.AddComponent<NavMeshObstacle>();
            o.carving = true;
            o.shape = NavMeshObstacleShape.Box;
            o.size = new Vector3(0.6f, 2f, 0.6f);
        }
        if (agent.hasPath)
        {
            Vector3 dest = agent.destination;
            agent.ResetPath();
            agent.SetDestination(dest);
        }
    }

    private void UpdateRoaming(bool sees)
    {
        if (Notice(sees, reactionTime))
        {
            StartChasing();
            return;
        }

        if (sightTimer > 0f)
        {
            agent.isStopped = true;
            pauseUntil = Mathf.Max(pauseUntil, Time.time + 0.6f);
            return;
        }

        if (Time.time < pauseUntil)
            return;

        if (agent.isStopped)
        {
            agent.isStopped = false;
            SetRoamingDestination();
            return;
        }

        if (HasReachedDestination())
        {
            agent.isStopped = true;
            pauseUntil = Time.time + Random.Range(roamPause.x, roamPause.y) * 0.6f;
        }
    }

    private void UpdateChasing(bool sees)
    {
        if (!sees && Time.time - lastSeenTime > loseSightGrace)
        {
            StartSearching();
            return;
        }

        agent.speed = IsEnraged ? chaseSpeed * 1.3f : chaseSpeed;
        agent.isStopped = false;

        if (Time.time >= nextRepath)
        {
            nextRepath = Time.time + repathInterval;
            agent.SetDestination(ReachablePoint(lastKnownPlayerPosition));
        }
    }

    private void UpdateSearching(bool sees)
    {
        searchTimer -= Time.deltaTime;
        if (Time.time - searchStartedAt > maxSearchSeconds && !sees)
        {
            leaving = true;
            leaveFrom = lastKnownPlayerPosition;
            ReturnToRoaming();
            return;
        }

        if (Notice(sees, reactionTime * 0.4f))
        {
            StartChasing();
            return;
        }

        if (HasReachedDestination())
        {
            if (NextTrailPoint(out Vector3 crumb))
            {
                agent.SetDestination(crumb);
                searchTimer = Mathf.Max(searchTimer, 3f);
                return;
            }

            if (currentSearchAttempt < searchAttempts)
            {
                currentSearchAttempt++;
                SetSearchDestination();
            }
            else
            {
                leaving = true;
                leaveFrom = lastKnownPlayerPosition;
                ReturnToRoaming();
            }
        }

        if (searchTimer <= 0f)
        {
            leaving = true;
            leaveFrom = lastKnownPlayerPosition;
            ReturnToRoaming();
        }
    }

    private bool Notice(bool sees, float time)
    {
        sightTimer = sees ? sightTimer + Time.deltaTime : Mathf.Max(0f, sightTimer - Time.deltaTime * 1.5f);
        return sightTimer >= time;
    }

    // ---------- anti "campeiro": circula pelo laboratório inteiro ----------
    [Header("Circular pelo mapa (não ficar campeando)")]
    [SerializeField, Range(0f, 1f)] private float farRoamChance = 0.7f;
    [SerializeField] private Vector2 farRoamDistance = new Vector2(15f, 40f);
    [SerializeField] private float maxSearchSeconds = 14f;
    private readonly System.Collections.Generic.List<Vector3> recentGoals = new System.Collections.Generic.List<Vector3>();
    private NavMeshTriangulation navTri;
    private bool navTriReady;
    private float searchStartedAt, nextIdleCheck;
    private Vector3 idleCheckPos;
    private Vector3 leaveFrom;
    private bool leaving;

    private bool TryFarPoint(Vector3 awayFrom, float minDist, float maxDist, out Vector3 result)
    {
        result = Vector3.zero;
        if (!navTriReady)
        {
            navTri = NavMesh.CalculateTriangulation();
            navTriReady = navTri.indices.Length > 0;
            if (!navTriReady) return false;
        }
        NavMeshPath path = new NavMeshPath();
        for (int i = 0; i < 14; i++)
        {
            int t = Random.Range(0, navTri.indices.Length / 3) * 3;
            Vector3 a = navTri.vertices[navTri.indices[t]], b = navTri.vertices[navTri.indices[t + 1]], c = navTri.vertices[navTri.indices[t + 2]];
            Vector3 p = (a + b + c) / 3f;
            float d = Vector3.Distance(p, awayFrom);
            if (d < minDist || d > maxDist) continue;
            bool recent = false;
            foreach (Vector3 g in recentGoals) if ((g - p).sqrMagnitude < 64f) { recent = true; break; }
            if (recent) continue;
            if (ForbiddenArea.Contains(p)) continue;
            if (!agent.CalculatePath(p, path) || path.status != NavMeshPathStatus.PathComplete) continue;
            result = p;
            return true;
        }
        return false;
    }

    private void RememberGoal(Vector3 p)
    {
        recentGoals.Add(p);
        if (recentGoals.Count > 5) recentGoals.RemoveAt(0);
    }

    // Parado tempo demais sem estar perseguindo: força ir para longe.
    private void UpdateIdleWatchdog()
    {
        if (Time.time < nextIdleCheck) return;
        bool idle = currentState != State.Chasing && !IsStunned && !IsFleeing &&
                    (transform.position - idleCheckPos).sqrMagnitude < 4f;
        idleCheckPos = transform.position;
        nextIdleCheck = Time.time + 6f;
        if (!idle) return;
        if (currentState == State.Searching) { leaving = true; leaveFrom = lastKnownPlayerPosition; ReturnToRoaming(); return; }
        if (TryFarPoint(transform.position, farRoamDistance.x, farRoamDistance.y, out Vector3 far))
        {
            pauseUntil = 0f;
            agent.isStopped = false;
            agent.SetDestination(far);
            RememberGoal(far);
        }
    }

    private void StartChasing()
    {
        currentState = State.Chasing;
        sightTimer = 0f;
        pauseUntil = 0f;
        nextRepath = 0f;

        agent.speed = chaseSpeed;
        agent.isStopped = false;
        agent.SetDestination(ReachablePoint(lastKnownPlayerPosition));
    }

    private void StartSearching()
    {
        if (currentState != State.Searching) searchStartedAt = Time.time;
        currentState = State.Searching;

        searchTimer = searchDuration;
        currentSearchAttempt = 0;
        trailSteps = 0;
        trailIndex = FirstCrumbAfter(lastSeenTime - 0.5f);

        agent.speed = searchSpeed;
        agent.isStopped = false;
        agent.SetDestination(ReachablePoint(lastKnownPlayerPosition));
    }

    private void ReturnToRoaming()
    {
        currentState = State.Roaming;
        sightTimer = 0f;
        pauseUntil = 0f;

        agent.speed = roamingSpeed;
        agent.isStopped = false;

        SetRoamingDestination();
    }

    public void ActivateNow()
    {
        activateAt = 0f;
        if (agent != null && agent.isOnNavMesh)
            agent.isStopped = false;
    }

    public void ResetToStart() => ResetToStart(activationDelay);

    public void ResetToStart(float wakeDelay)
    {
        if (agent == null || !agent.isActiveAndEnabled)
            return;

        agent.Warp(startPosition);
        hasSafePosition = false;
        transform.rotation = startRotation;
        trail.Clear();
        trailTime.Clear();
        trailIndex = -1;
        lastSeenTime = -999f;
        activateAt = Time.time + wakeDelay;
        sightTimer = 0f;
        stunnedUntil = 0f;
        StopAdmiring();

        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;
            ReturnToRoaming();
        }
    }

    private void UpdateRotation()
    {
        Vector3 look = agent.desiredVelocity;

        bool noticing = currentState != State.Chasing && sightTimer > 0f;
        if (noticing || (currentState == State.Chasing && Vector3.Distance(transform.position, player.position) < 2.5f))
            look = player.position - transform.position;

        look.y = 0f;
        if (look.sqrMagnitude < 0.01f)
            return;

        Quaternion target = Quaternion.LookRotation(look.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
    }

    private void UpdateStuck()
    {
        bool shouldMove = !agent.isStopped && agent.hasPath && agent.remainingDistance > destinationTolerance;

        if (shouldMove && agent.velocity.sqrMagnitude < 0.04f)
            stuckTimer += Time.deltaTime;
        else
            stuckTimer = 0f;

        if (stuckTimer < 1.5f)
            return;

        stuckTimer = 0f;

        if (currentState == State.Chasing)
            agent.SetDestination(ReachablePoint(lastKnownPlayerPosition));
        else if (currentState == State.Searching)
            SetSearchDestination();
        else
            SetRoamingDestination();
    }

    private bool EnsureOnNavMesh()
    {
        if (agent.isOnNavMesh)
            return true;

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            agent.Warp(hit.position);
            return agent.isOnNavMesh;
        }

        return false;
    }

    private Vector3 ReachablePoint(Vector3 target)
    {
        return NavMesh.SamplePosition(target, out NavMeshHit hit, 2.5f, NavMesh.AllAreas) ? hit.position : target;
    }

    private void RecordTrail()
    {
        if (player == null)
            return;

        Vector3 p = player.position;
        if (trail.Count > 0 && (trail[trail.Count - 1] - p).sqrMagnitude < 2.25f)
            return;
        if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            return;

        trail.Add(hit.position);
        trailTime.Add(Time.time);
        if (trail.Count > 120)
        {
            trail.RemoveAt(0);
            trailTime.RemoveAt(0);
        }
    }

    private int FirstCrumbAfter(float time)
    {
        for (int i = 0; i < trailTime.Count; i++)
            if (trailTime[i] >= time)
                return i;
        return -1;
    }

    private bool NextTrailPoint(out Vector3 point)
    {
        point = Vector3.zero;
        while (trailIndex >= 0 && trailIndex < trail.Count && trailSteps < trailMaxSteps)
        {
            int i = trailIndex++;

            if (trailTime[i] > lastSeenTime + trailFreshness)
                break;
            if ((trail[i] - transform.position).sqrMagnitude < 2.25f)
                continue;
            trailSteps++;
            point = trail[i];
            return true;
        }
        trailIndex = -1;
        return false;
    }

    private bool Hears()
    {
        if (Time.time < nextHear || player == null)
            return false;
        nextHear = Time.time + 0.25f;

        if (playerMovement == null)
            playerMovement = player.GetComponentInParent<PlayerMovement>();
        if (playerMovement == null)
            playerMovement = FindFirstObjectByType<PlayerMovement>();
        if (playerMovement == null || playerMovement.MoveBlend < 0.1f)
            return false;

        float range = playerMovement.IsSprinting ? hearSprint : hearWalk;
        // Agachado o passo quase nao faz barulho: so ouve bem de perto.
        if (playerMovement.IsCrouching) range *= playerMovement.crouchHearFactor;
        Vector3 d = player.position - transform.position;
        return Mathf.Abs(d.y) < 2.5f && d.sqrMagnitude < range * range;
    }

    private void SetRoamingDestination()
    {
        // depois de uma busca: vai embora para longe de onde perdeu o jogador
        if (leaving)
        {
            leaving = false;
            if (TryFarPoint(leaveFrom, 18f, 45f, out Vector3 away))
            {
                agent.SetDestination(away);
                RememberGoal(away);
                return;
            }
        }

        if (Random.value < farRoamChance && TryFarPoint(transform.position, farRoamDistance.x, farRoamDistance.y, out Vector3 far))
        {
            agent.SetDestination(far);
            RememberGoal(far);
            return;
        }

        if (trail.Count > 4 && Random.value < Mathf.Min(trailRoamChance, 0.25f))
        {
            for (int i = 0; i < 6; i++)
            {
                int k = Random.Range(0, trail.Count);
                float age = Time.time - trailTime[k];
                if (age < 30f || age > trailMemory)
                    continue;
                if (Vector3.Distance(trail[k], transform.position) < minRoamDistance)
                    continue;
                NavMeshPath path = new NavMeshPath();
                if (agent.CalculatePath(trail[k], path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    agent.SetDestination(trail[k]);
                    return;
                }
            }
        }

        for (int i = 0; i < 6; i++)
        {
            if (TryGetRandomNavMeshPosition(transform.position, roamingRadius, out Vector3 destination) &&
                Vector3.Distance(destination, transform.position) >= minRoamDistance)
            {
                agent.SetDestination(destination);
                return;
            }
        }

        agent.SetDestination(ReachablePoint(startPosition));
    }

    private void SetSearchDestination()
    {
        if (TryGetRandomNavMeshPosition(lastKnownPlayerPosition, searchRadius, out Vector3 destination))
            agent.SetDestination(destination);
        else
            ReturnToRoaming();
    }

    private bool TryGetRandomNavMeshPosition(Vector3 center, float radius, out Vector3 result)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector2 circle = Random.insideUnitCircle * radius;
            Vector3 randomPosition = center + new Vector3(circle.x, 0f, circle.y);

            if (NavMesh.SamplePosition(randomPosition, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                NavMeshPath path = new NavMeshPath();

                if (agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        result = Vector3.zero;
        return false;
    }

    private bool HasReachedDestination()
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh || agent.pathPending)
            return false;

        if (agent.remainingDistance == Mathf.Infinity)
            return false;

        return agent.remainingDistance <= destinationTolerance;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, roamingRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(lastKnownPlayerPosition, searchRadius);
    }
}
