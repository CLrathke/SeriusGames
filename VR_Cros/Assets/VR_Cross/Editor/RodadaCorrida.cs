#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Rodada completa do game da cadeira ate o cone. A cena ja deve ter sido
/// salva no Editor antes de fechar para o batchmode (o cone foi colocado pelo
/// usuario na cena).
/// </summary>
public static class RodadaCorrida
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    [MenuItem("VR_Cross/Rodada corrida ate o cone")]
    public static void Run()
    {
        // 0) Remove duplicados deixados por rodadas antigas (Corredor, folha,
        //    interfone e paineis de resultado). Sem isso as verificacoes leem
        //    a primeira copia e falham mesmo com o conteudo correto.
        LimpezaDuplicadosCena.Run();

        // 1) Cone centralizado a 6 m, textura/cor URP, faixa, menu e cronometro.
        CorridaSetup.Run();

        // 2) Nao regredir o que ja estava pronto.
        VerificacaoFinal99.Run();
        VerificacaoOlharRender.Run();
        VerificacaoParedeInterfone.Run();

        // 3) Validacoes da corrida (inclui simulacao com backup dos tempos).
        VerificacaoCorrida.Run();

        // 4) Faixa guia continua: geometria, folga do cone e metrica de controle.
        VerificacaoFaixaControle.Run();

        var cena = EditorSceneManager.OpenScene(Cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[RODADA] corrida aplicada e cena salva");
    }
}
#endif
