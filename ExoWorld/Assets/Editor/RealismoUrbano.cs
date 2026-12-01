using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Instala os detalhes urbanos que fazem a Paulista parecer real:
/// guarda-corpo da ciclovia, motoboys de entrega, placas, mobiliário CC0.
/// Patch cirúrgico: não reconstrói a cena e não adiciona colisores no corredor.
/// </summary>
public static class RealismoUrbano
{
    private const string Cena = "Assets/Scenes/Fase2_SaoPaulo.unity";
    private const string Root = "Assets/Urban/";
    private const string Modelos = Root + "Models/Urbanismo/";
    private const string CC0 = Root + "Models/CC0/";
    private const string Sinal = Root + "Textures/Sinalizacao/";

    [MenuItem("Tools/EXOWORLD/Instalar detalhes urbanos (ciclovia/motoboys/mobiliario)")]
    public static void Executar()
    {
        var scene = EditorSceneManager.OpenScene(Cena, OpenSceneMode.Single);
        // Importa tudo de uma vez. Reimportar dentro dos loops de instância
        // invalida os PrefabInstances e faz o Unity perder os nomes/transformações.
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var pai = GameObject.Find("DetalhesUrbanos_Paulista");
        if (pai != null) Object.DestroyImmediate(pai);
        pai = new GameObject("DetalhesUrbanos_Paulista");

        var metal = Cor("MetalPintado", new Color(0.30f, 0.32f, 0.35f), 0.65f, 0.45f);
        var vermelho = Cor("VermelhoEntrega", new Color(0.86f, 0.10f, 0.14f), 0.05f, 0.55f);
        var preto = Cor("PretoFosco", new Color(0.035f, 0.038f, 0.045f), 0.05f, 0.18f);
        var cromo = Cor("CromoMotoboy", new Color(0.62f, 0.65f, 0.69f), 0.9f, 0.72f);
        var vidro = Cor("VidroEscuro", new Color(0.05f, 0.09f, 0.14f), 0.25f, 0.92f);
        var pele = Cor("PeleMotoboy", new Color(0.72f, 0.50f, 0.36f), 0f, 0.28f);
        var bag = Textura("BagTermica", Sinal + "Mochila_iFood.png", 0.05f, 0.35f);
        var placa = Textura("PlacaPaulista", Sinal + "Placa_AvenidaPaulista.png", 0f, 0.22f);
        var pare = Textura("PlacaPare", Sinal + "Placa_Pare.png", 0f, 0.22f);

        // --- guarda-corpo da ciclovia (painéis de 2,5 m, postes 4x6 cm) ---
        InstalarModelo(pai, Modelos + "GradeCiclovia.obj", new[] { metal },
                       "Grade_Ciclovia", Vector3.zero, Quaternion.identity, Vector3.one, false);

        // Tela de arame CC0 (Poly Haven) nos trechos centrais, onde o paciente
        // caminha: completa a grade procedural com a malha 5x20 cm real.
        int tela = 0;
        foreach (float x in new[] { -28f, -16f, -4f, 8f, 20f, 32f })
        {
            foreach (float z in new[] { -2.35f, 2.35f })
            {
                tela++;
                InstalarCC0(pai, "modular_chainlink_fence_1k.fbx",
                            "TelaCiclovia_" + tela.ToString("00"),
                            new[] { new Vector3(x, 0.18f, z) }, 0.62f, 0f, true);
            }
        }

        // --- árvores urbanas na calçada ---
        var tronco = Cor("TroncoArvore", new Color(0.28f, 0.22f, 0.17f), 0f, 0.18f);
        var copa = Cor("CopaArvore", new Color(0.19f, 0.36f, 0.17f), 0f, 0.12f);
        float[] arvX = { -120f, -90f, -62f, -36f, 34f, 60f, 92f, 124f };
        for (int i = 0; i < arvX.Length; i++)
        {
            float z = i % 2 == 0 ? -20.6f : 20.6f;
            InstalarModelo(pai, Modelos + "ArvorePaulista.obj", new[] { tronco, copa },
                           "Arvore_Calcada_" + (i + 1).ToString("00"),
                           new Vector3(arvX[i], 0.18f, z), Quaternion.Euler(0f, i * 47f, 0f),
                           Vector3.one * (0.85f + (i % 3) * 0.12f), false);
        }

        // --- pintura de faixa desgastada nos cruzamentos ---
        var faixaDesg = Textura("FaixaPedestreDesgastada", Sinal + "FaixaDesgastada.png", 0f, 0.12f);
        foreach (float x in new[] { -14f, 14f })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "FaixaDesgastada_" + (x < 0 ? "Oeste" : "Leste");
            q.transform.SetParent(pai.transform, false);
            q.transform.position = new Vector3(x, 0.035f, 0f);
            q.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(4.4f, 27f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = faixaDesg;
            Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        // --- motoboys de entrega ---
        string[] nomesMoto = { "borracha", "metal", "vermelho", "preto", "vidro",
                               "pele", "capacete", "viseira", "mochila" };
        Material[] matsMoto =
        {
            preto, cromo, vermelho, preto, vidro, pele,
            vermelho, vidro, bag
        };
        var prefabMoto = AssetDatabase.LoadAssetAtPath<GameObject>(Modelos + "MotoboyIFood.obj");
        if (prefabMoto != null)
        {
            float[] xs = { -150f, -96f, -41f, 18f, 74f, 132f, -123f, -12f, 52f, 160f };
            for (int i = 0; i < xs.Length; i++)
            {
                int sentido = i < 6 ? 1 : -1;
                float z = i < 6 ? -9.6f : 9.6f;
                var inst = Object.Instantiate(prefabMoto) as GameObject;
                if (inst == null) continue;
                inst.transform.SetParent(pai.transform, false);
                inst.transform.position = new Vector3(xs[i], 0f, z);
                inst.transform.rotation = Quaternion.Euler(0f, sentido > 0 ? 270f : 90f, 0f);
                inst.name = "Motoboy_IFood_" + (i + 1).ToString("00");
                var rs = inst.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rs)
                {
                    var m = r.sharedMaterial;
                    string mn = m != null ? m.name.ToLowerInvariant() : "";
                    int idx = -1;
                    for (int k = 0; k < nomesMoto.Length; k++) if (mn.Contains(nomesMoto[k])) { idx = k; break; }
                    if (idx >= 0 && idx < matsMoto.Length) r.sharedMaterial = matsMoto[idx];
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                var mv = inst.AddComponent<MotoboyMover>();
                mv.sentido = sentido;
                mv.velocidade = 5.5f + (i % 4) * 0.7f;
                mv.limiteX = 180f;
                mv.zFaixa = z;
            }
        }

        // --- placas de rua (duas em cada lado do cruzamento) ---
        foreach (var d in new[]
        {
            new { X = -32f, Z = -19.4f, R = 0f, N = "Placa_Paulista_NW" },
            new { X = 32f, Z = 19.4f, R = 180f, N = "Placa_Paulista_SE" },
            new { X = 22f, Z = -19.4f, R = 0f, N = "Placa_Paulista_NE" }
        })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = d.N;
            q.transform.SetParent(pai.transform, false);
            q.transform.position = new Vector3(d.X, 2.9f, d.Z);
            q.transform.rotation = Quaternion.Euler(0f, d.R, 0f);
            q.transform.localScale = new Vector3(3.2f, 1f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = placa;
            Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        // --- mobiliário CC0 do Poly Haven ---
        InstalarCC0(pai, "metal_trash_can_1k.fbx", "Lixeira", new[]
        {
            new Vector3(-26f, 0.25f, -18.2f), new Vector3(26f, 0.25f, 18.2f),
            new Vector3(-58f, 0.25f, 18.2f), new Vector3(58f, 0.25f, -18.2f)
        }, 0.38f, 0f);
        InstalarCC0(pai, "fire_hydrant_1k.fbx", "Hidrante", new[]
        {
            new Vector3(-38f, 0.25f, 18.4f), new Vector3(38f, 0.25f, -18.4f)
        }, 1f, 0f);
        InstalarCC0(pai, "modular_street_seating_1k.fbx", "Banco", new[]
        {
            new Vector3(-44f, 0.25f, -18.4f), new Vector3(44f, 0.25f, 18.4f)
        }, 1f, 0f);
        InstalarCC0(pai, "street_lamp_01_1k.fbx", "PosteLuz", new[]
        {
            new Vector3(-70f, 0f, -18.6f), new Vector3(-20f, 0f, 18.6f),
            new Vector3(20f, 0f, -18.6f), new Vector3(70f, 0f, 18.6f)
        }, 1f, 0f);
        InstalarCC0(pai, "water_manhole_cover_1k.fbx", "Tampao", new[]
        {
            new Vector3(-15f, 0.02f, -7f), new Vector3(15f, 0.02f, 7f)
        }, 1f, 0f);
        InstalarCC0(pai, "utility_box_01_1k.fbx", "CaixaUtilidades", new[]
        {
            new Vector3(-64f, 0.25f, 18.4f), new Vector3(64f, 0.25f, -18.4f)
        }, 1f, 0f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        int total = pai.GetComponentsInChildren<Transform>(true).Length - 1;
        Debug.Log("[URBANO] salvo | objetos=" + total +
                  " | MASP=" + (GameObject.Find("MASP_Real") != null ? "preservado" : "AUSENTE"));
    }

    private static void InstalarModelo(GameObject pai, string path, Material[] mats, string nome,
                                        Vector3 pos, Quaternion rot, Vector3 scale, bool colisor)
    {
        if (!System.IO.File.Exists(path))
        {
            Debug.LogWarning("[URBANO] modelo ausente: " + path);
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[URBANO] prefab nulo: " + path); return; }
        // Cópia simples (não PrefabInstance): nomes, posições e escalas são
        // gravados direto na cena, sem modificações de prefab que se perdem.
        var inst = Object.Instantiate(prefab) as GameObject;
        if (inst == null) return;
        inst.transform.SetParent(pai.transform, false);
        inst.transform.position = pos;
        inst.transform.rotation = rot;
        inst.transform.localScale = scale;
        inst.name = nome;
        var rs = inst.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length && i < mats.Length; i++)
        {
            rs[i].sharedMaterial = mats[i];
            rs[i].shadowCastingMode = ShadowCastingMode.Off;
            rs[i].receiveShadows = false;
        }
        if (!colisor)
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
    }

    private static void InstalarCC0(GameObject pai, string arquivo, string prefixo,
                                     Vector3[] posicoes, float escala, float rotY,
                                     bool nomeExato = false)
    {
        string path = CC0 + arquivo;
        if (!System.IO.File.Exists(path)) { Debug.LogWarning("[URBANO] CC0 ausente: " + arquivo); return; }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[URBANO] CC0 nulo: " + arquivo); return; }
        for (int i = 0; i < posicoes.Length; i++)
        {
            var inst = Object.Instantiate(prefab) as GameObject;
            if (inst == null) continue;
            inst.transform.SetParent(pai.transform, false);
            inst.transform.position = posicoes[i];
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            inst.transform.localScale = Vector3.one * escala;
            inst.name = nomeExato ? prefixo : prefixo + "_" + (i + 1).ToString("00");
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }
    }

    private static Material Cor(string nome, Color cor, float metallic, float smoothness)
    {
        string path = Root + "Materiais/" + nome + ".mat";
        if (!AssetDatabase.IsValidFolder(Root + "Materiais"))
        {
            System.IO.Directory.CreateDirectory(Root + "Materiais");
            AssetDatabase.Refresh();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Textura(string nome, string texPath, float metallic, float smoothness)
    {
        string path = Root + "Materiais/" + nome + ".mat";
        if (!AssetDatabase.IsValidFolder(Root + "Materiais"))
        {
            System.IO.Directory.CreateDirectory(Root + "Materiais");
            AssetDatabase.Refresh();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        foreach (var p in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(p)) m.SetTexture(p, t);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }
}
