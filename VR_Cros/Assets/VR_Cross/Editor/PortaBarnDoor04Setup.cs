#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Aplica o desenho do BarnDoor_04 nas duas portas laterais que ja temos
/// (esquerda dupla, direita simples), mantendo o tom de madeira que o usuario
/// ja estava usando. So as texturas mudam: geometria, layout e cores do
/// material (_BaseColor/_Color) permanecem intactos.
/// </summary>
public static class PortaBarnDoor04Setup
{
    const string Mat = "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat";
    const string Pack = "Assets/BarnDoorAssetPack/Textures/Door_Textures/BarnDoor_04/";
    const string BaseRecolorida = "Assets/VR_Cross/Textures/Porta_BarnDoor04_CorAtual.png";
    const string BaseOriginal = Pack + "BarnDoor_04_Base_color.png";

    [MenuItem("VR_Cross/Portas BarnDoor_04 (cor atual preservada)")]
    public static void Run()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (mat == null) { Debug.LogError("[BD04] material faltando: " + Mat); return; }

        // Guarda as cores que o usuario ajustou antes de trocar os mapas.
        Color baseColor = mat.GetColor("_BaseColor");
        Color color = mat.GetColor("_Color");

        AplicarTextura(mat, "_BaseMap", BaseRecolorida, false);
        AplicarTextura(mat, "_MainTex", BaseRecolorida, false);
        AplicarTextura(mat, "_BumpMap", Pack + "BarnDoor_04_Normal.png", true);
        AplicarTextura(mat, "_OcclusionMap", Pack + "BarnDoor_04_Mixed_AO.png", false);
        // Metallic/Roughness permanecem os do BarnDoor_01: a madeira continua
        // com o mesmo acabamento (o BarnDoor_04 e um pack mais metalico).

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        Debug.Log("[BD04] BarnDoor_04 aplicado nas portas laterais (base=Porta_BarnDoor04_CorAtual," +
                  " normal=BarnDoor_04_Normal, AO=BarnDoor_04_Mixed_AO; cor=" + baseColor + ")");
    }

    /// <summary>Volta ao albedo BarnDoor_01 usado antes.</summary>
    [MenuItem("VR_Cross/Restaurar portas BarnDoor_01")]
    public static void Restaurar()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (mat == null) { Debug.LogError("[BD04] material faltando: " + Mat); return; }

        const string antigo = "Assets/BarnDoorAssetPack/Textures/Door_Textures/BarnDoor_01/";
        AplicarTextura(mat, "_BaseMap", antigo + "BarnDoor_01_Base_color.png", false);
        AplicarTextura(mat, "_MainTex", antigo + "BarnDoor_01_Base_color.png", false);
        AplicarTextura(mat, "_BumpMap", antigo + "BarnDoor_01_Normal.png", true);
        AplicarTextura(mat, "_OcclusionMap", antigo + "BarnDoor_01_Mixed_AO.png", false);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("[BD04] BarnDoor_01 restaurado nas portas laterais");
    }

    static void AplicarTextura(Material mat, string prop, string caminho, bool normalMap)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        if (tex == null) { Debug.LogError("[BD04] textura faltando: " + caminho); return; }

        var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
        if (imp != null)
        {
            bool mudou = false;
            if (normalMap && imp.textureType != TextureImporterType.NormalMap)
            { imp.textureType = TextureImporterType.NormalMap; mudou = true; }
            if (normalMap && imp.sRGBTexture) { imp.sRGBTexture = false; mudou = true; }
            if (!normalMap && !imp.sRGBTexture && prop != "_OcclusionMap")
            { imp.sRGBTexture = true; mudou = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; mudou = true; }
            if (mudou) imp.SaveAndReimport();
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(caminho);
        }

        mat.SetTexture(prop, tex);
        mat.SetTextureScale(prop, Vector2.one);
        mat.SetTextureOffset(prop, Vector2.zero);
    }
}
#endif
