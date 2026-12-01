#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRCross;

/// <summary>
/// Importa a C400 (OBJ + PBR), cria o prefab com rodas separadas, coloca na
/// cena atrelada ao XR Origin e senta o NPC do EXO_WORLD no assento.
/// </summary>
public static class CadeiraC400Setup
{
    const string Modelos = "Assets/CadeiraC400/Models";
    const string Mats = "Assets/CadeiraC400/Materials";
    const string PrefabPath = "Assets/CadeiraC400/Prefabs/CadeiraC400.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string NpcPath = "Assets/VR_Cross/NPC/Urban/Prefabs/PedestreCasual_09.prefab";

    static readonly string[] NomesMats = {
        "azul","branco","c400","couro","espuma","laranja","logo","metal",
        "padrao","plastico","pneu","preto","verde","vermelho","vinho"
    };

    [MenuItem("VR_Cross/Configurar Cadeira C400 + NPC")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(Cena);
        AssetDatabase.Refresh();

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) { Debug.LogError("[C400] URP Lit nao encontrado"); return; }
        if (!AssetDatabase.IsValidFolder("Assets/CadeiraC400")) AssetDatabase.CreateFolder("Assets", "CadeiraC400");
        if (!AssetDatabase.IsValidFolder(Mats)) AssetDatabase.CreateFolder("Assets/CadeiraC400", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/CadeiraC400/Prefabs")) AssetDatabase.CreateFolder("Assets/CadeiraC400", "Prefabs");

        // ---------- materiais PBR ----------
        var materiais = new Dictionary<string, Material>();
        foreach (string nome in NomesMats)
        {
            string caminho = Mats + "/" + nome + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null)
            {
                mat = new Material(shader) { name = nome };
                AssetDatabase.CreateAsset(mat, caminho);
            }
            mat.shader = shader;
            var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Modelos + "/texturas_cadeira/" + nome + ".png");
            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);

            string normalPath = Modelos + "/texturas_cadeira/" + nome + "_normal.jpg";
            var importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", nome == "couro" ? 0.35f : 0.6f);
            }
            float smooth = nome == "metal" ? 0.72f : nome == "pneu" ? 0.12f : nome == "couro" ? 0.35f : 0.45f;
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", nome == "metal" ? 0.7f : 0f);
            if (nome == "logo") { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(0.12f,0.12f,0.12f)); }
            EditorUtility.SetDirty(mat);
            materiais[nome] = mat;
        }
        AssetDatabase.SaveAssets();

        // ---------- prefab da cadeira ----------
        var root = new GameObject("CadeiraC400");
        var corpo = InstanciarModelo("cadeira_corpo", "Corpo", root.transform, Vector3.zero);
        var rodas = new[]
        {
            InstanciarModelo("roda_dianteira_esq", "Roda_Dianteira_Esq", root.transform, new Vector3(-0.315f, 0.156f, 0.403f)),
            InstanciarModelo("roda_dianteira_dir", "Roda_Dianteira_Dir", root.transform, new Vector3( 0.315f, 0.156f, 0.403f)),
            InstanciarModelo("roda_traseira_esq",  "Roda_Traseira_Esq",  root.transform, new Vector3(-0.275f, 0.083f, -0.458f)),
            InstanciarModelo("roda_traseira_dir",  "Roda_Traseira_Dir",  root.transform, new Vector3( 0.275f, 0.083f, -0.458f))
        };
        int trocados = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var sm = r.sharedMaterials;
            for (int i = 0; i < sm.Length; i++)
            {
                if (sm[i] == null) continue;
                string n = sm[i].name.Replace(" (Instance)", "").Trim();
                if (materiais.TryGetValue(n, out var novo)) { sm[i] = novo; trocados++; }
            }
            r.sharedMaterials = sm;
        }
        Debug.Log("[C400] materiais aplicados em " + trocados + " slots");

        // ---------- NPC sentado ----------
        var npcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPath);
        GameObject npc = null;
        if (npcPrefab != null)
        {
            npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab);
            npc.name = "NPC_Sentado";
            npc.transform.SetParent(root.transform, false);
            // Quadril mais alto e um pouco mais a frente: a coxa passa acima da
            // almofada (topo y=0,615, frente z=0,275) em vez de corta-la.
            npc.transform.localPosition = new Vector3(0f, -0.20f, -0.04f);
            npc.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            foreach (var a in npc.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            AplicarPoseSentado(npc.transform);
            UnificarEsqueleto(npc.transform);
        }
        else Debug.LogError("[C400] NPC nao encontrado: " + NpcPath);

        var ctrl = root.AddComponent<CadeiraC400Controller>();
        ctrl.rodaDianteiraEsq = rodas[0].transform;
        ctrl.rodaDianteiraDir = rodas[1].transform;
        ctrl.rodaTraseiraEsq = rodas[2].transform;
        ctrl.rodaTraseiraDir = rodas[3].transform;

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);

        // ---------- cena ----------
        var rigGo = GameObject.Find("XR Origin (VR)");
        if (rigGo == null) { Debug.LogError("[C400] XR Origin nao encontrado"); return; }
        // Remove cadeiras de execucoes anteriores (evita NPCs duplicados na cena).
        foreach (var antiga in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t.name == "CadeiraC400").ToArray())
            UnityEngine.Object.DestroyImmediate(antiga.gameObject);
        var cadeira = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        // Desempacota PRIMEIRO: os ossos passam a ser objetos normais da cena e
        // as rotacoes aplicadas depois nao sao descartadas como overrides.
        PrefabUtility.UnpackPrefabInstance(cadeira, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var npcCena = cadeira.transform.Find("NPC_Sentado");
        if (npcCena != null)
        {
            AplicarPoseSentado(npcCena);
            UnificarEsqueleto(npcCena);
        }
        cadeira.transform.SetParent(rigGo.transform, false);
        cadeira.transform.localPosition = Vector3.zero;
        cadeira.transform.localRotation = Quaternion.identity;
        var ctrlCena = cadeira.GetComponent<CadeiraC400Controller>();
        ctrlCena.rig = rigGo.transform;
        ctrlCena.head = Camera.main != null ? Camera.main.transform : null;
        // Fisica da cadeira: empurra com inercia e para por atrito de rolamento.
        ctrlCena.aceleracaoLinear = 2.5f;
        ctrlCena.atritoLinear = 4.0f;
        ctrlCena.aceleracaoAngular = 180f;
        ctrlCena.atritoAngular = 240f;
        ctrlCena.girarComOlhar = true;
        ctrlCena.girarParado = true;
        ctrlCena.velocidadeGiro = 90f;
        ctrlCena.zonaMortaGiro = 8f;
        EditorUtility.SetDirty(ctrlCena);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ctrlCena);

        var locomotion = UnityEngine.Object.FindFirstObjectByType<DirectLocomotion>();
        if (locomotion != null)
        {
            locomotion.rig = rigGo.transform;
            locomotion.bodyRadius = 0.70f; // envolve o comprimento inteiro da cadeira
            EditorUtility.SetDirty(locomotion);
            Debug.Log("[C400] CharacterController.radius=0.70 (anti-through-wall)");
        }
        var cameraFix = UnityEngine.Object.FindFirstObjectByType<CameraHeightFix>();
        if (cameraFix != null)
        {
            cameraFix.eyeHeight = 1.10f; // fallback se a cadeira nao estiver linkada
            cameraFix.cadeira = cadeira.transform;
            // Primeira pessoa: camera na altura dos olhos do NPC, um pouco a
            // frente do rosto para nao ficar dentro da malha da cabeca.
            var cabeca = npcCena != null
                ? npcCena.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == "Head" && t.gameObject.activeInHierarchy)
                : null;
            cameraFix.olhos = cabeca;
            cameraFix.distanciaFrenteOlhos = 0.14f; // um pouco mais recuada
            cameraFix.alturaSobreOlhos = -0.08f;    // um pouco mais baixa: ver mais da cadeira
            cameraFix.recuoCamera = 0.95f;
            cameraFix.alturaSobreCadeira = 1.42f;
            // Cadeira de rodas: sem passos e sem balanco de camera.
            cameraFix.walkBob = false;
            cameraFix.bobVertical = 0f;
            cameraFix.bobLateral = 0f;
            cameraFix.bobRoll = 0f;
            EditorUtility.SetDirty(cameraFix);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cameraFix);
        }
        var footstep = UnityEngine.Object.FindFirstObjectByType<FootstepController>();
        if (footstep != null)
        {
            footstep.enabled = false;
            EditorUtility.SetDirty(footstep);
            Debug.Log("[C400] FootstepController desativado (sem som de passo)");
        }
        foreach (var audio in rigGo.GetComponentsInChildren<AudioSource>(true))
        {
            audio.enabled = false;
            EditorUtility.SetDirty(audio);
        }
        foreach (var g in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g.name == "GerenciadorCena" || g.name.Contains("InteracaoCadeira"))
            {
                g.SetActive(false);
                Debug.Log("[C400] desativado legado: " + g.name);
            }
        }

        EditorSceneManager.MarkSceneDirty(rigGo.scene);
        EditorSceneManager.SaveScene(rigGo.scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var NPC = cadeira.transform.Find("NPC_Sentado");
        Debug.Log("[C400] OK cadeira filha do rig=" + (cadeira.transform.parent == rigGo.transform) +
                  " rodas=" + rodas.Length + " npc=" + (NPC != null) +
                  " colliders=" + UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        if (NPC != null)
        {
            var os = NPC.GetComponentsInChildren<Transform>(true);
            foreach (var osso in new[] { "Hips", "LeftLeg", "LeftFoot", "Head" })
            {
                var t = os.FirstOrDefault(x => x.name == osso && x.gameObject.activeInHierarchy);
                if (t != null)
                    Debug.Log("[C400] MEDIDA " + osso + " y=" + t.position.y.ToString("F3") +
                              " z=" + t.position.z.ToString("F3"));
            }
        }
    }

    static GameObject InstanciarModelo(string arquivo, string nome, Transform pai, Vector3 pos)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Modelos + "/" + arquivo + ".obj");
        if (asset == null) { Debug.LogError("[C400] modelo faltando: " + arquivo); return new GameObject(nome); }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go;
    }

    /// <summary>
    /// Pose de sentado aplicada apontando cada osso na direcao desejada, em vez
    /// de chutar angulos de Euler: o FBX tem o bind pose em T, com os ossos em
    /// eixos locais diferentes entre pernas e bracos. Calculamos a direcao do
    /// filho no espaco local do osso (bind) e giramos ate ela coincidir com a
    /// direcao alvo no espaco do NPC. Resultado: coxas horizontais, joelhos a
    /// 90 graus, pes planos no chao e maos nos apoios de braco.
    /// </summary>
    // Posicao do NPC no espaco da cadeira. Recuada em 0,16 m em relacao ao
    // valor antigo (z=0,12) para sentar mais para tras, sem sair da almofada.
    const float NpcLocalZ = -0.04f;

    public static void AplicarPoseSentado(Transform npc)
    {
        // Os alvos de pes/maos abaixo sao em coordenadas da CADEIRA e ja
        // descontam npc.localPosition: recuar o corpo nao descola as maos das
        // coxas nem os pes da pedaleira.
        npc.localPosition = new Vector3(0f, -0.20f, NpcLocalZ);

        var todos = npc.GetComponentsInChildren<Transform>(true);

        // Restaura o bind pose lido do prefab original. Isso torna a funcao
        // idempotente: pode ser chamada no GameObject temporario e de novo na
        // instancia da cena sem acumular rotacoes.
        var bindPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPath);
        if (bindPrefab != null)
        {
            var bindRot = new Dictionary<string, Quaternion>();
            foreach (var t in bindPrefab.GetComponentsInChildren<Transform>(true))
                if (!bindRot.ContainsKey(t.name)) bindRot[t.name] = t.localRotation;
            foreach (var t in todos)
                if (bindRot.TryGetValue(t.name, out var q)) t.localRotation = q;
        }

        // Direcao de cada osso -> primeiro filho no espaco LOCAL do osso (bind).
        // Guardamos tambem o "up" do pe no bind para nivelar a sola depois.
        var dirBind = new Dictionary<Transform, Vector3>();
        var upBind = new Dictionary<Transform, Vector3>();
        foreach (var t in todos)
        {
            if (t.childCount == 0) continue;
            Vector3 mundo = (t.GetChild(0).position - t.position).normalized;
            if (mundo.sqrMagnitude > 0.5f)
            {
                var inv = Quaternion.Inverse(t.rotation);
                dirBind[t] = inv * mundo;
                Vector3 u = Vector3.up - mundo * Vector3.Dot(Vector3.up, mundo);
                if (u.sqrMagnitude > 0.0001f) upBind[t] = inv * u.normalized;
            }
        }

        void Apontar(string nome, Vector3 dirLocalAlvo)
        {
            var t = todos.FirstOrDefault(x => x.name.Equals(nome, StringComparison.OrdinalIgnoreCase)
                                              && x.gameObject.activeInHierarchy);
            if (t == null || t.parent == null || !dirBind.TryGetValue(t, out var bind)) return;
            Vector3 noPai = Quaternion.Inverse(t.parent.rotation) * npc.TransformDirection(dirLocalAlvo.normalized);
            t.localRotation = Quaternion.FromToRotation(bind, noPai);
        }

        // FromToRotation sozinho deixa o pe/mao torcido (sola/palma nao fica
        // paralela ao piso/coxa). Corrigimos o roll em torno do eixo do osso.
        void Nivelar(string nome)
        {
            var t = todos.FirstOrDefault(x => x.name.Equals(nome, StringComparison.OrdinalIgnoreCase)
                                              && x.gameObject.activeInHierarchy);
            if (t == null || t.childCount == 0 || !upBind.TryGetValue(t, out var upLocal)) return;
            Vector3 frente = (t.GetChild(0).position - t.position).normalized;
            Vector3 atual = t.rotation * upLocal;
            Vector3 alvo = Vector3.up - frente * Vector3.Dot(Vector3.up, frente);
            if (alvo.sqrMagnitude < 0.0001f) return;
            float angulo = Vector3.SignedAngle(atual, alvo.normalized, frente);
            t.rotation = Quaternion.AngleAxis(angulo, frente) * t.rotation;
        }

        // Tronco ereto, levemente inclinado para frente. Spine1 e Neck ficam
        // no bind: aponta-los deslocaria a cabeca 4 cm para o lado.
        Apontar("Spine", new Vector3(0f, 1f, 0.12f));

        // IK de duas barras: com o quadril mais alto (y=0,74), chutar angulos
        // deixa o pe fora da pedaleira. Calculamos o joelho que liga quadril e
        // tornozelo com o comprimento real dos ossos, e apontamos coxa/canela
        // exatamente para ele. O alvo antigo (y=0,20, z=0,37) deixava o joelho
        // em y=0,539 / z=0,256, DENTRO da almofada (topo y=0,615, frente
        // z=0,275). Subimos o tornozelo para a superficie real da pedaleira
        // (y=0,32, z=0,42): o joelho vai a y~0,665 / z~0,326, acima e a frente
        // da almofada, com a coxa passando por cima do assento.
        foreach (var lado in new[] { "Left", "Right" })
        {
            var coxa = todos.FirstOrDefault(x => x.name == lado + "UpLeg" && x.gameObject.activeInHierarchy);
            var canela = todos.FirstOrDefault(x => x.name == lado + "Leg" && x.gameObject.activeInHierarchy);
            var pe = todos.FirstOrDefault(x => x.name == lado + "Foot" && x.gameObject.activeInHierarchy);
            if (coxa == null || canela == null || pe == null) continue;

            Vector3 quadril = npc.InverseTransformPoint(coxa.position);
            float l1 = Vector3.Distance(coxa.position, canela.position);
            float l2 = Vector3.Distance(canela.position, pe.position);

            // Pedaleira em coordenadas da cadeira (y=0,32, z=0,42). O NPC tem
            // localPosition (0,-0,20,-0,04): convertemos para o espaco dele.
            Vector3 tornozelo = new Vector3(quadril.x,
                0.32f - npc.localPosition.y,
                0.42f - npc.localPosition.z);
            Vector3 linha = tornozelo - quadril;
            float d = linha.magnitude;
            if (d > l1 + l2 - 0.001f)
            {
                // Alvo fora do alcance: encurta ate o limite das duas barras.
                linha *= (l1 + l2 - 0.001f) / d;
                tornozelo = quadril + linha;
                d = linha.magnitude;
            }
            if (d < 0.001f) continue;

            Vector3 u = linha / d;
            float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            // Perpendicular no plano sagital, com o joelho para FRENTE do eixo
            // quadril-tornozelo (joelbent humano, nao invertido).
            Vector3 perpendicular = -Vector3.Cross(Vector3.right, u).normalized;
            Vector3 joelho = quadril + u * a + perpendicular * h;

            Apontar(lado + "UpLeg", joelho - quadril);
            Apontar(lado + "Leg", tornozelo - joelho);
            Apontar(lado + "Foot", new Vector3(0f, 0f, 1f));
            Nivelar(lado + "Foot");
            Debug.Log("[C400] IK " + lado + " joelho=" + joelho.ToString("F3") +
                      " tornozelo=" + tornozelo.ToString("F3") +
                      " alcance=" + d.ToString("F3") + "/" + (l1 + l2).ToString("F3"));
        }

        // Maos apoiadas NO TOPO das coxas: IK de duas barras tambem nos bracos.
        // O alvo antigo (y=0,75, z=0,25) deixava os dedos dentro da perna: a
        // coxa passa em y~0,69-0,76 nesse z. O pulso sobe para y=0,83 e recua
        // para z=0,18 (coordenadas da cadeira), com os dedos seguindo o declinio
        // da coxa. O cotovelo e' empurrado para fora/lateral, como ao sentar.
        foreach (var lado in new[] { "Left", "Right" })
        {
            var braco = todos.FirstOrDefault(x => x.name == lado + "Arm" && x.gameObject.activeInHierarchy);
            var antebraco = todos.FirstOrDefault(x => x.name == lado + "ForeArm" && x.gameObject.activeInHierarchy);
            var mao = todos.FirstOrDefault(x => x.name == lado + "Hand" && x.gameObject.activeInHierarchy);
            if (braco == null || antebraco == null || mao == null) continue;

            float sinal = lado == "Left" ? -1f : 1f;
            Vector3 ombro = npc.InverseTransformPoint(braco.position);
            float l1 = Vector3.Distance(braco.position, antebraco.position);
            float l2 = Vector3.Distance(antebraco.position, mao.position);
            Vector3 alvoMao = new Vector3(sinal * 0.12f,
                0.83f - npc.localPosition.y,
                0.18f - npc.localPosition.z);

            Vector3 linha = alvoMao - ombro;
            float dist = linha.magnitude;
            if (dist > l1 + l2 - 0.001f)
            {
                linha *= (l1 + l2 - 0.001f) / dist;
                alvoMao = ombro + linha;
                dist = linha.magnitude;
            }
            if (dist < 0.001f) continue;

            Vector3 u = linha / dist;
            float a = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            Vector3 preferencia = new Vector3(sinal * 0.6f, -1f, -0.1f);
            Vector3 perpendicular = (preferencia - u * Vector3.Dot(preferencia, u)).normalized;
            Vector3 cotovelo = ombro + u * a + perpendicular * h;

            Apontar(lado + "Arm", cotovelo - ombro);
            Apontar(lado + "ForeArm", alvoMao - cotovelo);
            // Dedos ao longo da coxa (inclinados para baixo, acompanhando o
            // joelho) e palma virada para baixo, sem torcao lateral.
            Apontar(lado + "Hand", new Vector3(0f, -0.45f, 0.89f));
            Nivelar(lado + "Hand");
            Debug.Log("[C400] IK braco " + lado + " cotovelo=" + cotovelo.ToString("F3") +
                      " mao=" + alvoMao.ToString("F3"));
        }

        // Ultimo passo da pose: impede que o LOD e a AABB desatualizada façam
        // as pernas piscar quando o usuario olha para baixo.
        EstabilizarRenderizacao(npc);
    }

    /// <summary>
    /// O prefab do pedestre traz um segundo esqueleto completo dentro do cabelo
    /// (Head/npc_haircut_c_02/Root/Hips). Isso duplica o corpo e deixa dois NPCs
    /// sobrepostos. Remapeamos os SkinnedMeshRenderers para o esqueleto principal
    /// (pelo nome do osso) e desligamos o Root duplicado.
    /// </summary>
    static void UnificarEsqueleto(Transform npc)
    {
        var todos = npc.GetComponentsInChildren<Transform>(true);
        var principal = todos.FirstOrDefault(t => t.name == "Root" &&
            t.parent != null && t.parent.name == "npc_csl_00_character_01f_02");
        if (principal == null)
            principal = todos.FirstOrDefault(t => t.name == "Root" && t.parent != null &&
                                             t.parent.parent == npc);
        if (principal == null)
            principal = todos.FirstOrDefault(t => t.name == "Root" && t.parent != null &&
                                             t.parent.name == "Visual");
        if (principal == null) { Debug.LogError("[C400] esqueleto principal nao encontrado"); return; }

        var ossoPeloNome = principal.GetComponentsInChildren<Transform>(true)
            .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());

        int remapeados = 0;
        foreach (var smr in npc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var bones = smr.bones;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null || bones[i].IsChildOf(principal)) continue;
                if (ossoPeloNome.TryGetValue(bones[i].name, out var osso)) { bones[i] = osso; remapeados++; }
            }
            smr.bones = bones;

            if (smr.rootBone != null && !smr.rootBone.IsChildOf(principal) &&
                ossoPeloNome.TryGetValue(smr.rootBone.name, out var root)) smr.rootBone = root;
        }
        Debug.Log("[C400] ossos remapeados para o esqueleto principal: " + remapeados);

        // Desativa apenas o Root/Hips duplicado que esta dentro do cabelo.
        int desligados = 0;
        foreach (var t in todos)
        {
            if (t.name != "Root" || t == principal) continue;
            bool dentroDoCabelo = false;
            for (var p = t.parent; p != null && p != npc; p = p.parent)
                if (p.name.Contains("haircut")) { dentroDoCabelo = true; break; }
            if (!dentroDoCabelo) continue;
            t.gameObject.SetActive(false);
            desligados++;
        }
        Debug.Log("[C400] esqueletos duplicados desativados: " + desligados);

        var hipsAtivos = npc.GetComponentsInChildren<Transform>(true)
            .Count(t => t.name == "Hips" && t.gameObject.activeInHierarchy);
        Debug.Log("[C400] Hips ativos=" + hipsAtivos +
                  " SMR=" + npc.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
    }

    /// <summary>
    /// primeira pessoa: o usuario fica a menos de 1 m do NPC. O LODGroup do
    /// prefab troca de nivel (o ultimo e' "culled") e some com as pernas ao
    /// olhar para baixo. Alem disso, a AABB calculada no bind pose fica
    /// desatualizada depois da pose sentado (os sapatos aparecem em y=-0,04
    /// quando os pes estao em y=0,32) e o frustum culling corta a malha.
    /// Travamos o LOD0 e forcamos bounds atualizados todo quadro.
    /// </summary>
    static void EstabilizarRenderizacao(Transform npc)
    {
        var lod = npc.GetComponentInChildren<LODGroup>(true);
        if (lod != null)
        {
            var niveis = lod.GetLODs();
            if (niveis.Length > 0)
            {
                var lod0 = new HashSet<Renderer>(niveis[0].renderers.Where(r => r != null));
                foreach (var r in npc.GetComponentsInChildren<Renderer>(true))
                    r.enabled = lod0.Contains(r);
            }
            lod.enabled = false;
            Debug.Log("[C400] LOD travado no nivel 0 (sem piscar perna)");
        }

        int smrs = 0;
        foreach (var smr in npc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // Recalcula a AABB todo quadro com a pose sentado atual. Sem isso
            // os sapatos ficam com bounds em y=-0,04 e somem ao olhar para baixo.
            smr.updateWhenOffscreen = true;
            smrs++;
        }
        Debug.Log("[C400] SMR estabilizados=" + smrs + " (updateWhenOffscreen)");
    }
}
#endif
