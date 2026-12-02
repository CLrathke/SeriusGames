using System.Globalization;
using UnityEngine;
using VRCross;

/// <summary>
/// Mede o controle do paciente em relação à faixa guia contínua.
///
/// Métrica principal: a faixa ideal passa exatamente no ponto médio entre as
/// duas rodas traseiras. A cada amostra calculamos:
///  - desvio do centro: distância lateral do ponto médio das rodas à linha;
///  - equilíbrio entre rodas: diferença entre a distância da roda esquerda e
///    da roda direita à linha (ideal = 0, faixa igualmente entre as duas).
///
/// A pontuação de 0 a 100 combina esses erros com a folga mínima de borda.
/// Nada aqui move a cadeira: é somente leitura.
/// </summary>
[DefaultExecutionOrder(100)]
public class AvaliadorControleFaixa : MonoBehaviour
{
    [Header("Referências")]
    public FaixaGuiaController faixa;
    public Transform cadeira;
    [Tooltip("Roda grande esquerda (referência principal).")]
    public Transform rodaEsquerda;
    [Tooltip("Roda grande direita (referência principal).")]
    public Transform rodaDireita;

    [Header("Tolerâncias da pontuação")]
    [Tooltip("Desvio médio (m) que leva o componente de desvio a zero.")]
    [Range(0.05f, 0.50f)] public float toleranciaDesvio = 0.20f;
    [Tooltip("Diferença média entre as rodas (m) que leva o componente de equilíbrio a zero.")]
    [Range(0.05f, 0.50f)] public float toleranciaEquilibrio = 0.12f;

    [Header("Leituras ao vivo")]
    [Range(0f, 100f)] public float pontuacao;
    public float desvioMedio;
    public float equilibrioMedio;
    public float desvioMaximo;
    public float folgaMinimaBorda;
    public float tempoAmostrado;

    bool amostrando;
    double somaPeso;
    double somaDesvio;
    double somaEquilibrio;
    float maiorDesvio = 0f;
    float menorFolga = float.MaxValue;

    /// <summary>Há amostras válidas na tentativa atual?</summary>
    public bool TemDados => somaPeso > 0.0001;

    /// <summary>Está coletando amostras neste momento?</summary>
    public bool Amostrando => amostrando;

    void Start()
    {
        AutoLigar();
    }

    /// <summary>Liga automaticamente as referências que já existem na cena.</summary>
    public void AutoLigar()
    {
        if (faixa == null) faixa = FindAnyObjectByType<FaixaGuiaController>();
        if (cadeira == null)
        {
            var origem = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origem != null) cadeira = origem.transform;
        }

        if (rodaEsquerda == null || rodaDireita == null)
        {
            var cadeiraController = FindAnyObjectByType<CadeiraC400Controller>();
            if (cadeiraController != null)
            {
                if (cadeira == null) cadeira = cadeiraController.rig;
                if (rodaEsquerda == null)
                    rodaEsquerda = cadeiraController.rodaTraseiraEsq != null
                        ? cadeiraController.rodaTraseiraEsq
                        : cadeiraController.rodaDianteiraEsq;
                if (rodaDireita == null)
                    rodaDireita = cadeiraController.rodaTraseiraDir != null
                        ? cadeiraController.rodaTraseiraDir
                        : cadeiraController.rodaDianteiraDir;
            }
        }
    }

    /// <summary>Zera a tentativa e começa a coletar.</summary>
    public void IniciarAmostragem()
    {
        AutoLigar();
        somaPeso = 0;
        somaDesvio = 0;
        somaEquilibrio = 0;
        maiorDesvio = 0f;
        menorFolga = float.MaxValue;
        tempoAmostrado = 0f;
        pontuacao = 0f;
        desvioMedio = 0f;
        equilibrioMedio = 0f;
        desvioMaximo = 0f;
        folgaMinimaBorda = 0f;
        amostrando = true;
    }

    /// <summary>Fecha a coleta e calcula os valores finais.</summary>
    public void ConcluirAmostragem()
    {
        amostrando = false;
        Recalcular();
    }

    /// <summary>
    /// Registra uma amostra de deslocamentos laterais assinados das rodas.
    /// Público para permitir validação numérica em batchmode. Positivo = lado
    /// direito da faixa; a faixa centrada produz -track/2 e +track/2.
    /// </summary>
    public void RegistrarAmostra(float deslocamentoEsq, float deslocamentoDir, float deltaTempo)
    {
        if (deltaTempo <= 0f) return;

        float desvio = Mathf.Abs((deslocamentoEsq + deslocamentoDir) * 0.5f);
        float distEsq = Mathf.Abs(deslocamentoEsq);
        float distDir = Mathf.Abs(deslocamentoDir);
        float equilibrio = Mathf.Abs(distEsq - distDir);
        float folga = Mathf.Min(distEsq, distDir) - LarguraDaFaixa() * 0.5f;

        somaPeso += deltaTempo;
        somaDesvio += desvio * deltaTempo;
        somaEquilibrio += equilibrio * deltaTempo;
        maiorDesvio = Mathf.Max(maiorDesvio, desvio);
        menorFolga = Mathf.Min(menorFolga, folga);

        // Leituras ao vivo (também úteis no Editor).
        desvioMedio = (float)(somaDesvio / somaPeso);
        equilibrioMedio = (float)(somaEquilibrio / somaPeso);
        desvioMaximo = maiorDesvio;
        folgaMinimaBorda = menorFolga;
        tempoAmostrado = (float)somaPeso;
        pontuacao = CalcularPontuacao(desvioMedio, equilibrioMedio, folgaMinimaBorda);
    }

    /// <summary>
    /// Amostra o estado atual. O ponto médio das duas rodas escolhe o ramo do
    /// traçado; as duas rodas são então medidas contra a mesma tangente.
    /// </summary>
    public void AmostrarAgora(float deltaTempo)
    {
        if (faixa == null || rodaEsquerda == null || rodaDireita == null) return;

        Vector3 pontoEsq = rodaEsquerda.position;
        Vector3 pontoDir = rodaDireita.position;
        Vector3 centro = (pontoEsq + pontoDir) * 0.5f;

        if (!faixa.ProjetarCentro(centro, out Vector3 pontoLinha, out Vector3 tangente)) return;

        float esq = FaixaGuiaController.DeslocamentoLateral(pontoEsq, pontoLinha, tangente);
        float dir = FaixaGuiaController.DeslocamentoLateral(pontoDir, pontoLinha, tangente);
        RegistrarAmostra(esq, dir, deltaTempo);
    }

    void LateUpdate()
    {
        if (!amostrando) return;
        AmostrarAgora (Mathf.Max(0.0001f, Time.deltaTime));
    }

    void Recalcular()
    {
        if (!TemDados)
        {
            pontuacao = 0f;
            desvioMedio = 0f;
            equilibrioMedio = 0f;
            desvioMaximo = 0f;
            folgaMinimaBorda = 0f;
            tempoAmostrado = 0f;
            return;
        }

        desvioMedio = (float)(somaDesvio / somaPeso);
        equilibrioMedio = (float)(somaEquilibrio / somaPeso);
        // A folga é uma margem de segurança: vale a pior (menor) folga da
        // tentativa, igual ao valor mostrado ao vivo durante a corrida.
        folgaMinimaBorda = menorFolga;
        desvioMaximo = maiorDesvio;
        tempoAmostrado = (float)somaPeso;
        pontuacao = CalcularPontuacao(desvioMedio, equilibrioMedio, folgaMinimaBorda);
    }

    float LarguraDaFaixa()
    {
        return faixa != null ? faixa.LarguraFaixa : 0.14f;
    }

    float CalcularPontuacao(float desvio, float equilibrio, float folgaMin)
    {
        float erroDesvio = Mathf.Clamp01(desvio / Mathf.Max(0.01f, toleranciaDesvio));
        float erroEquilibrio = Mathf.Clamp01(equilibrio / Mathf.Max(0.01f, toleranciaEquilibrio));
        float meiaLargura = LarguraDaFaixa() * 0.5f;
        float erroBorda = meiaLargura > 0.0001f
            ? Mathf.Clamp01(-folgaMin / meiaLargura)
            : 0f;

        float erro = 0.60f * erroDesvio + 0.30f * erroEquilibrio + 0.10f * erroBorda;
        return 100f * Mathf.Clamp01(1f - erro);
    }

    /// <summary>Resumo curto para o painel de resultado (2 linhas).</summary>
    public string ResumoCurto()
    {
        if (!TemDados) return "Controle: --";
        return string.Format(CultureInfo.InvariantCulture,
            "Controle: {0:F0}%   |   Desvio: {1:F1} cm   |   Equilíbrio: {2:F1} cm",
            pontuacao, desvioMedio * 100f, equilibrioMedio * 100f);
    }

    /// <summary>Resumo para logs/JSON.</summary>
    public string ResumoDetalhado()
    {
        if (!TemDados) return "sem amostras";
        return string.Format(CultureInfo.InvariantCulture,
            "controle={0:F1}% desvioMedio={1:F2}cm equilibrio={2:F2}cm desvioMax={3:F2}cm folgaMin={4:F2}cm tempo={5:F2}s",
            pontuacao, desvioMedio * 100f, equilibrioMedio * 100f,
            desvioMaximo * 100f, folgaMinimaBorda * 100f, tempoAmostrado);
    }
}
