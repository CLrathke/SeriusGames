#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ajustes de iluminacao do corredor: luz quente suave, reflexoes mais
/// presentes no piso de resina e luminarias realmente acesas. Nao cria novos
/// controles, nem mexe na cadeira, NPC ou camera.
/// </summary>
public static class IluminacaoRealistaSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Lampada = "Assets/VR_Cross/Materials/Lampada_Branca.mat";

    [MenuItem("VR_Cross/Iluminacao realista")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[LUZ] iluminacao realista aplicada");
    }

    public static void Aplicar(Scene cena)
    {
        var quente = new Color(1f, 0.965f, 0.91f, 1f);
        int n = 0;
        foreach (var root in cena.GetRootGameObjects())
        foreach (var luz in root.GetComponentsInChildren<Light>(true))
        {
            switch (luz.name)
            {
                case "Luz_Corredor_1":
                case "Luz_Corredor_2":
                case "Luz_Corredor_3":
                    luz.color = quente;
                    luz.intensity = 1.55f;
                    if (luz.type == LightType.Point) luz.range = 7f;
                    n++;
                    break;
                case "Luz_Porta_Vidro":
                    luz.color = new Color(1f, 0.975f, 0.93f, 1f);
                    luz.intensity = 1.7f;
                    if (luz.type == LightType.Point) luz.range = 6f;
                    n++;
                    break;
                default:
                    if (luz.type == LightType.Directional)
                    {
                        luz.color = new Color(1f, 0.985f, 0.95f, 1f);
                        luz.intensity = 1.1f;
                        n++;
                    }
                    break;
            }
            EditorUtility.SetDirty(luz);
        }

        // O vidro das janelas emite luz; o ambiente externo completa a leitura.
        RenderSettings.ambientIntensity = 1.1f;
        RenderSettings.reflectionIntensity = 0.75f;
        DynamicGI.UpdateEnvironment();

        var mat = AssetDatabase.LoadAssetAtPath<Material>(Lampada);
        if (mat != null)
        {
            // O material das luminarias era Unlit (sem emissao). Troca para Lit
            // para que a lampada brilhe de verdade sob a luz quente.
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && mat.shader != lit) mat.shader = lit;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_EmissionColor", new Color(1.6f, 1.48f, 1.25f, 1f));
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
        }

        Debug.Log("[LUZ] " + n + " luzes ajustadas; reflexao 0,75 e luminarias emissivas");
    }
}
#endif
