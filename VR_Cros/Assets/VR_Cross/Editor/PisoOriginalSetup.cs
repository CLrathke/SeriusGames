#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Piso real com a cor exata de sempre. O BaseColor e ground_albedo_1.png:
/// o albedo real Ground_1_Albedo.png recolorido para a media exata do verde
/// atual. Normal/AO/mascara continuam os mesmos. O repeat continua 1x1
/// (uma unica textura 1024x2048 cobre todo o piso, sem quadriculado).
/// </summary>
public static class PisoOriginalSetup
{
    const string Mat = "Assets/VR_Cross/Materials/Piso_Verde.mat";
    const string Tex = "Assets/VR_Cross/Textures/";
    static readonly Color Verde = new Color(0.25098f, 0.54902f, 0.50196f, 1f);

    [MenuItem("VR_Cross/Aplicar piso ground_albedo_1 (verde preservado)")]
    public static void Run()
    {
        var piso = Carregar();
        if (piso == null) return;

        AplicarConjunto(piso,
            "ground_albedo_1.png",
            "PisoReal_Verde_Normal.png",
            "PisoReal_Verde_AO.png",
            "PisoReal_Verde_Mask.png",
            0.35f); // relevo real suavizado (equivalente ao antigo 0,75 da normal lisa)

        Debug.Log("[PISO] ground_albedo_1 aplicado (cor atual preservada): base=" + Nome(piso.GetTexture("_BaseMap")) +
                  " normal=" + Nome(piso.GetTexture("_BumpMap")) +
                  " AO=" + Nome(piso.GetTexture("_OcclusionMap")) +
                  " MR=" + Nome(piso.GetTexture("_MetallicGlossMap")) +
                  " corBase=RGBA(" + Verde.r.ToString("F5") + ", " + Verde.g.ToString("F5") +
                  ", " + Verde.b.ToString("F5") + ", 1.00000)" +
                  " corMediaBase=RGBA(0.248, 0.544, 0.498, 1.000)");
    }

    /// <summary>Voltar ao piso de concreto real usado antes do ground_albedo_1.</summary>
    [MenuItem("VR_Cross/Restaurar piso concreto real")]
    public static void RestaurarConcretoReal()
    {
        var piso = Carregar();
        if (piso == null) return;
        AplicarConjunto(piso,
            "PisoReal_Verde_BaseColor.png",
            "PisoReal_Verde_Normal.png",
            "PisoReal_Verde_AO.png",
            "PisoReal_Verde_Mask.png",
            0.35f);
        Debug.Log("[PISO] concreto real restaurado (verde inalterado)");
    }

    /// <summary>Voltar ao set procedural original, se desejar.</summary>
    [MenuItem("VR_Cross/Restaurar piso resina procedural")]
    public static void RestaurarProcedural()
    {
        var piso = Carregar();
        if (piso == null) return;

        AplicarConjunto(piso,
            "Resina_Verde_BaseColor.png",
            "Resina_Verde_Normal.png",
            "EXO/granite_tile_04_ao_1k.jpg",
            "Resina_Verde_Mask.png",
            0.75f);
        Debug.Log("[PISO] resina procedural restaurada (verde inalterado)");
    }

    static Material Carregar()
    {
        var piso = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (piso == null) Debug.LogError("[PISO] material nao encontrado: " + Mat);
        return piso;
    }

    static void AplicarConjunto(Material piso, string baseCor, string normal, string ao, string mask, float bump)
    {
        Aplicar(piso, "_BaseMap", Tex + baseCor, false);
        Aplicar(piso, "_MainTex", Tex + baseCor, false);
        Aplicar(piso, "_BumpMap", Tex + normal, true);
        Aplicar(piso, "_OcclusionMap", Tex + ao, false);
        Aplicar(piso, "_MetallicGlossMap", Tex + mask, false);

        // Exatamente a cor que ja era usada: nao deixar o scan alterar o verde.
        piso.SetColor("_BaseColor", Verde);
        piso.SetColor("_Color", Verde);
        piso.SetFloat("_BumpScale", bump);
        piso.SetFloat("_OcclusionStrength", 0.9f);
        piso.SetFloat("_Metallic", 1f);
        piso.SetFloat("_Smoothness", 1f);
        piso.SetFloat("_SmoothnessTextureChannel", 0f);
        piso.EnableKeyword("_NORMALMAP");
        piso.EnableKeyword("_OCCLUSIONMAP");
        piso.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(piso);
        AssetDatabase.SaveAssets();
    }

    static void Aplicar(Material mat, string prop, string caminho, bool normalMap)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        if (tex == null) { Debug.LogError("[PISO] textura faltando: " + caminho); return; }

        var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
        if (imp != null)
        {
            bool mudou = false;
            if (normalMap && imp.textureType != TextureImporterType.NormalMap)
            { imp.textureType = TextureImporterType.NormalMap; mudou = true; }
            if (normalMap && imp.sRGBTexture)
            { imp.sRGBTexture = false; mudou = true; }
            if (!normalMap && !imp.sRGBTexture)
            { imp.sRGBTexture = true; mudou = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; mudou = true; }
            if (mudou) imp.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        }

        mat.SetTexture(prop, tex);
        mat.SetTextureScale(prop, new Vector2(1f, 1f));
        mat.SetTextureOffset(prop, Vector2.zero);
    }

    static string Nome(Texture tex) { return tex != null ? tex.name : "NULL"; }
}
#endif
