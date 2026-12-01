using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Refina os semáforos da Paulista mantendo as referências de lâmpadas do
/// TrafficLight intactas (o MaterialPropertyBlock continua controlando as cores).
/// Poste/braço em aço galvanizado, caixa preta fosca, lentes Ø200 mm com visor,
/// conforme a especificação da CET-SP (V06PII).
/// </summary>
public static class RealismoSemaforos
{
    private const string Cena = "Assets/Scenes/Fase2_SaoPaulo.unity";
    private const string MatDir = "Assets/Urban/Materiais/";

    [MenuItem("Tools/EXOWORLD/Refinar semaforos (padrao CET-SP)")]
    public static void Executar()
    {
        var scene = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
        if (!AssetDatabase.IsValidFolder(MatDir))
        {
            System.IO.Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();
        }

        var posteMat = Cor("PosteSemaforo", new Color(0.34f, 0.36f, 0.38f), 0.62f, 0.38f);
        var caixaMat = Cor("CaixaSemaforo", new Color(0.025f, 0.027f, 0.032f), 0.05f, 0.16f);
        var lenteMat = Cor("LenteSemaforo", Color.white, 0f, 0.55f);
        lenteMat.EnableKeyword("_EMISSION");
        lenteMat.SetColor("_EmissionColor", Color.black);
        lenteMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(lenteMat);

        int veiculares = 0, pedestres = 0;
        foreach (var go in Object.FindObjectsByType<GameObject>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None)
                 .Where(g => g.name.StartsWith("Semaforo_") || g.name.StartsWith("SemaforoPedestre_"))
                 .ToArray())
        {
            // Remove detalhes de uma execução anterior.
            foreach (var t in go.GetComponentsInChildren<Transform>(true)
                         .Where(t => t.name.StartsWith("Det_")).ToArray())
                Object.DestroyImmediate(t.gameObject);

            bool ped = go.name.StartsWith("SemaforoPedestre_");
            float lado = go.transform.position.z <= 0f ? 1f : -1f; // braço aponta para a pista
            var tr = go.transform;

            var baseT = tr.Find("Base");
            var posteT = tr.Find("Poste");
            var caixaT = tr.Find("Caixa");
            var viseiras = tr.Cast<Transform>().Where(t => t.name == "Viseira").ToArray();

            if (ped)
            {
                if (posteT != null)
                {
                    posteT.localPosition = new Vector3(0f, 1.15f, 0f);
                    posteT.localScale = new Vector3(0.10f, 1.15f, 0.10f);
                    Trocar(posteT, posteMat);
                }
                if (caixaT != null)
                {
                    caixaT.localPosition = new Vector3(0f, 2.30f, lado * 0.10f);
                    caixaT.localScale = new Vector3(0.40f, 0.88f, 0.30f);
                    Trocar(caixaT, caixaMat);
                }
                foreach (var l in tr.Cast<Transform>().Where(t => t.name.StartsWith("Luz_Pedestre_")))
                {
                    l.localScale = new Vector3(0.22f, 0.22f, 0.16f);
                    Trocar(l, lenteMat);
                    Visor(l, 0.28f, 0.30f, 0.20f, lado, caixaMat, true);
                }
                pedestres++;
            }
            else
            {
                if (baseT != null)
                {
                    baseT.localPosition = new Vector3(0f, 0.06f, 0f);
                    baseT.localScale = new Vector3(0.46f, 0.06f, 0.46f);
                    Trocar(baseT, posteMat);
                }
                if (posteT != null)
                {
                    posteT.localPosition = new Vector3(0f, 2.75f, 0f);
                    posteT.localScale = new Vector3(0.17f, 2.75f, 0.17f);
                    Trocar(posteT, posteMat);
                }
                if (caixaT != null)
                {
                    caixaT.localPosition = new Vector3(0f, 4.32f, lado * 0.18f);
                    caixaT.localScale = new Vector3(0.60f, 1.56f, 0.44f);
                    Trocar(caixaT, caixaMat);
                }

                // Braço de sustentação sobre a pista.
                var braco = GameObject.CreatePrimitive(PrimitiveType.Cube);
                braco.name = "Det_Braco";
                braco.transform.SetParent(tr, false);
                braco.transform.localPosition = new Vector3(0f, 5.15f, lado * 1.55f);
                braco.transform.localScale = new Vector3(0.11f, 0.11f, 3.2f);
                Trocar(braco.transform, posteMat);
                Object.DestroyImmediate(braco.GetComponent<Collider>());

                float[] ys = { 4.74f, 4.32f, 3.90f };
                foreach (var nome in new[] { "Luz_Vermelha", "Luz_Amarela", "Luz_Verde" })
                {
                    var l = tr.Cast<Transform>().FirstOrDefault(t => t.name == nome);
                    if (l == null) continue;
                    int idx = nome == "Luz_Vermelha" ? 0 : (nome == "Luz_Amarela" ? 1 : 2);
                    l.localPosition = new Vector3(0f, ys[idx], lado * 0.42f);
                    l.localScale = new Vector3(0.20f, 0.20f, 0.16f); // Ø200 mm (CET-SP)
                    Trocar(l, lenteMat);
                    Visor(l, 0.30f, 0.26f, 0.20f, lado, caixaMat, false);
                }
                foreach (var v in viseiras)
                {
                    v.gameObject.SetActive(false); // substituídas por visores circulares
                }
                veiculares++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SEMAFOROS] salvo | veiculares=" + veiculares + " pedestres=" + pedestres +
                  " | MASP=" + (GameObject.Find("MASP_Real") != null ? "preservado" : "AUSENTE"));
    }

    private static void Visor(Transform lampada, float diametro, float comprimento, float alturaFaces,
                              float lado, Material mat, bool quadrado)
    {
        var v = GameObject.CreatePrimitive(quadrado ? PrimitiveType.Cube : PrimitiveType.Cylinder);
        v.name = "Det_Visor";
        v.transform.SetParent(lampada.parent, false);
        v.transform.localPosition = lampada.localPosition + new Vector3(0f, 0f, lado * 0.10f);
        v.transform.localRotation = quadrado ? Quaternion.identity
                                             : Quaternion.Euler(90f, 0f, 0f);
        v.transform.localScale = quadrado
            ? new Vector3(diametro, diametro, comprimento)
            : new Vector3(diametro, comprimento * 0.5f, diametro);
        Trocar(v.transform, mat);
        Object.DestroyImmediate(v.GetComponent<Collider>());
    }

    private static void Trocar(Transform t, Material mat)
    {
        var r = t.GetComponent<Renderer>();
        if (r == null) return;
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (t.GetComponent<Collider>() is Collider c) Object.DestroyImmediate(c);
    }

    private static Material Cor(string nome, Color cor, float metallic, float smoothness)
    {
        string path = MatDir + nome + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }
}
