using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Semáforo da Fase 2. Ciclo determinístico: verde -> amarelo -> vermelho.
/// Expõe PodePassar para o UrbanTraffic parar os carros antes da faixa.
/// As lâmpadas usam MaterialPropertyBlock, então os materiais do projeto não são modificados.
/// </summary>
public class TrafficLight : MonoBehaviour
{
    public enum Estado { Verde, Amarelo, Vermelho }

    [Header("Tempos (segundos)")]
    [Min(1f)] public float duracaoVerde = 14f;
    [Min(0.5f)] public float duracaoAmarelo = 2.5f;
    [Min(1f)] public float duracaoVermelho = 14f;

    [Header("Lâmpadas")]
    public Renderer[] lampadasVermelhas;
    public Renderer[] lampadasAmarelas;
    public Renderer[] lampadasVerdes;
    public Color corVermelho = new Color(1f, 0.13f, 0.08f);
    public Color corAmarelo = new Color(1f, 0.72f, 0.08f);
    public Color corVerde = new Color(0.10f, 0.95f, 0.35f);

    [Header("Pedestres (opcional)")]
    [Tooltip("Fica verde somente quando o semaforo veicular esta vermelho.")]
    public Renderer[] lampadasPedestresVermelhas;
    public Renderer[] lampadasPedestresVerdes;
    public Color corPedestreVermelho = new Color(1f, 0.12f, 0.08f);
    public Color corPedestreVerde = new Color(0.16f, 0.92f, 0.72f);

    [Header("Estado")]
    [SerializeField] private Estado estadoInicial = Estado.Verde;

    public Estado EstadoAtual { get; private set; }
    public bool PodePassar => EstadoAtual == Estado.Verde;

    /// <summary>O pedestre só entra na faixa durante o vermelho veicular.</summary>
    public bool PedestrePodePassar => EstadoAtual == Estado.Vermelho;

    /// <summary>Tempo restante da fase atual — usado para não iniciar uma travessia no fim do vermelho.</summary>
    public float TempoRestante => Mathf.Max(0f, timer);

    // Ocupação da faixa: o PedestrianMover avisa quando entra/sai de um nó de travessia.
    // Assim o UrbanTraffic para o carro mesmo no verde se alguém ainda estiver na pista.
    private readonly HashSet<Object> pedestresNaFaixa = new HashSet<Object>();
    public int PedestresNaFaixa => pedestresNaFaixa.Count;
    public bool FaixaOcupada => pedestresNaFaixa.Count > 0;

    public void PedestreEntrou(Object pedestre)
    {
        if (pedestre != null) pedestresNaFaixa.Add(pedestre);
    }

    public void PedestreSaiu(Object pedestre)
    {
        if (pedestre != null) pedestresNaFaixa.Remove(pedestre);
    }

    public void LimparPedestres()
    {
        pedestresNaFaixa.Clear();
    }

    private float timer;
    private MaterialPropertyBlock bloco;
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        bloco = new MaterialPropertyBlock();
        EstadoAtual = estadoInicial;
        timer = Duracao(EstadoAtual);
        AplicarLampadas();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return; // menu pausado: semáforo congelado

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        EstadoAtual = EstadoAtual == Estado.Verde ? Estado.Amarelo
                    : EstadoAtual == Estado.Amarelo ? Estado.Vermelho
                    : Estado.Verde;
        timer = Duracao(EstadoAtual);
        AplicarLampadas();
    }

    private float Duracao(Estado e)
    {
        return e == Estado.Verde ? duracaoVerde : e == Estado.Amarelo ? duracaoAmarelo : duracaoVermelho;
    }

    private void AplicarLampadas()
    {
        Definir(lampadasVermelhas, corVermelho, EstadoAtual == Estado.Vermelho);
        Definir(lampadasAmarelas, corAmarelo, EstadoAtual == Estado.Amarelo);
        Definir(lampadasVerdes, corVerde, EstadoAtual == Estado.Verde);

        // Pedestre atravessa apenas durante o vermelho veicular (amarelo tambem fecha).
        bool pedestreLiberado = EstadoAtual == Estado.Vermelho;
        Definir(lampadasPedestresVermelhas, corPedestreVermelho, !pedestreLiberado);
        Definir(lampadasPedestresVerdes, corPedestreVerde, pedestreLiberado);
    }

    private void Definir(Renderer[] lampadas, Color cor, bool ligada)
    {
        if (lampadas == null) return;
        foreach (var r in lampadas) Definir(r, cor, ligada);
    }

    private void Definir(Renderer r, Color cor, bool ligada)
    {
        if (r == null) return;
        r.GetPropertyBlock(bloco);
        bloco.SetColor(BaseColor, ligada ? cor : cor * 0.12f);
        bloco.SetColor(EmissionColor, ligada ? cor * 2.4f : Color.black);
        r.SetPropertyBlock(bloco);
    }
}
