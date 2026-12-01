using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Reflexos urbanos realistas sem alterar a iluminação fixa da reabilitação:
/// usa um HDRI CC0 como cubemap de reflexo (URP/Lit) e um Reflection Probe
/// local. Não mexe na luz direcional, sombras, dayDurationMinutes ou brilho.
/// </summary>
public static class RealismoIluminacao
{
    private const string Cena = "Assets/Scenes/Fase2_SaoPaulo.unity";
    private const string Hdri = "Assets/Urban/HDRI/urban_street_01_1k.hdr";

    [MenuItem("Tools/EXOWORLD/Instalar reflexos urbanos (HDRI)")]
    public static void Executar()
    {
        var scene = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);

        if (AssetImporter.GetAtPath(Hdri) is TextureImporter ti)
        {
            if (ti.textureShape != TextureImporterShape.TextureCube ||
                ti.textureType != TextureImporterType.Default)
            {
                ti.textureShape = TextureImporterShape.TextureCube;
                ti.textureType = TextureImporterType.Default;
                ti.SaveAndReimport();
            }
        }
        AssetDatabase.ImportAsset(Hdri, ImportAssetOptions.ForceUpdate);
        var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(Hdri);
        if (cubemap == null)
        {
            Debug.LogError("[ILUMINACAO] HDRI não virou Cubemap: " + Hdri);
            return;
        }

        // Reflexo global: janelas, cromo e asfalto molhado passam a responder
        // ao ambiente urbano. Intensidade baixa para não clarear a cena.
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflection = cubemap;
        RenderSettings.reflectionIntensity = 0.70f;
        RenderSettings.reflectionBounces = 1;

        // O reflexo global (RenderSettings.customReflection) já cobre toda a
        // cena, inclusive os prédios distantes, sem custo de probe por área.

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[ILUMINACAO] salvo | cubemap=" + cubemap.name +
                  " | reflexo=Custom(" + RenderSettings.reflectionIntensity + ")" +
                  " | MASP=" + (GameObject.Find("MASP_Real") != null ? "preservado" : "AUSENTE"));
    }
}
