#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Ajustes finais pedidos pelo usuario:
///  1) Porta direita volta a altura original (2,6796 m), mantendo a largura
///     reduzida em 30% (0,756 m). Marcos, travessa e macaneta acompanham.
///  2) Aumenta de 5 para 9 o numero de placas azuis encostadas na parede
///     direita, ao lado da mesa. Idempotente.
/// </summary>
public static class AjustesRodadaFinal
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Grupo = "Placas_Empilhadas_Parede_Direita";
    const string Azul = "Assets/VR_Cross/Materials/Placa_Azul.mat";

    const float AlturaOriginal = 2.6796f;
    const float LarguraReduzida = 0.756f;
    const float CentroZ = 4.30f;
    const float ParedeX = 2.99f;
    const int TotalPlacas = 9;

    [MenuItem("VR_Cross/Ajustes finais: altura da porta + mais placas")]
    public static void Run()
    {
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        AplicarPorta(conteudo.transform);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects()) AplicarPorta(root.transform);
        var azul = AssetDatabase.LoadAssetAtPath<Material>(Azul);
        AplicarPlacas(azul);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[FINAL] porta direita com altura original " + AlturaOriginal.ToString("F3") +
                  " m e largura " + LarguraReduzida.ToString("F3") + " m; " + TotalPlacas +
                  " placas azuis ao lado da mesa");
    }

    static void AplicarPorta(Transform raiz)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true).ToArray())
        {
            var p = t.position;
            if (t.name == "Porta_02")
            {
                t.localScale = new Vector3(0.08f, AlturaOriginal, LarguraReduzida);
                p = new Vector3(ParedeX, AlturaOriginal / 2f, CentroZ);
            }
            else if (t.name == "Porta_02_Marco_Lateral_0" || t.name == "Porta_02_Marco_Lateral_1")
            {
                t.localScale = new Vector3(0.10f, AlturaOriginal, 0.084f * 0.70f);
                p = new Vector3(ParedeX, AlturaOriginal / 2f,
                    CentroZ + (t.name.EndsWith("_0") ? -1f : 1f) * 0.588f * 0.70f);
            }
            else if (t.name == "Porta_02_Marco_Topo")
            {
                t.localScale = new Vector3(0.10f, 0.0672f, 1.272f * 0.70f);
                p = new Vector3(ParedeX, AlturaOriginal - 0.0336f, CentroZ);
            }
            else continue;

            t.position = p;
            EditorUtility.SetDirty(t.gameObject);
            Debug.Log("[FINAL] " + t.name + " pos=" + p + " escala=" + t.localScale);

            if (t.name == "Porta_02")
            {
                var mac = t.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(m => m.name.StartsWith("Macaneta_Bolinha_"));
                if (mac != null)
                {
                    var s = t.lossyScale;
                    mac.localPosition = new Vector3(-0.04f / s.x, -0.30f / s.y, 0.30f / s.z);
                    mac.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
                    EditorUtility.SetDirty(mac.gameObject);
                    Debug.Log("[FINAL] macaneta reposicionada " + mac.localPosition);
                }
            }
        }
    }

    static void AplicarPlacas(Material azul)
    {
        if (azul == null) { Debug.LogError("[FINAL] material azul faltando"); return; }

        var grupo = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == Grupo && t.gameObject.scene.IsValid());
        if (grupo == null)
        {
            grupo = new GameObject(Grupo).transform;
            grupo.position = new Vector3(2.86f, 0f, 9.30f);
            grupo.rotation = Quaternion.identity;
        }

        var existentes = grupo.GetComponentsInChildren<Transform>(true)
            .Count(t => t.name.StartsWith("Placa_Empilhada_"));
        for (int i = existentes; i < TotalPlacas; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Placa_Empilhada_" + (i + 1);
            go.transform.SetParent(grupo, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.localPosition = new Vector3(
                i * -0.018f, 0.70f + i * 0.012f, i * 0.035f);
            go.transform.localRotation = Quaternion.Euler(0f, i * 0.6f, -8f + i * 0.4f);
            go.transform.localScale = new Vector3(0.025f, 1.40f, 1.05f);
            go.GetComponent<Renderer>().sharedMaterial = azul;
            EditorUtility.SetDirty(go);
        }
        EditorUtility.SetDirty(grupo.gameObject);
        Debug.Log("[FINAL] placas azuis: " + existentes + " -> " + TotalPlacas);
    }
}
#endif
