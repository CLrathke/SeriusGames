using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEngine;

/// <summary>
/// Cronômetro da corrida até o cone.
///
/// Fluxo: nao ha menu -- o jogo ja comeca ativo ao abrir a cena. A 1a passagem
/// da cadeira pela faixa branca (de tras para frente) e silenciosa e apenas
/// prepara a tentativa. A 2a passagem para frente comeca o cronometro (som
/// leve unico). Ao chegar ao cone o tempo para e e salvo em PlayerPrefs + JSON
/// em persistentDataPath. O tempo so aparece na tela DEPOIS de concluido, para
/// nao atrapalhar a imersao.
///
/// Nao cria controles, maos, joysticks ou locomocao: apenas le a posicao da
/// cadeira que ja existe (rig do DirectLocomotion).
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
        SalvarTempo(tempoAtual);

        // O tempo so aparece agora, depois da tentativa terminar, e fica
        // visivel ate a proxima contagem (2a passagem) para o usuario poder
        // voltar ao ponto de partida e ainda ver o resultado.
        if (textoResultado != null)
            textoResultado.text = "Tempo: " + tempoAtual.ToString("F2", CultureInfo.InvariantCulture) + " s";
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
        Path.Combine(Application.persistentDataPath, "VR_Cros", "tempos_corrida.json");

    static void SalvarTempo(float segundos)
    {
        var lista = CarregarRegistros();
        lista.registros.Add(new Registro
        {
            data = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            segundos = segundos
        });
        string json = JsonUtility.ToJson(lista, true);
        PlayerPrefs.SetString(ChavePadrao, json);
        PlayerPrefs.Save();
        try
        {
            string arquivo = CaminhoArquivo();
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            File.WriteAllText(arquivo, json);
            Debug.Log("[CORRIDA] tempo " + segundos.ToString("F2") + " s salvo em " + arquivo);
        }
        catch (Exception e) { Debug.LogWarning("[CORRIDA] gravacao do arquivo: " + e.Message); }
    }
}
