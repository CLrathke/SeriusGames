#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRCross.Controle;

/// <summary>
/// Aplica o "Configurar Controle Completo" automaticamente quando a cena do
/// corredor esta aberta e ainda nao tem o controle de modos.
///
/// Por que isto existe: o projeto usa Enter Play Mode Options com Reload
/// Domain e Reload Scene desligados. Nesse modo, depender apenas de
/// RuntimeInitializeOnLoadMethod para criar o menu em runtime e fragil.
/// Aqui o objeto ControleModos_Cadeira passa a existir na propria cena, entao
/// o MenuModoControle executa Awake/Start normalmente ao dar Play.
///
/// O script e idempotente: se o gerenciador ja existir, nao faz nada.
/// </summary>
public static class ConfiguracaoAutomaticaControle
{
    private const string CaminhoCenaCorredor = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    [InitializeOnLoadMethod]
    private static void Instalar()
    {
        EditorApplication.delayCall += Garantir;
        EditorSceneManager.sceneOpened += (cena, modo) => Garantir();
    }

    [MenuItem("VR_Cross/Controle/Garantir Controle Na Cena Aberta")]
    public static void Garantir()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || cena.path != CaminhoCenaCorredor) return;

        if (Object.FindAnyObjectByType<GerenciadorModoControle>(FindObjectsInactive.Include) != null)
            return;

        if (Object.FindAnyObjectByType<DirectLocomotion>(FindObjectsInactive.Include) == null)
            return;

        ConfigurarControleCompleto.Run();

        Debug.Log("[CONTROLE] Controle de modos adicionado automaticamente na cena. " +
                  "Confira o objeto ControleModos_Cadeira na Hierarchy, salve com Ctrl+S " +
                  "e de Play. O menu abre na frente da camera (Game view/headset). " +
                  "Tab/Start abre-fecha; 1-4 escolhe o modo.");
    }
}
#endif
