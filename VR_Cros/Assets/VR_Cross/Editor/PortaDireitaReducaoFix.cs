#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Reduz a porta da direita (Porta_02) em 30% em altura e largura, mantendo a
/// base no piso; corrigem-se tambem as possiveis causas do "cinza" na parte de
/// baixo: folha/marco com textura clara e folha branca fora da porta.
/// Idempotente e com rollback.
/// </summary>
public static class PortaDireitaReducaoFix
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string MadeiraPorta = "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat";
    const string FolhaBranca = "Folha_Branca_Porta_02";

    const float CentroZ = 4.30f;
    const float ParedeX = 2.99f;
    const float Fator = 0.70f; // reducao de 30%
    const float AlturaOriginal = 2.6796f;
    const float LarguraOriginal = 1.08f;

    [MenuItem("VR_Cross/Porta direita 30% menor + corrigir cinza")]
    public static void Run()
    {
        var madeira = AssetDatabase.LoadAssetAtPath<Material>(MadeiraPorta);

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        Aplicar(conteudo.transform, madeira);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            Aplicar(root.transform, madeira);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[PORT-FIX] porta direita reduzida 30% (altura " +
                  (AlturaOriginal * Fator).ToString("F3") + " m, largura " +
                  (LarguraOriginal * Fator).ToString("F3") + " m), base no piso e materiais uniformes");
    }

    static void Aplicar(Transform raiz, Material madeira)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true).ToArray())
        {
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;

            bool folha = t.name == "Porta_02";
            bool marcoTopo = t.name == "Porta_02_Marco_Topo";
            bool marcosLaterais = t.name == "Porta_02_Marco_Lateral_0" ||
                                  t.name == "Porta_02_Marco_Lateral_1";
            bool folhaBranca = t.name == FolhaBranca || (r.sharedMaterial != null &&
                               r.sharedMaterial.name == "Placa_Branca" &&
                               Mathf.Abs(t.position.x - 2.94f) < 0.1f &&
                               Mathf.Abs(t.position.z - CentroZ) < 0.8f);

            if (madeira != null && (folha || marcoTopo || marcosLaterais))
            {
                var mats = r.sharedMaterials.ToArray();
                for (int i = 0; i < mats.Length; i++) mats[i] = madeira;
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(t.gameObject);
                Debug.Log("[PORT-FIX] " + t.name + " -> " + madeira.name);
            }

            // A folha branca era um cubo a 15 cm da porta, flutuando no vao e
            // aparecendo como mancha clara/cinza na parte de baixo da porta.
            if (folhaBranca)
            {
                Debug.Log("[PORT-FIX] removendo folha branca solta: " + t.name +
                          " em " + t.position);
                Object.DestroyImmediate(t.gameObject);
                continue;
            }

            if (!folha && !marcoTopo && !marcosLaterais) continue;

            var p = t.position;
            if (folha)
            {
                // Folha: escala local 0,08 x altura x largura; centro na metade da altura.
                t.localScale = new Vector3(t.localScale.x, AlturaOriginal * Fator,
                                           LarguraOriginal * Fator);
                p.y = AlturaOriginal * Fator / 2f;
                p.z = CentroZ;
                p.x = ParedeX;
            }
            else if (marcoTopo)
            {
                p.y = AlturaOriginal * Fator - 0.0336f * Fator;
                p.z = CentroZ;
                p.x = ParedeX;
                t.localScale = new Vector3(t.localScale.x, 0.0672f * Fator,
                                           1.272f * Fator);
            }
            else
            {
                p.y = AlturaOriginal * Fator / 2f;
                p.z = CentroZ + (t.name.EndsWith("_0") ? -1f : 1f) * 0.588f * Fator;
                p.x = ParedeX;
                t.localScale = new Vector3(t.localScale.x, AlturaOriginal * Fator,
                                           0.084f * Fator);
            }
            t.position = p;
            EditorUtility.SetDirty(t.gameObject);
            Debug.Log("[PORT-FIX] " + t.name + " pos=" + p + " escala=" + t.localScale);
        }

        // A macaneta e filha da folha: compensa a nova escala e fica na borda.
        var macaneta = raiz.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name == "Macaneta_Bolinha_Porta_02");
        if (macaneta != null)
        {
            macaneta.localPosition = new Vector3(
                -0.04f / 0.08f, -0.30f / (AlturaOriginal * Fator),
                0.30f / (LarguraOriginal * Fator));
            var s = macaneta.parent.lossyScale;
            macaneta.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            EditorUtility.SetDirty(macaneta.gameObject);
            Debug.Log("[PORT-FIX] macaneta reposicionada");
        }
    }

    [MenuItem("VR_Cross/Restaurar porta direita grande")]
    public static void Restaurar()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
        foreach (var t in root.GetComponentsInChildren<Transform>(true).ToArray())
        {
            if (t.name != "Porta_02" && !t.name.StartsWith("Porta_02_Marco_")) continue;
            t.localScale = new Vector3(t.localScale.x, AlturaOriginal,
                t.name == "Porta_02" ? LarguraOriginal :
                t.name == "Porta_02_Marco_Topo" ? 1.272f : 0.084f);
            var p = t.position;
            p.y = t.name == "Porta_02_Marco_Topo" ? AlturaOriginal - 0.0336f : AlturaOriginal / 2f;
            p.z = CentroZ + (t.name.EndsWith("_0") ? -0.588f : t.name.EndsWith("_1") ? 0.588f : 0f);
            t.position = p;
        }
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[PORT-FIX] porta direita restaurada ao tamanho original");
    }
}
#endif
