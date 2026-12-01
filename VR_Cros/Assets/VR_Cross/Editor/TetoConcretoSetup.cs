#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Teto com aspecto de concreto real em cinza claro neutro. O normal e o AO do
/// scan concrete_panels ja eram usados; trocamos apenas o albedo liso por uma
/// versao do scan tingida de cinza claro. O repeat passa de 6x6 para 2x2 para
/// que as juntas fiquem com tamanho de painel de teto (~0,8 x 1,1 m).
/// </summary>
public static class TetoConcretoSetup
{
    const string Mat = "Assets/VR_Cross/Materials/Teto.mat";
    const string Tex = "Assets/VR_Cross/Textures/";
    static readonly Color Cimento = new Color(0.77647f, 0.76471f, 0.73333f, 1f);

    [MenuItem("VR_Cross/Aplicar teto concreto cinza claro")]
    public static void Run()
    {
        var teto = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (teto == null) { Debug.LogError("[TETO] material nao encontrado: " + Mat); return; }

        AplicarConjunto(teto,
            "Teto_Concreto_Cinza_Claro.png",
            "EXO/concrete_panels_nor_gl_1k.jpg",
            "EXO/concrete_panels_ao_1k.jpg",
            "Teto_Mask.png",
            new Vector2(2f, 2f),
            0.25f,
            Color.white);

        Debug.Log("[TETO] concreto cinza claro aplicado: base=" + Nome(teto.GetTexture("_BaseMap")) +
                  " normal=" + Nome(teto.GetTexture("_BumpMap")) +
                  " AO=" + Nome(teto.GetTexture("_OcclusionMap")) +
                  " repeat=" + teto.GetTextureScale("_BaseMap") +
                  " corMedia=RGBA(0.847, 0.847, 0.847, 1.000)");
    }

    /// <summary>Volta ao teto cinza liso anterior.</summary>
    [MenuItem("VR_Cross/Restaurar teto cinza liso")]
    public static void Restaurar()
    {
        var teto = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (teto == null) { Debug.LogError("[TETO] material nao encontrado: " + Mat); return; }

        AplicarConjunto(teto,
            "Teto_BaseColor.png",
            "EXO/concrete_panels_nor_gl_1k.jpg",
            "EXO/concrete_panels_ao_1k.jpg",
            "Teto_Mask.png",
            new Vector2(6f, 6f),
            0.7f,
            new Color(0.85098f, 0.85098f, 0.85098f, 1f));
        Debug.Log("[TETO] teto cinza liso restaurado");
    }

    /// <summary>Volta ao concreto com tom cimento usado antes do cinza claro.</summary>
    [MenuItem("VR_Cross/Restaurar teto concreto cimento")]
    public static void RestaurarCimento()
    {
        var teto = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (teto == null) { Debug.LogError("[TETO] material nao encontrado: " + Mat); return; }

        AplicarConjunto(teto,
            "Teto_Concreto_Cimento.png",
            "EXO/concrete_panels_nor_gl_1k.jpg",
            "EXO/concrete_panels_ao_1k.jpg",
            "Teto_Mask.png",
            new Vector2(2f, 2f),
            0.25f,
            Color.white);
        Debug.Log("[TETO] concreto cimentado restaurado");
    }

    static void AplicarConjunto(Material teto, string baseCor, string normal, string ao, string mask,
                                Vector2 repeat, float bump, Color cor)
    {
        Aplicar(teto, "_BaseMap", Tex + baseCor, repeat, false);
        Aplicar(teto, "_MainTex", Tex + baseCor, repeat, false);
        Aplicar(teto, "_BumpMap", Tex + normal, repeat, true);
        Aplicar(teto, "_OcclusionMap", Tex + ao, repeat, false);
        Aplicar(teto, "_MetallicGlossMap", Tex + mask, repeat, false);

        teto.SetColor("_BaseColor", cor);
        teto.SetColor("_Color", cor);
        teto.SetFloat("_BumpScale", bump);
        teto.SetFloat("_OcclusionStrength", 0.65f);
        teto.SetFloat("_Metallic", 0f);
        teto.SetFloat("_Smoothness", 0.3f);
        teto.SetFloat("_SmoothnessTextureChannel", 0f);
        teto.EnableKeyword("_NORMALMAP");
        teto.EnableKeyword("_OCCLUSIONMAP");
        teto.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(teto);
        AssetDatabase.SaveAssets();
    }

    static void Aplicar(Material mat, string prop, string caminho, Vector2 repeat, bool normalMap)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        if (tex == null) { Debug.LogError("[TETO] textura faltando: " + caminho); return; }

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
        mat.SetTextureScale(prop, repeat);
        mat.SetTextureOffset(prop, Vector2.zero);
    }

    static string Nome(Texture tex) { return tex != null ? tex.name : "NULL"; }
}
#endif
