using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Geometria do circuito fechado que substitui a pista reta infinita.
///
/// Traçado: reta de ida (placas de -22,5 m a +18 m) → curva larga depois da
/// última placa → reta de volta paralela → curva de fechamento no início.
///
/// O circuito já está gravado no SampleScene.unity. Este componente só entra
/// em ação se a cena for regenerada pelo menu do ambiente (ele encontra a
/// InfiniteTrack e aplica o mesmo traçado em Play Mode).
/// </summary>
public class LoopTrack : MonoBehaviour
{
    [Header("Traçado (metros)")]
    [Tooltip("Início da reta. Primeira placa em x = -22,5.")]
    public float inicioReta = -26f;
    [Tooltip("Fim da reta. Última placa em x = +18.")]
    public float fimReta = 22f;
    [Tooltip("Raio das curvas. Quanto maior, mais suave a virada.")]
    public float raioCurva = 14f;
    [Tooltip("7 faixas de 1,22 m.")]
    public float larguraPista = 8.54f;
    [Tooltip("Distância entre as marcas brancas da textura (igual à pista original).")]
    public float repeticaoTextura = 10f;

    [Header("Suavidade da malha")]
    [Range(8, 64)] public int segmentosPorCurva = 28;
    [Range(2, 40)] public int segmentosPorReta = 12;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Instalar()
    {
        GameObject antiga = GameObject.Find("InfiniteTrack");
        if (antiga == null) return; // cena já tem o circuito gravado

        var go = new GameObject("LoopTrack");
        go.AddComponent<LoopTrack>().Construir(antiga);
    }

    /// <summary>Monta o circuito em runtime a partir da pista infinita existente.</summary>
    public void Construir(GameObject antiga)
    {
        var rendererAntigo = antiga.GetComponent<MeshRenderer>();
        if (rendererAntigo == null)
        {
            Debug.LogWarning("LoopTrack: pista antiga sem MeshRenderer.");
            return;
        }

        Material mat = null;
        if (rendererAntigo.sharedMaterial != null)
        {
            mat = new Material(rendererAntigo.sharedMaterial);
            mat.name = rendererAntigo.sharedMaterial.name + " (Loop)";
            AjustarEscalaTextura(mat);
        }

        Mesh mesh = CriarMalha(inicioReta, fimReta, raioCurva, larguraPista, repeticaoTextura,
                               segmentosPorCurva, segmentosPorReta, out float comprimento, out _);

        gameObject.layer = antiga.layer; // layer 6 (Track) — raycast das moedas
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;

        antiga.SetActive(false);
        Debug.Log($"LoopTrack pronto: {comprimento:F0} m por volta, curva de {raioCurva:F0} m.");
    }

    /// <summary>A textura antiga vem com scale 400 (para 4000 m). O UV da malha
    /// nova já é em metros, então o scale precisa voltar a 1.</summary>
    public static void AjustarEscalaTextura(Material mat)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", Vector2.one);
        if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", Vector2.one);
        if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", Vector2.one);
    }

    /// <summary>Constrói a malha do circuito. Usado em runtime e pelo bake de cena.</summary>
    public static Mesh CriarMalha(float inicio, float fim, float raio, float largura,
                                  float repeticao, int segCurva, int segReta,
                                  out float comprimento, out int tiles)
    {
        var centro = new List<Vector3>();
        GerarTraçado(centro, inicio, fim, raio, segCurva, segReta);

        // Número inteiro de repetições: a textura fecha sem emenda na volta.
        comprimento = Comprimento(centro);
        tiles = Mathf.Max(1, Mathf.RoundToInt(comprimento / Mathf.Max(1f, repeticao)));
        return GerarMalha(centro, comprimento / tiles, largura);
    }

    private static void GerarTraçado(List<Vector3> p, float inicio, float fim,
                                     float raio, int segCurva, int segReta)
    {
        // Reta de ida: z = 0, indo para +X.
        for (int i = 0; i <= segReta; i++)
            p.Add(new Vector3(Mathf.Lerp(inicio, fim, i / (float)segReta), 0f, 0f));

        // Curva 1: centro em (fim, -R), de 90° a -90°. Termina em (fim, -2R)
        // apontando para -X, passando a 4 m da última placa (x = +18).
        Vector3 c1 = new Vector3(fim, 0f, -raio);
        for (int i = 1; i <= segCurva; i++)
        {
            float a = Mathf.Lerp(90f, -90f, i / (float)segCurva) * Mathf.Deg2Rad;
            p.Add(c1 + new Vector3(Mathf.Cos(a) * raio, 0f, Mathf.Sin(a) * raio));
        }

        // Reta de volta: paralela, deslocada 2R para -Z (não cruza as placas).
        for (int i = 1; i <= segReta; i++)
            p.Add(new Vector3(Mathf.Lerp(fim, inicio, i / (float)segReta), 0f, -2f * raio));

        // Curva 2: centro em (inicio, -R), de -90° a -270°. Termina exatamente
        // no primeiro ponto, fechando o circuito perto do ponto de partida.
        Vector3 c2 = new Vector3(inicio, 0f, -raio);
        for (int i = 1; i <= segCurva; i++)
        {
            float a = Mathf.Lerp(-90f, -270f, i / (float)segCurva) * Mathf.Deg2Rad;
            p.Add(c2 + new Vector3(Mathf.Cos(a) * raio, 0f, Mathf.Sin(a) * raio));
        }
    }

    private static float Comprimento(List<Vector3> p)
    {
        float total = 0f;
        for (int i = 1; i < p.Count; i++) total += Vector3.Distance(p[i - 1], p[i]);
        return total;
    }

    private static Mesh GerarMalha(List<Vector3> centro, float passo, float largura)
    {
        int n = centro.Count - 1; // último ponto repete o primeiro
        var dist = new float[centro.Count];
        for (int i = 1; i < centro.Count; i++) dist[i] = dist[i - 1] + Vector3.Distance(centro[i - 1], centro[i]);

        var verts = new Vector3[centro.Count * 2];
        var uvs = new Vector2[centro.Count * 2];
        var tris = new List<int>(n * 6);
        float meia = Mathf.Max(0.1f, largura) * 0.5f;

        for (int i = 0; i <= n; i++)
        {
            Vector3 anterior = centro[(i - 1 + n) % n];
            Vector3 proximo = centro[(i + 1) % n];
            Vector3 t = proximo - anterior;
            if (t.sqrMagnitude < 0.000001f) t = Vector3.right;
            t.Normalize();

            // Com t = +X, a lateral fica +Z (mesmo sentido do UV da pista antiga).
            Vector3 lateral = new Vector3(-t.z, 0f, t.x).normalized;
            Vector3 p = centro[i];

            verts[i * 2]     = p - lateral * meia;
            verts[i * 2 + 1] = p + lateral * meia;
            uvs[i * 2]     = new Vector2(dist[i] / passo, 0f);
            uvs[i * 2 + 1] = new Vector2(dist[i] / passo, 1f);

            if (i == n) continue;
            int j = i + 1;
            tris.Add(i * 2);     tris.Add(i * 2 + 1); tris.Add(j * 2);
            tris.Add(i * 2 + 1); tris.Add(j * 2 + 1); tris.Add(j * 2);
        }

        var mesh = new Mesh { name = "LoopTrackMesh" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();

        // Garante face para cima, independente da convenção de winding do Unity.
        if (mesh.normals.Length > 0 && mesh.normals[0].y < 0f)
        {
            for (int i = 0; i < tris.Count; i += 3)
            {
                int tmp = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = tmp;
            }
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
        }

        mesh.RecalculateBounds();
        return mesh;
    }
}
