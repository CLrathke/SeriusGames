#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rodada da parede lateral:
///  1) recoloca a folha branca COLADA na face da porta direita (Porta_02),
///     agora como filha da folha, para nao ficar solta no vao;
///  2) cria um interfone cinza simples na entrada da primeira porta da
///     parede esquerda (Porta_01), entre a janela de z=2,30 e o marco da porta.
/// Nao cria controles, UI, colisores, maos ou qualquer locomocao nova.
/// </summary>
public static class FolhaBrancaInterfoneSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabCorredor = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string MatBranca = "Assets/VR_Cross/Materials/Placa_Branca.mat";
    const string MatCinza = "Assets/VR_Cross/Materials/Realistas/Interfone_Cinza.mat";
    const string MatFrente = "Assets/VR_Cross/Materials/Realistas/Interfone_Frente.mat";

    [MenuItem("VR_Cross/Folha branca + interfone cinza")]
    public static void Run()
    {
        // ---------- prefab ----------
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabCorredor);
        Aplicar(conteudo.transform);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabCorredor);
        PrefabUtility.UnloadPrefabContents(conteudo);

        // ---------- cena (instancia com overrides) ----------
        var cena = EditorSceneManager.OpenScene(Cena);
        bool aplicado = false;
        foreach (var root in cena.GetRootGameObjects())
        {
            if (Ach(root.transform, "Porta_02") == null) continue;
            Aplicar(root.transform);
            aplicado = true;
            break;
        }
        if (!aplicado) Debug.LogError("[FOL/INT] Porta_02/Porta_01 nao encontrados na cena");

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[FOL/INT] folha branca presa na porta direita e interfone cinza na entrada da Porta_01");
    }

    /// <summary>Aplicavel tanto ao conteudo do prefab quanto a cena.</summary>
    public static void Aplicar(Transform raiz)
    {
        var portaDireita = Ach(raiz, "Porta_02");
        var portaEsquerda = Ach(raiz, "Porta_01");
        if (portaDireita == null || portaEsquerda == null)
        {
            Debug.LogError("[FOL/INT] Porta_02 ou Porta_01 faltando em " + raiz.name);
            return;
        }

        AplicarFolha(raiz);
        CriarInterfone(raiz, portaEsquerda);
    }

    /// <summary>
    /// Usado tambem por PlacasTextoSetup para que uma reexecucao daquele menu
    /// nao recrie a folha antiga, solta no vao.
    /// </summary>
    public static void AplicarFolha(Transform raiz)
    {
        var porta = Ach(raiz, "Porta_02");
        if (porta == null)
        {
            Debug.LogError("[FOL/INT] Porta_02 faltando em " + raiz.name);
            return;
        }
        ColarFolhaBranca(raiz, porta);
    }

    /// <summary>
    /// Rectangulo 0,45 x 0,32 m, 8 mm de espessura, na face da folha que olha
    /// para o corredor. Apos criar no mundo ele e colado como filho de Porta_02,
    /// entao acompanha qualquer giro/abertura da porta e nao fica no vao.
    /// </summary>
    static void ColarFolhaBranca(Transform raiz, Transform porta)
    {
        var antiga = Ach(raiz, "Folha_Branca_Porta_02");
        if (antiga != null) Object.DestroyImmediate(antiga.gameObject);

        var branca = AssetDatabase.LoadAssetAtPath<Material>(MatBranca);
        if (branca == null)
        {
            Debug.LogError("[FOL/INT] material " + MatBranca + " faltando");
            return;
        }

        var folha = GameObject.CreatePrimitive(PrimitiveType.Cube);
        folha.name = "Folha_Branca_Porta_02";
        var colisor = folha.GetComponent<Collider>();
        if (colisor != null) Object.DestroyImmediate(colisor);

        // Mesma posicao usada antes, quando a placa estava colada na porta:
        // x=2,944 (6 mm alem da face), y=1,55 (21 cm acima do centro da folha).
        folha.transform.position = new Vector3(porta.position.x - 0.046f,
                                               porta.position.y + 0.21f,
                                               porta.position.z);
        folha.transform.rotation = porta.rotation;
        folha.transform.localScale = new Vector3(0.008f, 0.45f, 0.32f);

        // worldPositionStays=true: preserva o tamanho em metros mesmo com a
        // escala nao uniforme da porta (y=2,6796, z=0,756).
        folha.transform.SetParent(porta, true);

        var r = folha.GetComponent<MeshRenderer>();
        r.sharedMaterial = branca;
        EditorUtility.SetDirty(folha);
        EditorUtility.SetDirty(porta.gameObject);
    }

    /// <summary>
    /// Interfone de parede: caixa cinza com frente mais escura, alto-falante e
    /// botao. Sem colisor e sem MonoBehaviours -- e apenas cenografia 3D.
    /// </summary>
    static void CriarInterfone(Transform raiz, Transform porta)
    {
        var antigo = Ach(raiz, "Interfone_Porta_01");
        if (antigo != null) Object.DestroyImmediate(antigo.gameObject);

        var cinza = MaterialSimples(MatCinza, "Interfone_Cinza",
            new Color(0.38f, 0.40f, 0.42f, 1f), 0.15f, 0.35f);
        var frente = MaterialSimples(MatFrente, "Interfone_Frente",
            new Color(0.15f, 0.16f, 0.17f, 1f), 0.10f, 0.28f);
        var branca = AssetDatabase.LoadAssetAtPath<Material>(MatBranca);
        if (cinza == null || frente == null || branca == null)
        {
            Debug.LogError("[FOL/INT] materiais do interfone faltando");
            return;
        }

        var go = new GameObject("Interfone_Porta_01");
        go.transform.SetParent(raiz, false);
        // A face interna da parede esquerda esta em x=-3,00. O corpo encosta
        // nela e avanca 5,5 cm para o corredor; fica entre a janela (termina
        // em z=3,45) e o marco da porta (comeca em z=3,71).
        go.transform.localPosition = new Vector3(-2.9725f, 1.25f, 3.56f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        Parte(go.transform, "Corpo", new Vector3(0f, 0f, 0f),
              new Vector3(0.055f, 0.18f, 0.12f), cinza);
        Parte(go.transform, "Frente", new Vector3(0.030f, 0.015f, 0f),
              new Vector3(0.006f, 0.13f, 0.10f), frente);
        Parte(go.transform, "Alto_Falante", new Vector3(0.034f, 0.048f, 0f),
              new Vector3(0.004f, 0.042f, 0.062f), frente);
        Parte(go.transform, "Botao", new Vector3(0.034f, -0.045f, 0.030f),
              new Vector3(0.005f, 0.018f, 0.018f), branca);

        EditorUtility.SetDirty(go);
        Debug.Log("[FOL/INT] interfone em " + go.transform.position.ToString("F3") +
                  " (Porta_01 em " + porta.position.ToString("F3") + ")");
    }

    static void Parte(Transform pai, string nome, Vector3 pos, Vector3 escala, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = escala;
        var colisor = go.GetComponent<Collider>();
        if (colisor != null) Object.DestroyImmediate(colisor);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        EditorUtility.SetDirty(go);
    }

    static Material MaterialSimples(string caminho, string nome, Color cor, float metallic, float smoothness)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("[FOL/INT] shader URP Lit faltando"); return null; }
            mat = new Material(shader) { name = nome };
            AssetDatabase.CreateAsset(mat, caminho);
        }
        foreach (var prop in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_OcclusionMap", "_MetallicGlossMap" })
            if (mat.HasProperty(prop)) mat.SetTexture(prop, null);
        mat.SetColor("_BaseColor", cor);
        mat.SetColor("_Color", cor);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Transform Ach(Transform raiz, string nome) => raiz.GetComponentsInChildren<Transform>(true)
        .FirstOrDefault(t => t.name == nome);
}
#endif
