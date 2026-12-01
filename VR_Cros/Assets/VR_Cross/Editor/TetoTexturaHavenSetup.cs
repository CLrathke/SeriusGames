#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Teste de teto com o pacote TextureHaven concrete_plaster_4k (grey_plaster_02).
/// Cria um material proprio para nao mexer no Concrete Grey original, aplica
/// albedo/normal/AO/metallic-smoothness e troca apenas o renderer do objeto
/// "Teto", no prefab e na cena. Rollback: Restaurar().
/// </summary>
public static class TetoTexturaHavenSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string NovoMaterial = "Assets/VR_Cross/Materials/Teto_GreyPlaster02.mat";
    const string ConcretoAnterior = "Assets/VR_Cross/VR_Kit/DemoAssets/Materials/Concrete Grey.mat";
    const string Pack = "Assets/TextureHaven/concrete_plaster_4k/concrete_plaster_4k_textures/grey_plaster_02/";
    const string Diff = "Assets/VR_Cross/Textures/Teto_GreyPlaster02_Branco.png";
    const string Nor = Pack + "grey_plaster_02_nor_4k.png";
    const string Ao = Pack + "grey_plaster_02_AO_4k.png";
    const string MetroSuavidade = Pack + "grey_plaster_02_SpecSmoothness.png";

    // Teto de ~6,3 x 15 m: repeticao de ~2 m por tile nas duas direcoes.
    static readonly Vector2 Repeat = new Vector2(3f, 8f);

    [MenuItem("VR_Cross/Teto TextureHaven grey_plaster_02")]
    public static void Run()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(NovoMaterial);
        if (mat == null)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<Material>(ConcretoAnterior);
            if (modelo == null) { Debug.LogError("[TETO-TH] material base faltando: " + ConcretoAnterior); return; }
            mat = new Material(modelo); // mantem o shader URP Lit e as palavras-chave
            mat.name = "Teto_GreyPlaster02";
            AssetDatabase.CreateAsset(mat, NovoMaterial);
        }

        AplicarTextura(mat, "_BaseMap", Diff, false);
        AplicarTextura(mat, "_MainTex", Diff, false);
        AplicarTextura(mat, "_BumpMap", Nor, true);
        AplicarTextura(mat, "_OcclusionMap", Ao, false);
        // R = metalico (0), A = suavidade: combina com o formato do URP Lit.
        AplicarTextura(mat, "_MetallicGlossMap", MetroSuavidade, false);

        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_BumpScale", 0.5f);
        mat.SetFloat("_OcclusionStrength", 0.7f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_SmoothnessTextureChannel", 0f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, mat);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, mat);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[TETO-TH] grey_plaster_02 branco aplicado: " + n + " renderer(s), material=" + NovoMaterial +
                  ", base=" + mat.GetTexture("_BaseMap").name +
                  ", normal=" + mat.GetTexture("_BumpMap").name +
                  ", AO=" + mat.GetTexture("_OcclusionMap").name +
                  ", mask=" + mat.GetTexture("_MetallicGlossMap").name +
                  ", repeat=" + Repeat);
    }

    /// <summary>Volta ao Concrete Grey usado antes do teste.</summary>
    [MenuItem("VR_Cross/Restaurar Concrete Grey no teto")]
    public static void Restaurar()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ConcretoAnterior);
        if (mat == null) { Debug.LogError("[TETO-TH] material faltando: " + ConcretoAnterior); return; }

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, mat);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, mat);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[TETO-TH] Concrete Grey restaurado: " + n + " renderer(s)");
    }

    static int Aplicar(Transform raiz, Material mat)
    {
        int n = 0;
        foreach (var t in new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)))
        {
            if (t.name != "Teto") continue;
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(r);
            n++;
        }
        return n;
    }

    static void AplicarTextura(Material mat, string prop, string caminho, bool normalMap)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        if (tex == null) { Debug.LogError("[TETO-TH] textura faltando: " + caminho); return; }

        var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
        if (imp != null)
        {
            bool mudou = false;
            if (normalMap && imp.textureType != TextureImporterType.NormalMap)
            { imp.textureType = TextureImporterType.NormalMap; mudou = true; }
            if (normalMap && imp.sRGBTexture) { imp.sRGBTexture = false; mudou = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; mudou = true; }
            if (imp.maxTextureSize > 2048) { imp.maxTextureSize = 2048; mudou = true; }
            if (mudou) imp.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        }

        mat.SetTexture(prop, tex);
        mat.SetTextureScale(prop, Repeat);
        mat.SetTextureOffset(prop, Vector2.zero);
    }
}
#endif
