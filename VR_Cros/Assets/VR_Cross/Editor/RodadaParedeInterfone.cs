#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Rodada: janela unica na parede direita perto do pilar, folha branca presa
/// na porta direita e interfone cinza na entrada da Porta_01.
/// A cena ja deve ter sido salva no Editor antes de fechar para o batchmode.
/// </summary>
public static class RodadaParedeInterfone
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    [MenuItem("VR_Cross/Rodada parede direita + folha + interfone")]
    public static void Run()
    {
        // 1) Remove Janela_04 e refaz o vao da parede direita para um unico
        //    vao (Janela_02, z=6,30, junto ao Pilar_Direito z=8,00).
        JanelasCorredorSetup.Run();

        // 2) Recria a folha branca como filha de Porta_02 e coloca o interfone.
        FolhaBrancaInterfoneSetup.Run();

        // 3) JanelasCorredorSetup nao mexe na madeira; reafirma o material fosco
        //    da porta direita para nao voltar ao cinza espelhado.
        var cena = EditorSceneManager.OpenScene(Cena);
        var madeira = CorrigirCinzaPorta.MaterialFosco();
        if (madeira != null)
            foreach (var root in cena.GetRootGameObjects())
                CorrigirCinzaPorta.Aplicar(root.transform, madeira);

        // 3b) Regrava o perfil do volume como sub-assets (corrige o bug em que
        //     ACES/bloom funcionavam só na sessão que criou o perfil).
        RenderRealistaSetup.Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        // 4) Validacoes. A verificacao 99 restaura FOV/camera antes de salvar.
        VerificacaoFinal99.Run();
        VerificacaoOlharRender.Run();
        VerificacaoParedeInterfone.Run();

        Debug.Log("[RODADA] janela unica junto ao pilar, folha branca presa e interfone aplicados");
    }
}
#endif
