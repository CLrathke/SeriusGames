using SeriusGames.Entrada;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Movimento direto do XR Origin. A velocidade é literal em metros por segundo.
///
/// Anti-drift: suavização do stick + histerese + confirmação de frames.
///
/// Movimento apenas frente/trás: o eixo X do stick e as teclas A/D são
/// ignorados. O giro da cadeira continua sendo o atual (CadeiraC400Controller
/// pelo olhar); nenhum controle novo foi adicionado.
///
/// Colisão DEFINITIVA: usa o CharacterController nativo do XR Origin. Ele tem
/// resolução de contato, deslizamento em paredes e step offset embutidos, e é
/// o mesmo sistema usado pelo motor físico do Unity — não depende de raycasts
/// manuais. O RampGroundFollow continua ajustando apenas o Y para a rampa.
/// A altura é travada durante o Move: encostar no cone bloqueia na horizontal,
/// mas nunca empurra a cadeira para cima dele.
/// </summary>
public class DirectLocomotion : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("Objeto que é movido (XR Origin). Se vazio, usa este GameObject.")]
    public Transform rig;
    [Tooltip("Direção do olhar (Main Camera). Se vazio, usa Camera.main.")]
    public Transform head;

    [Header("Velocidade")]
    [Tooltip("Metros por segundo. Valor literal, sem multiplicadores. 0,97 m/s = 3,5 km/h.")]
    public float speed = 0.97f;
    [Range(0f, 0.5f)] public float deadzone = 0.15f;
    [Range(1f, 3f)] public float responseCurve = 1.2f;

    [Header("Anti-drift")]
    [Tooltip("Ajustado para responder a empurroes leves sem perder anti-drift.")]
    [Range(1, 12)] public int confirmFrames = 2;
    [Range(0f, 0.2f)] public float hysteresis = 0.02f;
    [Range(0f, 0.9f)] public float inputSmoothing = 0.55f;

    [Header("Corpo / colisão")]
    [Tooltip("Raio do CharacterController em metros.")]
    public float bodyRadius = 0.3f;
    [Tooltip("Altura do CharacterController em metros.")]
    public float bodyHeight = 1.8f;
    [Tooltip("Altura máxima de degrau que o controller transpõe.")]
    public float stepHeight = 0.2f;

    [Header("EEG (Emotiv Insight) - DESLIGADO no controle tradicional")]
    [Tooltip("Desligado = somente teclado/joystick movem o jogador.")]
    public bool usarEeg = false;
    [Tooltip("Receptor UDP. Se vazio, usa o deste GameObject ou cria um.")]
    public EegUdpReceiver eegReceiver;
    [Tooltip("Velocidade da rotação comandada pela IMU, em graus por segundo.")]
    public float eegTurnSpeed = 60f;

    [Header("Entrada modular (opcional)")]
    [Tooltip("Roteador de dispositivos externos. Vazio = comportamento atual.")]
    public RoteadorEntrada entradaModular;

    private InputAction stickAction;
    private Vector2 smoothedInput;
    private int heldFrames;
    private CharacterController controller;
    private FootstepController footstep;
    private bool parado = true;

    // Anti-drift de hardware: o valor do stick no momento da leitura inicial e'
    // guardado como vies e subtraido de todas as leituras seguintes.
    private Vector2 stickBias;
    private bool stickCalibrado;
    // Apos perder o foco, o Input System pode nao entregar o key-up. So aceitamos
    // o teclado de novo depois que todas as teclas de movimento forem soltas.
    private bool exigirSoltoTeclado;

    /// <summary>Velocidade horizontal real pedida neste frame (0 = parado).</summary>
    public float VelocityRequested { get; private set; }

    private void OnEnable()
    {
        if (rig == null) rig = transform;
        if (head == null && Camera.main != null) head = Camera.main.transform;

        if (usarEeg)
        {
            if (eegReceiver == null) eegReceiver = GetComponent<EegUdpReceiver>();
            if (eegReceiver == null) eegReceiver = gameObject.AddComponent<EegUdpReceiver>();
        }

        footstep = rig.GetComponent<FootstepController>();
        controller = rig.GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.radius = bodyRadius;
            controller.height = bodyHeight;
            controller.center = new Vector3(0f, bodyHeight * 0.5f, 0f);
            controller.stepOffset = stepHeight;
            controller.slopeLimit = 45f;
            controller.skinWidth = 0.03f;
            controller.detectCollisions = true;
            // Piso e rampa não são paredes: o Y é controlado pelo RampGroundFollow.
            // Sem isso, o CC sobe em cima do InfiniteTrack e a câmera fica alta.
            controller.excludeLayers = (1 << 6) | (1 << 8); // Track + Ramp
        }

        // Binding direto (sem composite): funciona igual no headset, no
        // Device Simulator e no teclado de teste, sem depender de resolve de
        // composite 2DVector.
        stickAction = new InputAction("Direct Move Stick", InputActionType.Value, expectedControlType: "Vector2");
        // Caminhos reais do Input System: o stick e' 'joystick' (alias 'primary2DAxis').
        // O antigo '/{Primary2DAxis}' era um seletor de usage invalido e nunca
        // entregava valores do controle no Quest/PCVR.
        stickAction.AddBinding("<XRController>{LeftHand}/joystick");
        stickAction.AddBinding("<XRController>{LeftHand}/primary2DAxis");
        stickAction.AddBinding("<XRController>{RightHand}/joystick");
        stickAction.AddBinding("<XRController>{RightHand}/primary2DAxis");
        stickAction.AddBinding("<Gamepad>/leftStick");
        stickAction.Enable();

        smoothedInput = Vector2.zero;
        heldFrames = 0;
        parado = true;
        VelocityRequested = 0f;
        stickBias = Vector2.zero;
        stickCalibrado = false;
        exigirSoltoTeclado = false;
    }

    private void OnDisable()
    {
        Parar();
        if (stickAction == null) return;
        stickAction.Disable();
        stickAction.Dispose();
        stickAction = null;
    }

    // Se o Editor perder o foco (clique fora da Game view), o Input System pode
    // não receber o key-up e a tecla fica "pressionada" para sempre. Na dúvida,
    // parar é sempre seguro.
    private void OnApplicationFocus(bool focus)
    {
        if (!focus)
        {
            Parar();
            exigirSoltoTeclado = true;
            stickCalibrado = false; // recalibra o stick ao voltar
        }
        else Parar();
    }

    private void OnApplicationPause(bool pause)
    {
        if (pause)
        {
            Parar();
            exigirSoltoTeclado = true;
            stickCalibrado = false;
        }
    }

    /// <summary>
    /// Zera QUALQUER movimento pendente no mesmo frame. Chamado ao soltar o
    /// input, ao sair do Play Mode e ao perder o foco — é a garantia de que a
    /// caminhada nunca fica "travada" ligada.
    /// </summary>
    private void Parar()
    {
        smoothedInput = Vector2.zero;
        heldFrames = 0;
        VelocityRequested = 0f;
        if (!parado)
        {
            parado = true;
            if (footstep != null) footstep.Parar();
        }
    }

    /// <summary>
    /// Teclado tem prioridade sobre o stick. Antes, um stick com drift acima da
    /// zona morta impedia a leitura do teclado — incluindo o soltar da tecla.
    /// </summary>
    private Vector2 LerManual()
    {
        var kb = Keyboard.current;
        Vector2 teclado = Vector2.zero;
        if (kb != null)
        {
            bool w = kb.wKey.isPressed;
            bool s = kb.sKey.isPressed;
            bool a = kb.aKey.isPressed;
            bool d = kb.dKey.isPressed;

            if (exigirSoltoTeclado)
            {
                // So volta a ler o teclado depois que o jogador soltou W/A/S/D.
                if (!(w || s || a || d)) exigirSoltoTeclado = false;
            }
            else
            {
                if (w) teclado.y += 1f;
                if (s) teclado.y -= 1f;
                // A/D continuam sendo lidos acima apenas para liberar o
                // exigirSoltoTeclado; nao comandam deslocamento lateral.
            }
        }
        if (teclado.sqrMagnitude > 0.0001f) return teclado;

        Vector2 stick = stickAction != null ? stickAction.ReadValue<Vector2>() : Vector2.zero;

        // Calibragem so em repouso: se o jogador ja estiver empurrando o stick
        // no primeiro frame, esse valor e' comando — nao pode virar vies e
        // cancelar o movimento (sintoma de "controle que nao responde").
        // Calibra pelo eixo que realmente move (Y). O eixo X e' ignorado.
        if (!stickCalibrado && Mathf.Abs(stick.y) < 0.12f)
        {
            stickBias = stick;
            stickCalibrado = true;
        }
        Vector2 corrigido = stick - stickBias;
        corrigido.x = 0f; // sem andar de lado

        // Zona morta DURA: resíduo do stick vira zero absoluto.
        if (Mathf.Abs(corrigido.y) < deadzone + hysteresis) return Vector2.zero;
        return corrigido;
    }

    private void Update()
    {
        Vector2 raw = LerManual();

        // Entrada modular so entra quando teclado/XR estao parados. Se o campo
        // estiver vazio (padrao), nada muda em relacao ao comportamento atual.
        if (raw.sqrMagnitude <= 0.0001f && entradaModular != null)
            raw = entradaModular.Estado.Movimento;

        // Joystick/teclado são a única fonte de movimento (EEG desligado).
        if (raw.sqrMagnitude > 0.0001f)
        {
            smoothedInput = Vector2.Lerp(smoothedInput, raw, Mathf.Clamp01(inputSmoothing));
            float threshold = heldFrames >= confirmFrames ? deadzone : deadzone + hysteresis;

            if (smoothedInput.magnitude < threshold)
            {
                heldFrames = 0;
                return;
            }
            if (heldFrames < confirmFrames)
            {
                heldFrames++;
                return;
            }

            parado = false;
            MoveWithInput(smoothedInput, Time.deltaTime);
            return;
        }

        // Soltou o manual: zera na hora. No controle tradicional nada mais move.
        Parar();

        if (!usarEeg) return;
        if (eegReceiver == null) return;
        if (!eegReceiver.Fresh) return;

        // v4: yaw/pitch/roll já são aplicados no Camera Offset pelo
        // CameraHeightFix. Só o fallback v3 usa o giro binário aqui.
        if (!eegReceiver.HasHeadOrientation) ApplyTurn(eegReceiver.Turn);

        if (eegReceiver.Forward)
        {
            // A ponte já aplicou limiar de força, histerese e dwell. Aqui o
            // comando é cheio para chegar aos 0,97 m/s alvo (o 'pow' da ponte
            // é só confiança do classificador, não intensidade do passo).
            MoveWithInput(new Vector2(0f, 1f), Time.deltaTime);
        }
    }

    /// <summary>Rota o XR Origin com o sinal da IMU (giro da cabeça).</summary>
    private void ApplyTurn(float turn)
    {
        if (Mathf.Abs(turn) < 0.01f || rig == null) return;
        rig.Rotate(Vector3.up, turn * eegTurnSpeed * Time.deltaTime, Space.World);
    }

    /// <summary>Aplica o movimento. Usado pelo Update e pelos diagnósticos.</summary>
    public void MoveWithInput(Vector2 input, float deltaTime)
    {
        if (rig == null || head == null || deltaTime <= 0f) return;

        // Defesa final: mesmo chamadas externas/diagnosticas so andam na frente.
        input.x = 0f;
        float magnitude = input.magnitude;
        if (magnitude < deadzone + hysteresis) return;

        float scaled = (magnitude - deadzone - hysteresis) / Mathf.Max(0.01f, 1f - deadzone - hysteresis);
        scaled = Mathf.Pow(Mathf.Clamp01(scaled), Mathf.Max(1f, responseCurve));
        // Descarta empurrões residuais muito fracos (stick com drift leve).
        if (scaled < 0.05f) return;
        input = input / magnitude * scaled;

        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) return;
        forward.Normalize();

        Vector3 velocity = forward * input.y;
        if (velocity.sqrMagnitude > 1f) velocity.Normalize();

        Vector3 delta = velocity * speed * deltaTime;
        VelocityRequested = delta.magnitude / Mathf.Max(0.0001f, deltaTime);

        // O pedido de movimento e sempre horizontal (ProjectOnPlane acima).
        // Guarda a altura atual para que a resolução de colisão do
        // CharacterController nao transforme o contato com um objeto baixo
        // (como o cone da corrida) em um "degrau" e faca a cadeira subir nele.
        float yAntes = rig.position.y;
        if (controller != null && controller.enabled)
            controller.Move(delta);
        else
            rig.position += delta;

        Vector3 pos = rig.position;
        if (pos.y > yAntes + 0.0001f)
        {
            pos.y = yAntes;
            rig.position = pos;
        }
        // A rampa continua sendo a única fonte de Y: RampGroundFollow ajusta
        // no LateUpdate, depois deste clamp. Nenhum controle novo foi criado.
    }
}
