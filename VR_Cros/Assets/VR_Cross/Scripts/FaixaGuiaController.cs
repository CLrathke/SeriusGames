using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Faixa guia contínua no piso. O traçado é um "pirulito": sai da linha de
/// partida em z=1, sobe pelo centro, contorna o cone e volta para o mesmo
/// ponto. A malha é uma fita fina, sem colisor, centrada entre as rodas.
///
/// Todo o traçado é calculado em espaço local e convertido para mundo uma vez
/// em <see cref="ConstruirCaminho"/>. As consultas de métrica usam uma varredura
/// simples de segmentos, sem alocações por frame.
/// </summary>
[ExecuteAlways]
public class FaixaGuiaController : MonoBehaviour
{
    [Header("Traçado (coordenadas locais, Y=0)")]
    [Tooltip("Pontos de controle em ordem. O primeiro ponto é a linha de partida; o último é o retorno ao laço.")]
    public Vector3[] waypoints = System.Array.Empty<Vector3>();

    [Header("Fita")]
    [Tooltip("Largura visual da faixa em metros. Deve caber entre as duas rodas traseiras.")]
    [Range(0.05f, 0.30f)] public float larguraFaixa = 0.14f;
    [Tooltip("Altura da fita acima do piso, para evitar z-fighting.")]
    [Range(0.001f, 0.02f)] public float alturaFaixa = 0.006f;
    [Tooltip("Subdivisões Catmull-Rom por trecho. Mais amostras = curva mais suave.")]
    [Range(2, 40)] public int amostrasPorTrecho = 18;

    [Header("Leituras (somente leitura)")]
    [SerializeField] float comprimentoCaminho;
    [SerializeField] int totalPontos;

    readonly List<Vector3> caminhoLocal = new List<Vector3>(512);
    readonly List<Vector3> caminhoMundo = new List<Vector3>(512);
    readonly List<float> distanciaAcumulada = new List<float>(512);

    /// <summary>Comprimento do traçado em metros.</summary>
    public float ComprimentoCaminho => comprimentoCaminho;

    /// <summary>Número de amostras do traçado já calculado.</summary>
    public int ContagemPontos => caminhoMundo.Count;

    /// <summary>Largura da fita em metros.</summary>
    public float LarguraFaixa => larguraFaixa;

    /// <summary>Traçado pronto para consultas?</summary>
    public bool Pronto => caminhoMundo.Count >= 2;

    void Awake()
    {
        ConstruirCaminho();
    }

    void OnEnable()
    {
        if (!Pronto) ConstruirCaminho();
    }

    void OnValidate()
    {
        // No Editor, mantém o traçado de consulta sincronizado com os pontos.
        // A malha é reconstruída pelo setup/AssetDatabase, não a cada tecla.
        if (!Application.isPlaying) ConstruirCaminho();
    }

    /// <summary>Define os pontos e reconstrói o traçado (usado pelo setup do Editor).</summary>
    public void DefinirWaypoints(Vector3[] pontos, float largura, float altura, int amostras)
    {
        waypoints = pontos ?? System.Array.Empty<Vector3>();
        larguraFaixa = Mathf.Clamp(largura, 0.05f, 0.30f);
        alturaFaixa = Mathf.Clamp(altura, 0.001f, 0.02f);
        amostrasPorTrecho = Mathf.Clamp(amostras, 2, 40);
        ConstruirCaminho();
    }

    /// <summary>
    /// Reconstrói a polilinha suavizada e a versão em espaço de mundo. O último
    /// ponto de controle fecha o laço no ramal de retorno; o trecho de volta
    /// usa a mesma linha do trecho de ida e, por isso, não é duplicado na malha.
    /// </summary>
    public void ConstruirCaminho()
    {
        caminhoLocal.Clear();
        caminhoMundo.Clear();
        distanciaAcumulada.Clear();
        comprimentoCaminho = 0f;
        totalPontos = 0;

        if (waypoints == null || waypoints.Length < 2) return;

        // Catmull-Rom em espaço local. Duplica o primeiro/último ponto nas
        // extremidades para não inventar tangentes fora do traçado.
        for (int i = 0; i < waypoints.Length - 1; i++)
        {
            Vector3 p0 = waypoints[Mathf.Max(0, i - 1)];
            Vector3 p1 = waypoints[i];
            Vector3 p2 = waypoints[i + 1];
            Vector3 p3 = waypoints[Mathf.Min(waypoints.Length - 1, i + 2)];

            // Evita segmentos nulos e mantém a curva estável.
            if ((p2 - p1).sqrMagnitude < 1e-8f) continue;

            for (int k = 0; k < amostrasPorTrecho; k++)
            {
                float t = k / (float)amostrasPorTrecho;
                caminhoLocal.Add(CatmullRom(p0, p1, p2, p3, t));
            }
        }
        caminhoLocal.Add(waypoints[waypoints.Length - 1]);

        // Remove amostras praticamente idênticas (cantos/entradas repetidas).
        for (int i = 0; i < caminhoLocal.Count; i++)
        {
            if (caminhoMundo.Count > 0 &&
                (caminhoLocal[i] - caminhoLocal[i - 1]).sqrMagnitude < 1e-8f)
                continue;

            Vector3 mundo = transform.TransformPoint(caminhoLocal[i]);
            caminhoMundo.Add(mundo);

            if (caminhoMundo.Count > 1)
                comprimentoCaminho += Vector3.Distance(caminhoMundo[caminhoMundo.Count - 2], mundo);
            distanciaAcumulada.Add(comprimentoCaminho);
        }

        totalPontos = caminhoMundo.Count;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    /// <summary>
    /// Gera a malha da fita (uma única submesh, sem colisor). O resultado é
    /// local ao objeto; o setup do Editor salva essa malha como asset.
    /// </summary>
    public Mesh ConstruirMalha()
    {
        if (caminhoLocal.Count < 2) ConstruirCaminho();
        if (caminhoLocal.Count < 2) return null;

        int n = caminhoLocal.Count;
        var vertices = new List<Vector3>(n * 2);
        var normais = new List<Vector3>(n * 2);
        var uvs = new List<Vector2>(n * 2);
        var triangulos = new List<int>((n - 1) * 6);

        float meiaLargura = larguraFaixa * 0.5f;
        float comprimento = 0f;

        for (int i = 0; i < n; i++)
        {
            Vector3 anterior = caminhoLocal[Mathf.Max(0, i - 1)];
            Vector3 proximo = caminhoLocal[Mathf.Min(n - 1, i + 1)];
            Vector3 tangente = proximo - anterior;
            tangente.y = 0f;
            if (tangente.sqrMagnitude < 1e-8f) tangente = Vector3.forward;
            tangente.Normalize();

            // Para frente +Z, direita = +X. A fita fica centrada na linha.
            Vector3 direita = new Vector3(tangente.z, 0f, -tangente.x);
            Vector3 centro = caminhoLocal[i];
            centro.y = alturaFaixa;

            if (i > 0) comprimento += Vector3.Distance(caminhoLocal[i - 1], caminhoLocal[i]);

            vertices.Add(centro - direita * meiaLargura);
            vertices.Add(centro + direita * meiaLargura);
            normais.Add(Vector3.up);
            normais.Add(Vector3.up);
            float v = comprimento / Mathf.Max(0.01f, larguraFaixa * 4f);
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));

            if (i < n - 1)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                // Sentido anti-horário visto de cima (normal +Y).
                triangulos.Add(a); triangulos.Add(c); triangulos.Add(b);
                triangulos.Add(b); triangulos.Add(c); triangulos.Add(d);
            }
        }

        var mesh = new Mesh { name = "FaixaGuiaContinua_Mesh" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normais);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangulos, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Projeta um ponto de mundo no traçado. Devolve o ponto mais próximo e a
    /// tangente local do segmento. A escolha do segmento é feita pelo centro da
    /// cadeira, para que as duas rodas sejam comparadas contra o MESMO ramo do
    /// laço (importante no entroncamento do pirulito).
    /// </summary>
    public bool ProjetarCentro(Vector3 mundo, out Vector3 ponto, out Vector3 tangente)
    {
        ponto = Vector3.zero;
        tangente = Vector3.forward;
        if (caminhoMundo.Count < 2) ConstruirCaminho();
        if (caminhoMundo.Count < 2) return false;

        float melhor = float.MaxValue;
        int melhorSegmento = 0;
        float melhorT = 0f;

        Vector2 p = new Vector2(mundo.x, mundo.z);
        for (int i = 0; i < caminhoMundo.Count - 1; i++)
        {
            Vector2 a = new Vector2(caminhoMundo[i].x, caminhoMundo[i].z);
            Vector2 b = new Vector2(caminhoMundo[i + 1].x, caminhoMundo[i + 1].z);
            Vector2 ab = b - a;
            float den = ab.sqrMagnitude;
            float t = den < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / den);
            Vector2 q = a + ab * t;
            float d = (p - q).sqrMagnitude;
            if (d < melhor)
            {
                melhor = d;
                melhorSegmento = i;
                melhorT = t;
            }
        }

        Vector3 a3 = caminhoMundo[melhorSegmento];
        Vector3 b3 = caminhoMundo[melhorSegmento + 1];
        ponto = Vector3.Lerp(a3, b3, melhorT);
        ponto.y = 0f;

        Vector3 t3 = b3 - a3;
        t3.y = 0f;
        if (t3.sqrMagnitude < 1e-8f)
        {
            int prox = Mathf.Min(caminhoMundo.Count - 1, melhorSegmento + 2);
            t3 = caminhoMundo[prox] - a3;
            t3.y = 0f;
        }
        tangente = t3.sqrMagnitude < 1e-8f ? Vector3.forward : t3.normalized;
        return true;
    }

    /// <summary>
    /// Deslocamento lateral assinado de um ponto em relação à reta tangente
    /// que passa pelo ponto projetado. Positivo = lado direito da faixa.
    /// </summary>
    public static float DeslocamentoLateral(Vector3 mundo, Vector3 pontoLinha, Vector3 tangente)
    {
        Vector3 direita = new Vector3(tangente.z, 0f, -tangente.x);
        Vector3 d = mundo - pontoLinha;
        d.y = 0f;
        return Vector3.Dot(d, direita);
    }

    /// <summary>Menor distância horizontal de um ponto de mundo ao traçado.</summary>
    public float MenorDistanciaLinha(Vector3 mundo)
    {
        if (caminhoMundo.Count < 2) ConstruirCaminho();
        if (caminhoMundo.Count < 2) return float.MaxValue;

        Vector2 p = new Vector2(mundo.x, mundo.z);
        float melhor = float.MaxValue;
        for (int i = 0; i < caminhoMundo.Count - 1; i++)
        {
            Vector2 a = new Vector2(caminhoMundo[i].x, caminhoMundo[i].z);
            Vector2 b = new Vector2(caminhoMundo[i + 1].x, caminhoMundo[i + 1].z);
            Vector2 ab = b - a;
            float den = ab.sqrMagnitude;
            float t = den < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / den);
            float d = (p - (a + ab * t)).sqrMagnitude;
            if (d < melhor) melhor = d;
        }
        return Mathf.Sqrt(melhor);
    }

    /// <summary>Ponto do traçado em espaço de mundo (para validações no Editor).</summary>
    public Vector3 PontoMundo(int indice)
    {
        if (caminhoMundo.Count == 0) ConstruirCaminho();
        indice = Mathf.Clamp(indice, 0, caminhoMundo.Count - 1);
        return caminhoMundo[indice];
    }
}
