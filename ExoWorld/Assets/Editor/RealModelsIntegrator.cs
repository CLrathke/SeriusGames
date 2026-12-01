using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Integra os modelos 3D reais baixados pelo usuário na Fase 2 (São Paulo):
/// - MASP (FBX nativo, texturas reduzidas para 2K)
/// - Volvo S60 2019 (GLB convertido para OBJ+MTL+texturas)
/// - Ônibus Millennium B10 (OBJ+MTL, geometria espúria removida)
/// A cena continua leve: nenhum colisor novo é adicionado ao caminho do paciente.
/// </summary>
public static class RealModelsIntegrator
{
    private const string MaspPath = "Assets/Urban/Models/MASP/MASP.fbx";
    private const string VolvoPath = "Assets/Urban/Models/VolvoS60/S602019.obj";
    private const string OnibusPath = "Assets/Urban/Models/Onibus/Millennium.obj";
    private const string TexturaRotor = "Assets/Urban/Models/VolvoS60/textures/tex_05_rotor_j.png";
    private const string TexturaPneu = "Assets/Urban/Models/VolvoS60/textures/tex_07_tire_j.png";
    private const string CromoPath = "Assets/Urban/Cromo.mat";
    private const string MaspMateriaisDir = "Assets/Urban/Models/MASP/Materiais";
    private const int LayerObstacle = 9;
    private static Material materialCromoCache;

    // Pinturas alternadas para as duas vias ficarem visualmente distintas.
    private static readonly Color[] CoresCarros =
    {
        new Color(0.05f, 0.20f, 0.48f), // azul
        new Color(0.72f, 0.74f, 0.77f), // prata
        new Color(0.92f, 0.93f, 0.94f), // branco
        new Color(0.48f, 0.04f, 0.05f), // vermelho
        new Color(0.07f, 0.08f, 0.10f), // preto
        new Color(0.08f, 0.34f, 0.20f)  // verde
    };

    [MenuItem("Tools/EXOWORLD/Integrar modelos reais na Fase 2")]
    public static void IntegrarMenu()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            "Assets/Scenes/Fase2_SaoPaulo.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
        Transform cidade = null;
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            if (go.scene == scene && go.name == "[ 2. CIDADE ]") { cidade = go.transform; break; }
        if (cidade == null) { Debug.LogError("[MODELOS] Root [ 2. CIDADE ] não encontrado."); return; }

        Integrar(cidade);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[MODELOS] Integração concluída e cena salva.");
    }

    /// <summary>Chamado pelo UrbanPhaseCreator ao reconstruir a cidade.</summary>
    public static void Integrar(Transform cidade)
    {
        Debug.Log("=== INTEGRAÇÃO DOS MODELOS REAIS ===");
        var masp = AssetDatabase.LoadAssetAtPath<GameObject>(MaspPath);
        var volvo = AssetDatabase.LoadAssetAtPath<GameObject>(VolvoPath);
        var onibus = AssetDatabase.LoadAssetAtPath<GameObject>(OnibusPath);

        if (masp == null) Debug.LogError("[MODELOS] MASP não importado: " + MaspPath);
        if (volvo == null) Debug.LogError("[MODELOS] Volvo não importado: " + VolvoPath);
        if (onibus == null) Debug.LogError("[MODELOS] Ônibus não importado: " + OnibusPath);

        ColocarMasp(cidade, masp);
        SubstituirCarros(cidade, volvo);
        AdicionarOnibus(cidade, onibus);
        // A nuvem de pontos da Paulista foi retirada: ela nao aparecia e
        // custava ~727 mil verticos por frame.
        Debug.Log("=== FIM MODELOS REAIS ===");
    }

    private static void ColocarMasp(Transform cidade, GameObject prefab)
    {
        if (prefab == null) return;
        var antigo = cidade.Find("MASP_Real");
        if (antigo != null) Object.DestroyImmediate(antigo.gameObject);

        // Abre espaço na fileira norte para o MASP (a pista agora tem 27,4 m).
        foreach (var nome in new[] { "Predio_N2", "Predio_N3", "Predio_N4" })
        {
            var p = cidade.Find(nome);
            if (p != null) { Object.DestroyImmediate(p.gameObject); Debug.Log("[MODELOS] Removido " + nome + " para o MASP."); }
        }

        var go = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        go.name = "MASP_Real";
        go.transform.SetParent(cidade, false);
        go.transform.localScale = Vector3.one * 2f; // 15 m -> 30 m de fachada
        go.transform.localRotation = Quaternion.identity;

        // O FBX traz uma Camera e uma Light dentro da hierarquia. Sem desempacotar
        // o prefab, a remoção do componente não persiste na cena e a câmera
        // renderiza por cima da câmera do jogador (imagem dupla + queda de FPS).
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely,
                                           InteractionMode.AutomatedAction);

        int removidos = 0;
        foreach (var c in go.GetComponentsInChildren<Camera>(true))
        { Object.DestroyImmediate(c.gameObject); removidos++; }
        foreach (var l in go.GetComponentsInChildren<Light>(true))
        { Object.DestroyImmediate(l.gameObject); removidos++; }
        RemoverColisores(go);

        // O MASP fica na lado norte da avenida, junto a calcada e voltado
        // para a pista — nao no meio da fileira de predios.
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        float profundidade = 0f;
        if (renderers.Length > 0)
        {
            var limites = renderers[0].bounds;
            foreach (var r in renderers) limites.Encapsulate(r.bounds);
            profundidade = limites.size.z;
        }
        // Borda sul do MASP fica 30 cm atras do meio-fio norte (z = -13,7).
        // Com a pista de 27,4 m, o valor antigo (-12,5) deixava o predio
        // invadindo a faixa de onibus.
        float zCentro = -14f - profundidade * 0.5f;
        Centralizar(go, new Vector3(-20f, 0f, zCentro), 0.15f);
        int materiais = AplicarMateriaisOpacosMasp(go);
        Debug.Log("[MODELOS] MASP posicionado em " + go.transform.position +
                  " (lado norte da via, profundidade " + profundidade.ToString("F1") +
                  " m; componentes de cena removidos: " + removidos +
                  "; materiais opacos: " + materiais + ")");
    }

    /// <summary>
    /// Os materiais embutidos no FBX do MASP vieram como Transparent com alfa baixo
    /// (as colunas vermelhas, por exemplo, têm alfa 0,326). Esta rotina copia a
    /// aparência — RGB e texturas — para materiais URP/Lit opacos, sem tocar em
    /// nenhuma posição, rotação ou escala do objeto na cena.
    /// </summary>
    public static int AplicarMateriaisOpacosMasp(GameObject masp)
    {
        if (masp == null) return 0;

        if (!AssetDatabase.IsValidFolder(MaspMateriaisDir))
            AssetDatabase.CreateFolder("Assets/Urban/Models/MASP", "Materiais");

        int alterados = 0;
        foreach (var r in masp.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) continue;

            bool mudou = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var atual = mats[i];
                if (atual == null) continue;
                // Já corrigido: não recria nem altera o material novamente.
                if (atual.name.StartsWith("MASP_") && atual.name.EndsWith("_Opaque")) continue;

                string nome = NomeMaterialMasp(atual.name);
                string caminho = MaspMateriaisDir + "/" + nome + ".mat";
                var opaco = AssetDatabase.LoadAssetAtPath<Material>(caminho);
                if (opaco == null)
                {
                    opaco = CriarMaterialOpaque(atual, nome);
                    AssetDatabase.CreateAsset(opaco, caminho);
                }
                else
                {
                    CopiarAparenciaMasp(atual, opaco, nome);
                }

                mats[i] = opaco;
                mudou = true;
                alterados++;
            }
            if (mudou) r.sharedMaterials = mats;
        }

        AssetDatabase.SaveAssets();
        return alterados;
    }

    private static string NomeMaterialMasp(string nomeOriginal)
    {
        switch (nomeOriginal)
        {
            case "Material": return "MASP_Teto_Opaque";
            case "Material.001": return "MASP_Janelas_01_Opaque";
            case "Material.002": return "MASP_Janelas_02_Opaque";
            case "Material.003": return "MASP_Colunas_Opaque";
            default: return "MASP_" + nomeOriginal.Replace(".", "_") + "_Opaque";
        }
    }

    private static Material CriarMaterialOpaque(Material origem, string nome)
    {
        var shader = origem.shader != null ? origem.shader : Shader.Find("Universal Render Pipeline/Lit");
        var material = new Material(shader);
        CopiarAparenciaMasp(origem, material, nome);
        return material;
    }

    private static void CopiarAparenciaMasp(Material origem, Material destino, string nome)
    {
        if (origem.shader != null) destino.shader = origem.shader;
        destino.CopyPropertiesFromMaterial(origem);
        destino.name = nome;

        foreach (var prop in new[] { "_BaseColor", "_Color" })
        {
            if (!destino.HasProperty(prop)) continue;
            var cor = destino.GetColor(prop);
            cor.a = 1f;
            destino.SetColor(prop, cor);
        }

        // URP/Lit opaco: sem alpha blend, com depth write e na fila Geometry.
        destino.SetFloat("_Surface", 0f);
        destino.SetFloat("_Blend", 0f);
        destino.SetFloat("_SrcBlend", 1f);   // One
        destino.SetFloat("_DstBlend", 0f);   // Zero
        destino.SetFloat("_ZWrite", 1f);
        destino.SetFloat("_AlphaClip", 0f);
        destino.SetFloat("_Cull", 2f);       // Back
        destino.SetFloat("_AlphaToMask", 0f);
        destino.SetOverrideTag("RenderType", "Opaque");
        destino.renderQueue = 2000;
        destino.DisableKeyword("_ALPHATEST_ON");
        destino.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        destino.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(destino);
    }

    private static void SubstituirCarros(Transform cidade, GameObject prefab)
    {
        if (prefab == null) return;

        var trafegoObj = cidade.Find("Trafego_Urbano");
        var trafego = trafegoObj != null ? trafegoObj.GetComponent<UrbanTraffic>() : null;
        var centrosRodas = CentrosRodasCarro(prefab);
        var carros = cidade.Cast<Transform>()
            .Where(t => t.name.StartsWith("Carro_Leste_") || t.name.StartsWith("Carro_Oeste_"))
            .OrderBy(t => t.name).ToArray();

        int indice = 0;
        foreach (var carro in carros)
        {
            foreach (Transform filho in carro.Cast<Transform>().ToArray())
                Object.DestroyImmediate(filho.gameObject);

            var inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (inst == null) continue;
            inst.name = "VolvoS60_" + carro.name;
            inst.transform.SetParent(carro, false);
            inst.transform.localPosition = Vector3.zero;
            // No Volvo S60 a frente é o extremo -Z (as lanternas vermelhas
            // ficam em +Z). O tráfego anda no eixo X, então -90° alinha a
            // frente com +X. O root "Carro_Oeste_" já traz 180°.
            // As rodas também precisam inverter o sinal de giro (vide cfg).
            inst.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            inst.transform.localScale = Vector3.one;
            RemoverColisores(inst);
            CorrigirMateriaisVolvo(inst, CoresCarros[indice % CoresCarros.Length]);
            AjustarPiso(inst, 0f);

            var rodas = CriarRodas(inst, centrosRodas, MaterialCromo(), 0.34f);
            var cfg = trafego != null && trafego.carros != null
                ? trafego.carros.FirstOrDefault(c => c != null && c.transform == carro)
                : null;
            if (cfg != null)
            {
                cfg.rodas = rodas;
                cfg.raioRoda = 0.34f;
                cfg.sinalGiroRodas = -1f;
                EditorUtility.SetDirty(trafego);
            }
            indice++;
        }
        Debug.Log("[MODELOS] " + indice + " Volvo S60 com pintura alternada, texturas corrigidas e rodas animadas.");
    }

    /// <summary>
    /// O importador OBJ usava tex_00_inter (interior) como fallback em vidros,
    /// pneus e discos, e deixava a pintura com um decalque. Aqui cada submesh
    /// recebe a textura correta e a pintura ganha uma cor própria por carro.
    /// </summary>
    private static void CorrigirMateriaisVolvo(GameObject inst, Color cor)
    {
        var rotor = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturaRotor);
        var pneu = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturaPneu);

        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            if (mats == null) continue;

            for (int i = 0; i < mats.Length; i++)
            {
                var mat = mats[i];
                if (mat == null) continue;

                switch (mat.name)
                {
                    case "Material.011": // pintura da carroceria
                        var pintura = new Material(mat)
                        {
                            name = "Pintura_Volvo_" + ColorUtility.ToHtmlStringRGB(cor)
                        };
                        DefinirTextura(pintura, null);
                        if (pintura.HasProperty("_BaseColor")) pintura.SetColor("_BaseColor", cor);
                        if (pintura.HasProperty("_Color")) pintura.SetColor("_Color", cor);
                        if (pintura.HasProperty("_Metallic")) pintura.SetFloat("_Metallic", 0.35f);
                        if (pintura.HasProperty("_Smoothness")) pintura.SetFloat("_Smoothness", 0.82f);
                        mats[i] = pintura;
                        break;

                    case "mat_0000_rotor_j":
                        mats[i] = ClonarComTextura(mat, rotor, "Rotor_Volvo");
                        break;

                    case "Material.012":
                    case "mat_0001_tire_j":
                        mats[i] = ClonarComTextura(mat, pneu, "Pneu_Volvo");
                        break;

                    case "mat_0001_glass_ex":
                        var vidro = new Material(mat) { name = "Vidro_Volvo" };
                        DefinirTextura(vidro, null);
                        if (vidro.HasProperty("_BaseColor"))
                            vidro.SetColor("_BaseColor", new Color(0.10f, 0.16f, 0.22f, 1f));
                        if (vidro.HasProperty("_Smoothness")) vidro.SetFloat("_Smoothness", 0.95f);
                        mats[i] = vidro;
                        break;
                }
            }
            r.sharedMaterials = mats;
        }
    }

    private static void DefinirTextura(Material mat, Texture textura)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", textura);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", textura);
        EditorUtility.SetDirty(mat);
    }

    /// <summary>
    /// Clona o material para não alterar o asset compartilhado pelo modelo e
    /// aplica a textura correta apenas na instância deste carro.
    /// </summary>
    private static Material ClonarComTextura(Material origem, Texture textura, string nome)
    {
        if (origem == null) return null;
        var copia = new Material(origem) { name = nome };
        DefinirTextura(copia, textura);
        return copia;
    }

    private static void AdicionarOnibus(Transform cidade, GameObject prefab)
    {
        if (prefab == null) return;
        var trafegoObj = cidade.Find("Trafego_Urbano");
        var trafego = trafegoObj != null ? trafegoObj.GetComponent<UrbanTraffic>() : null;
        if (trafego == null) { Debug.LogError("[MODELOS] UrbanTraffic não encontrado."); return; }

        var lista = new List<UrbanTraffic.Carro>();
        if (trafego.carros != null) lista.AddRange(trafego.carros.Where(c => c != null && c.transform != null));

        // Remove ônibus anterior para permitir reexecução.
        lista.RemoveAll(c => c.nome != null && c.nome.StartsWith("Onibus_"));

        var config = new[]
        {
            // Faixa exclusiva de ônibus: 3,3 m junto à borda externa de cada pista.
            // A frente do Millennium está em -Z: para andar para +X ele precisa de
            // rotação 270 (-90); para -X, rotação 90. As rodas giram com sinal -1,
            // o mesmo do Volvo, já que os dois modelos têm a frente em -Z.
            new { Nome = "Onibus_Leste", X = 42f, Z = -12.05f, Sentido = 1, Linha = -15.5f, Vel = 3.3f, Rot = 270f, Giro = -1f },
            new { Nome = "Onibus_Oeste", X = -42f, Z = 12.05f, Sentido = -1, Linha = 15.5f, Vel = 3.5f, Rot = 90f, Giro = -1f }
        };

        foreach (var cfg in config)
        {
            var antigo = cidade.Find(cfg.Nome);
            if (antigo != null) Object.DestroyImmediate(antigo.gameObject);

            var root = new GameObject(cfg.Nome);
            root.transform.SetParent(cidade, false);
            root.transform.localPosition = new Vector3(cfg.X, 0f, cfg.Z);
            root.transform.localRotation = Quaternion.identity;

            var inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            inst.name = "Millennium_B10";
            inst.transform.SetParent(root.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, cfg.Rot, 0f);
            inst.transform.localScale = Vector3.one;
            RemoverColisores(inst);
            AjustarPiso(inst, 0f);
            var rodas = CriarRodas(inst, CentrosRodasOnibus(), MaterialCromo(), 0.46f);

            lista.Add(new UrbanTraffic.Carro
            {
                nome = cfg.Nome,
                transform = root.transform,
                sentido = cfg.Sentido,
                velocidade = cfg.Vel,
                linhaParadaX = cfg.Linha,
                rodas = rodas,
                raioRoda = 0.46f,
                sinalGiroRodas = cfg.Giro
            });
        }

        trafego.carros = lista.ToArray();
        EditorUtility.SetDirty(trafego);
        Debug.Log("[MODELOS] 2 ônibus Millennium adicionados ao tráfego (" + trafego.carros.Length + " veículos).");
    }

    private static Material MaterialCromo()
    {
        if (materialCromoCache != null) return materialCromoCache;
        materialCromoCache = AssetDatabase.LoadAssetAtPath<Material>(CromoPath);
        if (materialCromoCache == null)
        {
            materialCromoCache = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "CromoRodas"
            };
            if (materialCromoCache.HasProperty("_BaseColor"))
                materialCromoCache.SetColor("_BaseColor", new Color(0.72f, 0.74f, 0.77f));
            if (materialCromoCache.HasProperty("_Metallic"))
                materialCromoCache.SetFloat("_Metallic", 0.85f);
            if (materialCromoCache.HasProperty("_Smoothness"))
                materialCromoCache.SetFloat("_Smoothness", 0.8f);
        }
        return materialCromoCache;
    }

    /// <summary>
    /// Localiza as quatro rodas pelo submesh de pneu do Volvo. Os centros vêm
    /// da malha importada, não de valores chumbados no código.
    /// </summary>
    private static Vector3[] CentrosRodasCarro(GameObject prefab)
    {
        var filtro = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
        var renderer = prefab != null ? prefab.GetComponentInChildren<MeshRenderer>() : null;
        if (filtro != null && renderer != null)
        {
            var mesh = filtro.sharedMesh;
            var mats = renderer.sharedMaterials;
            int sub = -1;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name == "mat_0001_tire_j") { sub = i; break; }

            if (sub >= 0)
            {
                var indices = mesh.GetIndices(sub);
                var centros = new List<Vector3>();
                foreach (int sx in new[] { -1, 1 })
                    foreach (int sz in new[] { -1, 1 })
                    {
                        var pontos = indices.Select(i => mesh.vertices[i])
                            .Where(v => Mathf.Sign(v.x) == sx && Mathf.Sign(v.z) == sz)
                            .ToArray();
                        if (pontos.Length == 0) continue;
                        centros.Add(pontos.Aggregate(Vector3.zero, (a, v) => a + v) / pontos.Length);
                    }
                if (centros.Count == 4) return centros.ToArray();
            }
        }

        return new[]
        {
            new Vector3(-0.83f, 0.34f, -1.53f), new Vector3(0.83f, 0.34f, -1.53f),
            new Vector3(-0.83f, 0.34f, 1.36f), new Vector3(0.83f, 0.34f, 1.36f)
        };
    }

    /// <summary>O OBJ do ônibus não separa pneus por material; centros medidos na malha.</summary>
    private static Vector3[] CentrosRodasOnibus()
    {
        return new[]
        {
            new Vector3(-0.55f, 0.49f, -1.45f), new Vector3(0.55f, 0.49f, -1.43f),
            new Vector3(-0.55f, 0.47f, 2.17f), new Vector3(0.55f, 0.46f, 2.19f)
        };
    }

    /// <summary>
    /// Cria raios visíveis na face externa de cada roda. O GameObject da roda
    /// gira em torno do X local do modelo (o eixo), pelo UrbanTraffic.
    /// </summary>
    private static Transform[] CriarRodas(GameObject inst, Vector3[] centros, Material material, float raio)
    {
        var rodas = new List<Transform>();
        foreach (var centro in centros)
        {
            var roda = new GameObject("Roda_Giro");
            roda.transform.SetParent(inst.transform, false);
            roda.transform.localPosition = centro;
            roda.transform.localRotation = Quaternion.identity;

            float lado = Mathf.Sign(centro.x);
            for (int i = 0; i < 2; i++)
            {
                var raioObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(raioObj.GetComponent<Collider>());
                raioObj.name = i == 0 ? "Raio_A" : "Raio_B";
                raioObj.transform.SetParent(roda.transform, false);
                raioObj.transform.localPosition = new Vector3(lado * 0.075f, 0f, 0f);
                raioObj.transform.localRotation = Quaternion.Euler(i == 0 ? 0f : 90f, 0f, 0f);
                raioObj.transform.localScale = new Vector3(0.012f, raio * 1.7f, 0.035f);
                var r = raioObj.GetComponent<Renderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                raioObj.layer = LayerObstacle;
            }
            rodas.Add(roda.transform);
        }
        return rodas.ToArray();
    }

    private static void RemoverColisores(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            r.gameObject.layer = LayerObstacle;
    }

    /// <summary>Desloca o objeto para que a base encoste no piso.</summary>
    private static void AjustarPiso(GameObject go, float piso)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        float minY = float.MaxValue;
        foreach (var r in rs) minY = Mathf.Min(minY, r.bounds.min.y);
        go.transform.position += Vector3.up * (piso - minY);
    }

    /// <summary>Centraliza no X/Z e assenta no piso no Y.</summary>
    private static void Centralizar(GameObject go, Vector3 alvo, float piso)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var delta = alvo - b.center;
        delta.y = piso - b.min.y;
        go.transform.position += delta;
    }
}
