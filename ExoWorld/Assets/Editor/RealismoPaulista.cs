using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Instalador permanente de realismo visual da Fase 2 (patch cirúrgico):
/// - PBR CC0 do Poly Haven (Diffuse/Normal/AO/Roughness→MetallicGloss);
/// - 5.787 prédios reais e georreferenciados da Avenida Paulista (OSM/ODbL);
/// - substitui somente os prédios genéricos próximos.
/// Preserva MASP, calibração, iluminação fixa e todas as referências da cena.
/// </summary>
public static class RealismoPaulista
{
    private const string Cena = "Assets/Scenes/Fase2_SaoPaulo.unity";
    private const string Tex = "Assets/Urban/Textures/Real/";
    private const string Modelos = "Assets/Urban/Models/EdificiosReais/";

    [MenuItem("Tools/EXOWORLD/Instalar realismo da Paulista (fachadas/asfalto/calcada)")]
    public static void Executar()
    {
        var scene = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
        ConfigurarImportadores();

        // --- asfalto: Avenida Paulista (desgaste, trincas, marcas de pneu) ---
        Aplicar("Assets/Urban/Asfalto.mat", "asphalt_02", new Vector2(48f, 7f), 0.35f);

        // --- calçada típica de São Paulo: placas de concreto ---
        Aplicar("Assets/Urban/Calcada.mat", "concrete_pavement", new Vector2(70f, 3f), 0.30f);
        Aplicar("Assets/Urban/Concreto.mat", "pavement_02", new Vector2(50f, 50f), 0.25f);

        // --- fachadas dos cubos distantes (UV 0..1 por face) ---
        string[] estilos =
        {
            "concrete_tile_facade", "rectangular_facade_tiles",
            "rectangular_facade_tiles_02", "concrete_panels",
            "concrete_tile_facade"
        };
        const string letras = "ABCDE";
        for (int i = 0; i < 4; i++)
            Aplicar("Assets/Urban/Fachada" + letras[i] + ".mat", estilos[i],
                    new Vector2(3f, 3f), 0.35f);

        // --- fachadas da geometria real (UVs já em metros) ---
        var reais = new Material[estilos.Length];
        for (int i = 0; i < estilos.Length; i++)
            reais[i] = Aplicar("Assets/Urban/FachadaReal" + letras[i] + ".mat",
                               estilos[i], Vector2.one, 0.35f);

        // Remove instalação anterior (idempotente).
        var antigo = GameObject.Find("Predios_Reais_Paulista");
        if (antigo != null) Object.DestroyImmediate(antigo);

        var pai = new GameObject("Predios_Reais_Paulista");
        var cidade = GameObject.Find("Cidade_5km");
        if (cidade != null) pai.transform.SetParent(cidade.transform, false);

        int total = 0;
        for (int i = 0; i < estilos.Length; i++)
        {
            string letra = letras[i].ToString();
            string path = Modelos + "EdificiosPaulista_" + letra + ".obj";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("[REALISMO] OBJ não importado: " + path);
                continue;
            }
            var inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (inst == null) continue;
            inst.name = "EdificiosReais_" + letra;
            inst.transform.SetParent(pai.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            bool proximo = i == 4; // grupo E: prédios a menos de 130 m
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = reais[i];
                // Só os prédios próximos projetam sombra: é o que o paciente
                // vê, e mantém o custo baixo em Quest (36 prédios num draw).
                r.shadowCastingMode = proximo ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = proximo;
                total++;
            }
        }

        // Cubos genéricos próximos/chunks da cidade próxima são substituídos
        // pela geometria real, que agora cobre até ~1,1 km da avenida.
        int desativados = 0;
        foreach (var go in Object.FindObjectsByType<GameObject>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go.name.StartsWith("Predio_N") || go.name.StartsWith("Predio_S") ||
                go.name.StartsWith("PredioFundo_Proxima_"))
            {
                go.SetActive(false);
                desativados++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[REALISMO] salvo | renderers reais=" + total +
                  " | genericos desativados=" + desativados +
                  " | MASP=" + (GameObject.Find("MASP_Real") != null ? "preservado" : "AUSENTE"));
    }

    private static void ConfigurarImportadores()
    {
        foreach (var path in AssetDatabase.FindAssets("t:Texture2D", new[] { Tex })
                     .Select(AssetDatabase.GUIDToAssetPath))
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
            bool normal = path.Contains("_nor_gl_1k");
            bool linear = path.Contains("_metallicSmooth_1k");
            if (!normal && !linear) continue;
            var tipo = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = !normal && !linear;
            if (ti.textureType == tipo && ti.sRGBTexture == srgb) continue;
            ti.textureType = tipo;
            ti.sRGBTexture = srgb;
            ti.SaveAndReimport();
        }
        AssetDatabase.Refresh();
    }

    private static Material Aplicar(string path, string asset, Vector2 tiling, float smoothness)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }

        var dif = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + asset + "_diff_1k.jpg");
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + asset + "_nor_gl_1k.jpg");
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + asset + "_ao_1k.jpg");
        var mg = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + asset + "_metallicSmooth_1k.png");

        foreach (var p in new[] { "_BaseMap", "_MainTex" })
        {
            if (!mat.HasProperty(p)) continue;
            mat.SetTexture(p, dif);
            mat.SetTextureScale(p, tiling);
        }
        if (mat.HasProperty("_BumpMap") && nor != null)
        {
            mat.SetTexture("_BumpMap", nor);
            mat.SetTextureScale("_BumpMap", tiling);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale", 0.9f);
        }
        if (mat.HasProperty("_OcclusionMap") && ao != null)
        {
            mat.SetTexture("_OcclusionMap", ao);
            mat.SetTextureScale("_OcclusionMap", tiling);
            mat.EnableKeyword("_OCCLUSIONMAP");
            mat.SetFloat("_OcclusionStrength", 0.9f);
        }
        if (mg != null && mat.HasProperty("_MetallicGlossMap"))
        {
            // R = metallic (0), A = smoothness (1 - roughness) → janelas
            // brilham e concreto fica fosco, no mesmo material.
            mat.SetTexture("_MetallicGlossMap", mg);
            mat.SetTextureScale("_MetallicGlossMap", tiling);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
        }
        else
        {
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
