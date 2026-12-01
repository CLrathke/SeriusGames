using UnityEngine;
using Unity.XR.CoreUtils;

/// <summary>
/// Mantém os olhos a 1,80 m do piso e adiciona o balanço da marcha.
/// Tudo é aplicado no Camera Offset para não brigar com o TrackedPoseDriver da câmera.
/// </summary>
public class CameraHeightFix : MonoBehaviour
{
    [Header("Altura")]
    [Tooltip("Altura dos olhos acima do chão, em metros.")]
    public float eyeHeight = 1.8f;

    [Header("Balanço da marcha")]
    [Tooltip("Liga/desliga o balanço.")]
    public bool walkBob = true;
    [Tooltip("Subida/descida em metros. 0,02 = 2 cm.")]
    public float bobVertical = 0.02f;
    [Tooltip("Deslocamento lateral em metros. 0,01 = 1 cm para cada lado.")]
    public float bobLateral = 0.01f;
    [Tooltip("Inclinação lateral em graus. 0,8° dá a sensação de peso alternando as pernas.")]
    public float bobRoll = 0.8f;
    [Tooltip("Distância por ciclo. Usado só se não houver FootstepController.")]
    public float bobStepDistance = 1.1f;
    [Tooltip("Segundos para o balanço entrar/sair. Evita o salto de 2 cm ao parar.")]
    [Range(0.05f, 1f)] public float bobFade = 0.2f;

    [Header("Cabeça pela IMU (Emotiv Insight) - DESLIGADO")]
    [Tooltip("Desligado = a cabeça é controlada apenas pelo HMD/headset VR.")]
    public bool usarImuNaCabeca = false;
    [Tooltip("Receptor UDP. Se vazio, usa o deste GameObject.")]
    public EegUdpReceiver eegReceiver;
    [Tooltip("Graus máximos para cada eixo quando o sinal chega a 1,0.")]
    public float imuYawGraus = 45f;
    public float imuPitchGraus = 20f;
    public float imuRollGraus = 20f;
    [Tooltip("Inverte o sentido de um eixo se o movimento parecer ao contrário.")]
    public bool inverterYaw;
    public bool inverterPitch;
    public bool inverterRoll;
    [Range(0.01f, 0.5f)] public float imuSuavizacao = 0.12f;

    [Header("Rumo pelo olhar")]
    [Tooltip("Enquanto anda, gira o corpo para ficar apontando onde você olha.")]
    public bool rumoPeloOlhar = true;
    [Tooltip("Só gira quando o rig estiver andando de verdade.")]
    public bool soAoAndar = true;
    [Tooltip("Graus por segundo do giro do corpo.")]
    public float velocidadeRumo = 90f;
    [Tooltip("Ignora diferenças pequenas para não tremular.")]
    public float zonaMortaRumo = 5f;

    private XROrigin origin;
    private FootstepController footstep;
    private Vector3 lastRigPosition;
    private float ciclo;
    private float bobWeight;
    private float bobY;
    private float bobX;
    private float bobZ;
    private Vector3 imuAtual;
    private float compensacaoRumo;
    private Vector3 ultimaPosicaoRumo;
    private bool imuAtivo;

    private void Start()
    {
        // Controle tradicional: força o desligamento mesmo se a cena tiver o
        // valor antigo serializado como ligado.
        usarImuNaCabeca = false;

        origin = GetComponent<XROrigin>();
        footstep = GetComponent<FootstepController>();
        eegReceiver = GetComponent<EegUdpReceiver>();
        lastRigPosition = transform.position;
        ultimaPosicaoRumo = transform.position;

        Apply();
        Invoke(nameof(Apply), 0.1f);
        Invoke(nameof(Apply), 0.5f);
    }

    private void LateUpdate()
    {
        UpdateBob();
        // Gira o corpo primeiro e só depois reaplica o offset: assim a
        // compensação de rumo entra na rotação da câmera desta mesma frame e
        // a visão não dá um "salto" duplo.
        if (rumoPeloOlhar) AjustarRumoPeloOlhar();
        Apply();
    }

    /// <summary>
    /// Vertical, lateral e roll vêm do mesmo relógio do áudio (StepPhase + StepCount).
    /// Os sinais alternam a cada passo: esquerda/direita reais, não um vai-e-volta só.
    /// </summary>
    private void UpdateBob()
    {
        float dt = Mathf.Max(0f, Time.deltaTime);
        bool moving;
        float intervalo = footstep != null
            ? Mathf.Max(0.2f, footstep.stepInterval)
            : Mathf.Max(0.2f, bobStepDistance);

        if (footstep != null)
        {
            // O relógio do balanço continua sendo exatamente o dos passos.
            moving = footstep.IsMoving;
            if (moving) ciclo = footstep.StepCount + footstep.StepPhase;
        }
        else
        {
            Vector3 now = transform.position;
            float moved = new Vector3(now.x - lastRigPosition.x, 0f, now.z - lastRigPosition.z).magnitude;
            lastRigPosition = now;
            moving = moved > 0.0005f;
            if (moving) ciclo += moved / Mathf.Max(0.1f, bobStepDistance);
        }

        // Rampa de amplitude: nunca zera o deslocamento de uma vez. É isso que
        // eliminava o "estalo" de 2 cm quando IsMoving mudava de estado.
        float alvo = (walkBob && moving) ? 1f : 0f;
        bobWeight = Mathf.MoveTowards(bobWeight, alvo, dt / Mathf.Max(0.02f, bobFade));

        if (!moving)
        {
            // Mantém a fase andando no mesmo ritmo enquanto a amplitude cai,
            // para a câmera voltar ao centro em vez de travar torta.
            ciclo += dt / intervalo;
        }

        if (bobWeight <= 0f)
        {
            bobY = 0f;
            bobX = 0f;
            bobZ = 0f;
            return;
        }

        float c = Mathf.Repeat(ciclo, 2f);
        // -cos: fase 0 = pé no chão = câmera no ponto mais baixo.
        bobY = -Mathf.Cos(c * Mathf.PI * 2f) * bobVertical * bobWeight;

        // Uma oscilação lateral completa a cada DOIS passos (pé esquerdo → direito).
        float sway = Mathf.Sin(c * Mathf.PI);
        bobX = sway * bobLateral * bobWeight;
        bobZ = sway * bobRoll * bobWeight;
    }

    /// <summary>
    /// A cabeça pela IMU está realmente ativa? Só nesse caso o olhar é uma
    /// direção independente do corpo e faz sentido girar o corpo até ela.
    /// </summary>
    private bool ImuAtiva()
    {
        if (!usarImuNaCabeca) return false;
        if (eegReceiver == null)
            eegReceiver = FindAnyObjectByType<EegUdpReceiver>();
        return eegReceiver != null && eegReceiver.Fresh
               && eegReceiver.HasHeadOrientation;
    }

    private void AjustarRumoPeloOlhar()
    {
        if (origin == null || !ImuAtiva()) return;
        var cam = origin.Camera;
        if (cam == null) return;

        // Só gira se o rig estiver andando de verdade (delta horizontal real).
        Vector3 agora = transform.position;
        Vector3 delta = agora - ultimaPosicaoRumo;
        ultimaPosicaoRumo = agora;
        Vector3 deltaH = new Vector3(delta.x, 0f, delta.z);
        if (soAoAndar && deltaH.sqrMagnitude < 0.00000001f) return;

        Vector3 corpo = transform.forward;
        Vector3 olhar = cam.transform.forward;
        corpo.y = 0f;
        olhar.y = 0f;
        if (corpo.sqrMagnitude < 0.000001f || olhar.sqrMagnitude < 0.000001f) return;
        corpo.Normalize();
        olhar.Normalize();

        float corpoYaw = Mathf.Atan2(corpo.x, corpo.z) * Mathf.Rad2Deg;
        float olharYaw = Mathf.Atan2(olhar.x, olhar.z) * Mathf.Rad2Deg;
        float diff = Mathf.DeltaAngle(corpoYaw, olharYaw);
        if (Mathf.Abs(diff) <= zonaMortaRumo) return;

        // Limita a velocidade para o giro ser suave, sem tremor.
        float maxPasso = Mathf.Max(0f, velocidadeRumo) * Time.deltaTime;
        float passo = Mathf.Clamp(diff, -maxPasso, maxPasso);
        if (Mathf.Abs(passo) < 0.0001f) return;

        transform.Rotate(Vector3.up, passo, Space.World);

        // O corpo girou, mas a visão não deve girar junto: descontamos o mesmo
        // ângulo do yaw aplicado ao Camera Offset (feito em Apply()).
        compensacaoRumo += passo;
    }

    private void Apply()
    {
        if (origin == null) return;
        var cam = origin.Camera;
        var offset = origin.CameraFloorOffsetObject;
        if (cam == null || offset == null) return;

        // O TrackedPoseDriver da câmera está em RotationOnly: ele NUNCA escreve
        // posição. Assim não existe o ciclo "TPD escreve / offset cancela" que
        // causava tremor. A posição é só nossa, sempre idêntica ao colisor.
        var local = cam.transform.localPosition;
        local.x = bobX;
        local.y = 0f;
        local.z = 0f;
        cam.transform.localPosition = local;

        var p = offset.transform.localPosition;
        p.x = 0f;
        p.y = eyeHeight + bobY;
        p.z = 0f;
        offset.transform.localPosition = p;

        // IMU 3 eixos: a rotação vai no Camera Offset, que já é dono da
        // orientação deste transform. Assim não brigamos com o TrackedPoseDriver
        // da câmera (ele continua controlando apenas a localRotation dela).
        // O DirectLocomotion cria o receiver no OnEnable; resolve também aqui
        // para não depender da ordem de Start entre componentes.
        imuAtivo = ImuAtiva();
        if (!imuAtivo) compensacaoRumo = 0f;

        Vector3 alvo = Vector3.zero;
        if (imuAtivo)
        {
            alvo = new Vector3(
                eegReceiver.HeadYaw * (inverterYaw ? -1f : 1f),
                eegReceiver.HeadPitch * (inverterPitch ? -1f : 1f),
                eegReceiver.HeadRoll * (inverterRoll ? -1f : 1f));
        }
        float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, imuSuavizacao));
        imuAtual = Vector3.Lerp(imuAtual, alvo, k);
        if (alvo.sqrMagnitude < 0.000001f && imuAtual.sqrMagnitude < 0.000001f)
            imuAtual = Vector3.zero;

        // Desconta o giro do corpo para a visão continuar apontando exatamente
        // onde a cabeça está: o corpo virou, a imagem não vira duas vezes.
        float yaw = imuAtual.x * imuYawGraus - (imuAtivo ? compensacaoRumo : 0f);
        float pitch = imuAtual.y * imuPitchGraus;
        float roll = imuAtual.z * imuRollGraus;
        offset.transform.localRotation = Quaternion.Euler(pitch, yaw, bobZ + roll);
    }
}
