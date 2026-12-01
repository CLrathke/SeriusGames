#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Monta o ambiente externo infinito hiper-realista: céu, sol, chão, pista,
/// colinas no horizonte, partículas atmosféricas e iluminação otimizada para reabilitação.
/// Menu: Tools > Realidade Mista > Criar Ambiente Realista Hiper-realista
/// Coloque este arquivo na pasta "Editor". Saia do modo prefab antes de usar.
/// </summary>
public static class RealisticEnvironmentCreator
{
    private const string Folder = "Assets/Environment";

    private const float GroundSize = 900f;   
    private const float GroundTile = 8f;
    private const int GroundTexSize = 1024;

    private const float TrackLength = 200f;   
    private const float TrackTile = 10f;
    private const int TrackLanes = 7;         
    private const float LaneWidth = 1.22f;    
    private const float LineWidth = 0.05f;
    private const int TrackPixelsPerMeter = 160;

    [MenuItem("Tools/Realidade Mista/Criar Ambiente Realista Hiper-realista")]
    public static void Create()
    {
        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            EditorUtility.DisplayDialog("Ambiente Hiper-realista",
                "Saia do modo de edição de prefab (seta < na Hierarchy) e rode o menu de novo.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "Environment");

        Material groundMat, trackMat, skyMat;
        float trackWidth = TrackLanes * LaneWidth;

        try
        {
            EditorUtility.DisplayProgressBar("Ambiente Hiper-realista", "Gerando textura orgânica do chão...", 0.2f);
            groundMat = BuildGroundMaterial();

            EditorUtility.DisplayProgressBar("Ambiente Hiper-realista", "Gerando textura profissional da pista...", 0.6f);
            trackMat = BuildTrackMaterial(trackWidth);

            skyMat = BuildSkyMaterial();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Camera cam = Camera.main;
        Transform head = cam != null ? cam.transform : null;
        Transform rig = FindRig(head);

        var oldRoot = GameObject.Find("RealisticEnvironment");
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        var oval = GameObject.Find("AthleticsTrack");
        if (oval != null) oval.SetActive(false); 

        var root = new GameObject("RealisticEnvironment");
        Undo.RegisterCreatedObjectUndo(root, "Criar Ambiente Hiper-realista");

        // ---------- Céu, neblina e atmosfera ----------
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.1f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.00055f; // Neblina leve: as montanhas ficam a 250 m da pista
        RenderSettings.fogColor = new Color(0.65f, 0.72f, 0.8f);

        Light sun = FindDirectionalLight();
        if (sun == null)
        {
            var sunGO = new GameObject("Sun");
            sunGO.transform.SetParent(root.transform, false);
            sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        }
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.95f;
        sun.color = new Color(1f, 0.96f, 0.88f); // Tom levemente aquecido de sol da manhã/tarde
        RenderSettings.sun = sun;

        // ---------- Chão infinito ----------
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        ground.transform.SetParent(root.transform, false);
        ground.transform.position = new Vector3(0f, -0.15f, 0f);
        ground.transform.localScale = new Vector3(GroundSize / 10f, 1f, GroundSize / 10f);
        var gr = ground.GetComponent<MeshRenderer>();
        gr.sharedMaterial = groundMat;
        gr.shadowCastingMode = ShadowCastingMode.Off;
        var groundFollow = ground.AddComponent<InfiniteFollow>();
        groundFollow.target = head;
        groundFollow.gridSize = new Vector2(GroundTile, GroundTile);

        // ---------- Pista (em Play Mode vira circuito fechado via LoopTrack) ----------
        var track = GameObject.CreatePrimitive(PrimitiveType.Quad);
        track.name = "InfiniteTrack";
        Object.DestroyImmediate(track.GetComponent<Collider>());
        track.transform.SetParent(root.transform, false);
        track.transform.position = Vector3.zero;
        track.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        track.transform.localScale = new Vector3(TrackLength, trackWidth, 1f);
        var tr = track.GetComponent<MeshRenderer>();
        tr.sharedMaterial = trackMat;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        var trackFollow = track.AddComponent<InfiniteFollow>();
        trackFollow.target = head;
        trackFollow.gridSize = new Vector2(TrackTile, 1f);
        trackFollow.followX = true;
        trackFollow.followZ = false;

        // ---------- Colinas no Horizonte (Sensação de Liberdade) ----------
        BuildHorizonHills(root.transform);

        // ---------- Partículas Atmosféricas (Estímulo Visual / Vida) ----------
        BuildAtmosphericParticles(root.transform, head);

        // ---------- Sistemas de Suporte ----------
        var cycle = root.AddComponent<DayNightCycle>();
        cycle.sun = sun;
        cycle.ApplyLighting();

        var scatter = root.AddComponent<PropScatter>();
        scatter.target = head;
        scatter.corridorHalfWidth = trackWidth * 0.5f + 3f;

        // ---------- Câmera ----------
        if (cam != null)
        {
            Undo.RecordObject(cam, "Camera Skybox");
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 3000f;
            cam.nearClipPlane = 0.1f;

            var bg = cam.GetComponent("ARCameraBackground") as Behaviour;
            if (bg != null)
            {
                Undo.RecordObject(bg, "Desativar passthrough");
                bg.enabled = false;
            }
        }

        var spawner = FindFirst<CoinSpawner>();
        if (spawner != null && rig != null) spawner.floorReference = rig;

        HideSimulationRoom();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        Debug.Log("Mundo hiper-realista gerado com sucesso! Horizonte expandido e partículas ativadas para reabilitação.");
    }

    private static void BuildHorizonHills(Transform parent)
    {
        var hillsGO = new GameObject("HorizonHills");
        hillsGO.transform.SetParent(parent, false);
        
        // Cria um anel de montanhas suaves ao redor para fechar o horizonte com elegância
        int count = 16;
        float radius = 450f; // borda das colinas a ~250 m da pista (raio da esfera = 200 m)
        for (int i = 0; i < count; i++)
        {
            float angle = (i / (float)count) * Mathf.PI * 2f;
            Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, -20f, Mathf.Sin(angle) * radius);
            
            var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hill.name = "Hill_" + i;
            Object.DestroyImmediate(hill.GetComponent<Collider>());
            hill.transform.SetParent(hillsGO.transform, false);
            hill.transform.position = pos;
            hill.transform.localScale = new Vector3(400f, 120f, 400f);

            var mr = hill.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.32f, 0.42f, 0.35f));
            mat.SetFloat("_Smoothness", 0.1f);
            mr.sharedMaterial = mat;
        }
    }

    private static void BuildAtmosphericParticles(Transform parent, Transform headTarget)
    {
        var fxGO = new GameObject("AtmosphericDust");
        fxGO.transform.SetParent(parent, false);
        fxGO.transform.position = new Vector3(0f, 2f, 0f);

        var ps = fxGO.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.startLifetime = 8f;
        main.startSpeed = 0.2f;
        main.startSize = 0.08f;
        main.startColor = new Color(1f, 0.95f, 0.8f, 0.5f);
        main.maxParticles = 300;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 30f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(20f, 5f, 20f);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        renderer.sharedMaterial = mat;
    }

    [MenuItem("Tools/Realidade Mista/Esconder sala de simulação")]
    public static void HideSimulationRoom()
    {
        int layer = LayerMask.NameToLayer("XR Simulation");
        if (layer < 0) return;

        Tools.visibleLayers &= ~(1 << layer);

        Camera cam = Camera.main;
        if (cam != null)
        {
            Undo.RecordObject(cam, "Ocultar sala de simulação");
            cam.cullingMask &= ~(1 << layer);
            EditorUtility.SetDirty(cam);
        }
    }

    private static Material BuildSkyMaterial()
    {
        string path = Folder + "/ProceduralSky.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_SunDisk")) mat.SetFloat("_SunDisk", 2f);
        mat.EnableKeyword("_SUNDISK_HIGH_QUALITY");
        if (mat.HasProperty("_SunSize")) mat.SetFloat("_SunSize", 0.035f);
        if (mat.HasProperty("_AtmosphereThickness")) mat.SetFloat("_AtmosphereThickness", 1.25f);
        if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1.35f);
        if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", new Color(0.45f, 0.52f, 0.58f));

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material BuildGroundMaterial()
    {
        int n = GroundTexSize;
        float[] macro = FractalNoise(n, 4, 3, 11);   
        float[] fine = FractalNoise(n, 64, 4, 23);   

        Color lush = new Color(0.18f, 0.32f, 0.09f);
        Color bright = new Color(0.36f, 0.44f, 0.15f);
        Color dry = new Color(0.48f, 0.44f, 0.22f);

        var albedo = new Color[n * n];
        for (int i = 0; i < albedo.Length; i++)
        {
            Color c = Color.Lerp(lush, bright, Mathf.Clamp01(macro[i] * 1.6f - 0.2f));
            c = Color.Lerp(c, dry, Mathf.Clamp01((macro[i] - 0.58f) * 3.5f));
            c *= Mathf.Lerp(0.75f, 1.2f, fine[i]);
            c.a = 1f;
            albedo[i] = c;
        }

        var normal = HeightToNormal(fine, n, 10f);

        var albedoTex = SaveTexture(Folder + "/GroundAlbedo.png", n, n, albedo, false, 16);
        var normalTex = SaveTexture(Folder + "/GroundNormal.png", n, n, normal, true, 16);

        return MakeLitMaterial(Folder + "/Ground.mat", albedoTex, normalTex,
            new Vector2(GroundSize / GroundTile, GroundSize / GroundTile), 0.04f);
    }

    private static Material BuildTrackMaterial(float trackWidth)
    {
        int w = Mathf.RoundToInt(TrackTile * TrackPixelsPerMeter);
        int h = Mathf.CeilToInt(trackWidth * TrackPixelsPerMeter);
        float px = 1f / TrackPixelsPerMeter;

        const int grainSize = 512;
        float[] grain = FractalNoise(grainSize, 128, 3, 5);
        Color[] grainNormal = HeightToNormal(grain, grainSize, 6f);

        Color tartan = new Color(0.68f, 0.22f, 0.15f);
        Color white = new Color(0.94f, 0.94f, 0.92f);

        var albedo = new Color[w * h];
        var normal = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            float z = (y + 0.5f) * px - trackWidth * 0.5f;

            float laneCoord = (z + trackWidth * 0.5f) / LaneWidth;
            float distToLine = Mathf.Abs(laneCoord - Mathf.Round(laneCoord)) * LaneWidth;
            float line = 1f - Sstep(LineWidth * 0.5f - px, LineWidth * 0.5f + px, distToLine);

            float laneIndex = Mathf.Clamp(Mathf.Floor(laneCoord), 0, TrackLanes - 1);
            float laneCenter = -trackWidth * 0.5f + (laneIndex + 0.5f) * LaneWidth;
            float dz = Mathf.Abs(z - laneCenter);

            for (int x = 0; x < w; x++)
            {
                float wx = (x + 0.5f) * px;
                float dx = Mathf.Min(wx, TrackTile - wx);

                int gi = (y % grainSize) * grainSize + (x % grainSize);
                Color c = tartan * Mathf.Lerp(0.88f, 1.12f, grain[gi]);
                c.a = 1f;

                float mark = (1f - Sstep(0.02f - px, 0.02f + px, dx)) * (1f - Sstep(0.15f - px, 0.15f + px, dz));
                float paint = Mathf.Max(line, mark);
                c = Color.Lerp(c, white * Mathf.Lerp(0.95f, 1.05f, grain[gi]), paint);
                c.a = 1f;

                albedo[y * w + x] = c;
                normal[y * w + x] = grainNormal[gi];
            }
        }

        var albedoTex = SaveTexture(Folder + "/TrackAlbedo.png", w, h, albedo, false, 16);
        var normalTex = SaveTexture(Folder + "/TrackNormal.png", w, h, normal, true, 16);

        return MakeLitMaterial(Folder + "/Track.mat", albedoTex, normalTex,
            new Vector2(TrackLength / TrackTile, 1f), 0.25f);
    }

    private static Material MakeLitMaterial(string path, Texture2D albedo, Texture2D normal, Vector2 tiling, float smoothness)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        foreach (string prop in new[] { "_BaseMap", "_MainTex" })
        {
            if (!mat.HasProperty(prop)) continue;
            mat.SetTexture(prop, albedo);
            mat.SetTextureScale(prop, tiling);
        }

        if (mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static float[] FractalNoise(int size, int baseCells, int octaves, int seed)
    {
        var result = new float[size * size];
        float amp = 1f, total = 0f;
        int cells = baseCells;

        for (int o = 0; o < octaves; o++)
        {
            var rng = new System.Random(seed + o * 101);
            var lattice = new float[cells * cells];
            for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rng.NextDouble();

            for (int y = 0; y < size; y++)
            {
                float fy = (float)y / size * cells;
                int y0 = (int)fy;
                float ty = fy - y0;
                ty = ty * ty * (3f - 2f * ty);
                int y1 = (y0 + 1) % cells;
                y0 %= cells;

                for (int x = 0; x < size; x++)
                {
                    float fx = (float)x / size * cells;
                    int x0 = (int)fx;
                    float tx = fx - x0;
                    tx = tx * tx * (3f - 2f * tx);
                    int x1 = (x0 + 1) % cells;
                    x0 %= cells;

                    float a = lattice[y0 * cells + x0];
                    float b = lattice[y0 * cells + x1];
                    float c = lattice[y1 * cells + x0];
                    float d = lattice[y1 * cells + x1];
                    float v = Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
                    result[y * size + x] += v * amp;
                }
            }

            total += amp;
            amp *= 0.5f;
            cells *= 2;
        }

        for (int i = 0; i < result.Length; i++) result[i] /= total;
        return result;
    }

    private static Color[] HeightToNormal(float[] h, int size, float strength)
    {
        var result = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            int yd = (y - 1 + size) % size;
            int yu = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xl = (x - 1 + size) % size;
                int xr = (x + 1) % size;

                float l = h[y * size + xl];
                float r = h[y * size + xr];
                float d = h[yd * size + x];
                float u = h[yu * size + x];

                Vector3 n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                result[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }
        return result;
    }

    private static Texture2D SaveTexture(string path, int w, int h, Color[] pixels, bool isNormal, int aniso)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, isNormal);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.mipmapEnabled = true;
            importer.anisoLevel = aniso;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static float Sstep(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Transform FindRig(Transform head)
    {
        if (head == null) return null;
        for (Transform t = head; t != null; t = t.parent)
            if (t.name.Contains("XR Origin") || t.name.Contains("XROrigin")) return t;
        return head.root;
    }

    private static Light FindDirectionalLight()
    {
#if UNITY_2023_1_OR_NEWER
        var lights = Object.FindObjectsByType<Light>();
#else
        var lights = Object.FindObjectsOfType<Light>();
#endif
        foreach (var l in lights)
            if (l.type == LightType.Directional) return l;
        return null;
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
