#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Aplica o material pronto "Concrete Grey" do VR_Kit ao objeto Teto, tanto no
/// prefab do corredor quanto na cena. Nao altera geometria, posicao ou outros
/// objetos; apenas troca o material do renderer do teto.
/// </summary>
public static class TetoMaterialConcretoSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Concreto = "Assets/VR_Cross/VR_Kit/DemoAssets/Materials/Concrete Grey.mat";
    const string TetoAnterior = "Assets/VR_Cross/Materials/Teto.mat";

    [MenuItem("VR_Cross/Teto com material Concrete Grey")]
    public static void Run()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Concreto);
        if (mat == null) { Debug.LogError("[TETO] material faltando: " + Concreto); return; }

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, mat);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, mat);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[TETO] Concrete Grey aplicado ao teto: " + n + " renderer(s), material=" + mat.name);
    }

    /// <summary>Volta ao material Teto.mat usado antes.</summary>
    [MenuItem("VR_Cross/Restaurar material Teto.mat")]
    public static void Restaurar()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(TetoAnterior);
        if (mat == null) { Debug.LogError("[TETO] material faltando: " + TetoAnterior); return; }

        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        int n = Aplicar(conteudo.transform, mat);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            n += Aplicar(root.transform, mat);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[TETO] material Teto.mat restaurado no teto: " + n + " renderer(s)");
    }

    static int Aplicar(Transform raiz, Material mat)
    {
        int n = 0;
        foreach (var t in new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)))
        {
            if (t.name != "Teto") continue;
            var r = t.GetComponent<Renderer>();
            if (r == null) continue;
            r.sharedMaterial = mat;
            EditorUtility.SetDirty(r);
            n++;
        }
        return n;
    }
}
#endif
