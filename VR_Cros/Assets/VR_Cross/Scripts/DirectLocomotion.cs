using SeriusGames.Entrada;
using UnityEngine;
using UnityEngine.InputSystem;
using VRCross.Controle;

/// <summary>
/// Movimento direto do XR Origin. A velocidade é literal em metros por segundo.
/// Padrao atual: nivel 1 estimado da C400 = 0,36 m/s (1,29 km/h); re = 62,5%.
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
    [Tooltip("Metros por segundo. Nivel 1 estimado da C400: 4 mph / 5 = 0,36 m/s (1,29 km/h).")]
    public float speed = CadeiraC400Specs.VelocidadeNivel1;
    [Tooltip("Fator da re em relacao a frente. Manual C400: 2,5 mph / 4 mph = 0,625.")]
    [Range(0.1f, 1f)] public float backwardSpeedFactor = CadeiraC400Specs.FatorRe;
    [Range(0f, 0.5f)] public float deadzone = 0.15f;
    [Range(1f, 3f)] public float responseCurve = 1.0f;

    [Header("Anti-drift")]
    [Tooltip("Ajustado para responder a empurroes leves sem perder anti-drift.")]
    [Range(1, 12)] public int confirmFrames = 2;
    [Range(0f, 0.2f)] public float hysteresis = 0.02f;
    [Range(0f, 0.9f)] public float inputSmoothing = 0.3f;

    [Header("Corpo / colisão")]
    [Tooltip("Raio do CharacterController em metros.")]
    public float bodyRadius = 0.3f;
    [Tooltip("Altura do CharacterController em metros.")]
    public float bodyHeight = 1.8f;
    [Tooltip("Altura máxima de degrau. Manual C400: 2,4 pol. = 0,061 m.")]
    public float stepHeight = CadeiraC400Specs.ObstaculoMaximo;
    [Tooltip("Inclinação máxima em graus. Manual C400: 10 graus.")]
    [Range(0f, 45f)] public float slopeLimit = CadeiraC400Specs.InclinacaoMaximaGraus;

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

    [Header("Modos de controle")]
    [Tooltip("Falso = ignora teclado/joystick nativos (modo EMOTIV, voz ou IMU).")]
    public bool aceitarControlesNativos = true;
    [Tooltip("Verdadeiro = o giro vem de entradaModular.Estado.Giro.")]
    public bool aceitarGiroModular = false;
    [Tooltip("Verdadeiro = anda na direcao da cadeira (rig), nao do olhar.")]
    public bool moverNaDirecaoDoRig = false;
    [Tooltip("Graus por segundo do giro modular quando a cadeira esta parada.")]
    public float giroModularVelocidade = 90f;
    [Tooltip("Graus por segundo do giro no proprio eixo (sem andar). Reduzido para simular uma cadeira mais realista.")]
    public float giroModularVelocidadeParado = 30f;
    [Tooltip("Raio minimo de giro da C400. Manual: 26 pol. = 0,6604 m. Usado para limitar o giro enquanto anda.")]
    public float raioMinimoGiro = CadeiraC400Specs.RaioMinimoGiro;

    [Header("Giro por analógico (modo Joystick nativo)")]
    [Tooltip("Quando ligado, o analógico X do controle gira a cadeira. O giro pelo olhar é desligado para não conflitar.")]
    public bool giroPorAnalogico = true;

    [Header("Entrada modular direta (modo só IMU)")]
    [Tooltip("Verdadeiro = usa o comando analógico da ponte direto, sem zona morta/confirmacao/suavizacao; aplica rampa curta e giro proporcional.")]
    public bool entradaModularDireta = false;
    [Tooltip("Tempo (s) para chegar à velocidade pedida.")]
    [Range(0.05f, 1f)] public float rampaAceleracao = 0.05f;
    [Tooltip("Tempo (s) para parar quando o comando volta ao neutro.")]
    [Range(0.05f, 1f)] public float rampaDesaceleracao = 0.05f;

    private InputAction stickAction;
    private Vector2 smoothedInput;
    private int heldFrames;
    private CharacterController controller;
    private FootstepController footstep;
    private bool parado = true;
    // Estado do caminho analógico direto (modo 3).
    private float velocidadeDireta;

    // Anti-drift de hardware: o valor do stick no momento da leitura inicial e'
    // guardado como vies e subtraido de todas as leituras seguintes.
    private VRCross.CadeiraC400Controller cadeira;
    private Vector2 stickBias;
    private bool stickCalibrado;
    private float stickGiroValor;
    // Apos perder o foco, o Input System pode nao entregar o key-up. So aceitamos
    // o teclado de novo depois que todas as teclas de movimento forem soltas.
    private bool exigirSoltoTeclado;

    /// <summary>Velocidade horizontal real pedida neste frame (0 = parado).</summary>
    public float VelocityRequested { get; private set; }

    private void OnEnable()
    {
        if (rig == null) rig = transform;
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (cadeira == null) cadeira = FindAnyObjectByType<VRCross.CadeiraC400Controller>();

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
            controller.slopeLimit = slopeLimit;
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

        // Garantia final do menu de modos: este OnEnable pertence a um objeto
        // que ja esta na cena e executa em todo Play, inclusive com Reload
        // Domain/Scene desligados. Se o setup de Editor ja existir, Garantir()
        // retorna sem criar nada.
        InicializadorControleRuntime.Garantir();
    }

    private void OnDisable()
    {
        Parar();
        if (cadeira != null) cadeira.girarComOlhar = true;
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
        velocidadeDireta = 0f;
        stickGiroValor = 0f;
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
        stickGiroValor = 0f; // reset; preenchido só pelo caminho do stick
        // Nos modos modulares (EMOTIV/voz/IMU) o teclado e o stick nativos ficam
        // desligados para nao competir com o dispositivo escolhido no menu.
        if (!aceitarControlesNativos) return Vector2.zero;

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
        // Captura o giro do analógico X (mesmo se Y estiver na zona morta).
        if (giroPorAnalogico)
        {
            stickGiroValor = (Mathf.Abs(corrigido.x) >= deadzone + hysteresis)
                ? corrigido.x : 0f;
        }
        else
        {
            stickGiroValor = 0f;
        }
        corrigido.x = 0f; // sem andar de lado

        // Zona morta DURA: resíduo do stick vira zero absoluto.
        if (Mathf.Abs(corrigido.y) < deadzone + hysteresis) return Vector2.zero;
        return corrigido;
    }

    private void Update()
    {
        // Modo "só IMU" (3): o comando chega analógico e já filtrado pela ponte
        // (mediana, histerese, dwell, eixo dominante). Aqui não repetimos nada
        // disso — só aplicamos uma rampa curta e o giro proporcional à C400.
        if (entradaModularDireta)
        {
            UpdateDireto(Time.deltaTime);
            return;
        }
        // Ao sair do modo direto, garante que nenhuma velocidade fique pendente.
        velocidadeDireta = 0f;

        Vector2 raw = LerManual();

        bool modularAtivo = entradaModular != null && entradaModular.ativo;
        bool pararModular = false;

        if (modularAtivo)
        {
            EstadoControle estado = entradaModular.Estado;

            // Giro modular: a direcao da cadeira vem do dispositivo escolhido
            // (pitch/yaw do EMOTIV, comandos de voz ou eixo X do joystick).
            // Para respeitar o raio minimo de giro da C400 (0,6604 m), o giro
            // enquanto anda e limitado a v/r. Parada, gira no proprio eixo.
            if (aceitarGiroModular)
            {
                float velocidadeLinearModular = Mathf.Abs(estado.Movimento.y) > 0.01f
                    ? speed * (estado.Movimento.y < 0f ? backwardSpeedFactor : 1f)
                    : 0f;

                if (velocidadeLinearModular > 0.001f)
                    giroModularVelocidade = Mathf.Rad2Deg
                        * velocidadeLinearModular
                        / Mathf.Max(0.01f, raioMinimoGiro);
                else
                    giroModularVelocidade = giroModularVelocidadeParado;

                ApplyGiroModular(estado.Giro);
            }

            pararModular = estado.Parar;

            // Movimento modular so entra quando nao ha comando nativo concorrente.
            if (!pararModular && raw.sqrMagnitude <= 0.0001f)
                raw = estado.Movimento;
        }
        else if (raw.sqrMagnitude <= 0.0001f && entradaModular != null)
        {
            // Compatibilidade: roteador desligado publica estado zerado.
            raw = entradaModular.Estado.Movimento;
        }

        // "Parar" (voz ou botao) tem prioridade e congela a cadeira neste frame.
        if (pararModular)
        {
            Parar();
            return;
        }

        // Giro pelo analógico X (modo Joystick nativo). A cadeira gira
        // manualmente; o olhar (VR) continua independente.
        if (giroPorAnalogico && !modularAtivo && !entradaModularDireta && cadeira != null)
        {
            cadeira.girarComOlhar = false;
        }
        if (giroPorAnalogico && !modularAtivo && !entradaModularDireta
            && Mathf.Abs(stickGiroValor) > 0.01f && rig != null)
        {
            if (cadeira != null) cadeira.girarComOlhar = false;
            float vAtual = Mathf.Abs(smoothedInput.y) * speed;
            float turnSpeed = vAtual > 0.001f
                ? Mathf.Rad2Deg * vAtual / Mathf.Max(0.01f, raioMinimoGiro)
                : giroModularVelocidadeParado;
            rig.Rotate(Vector3.up, stickGiroValor * turnSpeed * Time.deltaTime, Space.World);
        }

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
            // comando é cheio para chegar à velocidade alvo (o 'pow' da ponte
            // é só confiança do classificador, não intensidade do passo).
            MoveWithInput(new Vector2(0f, 1f), Time.deltaTime);
        }
    }

    /// <summary>
    /// Caminho analógico direto (modo "só IMU"). O comando da ponte já vem
    /// filtrado (-1..1 em frente/ré e giro); aqui só aplicamos a rampa curta
    /// da C400 e o giro proporcional à velocidade real.
    /// </summary>
    private void UpdateDireto(float deltaTime)
    {
        if (entradaModular == null) return;

        EstadoControle estado = entradaModular.Estado;

        // "Parar" (botão/voz) continua tendo prioridade.
        if (estado.Parar)
        {
            Parar();
            return;
        }

        float alvo = Mathf.Clamp(estado.Movimento.y, -1f, 1f);
        float giro = Mathf.Clamp(estado.Giro, -1f, 1f) * (aceitarGiroModular ? 1f : 0f);

        // Rampa: acelera em rampaAceleracao e freia em rampaDesaceleracao.
        // A reversão passa por zero naturalmente (freia e depois acelera).
        float rampa = Mathf.Abs(alvo) >= Mathf.Abs(velocidadeDireta)
            ? rampaAceleracao
            : rampaDesaceleracao;
        velocidadeDireta = Mathf.MoveTowards(
            velocidadeDireta, alvo, deltaTime / Mathf.Max(0.01f, rampa));

        bool andando = Mathf.Abs(velocidadeDireta) > 0.005f;
        bool virando = Mathf.Abs(giro) > 0.01f;

        if (!andando && !virando)
        {
            if (!parado) Parar();
            VelocityRequested = 0f;
            return;
        }

        // Giro: enquanto anda, limitado ao raio mínimo da C400 (v/r); parada,
        // gira no próprio eixo na velocidade reduzida.
        if (virando && rig != null)
        {
            float vAtual = Mathf.Abs(velocidadeDireta) * speed;
            float giroVel = vAtual > 0.001f
                ? Mathf.Rad2Deg * vAtual / Mathf.Max(0.01f, raioMinimoGiro)
                : giroModularVelocidadeParado;
            rig.Rotate(Vector3.up, giro * giroVel * deltaTime, Space.World);
        }

        if (!andando || rig == null)
        {
            VelocityRequested = 0f;
            return;
        }

        parado = false;

        Transform direcao = moverNaDirecaoDoRig ? rig : head;
        if (direcao == null)
        {
            VelocityRequested = 0f;
            return;
        }
        Vector3 forward = Vector3.ProjectOnPlane(direcao.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
        {
            VelocityRequested = 0f;
            return;
        }
        forward.Normalize();

        float sinal = velocidadeDireta < 0f ? -1f : 1f;
        float fator = sinal < 0f ? backwardSpeedFactor : 1f;
        float velocidadeAtual = Mathf.Abs(velocidadeDireta) * speed * fator;
        Vector3 delta = forward * (sinal * velocidadeAtual * deltaTime);
        VelocityRequested = velocidadeAtual;

        // Mesma proteção do MoveWithInput: o Y é da rampa, não do contato.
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
    }

    /// <summary>Rota o XR Origin com o sinal da IMU (giro da cabeça).</summary>
    private void ApplyTurn(float turn)
    {
        if (Mathf.Abs(turn) < 0.01f || rig == null) return;
        rig.Rotate(Vector3.up, turn * eegTurnSpeed * Time.deltaTime, Space.World);
    }

    /// <summary>
    /// Giro vindo do modo modular (-1..1). Mantem a cadeira alinhada com o rig,
    /// entao a frente do rig e' a frente da cadeira.
    /// </summary>
    private void ApplyGiroModular(float giro)
    {
        if (!aceitarGiroModular || rig == null) return;
        if (Mathf.Abs(giro) < 0.01f) return;
        rig.Rotate(Vector3.up, giro * giroModularVelocidade * Time.deltaTime, Space.World);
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

        // No modo padrao a direcao e' o olhar (comportamento atual do VR Cros).
        // Nos modos modulares a direcao e' a frente do rig/cadeira.
        Transform direcao = moverNaDirecaoDoRig ? rig : head;
        Vector3 forward = Vector3.ProjectOnPlane(direcao.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) return;
        forward.Normalize();

        Vector3 velocity = forward * input.y;
        if (velocity.sqrMagnitude > 1f) velocity.Normalize();

        // Manual C400: a re e mais lenta que a frente (2,5 mph contra 4 mph).
        float velocidadeAtual = speed * (input.y < 0f ? backwardSpeedFactor : 1f);
        Vector3 delta = velocity * velocidadeAtual * deltaTime;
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
