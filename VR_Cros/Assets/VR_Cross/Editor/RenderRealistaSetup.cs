#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Melhorias de renderizacao nativas do URP (sem Lux, sem shaders antigos):
/// HDR/FP16, MSAA 4x, render scale leve, luzes adicionais por pixel, sombras
/// suaves, sondas de reflexao com box projection e volume com ACES/bloom leve.
/// Nao cria controles, UI, maos ou movimentacao.
/// </summary>
public static class RenderRealistaSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Pasta = "Assets/VR_Cross/Settings";
    const string Perfil = Pasta + "/Perfil_URP_Realista.asset";
    const string Cubemap = Pasta + "/ReflectionProbe_Corredor.exr";
    const string NomeVolume = "PostFX_Corredor";
    const string NomeProbe = "ReflectionProbe_Corredor";

    [MenuItem("VR_Cross/Render realista (URP)")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[RENDER] URP realista aplicado e cena salva");
    }

    public static void Aplicar(Scene cena)
    {
        // Mantem as luzes quentes ja usadas no corredor; os valores de
        // reflexao/ambiente sao ajustados logo em seguida.
        IluminacaoRealistaSetup.Aplicar(cena);

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) { Debug.LogError("[RENDER] URP asset ativo nao encontrado"); return; }

        var so = new SerializedObject(urp);
        so.FindProperty("m_SupportsHDR").boolValue = true;
        so.FindProperty("m_HDRColorBufferPrecision").intValue = 1; // FP16
        so.FindProperty("m_MSAA").intValue = 4;
        so.FindProperty("m_RenderScale").floatValue = 1.15f;
        so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 1; // PerPixel
        so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 4;
        so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 2048;
        so.FindProperty("m_ShadowDistance").floatValue = 12f;
        so.FindProperty("m_SoftShadowQuality").intValue = 2;
        so.FindProperty("m_ReflectionProbeBlending").boolValue = true;
        so.FindProperty("m_ReflectionProbeBoxProjection").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);

        RenderSettings.ambientIntensity = 1.05f;
        RenderSettings.reflectionIntensity = 0.85f;
        RenderSettings.defaultReflectionResolution = 256;
        RenderSettings.reflectionBounces = 1;
        DynamicGI.UpdateEnvironment();

        AplicarVolume(cena);
        AplicarCamera(cena);
        AplicarProbe(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[RENDER] HDR/FP16 + MSAA4 + renderScale 1,15; luzes por pixel;" +
                  " reflexao 0,85 / 256; volume ACES+bloom; sonda de reflexao bakeada");
    }

    static void AplicarCamera(Scene cena)
    {
        var cam = Resources.FindObjectsOfTypeAll<Camera>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid() && c.CompareTag("MainCamera"));
        if (cam == null) { Debug.LogError("[RENDER] Main Camera nao encontrada"); return; }
        var dados = cam.GetUniversalAdditionalCameraData();
        dados.renderPostProcessing = true;
        dados.renderShadows = true;
        EditorUtility.SetDirty(cam.gameObject);
        EditorUtility.SetDirty(dados);
    }

    static void AplicarVolume(Scene cena)
    {
        if (!AssetDatabase.IsValidFolder(Pasta))
            AssetDatabase.CreateFolder("Assets/VR_Cross", "Settings");

        var perfil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Perfil);
        if (perfil == null)
        {
            perfil = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(perfil, Perfil);
        }
        // VolumeProfile.Add() cria o Component mas NAO o grava como sub-asset.
        // Sem isto o arquivo fica com fileID 0 e os overrides somem ao reabrir.
        perfil.components.RemoveAll(c => c == null);

        var tone = perfil.components.OfType<Tonemapping>().FirstOrDefault();
        if (tone == null)
        {
            tone = perfil.Add<Tonemapping>(true);
            AssetDatabase.AddObjectToAsset(tone, perfil);
        }
        tone.active = true;
        tone.mode.Override(TonemappingMode.ACES);

        var bloom = perfil.components.OfType<Bloom>().FirstOrDefault();
        if (bloom == null)
        {
            bloom = perfil.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, perfil);
        }
        bloom.active = true;
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.25f);
        bloom.scatter.Override(0.55f);

        var cor = perfil.components.OfType<ColorAdjustments>().FirstOrDefault();
        if (cor == null)
        {
            cor = perfil.Add<ColorAdjustments>(true);
            AssetDatabase.AddObjectToAsset(cor, perfil);
        }
        cor.active = true;
        cor.postExposure.Override(0f);
        cor.contrast.Override(4f);
        cor.saturation.Override(2f);

        EditorUtility.SetDirty(perfil);

        var go = Ach(NomeVolume)?.gameObject;
        if (go == null) go = new GameObject(NomeVolume);
        var volume = go.GetComponent<Volume>();
        if (volume == null) volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 0f;
        volume.sharedProfile = perfil;
        volume.enabled = true;
        EditorUtility.SetDirty(go);
        EditorUtility.SetDirty(volume);
    }

    static void AplicarProbe(Scene cena)
    {
        var go = Ach(NomeProbe)?.gameObject;
        if (go == null) go = new GameObject(NomeProbe);
        go.transform.position = new Vector3(0f, 1.35f, 5.5f);

        var probe = go.GetComponent<ReflectionProbe>();
        if (probe == null) probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked;
        probe.size = new Vector3(5.6f, 2.6f, 14.4f);
        probe.resolution = 256;
        probe.boxProjection = true;
        probe.blendDistance = 0f;
        probe.intensity = 0.9f;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;

        Lightmapping.BakeReflectionProbe(probe, Cubemap);
        AssetDatabase.ImportAsset(Cubemap, ImportAssetOptions.ForceSynchronousImport);
        var textura = AssetDatabase.LoadAssetAtPath<Texture>(Cubemap);
        if (textura != null) probe.customBakedTexture = textura;
        EditorUtility.SetDirty(probe);
        EditorUtility.SetDirty(go);
    }

    [MenuItem("VR_Cross/Restaurar render padrao (sem volume/probe)")]
    public static void Restaurar()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            var so = new SerializedObject(urp);
            so.FindProperty("m_SupportsHDR").boolValue = false;
            so.FindProperty("m_HDRColorBufferPrecision").intValue = 0;
            so.FindProperty("m_MSAA").intValue = 4;
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 0;
            so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 1;
            so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 512;
            so.FindProperty("m_ShadowDistance").floatValue = 2.5f;
            so.FindProperty("m_SoftShadowQuality").intValue = 1;
            so.FindProperty("m_ReflectionProbeBlending").boolValue = false;
            so.FindProperty("m_ReflectionProbeBoxProjection").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
        }

        RenderSettings.ambientIntensity = 1.1f;
        RenderSettings.reflectionIntensity = 0.75f;
        RenderSettings.defaultReflectionResolution = 128;
        DynamicGI.UpdateEnvironment();

        var cena = EditorSceneManager.OpenScene(Cena);
        var cam = Resources.FindObjectsOfTypeAll<Camera>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid() && c.CompareTag("MainCamera"));
        if (cam != null)
        {
            var dados = cam.GetUniversalAdditionalCameraData();
            dados.renderPostProcessing = false;
            EditorUtility.SetDirty(cam.gameObject);
        }
        Remover(NomeVolume);
        Remover(NomeProbe);
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(Perfil) != null) AssetDatabase.DeleteAsset(Perfil);
        if (File.Exists(Cubemap) || AssetDatabase.LoadAssetAtPath<Texture>(Cubemap) != null)
            AssetDatabase.DeleteAsset(Cubemap);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[RENDER] render padrao restaurado (volume/probe removidos)");
    }

    static void Remover(string nome)
    {
        var t = Ach(nome);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }

    static Transform Ach(string nome) => Resources.FindObjectsOfTypeAll<Transform>()
        .FirstOrDefault(t => t.name == nome && t.gameObject.scene.IsValid());
}
#endif
