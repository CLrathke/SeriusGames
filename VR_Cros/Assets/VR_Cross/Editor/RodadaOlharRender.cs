#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Rodada completa: FOV humano, pescoco do NPC e render/iluminacao URP.
/// Roda em batchmode; a cena ja deve ter sido salva no Editor antes de fechar.
/// </summary>
public static class RodadaOlharRender
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    [MenuItem("VR_Cross/Rodada olhar + render realista")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);

        // 1) Camera sentada/FOV (90 verticais ~= 120 horizontais em 16:9).
        CameraSentadoSetup.Aplicar(cena);

        // 2) Luzes quentes + HDR/reflexoes/volume/sonda URP (sem Lux).
        RenderRealistaSetup.Aplicar(cena);

        // 3) Pescoco/cabeca do NPC seguindo o olhar, sem tocar na camera.
        NpcOlharPescocoSetup.Aplicar(cena);

        // 4) Reafirma a madeira fosca da porta direita na cena (o prefab ja
        //    estava correto, mas a instancia tinha voltado ao material do pack).
        var madeiraFosca = CorrigirCinzaPorta.MaterialFosco();
        if (madeiraFosca != null)
            foreach (var root in cena.GetRootGameObjects())
                CorrigirCinzaPorta.Aplicar(root.transform, madeiraFosca);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[RODADA] FOV 90 / pescoco olhar / URP realista aplicados");

        // 5) Validacoes (a de 99% agora restaura camera/FOV antes de salvar).
        VerificacaoFinal99.Run();
        VerificacaoOlharRender.Run();
    }
}
#endif
