using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Posiciona moedas no espaço ao redor do jogador para que ele ande até elas.
/// Quando uma moeda é coletada, nasce outra em um novo lugar.
/// </summary>
public class CoinSpawner : MonoBehaviour
{
    public static CoinSpawner Instance { get; private set; }

    [Header("Referências")]
    public Coin coinPrefab;
    [Tooltip("Cabeça do jogador (Main Camera). Se vazio, usa Camera.main.")]
    public Transform head;
    [Tooltip("Opcional: XR Origin / Camera Offset com tracking em modo Floor. Define a altura do chão.")]
    public Transform floorReference;

    [Header("Tamanho")]
    [Tooltip("Multiplica o tamanho do prefab. O prefab padrão tem 8 cm de diâmetro: 3 = 24 cm, 4 = 32 cm.")]
    public float coinScale = 3f;

    [Header("Moeda bônus (recompensa surpresa)")]
    [Range(0f, 1f)] public float bonusChance = 0.12f;
    public int bonusValue = 5;
    public float bonusScaleMultiplier = 1.3f;
    public Color bonusColor = new Color(0.3f, 0.9f, 1f);

    [Header("Quantidade")]
    public int simultaneousCoins = 3;
    [Tooltip("0 = infinito")]
    public int totalCoinsToSpawn = 0;

    [Header("Posicionamento (metros)")]
    public float minDistance = 1.5f;
    public float maxDistance = 3.5f;
    [Tooltip("Altura da moeda em relação ao chão.")]
    public float heightAboveFloor = 1.1f;
    [Tooltip("Usado só se floorReference estiver vazio: chão = altura da cabeça - este valor.")]
    public float assumedHeadHeight = 1.6f;
    [Range(10f, 360f)]
    [Tooltip("Arco (em graus) à frente do jogador onde as moedas podem nascer. 360 = ao redor todo.")]
    public float spawnArc = 360f;
    public float minCoinSpacing = 1f;

    [Header("Pista de Corrida (Superfície permitida)")]
    [Tooltip("Layer da pista de corrida. Se configurado, as moedas só nascerão em objetos desta Layer.")]
    public LayerMask trackMask;
    [Tooltip("Altura de onde o raio de detecção da pista é disparado para baixo.")]
    public float trackRaycastHeight = 3f;
    [Tooltip("Distância máxima para baixo que o raio procura pela pista.")]
    public float trackRaycastDistance = 6f;

    [Header("Obstáculos (paredes/móveis)")]
    [Tooltip("Layers das paredes e móveis reais (ex.: Scene Mesh / Room Mesh). Vazio = não checa.")]
    public LayerMask obstacleMask;
    public float obstacleCheckRadius = 0.15f;
    public int maxAttempts = 40;

    [Header("Fluxo")]
    public bool spawnOnStart = true;
    public float startDelay = 1f;
    public float respawnDelay = 0.6f;

    [Header("Reciclagem (moedas surgem conforme você anda)")]
    [Tooltip("Se a moeda ficar este distance atrás do jogador, reaparece à frente na pista.")]
    public float recycleBehindDistance = 1.5f;
    [Tooltip("Distância máxima do jogador antes de reciclar a moeda.")]
    public float recycleMaxDistance = 9f;
    [Tooltip("Intervalo mínimo entre reciclagens da mesma moeda.")]
    public float recycleCooldown = 1f;

    [Header("Grade na pista (6 em 6 metros)")]
    [Tooltip("Ativa o spawn em pontos fixos da pista, um de cada vez.")]
    public bool gridSpawn = true;
    [Tooltip("Espaçamento entre os pontos da grade, em metros.")]
    public float gridSpacing = 6f;
    [Tooltip("Segundos entre cada nova moeda.")]
    public float gridInterval = 4f;
    [Tooltip("Distância mínima da cabeça para o primeiro ponto da grade.")]
    public float gridMinAhead = 4f;

    public int Score { get; private set; }
    public int CollectedCount { get; private set; }
    public IReadOnlyList<Coin> ActiveCoins => active;

    public event Action<int> OnScoreChanged;
    public event Action OnAllCoinsCollected;
    public event Action<Coin> OnCoinSpawned;

    private readonly List<Coin> active = new List<Coin>();
    private readonly Dictionary<Coin, float> recycleAt = new Dictionary<Coin, float>();
    private int spawnedTotal;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        Coin.OnAnyCoinCollected += HandleCoinCollected;
    }

    private void OnDisable()
    {
        Coin.OnAnyCoinCollected -= HandleCoinCollected;
    }

    private void Start()
    {
        if (head == null && Camera.main != null)
            head = Camera.main.transform;

        if (head == null)
        {
            Debug.LogError("CoinSpawner: nenhuma cabeça/câmera encontrada.");
            enabled = false;
            return;
        }

        if (spawnOnStart) StartGame();
    }

    /// <summary>
    /// Recicla moedas que ficaram para trás ou longe demais, mantendo o fluxo
    /// de moedas surgindo à frente do jogador enquanto ele caminha pela pista.
    /// </summary>
    private void Update()
    {
        if (gridSpawn) return;
        if (head == null || active.Count == 0) return;

        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.001f) return;
        fwd.Normalize();

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var coin = active[i];
            if (coin == null)
            {
                active.RemoveAt(i);
                recycleAt.Remove(coin);
                continue;
            }

            float next;
            if (!recycleAt.TryGetValue(coin, out next))
            {
                recycleAt[coin] = 0f;
                next = 0f;
            }
            if (Time.time < next) continue;

            Vector3 to = coin.transform.position - head.position;
            float along = Vector3.Dot(to, fwd);
            bool behind = along < -recycleBehindDistance;
            bool tooFar = to.sqrMagnitude > recycleMaxDistance * recycleMaxDistance;

            if (!behind && !tooFar) continue;

            if (TryFindPosition(out Vector3 pos))
            {
                coin.transform.position = pos;
                recycleAt[coin] = Time.time + recycleCooldown;
            }
            else
            {
                recycleAt[coin] = Time.time + 1f;
            }
        }
    }

    /// <summary>Reinicia o placar e cria as primeiras moedas.</summary>
    public void StartGame()
    {
        StopAllCoroutines();

        foreach (var c in active)
            if (c != null) Destroy(c.gameObject);
        active.Clear();
        recycleAt.Clear();

        spawnedTotal = 0;
        Score = 0;
        CollectedCount = 0;
        OnScoreChanged?.Invoke(Score);

        if (gridSpawn)
        {
            StartCoroutine(GridSpawnRoutine());
            return;
        }

        for (int i = 0; i < simultaneousCoins; i++)
        {
            if (!TryReserve()) break;
            StartCoroutine(SpawnRoutine(startDelay + i * 0.25f));
        }
    }

    /// <summary>
    /// Cria uma moeda a cada gridInterval segundos no próximo ponto livre da grade,
    /// sempre alinhado a múltiplos de gridSpacing e apoiado na pista (layer Track).
    /// </summary>
    private IEnumerator GridSpawnRoutine()
    {
        yield return new WaitForSeconds(startDelay);

        while (enabled)
        {
            if (TryFindGridPosition(out Vector3 pos) && TryReserve())
            {
                Coin coin = Instantiate(coinPrefab, pos, Quaternion.identity);
                coin.transform.localScale *= coinScale;

                if (bonusChance > 0f && UnityEngine.Random.value < bonusChance)
                    MakeBonus(coin);

                active.Add(coin);
                OnCoinSpawned?.Invoke(coin);
            }

            yield return new WaitForSeconds(gridInterval);
        }
    }

    private bool TryReserve()
    {
        if (totalCoinsToSpawn > 0 && spawnedTotal >= totalCoinsToSpawn) return false;
        spawnedTotal++;
        return true;
    }

    private void HandleCoinCollected(Coin coin)
    {
        if (!active.Remove(coin)) return; // moeda de outro sistema
        recycleAt.Remove(coin);

        Score += coin.value;
        CollectedCount++;
        OnScoreChanged?.Invoke(Score);

        if (gridSpawn) return; // a grade controla o próprio ritmo

        if (TryReserve())
            StartCoroutine(SpawnRoutine(respawnDelay));
        else if (totalCoinsToSpawn > 0 && CollectedCount >= totalCoinsToSpawn)
            OnAllCoinsCollected?.Invoke();
    }

    private IEnumerator SpawnRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        Vector3 pos;
        // Tenta até achar um lugar livre (ex.: jogador num cômodo apertado)
        while (!TryFindPosition(out pos))
            yield return new WaitForSeconds(1f);

        Coin coin = Instantiate(coinPrefab, pos, Quaternion.identity);
        coin.transform.localScale *= coinScale;

        if (bonusChance > 0f && UnityEngine.Random.value < bonusChance)
            MakeBonus(coin);

        active.Add(coin);
        OnCoinSpawned?.Invoke(coin);
    }

    private void MakeBonus(Coin coin)
    {
        coin.isBonus = true;
        coin.value = bonusValue;
        coin.transform.localScale *= bonusScaleMultiplier;

        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", bonusColor);
        block.SetColor("_Color", bonusColor);
        foreach (var r in coin.GetComponentsInChildren<Renderer>())
            r.SetPropertyBlock(block);
    }

    /// <summary>Soma pontos extras (usado pelo sistema de combo).</summary>
    public void AddScore(int points)
    {
        if (points == 0) return;
        Score += points;
        OnScoreChanged?.Invoke(Score);
    }

    private float FloorY =>
        floorReference != null ? floorReference.position.y : head.position.y - assumedHeadHeight;

    /// <summary>
    /// Escolhe o próximo ponto livre da grade: múltiplos de gridSpacing ao longo da pista,
    /// começando pelo menos gridMinAhead à frente do jogador. Valida com raycast na layer Track.
    /// </summary>
    private bool TryFindGridPosition(out Vector3 position)
    {
        position = default;
        if (head == null || trackMask.value == 0) return false;

        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.right;
        fwd.Normalize();

        bool alongX = Mathf.Abs(fwd.x) >= Mathf.Abs(fwd.z);
        float dir = alongX ? Mathf.Sign(fwd.x) : Mathf.Sign(fwd.z);
        if (dir == 0f) dir = 1f;
        float playerAxis = alongX ? head.position.x : head.position.z;

        float raw = playerAxis + dir * gridMinAhead;
        float axis = dir > 0f
            ? Mathf.Ceil(raw / gridSpacing) * gridSpacing
            : Mathf.Floor(raw / gridSpacing) * gridSpacing;

        for (int i = 0; i < 12; i++, axis += dir * gridSpacing)
        {
            Vector3 rayOrigin = alongX
                ? new Vector3(axis, FloorY + trackRaycastHeight, head.position.z)
                : new Vector3(head.position.x, FloorY + trackRaycastHeight, axis);

            if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit,
                    trackRaycastDistance, trackMask, QueryTriggerInteraction.Ignore))
                continue;

            var candidate = new Vector3(hit.point.x, hit.point.y + heightAboveFloor, hit.point.z);
            if (!FarFromOtherCoins(candidate)) continue;

            position = candidate;
            return true;
        }

        return false;
    }

    private bool TryFindPosition(out Vector3 position)
    {
        float yaw = head.eulerAngles.y;
        float floorY = FloorY;
        bool checkObstacles = obstacleMask.value != 0;
        bool checkTrack = trackMask.value != 0;

        for (int i = 0; i < maxAttempts; i++)
        {
            float angle = yaw + UnityEngine.Random.Range(-spawnArc * 0.5f, spawnArc * 0.5f);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            float dist = UnityEngine.Random.Range(minDistance, maxDistance);

            // Posição inicial do alto para disparar o raio para baixo
            Vector3 candidateXZ = new Vector3(
                head.position.x + dir.x * dist,
                floorY + trackRaycastHeight,
                head.position.z + dir.z * dist);

            Vector3 candidate;

            // Se houver uma Layer de pista configurada, valida se está estritamente sobre ela
            if (checkTrack)
            {
                if (Physics.Raycast(candidateXZ, Vector3.down, out RaycastHit hit, trackRaycastDistance, trackMask, QueryTriggerInteraction.Ignore))
                {
                    // Posiciona a moeda na altura correta acima do ponto exato onde bateu na pista
                    candidate = new Vector3(hit.point.x, hit.point.y + heightAboveFloor, hit.point.z);
                }
                else
                {
                    // Não bateu na pista (caiu na grama ou fora), descarta esta tentativa
                    continue;
                }
            }
            else
            {
                candidate = new Vector3(
                    head.position.x + dir.x * dist,
                    floorY + heightAboveFloor,
                    head.position.z + dir.z * dist);
            }

            if (!FarFromOtherCoins(candidate)) continue;

            if (checkObstacles)
            {
                // Há parede/móvel entre você e a moeda, ou dentro dela?
                if (Physics.Linecast(head.position, candidate, obstacleMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(candidate, obstacleCheckRadius, obstacleMask, QueryTriggerInteraction.Ignore)) continue;
            }

            position = candidate;
            return true;
        }

        position = default;
        return false;
    }

    private bool FarFromOtherCoins(Vector3 p)
    {
        foreach (var c in active)
        {
            if (c == null) continue;
            if (Vector3.Distance(c.transform.position, p) < minCoinSpacing) return false;
        }
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Transform h = head != null ? head : (Camera.main != null ? Camera.main.transform : null);
        if (h == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(h.position, minDistance);
        Gizmos.color = new Color(1f, 0.6f, 0f);
        Gizmos.DrawWireSphere(h.position, maxDistance);
    }
}
