#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Troca as maçanetas atuais por maçanetas tradicionais de bolinha metalica
/// (base + haste + esfera). Nao mexe na geometria, posicao ou cor das portas.
/// Funciona tanto nas folhas de vidro do fundo quanto nas portas laterais.
/// </summary>
public static class MacanetaBolinhaSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Metal = "Assets/VR_Cross/Materials/Realistas/Macaneta_Bolinha_Metal.mat";
    const string Latiao = "Assets/VR_Cross/Materials/Realistas/Macaneta_Latao_Real.mat";

    static readonly Color Prata = new Color(0.72f, 0.75f, 0.79f, 1f);

    [MenuItem("VR_Cross/Maçanetas bolinha de metal")]
    public static void Run()
    {
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[BOLINHA] maçanetas de bolinha aplicadas: " + n + " porta(s)");
    }

    /// <summary>Volta as maçanetas de latão do fundo e remove as bolinhas das laterais.</summary>
    [MenuItem("VR_Cross/Restaurar maçanetas de latão")]
    public static void Restaurar()
    {
        var latiao = AssetDatabase.LoadAssetAtPath<Material>(Latiao);
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Restaurar(conteudo.transform, latiao);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Restaurar(root.transform, latiao);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[BOLINHA] maçanetas originais restauradas: " + n + " objeto(s)");
    }

    /// <summary>Aplicavel dentro de AjustesFinaisSetup sem abrir/salvar cenas.</summary>
    public static int Aplicar(Transform raiz)
    {
        var mat = GarantirMaterial();
        if (mat == null) return 0;
        int n = 0;

        // 1) Folhas de vidro do fundo: substitui o cubo de latão pela bolinha.
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith("PortaFundo3_Macaneta_", System.StringComparison.Ordinal))
                     .ToArray())
        {
            if (t == null) continue;
            Vector3 pos = t.localPosition;
            Transform pai = t.parent;
            Object.DestroyImmediate(t.gameObject);
            Criar(pai, "Macaneta_Bolinha", pos, -Vector3.forward, mat);
            n++;
        }

        // 2) Portas laterais: uma bolinha em cada folha, virada para o corredor.
        // Invertido: agora na outra borda de cada folha, virado ao corredor.
        n += Lateral(raiz, "Porta_01", -0.18f, +1f, mat);
        n += Lateral(raiz, "Porta_01_Folha_Direita", +0.18f, +1f, mat);
        n += Lateral(raiz, "Porta_02", +0.30f, -1f, mat);
        return n;
    }

    static int Lateral(Transform raiz, string nome, float zLocal, float ladoX, Material mat)
    {
        var porta = raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nome);
        if (porta == null) return 0;
        foreach (var antigo in porta.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith("Macaneta_Bolinha_", System.StringComparison.Ordinal))
                     .ToArray())
            Object.DestroyImmediate(antigo.gameObject);

        // Posicao em unidades do mundo relativa ao centro da folha.
        Vector3 pos = new Vector3(ladoX * 0.04f, -0.30f, zLocal);
        Criar(porta, "Macaneta_Bolinha_" + nome, pos, new Vector3(ladoX, 0f, 0f), mat);
        return 1;
    }

    static void Criar(Transform pai, string nome, Vector3 pos, Vector3 direcao, Material mat)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        // As portas laterais tem escala nao uniforme (0,08 x 2,68 x 0,50/1,08):
        // compensa para a bolinha ficar redonda e a haste no tamanho certo.
        var s = pai.lossyScale;
        go.transform.localPosition = new Vector3(
            Mathf.Approximately(s.x, 0f) ? 0f : pos.x / s.x,
            Mathf.Approximately(s.y, 0f) ? 0f : pos.y / s.y,
            Mathf.Approximately(s.z, 0f) ? 0f : pos.z / s.z);
        go.transform.localScale = new Vector3(
            Mathf.Approximately(s.x, 0f) ? 1f : 1f / s.x,
            Mathf.Approximately(s.y, 0f) ? 1f : 1f / s.y,
            Mathf.Approximately(s.z, 0f) ? 1f : 1f / s.z);
        go.transform.localRotation = Quaternion.identity;
        EditorUtility.SetDirty(go);

        Quaternion alinhar = Quaternion.FromToRotation(Vector3.up, direcao.normalized);

        Peca(go.transform, "Rosca", PrimitiveType.Cylinder, Vector3.zero,
             new Vector3(0.038f, 0.006f, 0.038f), alinhar, mat);
        Peca(go.transform, "Haste", PrimitiveType.Cylinder, direcao * 0.03f,
             new Vector3(0.013f, 0.032f, 0.013f), alinhar, mat);
        Peca(go.transform, "Bola", PrimitiveType.Sphere, direcao * 0.078f,
             new Vector3(0.092f, 0.092f, 0.092f), Quaternion.identity, mat);
    }

    static void Peca(Transform pai, string nome, PrimitiveType tipo, Vector3 pos,
                     Vector3 escala, Quaternion rot, Material mat)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        EditorUtility.SetDirty(go);
    }

    static Material GarantirMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Metal);
        if (mat != null) return mat;
        var modelo = AssetDatabase.LoadAssetAtPath<Material>(Latiao);
        if (modelo == null) { Debug.LogError("[BOLINHA] material base faltando: " + Latiao); return null; }
        mat = new Material(modelo);
        mat.name = "Macaneta_Bolinha_Metal";
        mat.SetTexture("_BaseMap", null);
        mat.SetTexture("_MainTex", null);
        mat.SetTexture("_BumpMap", null);
        mat.SetTexture("_OcclusionMap", null);
        mat.SetTexture("_MetallicGlossMap", null);
        mat.SetColor("_BaseColor", Prata);
        mat.SetColor("_Color", Prata);
        mat.SetFloat("_Metallic", 1f);
        mat.SetFloat("_Smoothness", 0.92f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.CreateAsset(mat, Metal);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static int Restaurar(Transform raiz, Material latiao)
    {
        int n = 0;
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith("Macaneta_Bolinha", System.StringComparison.Ordinal))
                     .ToArray())
        {
            if (t == null) continue;
            bool fundo = t.parent != null && t.parent.name.StartsWith("PortaFundo3_Pivo_", System.StringComparison.Ordinal);
            if (fundo && latiao != null)
            {
                var cubo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubo.name = "PortaFundo3_Macaneta_" + (t.parent.name.EndsWith("Esquerdo") ? "Esquerdo" : "Direito");
                cubo.transform.SetParent(t.parent, false);
                cubo.transform.localPosition = t.localPosition;
                cubo.transform.localRotation = Quaternion.identity;
                cubo.transform.localScale = new Vector3(0.065f, 0.065f, 0.065f);
                var col = cubo.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                cubo.GetComponent<Renderer>().sharedMaterial = latiao;
                EditorUtility.SetDirty(cubo);
                n++;
            }
            Object.DestroyImmediate(t.gameObject);
        }
        return n;
    }
}
#endif
