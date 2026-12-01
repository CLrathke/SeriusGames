using UnityEngine;

/// <summary>
/// Toca um som de passo a cada 1,1 s enquanto o XR Origin se move.
/// O relógio é absoluto (Time.time) — imune a quedas de frame e a pequenas
/// variações de velocidade. O CameraHeightFix lê StepPhase/IsMoving deste
/// componente, então som e oscilação usam exatamente a mesma fonte.
/// </summary>
public class FootstepController : MonoBehaviour
{
    private AudioSource audioSource;
    private Vector3 lastPosition;

    [Header("Configurações de Passos")]
    [SerializeField] private AudioClip[] footstepClips;
    [Tooltip("Segundos exatos entre cada passo.")]
    public float stepInterval = 1.1f;
    [Tooltip("Acima disso, começa a andar.")]
    [SerializeField] private float speedThreshold = 0.15f;
    [Tooltip("Só para abaixo disso (histerese: evita ligar/desligar o bob no mesmo limite).")]
    [SerializeField] private float stopSpeedThreshold = 0.06f;
    [Tooltip("Tempo mínimo andando antes de aceitar uma queda de velocidade.")]
    [SerializeField] private float minMovingTime = 0.12f;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float spatialBlend = 0.65f;

    private float nextStepTime;
    private float currentPhase;
    private bool started;
    private float movingTime;
    private int forcarParadoAteFrame = -1;

    /// <summary>Fase do ciclo: 0 no pouso do pé (som), 1 prestes a pousar de novo.</summary>
    public float StepPhase => currentPhase;

    /// <summary>True enquanto o rig está se movendo acima do limiar.</summary>
    public bool IsMoving { get; private set; }

    /// <summary>Contador de passos, para diagnóstico.</summary>
    public int StepCount { get; private set; }

    private void EnsureAudioSource()
    {
        if (audioSource != null) return;
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = spatialBlend;
        audioSource.volume = volume;
        audioSource.playOnAwake = false;
        audioSource.dopplerLevel = 0f;

        // A cena não tem clipes atribuídos. Sem este fallback o relógio de
        // passos funciona (e o balanço da câmera acompanha), mas não há áudio.
        if (footstepClips == null || footstepClips.Length == 0)
            footstepClips = new[] { CriarPasso(0.85f), CriarPasso(1.0f) };
    }

    /// <summary>Passo sintético curto: ruído grave com decaimento + "thump".</summary>
    private static AudioClip CriarPasso(float variacao)
    {
        const int taxa = 22050;
        const int amostras = 1764; // 80 ms
        var dados = new float[amostras];
        var aleatorio = new System.Random(1234 + (int)(variacao * 100));
        float ultimo = 0f;
        for (int i = 0; i < amostras; i++)
        {
            float t = (float)i / taxa;
            float bruido = (float)(aleatorio.NextDouble() * 2.0 - 1.0);
            ultimo = ultimo * 0.72f + bruido * 0.28f; // passa-baixo simples
            float envelope = Mathf.Exp(-t * 45f);
            float thump = Mathf.Sin(2f * Mathf.PI * 82f * variacao * t)
                          * Mathf.Exp(-t * 28f) * 0.55f;
            dados[i] = Mathf.Clamp((ultimo * 0.75f + thump) * envelope, -1f, 1f);
        }
        var clip = AudioClip.Create("PassoProcedural", amostras, 1, taxa, false);
        clip.SetData(dados, 0);
        return clip;
    }

    private void Start()
    {
        EnsureAudioSource();
        lastPosition = transform.position;
        nextStepTime = 0f;
        currentPhase = 0f;
        started = false;
        IsMoving = false;
        movingTime = 0f;
        forcarParadoAteFrame = -1;
        StepCount = 0;
    }

    /// <summary>
    /// Para imediatamente (chamado pelo DirectLocomotion no frame em que o
    /// input é solto, ao perder foco e ao sair do Play Mode). O contador de
    /// passos é mantido só para diagnóstico.
    /// </summary>
    public void Parar()
    {
        IsMoving = false;
        movingTime = 0f;
        // Ignora a amostra de posição do frame anterior (a ordem dos Update()
        // entre componentes não é garantida) e não reinicia o relógio: assim
        // não dispara um passo fantasma no instante em que você solta o input.
        forcarParadoAteFrame = Time.frameCount + 1;
    }

    private void Update()
    {
        Vector3 currentPosition = transform.position;
        Vector3 horizontal = new Vector3(currentPosition.x - lastPosition.x, 0f, currentPosition.z - lastPosition.z);
        float moved = horizontal.magnitude;
        lastPosition = currentPosition;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (Time.frameCount <= forcarParadoAteFrame)
        {
            IsMoving = false;
            movingTime = 0f;
            return;
        }

        float speed = moved / dt;

        // Histerese: entra andando acima de speedThreshold, só volta a parado
        // abaixo de stopSpeedThreshold e depois do tempo mínimo. Sem isso o
        // IsMoving oscila e o bob da câmera "tremeluz" ligando/desligando.
        if (!IsMoving)
        {
            if (speed > speedThreshold)
            {
                IsMoving = true;
                movingTime = 0f;
            }
        }
        else
        {
            movingTime += dt;
            if (speed < stopSpeedThreshold && movingTime >= minMovingTime)
            {
                IsMoving = false;
                movingTime = 0f;
            }
        }

        Tick(Time.time);
    }

    /// <summary>Lógica isolada para teste: dispara no relógio exato, uma vez por intervalo.</summary>
    public void Tick(float now)
    {
        if (!IsMoving) return; // parado: relógio congela, sem som e sem avanço de fase

        // Tolerância de 1 ms: Time.time é float, então 2,2 + 1,1 pode dar 3,3000001
        // e o passo seria perdido exatamente no limite.
        if (!started || now + 0.001f >= nextStepTime)
        {
            PlayFootstepSound();
            nextStepTime = now + stepInterval;
            currentPhase = 0f;
            started = true;
            return;
        }

        currentPhase = Mathf.Clamp01(1f - (nextStepTime - now) / Mathf.Max(0.01f, stepInterval));
    }

    private void PlayFootstepSound()
    {
        StepCount++;
        EnsureAudioSource();
        if (footstepClips == null || footstepClips.Length == 0) return;
        var clip = footstepClips[Random.Range(0, footstepClips.Length)];
        if (clip != null) audioSource.PlayOneShot(clip, volume);
    }
}
