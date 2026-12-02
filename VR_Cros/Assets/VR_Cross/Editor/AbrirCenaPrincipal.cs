#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// O batchmode pode encerrar com o LastSceneManagerSetup vazio; ao abrir o
/// Editor depois, a Hierarchy fica sem nenhuma cena (parece que "sumiu tudo").
/// Este script restaura a cena principal automaticamente nesse caso.
///
/// Roda no maximo uma vez por sessao do Editor, ignora batchmode e nunca
/// descarta uma cena aberta com alteracoes nao salvas.
/// </summary>
[InitializeOnLoad]
public static class AbrirCenaPrincipal
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Chave = "VR_Cros_CenaPrincipalVerificada";

    static AbrirCenaPrincipal()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += Verificar;
    }

    static void Verificar()
    {
        if (SessionState.GetBool(Chave, false)) return;
        SessionState.SetBool(Chave, true);

        var ativa = SceneManager.GetActiveScene();
        if (ativa.IsValid() && !string.IsNullOrEmpty(ativa.path)) return;
        if (ativa.IsValid() && ativa.isDirty) return; // nao descarta trabalho nao salvo
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Cena) == null) return;

        EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
        Debug.Log("[CENA] cena principal restaurada automaticamente");
    }
}
#endif
