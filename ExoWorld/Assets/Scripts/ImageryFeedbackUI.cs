using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD de imagética dentro do óculos: barra da força do comando (pow), com
/// marca no limiar de disparo. Mostra PARADO / CONFIRMANDO / ANDANDO.
///
/// É criado automaticamente em Play Mode (não precisa mexer na cena) e apenas
/// lê o EegUdpReceiver: não interfere na locomoção nem no input manual.
/// </summary>
[DisallowMultipleComponent]
public class ImageryFeedbackUI : MonoBehaviour
{
    [Header("Limiares (mesmos da ponte)")]
    public float limiteOn = 0.55f;
    public float limiteOff = 0.35f;

    [Header("Posição no campo de visão")]
    [Tooltip("Distância da câmera, em metros.")]
    public float distancia = 1.05f;
    [Tooltip("Deslocamento vertical em relação ao centro da câmera, em metros.")]
    public float altura = -0.24f;
    [Tooltip("Deslocamento para o lado direito, em metros (painel no canto).")]
    public float deslocamentoLateral = 0.30f;
    public float escala = 0.00055f;
    [Tooltip("Segundos em que o painel permanece visível após o último sinal.")]
    public float tempoVisivel = 5f;

    private EegUdpReceiver receiver;
    private Image barra;
    private Image marca;
    private Text titulo;
    private Text status;
    private Text percentual;
    private Text dica;
    private Canvas canvas;
    private float mostrado;
    private float ultimaAtividade;

    private static readonly Color Cinzento = new Color(0.36f, 0.40f, 0.45f, 1f);
    private static readonly Color Amarelo = new Color(1.00f, 0.78f, 0.20f, 1f);
    private static readonly Color Verde = new Color(0.18f, 0.92f, 0.45f, 1f);
    private static readonly Color VerdeForte = new Color(0.10f, 1.00f, 0.35f, 1f);
    private static readonly Color Vermelho = new Color(1.00f, 0.36f, 0.36f, 1f);
    private static readonly Color Fundo = new Color(0.04f, 0.05f, 0.08f, 0.55f);

    // Controle tradicional: o HUD de imagética não é criado.
    public const bool Habilitado = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CriarAutomaticamente()
    {
        if (!Habilitado) return;
        if (FindAnyObjectByType<ImageryFeedbackUI>() != null) return;
        var go = new GameObject("ImageryFeedbackHUD", typeof(RectTransform));
        go.AddComponent<ImageryFeedbackUI>();
    }

    private void Awake()
    {
        receiver = FindAnyObjectByType<EegUdpReceiver>();
        ultimaAtividade = Time.unscaledTime;
        ConstruirUI();
    }

    private void ConstruirUI()
    {
        var canvasGo = gameObject;
        canvas = canvasGo.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
        }
        var raiz = canvasGo.GetComponent<RectTransform>();
        raiz.sizeDelta = new Vector2(420f, 132f);
        // A Main Camera tem escala não uniforme: nunca parentear o Canvas nela.
        // O painel é posicionado em coordenadas de mundo no LateUpdate.
        raiz.localScale = Vector3.one * escala;

        var painel = RectCheio("Painel", raiz);
        AdicionarImagem(painel, Fundo);

        var fonte = FonteSegura();
        titulo = CriarTexto("Titulo", raiz, fonte, 21, new Vector2(14f, 10f),
                            new Vector2(150f, 28f), TextAnchor.MiddleLeft, Cinzento);
        titulo.text = "IMAGÉTICA";

        status = CriarTexto("Status", raiz, fonte, 20, new Vector2(250f, 10f),
                            new Vector2(156f, 28f), TextAnchor.MiddleRight, Cinzento);
        status.text = "PARADO";

        var trilha = RectFixo("Trilha", raiz, 14f, 46f, 392f, 26f);
        AdicionarImagem(trilha, new Color(0.16f, 0.18f, 0.22f, 1f));

        var preenchimento = RectCheio("Preenchimento", trilha);
        preenchimento.anchorMin = new Vector2(0f, 0f);
        preenchimento.anchorMax = new Vector2(0f, 1f);
        preenchimento.pivot = new Vector2(0f, 0.5f);
        preenchimento.offsetMin = new Vector2(3f, 3f);
        preenchimento.offsetMax = new Vector2(3f, -3f);
        // Sem sprite, Image.Type.Filled é ignorado pelo Unity: a largura do
        // RectTransform é o que controla o preenchimento.
        barra = AdicionarImagem(preenchimento, Cinzento);

        marca = AdicionarImagem(RectCheio("Marca", trilha), Amarelo);
        marca.rectTransform.anchorMin = new Vector2(Mathf.Clamp01(limiteOn), 0f);
        marca.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(limiteOn), 1f);
        marca.rectTransform.offsetMin = new Vector2(-1.5f, -5f);
        marca.rectTransform.offsetMax = new Vector2(1.5f, 5f);

        percentual = CriarTexto("Percentual", raiz, fonte, 18, new Vector2(14f, 82f),
                                new Vector2(100f, 26f), TextAnchor.MiddleLeft, Cinzento);
        percentual.text = "0 %";

        dica = CriarTexto("Dica", raiz, fonte, 16, new Vector2(120f, 82f),
                          new Vector2(286f, 26f), TextAnchor.MiddleRight, Cinzento);
        dica.text = "Pense em FRENTE (push) para andar";
    }

    private static Font FonteSegura()
    {
        Font f = null;
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch (Exception) { }
        if (f == null)
        {
            try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch (Exception) { }
        }
        if (f == null)
        {
            try { f = Font.CreateDynamicFontFromOSFont(new[] { "Helvetica", "Arial" }, 28); }
            catch (Exception) { }
        }
        return f;
    }

    private static RectTransform RectCheio(string nome, Transform pai)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        go.transform.SetParent(pai, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    private static RectTransform RectFixo(string nome, Transform pai,
                                          float x, float yTopo, float largura, float altura)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        go.transform.SetParent(pai, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.offsetMin = new Vector2(x, -yTopo - altura);
        rt.offsetMax = new Vector2(x + largura, -yTopo);
        return rt;
    }

    private static Image AdicionarImagem(RectTransform rt, Color cor)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = cor;
        img.raycastTarget = false;
        return img;
    }

    private static Text CriarTexto(string nome, Transform pai, Font fonte, int tamanho,
                                   Vector2 pos, Vector2 tamanhoRt, TextAnchor alinhamento,
                                   Color cor)
    {
        var rt = RectFixo(nome, pai, pos.x, pos.y, tamanhoRt.x, tamanhoRt.y);
        var txt = rt.gameObject.AddComponent<Text>();
        txt.font = fonte;
        txt.fontSize = tamanho;
        txt.alignment = alinhamento;
        txt.color = cor;
        txt.supportRichText = false;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    private void PosicionarNoCampoDeVisao()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            foreach (var c in FindObjectsByType<Camera>())
            {
                if (c.name == "Main Camera") { cam = c; break; }
                if (cam == null) cam = c;
            }
        }
        if (cam == null) return;

        var t = cam.transform;
        var raiz = GetComponent<RectTransform>();
        // Usa position/rotation em vez de TransformPoint: a câmera tem escala
        // não uniforme e isso deformaria/distanciaria o painel.
        raiz.position = t.position + t.forward * distancia + t.up * altura
                        + t.right * deslocamentoLateral;
        raiz.rotation = t.rotation;
        raiz.localScale = Vector3.one * escala;
    }

    private void LateUpdate()
    {
        PosicionarNoCampoDeVisao();
    }

    private void Update()
    {
        if (receiver == null) receiver = FindAnyObjectByType<EegUdpReceiver>();
        float alvo = receiver != null ? Mathf.Clamp01(receiver.Pow) : 0f;
        bool frente = receiver != null && receiver.Forward;
        bool fresco = receiver != null && receiver.Fresh;

        // O valor já vem da ponte; aqui só tira o "degrau" visual.
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.12f);
        mostrado += (alvo - mostrado) * k;

        // O painel só aparece quando há modulação (ou logo após). Assim ele
        // não fica ocupando campo de visão quando o usuário está parado.
        if (alvo >= 0.04f || frente) ultimaAtividade = Time.unscaledTime;
        bool mostrar = (Time.unscaledTime - ultimaAtividade) < tempoVisivel;
        if (canvas != null && canvas.enabled != mostrar) canvas.enabled = mostrar;

        if (barra != null)
        {
            barra.rectTransform.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Horizontal, Mathf.Max(0.01f, mostrado * 386f));
            Color cor = mostrado >= limiteOn ? VerdeForte
                        : mostrado >= limiteOff ? Amarelo
                        : Cinzento;
            if (!fresco) cor = Cinzento;
            barra.color = cor;
        }
        if (marca != null)
        {
            marca.color = mostrado >= limiteOn ? VerdeForte : Amarelo;
        }
        if (percentual != null)
        {
            percentual.text = $"{mostrado * 100f:0} %";
            percentual.color = frente ? VerdeForte
                               : mostrado >= limiteOn ? Verde
                               : mostrado >= limiteOff ? Amarelo : Cinzento;
        }
        if (titulo != null && status != null && dica != null)
        {
            string statusTxt;
            string dicaTxt;
            Color cor;

            if (!fresco)
            {
                statusTxt = "SEM SINAL";
                dicaTxt = "Conecte o headset e calibre a IMU";
                cor = Vermelho;
            }
            else if (frente)
            {
                statusTxt = "ANDANDO";
                dicaTxt = "Mantenha o push";
                cor = VerdeForte;
            }
            else if (alvo >= limiteOn)
            {
                statusTxt = "CONFIRMANDO...";
                dicaTxt = "Segure o comando";
                cor = Amarelo;
            }
            else if (alvo >= limiteOff)
            {
                statusTxt = "PUSH FRACO";
                dicaTxt = "Aumente o comando até a marca amarela";
                cor = Amarelo;
            }
            else
            {
                statusTxt = "PARADO";
                dicaTxt = "Pense em FRENTE (push) para andar";
                cor = Cinzento;
            }

            status.text = statusTxt;
            dica.text = dicaTxt;
            status.color = cor;
            dica.color = cor;
        }
    }
}
