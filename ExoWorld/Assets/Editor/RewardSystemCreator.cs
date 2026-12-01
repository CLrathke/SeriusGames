#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gera os efeitos de partículas (faíscas douradas, explosão de bônus, confete), o HUD de nível/combo
/// e liga tudo ao CoinSystem.
/// Menu: Tools > Realidade Mista > Criar Sistema de Recompensas
/// Pré-requisito: sons em Assets/Audio/Reward/ e o CoinSystem já criado na cena.
/// Coloque este arquivo na pasta "Editor".
/// </summary>
public static class RewardSystemCreator
{
    private const string AudioFolder = "Assets/Audio/Reward";
    private const string Folder = "Assets/Reward";

    [MenuItem("Tools/Realidade Mista/Criar Sistema de Recompensas")]
    public static void Create()
    {
        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            EditorUtility.DisplayDialog("Recompensas",
                "Saia do modo de edição de prefab (seta < na Hierarchy) e rode o menu de novo.", "OK");
            return;
        }

        var spawner = FindFirst<CoinSpawner>();
        if (spawner == null)
        {
            EditorUtility.DisplayDialog("Recompensas",
                "Crie antes o sistema de moedas: Tools > Realidade Mista > Criar Sistema de Moedas na Cena.", "OK");
            return;
        }

        EnsureFolder("Assets", "Reward");
        EnsureFolder(Folder, "FX");

        // ---------- Sons ----------
        var missing = new List<string>();
        AudioClip coin = LoadClip("coin_pickup.wav", missing);
        AudioClip bonus = LoadClip("bonus_pickup.wav", missing);
        AudioClip milestone = LoadClip("milestone_fanfare.wav", missing);
        AudioClip record = LoadClip("record_fanfare.wav", missing);
        AudioClip shimmer = LoadClip("coin_shimmer_loop.wav", missing);

        // ---------- Partículas ----------
        Texture2D softCircle = BuildSoftCircle();
        Material additive = MakeParticleMaterial(Folder + "/FX/ParticleAdditive.mat", softCircle, true);
        Material alphaBlend = MakeParticleMaterial(Folder + "/FX/ParticleConfetti.mat", null, false);

        GameObject coinFx = BuildBurst(Folder + "/FX/FX_CoinBurst.prefab", additive,
            new Color(1f, 0.85f, 0.3f), new Color(1f, 0.6f, 0.1f),
            count: 28, size: 0.045f, speedMin: 0.8f, speedMax: 2f, life: 0.7f, radius: 0.04f, gravity: 0.4f, extra: null);

        GameObject bonusFx = BuildBurst(Folder + "/FX/FX_BonusBurst.prefab", additive,
            new Color(0.4f, 0.95f, 1f), new Color(0.9f, 0.5f, 1f),
            count: 55, size: 0.05f, speedMin: 1.2f, speedMax: 3f, life: 0.9f, radius: 0.05f, gravity: 0.2f, extra: null);

        GameObject confettiFx = BuildBurst(Folder + "/FX/FX_Confetti.prefab", alphaBlend,
            Color.white, Color.white,
            count: 90, size: 0.045f, speedMin: 2f, speedMax: 4f, life: 2.5f, radius: 0.1f, gravity: 0.6f,
            extra: ConfigureConfetti);

        // ---------- Sistema de recompensas ----------
        var rs = spawner.GetComponent<RewardSystem>();
        if (rs == null) rs = Undo.AddComponent<RewardSystem>(spawner.gameObject);

        Camera cam = Camera.main;
        Transform head = cam != null ? cam.transform : null;

        rs.spawner = spawner;
        rs.head = head;
        rs.coinClip = coin;
        rs.bonusClip = bonus;
        rs.milestoneClip = milestone;
        rs.recordClip = record;
        rs.shimmerClip = shimmer;
        rs.coinBurstFx = coinFx;
        rs.bonusBurstFx = bonusFx;
        rs.confettiFx = confettiFx;
        EditorUtility.SetDirty(rs);

        EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
        Selection.activeGameObject = spawner.gameObject;

        if (missing.Count > 0)
            Debug.LogWarning("Recompensas criadas, mas faltam sons em " + AudioFolder + ": " + string.Join(", ", missing) +
                             ". Copie os .wav para essa pasta e rode o menu de novo.");
        else
            Debug.Log("Sistema de recompensas criado e ligado ao CoinSystem.");
    }

    // ================= Partículas =================

    private delegate void ParticleTweak(ParticleSystem ps);

    private static GameObject BuildBurst(string path, Material mat, Color c1, Color c2,
        int count, float size, float speedMin, float speedMax, float life, float radius, float gravity,
        ParticleTweak extra)
    {
        var go = new GameObject(Path.GetFileNameWithoutExtension(path));
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // emissão "para cima" (usado pelo confete)

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.maxParticles = 200;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;

        // Some suavemente e encolhe no fim
        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = fade;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        extra?.Invoke(ps);

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static void ConfigureConfetti(ParticleSystem ps)
    {
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.15f;

        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        var colors = new Gradient();
        colors.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.25f, 0.3f), 0f),
                new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.25f),
                new GradientColorKey(new Color(0.3f, 0.9f, 0.4f), 0.5f),
                new GradientColorKey(new Color(0.3f, 0.6f, 1f), 0.75f),
                new GradientColorKey(new Color(0.9f, 0.4f, 1f), 1f),
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
    }

    private static Texture2D BuildSoftCircle()
    {
        string path = Folder + "/SoftCircle.png";
        const int n = 64;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }

        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================= Materiais =================

    private static Material MakeParticleMaterial(string path, Texture2D tex, bool additive)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Mobile/Particles/Additive");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);

        // Transparente (aditivo para brilho, alpha para confete)
        if (mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster", false);
        }

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ================= Utilidades =================

    private static AudioClip LoadClip(string file, List<string> missing)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/" + file);
        if (clip == null) missing.Add(file);
        return clip;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            AssetDatabase.CreateFolder(parent, name);
    }

    private static T FindFirst<T>() where T : Object
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindAnyObjectByType<T>();
#else
        return Object.FindObjectOfType<T>();
#endif
    }
}
#endif
