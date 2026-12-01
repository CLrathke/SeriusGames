#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Aplica o pacote TextureHaven grey_plaster_02 ao piso mantendo o verde escolhido:
/// o albedo e o mesmo plaster, porem tingido com a media exata do ground_albedo_1.
/// O _BaseColor original e preservado, entao a cor final continua a mesma.
/// </summary>
public static class PisoTexturaHavenSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Original = "Assets/VR_Cross/Materials/Piso_Verde.mat";
    const string Novo = "Assets/VR_Cross/Materials/Piso_Verde_GreyPlaster02.mat";

    const string Albedo = "Assets/VR_Cross/Textures/Piso_GreyPlaster02_Verde.png";
    const string Pack = "Assets/TextureHaven/concrete_plaster_4k/concrete_plaster_4k_textures/grey_plaster_02/";
    const string Normal = Pack + "grey_plaster_02_nor_4k.png";
    const string Ao = Pack + "grey_plaster_02_AO_4k.png";
    const string MetroSuavidade = Pack + "grey_plaster_02_SpecSmoothness.png";

    // Piso de ~6 x 15 m: uma repeticao vertical extra mantem o tile quadrado.
    static readonly Vector2 Repeat = new Vector2(1f, 2.5f);

    [MenuItem("VR_Cross/Piso TextureHaven (verde preservado)")]
    public static void Run()
    {
        var antigo = AssetDatabase.LoadAssetAtPath<Material>(Original);
        if (antigo == null) { Debug.LogError("[PISO-TH] material faltando: " + Original); return; }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(Novo);
        if (mat == null)
        {
            mat = new Material(antigo); // copia cor, metalico, suavidade e relevantes
            mat.name = "Piso_Verde_GreyPlaster02";
            AssetDatabase.CreateAsset(mat, Novo);
        }

        Color baseColor = mat.GetColor("_BaseColor");
        Color color = mat.GetColor("_Color");

        AplicarTextura(mat, "_BaseMap", Albedo, false);
        AplicarTextura(mat, "_MainTex", Albedo, false);
        AplicarTextura(mat, "_BumpMap", Normal, true);
        AplicarTextura(mat, "_OcclusionMap", Ao, false);
        AplicarTextura(mat, "_MetallicGlossMap", MetroSuavidade, false);

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", color);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, antigo, mat);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, antigo, mat);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PISO-TH] textura aplicada ao piso: " + n + " renderer(s), cor=" + baseColor +
                  ", albedo=Piso_GreyPlaster02_Verde, repeat=" + Repeat +
                  ", bump=" + mat.GetFloat("_BumpScale") + ", metal=" + mat.GetFloat("_Metallic"));
    }

    /// <summary>Volta ao piso ground_albedo_1 usado antes do teste.</summary>
    [MenuItem("VR_Cross/Restaurar piso ground_albedo_1")]
    public static void Restaurar()
    {
        var antigo = AssetDatabase.LoadAssetAtPath<Material>(Original);
        var novo = AssetDatabase.LoadAssetAtPath<Material>(Novo);
        if (antigo == null) { Debug.LogError("[PISO-TH] material faltando: " + Original); return; }

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, novo, antigo);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, novo, antigo);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PISO-TH] piso ground_albedo_1 restaurado: " + n + " renderer(s)");
    }

    static int Aplicar(Transform raiz, Material de, Material para)
    {
        int n = 0;
        foreach (var t in new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)))
        {
            if (t.name != "Piso") continue;
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            var mats = r.sharedMaterials;
            bool mudou = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != de) continue;
                mats[i] = para;
                mudou = true;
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
        if (tex == null) { Debug.LogError("[PISO-TH] textura faltando: " + caminho); return; }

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
