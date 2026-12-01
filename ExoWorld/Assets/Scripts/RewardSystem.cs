using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Feedback imediato e recompensas para a coleta de moedas:
/// som com tom crescente (combo), multiplicador, partículas, texto flutuante, vibração nos controles,
/// níveis com fanfarra e confete, recorde pessoal e brilho sonoro 3D em cada moeda.
/// Fica no mesmo objeto do CoinSpawner (CoinSystem).
/// </summary>
public class RewardSystem : MonoBehaviour
{
    public static RewardSystem Instance { get; private set; }

    [Header("Referências")]
    public CoinSpawner spawner;
    public Transform head;

    [Header("Sons")]
    public AudioClip coinClip;
    public AudioClip bonusClip;
    public AudioClip milestoneClip;
    public AudioClip recordClip;
    public AudioClip shimmerClip;
    [Range(0f, 1f)] public float sfxVolume = 0.9f;
    [Range(0f, 1f)] public float shimmerVolume = 0.35f;

    [Header("Efeitos visuais (prefabs)")]
    public GameObject coinBurstFx;
    public GameObject bonusBurstFx;
    public GameObject confettiFx;

    [Header("Combo")]
    [Tooltip("Tempo (s) para pegar a próxima moeda e manter o combo.")]
    public float comboWindow = 4f;
    [Tooltip("A cada X moedas seguidas o multiplicador sobe 1.")]
    public int coinsPerMultiplierStep = 3;
    public int maxMultiplier = 5;
    [Tooltip("Quanto o tom do som sobe a cada moeda do combo.")]
    public float pitchStep = 0.06f;
    public int maxPitchSteps = 12;

    [Header("Níveis")]
    public int coinsPerLevel = 10;

    [Header("Texto flutuante")]
    public float floatingTextSize = 1.2f;

    [Header("Háptico (controles)")]
    public bool haptics = true;

    public int Combo { get; private set; }
    public int Multiplier { get; private set; } = 1;
    public int TotalCollected { get; private set; }
    public int BestScore { get; private set; }
    public int Level => 1 + TotalCollected / Mathf.Max(1, coinsPerLevel);
    public int CoinsIntoLevel => TotalCollected % Mathf.Max(1, coinsPerLevel);

    public event System.Action<int> OnLevelUp;

    private const string BestKey = "CoinBestScore";
    private float lastCollectTime;
    private int bestAtStart;
    private bool recordAnnounced;
    private bool prefsDirty;

    private void Awake()
    {
        Instance = this;
    }

    private void OnEnable()
    {
        Coin.OnAnyCoinCollected += HandleCollected;
    }

    private void OnDisable()
    {
        Coin.OnAnyCoinCollected -= HandleCollected;
        SavePrefs();
    }

    private void Start()
    {
        if (spawner == null) spawner = CoinSpawner.Instance;
        if (head == null && Camera.main != null) head = Camera.main.transform;

        BestScore = PlayerPrefs.GetInt(BestKey, 0);
        bestAtStart = BestScore;

        if (spawner != null) spawner.OnCoinSpawned += HandleSpawned;
    }

    private void OnDestroy()
    {
        if (spawner != null) spawner.OnCoinSpawned -= HandleSpawned;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SavePrefs();
    }

    private void Update()
    {
        // Combo expira se você demorar demais
        if (Combo > 0 && Time.time - lastCollectTime > comboWindow)
        {
            Combo = 0;
            Multiplier = 1;
        }

        // Recorde pessoal
        if (spawner != null && spawner.Score > BestScore)
        {
            BestScore = spawner.Score;
            prefsDirty = true;

            if (bestAtStart > 0 && !recordAnnounced)
            {
                recordAnnounced = true;
                AnnounceRecord();
            }
        }
    }

    // ------------------------------------------------------------------ moedas

    private void HandleSpawned(Coin coin)
    {
        if (shimmerClip == null || coin == null) return;

        // Brilho sonoro em loop, em 3D: dá para "ouvir" onde a moeda está
        var src = coin.GetComponent<AudioSource>();
        if (src == null) src = coin.gameObject.AddComponent<AudioSource>();

        src.clip = shimmerClip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 0.5f;
        src.maxDistance = 12f;
        src.dopplerLevel = 0f;
        src.volume = shimmerVolume;
        src.pitch = (coin.isBonus ? 1.5f : 1f) * UnityEngine.Random.Range(0.96f, 1.04f);
        src.Play();
    }

    private void HandleCollected(Coin coin)
    {
        if (spawner == null || coin == null) return;

        // Combo
        float now = Time.time;
        Combo = (Combo > 0 && now - lastCollectTime <= comboWindow) ? Combo + 1 : 1;
        lastCollectTime = now;
        Multiplier = Mathf.Clamp(1 + Combo / Mathf.Max(1, coinsPerMultiplierStep), 1, maxMultiplier);

        // Pontos extras do multiplicador (o spawner já somou o valor base)
        int extra = coin.value * (Multiplier - 1);
        if (extra > 0) spawner.AddScore(extra);
        int total = coin.value + extra;

        Vector3 pos = coin.transform.position;

        // Som: o tom sobe a cada moeda seguida
        AudioClip clip = (coin.isBonus && bonusClip != null) ? bonusClip : coinClip;
        float pitch = 1f + pitchStep * Mathf.Min(Combo - 1, maxPitchSteps);
        PlaySfx(clip, pos, pitch, sfxVolume, 0.25f);

        var shimmer = coin.GetComponent<AudioSource>();
        if (shimmer != null) shimmer.Stop();

        // Partículas
        SpawnFx(coin.isBonus ? bonusBurstFx : coinBurstFx, pos);

        // Texto flutuante
        string text = "+" + total;
        if (Multiplier > 1) text += "  x" + Multiplier;
        Color color = coin.isBonus ? new Color(0.4f, 0.95f, 1f)
                    : Multiplier >= 3 ? new Color(1f, 0.55f, 0.15f)
                    : new Color(1f, 0.85f, 0.2f);
        FloatingText.Spawn(pos + Vector3.up * 0.15f, text, color,
                           floatingTextSize * (coin.isBonus ? 1.3f : 1f), head);

        // Vibração
        if (haptics)
        {
            if (coin.isBonus) Haptic(0.9f, 0.2f);
            else Haptic(Mathf.Lerp(0.3f, 0.7f, Mathf.Clamp01(Combo / 12f)), 0.08f);
        }

        // Nível
        TotalCollected++;
        if (TotalCollected % Mathf.Max(1, coinsPerLevel) == 0)
            LevelUp();
    }

    // ------------------------------------------------------------------ marcos

    private void LevelUp()
    {
        Vector3 basePos = HeadPos() + FlatForward() * 1.4f;

        PlaySfx(milestoneClip, HeadPos(), 1f, sfxVolume, 0f);
        SpawnFx(confettiFx, HeadPos() + FlatForward() * 1.2f + Vector3.up * 0.6f);
        FloatingText.Spawn(basePos + Vector3.up * 0.1f, "NIVEL " + Level + "!",
                           new Color(1f, 0.85f, 0.2f), floatingTextSize * 1.8f, head, 0.3f, 2f);
        if (haptics) Haptic(1f, 0.5f);

        SavePrefs();
        OnLevelUp?.Invoke(Level);
    }

    private void AnnounceRecord()
    {
        Vector3 basePos = HeadPos() + FlatForward() * 1.5f;

        PlaySfx(recordClip, HeadPos(), 1f, sfxVolume, 0f);
        SpawnFx(confettiFx, HeadPos() + FlatForward() * 1.2f + Vector3.up * 0.6f);
        FloatingText.Spawn(basePos + Vector3.up * 0.1f, "NOVO RECORDE!",
                           new Color(1f, 0.85f, 0.2f), floatingTextSize * 1.6f, head, 0.3f, 2.2f);
        if (haptics) Haptic(1f, 0.6f);
    }

    // ------------------------------------------------------------------ utilidades

    private Vector3 HeadPos() => head != null ? head.position : transform.position;

    private Vector3 FlatForward()
    {
        if (head == null) return Vector3.forward;
        Vector3 f = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        return f.sqrMagnitude < 0.001f ? Vector3.forward : f.normalized;
    }

    private void PlaySfx(AudioClip clip, Vector3 position, float pitch, float volume, float spatialBlend)
    {
        if (clip == null) return;

        var go = new GameObject("SFX");
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.pitch = pitch;
        src.volume = volume;
        src.spatialBlend = spatialBlend;
        src.minDistance = 0.5f;
        src.maxDistance = 20f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.dopplerLevel = 0f;
        src.Play();
        Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
    }

    private void SpawnFx(GameObject prefab, Vector3 position)
    {
        if (prefab == null) return;
        Instantiate(prefab, position, prefab.transform.rotation);
    }

    private static void Haptic(float amplitude, float duration)
    {
        SendHaptic(XRNode.LeftHand, amplitude, duration);
        SendHaptic(XRNode.RightHand, amplitude, duration);
    }

    private static void SendHaptic(XRNode node, float amplitude, float duration)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid) return;

        if (device.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
            device.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), duration);
    }

    private void SavePrefs()
    {
        if (!prefsDirty) return;
        PlayerPrefs.SetInt(BestKey, BestScore);
        PlayerPrefs.Save();
        prefsDirty = false;
    }
}
