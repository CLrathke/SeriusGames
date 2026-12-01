#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Aplica texturas PBR reais importadas aos nossos modelos de porta/janela do
/// corredor. NENHUM mesh e trocado.
///
/// Madeira: BarnDoorAssetPack (Base color + Normal + AO + Metallic/Roughness).
/// Ambiente HD: HDRIHaven/indoor_4k_HDRIs (HDRI 4K usado como IBL/reflexoes).
/// Piso: nao e alterado aqui (restauracao em PisoOriginalSetup).
/// </summary>
public static class CorredorMateriaisSetup
{
    const string Pack = "Assets/WindowAndDoorsPack01/Materials/";
    const string Barn = "Assets/BarnDoorAssetPack/Textures/Door_Textures/";
    const string HdriDir = "Assets/HDRIHaven/indoor_4k_HDRIs/Textures/";
    const string HdriNome = "entrance_hall_4k";
    const string Dest = "Assets/VR_Cross/Materials/Realistas/";
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    [MenuItem("VR_Cross/Aplicar materiais realisticos nas portas")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(Dest))
        {
            if (!AssetDatabase.IsValidFolder("Assets/VR_Cross/Materials"))
                AssetDatabase.CreateFolder("Assets/VR_Cross", "Materials");
            AssetDatabase.CreateFolder("Assets/VR_Cross/Materials", "Realistas");
        }

        // ---------- madeira PBR real (BarnDoorAssetPack) ----------
        var madeira = MadeiraPBR("BarnDoor_01", "Madeira_Porta_HD", new Color(1f, 1f, 1f, 1f));
        var marco = MadeiraPBR("BarnDoor_08", "Madeira_Marco_HD", new Color(0.55f, 0.52f, 0.50f, 1f));

        // ---------- materiais importados ja usados antes ----------
        var latao = Copiar("ShinyBrass2", "Macaneta_Latao_Real");
        var vidro = Copiar("glass_92hob", "Vidro_Real");
        var janela = Copiar("LeadedLightGlass", "Janela_Azul_Real", m =>
        {
            m.SetColor("_BaseColor", new Color(0.16f, 0.46f, 0.86f, 1f));
            m.SetColor("_Color", new Color(0.16f, 0.46f, 0.86f, 1f));
            m.SetFloat("_Metallic", 0.15f);
            m.SetFloat("_Smoothness", 0.82f);
        });

        // ---------- pack HD de ambiente (HDRI 4K) ----------
        var hdriPath = HdriDir + HdriNome + ".hdr";
        var importer = AssetImporter.GetAtPath(hdriPath) as TextureImporter;
        if (importer != null)
        {
            bool mudou = importer.maxTextureSize < 4096;
            if (mudou) importer.maxTextureSize = 4096;
            var plataforma = importer.GetPlatformTextureSettings("Standalone");
            if (plataforma.maxTextureSize < 4096)
            {
                plataforma.maxTextureSize = 4096;
                plataforma.overridden = true;
                importer.SetPlatformTextureSettings(plataforma);
                mudou = true;
            }
            if (mudou) importer.SaveAndReimport();
        }
        var hdri = CopiarDireto(
            "Assets/HDRIHaven/indoor_4k_HDRIs/Materials/" + HdriNome + ".mat",
            "Ambiente_HD_4k");

        AssetDatabase.SaveAssets();

        // ---------- prefab do corredor (modelos intactos) ----------
        int trocados = 0;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("[MAT] prefab do corredor nao encontrado"); return; }
        trocados += Aplicar(prefab, madeira, marco, latao, vidro, janela);
        EditorUtility.SetDirty(prefab);
        PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath);

        // ---------- cenario: a instancia tem overrides de colisor ----------
        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            trocados += Aplicar(root, madeira, marco, latao, vidro, janela);

        // RenderSettings so precisa ser escrito DEPOIS de abrir a cena,
        // senao a abertura sobrescreve o skybox.
        if (hdri != null)
        {
            RenderSettings.skybox = hdri;
            // A cena ja usa m_DefaultReflectionMode: 0 (Skybox).
            RenderSettings.reflectionIntensity = 0.6f;
            DynamicGI.UpdateEnvironment();
            Debug.Log("[MAT] ambiente HD 4k aplicado a cena: " + HdriNome +
                      " (reflexoes no piso verde liso e na madeira)");
        }
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[MAT] OK: madeira BarnDoor PBR e ambiente HD 4k aplicados em " +
                  trocados + " renderers; modelos de porta/janela preservados");
    }

    /// <summary>
    /// Material URP Lit com o PBR completo do BarnDoor: cor, normal, oclusao,
    /// metalico e suavidade (roughness invertida) embalados na textura URP.
    /// </summary>
    static Material MadeiraPBR(string variante, string nome, Color tint)
    {
        string caminho = Dest + nome + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("[MAT] shader URP Lit nao encontrado"); return null; }
            mat = new Material(shader) { name = nome };
            AssetDatabase.CreateAsset(mat, caminho);
        }

        string baseDir = Barn + variante + "/";
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseDir + variante + "_Base_color.png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(baseDir + variante + "_Normal.png");
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(baseDir + variante + "_Mixed_AO.png");
        var mr = EmbalarMR(variante, baseDir);

        mat.SetTexture("_BaseMap", baseTex);
        mat.SetTexture("_BumpMap", normal);
        mat.SetTexture("_OcclusionMap", ao);
        mat.SetTexture("_MetallicGlossMap", mr);
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_BumpScale", 1f);
        mat.SetFloat("_OcclusionStrength", 1f);
        mat.SetFloat("_Metallic", 1f);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_SmoothnessTextureChannel", 0f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(mat);
        Debug.Log("[MAT] " + nome + ": base=" + (baseTex != null) +
                  " normal=" + (normal != null) + " AO=" + (ao != null) +
                  " MR=" + (mr != null));
        return mat;
    }

    /// <summary>
    /// URP Lit le metalico no canal R e suavidade no canal A. O pack traz
    /// Metallic e Roughness separados, entao embalamos os dois numa textura.
    /// </summary>
    static Texture2D EmbalarMR(string variante, string dir)
    {
        string caminho = Dest + "MR_" + variante + ".asset";
        var existente = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        if (existente != null) return existente;

        var metal = Carregar(dir + variante + "_Metallic.png");
        var rough = Carregar(dir + variante + "_Roughness.png");
        if (metal == null || rough == null)
        {
            Debug.LogError("[MAT] PBR faltando para " + variante);
            return null;
        }
        if (metal.width != rough.width || metal.height != rough.height)
        {
            Debug.LogError("[MAT] PBR com tamanhos diferentes: " + variante);
            UnityEngine.Object.DestroyImmediate(metal);
            UnityEngine.Object.DestroyImmediate(rough);
            return null;
        }

        int w = metal.width, h = metal.height;
        var mp = metal.GetPixels();
        var rp = rough.GetPixels();
        var pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++)
        {
            // roughness alta => superficie fosca => smoothness baixa.
            pixels[i] = new Color(mp[i].r, 0f, 0f, 1f - rp[i].r);
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
        {
            name = "MR_" + variante,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4
        };
        tex.SetPixels(pixels);
        tex.Apply(true, false);
        UnityEngine.Object.DestroyImmediate(metal);
        UnityEngine.Object.DestroyImmediate(rough);
        AssetDatabase.CreateAsset(tex, caminho);
        Debug.Log("[MAT] MR embalado: " + variante + " " + w + "x" + h);
        return tex;
    }

    static Texture2D Carregar(string caminhoAsset)
    {
        string absoluto = Path.GetFullPath(caminhoAsset);
        if (!File.Exists(absoluto)) return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        return ImageConversion.LoadImage(tex, File.ReadAllBytes(absoluto)) ? tex : null;
    }

    static Material Copiar(string origem, string nome, Action<Material> ajuste = null)
    {
        return CopiarDireto(Pack + origem + ".mat", nome, ajuste);
    }

    static Material CopiarDireto(string origem, string nome, Action<Material> ajuste = null)
    {
        string caminho = Dest + nome + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            var fonte = AssetDatabase.LoadAssetAtPath<Material>(origem);
            if (fonte == null) { Debug.LogError("[MAT] material faltando: " + origem); return null; }
            mat = UnityEngine.Object.Instantiate(fonte);
            mat.name = nome;
            AssetDatabase.CreateAsset(mat, caminho);
        }
        ajuste?.Invoke(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static int Aplicar(GameObject raiz, Material madeira, Material marco, Material latao,
                       Material vidro, Material janela)
    {
        int n = 0;
        foreach (var r in raiz.GetComponentsInChildren<MeshRenderer>(true))
        {
            string nome = r.name;
            Material novo = null;

            if (nome.Contains("Macaneta")) novo = latao;
            else if (nome == "Porta_Vidro_Folha") novo = vidro;
            else if (nome.StartsWith("Janela_", StringComparison.Ordinal) &&
                     !nome.EndsWith("_Base", StringComparison.Ordinal)) novo = janela;
            else if (nome == "Porta_01" || nome == "Porta_02" || nome == "Porta_03" ||
                     nome == "Porta_04" || nome.Contains("Folha")) novo = madeira;
            else if (nome.Contains("Marco") || nome.Contains("Traco") || nome.Contains("Moldura"))
                novo = marco;

            if (novo == null) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = novo;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(r);
            n++;
        }
        return n;
    }
}
#endif
