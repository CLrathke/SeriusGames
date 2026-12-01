#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Corrige o "bug" da mesa: os materiais da mesa haviam sido criados a partir
/// de Placa_Branca e herdaram _BaseMap/_BumpMap/_MetallicGlossMap (textura,
/// normal e mascara das placas), fazendo a malha renderizar azul/esbranicada.
/// Recria ambos como URP Lit puro, sem nenhuma textura: pernas marrons e so
/// o tampo branco. Nao altera posicao, escala ou colisores.
/// </summary>
public static class CorrigirMesaBug
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Pernas = "Assets/VR_Cross/Materials/Mesa_Pernas_Marrom.mat";
    const string Tampo = "Assets/VR_Cross/Materials/Mesa_Tampo_Branco.mat";

    static readonly string[] Texturas =
    {
        "_BaseMap", "_MainTex", "_BumpMap", "_DetailAlbedoMap", "_DetailNormalMap",
        "_DetailMask", "_EmissionMap", "_MetallicGlossMap", "_OcclusionMap",
        "_ParallaxMap", "_SpecGlossMap"
    };

    [MenuItem("VR_Cross/Corrigir bug da mesa (materiais puros)")]
    public static void Run()
    {
        var pernas = NovoMaterial(Pernas, "Mesa_Pernas_Marrom",
            new Color(0.34f, 0.20f, 0.11f, 1f), 0f, 0.35f);
        var branco = NovoMaterial(Tampo, "Mesa_Tampo_Branco",
            Color.white, 0f, 0.4f);
        if (pernas == null || branco == null) return;

        var cena = EditorSceneManager.OpenScene(Cena);
        int n = 0;
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()
                     .Where(t => t.gameObject.scene.IsValid()))
        {
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            if (t.name == "Table 1")
            {
                r.sharedMaterial = pernas;
                EditorUtility.SetDirty(t.gameObject);
                n++;
                Debug.Log("[MESA-BUG] Table 1 -> " + pernas.name + " (sem texturas)");
            }
            else if (t.name == "Mesa_Tampo_Branco")
            {
                r.sharedMaterial = branco;
                EditorUtility.SetDirty(t.gameObject);
                n++;
                Debug.Log("[MESA-BUG] Mesa_Tampo_Branco -> " + branco.name + " (sem texturas)");
            }
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[MESA-BUG] mesa corrigida: " + n + " renderer(es), pernas marrons e tampo branco");
    }

    static Material NovoMaterial(string caminho, string nome, Color cor, float metalico, float suavidade)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("[MESA-BUG] shader URP Lit nao encontrado");
            return null;
        }
        var antigo = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (antigo != null) AssetDatabase.DeleteAsset(caminho);
        var mat = new Material(shader);
        mat.shader = shader;
        mat.name = nome;
        foreach (var prop in Texturas) if (mat.HasProperty(prop)) mat.SetTexture(prop, null);
        mat.SetColor("_BaseColor", cor);
        mat.SetColor("_Color", cor);
        mat.SetColor("_EmissionColor", Color.black);
        mat.SetFloat("_Metallic", metalico);
        mat.SetFloat("_Smoothness", suavidade);
        mat.SetFloat("_Cull", 2f);
        mat.SetFloat("_Surface", 0f);
        AssetDatabase.CreateAsset(mat, caminho);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
#endif
