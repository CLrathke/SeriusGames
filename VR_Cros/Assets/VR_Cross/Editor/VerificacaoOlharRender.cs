#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRCross;

/// <summary>Validacoes numericas da rodada FOV/pescoco/render realista.</summary>
public static class VerificacaoOlharRender
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Dir = "/Users/christianlang/VR_Cros/Logs/";
    const string Perfil = "Assets/VR_Cross/Settings/Perfil_URP_Realista.asset";

    [MenuItem("VR_Cross/Verificacao olhar + render")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        var linhas = new List<string>();
        int falhas = 0;

        void Check(bool ok, string msg)
        {
            var linha = (ok ? "[OK] " : "[FALHA] ") + msg;
            linhas.Add(linha);
            Debug.Log(linha);
            if (!ok) falhas++;
        }

        var cam = Resources.FindObjectsOfTypeAll<Camera>()
            .First(c => c.gameObject.scene.IsValid() && c.CompareTag("MainCamera"));
        float fov = cam.fieldOfView;
        float fovH = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 16f / 9f) * Mathf.Rad2Deg;
        Check(Mathf.Abs(fov - 90f) < 0.5f,
            "FOV vertical=" + fov.ToString("F1") + " (horizontal 16:9=" + fovH.ToString("F1") + ", alvo ~120)");
        Check(cam.clearFlags == CameraClearFlags.Skybox, "camera com ceu/HDRI de fundo");
        Check(cam.transform.localPosition.magnitude < 0.001f &&
              Quaternion.Angle(cam.transform.localRotation, Quaternion.identity) < 0.5f,
            "camera local zerada (sentada, sem transform de diagnostico)");

        var npc = Ach("NPC_Sentado");
        var comp = npc != null ? npc.GetComponent<NpcOlharPescoco>() : null;
        Check(comp != null && comp.pescoco != null && comp.cabeca != null && comp.corpo != null && comp.cameraOlhar == cam,
            "componente NpcOlharPescoco ligado ao NPC, Neck/Head/Camera/Cadeira");
        Check(comp != null && Mathf.Approximately(comp.yawMaximo, 32f) &&
              Mathf.Approximately(comp.pitchMaximo, 18f) && Mathf.Approximately(comp.pesoPescoco, 0.45f),
            "limites realistas yaw 32 / pitch 18 / cabeca 55% pescoco 45%");

        if (comp != null && comp.pescoco != null && comp.cabeca != null)
        {
            var pRepouso = comp.pescoco.localRotation;
            var cRepouso = comp.cabeca.localRotation;
            var camAntes = cam.transform.rotation;

            // Olhar 25 graus para a direita e 12 para baixo.
            cam.transform.rotation = Quaternion.Euler(12f, 25f, 0f);
            var camDurante = cam.transform.rotation;
            for (int i = 0; i < 8; i++) comp.SimularPasso(0.05f);

            var deltaP = Quaternion.Inverse(pRepouso) * comp.pescoco.localRotation;
            var deltaC = Quaternion.Inverse(cRepouso) * comp.cabeca.localRotation;
            float yawP = Angulo(deltaP.eulerAngles.y);
            float pitchP = Angulo(deltaP.eulerAngles.x);
            float yawC = Angulo(deltaC.eulerAngles.y);
            Check(yawP > 1f && yawP < 17f && pitchP > 0.5f,
                "pescoco girou com o olhar (yaw=" + yawP.ToString("F1") + ", pitch=" + pitchP.ToString("F1") + ")");
            Check(yawC > 2f && yawC < 20f,
                "cabeca girou mais depressa que o pescoco (yaw=" + yawC.ToString("F1") + ")");
            Check(Quaternion.Angle(camDurante, cam.transform.rotation) < 0.01f,
                "simulacao nao alterou a rotacao da camera");

            comp.pescoco.localRotation = pRepouso;
            comp.cabeca.localRotation = cRepouso;
            comp.SimularPasso(0f); // zera os acumuladores sem mover os ossos
            cam.transform.rotation = camAntes;
        }

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Check(urp != null, "URP ativo encontrado");
        if (urp != null)
        {
            var so = new SerializedObject(urp);
            Check(so.FindProperty("m_SupportsHDR").boolValue &&
                  so.FindProperty("m_HDRColorBufferPrecision").intValue == 1,
                "HDR ativo com buffer FP16");
            Check(so.FindProperty("m_MSAA").intValue == 4 &&
                  so.FindProperty("m_RenderScale").floatValue >= 1.1f,
                "MSAA 4x e render scale=" + so.FindProperty("m_RenderScale").floatValue.ToString("F2"));
            Check(so.FindProperty("m_AdditionalLightsRenderingMode").intValue == 1 &&
                  so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue == 4,
                "luzes adicionais por pixel (4 por objeto)");
            Check(so.FindProperty("m_ShadowDistance").floatValue >= 10f &&
                  so.FindProperty("m_SoftShadowQuality").intValue == 2,
                "sombras suaves ate " + so.FindProperty("m_ShadowDistance").floatValue.ToString("F0") + " m");
            Check(so.FindProperty("m_ReflectionProbeBoxProjection").boolValue &&
                  RenderSettings.reflectionIntensity >= 0.8f,
                "box projection e reflexao=" + RenderSettings.reflectionIntensity.ToString("F2"));
        }

        var perfil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Perfil);
        var volume = Ach("PostFX_Corredor")?.GetComponent<Volume>();
        var dados = cam.GetUniversalAdditionalCameraData();
        Check(volume != null && volume.isGlobal && volume.sharedProfile == perfil && perfil != null,
            "Volume global com perfil URP realista");
        Check(dados != null && dados.renderPostProcessing, "camera com post-processamento ativo");
        Check(perfil != null && perfil.components.OfType<Tonemapping>().Any(t => t.mode.value == TonemappingMode.ACES),
            "tonemapping ACES filmico");
        Check(perfil != null && perfil.components.OfType<Bloom>().Any(b => b.intensity.value > 0f),
            "bloom suave nas luminarias emissivas");

        var probe = Ach("ReflectionProbe_Corredor")?.GetComponent<ReflectionProbe>();
        Check(probe != null && probe.mode == ReflectionProbeMode.Baked && probe.customBakedTexture != null,
            "sonda de reflexao bakeada com cubemap local");

        var loc = Resources.FindObjectsOfTypeAll<DirectLocomotion>()
            .FirstOrDefault(l => l.gameObject.scene.IsValid());
        var cadeiraCtrl = Resources.FindObjectsOfTypeAll<CadeiraC400Controller>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid());
        Check(loc != null && cadeiraCtrl != null, "DirectLocomotion e CadeiraC400Controller presentes");
        Check(cadeiraCtrl != null && cadeiraCtrl.girarComOlhar,
            "giro da cadeira pelo olhar continua ativo (inedito)");

        if (loc != null && loc.rig != null)
        {
            var pos = loc.rig.position;
            var frenteBase = Vector3.ProjectOnPlane(loc.head != null ? loc.head.forward : Vector3.forward, Vector3.up).normalized;
            var yaw = cadeiraCtrl != null ? cadeiraCtrl.transform.localEulerAngles.y : 0f;

            loc.MoveWithInput(new Vector2(1f, 0f), 0.1f);
            float lateral = Vector3.ProjectOnPlane(loc.rig.position - pos, Vector3.up).magnitude;
            loc.rig.position = pos;
            Check(lateral < 0.001f,
                "eixo X/A/D nao deslocam a cadeira (" + lateral.ToString("F4") + " m)");

            loc.MoveWithInput(new Vector2(0f, 1f), 0.1f);
            float frente = Vector3.Dot(loc.rig.position - pos, frenteBase);
            loc.rig.position = pos;
            Check(frente > 0.01f, "frente/trás continua funcionando (" + frente.ToString("F3") + " m)");

            loc.MoveWithInput(new Vector2(1f, 1f), 0.1f);
            float diagonal = Vector3.Dot(loc.rig.position - pos, frenteBase);
            float diagLateral = Vector3.ProjectOnPlane(loc.rig.position - pos, frenteBase).magnitude;
            loc.rig.position = pos;
            Check(Mathf.Abs(diagonal - frente) < 0.002f && diagLateral < 0.001f,
                "diagonal vira somente frente (" + diagonal.ToString("F3") + " m, lateral " +
                diagLateral.ToString("F4") + ")");

            float yawDepois = cadeiraCtrl != null ? cadeiraCtrl.transform.localEulerAngles.y : yaw;
            Check(Mathf.Abs(Mathf.DeltaAngle(yaw, yawDepois)) < 0.01f,
                "mover nao altera o giro da cadeira");
        }

        linhas.Add(falhas == 0 ? "[VERIFICACAO] 100% OK: nenhuma falha" :
                   "[VERIFICACAO] " + falhas + " falha(s)");
        File.WriteAllLines(Dir + "verificacao_realismo.log", linhas);
    }

    static float Angulo(float a) => a > 180f ? a - 360f : a;

    static Transform Ach(string nome) => Resources.FindObjectsOfTypeAll<Transform>()
        .FirstOrDefault(t => t.name == nome && t.gameObject.scene.IsValid());
}
#endif
