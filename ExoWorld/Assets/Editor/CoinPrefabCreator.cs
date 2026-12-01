#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cria o prefab da moeda em Assets/Coin/Coin.prefab
/// Menu: Tools > Realidade Mista > Criar Prefab de Moeda
/// Coloque este arquivo dentro de uma pasta chamada "Editor".
/// </summary>
public static class CoinPrefabCreator
{
    private const string Folder = "Assets/Coin";
    private const string MaterialPath = Folder + "/CoinGold.mat";
    private const string PrefabPath = Folder + "/Coin.prefab";

    [MenuItem("Tools/Realidade Mista/Criar Prefab de Moeda")]
    public static void CreateCoinPrefab()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "Coin");

        Material mat = CreateGoldMaterial();

        // Raiz: trigger + rigidbody cinemático (necessário para o trigger funcionar com mãos/cabeça)
        GameObject root = new GameObject("Coin");

        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // Trigger maior que a moeda visual (20 cm) para facilitar a coleta em MR
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.1f;

        var audio = root.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f; // som 3D

        // Pivô que gira/flutua
        GameObject pivot = new GameObject("Visual");
        pivot.transform.SetParent(root.transform, false);

        // Disco da moeda: cilindro deitado (eixo ao longo de X), ~8 cm de diâmetro e 1 cm de espessura
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Disc";
        disc.transform.SetParent(pivot.transform, false);
        disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        disc.transform.localScale = new Vector3(0.08f, 0.005f, 0.08f); // cilindro padrão tem altura 2 => 1 cm
        Object.DestroyImmediate(disc.GetComponent<Collider>()); // o collider fica só na raiz
        disc.GetComponent<MeshRenderer>().sharedMaterial = mat;

        var coin = root.AddComponent<Coin>();
        coin.visual = pivot.transform;

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log("Prefab da moeda criado em " + PrefabPath);
    }

    private static Material CreateGoldMaterial()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (existing != null) return existing;

        // Detecta URP (padrão no Quest/MR) ou usa o Standard
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = new Material(shader);
        Color gold = new Color(1f, 0.78f, 0.2f);

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", gold);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", gold);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.8f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.8f);

        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }
}
#endif
