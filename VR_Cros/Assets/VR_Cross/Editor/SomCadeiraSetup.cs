#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRCross;

/// <summary>
/// Coloca o som da cadeira (rodas/motor) na CadeiraC400 da cena.
/// O AudioSource fica em volume 0 e o CadeiraC400Controller sobe o volume
/// suavemente enquanto a cadeira esta andando, ate volumeMaximo (0,16).
/// </summary>
public static class SomCadeiraSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Clip = "Assets/VR_Cross/Audio/Cadeira_Motorizada_Roda_Piso.wav";

    [MenuItem("VR_Cross/Som da cadeira")]
    public static void Run()
    {
        var audio = AssetDatabase.LoadAssetAtPath<AudioClip>(Clip);
        if (audio == null) { Debug.LogError("[SOM] clipe faltando: " + Clip); return; }

        var cena = EditorSceneManager.OpenScene(Cena);
        var cadeira = cena.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "CadeiraC400");
        if (cadeira == null) { Debug.LogError("[SOM] CadeiraC400 nao encontrada"); return; }

        var ctrl = cadeira.GetComponent<CadeiraC400Controller>();
        if (ctrl == null) { Debug.LogError("[SOM] CadeiraC400Controller nao encontrado"); return; }

        var src = cadeira.GetComponent<AudioSource>();
        if (src == null) src = cadeira.gameObject.AddComponent<AudioSource>();
        src.clip = audio;
        src.loop = true;
        src.playOnAwake = true;
        src.spatialBlend = 0f;
        src.volume = 0f;
        EditorUtility.SetDirty(src);

        var so = new SerializedObject(ctrl);
        so.FindProperty("somCadeira").objectReferenceValue = src;
        so.FindProperty("volumeMaximo").floatValue = 0.16f;
        so.FindProperty("velocidadeParaVolumeMaximo").floatValue = 1.2f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ctrl);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[SOM] OK: " + audio.name + " na CadeiraC400, loop, volume parado=0, max=0,16");
    }
}
#endif
