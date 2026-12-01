using UnityEngine;

/// <summary>
/// Relogio de passos DESATIVADO para a cadeira de rodas: nao cria AudioSource,
/// nao gera clipes e nao toca som nenhum. Permanece apenas como relogio
/// compativel com o DirectLocomotion (que chama Parar()).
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
        // Cadeira de rodas: nenhum som e nenhum AudioSource sao criados.
        var existente = GetComponent<AudioSource>();
        if (existente != null) existente.enabled = false;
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
        // Sem som: apenas mantem o contador para diagnostico.
        StepCount++;
    }
}
