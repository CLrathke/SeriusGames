using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;

/// <summary>
/// Cronômetro da volta completa na faixa guia contínua.
///
/// Fluxo: nao ha menu -- o jogo ja comeca ativo ao abrir a cena. Cruzar a faixa
/// branca para frente inicia a contagem; seguir a faixa contínua, contornar o
/// cone e voltar a cruzar a faixa encerra a tentativa. O tempo e a métrica de
/// controle (centralização entre as rodas) são salvos em PlayerPrefs + JSON em
/// persistentDataPath. O resultado só aparece depois de concluir.
///
/// Nao cria controles, maos, joysticks ou locomocao: apenas le a posicao da
/// cadeira que ja existe (rig do DirectLocomotion) e das duas rodas traseiras.
/// </summary>
public class CorridaCronometro : MonoBehaviour
{
    [Header("Referencias da cena")]
    [Tooltip("Rig movido pelo DirectLocomotion (XR Origin).")]
    public Transform cadeira;
    [Tooltip("Cone usado como chegada.")]
    public Transform cone;
    [Tooltip("Coordenada Z da faixa branca de partida.")]
    public float zFaixa;
    [Tooltip("Mantido por compatibilidade. A contagem agora comeca na 1a passagem pela faixa.")]
    public int passagensParaIniciar = 1;
    [Tooltip("Distancia XZ ate o cone que encerra a tentativa (metros).")]
    public float raioChegada = 0.75f;

    [Header("Som / UI")]
    public AudioSource somInicio;
    public GameObject resultado;
    public TextMeshProUGUI textoResultado;
    [Tooltip("Mantido por compatibilidade; o resultado fica visivel ate a proxima contagem.")]
    public float segundosVisiveis = 8f;

    [Header("Métrica de controle (opcional)")]
    [Tooltip("Avalia se a faixa permanece igualmente entre as duas rodas traseiras.")]
    public AvaliadorControleFaixa avaliadorControle;

    const string ChavePadrao = "VR_Cros_Corrida_Tempos";

    enum Estado { AguardandoFaixa, Correndo, Concluido }
    Estado estado = Estado.AguardandoFaixa;
    float inicioCorrida;
    float ultimoZ;
    float tempoAtual;
    float esconderResultadoEm;
    int passagensAtuais;

    [Serializable] class Registro
    {
        public string data;
        public float segundos;
        // Campos novos; registros antigos continuam legíveis (default 0).
        public float controle;
        public float desvioMedioCm;
        public float equilibrioRodasCm;
        public float desvioMaximoCm;
        public float folgaMinimaCm;
    }
    [Serializable] class ListaRegistros
    {
        public List<Registro> registros = new List<Registro>();
    }

    void Start()
    {
        if (cadeira == null)
        {
            var rig = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (rig != null) cadeira = rig.transform;
        }
        if (cone == null)
        {
            var p = GameObject.Find("Traffic_Cone");
            if (p != null) cone = p.transform;
        }
        if (avaliadorControle == null)
            avaliadorControle = FindAnyObjectByType<AvaliadorControleFaixa>();
        // Sem menu: o jogo entra em modo de espera pela faixa ao abrir a cena.
        if (resultado != null) resultado.SetActive(false);

        ultimoZ = ZCadeira();
        passagensAtuais = 0;
        estado = Estado.AguardandoFaixa;
    }

    void Update()
    {
        if (cadeira == null) return;

        float z = ZCadeira();
        // A faixa e o ponto de largada e de chegada: cruzar para frente inicia
        // a contagem; cruzar de volta (volta completa) encerra e salva.
        bool cruzouFrente = ultimoZ < zFaixa && z >= zFaixa;
        bool cruzouVolta = ultimoZ > zFaixa && z <= zFaixa;
        ultimoZ = z;

        if ((estado == Estado.AguardandoFaixa || estado == Estado.Concluido) && cruzouFrente)
            IniciarContagem();

        if (estado == Estado.Correndo && cruzouVolta)
            Concluir();
    }

    void IniciarContagem()
    {
        tempoAtual = 0f;
        inicioCorrida = Time.unscaledTime;
        passagensAtuais = 0;
        estado = Estado.Correndo;
        if (avaliadorControle == null)
            avaliadorControle = FindAnyObjectByType<AvaliadorControleFaixa>();
        avaliadorControle?.IniciarAmostragem();
        // Sinal Sonoro leve: so no inicio da contagem, nada durante a corrida.
        if (somInicio != null && somInicio.clip != null)
            somInicio.PlayOneShot(somInicio.clip, 0.30f);
        // Texto discreto durante a corrida: avisa que a contagem comecou,
        // sem mostrar o tempo (que so aparece ao concluir).
        if (resultado != null) resultado.SetActive(true);
        if (textoResultado != null) textoResultado.text = "Contando...";
    }

    void Concluir()
    {
        tempoAtual = Time.unscaledTime - inicioCorrida;
        estado = Estado.Concluido;
        passagensAtuais = 0;
        if (avaliadorControle != null)
            avaliadorControle.ConcluirAmostragem();
        SalvarTempo(tempoAtual, avaliadorControle);

        // O tempo so aparece agora, depois da tentativa terminar, e fica
        // visivel ate a proxima contagem comecar, para o usuario poder voltar
        // ao ponto de partida e ainda ver o resultado e o controle.
        if (textoResultado != null)
        {
            string texto = "Tempo: " + tempoAtual.ToString("F2", CultureInfo.InvariantCulture) + " s";
            if (avaliadorControle != null && avaliadorControle.TemDados)
                texto += "\n" + avaliadorControle.ResumoCurto();
            textoResultado.text = texto;
        }
        if (resultado != null)
            resultado.SetActive(true);
    }

    float ZCadeira() => cadeira != null ? cadeira.position.z : 0f;

    float DistanciaAoCone()
    {
        if (cone == null || cadeira == null) return float.MaxValue;
        var a = cadeira.position; var b = cone.position;
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>Quantidade de tempos ja registrados (usada na validacao).</summary>
    public static int ContarRegistros()
    {
        var lista = CarregarRegistros();
        return lista == null ? 0 : lista.registros.Count;
    }

    static ListaRegistros CarregarRegistros()
    {
        string json = null;
        try
        {
            if (PlayerPrefs.HasKey(ChavePadrao))
                json = PlayerPrefs.GetString(ChavePadrao);
            else
            {
                string arquivo = CaminhoArquivo();
                if (File.Exists(arquivo)) json = File.ReadAllText(arquivo);
            }
        }
        catch (Exception e) { Debug.LogWarning("[CORRIDA] leitura: " + e.Message); }
        if (string.IsNullOrEmpty(json)) return new ListaRegistros();
        try
        {
            var lista = JsonUtility.FromJson<ListaRegistros>(json);
            return lista ?? new ListaRegistros();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[CORRIDA] JSON invalido: " + e.Message);
            return new ListaRegistros();
        }
    }

    static string CaminhoArquivo() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "Metricas VR_Cros", "tempos_corrida.json");

    static void SalvarTempo(float segundos, AvaliadorControleFaixa avaliador)
    {
        var lista = CarregarRegistros();
        var registro = new Registro
        {
            data = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            segundos = segundos
        };
        if (avaliador != null && avaliador.TemDados)
        {
            registro.controle = avaliador.pontuacao;
            registro.desvioMedioCm = avaliador.desvioMedio * 100f;
            registro.equilibrioRodasCm = avaliador.equilibrioMedio * 100f;
            registro.desvioMaximoCm = avaliador.desvioMaximo * 100f;
            registro.folgaMinimaCm = avaliador.folgaMinimaBorda * 100f;
        }
        lista.registros.Add(registro);

        string json = JsonUtility.ToJson(lista, true);
        PlayerPrefs.SetString(ChavePadrao, json);
        PlayerPrefs.Save();
        try
        {
            string arquivo = CaminhoArquivo();
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            File.WriteAllText(arquivo, json);
            string extra = avaliador != null && avaliador.TemDados
                ? " | " + avaliador.ResumoDetalhado() : "";
            Debug.Log("[CORRIDA] tempo " + segundos.ToString("F2") + " s" + extra + " salvo em " + arquivo);
        }
        catch (Exception e) { Debug.LogWarning("[CORRIDA] gravacao do arquivo: " + e.Message); }
    }
}
