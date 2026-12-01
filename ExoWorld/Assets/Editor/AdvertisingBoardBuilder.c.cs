#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Cria painéis publicitários horizontais (LED e Tecido/Lona) com colisores físicos integrados
/// para servirem como barreiras de delimitação e elementos visuais na pista de reabilitação.
/// Menu: Tools > Realidade Mista > Criar Painéis Publicitários (Barreiras)
/// </summary>
public static class AdvertisingBoardBuilder
{
    [MenuItem("Tools/Realidade Mista/Criar Painéis Publicitários (Barreiras)")]
    public static void CreateBoards()
    {
        var root = new GameObject("AdvertisingBarriers_Root");
        Undo.RegisterCreatedObjectUndo(root, "Criar Painéis Publicitários");

        // 1. Criar Versão LED (Painel Luminoso/Emissor)
        CreateBoard(root.transform, "LED_Billboard_Horizontal", new Vector3(-2f, 0f, 5f), new Vector3(5f, 1.2f, 0.25f), true);

        // 2. Criar Versão Tecido/Lona (Painel Fosco com Estrutura)
        CreateBoard(root.transform, "Fabric_Billboard_Horizontal", new Vector3(3f, 0f, 5f), new Vector3(5f, 1.0f, 0.2f), false);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        Debug.Log("[AdvertisingBoardBuilder] Painéis publicitários criados com sucesso na cena!");
        EditorUtility.DisplayDialog("Sucesso", "Painéis publicitários (LED e Tecido) criados com sucesso!\n\nEles já possuem Box Colliders ativos para atuar como barreiras físicas de contenção.", "OK");
    }

    private static GameObject CreateBoard(Transform parent, string name, Vector3 localPos, Vector3 scale, bool isLED)
    {
        var boardGroup = new GameObject(name);
        boardGroup.transform.SetParent(parent, false);
        boardGroup.transform.localPosition = localPos;

        // Painel Principal (Mesh + Collider para barreira física)
        var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = "AdPanel_Mesh";
        panel.transform.SetParent(boardGroup.transform, false);
        panel.transform.localPosition = new Vector3(0f, scale.y * 0.5f, 0f);
        panel.transform.localScale = scale;

        // Configurar Material URP compatível
        var renderer = panel.GetComponent<MeshRenderer>();
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        
        if (isLED)
        {
            mat.name = "LED_Ad_Mat";
            mat.SetColor("_BaseColor", Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.cyan * 2.5f); // Brilho LED ajustável
            mat.SetFloat("_Smoothness", 0.9f);
        }
        else
        {
            mat.name = "Fabric_Ad_Mat";
            mat.SetColor("_BaseColor", new Color(0.9f, 0.9f, 0.9f));
            mat.SetFloat("_Smoothness", 0.15f); // Acabamento fosco tipo lona/tecido
        }
        renderer.sharedMaterial = mat;

        // Hastes de suporte metálicas nas extremidades (dando realismo de placa de pista)
        CreateSupportPost(boardGroup.transform, new Vector3(-scale.x * 0.46f, scale.y * 0.5f, 0f), scale.y);
        CreateSupportPost(boardGroup.transform, new Vector3(scale.x * 0.46f, scale.y * 0.5f, 0f), scale.y);

        return boardGroup;
    }

    private static void CreateSupportPost(Transform parent, Vector3 localPos, float height)
    {
        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "SupportPost";
        post.transform.SetParent(parent, false);
        post.transform.localPosition = localPos;
        post.transform.localScale = new Vector3(0.08f, height * 0.5f, 0.08f);

        var renderer = post.GetComponent<MeshRenderer>();
        Material metalMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        metalMat.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.28f));
        metalMat.SetFloat("_Metallic", 0.85f);
        metalMat.SetFloat("_Smoothness", 0.5f);
        renderer.sharedMaterial = metalMat;
    }
}
#endif