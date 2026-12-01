#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Causa do "meio cinza" na parte de baixo da porta direita: o material
/// Madeira_Porta_HD tem Metallic=1 e Smoothness=1, comportando-se como um
/// espelho que reflete o fundo/cu cinza. Esta rotina cria uma copia fosca
/// (mesma textura de madeira, sem reflexo) e aplica somente a Porta_02 e
/// seus marcos, no prefab e na cena.
/// </summary>
public static class CorrigirCinzaPorta
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Original = "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat";
    const string Fosco = "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_Mate.mat";

    static readonly string[] Nomes =
    {
        "Porta_02", "Porta_02_Marco_Topo",
        "Porta_02_Marco_Lateral_0", "Porta_02_Marco_Lateral_1"
    };

    [MenuItem("VR_Cross/Corrigir cinza da porta direita (madeira fosca)")]
    public static void Run()
    {
        var mate = MaterialFosco();
        if (mate == null) return;

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        Aplicar(conteudo.transform, mate);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects()) Aplicar(root.transform, mate);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[CINZA] porta direita e marcos com madeira fosca (metallic=0, smoothness=0.35)");
    }

    public static Material MaterialFosco()
    {
        var original = AssetDatabase.LoadAssetAtPath<Material>(Original);
        if (original == null)
        {
            Debug.LogError("[CINZA] material original faltando: " + Original);
            return null;
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Fosco);
        if (mat == null)
        {
            mat = new Material(original);
            mat.name = "Madeira_Porta_Mate";
            AssetDatabase.CreateAsset(mat, Fosco);
        }
        mat.shader = original.shader;
        foreach (var prop in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_OcclusionMap" })
            if (original.HasProperty(prop)) mat.SetTexture(prop, original.GetTexture(prop));
        foreach (var prop in new[] { "_BaseColor", "_Color" })
            if (original.HasProperty(prop)) mat.SetColor(prop, original.GetColor(prop));
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.35f);
        mat.SetFloat("_Cull", 2f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static void Aplicar(Transform raiz, Material mate)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true).ToArray())
        {
            if (!Nomes.Contains(t.name)) continue;
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            var mats = r.sharedMaterials.ToArray();
            for (int i = 0; i < mats.Length; i++) mats[i] = mate;
            r.sharedMaterials = mats;
            EditorUtility.SetDirty(t.gameObject);
            Debug.Log("[CINZA] " + t.name + " -> " + mate.name + " (era " +
                      (mats.Length > 0 ? "Madeira_Porta_HD" : "?") + ")");
        }
    }
}
#endif
