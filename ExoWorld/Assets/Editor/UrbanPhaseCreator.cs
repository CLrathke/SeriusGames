using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Nuggets10.PedestrianSystem;

/// <summary>
/// Gera a Fase 2 do EXOWORLD XR: travessia urbana inspirada em São Paulo.
/// Copia a SampleScene (preservando XR, menu, moedas, pássaros e iluminação)
/// e substitui somente o ambiente natural por uma cidade procedural.
/// </summary>
public static class UrbanPhaseCreator
{
    private const string CenaFase1 = "Assets/Scenes/SampleScene.unity";
    private const string CenaFase2 = "Assets/Scenes/Fase2_SaoPaulo.unity";
    private const string Pasta = "Assets/Urban";
    private const string AudioPaulista = "Assets/Audio/Ambience/Avenida_Paulista_Ambiente.mp3";

    // Pedestres: Pedestrian Navigation System + NPCs casuais com animações
    // Humanoid retargetadas do pacote "Kevin Iglesias - Human Animations".
    private const string NpcPasta = "Assets/npc_casual_set_00/Prefabs/";
    private const string AnimPasta = "Assets/Kevin Iglesias/Human Animations/Animations/";
    private const string IdleMasc = AnimPasta + "Male/Idles/HumanM@Idle01.fbx";
    private const string WalkMasc = AnimPasta + "Male/Movement/Walk/HumanM@Walk01_Forward.fbx";
    private const string IdleFem = AnimPasta + "Female/Idles/HumanF@Idle01.fbx";
    private const string WalkFem = AnimPasta + "Female/Movement/Walk/HumanF@Walk01_Forward.fbx";
    private const string ControllerMasc = Pasta + "/Animators/PedestreMasculino.controller";
    private const string ControllerFem = Pasta + "/Animators/PedestreFeminino.controller";
    private const string PrefixoPedestre = Pasta + "/Prefabs/PedestreCasual_";
    private const string ParametroCaminhada = "Caminhando";

    private const int LayerTrack = 6;   // piso / faixa (raycast das moedas)
    private const int LayerRamp = 8;    // todo o piso caminhável (RampGroundFollow)
    private const int LayerObstacle = 9;

    // Seção real da Avenida Paulista (CET/Prefeitura): 3 faixas de 2,8 m +
    // 1 faixa de ônibus de 3,3 m por sentido + canteiro central de 4 m.
    private const float MeiaPista = 13.7f;      // 27,4 m entre meio-fios
    private const float LarguraCanteiro = 4f;   // ciclovia bidirecional
    private const float AlturaCanteiro = 0.18f; // 18 cm acima das pistas

    // Cidade distante: preenche um circulo de 5 km em volta da avenida.
    private const float RaioCidade = 5000f;
    private const float MeioCorredor = 48f;     // avenue + calcada + recuo dos predios
    private const float TamanhoChunk = 1000f;   // agrupa predios para poupar draw calls

    [MenuItem("Tools/EXOWORLD/Criar Fase 2 - São Paulo")]
    public static void Criar()
    {
        Debug.Log("=== FASE 2: CIDADE DE SAO PAULO ===");

        // 1) A Fase 1 também precisa do botão de alternância.
        var s1 = EditorSceneManager.OpenScene(CenaFase1, OpenSceneMode.Single);
        AdicionarBotaoFase(s1);
        ConfigurarSimuladorXR(s1);
        EditorSceneManager.SaveScene(s1);

        // 2) Copiar a cena preserva TODAS as referências serializadas (XR, UI, áudio).
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CenaFase2) != null)
        {
            AssetDatabase.DeleteAsset(CenaFase2);
            Debug.Log("[FASE2] Cena anterior removida para reconstrução.");
        }
        AssetDatabase.CopyAsset(CenaFase1, CenaFase2);
        AssetDatabase.Refresh();

        var s2 = EditorSceneManager.OpenScene(CenaFase2, OpenSceneMode.Single);

        // 3) Remove só o ambiente natural; mantém XR, luz, menu e sistemas.
        LimparAmbienteAntigo(s2);

        // 4) Cidade.
        var mats = CriarMateriais();
        CriarPrefabsPedestres();
        var cidade = new GameObject("[ 2. CIDADE ]");
        MontarCidade(cidade.transform, mats);

        // 4b) Modelos reais baixados pelo usuário (MASP, Volvo S60, ônibus).
        RealModelsIntegrator.Integrar(cidade.transform);

        // 5) Integração com os sistemas já calibrados.
        AjustarCena(s2);
        AdicionarBotaoFase(s2);

        EditorSceneManager.MarkSceneDirty(s2);
        EditorSceneManager.SaveScene(s2);
        AdicionarAoBuildSettings();
        AssetDatabase.SaveAssets();

        Debug.Log("=== FIM FASE 2: " + CenaFase2 + " ===");
    }

    [MenuItem("Tools/EXOWORLD/Adicionar botão de fase na Fase 1")]
    public static void SoBotao()
    {
        var s = EditorSceneManager.OpenScene(CenaFase1, OpenSceneMode.Single);
        AdicionarBotaoFase(s);
        EditorSceneManager.SaveScene(s);
        AssetDatabase.SaveAssets();
        Debug.Log("[FASE2] Botão de fase adicionado à Fase 1.");
    }

    // ---------------------------------------------------------------- limpeza

    private static void LimparAmbienteAntigo(Scene scene)
    {
        string[] remover =
        {
            "Ground", "HorizonHills", "SkyboxMountains", "LoopTrack",
            "InfiniteTrack", "AtmosphericDust", "Avenida_Paulista_PointCloud"
        };
        foreach (var nome in remover)
        {
            var go = ObjNaCena(scene, nome);
            if (go == null) continue;
            UnityEngine.Object.DestroyImmediate(go);
            Debug.Log("[FASE2] Removido: " + nome);
        }

        // A Fase 1 trazia arbustos/cones espalhados. Na cidade eles ficavam
        // dentro da pista e com colisor, além de custar draw calls à toa.
        string[] limpeza =
        {
            "Red_Bush", "Cypress_Forest_Desktop", "Conifer", "Traffic_Cone",
            "AdvertisingBarriers_Root", "LED_Billboard_Horizontal",
            "Fabric_Billboard_Horizontal", "SupportPost", "Billboard",
            "Outdoor", "Rock_A_02", "Grass_B", "Bush_A", "Bush_B"
        };
        int removidos = 0;
        var candidatos = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(g => g.scene == scene)
            .ToArray();
        foreach (var go in candidatos)
        {
            if (go == null) continue;
            string nome = go.name; // cache: o GameObject morre no DestroyImmediate
            if (!limpeza.Any(p => nome == p || nome.StartsWith(p + " ("))) continue;
            UnityEngine.Object.DestroyImmediate(go);
            removidos++;
        }
        if (removidos > 0)
            Debug.Log("[FASE2] Removidos " + removidos + " objetos da Fase 1 fora de contexto.");

        var scatter = CompNaCena<PropScatter>(scene);
        if (scatter != null) scatter.enabled = false;

        // Os pássaros e halteres do usuário NÃO são removidos.
    }

    // ------------------------------------------------------------- materiais

    private sealed class Materiais
    {
        public Material asfalto;
        public Material calcada;
        public Material concreto;
        public Material ciclovia;
        public Material fachadaA, fachadaB, fachadaC;
        public Material faixa;
        public Material carroAzul, carroPrata, carroBranco;
        public Material vidro, pneus, cromo, poste, caixaPreta, lampada;
    }

    private static Materiais CriarMateriais()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Urban")) AssetDatabase.CreateFolder("Assets", "Urban");

        const int size = 256;

        // --- Asfalto: ruído fino, cor escura levemente azulada ---
        float[] asf = Noise(size, 40, 4, 101);
        var asfC = new Color[size * size];
        var asfN = new Color[size * size];
        for (int i = 0; i < asfC.Length; i++)
        {
            float v = Mathf.Clamp01(asf[i]);
            asfC[i] = new Color(0.085f + v * 0.085f, 0.095f + v * 0.085f, 0.11f + v * 0.085f, 1f);
        }
        asfN = NormalFromHeight(asf, size, 2.2f);
        var asfTex = SaveTex(Pasta + "/AsfaltoAlbedo.png", size, asfC, false);
        var asfNormal = SaveTex(Pasta + "/AsfaltoNormal.png", size, asfN, true);

        // --- Calçada: placas de concreto com juntas ---
        float[] cal = Noise(size, 24, 3, 202);
        var calC = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int juntaX = x % 64, juntaY = y % 64;
                bool junta = juntaX < 2 || juntaY < 2;
                float v = Mathf.Clamp01(cal[y * size + x]);
                float g = junta ? 0.36f : 0.56f + v * 0.16f;
                calC[y * size + x] = new Color(g, g * 0.99f, g * 0.96f, 1f);
            }
        }
        var calTex = SaveTex(Pasta + "/CalcadaAlbedo.png", size, calC, false);
        var calNormal = SaveTex(Pasta + "/CalcadaNormal.png", size, NormalFromHeight(cal, size, 1.4f), true);

        // --- Fachada: janelas escuras com reflexo ---
        float[] ruidoFachada = Noise(size, 12, 2, 303);
        var facC = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int cx = x % 32, cy = y % 32;
                bool janela = cx > 5 && cx < 26 && cy > 5 && cy < 24;
                bool brilho = janela && cx > 8 && cx < 13 && cy > 18 && cy < 22;
                float ruido = Mathf.Clamp01(ruidoFachada[y * size + x]);
                Color parede = new Color(0.50f + ruido * 0.10f, 0.52f + ruido * 0.10f, 0.55f + ruido * 0.10f);
                Color vidro = brilho ? new Color(0.30f, 0.42f, 0.52f) : new Color(0.055f, 0.085f, 0.12f);
                facC[y * size + x] = janela ? vidro : parede;
            }
        }
        var facTex = SaveTex(Pasta + "/FachadaAlbedo.png", size, facC, false);
        var facNormal = SaveTex(Pasta + "/FachadaNormal.png", size, NormalFromHeight(Noise(size, 16, 2, 404), size, 0.8f), true);

        var m = new Materiais();

        // EasyRoads3D: textura de asfalto 2 faixas + normal map, mantendo
        // URP/Lit opaco (o shader ER é transparente e mais caro em VR).
        var asfaltoER = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/EasyRoads3D/textures/roads/road2Lane_A.tga");
        var normalER = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/EasyRoads3D/textures/roads/road_N.png");
        if (asfaltoER != null)
        {
            m.asfalto = MakeLit(Pasta + "/Asfalto.mat", asfaltoER, normalER,
                                new Vector2(8f, 2f), 0.28f, 0f);
            m.asfalto.SetTextureScale("_BumpMap", new Vector2(8f, 2f));
            m.asfalto.SetFloat("_BumpScale", 0.45f);
            EditorUtility.SetDirty(m.asfalto);
        }
        else
            m.asfalto = MakeLit(Pasta + "/Asfalto.mat", asfTex, asfNormal, new Vector2(20f, 2f), 0.35f, 0f);

        m.calcada = MakeLit(Pasta + "/Calcada.mat", calTex, calNormal, new Vector2(24f, 1f), 0.22f, 0f);
        m.concreto = MakeLit(Pasta + "/Concreto.mat", calTex, calNormal, new Vector2(80f, 80f), 0.08f, 0f);
        m.concreto.SetColor("_BaseColor", new Color(0.62f, 0.63f, 0.65f, 1f));
        EditorUtility.SetDirty(m.concreto);
        m.fachadaA = MakeLit(Pasta + "/FachadaA.mat", facTex, facNormal, Vector2.one, 0.3f, 0.05f);
        m.fachadaB = MakeLit(Pasta + "/FachadaB.mat", facTex, facNormal, Vector2.one, 0.25f, 0.05f);
        m.fachadaC = MakeLit(Pasta + "/FachadaC.mat", facTex, facNormal, Vector2.one, 0.35f, 0.05f);
        m.fachadaB.SetColor("_BaseColor", new Color(0.78f, 0.80f, 0.84f));
        m.fachadaC.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.72f));
        m.faixa = MakeCor(Pasta + "/FaixaBranca.mat", new Color(0.92f, 0.93f, 0.90f), 0.15f, 0f);

        // Ciclovia: textura avermelhada de pista já importada no projeto.
        var pistaVermelha = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Environment/TrackAlbedo.png");
        m.ciclovia = MakeLit(Pasta + "/CicloviaVermelha.mat", pistaVermelha, null,
                             new Vector2(120f, 1f), 0.18f, 0f);
        m.ciclovia.SetColor("_BaseColor", new Color(0.86f, 0.34f, 0.30f));
        m.ciclovia.SetColor("_Color", new Color(0.86f, 0.34f, 0.30f));
        EditorUtility.SetDirty(m.ciclovia);

        m.carroAzul = MakeCor(Pasta + "/CarroAzul.mat", new Color(0.08f, 0.26f, 0.52f), 0.78f, 0.55f);
        m.carroPrata = MakeCor(Pasta + "/CarroPrata.mat", new Color(0.62f, 0.66f, 0.70f), 0.75f, 0.7f);
        m.carroBranco = MakeCor(Pasta + "/CarroBranco.mat", new Color(0.88f, 0.90f, 0.91f), 0.72f, 0.35f);
        m.vidro = MakeCor(Pasta + "/VidroCarro.mat", new Color(0.06f, 0.10f, 0.15f), 0.92f, 0.25f);
        m.pneus = MakeCor(Pasta + "/Pneu.mat", new Color(0.035f, 0.035f, 0.04f), 0.2f, 0f);
        m.cromo = MakeCor(Pasta + "/Cromo.mat", new Color(0.72f, 0.76f, 0.80f), 0.9f, 0.9f);
        m.poste = MakeCor(Pasta + "/Poste.mat", new Color(0.28f, 0.31f, 0.34f), 0.45f, 0.55f);
        m.caixaPreta = MakeCor(Pasta + "/CaixaSemaforo.mat", new Color(0.04f, 0.045f, 0.05f), 0.35f, 0.2f);
        m.lampada = MakeEmissiva(Pasta + "/LampadaSemaforo.mat");
        return m;
    }

    // ---------------------------------------------------------------- cidade

    private static void MontarCidade(Transform root, Materiais m)
    {
        // === Piso: tudo na layer 8 para o RampGroundFollow acompanhar a altura ===
        // Chao de concreto cobrindo todo o mapa (a via "flutua" sobre ele).
        Prim(root, PrimitiveType.Cube, "Piso_Concreto", new Vector3(0, -0.16f, 0),
             new Vector3(900f, 0.1f, 900f), m.concreto, LayerRamp, false);

        // Via longa ate o horizonte (800 m) com a seção real da Paulista:
        // 27,4 m entre meio-fios, 4 m de canteiro central elevado 18 cm.
        Prim(root, PrimitiveType.Cube, "Asfalto_Avenida", new Vector3(0, -0.05f, 0),
             new Vector3(800f, 0.1f, MeiaPista * 2f), m.asfalto, LayerRamp, false);

        // Rua transversal com a mesma largura, para o cruzamento fazer sentido.
        Prim(root, PrimitiveType.Cube, "Asfalto_Transversal", new Vector3(0, -0.06f, 0),
             new Vector3(MeiaPista * 2f, 0.1f, 90f), m.asfalto, LayerRamp, false);

        float centroSegmento = (MeiaPista + 400f) * 0.5f;
        float comprimentoSegmento = 400f - MeiaPista;
        float zCalcada = MeiaPista + 3f;
        float zMeioFio = MeiaPista - 0.05f;

        // Calçadas e meios-fios divididos no cruzamento (vão de ±13,7 m).
        foreach (float x in new[] { -centroSegmento, centroSegmento })
        {
            string lado = x < 0f ? "Oeste" : "Leste";
            Prim(root, PrimitiveType.Cube, "Calcada_Norte_" + lado, new Vector3(x, 0.075f, -zCalcada),
                 new Vector3(comprimentoSegmento, 0.15f, 6f), m.calcada, LayerRamp, false);
            Prim(root, PrimitiveType.Cube, "Calcada_Sul_" + lado, new Vector3(x, 0.075f, zCalcada),
                 new Vector3(comprimentoSegmento, 0.15f, 6f), m.calcada, LayerRamp, false);
            Prim(root, PrimitiveType.Cube, "MeioFio_Norte_" + lado, new Vector3(x, 0.09f, -zMeioFio),
                 new Vector3(comprimentoSegmento, 0.18f, 0.12f), m.calcada, LayerTrack, false);
            Prim(root, PrimitiveType.Cube, "MeioFio_Sul_" + lado, new Vector3(x, 0.09f, zMeioFio),
                 new Vector3(comprimentoSegmento, 0.18f, 0.12f), m.calcada, LayerTrack, false);
        }

        // Calçadas da rua transversal fora do cruzamento.
        foreach (float x in new[] { -zCalcada, zCalcada })
        {
            string beira = x < 0f ? "Oeste" : "Leste";
            foreach (float z in new[] { -(zCalcada + 45f) * 0.5f, (zCalcada + 45f) * 0.5f })
            {
                string extremo = z < 0f ? "Norte" : "Sul";
                float comprimento = 45f - zCalcada;
                Prim(root, PrimitiveType.Cube, "Calcada_Transversal_" + beira + "_" + extremo,
                     new Vector3(x, 0.075f, z), new Vector3(6f, 0.15f, comprimento), m.calcada, LayerRamp, false);
                Prim(root, PrimitiveType.Cube, "MeioFio_Transversal_" + beira + "_" + extremo,
                     new Vector3(x < 0f ? -zMeioFio : zMeioFio, 0.09f, z),
                     new Vector3(0.12f, 0.18f, comprimento), m.calcada, LayerTrack, false);
            }
        }

        // Rampas de calçada (malha inclinada, raycast do RampGroundFollow)
        CriarRampa(root, "Rampa_Calcada_Norte", -3.5f, 3.5f, -zCalcada, -MeiaPista, 0.15f, 0f, m.calcada);
        CriarRampa(root, "Rampa_Calcada_Sul", -3.5f, 3.5f, MeiaPista, zCalcada, 0f, 0.15f, m.calcada);

        // Zebrado real: duas travessias (cada pista) com refúgio no canteiro central.
        CriarZebrado(root, "Zebrado_Norte", -MeiaPista + 0.3f, -LarguraCanteiro * 0.5f - 0.3f, m.faixa);
        CriarZebrado(root, "Zebrado_Sul", LarguraCanteiro * 0.5f + 0.3f, MeiaPista - 0.3f, m.faixa);

        // Canteiro/ciclovia elevado, bidirecional, com vão no cruzamento.
        CriarCiclovia(root, m);

        // === Semáforos: quatro cabeças no cruzamento + pedestres ===
        float canto = MeiaPista + 0.8f;
        var verde = new List<Renderer>();
        var amarelo = new List<Renderer>();
        var vermelho = new List<Renderer>();
        CriarSemaforo(root, "Semaforo_Norte", new Vector3(-canto, 0f, -canto), -1f, m.lampada, m, vermelho, amarelo, verde);
        CriarSemaforo(root, "Semaforo_Norte_Leste", new Vector3(canto, 0f, -canto), -1f, m.lampada, m, vermelho, amarelo, verde);
        CriarSemaforo(root, "Semaforo_Sul", new Vector3(canto, 0f, canto), 1f, m.lampada, m, vermelho, amarelo, verde);
        CriarSemaforo(root, "Semaforo_Sul_Oeste", new Vector3(-canto, 0f, canto), 1f, m.lampada, m, vermelho, amarelo, verde);

        var pedVermelho = new List<Renderer>();
        var pedVerde = new List<Renderer>();
        float pedX = MeiaPista - 0.3f;
        float pedZ = MeiaPista + 1f;
        CriarSemaforoPedestre(root, "SemaforoPedestre_Norte", new Vector3(-pedX, 0f, -pedZ), -1f, m, pedVermelho, pedVerde);
        CriarSemaforoPedestre(root, "SemaforoPedestre_Sul", new Vector3(pedX, 0f, pedZ), 1f, m, pedVermelho, pedVerde);

        var ctrl = new GameObject("Controlador_Semaforo");
        ctrl.transform.SetParent(root, false);
        var tl = ctrl.AddComponent<TrafficLight>();
        tl.lampadasVermelhas = vermelho.ToArray();
        tl.lampadasAmarelas = amarelo.ToArray();
        tl.lampadasVerdes = verde.ToArray();
        tl.lampadasPedestresVermelhas = pedVermelho.ToArray();
        tl.lampadasPedestresVerdes = pedVerde.ToArray();
        tl.duracaoVerde = 14f;
        tl.duracaoAmarelo = 2.5f;
        // 22 s: 15 m por trecho a 1,15 m/s (13 s) + janela real de entrada
        // para quem chega ao meio-fio alguns segundos depois do vermelho.
        tl.duracaoVermelho = 22f;

        // === Pedestres: malha de nós + controladores do asset baixado ===
        CriarPedestres(root, tl);

        // === Prédios ===
        var random = new System.Random(77);
        Material[] fachadas = { m.fachadaA, m.fachadaB, m.fachadaC };
        for (int lado = 0; lado < 2; lado++)
        {
            // A calçada vai até |z| = 19,7 m. Os prédios começam logo depois dela.
            float z = lado == 0 ? -28f : 28f;
            for (int i = 0; i < 8; i++)
            {
                float x = -70f + i * 20f;
                // Vão do cruzamento: os prédios em x = -10/+10 fechariam
                // a rua transversal e as calçadas recém-criadas.
                if (i == 3 || i == 4) continue;
                // O MASP ocupa o espaço do prédio em x = -30 na fileira norte.
                if (lado == 0 && i == 2) continue;

                float largura = 11f + (float)random.NextDouble() * 4f;
                float altura = 12f + (float)random.NextDouble() * 26f;
                float profundidade = 10f + (float)random.NextDouble() * 4f;
                var fachada = new Material(fachadas[random.Next(fachadas.Length)]);
                fachada.SetTextureScale("_BaseMap", new Vector2(largura / 12f, altura / 12f));
                fachada.SetTextureScale("_MainTex", new Vector2(largura / 12f, altura / 12f));
                Prim(root, PrimitiveType.Cube, "Predio_" + (lado == 0 ? "N" : "S") + (i + 1),
                     new Vector3(x, altura * 0.5f, z), new Vector3(largura, altura, profundidade),
                     fachada, LayerObstacle, true);
            }
        }

        // === Cidade ate 5 km: malhas agrupadas, sem colisor e fora da pista ===
        CriarCidadeDistante(root, m);

        // === Carros ===
        var trafegoObj = new GameObject("Trafego_Urbano");
        trafegoObj.transform.SetParent(root, false);
        var trafego = trafegoObj.AddComponent<UrbanTraffic>();
        trafego.semaforo = tl;
        trafego.limiteX = 85f;
        trafego.distanciaFrenagem = 16f;
        trafego.aceleracao = 4f;
        trafego.carros = CriarCarros(root, m);

        // === Cone de trânsito (asset existente, sem colisão) ===
        var conePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/StylizedTrafficCone/Prefab/Traffic_Cone.prefab");
        if (conePrefab != null)
        {
            foreach (var p in new[]
            {
                new Vector3(-19f, 0f, -(MeiaPista + 1f)), new Vector3(-16f, 0f, -(MeiaPista + 1f)),
                new Vector3(16f, 0f, -(MeiaPista + 1f)), new Vector3(19f, 0f, -(MeiaPista + 1f))
            })
            {
                var cone = PrefabUtility.InstantiatePrefab(conePrefab, root) as GameObject;
                if (cone == null) continue;
                cone.name = "Cone_" + (p.x < 0f ? "E" : "W") + "_" + Mathf.Abs(p.x).ToString("F0");
                cone.transform.localPosition = p;
                var col = cone.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
        }
    }

    // ------------------------------------------------------- cidade até 5 km

    /// <summary>
    /// Preenche um círculo de 5 km em volta da avenida. Tudo é agrupado em
    /// chunks de 1 km por material: são centenas de prédios com poucos draws,
    /// sem colisor e nunca dentro do corredor da pista/cruzamento.
    /// </summary>
    private static void CriarCidadeDistante(Transform root, Materiais m)
    {
        var cidade = new GameObject("Cidade_5km");
        cidade.transform.SetParent(root, false);

        // Chão contínuo para os prédios não ficarem flutuando após os 900 m
        // do piso detalhado. Fica abaixo do piso original (sem z-fighting).
        Prim(root, PrimitiveType.Cube, "Piso_Cidade_5km", new Vector3(0f, -0.31f, 0f),
             new Vector3(RaioCidade * 2f, 0.1f, RaioCidade * 2f), m.concreto, 0, false);

        ContinuarAsfalto(root, m);

        var cubo = CuboBuiltin();
        var aleatorio = new System.Random(20261124);

        CriarAnelPredios(cidade.transform, cubo, "Proxima", 60f, 900f, 42f,
                         new[] { m.fachadaA, m.fachadaB, m.fachadaC }, aleatorio);
        CriarAnelPredios(cidade.transform, cubo, "Longe", 900f, RaioCidade, 85f,
                         new[] { m.fachadaA, m.fachadaC }, aleatorio);
    }

    /// <summary>Continuação visual da avenida e da rua transversal até 5 km.</summary>
    private static void ContinuarAsfalto(Transform root, Materiais m)
    {
        float fim = RaioCidade;
        float inicio = 400f; // a avenida detalhada termina em x = ±400
        float meio = (inicio + fim) * 0.5f;
        float comprimento = fim - inicio;

        foreach (float sinal in new[] { -1f, 1f })
        {
            string lado = sinal < 0f ? "Oeste" : "Leste";
            Prim(root, PrimitiveType.Cube, "Asfalto_Avenida_Fundo_" + lado,
                 new Vector3(sinal * meio, -0.055f, 0f),
                 new Vector3(comprimento, 0.1f, MeiaPista * 2f), m.asfalto, 0, false);
        }

        inicio = 45f; // a transversal detalhada termina em z = ±45
        meio = (inicio + fim) * 0.5f;
        comprimento = fim - inicio;
        foreach (float sinal in new[] { -1f, 1f })
        {
            string extremo = sinal < 0f ? "Norte" : "Sul";
            Prim(root, PrimitiveType.Cube, "Asfalto_Transversal_Fundo_" + extremo,
                 new Vector3(0f, -0.06f, sinal * meio),
                 new Vector3(MeiaPista * 2f, 0.1f, comprimento), m.asfalto, 0, false);
        }
    }

    private static void CriarAnelPredios(Transform root, Mesh cubo, string nome,
                                         float raioInterno, float raioExterno, float passo,
                                         Material[] mats, System.Random rng)
    {
        int n = Mathf.CeilToInt(raioExterno / passo);
        const float baseY = -0.26f;
        var chunks = new Dictionary<string, List<CombineInstance>>();
        var materiais = new Dictionary<string, Material>();

        for (int ix = -n; ix <= n; ix++)
        {
            for (int iz = -n; iz <= n; iz++)
            {
                float x = ix * passo;
                float z = iz * passo;
                float dist = Mathf.Sqrt(x * x + z * z);
                if (dist < raioInterno || dist > raioExterno) continue;

                float largura = 18f + (float)rng.NextDouble() * 22f;
                float profundidade = 16f + (float)rng.NextDouble() * 20f;
                float fatorProximidade = 1f - Mathf.Clamp01((dist - raioInterno) / (raioExterno - raioInterno));
                float altura = 14f + (float)rng.NextDouble() * 38f + fatorProximidade * (10f + (float)rng.NextDouble() * 45f);
                if (nome == "Longe")
                {
                    largura *= 1.25f;
                    profundidade *= 1.2f;
                    altura *= 0.85f;
                }

                // Margem extra para a rotação de 90° não invadir a pista
                // nem ultrapassar o raio de 5 km com a fachada do prédio.
                float margem = Mathf.Sqrt(largura * largura + profundidade * profundidade) * 0.5f + 2f;
                if (dist + margem > RaioCidade) continue;
                if (Mathf.Abs(x) < MeioCorredor + margem || Mathf.Abs(z) < MeioCorredor + margem) continue;

                float rotacao = rng.Next(4) * 90f;
                var matrix = Matrix4x4.TRS(
                    new Vector3(x, baseY + altura * 0.5f, z),
                    Quaternion.Euler(0f, rotacao, 0f),
                    new Vector3(largura, altura, profundidade));

                int cx = Mathf.FloorToInt(x / TamanhoChunk);
                int cz = Mathf.FloorToInt(z / TamanhoChunk);
                int mi = rng.Next(mats.Length);
                string key = cx + "_" + cz + "_" + mi;

                List<CombineInstance> lista;
                if (!chunks.TryGetValue(key, out lista))
                {
                    lista = new List<CombineInstance>();
                    chunks.Add(key, lista);
                    materiais.Add(key, mats[mi]);
                }
                lista.Add(new CombineInstance { mesh = cubo, transform = matrix, subMeshIndex = 0 });
            }
        }

        foreach (var par in chunks)
        {
            var mesh = new Mesh
            {
                name = "PrediosFundo_" + nome + "_" + par.Key,
                indexFormat = IndexFormat.UInt32
            };
            mesh.CombineMeshes(par.Value.ToArray(), true, true);
            mesh.RecalculateBounds();

            var go = new GameObject("PredioFundo_" + nome + "_" + par.Key);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materiais[par.Key];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.isStatic = true;
        }

        int total = chunks.Values.Sum(v => v.Count);
        Debug.Log("[FASE2] Cidade " + nome + ": " + total + " predios em " + chunks.Count + " chunks.");
    }

    private static Mesh CuboBuiltin()
    {
        var temporario = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh = temporario.GetComponent<MeshFilter>().sharedMesh;
        UnityEngine.Object.DestroyImmediate(temporario);
        return mesh;
    }

    private static UrbanTraffic.Carro[] CriarCarros(Transform root, Materiais m)
    {
        var lista = new List<UrbanTraffic.Carro>();
        var cores = new[]
        {
            m.carroAzul, m.carroPrata, m.carroBranco,
            m.carroAzul, m.carroPrata, m.carroBranco
        };

        // Duas vias (uma para cada sentido), três faixas por via e dois
        // veículos por faixa. Cada carro volta ao início da SUA faixa.
        float[] zLeste = { -3.4f, -6.2f, -9.0f };
        float[] zOeste = { 3.4f, 6.2f, 9.0f };
        float linhaLeste = -(MeiaPista + 1f);
        float linhaOeste = MeiaPista + 1f;

        for (int faixa = 0; faixa < 3; faixa++)
        {
            for (int pos = 0; pos < 2; pos++)
            {
                int indice = faixa * 2 + pos;

                // Leste (+X): começa antes da linha de parada em x = -14,7.
                float xLeste = -78f + pos * 52f + faixa * 4f;
                lista.Add(CriarCarro(root, "Carro_Leste_" + (indice + 1),
                    new Vector3(xLeste, 0f, zLeste[faixa]), 1,
                    3.6f + faixa * 0.35f + pos * 0.2f, linhaLeste, cores[indice], m, false));

                // Oeste (-X): espelho, começa depois da linha em x = +14,7.
                float xOeste = 78f - pos * 52f - faixa * 4f;
                lista.Add(CriarCarro(root, "Carro_Oeste_" + (indice + 1),
                    new Vector3(xOeste, 0f, zOeste[faixa]), -1,
                    3.8f + faixa * 0.35f + pos * 0.2f, linhaOeste, cores[indice], m, true));
            }
        }

        return lista.ToArray();
    }

    private static UrbanTraffic.Carro CriarCarro(Transform root, string nome, Vector3 pos, int sentido,
                                                  float velocidade, float linha, Material corpo, Materiais m, bool virar)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        if (virar) go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        Prim(go.transform, PrimitiveType.Cube, "Carroceria", new Vector3(0, 0.55f, 0),
             new Vector3(4.2f, 0.62f, 1.75f), corpo, LayerObstacle, false);
        Prim(go.transform, PrimitiveType.Cube, "Cabine", new Vector3(-0.15f, 1.05f, 0),
             new Vector3(2.2f, 0.52f, 1.55f), m.vidro, LayerObstacle, false);
        Prim(go.transform, PrimitiveType.Cube, "Parachoque", new Vector3(2.12f, 0.42f, 0),
             new Vector3(0.12f, 0.24f, 1.7f), m.cromo, LayerObstacle, false);

        foreach (float wx in new[] { -1.35f, 1.35f })
            foreach (float wz in new[] { -0.88f, 0.88f })
            {
                var roda = Prim(go.transform, PrimitiveType.Cylinder, "Roda", new Vector3(wx, 0.33f, wz),
                                new Vector3(0.66f, 0.18f, 0.66f), m.pneus, LayerObstacle, false);
                roda.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

        return new UrbanTraffic.Carro
        {
            nome = nome,
            transform = go.transform,
            sentido = sentido,
            velocidade = velocidade,
            linhaParadaX = linha
        };
    }

    private static void CriarCiclovia(Transform root, Materiais m)
    {
        // Canteiro central real: 4 m de largura, 18 cm acima da pista,
        // bidirecional e com vão apenas no cruzamento.
        float centro = (MeiaPista + 400f) * 0.5f;
        float comprimento = 400f - MeiaPista;
        foreach (float x in new[] { -centro, centro })
        {
            string trecho = x < 0f ? "Oeste" : "Leste";
            var canteiro = Prim(root, PrimitiveType.Cube, "Ciclovia_Central_" + trecho,
                                new Vector3(x, AlturaCanteiro * 0.5f, 0f),
                                new Vector3(comprimento, AlturaCanteiro, LarguraCanteiro),
                                m.ciclovia, LayerRamp, false);
            SemSombra(canteiro);

            foreach (float z in new[] { -LarguraCanteiro * 0.5f + 0.15f, LarguraCanteiro * 0.5f - 0.15f })
            {
                string beira = z < 0f ? "Norte" : "Sul";
                var borda = Prim(root, PrimitiveType.Cube, "BordaCiclovia_" + beira + "_" + trecho,
                                 new Vector3(x, AlturaCanteiro + 0.006f, z),
                                 new Vector3(comprimento, 0.012f, 0.12f), m.faixa, LayerRamp, false);
                SemSombra(borda);
            }
        }
    }

    /// <summary>Zebrado em uma malha só: cobre toda a pista sem virar dezenas de draw calls.</summary>
    private static void CriarZebrado(Transform root, string nome, float z0, float z1, Material mat)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        float y = 0.012f;
        float meio = (z0 + z1) * 0.5f;
        float metade = Mathf.Abs(z1 - z0) * 0.5f - 0.15f;
        int indice = 0;

        for (float x = -MeiaPista + 0.55f; x <= MeiaPista - 0.55f; x += 0.95f)
        {
            float xe0 = x - 0.3f, xe1 = x + 0.3f;
            vertices.Add(new Vector3(xe0, y, meio - metade));
            vertices.Add(new Vector3(xe1, y, meio - metade));
            vertices.Add(new Vector3(xe1, y, meio + metade));
            vertices.Add(new Vector3(xe0, y, meio + metade));
            triangles.Add(indice); triangles.Add(indice + 2); triangles.Add(indice + 1);
            triangles.Add(indice); triangles.Add(indice + 3); triangles.Add(indice + 2);
            indice += 4;
        }

        var mesh = new Mesh { name = nome + "Mesh" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(nome);
        go.transform.SetParent(root, false);
        go.layer = LayerTrack;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static void SemSombra(GameObject go)
    {
        var r = go.GetComponent<Renderer>();
        if (r == null) return;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static void CriarSemaforo(Transform root, string nome, Vector3 pos, float faceZ, Material lampMat, Materiais m,
                                      List<Renderer> vermelho, List<Renderer> amarelo, List<Renderer> verde)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;

        Prim(go.transform, PrimitiveType.Cylinder, "Base", new Vector3(0, 0.05f, 0),
             new Vector3(0.32f, 0.05f, 0.32f), m.poste, LayerObstacle, false);
        Prim(go.transform, PrimitiveType.Cylinder, "Poste", new Vector3(0, 1.6f, 0),
             new Vector3(0.13f, 1.6f, 0.13f), m.poste, LayerObstacle, false);
        Prim(go.transform, PrimitiveType.Cube, "Caixa", new Vector3(0, 3.15f, faceZ * 0.12f),
             new Vector3(0.5f, 1.35f, 0.46f), m.caixaPreta, LayerObstacle, false);

        float lz = faceZ * 0.4f;
        foreach (float y in new[] { 3.52f, 3.15f, 2.78f })
            Prim(go.transform, PrimitiveType.Cube, "Viseira", new Vector3(0, y + 0.19f, faceZ * 0.49f),
                 new Vector3(0.36f, 0.05f, 0.22f), m.caixaPreta, LayerObstacle, false);

        vermelho.Add(Lampada(go.transform, "Luz_Vermelha", new Vector3(0, 3.52f, lz), lampMat));
        amarelo.Add(Lampada(go.transform, "Luz_Amarela", new Vector3(0, 3.15f, lz), lampMat));
        verde.Add(Lampada(go.transform, "Luz_Verde", new Vector3(0, 2.78f, lz), lampMat));
    }

    private static void CriarSemaforoPedestre(Transform root, string nome, Vector3 pos, float faceZ, Materiais m,
                                              List<Renderer> vermelho, List<Renderer> verde)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;

        Prim(go.transform, PrimitiveType.Cylinder, "Poste", new Vector3(0, 1.1f, 0),
             new Vector3(0.09f, 1.1f, 0.09f), m.poste, LayerObstacle, false);
        Prim(go.transform, PrimitiveType.Cube, "Caixa", new Vector3(0, 2.25f, faceZ * 0.08f),
             new Vector3(0.34f, 0.72f, 0.26f), m.caixaPreta, LayerObstacle, false);

        vermelho.Add(Lampada(go.transform, "Luz_Pedestre_Vermelha", new Vector3(0, 2.45f, faceZ * 0.24f),
                             new Vector3(0.2f, 0.2f, 0.1f), m.lampada));
        verde.Add(Lampada(go.transform, "Luz_Pedestre_Verde", new Vector3(0, 2.05f, faceZ * 0.24f),
                          new Vector3(0.2f, 0.2f, 0.1f), m.lampada));
    }

    // -------------------------------------------------------------- pedestres

    private static void CriarPrefabsPedestres()
    {
        if (!AssetDatabase.IsValidFolder(Pasta + "/Prefabs")) AssetDatabase.CreateFolder(Pasta, "Prefabs");
        if (!AssetDatabase.IsValidFolder(Pasta + "/Materials")) AssetDatabase.CreateFolder(Pasta, "Materials");
        if (!AssetDatabase.IsValidFolder(Pasta + "/Animators")) AssetDatabase.CreateFolder(Pasta, "Animators");

        // O modelo "Man relax" e seus derivados saem definitivamente do projeto.
        RemoverSeExistir("Assets/project upload edit/character man relax");
        RemoverSeExistir(Pasta + "/Prefabs/PedestreManRelax.prefab");
        RemoverSeExistir(Pasta + "/Prefabs/PedestreCasual.prefab");
        RemoverSeExistir(Pasta + "/Materials/PedestreManRelax.mat");
        RemoverSeExistir(Pasta + "/Animations/Caminhada.anim");
        RemoverSeExistir(Pasta + "/Animations/PedestreCaminhada.anim");

        var ctrlMasc = CriarControladorAnimacao(ControllerMasc, IdleMasc, WalkMasc);
        var ctrlFem = CriarControladorAnimacao(ControllerFem, IdleFem, WalkFem);

        var modelos = new[]
        {
            "npc_csl_00_character_01m_01.prefab", // 01 travessia
            "npc_csl_00_character_01f_01.prefab", // 02 travessia
            "npc_csl_00_character_02m_02.prefab", // 03 travessia
            "npc_csl_00_character_02f_02.prefab", // 04 travessia
            "npc_csl_00_character_01m_03.prefab", // 05 travessia
            "npc_csl_00_character_01f_03.prefab", // 06 travessia
            "npc_csl_00_character_02f_01.prefab", // 07 calçada
            "npc_csl_00_character_02m_01.prefab", // 08 calçada
            "npc_csl_00_character_01f_02.prefab"  // 09 calçada
        };

        for (int i = 0; i < modelos.Length; i++)
        {
            bool feminino = modelos[i].Contains("_01f_") || modelos[i].Contains("_02f_");
            var controller = feminino ? ctrlFem : ctrlMasc;
            CriarPrefabPedestre(PrefixoPedestre + (i + 1).ToString("00") + ".prefab",
                                NpcPasta + modelos[i], controller);
        }
    }

    private static void RemoverSeExistir(string caminho)
    {
        if (AssetDatabase.LoadMainAssetAtPath(caminho) != null ||
            AssetDatabase.IsValidFolder(caminho))
            AssetDatabase.DeleteAsset(caminho);
    }

    /// <summary>
    /// Controller Humanoid simples: Idle por padrão, Walk enquanto o
    /// PedestrianMover mantém o bool "Caminhando" ligado. applyRootMotion fica
    /// desligado — quem desloca o NPC é o próprio mover, a 0,85-1,45 m/s.
    /// </summary>
    private static RuntimeAnimatorController CriarControladorAnimacao(string destino,
                                                                       string idleFbx, string walkFbx)
    {
        RemoverSeExistir(destino);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(destino);
        controller.AddParameter(ParametroCaminhada, AnimatorControllerParameterType.Bool);

        var maquina = controller.layers[0].stateMachine;
        var idle = maquina.AddState("Idle", new Vector3(280f, 120f, 0f));
        var walk = maquina.AddState("Walk", new Vector3(560f, 120f, 0f));
        idle.motion = ClipDeFbx(idleFbx);
        walk.motion = ClipDeFbx(walkFbx);
        maquina.defaultState = idle;

        var paraWalk = idle.AddTransition(walk);
        paraWalk.hasExitTime = false;
        paraWalk.duration = 0.12f;
        paraWalk.AddCondition(AnimatorConditionMode.If, 0f, ParametroCaminhada);

        var paraIdle = walk.AddTransition(idle);
        paraIdle.hasExitTime = false;
        paraIdle.duration = 0.12f;
        paraIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, ParametroCaminhada);

        EditorUtility.SetDirty(controller);
        Debug.Log("[PEDESTRES] Controller criado: " + destino);
        return controller;
    }

    private static AnimationClip ClipDeFbx(string caminho)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(caminho)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null) Debug.LogError("[PEDESTRES] Clip não encontrado em " + caminho);
        return clip;
    }

    private static void CriarPrefabPedestre(string destino, string caminhoModelo,
                                            RuntimeAnimatorController controller)
    {
        RemoverSeExistir(destino);

        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(caminhoModelo);
        if (modelo == null)
        {
            Debug.LogError("[PEDESTRES] Modelo não encontrado: " + caminhoModelo);
            return;
        }

        var root = new GameObject(Path.GetFileNameWithoutExtension(destino));
        var mover = root.AddComponent<PedestrianMover>();

        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);

        Animator animador = null;
        var instancia = PrefabUtility.InstantiatePrefab(modelo) as GameObject;
        if (instancia != null)
        {
            instancia.transform.SetParent(visual.transform, false);
            instancia.transform.localPosition = new Vector3(0f, 0.13f, 0f);
            instancia.transform.localRotation = Quaternion.identity;
            instancia.transform.localScale = Vector3.one * 0.86f;

            // Nada de colisor no corredor do paciente e nenhum Animation legado.
            foreach (var c in instancia.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (var a in instancia.GetComponentsInChildren<Animation>(true))
                UnityEngine.Object.DestroyImmediate(a);

            animador = instancia.GetComponentInChildren<Animator>(true);
            if (animador != null)
            {
                animador.runtimeAnimatorController = controller;
                animador.applyRootMotion = false;
                animador.enabled = true;
            }
            else Debug.LogError("[PEDESTRES] NPC sem Animator: " + caminhoModelo);

            foreach (var r in instancia.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off; // Quest: sem sombra por pedestre
                r.receiveShadows = true;

                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = MaterialPedestreUPR(mats[i]);
                r.sharedMaterials = mats;
            }
        }

        mover.visualRoot = visual.transform;
        mover.animadorNpc = animador;
        mover.parametroCaminhada = ParametroCaminhada;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, destino);
        UnityEngine.Object.DestroyImmediate(root);

        if (prefab == null) Debug.LogError("[PEDESTRES] Falha ao salvar " + destino);
        else Debug.Log("[PEDESTRES] Prefab NPC criado: " + destino);
    }

    private static Material MaterialPedestreUPR(Material original)
    {
        if (original == null) return null;
        if (original.shader != null && original.shader.name != null &&
            original.shader.name.Contains("Universal Render Pipeline"))
            return original;

        string urpPath = "Assets/npc_casual_set_00/MaterialsUPR/" + original.name + ".mat";
        var urp = AssetDatabase.LoadAssetAtPath<Material>(urpPath);
        if (urp != null) return urp;

        Texture2D tex = null;
        if (original.HasProperty("_BaseMap")) tex = original.GetTexture("_BaseMap") as Texture2D;
        if (tex == null && original.HasProperty("_MainTex")) tex = original.GetTexture("_MainTex") as Texture2D;
        return MakeLit(Pasta + "/Materials/PedestreCasual_" + original.name + ".mat",
                       tex, null, Vector2.one, 0.12f, 0f);
    }

    private static void CriarPedestres(Transform root, TrafficLight semaforo)
    {
        var pai = new GameObject("[ 3. PEDESTRES ]");
        pai.transform.SetParent(root, false);

        CriarRotaPedestresPrincipais(pai.transform, semaforo);
        CriarRotaPedestresCasuais(pai.transform);
    }

    private static GameObject CriarNoPedestre(Transform parent, string nome, Vector3 pos,
                                              bool permiteSpawn, TrafficLight semaforo,
                                              float tempoMinimo, bool dentroDaFaixa = false)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var no = go.AddComponent<PedestrianSystemNode>();
        no.permiteSpawn = permiteSpawn;
        no.semaforo = semaforo;
        no.tempoMinimoParaSair = semaforo != null ? tempoMinimo : 0f;
        no.dentroDaFaixa = dentroDaFaixa;
        return go;
    }

    private static void LigarNos(GameObject a, GameObject b)
    {
        if (a == null || b == null) return;
        var na = a.GetComponent<PedestrianSystemNode>();
        var nb = b.GetComponent<PedestrianSystemNode>();
        if (na != null && !na.adiacentNodes.Contains(b)) na.adiacentNodes.Add(b);
        if (nb != null && !nb.adiacentNodes.Contains(a)) nb.adiacentNodes.Add(a);
    }

    private static GameObject[] PrefabsPedestres(int primeiro, int ultimo)
    {
        return Enumerable.Range(primeiro, ultimo - primeiro + 1)
            .Select(i => AssetDatabase.LoadAssetAtPath<GameObject>(
                PrefixoPedestre + i.ToString("00") + ".prefab"))
            .ToArray();
    }

    private static void CriarControladorPedestres(Transform parent, string nome, GameObject[] prefabs,
                                                  GameObject nos, int quantidade, float velMin,
                                                  float velMax, int seed, bool espera)
    {
        if (prefabs == null || prefabs.Length == 0 || prefabs.Any(p => p == null))
        {
            Debug.LogError("[PEDESTRES] Prefabs não encontrados em " + nome);
            return;
        }

        var go = new GameObject(nome);
        go.transform.SetParent(parent, false);
        var ctrl = go.AddComponent<PedestrianSystemController>();
        ctrl.pedestrianPrefab = prefabs[0];
        ctrl.pedestrianPrefabs = prefabs;
        ctrl.nodesParent = nos;
        ctrl.pedestrianNumber = quantidade;
        ctrl.minimumSpeed = velMin;
        ctrl.maximumSpeed = velMax;
        ctrl.seed = seed;
        ctrl.spawnJitter = 1.2f;
        ctrl.hasWaitTime = espera;
        ctrl.minimumWaitTime = espera ? 0.25f : 0f;
        ctrl.maximumWaitTime = espera ? 1.1f : 0f;
        ctrl.useRandomColor = false;
        EditorUtility.SetDirty(ctrl);
    }

    /// <summary>Extensão das malhas de pedestres; evita o vão da rua transversal.</summary>
    private static IEnumerable<float> FaixasXPedestres()
    {
        for (float x = -180f; x <= -24f; x += 12f) yield return x;
        yield return -16f;
        yield return 16f;
        for (float x = 24f; x <= 180f; x += 12f) yield return x;
    }

    internal static void CriarRotaPedestresPrincipais(Transform parent, TrafficLight semaforo)
    {
        const float yCalcada = 0.15f;
        const float yPista = 0.02f;
        const float yRefugio = 0.18f;
        // 15 m por travessia a ~1,15 m/s = 13,0 s. A folga impede entrar no fim do vermelho.
        const float minTravessia = 13.2f;
        const float minSaidaPista = 2.5f;

        var nos = new GameObject("Nos_Passagem_Paulista");
        nos.transform.SetParent(parent, false);

        // Calçadas norte e sul por toda a extensão visível da avenida (x = -180..180).
        var norte = new List<GameObject>();
        var sul = new List<GameObject>();
        foreach (float x in FaixasXPedestres())
        {
            string sx = (x < 0f ? "M" : "P") + Mathf.Abs(x).ToString("000");
            norte.Add(CriarNoPedestre(nos.transform, "No_Norte_X" + sx,
                                      new Vector3(x, yCalcada, -16.7f), true, null, 0f));
            sul.Add(CriarNoPedestre(nos.transform, "No_Sul_X" + sx,
                                    new Vector3(x, yCalcada, 16.7f), true, null, 0f));
        }
        for (int i = 0; i < norte.Count - 1; i++)
        {
            LigarNos(norte[i], norte[i + 1]);
            LigarNos(sul[i], sul[i + 1]);
        }

        // Duas travessias dentro do zebrado (x = ±11), cada uma com parada no canteiro
        // central (faixa de segurança/refúgio). Só abrem no vermelho veicular.
        int idxOeste = norte.FindIndex(go => Mathf.Approximately(go.transform.position.x, -16f));
        int idxLeste = norte.FindIndex(go => Mathf.Approximately(go.transform.position.x, 16f));
        foreach (float x in new[] { -11f, 11f })
        {
            bool oeste = x < 0f;
            string sx = oeste ? "Oeste" : "Leste";
            int idx = oeste ? idxOeste : idxLeste;
            int idxAnel = Mathf.Clamp(idx + (oeste ? -1 : 1), 0, norte.Count - 1);

            var bn = CriarNoPedestre(nos.transform, "No_Borda_Norte_" + sx,
                                     new Vector3(x, yCalcada, -15f), false, semaforo, minTravessia);
            var ni = CriarNoPedestre(nos.transform, "No_Faixa_Norte_Inicio_" + sx,
                                     new Vector3(x, yPista, -12f), false, semaforo, minSaidaPista, true);
            var nf = CriarNoPedestre(nos.transform, "No_Faixa_Norte_Fim_" + sx,
                                     new Vector3(x, yPista, -2.4f), false, semaforo, minSaidaPista, true);
            var refugio = CriarNoPedestre(nos.transform, "No_Refugio_Canteiro_" + sx,
                                          new Vector3(x, yRefugio, 0f), false, semaforo, minTravessia, true);
            var si = CriarNoPedestre(nos.transform, "No_Faixa_Sul_Inicio_" + sx,
                                     new Vector3(x, yPista, 2.4f), false, semaforo, minSaidaPista, true);
            var sf = CriarNoPedestre(nos.transform, "No_Faixa_Sul_Fim_" + sx,
                                     new Vector3(x, yPista, 12f), false, semaforo, minSaidaPista, true);
            var bs = CriarNoPedestre(nos.transform, "No_Borda_Sul_" + sx,
                                     new Vector3(x, yCalcada, 15f), false, semaforo, minTravessia);

            LigarNos(bn, ni); LigarNos(ni, nf); LigarNos(nf, refugio);
            LigarNos(refugio, si); LigarNos(si, sf); LigarNos(sf, bs);
            LigarNos(bn, norte[idx]); LigarNos(bn, norte[idxAnel]);
            LigarNos(bs, sul[idx]); LigarNos(bs, sul[idxAnel]);
        }

        // Calçadas da rua transversal (x = ±16,7) ampliam a caminhada perto do cruzamento.
        foreach (float x in new[] { -16.7f, 16.7f })
        {
            bool oeste = x < 0f;
            string sx = oeste ? "Oeste" : "Leste";
            int idx = oeste ? idxOeste : idxLeste;
            foreach (bool ladoNorte in new[] { true, false })
            {
                string sl = ladoNorte ? "Norte" : "Sul";
                GameObject anterior = ladoNorte ? norte[idx] : sul[idx];
                var zs = ladoNorte ? new[] { -22f, -30f, -38f, -44f }
                                   : new[] { 22f, 30f, 38f, 44f };
                for (int i = 0; i < zs.Length; i++)
                {
                    var no = CriarNoPedestre(nos.transform,
                        "No_Transv_" + sx + "_" + sl + "_" + (i + 1).ToString("00"),
                        new Vector3(x, yCalcada, zs[i]), true, null, 0f);
                    LigarNos(anterior, no);
                    anterior = no;
                }
            }
        }

        CriarControladorPedestres(parent, "Controlador_Pedestres_Passagem",
            PrefabsPedestres(1, 6), nos, 90, 1.15f, 1.45f, 77, true);

        Debug.Log("[PEDESTRES] Malha ampliada: calçadas x=-180..180, 2 travessias com refúgio " +
                  "(faixa de segurança) e semáforo. 90 NPCs.");
    }

    internal static void CriarRotaPedestresCasuais(Transform parent)
    {
        const float y = 0.15f;
        var nos = new GameObject("Nos_Calcada_Sul");
        nos.transform.SetParent(parent, false);

        var filas = new[] { new List<GameObject>(), new List<GameObject>() };
        int contador = 0;
        foreach (float x in FaixasXPedestres())
        {
            for (int f = 0; f < filas.Length; f++)
            {
                float z = f == 0 ? 17.4f : 19.2f;
                var no = CriarNoPedestre(nos.transform,
                    "No_Sul_Casual_" + (++contador).ToString("00") + "_F" + (f + 1),
                    new Vector3(x, y, z), true, null, 0f);
                filas[f].Add(no);
            }
        }
        for (int f = 0; f < filas.Length; f++)
            for (int i = 0; i < filas[f].Count - 1; i++)
                LigarNos(filas[f][i], filas[f][i + 1]);
        for (int i = 0; i < filas[0].Count; i++)
            LigarNos(filas[0][i], filas[1][i]);

        CriarControladorPedestres(parent, "Controlador_Pedestres_Casuais",
            PrefabsPedestres(7, 9), nos, 60, 0.85f, 1.15f, 991, true);

        Debug.Log("[PEDESTRES] Rota casual ampliada: 2 filas na calçada sul (60 NPCs casuais).");
    }

    private static Renderer Lampada(Transform parent, string nome, Vector3 pos, Material mat)
    {
        return Lampada(parent, nome, pos, new Vector3(0.3f, 0.3f, 0.16f), mat);
    }

    private static Renderer Lampada(Transform parent, string nome, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = Prim(parent, PrimitiveType.Sphere, nome, pos, scale, mat, LayerObstacle, false);
        return go.GetComponent<Renderer>();
    }

    private static void CriarRampa(Transform root, string nome, float x0, float x1,
                                   float z0, float z1, float y0, float y1, Material mat)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(root, false);
        go.layer = LayerRamp;

        var v = new[]
        {
            new Vector3(x0, y0, z0), new Vector3(x1, y0, z0),
            new Vector3(x1, y1, z1), new Vector3(x0, y1, z1)
        };
        var mesh = new Mesh { name = nome + "Mesh" };
        mesh.vertices = v;
        mesh.triangles = new[] { 0, 3, 1, 1, 3, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        var col = go.AddComponent<MeshCollider>();
        col.sharedMesh = mesh;
    }

    // ------------------------------------------------------------ integração

    private static void ConfigurarSimuladorXR(Scene scene)
    {
        // O simulador é o controle de câmera por mouse no Editor. Só a UI de
        // opções dele lança ArgumentOutOfRangeException sem dispositivos XR:
        // removemos essa UI e mantemos o mouse funcionando.
        // O translate por teclado do simulador também é removido: o movimento
        // já é feito pelo DirectLocomotion a 0,97 m/s, e os dois somados
        // duplicariam a velocidade no Editor.
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()
                     .Where(g => g.scene == scene && g.name == "XR Device Simulator"))
        {
            go.SetActive(true);

            var simulador = go.GetComponent("XRDeviceSimulator");
            if (simulador != null)
            {
                var so = new SerializedObject(simulador);
                foreach (var nome in new[]
                         {
                             "m_DeviceSimulatorUI",
                             "m_KeyboardXTranslateAction",
                             "m_KeyboardYTranslateAction",
                             "m_KeyboardZTranslateAction"
                         })
                {
                    var prop = so.FindProperty(nome);
                    if (prop != null) prop.objectReferenceValue = null;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (go.GetComponent<SimuladorXREditorOnly>() == null)
                go.AddComponent<SimuladorXREditorOnly>();
            EditorUtility.SetDirty(go);
            Debug.Log("[FASE2] XR Device Simulator ativo (sem UI/translate duplo) em " + scene.name);
        }
    }

    private static void AjustarCena(Scene scene)
    {
        ConfigurarSimuladorXR(scene);

        // Rig começa na calçada norte, olhando para a faixa (+Z).
        var rig = ObjNaCena(scene, "XR Origin (VR)");
        if (rig == null) rig = CompNaCena<DirectLocomotion>(scene)?.gameObject;
        if (rig != null)
        {
            rig.transform.position = new Vector3(0f, 0.35f, -(MeiaPista + 3f));
            rig.transform.rotation = Quaternion.identity;
            Debug.Log("[FASE2] Rig posicionado na calçada: " + rig.transform.position);
        }

        var rampFollow = CompNaCena<RampGroundFollow>(scene);
        if (rampFollow != null)
        {
            rampFollow.rampLayer = 1 << LayerRamp;
            rampFollow.rigAboveSurface = 0.2f;
            EditorUtility.SetDirty(rampFollow);
        }

        // Moedas também podem nascer sobre asfalto (6) e calçada/rampas (8).
        var spawner = CompNaCena<CoinSpawner>(scene);
        if (spawner != null)
        {
            spawner.trackMask = (1 << LayerTrack) | (1 << LayerRamp);
            spawner.heightAboveFloor = 1.05f;
            spawner.trackRaycastHeight = 2f;
            spawner.trackRaycastDistance = 6f;
            spawner.gridSpawn = true;
            spawner.gridSpacing = 6f;
            EditorUtility.SetDirty(spawner);
        }

        // Troca vento/pássaros pelo áudio real da Avenida Paulista em loop.
        var audio = ObjNaCena(scene, "Audio Source");
        if (audio != null)
        {
            foreach (var src in audio.GetComponents<AudioSource>())
            {
                src.enabled = false;
                EditorUtility.SetDirty(src);
            }
        }

        var antigoUrbano = ObjNaCena(scene, "Audio Urbano");
        if (antigoUrbano != null) UnityEngine.Object.DestroyImmediate(antigoUrbano);
        var antigoAmbiente = ObjNaCena(scene, "Audio Ambiente Paulista");
        if (antigoAmbiente != null) UnityEngine.Object.DestroyImmediate(antigoAmbiente);

        var ambiente = new GameObject("Audio Ambiente Paulista");
        if (audio != null) ambiente.transform.SetParent(audio.transform, false);
        var fonte = ambiente.AddComponent<AudioSource>();
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPaulista);
        if (clip != null)
        {
            fonte.clip = clip;
            fonte.loop = true;
            fonte.playOnAwake = true;
            fonte.spatialBlend = 0f; // ambiente envolvente, como o vento da Fase 1
            fonte.volume = 0.35f;
            Debug.Log("[FASE2] Áudio da Paulista em loop: " + clip.name +
                      " (" + clip.length.ToString("F1") + " s).");
        }
        else
        {
            Debug.LogWarning("[FASE2] Áudio da Paulista não encontrado: " + AudioPaulista);
        }
        EditorUtility.SetDirty(fonte);

        // A cidade vai a 5 km: o far clip precisa alcançá-la e a névoa
        // precisa ser mais leve, senão os prédios desaparecem antes de 2 km.
        foreach (var cam in Resources.FindObjectsOfTypeAll<Camera>()
                     .Where(c => c.gameObject.scene == scene))
        {
            cam.farClipPlane = RaioCidade + 1000f;
            EditorUtility.SetDirty(cam);
        }

        RenderSettings.fogColor = new Color(0.64f, 0.69f, 0.74f);
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.00028f;

        var ciclo = CompNaCena<DayNightCycle>(scene);
        if (ciclo != null)
        {
            ciclo.dayDurationMinutes = 0f;
            ciclo.timeOfDay = 16f;
            EditorUtility.SetDirty(ciclo);
        }
    }

    private static void AdicionarBotaoFase(Scene scene)
    {
        var painel = ObjNaCena(scene, "PainelMenu");
        var menu = CompNaCena<MenuPrincipal>(scene);
        if (painel == null || menu == null)
        {
            Debug.LogError("[FASE2] Menu não encontrado na cena " + scene.name);
            return;
        }

        var fase = painel.transform.Find("BotaoFase");
        GameObject go;
        if (fase == null)
        {
            var start = painel.transform.Find("BotaoStart");
            Sprite sprite = null;
            Font fonte = null;
            if (start != null)
            {
                var imgStart = start.GetComponent<Image>();
                if (imgStart != null) sprite = imgStart.sprite;
                var txtStart = start.GetComponentInChildren<Text>();
                if (txtStart != null) fonte = txtStart.font;
            }

            go = new GameObject("BotaoFase", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(painel.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -225f);
            rt.sizeDelta = new Vector2(430f, 64f);

            var img = go.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.color = new Color(0.09f, 0.34f, 0.50f, 1f);
            }

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            btn.targetGraphic = img;
            var cores = btn.colors;
            cores.normalColor = new Color(0.09f, 0.34f, 0.50f, 1f);
            cores.highlightedColor = new Color(0.15f, 0.48f, 0.68f, 1f);
            cores.pressedColor = new Color(0.06f, 0.23f, 0.35f, 1f);
            cores.selectedColor = cores.normalColor;
            btn.colors = cores;

            var txtGo = new GameObject("Texto", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var txt = txtGo.GetComponent<Text>();
            txt.font = fonte;
            txt.text = "FASE 2 · SÃO PAULO";
            txt.color = new Color(0.94f, 0.98f, 1f, 1f);
            txt.fontSize = 26;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 20;
            txt.resizeTextMaxSize = 28;
            txtGo.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.4f);

            Debug.Log("[FASE2] Botão de fase criado em " + scene.name);
        }
        else go = fase.gameObject;

        menu.botaoFase = go.GetComponent<Button>();
        menu.textoFase = go.GetComponentInChildren<Text>();
        EditorUtility.SetDirty(menu);
    }

    private static void AdicionarAoBuildSettings()
    {
        var cenas = EditorBuildSettings.scenes.ToList();
        if (!cenas.Any(s => s.path == CenaFase2))
            cenas.Add(new EditorBuildSettingsScene(CenaFase2, true));
        else
            cenas.Find(s => s.path == CenaFase2).enabled = true;
        EditorBuildSettings.scenes = cenas.ToArray();
        Debug.Log("[FASE2] Build Settings atualizado (" + cenas.Count + " cenas).");
    }

    // ---------------------------------------------------------------- helpers

    private static GameObject ObjNaCena(Scene scene, string nome)
    {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(g => g.name == nome && g.scene.IsValid() && g.scene == scene);
    }

    private static T CompNaCena<T>(Scene scene) where T : Component
    {
        return Resources.FindObjectsOfTypeAll<T>()
            .FirstOrDefault(c => c.gameObject.scene.IsValid() && c.gameObject.scene == scene);
    }

    private static GameObject Prim(Transform parent, PrimitiveType tipo, string nome, Vector3 pos,
                                   Vector3 scale, Material mat, int layer, bool colisor)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nome;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.layer = layer;
        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        if (!colisor)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
        }
        return go;
    }

    private static Material MakeLit(string path, Texture2D albedo, Texture2D normal, Vector2 tiling, float smooth, float metallic)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        foreach (var p in new[] { "_BaseMap", "_MainTex" })
        {
            if (!mat.HasProperty(p)) continue;
            mat.SetTexture(p, albedo);
            mat.SetTextureScale(p, tiling);
        }
        if (mat.HasProperty("_BumpMap") && normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale", 0.8f);
        }
        SetScalar(mat, "_Smoothness", smooth);
        SetScalar(mat, "_Glossiness", smooth);
        SetScalar(mat, "_Metallic", metallic);
        SetScalar(mat, "_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MakeCor(string path, Color cor, float smooth, float metallic)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        SetScalar(mat, "_BaseColor", cor);
        SetScalar(mat, "_Color", cor);
        SetScalar(mat, "_Smoothness", smooth);
        SetScalar(mat, "_Glossiness", smooth);
        SetScalar(mat, "_Metallic", metallic);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MakeEmissiva(string path)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.EnableKeyword("_EMISSION");
        SetScalar(mat, "_BaseColor", new Color(0.12f, 0.12f, 0.12f));
        SetScalar(mat, "_Color", new Color(0.12f, 0.12f, 0.12f));
        SetScalar(mat, "_EmissionColor", Color.black);
        SetScalar(mat, "_Smoothness", 0.6f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetScalar(Material mat, string prop, object valor)
    {
        if (!mat.HasProperty(prop)) return;
        if (valor is Color c) mat.SetColor(prop, c);
        else if (valor is float f) mat.SetFloat(prop, f);
    }

    private static Texture2D SaveTex(string path, int size, Color[] pixels, bool normal)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, normal);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.maxTextureSize = 1024;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static float[] Noise(int size, int cells, int octaves, int seed)
    {
        var result = new float[size * size];
        float amp = 1f, total = 0f;
        for (int o = 0; o < octaves; o++)
        {
            var rng = new System.Random(seed + o * 71);
            var lattice = new float[cells * cells];
            for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rng.NextDouble();
            for (int y = 0; y < size; y++)
            {
                float fy = (float)y / size * cells;
                int y0 = (int)fy % cells;
                int y1 = (y0 + 1) % cells;
                float ty = fy - (int)fy;
                ty = ty * ty * (3f - 2f * ty);
                for (int x = 0; x < size; x++)
                {
                    float fx = (float)x / size * cells;
                    int x0 = (int)fx % cells;
                    int x1 = (x0 + 1) % cells;
                    float tx = fx - (int)fx;
                    tx = tx * tx * (3f - 2f * tx);
                    float a = Mathf.Lerp(lattice[y0 * cells + x0], lattice[y0 * cells + x1], tx);
                    float b = Mathf.Lerp(lattice[y1 * cells + x0], lattice[y1 * cells + x1], tx);
                    result[y * size + x] += Mathf.Lerp(a, b, ty) * amp;
                }
            }
            total += amp;
            amp *= 0.5f;
            cells *= 2;
        }
        for (int i = 0; i < result.Length; i++) result[i] /= total;
        return result;
    }

    private static Color[] NormalFromHeight(float[] h, int size, float strength)
    {
        var result = new Color[h.Length];
        for (int y = 0; y < size; y++)
        {
            int yd = (y - 1 + size) % size, yu = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xl = (x - 1 + size) % size, xr = (x + 1) % size;
                var n = new Vector3((h[y * size + xl] - h[y * size + xr]) * strength,
                                    (h[yd * size + x] - h[yu * size + x]) * strength, 1f).normalized;
                result[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }
        return result;
    }
}
