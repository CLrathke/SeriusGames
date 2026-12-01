#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Aplica a textura TextureHaven grey_plaster_02 nas paredes sem alterar as cores:
/// o albedo e neutralizado (media branca) e multiplicado pelo _BaseColor original.
/// Pilares, rodapes, cadeira, NPC, camera e geometria nao sao tocados.
/// </summary>
public static class ParedeTexturaHavenSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    const string BrancaOriginal = "Assets/VR_Cross/Materials/Parede_Branca.mat";
    const string AzuladaOriginal = "Assets/VR_Cross/Materials/Parede_Azulada.mat";
    const string BrancaNova = "Assets/VR_Cross/Materials/Parede_Branca_GreyPlaster02.mat";
    const string AzuladaNova = "Assets/VR_Cross/Materials/Parede_Azulada_GreyPlaster02.mat";

    const string Albedo = "Assets/VR_Cross/Textures/Parede_GreyPlaster02_Neutro.png";
    const string Pack = "Assets/TextureHaven/concrete_plaster_4k/concrete_plaster_4k_textures/grey_plaster_02/";
    const string Normal = Pack + "grey_plaster_02_nor_4k.png";
    const string Ao = Pack + "grey_plaster_02_AO_4k.png";
    const string MetroSuavidade = Pack + "grey_plaster_02_SpecSmoothness.png";

    static readonly Vector2 Repeat = new Vector2(2f, 2f);

    [MenuItem("VR_Cross/Paredes TextureHaven (cores preservadas)")]
    public static void Run()
    {
        var branca = CriarOuAbrir(BrancaOriginal, BrancaNova);
        var azulada = CriarOuAbrir(AzuladaOriginal, AzuladaNova);
        if (branca == null || azulada == null) return;

        Configurar(branca);
        Configurar(azulada);

        var brancaOld = AssetDatabase.LoadAssetAtPath<Material>(BrancaOriginal);
        var azuladaOld = AssetDatabase.LoadAssetAtPath<Material>(AzuladaOriginal);

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, brancaOld, azuladaOld, branca, azulada);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, brancaOld, azuladaOld, branca, azulada);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PAR-TH] textura aplicada em " + n + " parede(s); cores preservadas: branca=" +
                  branca.GetColor("_BaseColor") + ", azulada=" + azulada.GetColor("_BaseColor") +
                  "; pilares/rodapes com Rodoe.mat intactos");
    }

    /// <summary>Volta aos materiais originais das paredes.</summary>
    [MenuItem("VR_Cross/Restaurar paredes sem textura")]
    public static void Restaurar()
    {
        var brancaOld = AssetDatabase.LoadAssetAtPath<Material>(BrancaOriginal);
        var azuladaOld = AssetDatabase.LoadAssetAtPath<Material>(AzuladaOriginal);
        var brancaNew = AssetDatabase.LoadAssetAtPath<Material>(BrancaNova);
        var azuladaNew = AssetDatabase.LoadAssetAtPath<Material>(AzuladaNova);
        if (brancaOld == null || azuladaOld == null) { Debug.LogError("[PAR-TH] material original faltando"); return; }

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, brancaNew, azuladaNew, brancaOld, azuladaOld);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, brancaNew, azuladaNew, brancaOld, azuladaOld);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PAR-TH] paredes restauradas: " + n + " renderer(s)");
    }

    static Material CriarOuAbrir(string original, string destino)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(destino);
        if (mat != null) return mat;
        var modelo = AssetDatabase.LoadAssetAtPath<Material>(original);
        if (modelo == null) { Debug.LogError("[PAR-TH] material faltando: " + original); return null; }
        mat = new Material(modelo);
        mat.name = System.IO.Path.GetFileNameWithoutExtension(destino);
        AssetDatabase.CreateAsset(mat, destino);
        return mat;
    }

    static void Configurar(Material mat)
    {
        // Copia do material original: _BaseColor/_Color ja estao corretos.
        Color baseColor = mat.GetColor("_BaseColor");
        Color color = mat.GetColor("_Color");

        AplicarTextura(mat, "_BaseMap", Albedo, false);
        AplicarTextura(mat, "_MainTex", Albedo, false);
        AplicarTextura(mat, "_BumpMap", Normal, true);
        AplicarTextura(mat, "_OcclusionMap", Ao, false);
        AplicarTextura(mat, "_MetallicGlossMap", MetroSuavidade, false);

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", color);
        mat.SetFloat("_BumpScale", 0.35f);
        mat.SetFloat("_OcclusionStrength", 0.5f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_SmoothnessTextureChannel", 0f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
    }

    static int Aplicar(Transform raiz, Material deBranca, Material deAzulada,
                       Material paraBranca, Material paraAzulada)
    {
        int n = 0;
        foreach (var t in new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)))
        {
            if (!t.name.StartsWith("Parede", System.StringComparison.Ordinal)) continue;
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            var mats = r.sharedMaterials;
            bool mudou = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == deBranca || mats[i] == deAzulada)
                {
                    mats[i] = mats[i] == deAzulada ? paraAzulada : paraBranca;
                    mudou = true;
                }
            }
            if (!mudou) continue;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(r);
            n++;
        }
        return n;
    }

    static void AplicarTextura(Material mat, string prop, string caminho, bool normalMap)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        if (tex == null) { Debug.LogError("[PAR-TH] textura faltando: " + caminho); return; }

        var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
        if (imp != null)
        {
            bool mudou = false;
            if (normalMap && imp.textureType != TextureImporterType.NormalMap)
            { imp.textureType = TextureImporterType.NormalMap; mudou = true; }
            if (normalMap && imp.sRGBTexture) { imp.sRGBTexture = false; mudou = true; }
            if (!normalMap && !imp.sRGBTexture) { imp.sRGBTexture = true; mudou = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; mudou = true; }
            if (mudou) imp.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        }

        mat.SetTexture(prop, tex);
        mat.SetTextureScale(prop, Repeat);
        mat.SetTextureOffset(prop, Vector2.zero);
    }
}
#endif
