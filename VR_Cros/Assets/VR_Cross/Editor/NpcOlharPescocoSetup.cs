#if UNITY_EDITOR
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRCross;

/// <summary>
/// Liga o componente que faz o pescoco/cabeca do NPC seguirem o olhar da
/// camera. Nao cria controles, nem altera cadeira, pernas, maos ou camera.
/// </summary>
public static class NpcOlharPescocoSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    [MenuItem("VR_Cross/Pescoco do NPC segue o olhar")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
    }

    public static void Aplicar(Scene cena)
    {
        var npc = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == "NPC_Sentado" && t.gameObject.scene.IsValid());
        if (npc == null) { Debug.LogError("[NPC] NPC_Sentado nao encontrado"); return; }

        var cabeca = npc.Find("Visual/npc_csl_00_character_01f_02/Root/Hips/Spine/Spine1/Neck/Head");
        if (cabeca == null || cabeca.parent == null || cabeca.parent.name != "Neck")
        {
            Debug.LogError("[NPC] osso Neck/Head do NPC nao encontrado no caminho curto");
            return;
        }
        var pescoco = cabeca.parent;
        var corpo = npc.parent; // CadeiraC400

        var cam = Resources.FindObjectsOfTypeAll<Camera>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid() && c.CompareTag("MainCamera"));
        if (cam == null)
        {
            var origem = Resources.FindObjectsOfTypeAll<XROrigin>()
                .FirstOrDefault(o => o.gameObject.scene.IsValid());
            cam = origem != null ? origem.Camera : null;
        }

        var comp = npc.GetComponent<NpcOlharPescoco>();
        if (comp == null) comp = npc.gameObject.AddComponent<NpcOlharPescoco>();

        comp.cameraOlhar = cam;
        comp.pescoco = pescoco;
        comp.cabeca = cabeca;
        comp.corpo = corpo != null ? corpo : npc;
        comp.yawMaximo = 32f;
        comp.pitchMaximo = 18f;
        comp.rollMaximo = 3.5f;
        comp.zonaMorta = 1.5f;
        comp.suavizacaoCabeca = 0.10f;
        comp.suavizacaoPescoco = 0.22f;
        comp.pesoPescoco = 0.45f;
        comp.CapturarRepouso();
        comp.enabled = true;

        EditorUtility.SetDirty(comp);
        EditorUtility.SetDirty(npc.gameObject);
        Debug.Log("[NPC] pescoco -> olhar ativo: yaw +-32, pitch +-18, roll +-3.5," +
                  " cabeca 55% / pescoco 45%, tau 0,10/0,22 s");
    }
}
#endif
