#if UNITY_EDITOR
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ajusta a primeira pessoa da cadeira: camera um pouco mais baixa e recuada
/// para que o usuario veja mais do assento/apoios de braco. Continua a frente
/// da malha da cabeca (sem clipping) e sem balanco. Atualiza tambem a posicao
/// serializada do Camera Offset para que o editor mostre o mesmo enquadramento
/// do modo de jogo.
/// </summary>
public static class CameraSentadoSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    // Recuo de 2 cm em relacao ao estado anterior (0,16 -> 0,14). A malha do
    // cabelo termina em z~0,328 e a camera fica em z~0,33: fora da cabeca.
    const float DistanciaFrenteOlhos = 0.14f;
    // Desce 12 cm (0,04 -> -0,08) para aparecer mais da cadeira no campo visual.
    const float AlturaSobreOlhos = -0.08f;

    // Campo de visao humano: ~120 graus horizontais em 16:9 equivalem a
    // 90 graus verticais. Em VR o HMD sobrepoe a projecao; isto vale para o
    // editor/simulador e como valor inicial da camera.
    const float FovVertical = 90f;

    [MenuItem("VR_Cross/Camera sentada (mais baixa e recuada)")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[CAM] camera sentada: recuo " + DistanciaFrenteOlhos.ToString("F2") +
                  " m, altura sobre olhos " + AlturaSobreOlhos.ToString("F2") + " m");
    }

    public static void Aplicar(Scene cena)
    {
        var fix = UnityEngine.Object.FindFirstObjectByType<CameraHeightFix>();
        if (fix == null) { Debug.LogError("[CAM] CameraHeightFix nao encontrado"); return; }

        fix.distanciaFrenteOlhos = DistanciaFrenteOlhos;
        fix.alturaSobreOlhos = AlturaSobreOlhos;
        fix.eyeHeight = 1.00f;          // fallback sem cadeira
        fix.recuoCamera = 0.95f;        // fallback sem olhos
        fix.alturaSobreCadeira = 1.42f; // fallback sem olhos
        fix.walkBob = false;
        fix.bobVertical = 0f;
        fix.bobLateral = 0f;
        fix.bobRoll = 0f;
        EditorUtility.SetDirty(fix);

        var origin = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
        if (origin != null && origin.Camera != null)
        {
            origin.Camera.fieldOfView = FovVertical;
            EditorUtility.SetDirty(origin.Camera.gameObject);
        }
        if (origin == null || fix.olhos == null || fix.cadeira == null) return;

        Vector3 frente = fix.cadeira.forward;
        frente.y = 0f;
        if (frente.sqrMagnitude < 0.000001f) frente = Vector3.forward;
        var ponto = fix.olhos.position + frente.normalized * DistanciaFrenteOlhos
                    + Vector3.up * AlturaSobreOlhos;

        var offset = origin.CameraFloorOffsetObject;
        if (offset != null)
        {
            offset.transform.position = ponto;
            offset.transform.localRotation = Quaternion.identity;
            EditorUtility.SetDirty(offset.transform.gameObject);
        }
        var cam = origin.Camera;
        if (cam != null)
        {
            // A rotacao em jogo vem do TrackedPoseDriver; o editor nao pode
            // herdar a rotacao de diagnostico deixada por capturas/verificacoes.
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            EditorUtility.SetDirty(cam.transform.gameObject);
        }
        Debug.Log("[CAM] camera em " + ponto.ToString("F3") +
                  " FOV=" + FovVertical.ToString("F0") + " graus verticais (~120 horizontais em 16:9)" +
                  " (em VR o HMD controla a projecao)");
    }
}
#endif
