#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Aplica nas duas portas laterais o material PBR usado hoje (texturas
/// BarnDoor_04 com a cor de madeira anterior), com normal, AO e acabamento.
/// Substitui o OakDark simples usado antes.
/// </summary>
public static class PortaMaterialEscuroSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Material = "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat";

    [MenuItem("VR_Cross/Portas material atual (BarnDoor_04)")]
    public static void Run()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Material);
        if (mat == null) { Debug.LogError("[COR] material faltando: " + Material); return; }

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, mat);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        var corredor = cena.GetRootGameObjects()
            .Select(g => g.transform).FirstOrDefault(t => t.name == "Corredor");
        if (corredor != null) n += Aplicar(corredor, mat);
        else Debug.LogError("[COR] Corredor nao encontrado na cena");
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[COR] OK: " + n + " renderers em " + mat.name +
                  " (BarnDoor_04 nas duas portas)");
    }

    public static int Aplicar(Transform raiz, Material mat)
    {
        int n = 0;
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
        {
            bool porta = t.name == "Porta_01" || t.name == "Porta_01_Folha_Direita" || t.name == "Porta_02" ||
                         t.name.StartsWith("Porta_01_Marco_", System.StringComparison.Ordinal) ||
                         t.name.StartsWith("Porta_02_Marco_", System.StringComparison.Ordinal);
            if (!porta) continue;

            var r = t.GetComponent<MeshRenderer>();
            if (r == null) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(r);
            n++;
        }
        return n;
    }
}
#endif
