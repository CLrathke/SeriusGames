#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Monta o sistema completo de moedas na cena atual.
/// Menu: Tools > Realidade Mista > Criar Sistema de Moedas na Cena
/// Coloque este arquivo na pasta "Editor", junto de CoinPrefabCreator.cs.
/// </summary>
public static class CoinSystemCreator
{
    private const string Folder = "Assets/Coin";
    private const string PrefabPath = Folder + "/Coin.prefab";

    [MenuItem("Tools/Realidade Mista/Criar Sistema de Moedas na Cena")]
    public static void CreateSystem()
    {
        // Garante que o prefab da moeda exista
        var prefabGO = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefabGO == null)
        {
            CoinPrefabCreator.CreateCoinPrefab();
            prefabGO = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

#if UNITY_2023_1_OR_NEWER
        var existing = Object.FindAnyObjectByType<CoinSpawner>();
#else
        var existing = Object.FindObjectOfType<CoinSpawner>();
#endif
        if (existing != null)
        {
            Debug.LogWarning("Já existe um CoinSpawner na cena.");
            Selection.activeObject = existing.gameObject;
            return;
        }

        Camera cam = Camera.main;
        Transform head = cam != null ? cam.transform : null;

        var root = new GameObject("CoinSystem");
        Undo.RegisterCreatedObjectUndo(root, "Criar Sistema de Moedas");

        // Spawner
        var spawner = root.AddComponent<CoinSpawner>();
        spawner.coinPrefab = prefabGO.GetComponent<Coin>();
        spawner.head = head;

        Selection.activeGameObject = root;

        if (head == null)
            Debug.LogWarning("Nenhuma Main Camera encontrada. Arraste a câmera do XR Origin para os campos 'Head'.");

        Debug.Log("Sistema de moedas criado. Ajuste o 'Floor Reference' e o 'Obstacle Mask' no CoinSpawner.");
    }

}
#endif
