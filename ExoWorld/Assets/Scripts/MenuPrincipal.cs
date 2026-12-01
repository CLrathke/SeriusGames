using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Menu principal do EXOWORLD XR.
/// START inicia a experiência; ESC (ou botão Norte do gamepad) reabre o menu.
/// O botão de fase alterna entre o parque (Fase 1) e a cidade de São Paulo (Fase 2).
/// Volume, gráficos, idioma e som são persistidos em PlayerPrefs.
/// A iluminação NÃO é controlada aqui — ela é fixa e estável.
/// </summary>
public class MenuPrincipal : MonoBehaviour
{
    [Header("Painéis")]
    public GameObject painelMenu;
    public GameObject painelOpcoes;
    public GameObject overlayMenu;

    [Header("Botões")]
    public Button botaoStart;
    public Button botaoOpcoes;
    public Button botaoVoltar;
    public Button botaoFase;
    public Text textoFase;

    [Header("Configurações")]
    public Slider sliderVolume;
    public Toggle toggleSom;
    public Dropdown dropdownGraficos;
    public Dropdown dropdownIdioma;

    [Header("Textos (localização)")]
    public Text textoTitulo;
    public Text textoTituloSecundario;
    public Text textoTagline;
    public Text textoSubtitulo;
    public Text textoStart;
    public Text textoOpcoes;
    public Text textoTituloOpcoes;
    public Text textoSubtituloOpcoes;
    public Text textoVolume;
    public Text textoSom;
    public Text textoGraficos;
    public Text textoIdioma;
    public Text textoVoltar;
    public Text textoDica;
    public Text textoToggleSom;

    private const string KVolume = "EXO_volume";
    private const string KSom = "EXO_som";
    private const string KGraficos = "EXO_graficos";
    private const string KIdioma = "EXO_idioma";

    // Cenas das duas fases. O botão de fase alterna entre elas.
    private const string CenaFase1 = "SampleScene";
    private const string CenaFase2 = "Fase2_SaoPaulo";

    private bool somAtual = true;

    // Botoes fisicos: teclado, gamepad e controladores XR (Quest/PCVR).
    // Sem isto o menu abre pausado (timeScale=0) e so era possivel sair
    // clicando na UI com o mouse — impossivel dentro do headset.
    private InputAction acaoMenu;
    private InputAction acaoStart;
    private InputAction acaoFase;

    /// <summary>No Quest/Android a experiencia roda sempre no nivel Performance.</summary>
    private static int MaxNivelGraficos()
    {
#if UNITY_ANDROID || UNITY_IOS
        return 1;
#else
        return QualitySettings.names.Length - 1;
#endif
    }

    private void Start()
    {
        if (botaoStart != null) botaoStart.onClick.AddListener(IniciarJogo);
        if (botaoOpcoes != null) botaoOpcoes.onClick.AddListener(AbrirOpcoes);
        if (botaoVoltar != null) botaoVoltar.onClick.AddListener(FecharOpcoes);
        if (botaoFase != null) botaoFase.onClick.AddListener(AlternarFase);

        if (sliderVolume != null) sliderVolume.onValueChanged.AddListener(OnVolume);
        if (toggleSom != null) toggleSom.onValueChanged.AddListener(OnSom);
        if (dropdownGraficos != null) dropdownGraficos.onValueChanged.AddListener(OnGraficos);
        if (dropdownIdioma != null) dropdownIdioma.onValueChanged.AddListener(OnIdioma);

#if ENABLE_INPUT_SYSTEM
        acaoMenu = new InputAction("EXO Menu", InputActionType.Button);
        acaoMenu.AddBinding("<Keyboard>/escape");
        acaoMenu.AddBinding("<Gamepad>/buttonNorth");
        acaoMenu.AddBinding("<XRController>{LeftHand}/secondaryButton");
        acaoMenu.AddBinding("<XRController>{RightHand}/secondaryButton");
        acaoMenu.AddBinding("<XRController>{LeftHand}/menuButton");
        acaoMenu.Enable();

        acaoStart = new InputAction("EXO Start", InputActionType.Button);
        acaoStart.AddBinding("<Keyboard>/enter");
        acaoStart.AddBinding("<Keyboard>/space");
        acaoStart.AddBinding("<Gamepad>/buttonSouth");
        acaoStart.AddBinding("<XRController>{LeftHand}/primaryButton");
        acaoStart.AddBinding("<XRController>{RightHand}/primaryButton");
        acaoStart.AddBinding("<XRController>{LeftHand}/trigger");
        acaoStart.AddBinding("<XRController>{RightHand}/trigger");
        acaoStart.Enable();

        // Troca de fase tambem por controle fisico: o XRI pode desabilitar o
        // InputSystemUIInputModule em Play Mode, deixando o botao da UI morto.
        acaoFase = new InputAction("EXO Fase", InputActionType.Button);
        acaoFase.AddBinding("<Keyboard>/f");
        acaoFase.AddBinding("<Gamepad>/buttonWest");
        acaoFase.AddBinding("<XRController>{LeftHand}/gripPressed");
        acaoFase.AddBinding("<XRController>{RightHand}/gripPressed");
        acaoFase.Enable();
#endif

        CarregarPreferencias();

        if (overlayMenu != null) overlayMenu.SetActive(true);
        if (painelMenu != null) painelMenu.SetActive(true);
        Time.timeScale = 0f;

        // O Dropdown da UI inicializa seu TweenRunner no Start(), que so roda
        // quando o GameObject esta ativo. Ativamos o painel por um frame no
        // inicio para que todos os controles ja estejam prontos quando o
        // jogador abrir as opcoes (evita NullReference ao abrir um dropdown).
        if (painelOpcoes != null) StartCoroutine(InicializarPainelOpcoes());
    }

    private System.Collections.IEnumerator InicializarPainelOpcoes()
    {
        painelOpcoes.SetActive(true);
        yield return null; // deixa o Start() dos controles rodar
        painelOpcoes.SetActive(false);
    }

    private void Update()
    {
        bool menuPressionado = false;
        bool startPressionado = false;
        bool fasePressionado = false;
#if ENABLE_INPUT_SYSTEM
        if (acaoMenu != null && acaoMenu.WasPressedThisFrame()) menuPressionado = true;
        if (acaoStart != null && acaoStart.WasPressedThisFrame()) startPressionado = true;
        if (acaoFase != null && acaoFase.WasPressedThisFrame()) fasePressionado = true;
#else
        if (Input.GetKeyDown(KeyCode.Escape)) menuPressionado = true;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) startPressionado = true;
        if (Input.GetKeyDown(KeyCode.F)) fasePressionado = true;
#endif

        bool menuAberto = painelMenu != null && painelMenu.activeSelf;
        bool opcoesAbertas = painelOpcoes != null && painelOpcoes.activeSelf;

        // F (ou X do gamepad / grip do controle) troca de fase sem depender da UI.
        if (fasePressionado && menuAberto && !opcoesAbertas)
        {
            AlternarFase();
            return;
        }

        // START (ou A/gatilho do controle) inicia a experiencia mesmo sem UI
        // espacial configurada — essencial em VR, onde o mouse nao existe.
        if (startPressionado && menuAberto && !opcoesAbertas)
        {
            IniciarJogo();
            return;
        }

        if (!menuPressionado) return;
        if (opcoesAbertas) FecharOpcoes();
        else AlternarMenu();
    }

    private void CarregarPreferencias()
    {
        float volume = PlayerPrefs.GetFloat(KVolume, 1f);
        bool som = PlayerPrefs.GetInt(KSom, 1) == 1;
        somAtual = som;
        int graficos = Mathf.Clamp(PlayerPrefs.GetInt(KGraficos, QualitySettings.GetQualityLevel()),
                                   0, MaxNivelGraficos());
        int idioma = PlayerPrefs.GetInt(KIdioma, 0);

        if (sliderVolume != null) sliderVolume.SetValueWithoutNotify(volume);
        if (toggleSom != null) toggleSom.SetIsOnWithoutNotify(som);
        if (dropdownGraficos != null && graficos < dropdownGraficos.options.Count)
            dropdownGraficos.SetValueWithoutNotify(graficos);
        if (dropdownIdioma != null && idioma < dropdownIdioma.options.Count)
            dropdownIdioma.SetValueWithoutNotify(idioma);

        AplicarVolume(volume, som);
        AplicarGraficos(graficos);
        AplicarIdioma(idioma);
    }

    private void OnDestroy()
    {
#if ENABLE_INPUT_SYSTEM
        if (acaoMenu != null) { acaoMenu.Dispose(); acaoMenu = null; }
        if (acaoStart != null) { acaoStart.Dispose(); acaoStart = null; }
        if (acaoFase != null) { acaoFase.Dispose(); acaoFase = null; }
#endif
    }

    public void IniciarJogo()
    {
        if (painelMenu != null) painelMenu.SetActive(false);
        if (painelOpcoes != null) painelOpcoes.SetActive(false);
        if (overlayMenu != null) overlayMenu.SetActive(false);
        Time.timeScale = 1f;
    }

    /// <summary>
    /// Alterna entre as duas fases. O tempo é liberado antes do carregamento
    /// para que a nova cena não abra pausada.
    /// </summary>
    public void AlternarFase()
    {
        string atual = SceneManager.GetActiveScene().name;
        string destino = atual == CenaFase2 ? CenaFase1 : CenaFase2;
        Time.timeScale = 1f;
        SceneManager.LoadScene(destino);
    }

    public void AlternarMenu()
    {
        if (painelMenu == null) return;
        bool abrir = !painelMenu.activeSelf;
        if (overlayMenu != null) overlayMenu.SetActive(abrir);
        painelMenu.SetActive(abrir);
        if (!abrir && painelOpcoes != null) painelOpcoes.SetActive(false);
        Time.timeScale = abrir ? 0f : 1f;
    }

    public void AbrirOpcoes()
    {
        if (painelMenu != null) painelMenu.SetActive(false);
        if (painelOpcoes != null) painelOpcoes.SetActive(true);
        Time.timeScale = 0f;
    }

    public void FecharOpcoes()
    {
        if (painelOpcoes != null) painelOpcoes.SetActive(false);
        if (painelMenu != null) painelMenu.SetActive(true);
        Time.timeScale = 0f;
    }

    private void OnVolume(float v)
    {
        PlayerPrefs.SetFloat(KVolume, v);
        PlayerPrefs.Save();
        AplicarVolume(v, toggleSom != null && toggleSom.isOn);
    }

    private void OnSom(bool ligado)
    {
        somAtual = ligado;
        PlayerPrefs.SetInt(KSom, ligado ? 1 : 0);
        PlayerPrefs.Save();
        AplicarVolume(sliderVolume != null ? sliderVolume.value : 1f, ligado);
        AtualizarTextoSom();
    }

    private void AtualizarTextoSom()
    {
        int idioma = PlayerPrefs.GetInt(KIdioma, 0);
        string ligado = idioma == 1 ? "ON" : idioma == 2 ? "ACTIVADO" : "ATIVADO";
        string desligado = idioma == 1 ? "OFF" : idioma == 2 ? "DESACTIVADO" : "DESATIVADO";
        SetTexto(textoToggleSom, somAtual ? ligado : desligado);
    }

    private void AplicarVolume(float v, bool ligado)
    {
        AudioListener.volume = ligado ? Mathf.Clamp01(v) : 0f;
    }

    private void OnGraficos(int indice)
    {
        int aplicado = Mathf.Clamp(indice, 0, MaxNivelGraficos());
        if (aplicado != indice && dropdownGraficos != null)
            dropdownGraficos.SetValueWithoutNotify(aplicado);
        PlayerPrefs.SetInt(KGraficos, aplicado);
        PlayerPrefs.Save();
        AplicarGraficos(aplicado);
    }

    private void AplicarGraficos(int indice)
    {
        QualitySettings.SetQualityLevel(Mathf.Clamp(indice, 0, MaxNivelGraficos()), true);
    }

    private void OnIdioma(int indice)
    {
        PlayerPrefs.SetInt(KIdioma, indice);
        PlayerPrefs.Save();
        AplicarIdioma(indice);
    }

    private void AplicarIdioma(int indice)
    {
        SetTexto(textoTitulo, "EXO");
        SetTexto(textoTituloSecundario, "WORLD XR");

        switch (indice)
        {
            case 1:
                SetTexto(textoSubtitulo, "MIXED REALITY · EXOWORLD");
                SetTexto(textoTagline, "IMMERSIVE REHABILITATION · CTECVIDA");
                SetTexto(textoStart, "START");
                SetTexto(textoOpcoes, "OPTIONS");
                SetTexto(textoTituloOpcoes, "OPTIONS");
                SetTexto(textoSubtituloOpcoes, "CUSTOMIZE YOUR EXPERIENCE");
                SetTexto(textoVolume, "VOLUME");
                SetTexto(textoSom, "SOUND");
                SetTexto(textoGraficos, "GRAPHICS");
                SetTexto(textoIdioma, "LANGUAGE");
                SetTexto(textoVoltar, "BACK");
                SetTexto(textoDica, "ESC or gamepad Y opens the menu");
                break;
            case 2:
                SetTexto(textoSubtitulo, "REALIDAD MIXTA · EXOWORLD");
                SetTexto(textoTagline, "REHABILITACIÓN INMERSIVA · CTECVIDA");
                SetTexto(textoStart, "START");
                SetTexto(textoOpcoes, "OPCIONES");
                SetTexto(textoTituloOpcoes, "OPCIONES");
                SetTexto(textoSubtituloOpcoes, "PERSONALIZA TU EXPERIENCIA");
                SetTexto(textoVolume, "VOLUMEN");
                SetTexto(textoSom, "SONIDO");
                SetTexto(textoGraficos, "GRÁFICOS");
                SetTexto(textoIdioma, "IDIOMA");
                SetTexto(textoVoltar, "VOLVER");
                SetTexto(textoDica, "ESC o Y del mando abre el menú");
                break;
            default:
                SetTexto(textoSubtitulo, "REALIDADE MISTA · EXOWORLD");
                SetTexto(textoTagline, "REABILITAÇÃO IMERSIVA · CTECVIDA");
                SetTexto(textoStart, "INICIAR");
                SetTexto(textoOpcoes, "OPÇÕES");
                SetTexto(textoTituloOpcoes, "OPÇÕES");
                SetTexto(textoSubtituloOpcoes, "PERSONALIZE SUA EXPERIÊNCIA");
                SetTexto(textoVolume, "VOLUME");
                SetTexto(textoSom, "SOM");
                SetTexto(textoGraficos, "GRÁFICOS");
                SetTexto(textoIdioma, "IDIOMA");
                SetTexto(textoVoltar, "VOLTAR");
                SetTexto(textoDica, "ESC ou Y do controle abre o menu");
                break;
        }
        AtualizarTextoSom();
        AtualizarTextoFase(indice);
    }

    private void AtualizarTextoFase(int idioma)
    {
        if (textoFase == null) return;
        bool naCidade = SceneManager.GetActiveScene().name == CenaFase2;

        if (idioma == 1)
            SetTexto(textoFase, naCidade ? "PHASE 1 · PARK" : "PHASE 2 · SÃO PAULO");
        else if (idioma == 2)
            SetTexto(textoFase, naCidade ? "FASE 1 · PARQUE" : "FASE 2 · SÃO PAULO");
        else
            SetTexto(textoFase, naCidade ? "FASE 1 · PARQUE" : "FASE 2 · SÃO PAULO");
    }

    private static void SetTexto(Text t, string valor)
    {
        if (t != null) t.text = valor;
    }
}
