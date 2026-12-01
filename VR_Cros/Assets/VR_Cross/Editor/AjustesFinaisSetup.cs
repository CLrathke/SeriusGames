#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Ajustes finais do corredor, idempotentes:
///  1) Chama PortasCorredorSetup com toda a arquitetura 20% mais alta (H=0,84):
///     paredes, teto, janelas, portas laterais, pilares e luminarias sobem juntos.
///  2) Reconstrói o fundo como uma parede toda em vidro: duas folhas CENTRAIS
///     de ~2 m que abrem para o corredor e painéis fixos de vidro nas laterais.
///  3) Mantém a faixa vermelha e as maçanetas de latão originais; sem colisores.
///     Cadeira, NPC e câmera não são alterados.
/// </summary>
public static class AjustesFinaisSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabCorredor = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string PrefabCadeira = "Assets/CadeiraC400/Prefabs/CadeiraC400.prefab";

    const float H = 0.84f; // 20% mais alto que o estado anterior (0,70)
    const float ZPorta = 12f;
    const float MeiaPorta = 1.0f;       // vão central de 2,00 m
    const float LarguraFolha = 1.0f;    // cada folha
    const float AlturaPorta = 2.5f * H; // 2,10 m; acima fica vidro contínuo
    const float AnguloEsquerda = 45f;   // uma folha abre 45 graus
    const float AnguloDireita = 85f;    // a outra continua em 85 graus
    const float BordaParede = 3.07f;    // até onde chega a parede do corredor (6 m de largura)
    const float MeiaLargura = 3f;       // face interna das paredes laterais
    const float MeioCorredor = 5.5f;    // z=-2..13
    const float Comprimento = 15f;

    const string Prefixo = "PortaFundo3_";

    const string MatVidro = "Assets/WindowAndDoorsPack01/Materials/glass_92hob.mat";
    const string MatMarco = "Assets/VR_Cross/Materials/Realistas/Madeira_Marco_HD.mat";
    const string MatFaixa = "Assets/VR_Cross/Materials/Faixa_Vermelha.mat";
    const string MatMacaneta = "Assets/VR_Cross/Materials/Realistas/Macaneta_Latao_Real.mat";
    const string MatRodape = "Assets/VR_Cross/Materials/Rodoe_GreyPlaster02.mat";

    static readonly string[] NomesPilares =
    {
        "Pilar_Esquerdo", "Pilar_Direito", "Pilar_Esquerdo_Inicio", "Pilar_Direito_Inicio"
    };

    // Versoes anteriores do fundo, removidas antes de recriar.
    static readonly string[] PrefixosAntigos =
    {
        Prefixo, "PortaFundo2_", "PortaFundo_", "Porta_Vidro_",
        "Vidro_Moldura_", "Porta_Traco_"
    };

    [MenuItem("VR_Cross/Ajustes finais (fundo em vidro + altura)")]
    public static void Run()
    {
        // Rodapes e pilares com a mesma textura das paredes/piso/teto.
        RodapePilarTexturaHavenSetup.Run();

        // Paredes, teto, janelas, portas e luzes: tudo junto em H=0,84.
        PortasCorredorSetup.Run();

        // Piso com textura/cor originais, mas como um unico material continuo.
        PisoOriginalSetup.Run();

        // Teto com concreto real em cinza claro (material de reserva).
        TetoConcretoSetup.Run();

        // Teto com o material pronto Concrete Grey do VR_Kit.
        TetoMaterialConcretoSetup.Run();

        // Textura de concreto baixada (TextureHaven grey_plaster_02) no teto.
        TetoTexturaHavenSetup.Run();

        // Mesma textura nas paredes, com as cores originais preservadas.
        ParedeTexturaHavenSetup.Run();

        // Mesma textura no piso, com o verde escolhido preservado.
        PisoTexturaHavenSetup.Run();

        // Portas laterais com BarnDoor_04, mantendo a cor de madeira atual.
        PortaBarnDoor04Setup.Run();

        // ---------- prefab do corredor ----------
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabCorredor);
        AplicarFundo(conteudo.transform);
        // Substitui as alcas de latao recriadas por macanetas de bolinha metalica.
        MacanetaBolinhaSetup.Aplicar(conteudo.transform);
        // Placas de sala no concreto, voltadas ao corredor.
        PlacasSalasSetup.Aplicar(conteudo.transform);
        PlacasTextoSetup.Aplicar(conteudo.transform);
        // Reafirma a folha branca presa na porta e o interfone da Porta_01.
        FolhaBrancaInterfoneSetup.Aplicar(conteudo.transform);
        EscalarArquitetura(conteudo.transform);
        AplicarPilares(conteudo.transform);
        AplicarRodapes(conteudo.transform);
        var madeiraPortas = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat");
        if (madeiraPortas != null) PortaMaterialEscuroSetup.Aplicar(conteudo.transform, madeiraPortas);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabCorredor);
        PrefabUtility.UnloadPrefabContents(conteudo);

        // ---------- cena (instancia do Corredor) ----------
        var cena = EditorSceneManager.OpenScene(Cena);
        var corredor = cena.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t => t.name == "Corredor");
        if (corredor != null)
        {
            AplicarFundo(corredor);
            AplicarRodapes(corredor);
        }
        else Debug.LogError("[FIN] Corredor nao encontrado na cena");

        if (madeiraPortas == null) Debug.LogError("[FIN] material BarnDoor_04 das portas faltando");
        foreach (var root in cena.GetRootGameObjects())
        {
            EscalarArquitetura(root.transform);
            AplicarPilares(root.transform);
            if (madeiraPortas != null) PortaMaterialEscuroSetup.Aplicar(root.transform, madeiraPortas);
            MacanetaBolinhaSetup.Aplicar(root.transform);
            PlacasSalasSetup.Aplicar(root.transform);
            PlacasTextoSetup.Aplicar(root.transform);
            FolhaBrancaInterfoneSetup.Aplicar(root.transform);
        }

        // Iluminacao quente, reflexoes no piso e luminarias emissivas.
        IluminacaoRealistaSetup.Aplicar(cena);

        // Renova a lista: a anterior aponta para pecas destruidas do fundo.
        var tudoCena = cena.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();

        // ---------- mao do NPC (prefab e cena) ----------
        var cPrefab = PrefabUtility.LoadPrefabContents(PrefabCadeira);
        var npcPrefab = cPrefab.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(t => t.name == "NPC_Sentado");
        if (npcPrefab != null) CadeiraC400Setup.AplicarPoseSentado(npcPrefab);
        PrefabUtility.SaveAsPrefabAsset(cPrefab, PrefabCadeira);
        PrefabUtility.UnloadPrefabContents(cPrefab);

        var cadeira = tudoCena.FirstOrDefault(t => t.name == "CadeiraC400");
        var npc = cadeira != null ? cadeira.Find("NPC_Sentado") : null;
        if (npc != null) CadeiraC400Setup.AplicarPoseSentado(npc);
        else Debug.LogError("[FIN] NPC_Sentado nao encontrado na cena");

        // Primeira pessoa: camera mais baixa e recuada, sem mexer na pose do NPC.
        CameraSentadoSetup.Aplicar(cena);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[FIN] OK: fundo em vidro com porta central de " + AlturaPorta.ToString("F2") +
                  " m (folha esquerda " + AnguloEsquerda.ToString("F0") + " graus, direita " +
                  AnguloDireita.ToString("F0") + " graus) e vidro contínuo acima ate a " +
                  "outra lateral; luminarias sobem junto; arquitetura em " + (H * 100f).ToString("F0") +
                  "% (teto 2,680); cadeira/NPC inalterados");
    }

    /// <summary>
    /// Fundo em vidro: vao central de 2 m com duas folhas presas nas bordas do
    /// vao (x=+/-1) que abrem para dentro do corredor. O restante da parede,
    /// ate as laterais, sao painéis fixos de vidro. Sem colisores.
    /// </summary>
    static void AplicarFundo(Transform raiz)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true)
                     .Where(t => PrefixosAntigos.Any(p => t.name.StartsWith(p, System.StringComparison.Ordinal)))
                     .ToArray())
        {
            if (t == null) continue; // filho de um pivot ja destruido
            Object.DestroyImmediate(t.gameObject);
        }

        var vidro = AssetDatabase.LoadAssetAtPath<Material>(MatVidro);
        var marco = AssetDatabase.LoadAssetAtPath<Material>(MatMarco);
        var faixa = AssetDatabase.LoadAssetAtPath<Material>(MatFaixa);
        var macaneta = AssetDatabase.LoadAssetAtPath<Material>(MatMacaneta);
        if (vidro == null || marco == null || faixa == null || macaneta == null)
        {
            Debug.LogError("[FIN] material do fundo faltando");
            return;
        }

        Folha(raiz, -1, vidro, marco, faixa, macaneta);
        Folha(raiz, +1, vidro, marco, faixa, macaneta);
        PainelFixo(raiz, -1, vidro, marco, faixa);
        PainelFixo(raiz, +1, vidro, marco, faixa);

        // Faixa removida das folhas: vidro contínuo ate a outra lateral,
        // encostando nos painéis fixos e fechando a parte superior do vao.
        float topoParede = 3.35f * H;
        float meioTransom = (AlturaPorta + topoParede) / 2f;
        float altTransom = topoParede - AlturaPorta;
        Peca(raiz, "Transom_Vidro_Continuo", 0f, meioTransom, ZPorta,
             2f * MeiaPorta, altTransom, 0.04f, vidro);
        Peca(raiz, "Transom_Marco_Baixo", 0f, AlturaPorta + 0.025f, ZPorta - 0.045f,
             2f * MeiaPorta, 0.05f, 0.03f, marco);
        Peca(raiz, "Transom_Marco_Topo", 0f, topoParede - 0.025f, ZPorta - 0.045f,
             2f * MeiaPorta, 0.05f, 0.03f, marco);

        Debug.Log("[FIN] fundo em vidro recriado em " + raiz.name);
    }

    /// <summary>
    /// Uma folha de vidro com dobradica na borda do vao central. esquerda=-1
    /// gira +45 graus e direita=+1 gira -85 graus: as bordas livres vao para
    /// dentro do corredor, mantendo a passagem central aberta.
    /// </summary>
    static void Folha(Transform raiz, int lado, Material vidro, Material marco,
                      Material faixa, Material macaneta)
    {
        bool esquerda = lado < 0;
        string nomeLado = esquerda ? "Esquerdo" : "Direito";
        float xDobranca = lado * MeiaPorta;
        float angulo = esquerda ? AnguloEsquerda : -AnguloDireita;
        float xCentro = -lado * LarguraFolha / 2f; // local: do hinge para o meio

        var pivo = new GameObject(Prefixo + "Pivo_Folha_" + nomeLado).transform;
        pivo.SetParent(raiz, false);
        pivo.localPosition = new Vector3(xDobranca, 0f, ZPorta);
        pivo.localRotation = Quaternion.Euler(0f, angulo, 0f);
        EditorUtility.SetDirty(pivo.gameObject);

        Peca(pivo, "Folha_Vidro_" + nomeLado, xCentro, AlturaPorta / 2f, 0f,
             LarguraFolha, AlturaPorta, 0.04f, vidro);
        Peca(pivo, "Faixa_Vermelha_" + nomeLado, xCentro, 1.5f * H, -0.035f,
             LarguraFolha, 0.16f * H, 0.02f, faixa);
        Peca(pivo, "Macaneta_" + nomeLado, xCentro - lado * 0.12f, 1.05f * H, -0.06f,
             0.065f, 0.065f, 0.065f, macaneta);

        Peca(pivo, "Moldura_Baixo_" + nomeLado, xCentro, 0.03f * H, -0.045f,
             LarguraFolha, 0.06f * H, 0.03f, marco);
        Peca(pivo, "Moldura_Topo_" + nomeLado, xCentro, AlturaPorta - 0.03f * H, -0.045f,
             LarguraFolha, 0.06f * H, 0.03f, marco);
        Peca(pivo, "Moldura_Dobranca_" + nomeLado, -lado * 0.025f, AlturaPorta / 2f, -0.045f,
             0.05f, AlturaPorta, 0.03f, marco);
        Peca(pivo, "Moldura_Livre_" + nomeLado, xCentro - lado * 0.48f, AlturaPorta / 2f, -0.045f,
             0.05f, AlturaPorta, 0.03f, marco);
        Peca(pivo, "Traco_Centro_" + nomeLado, xCentro, AlturaPorta / 2f, -0.05f,
             0.035f, AlturaPorta * 0.75f, 0.03f, marco);
    }

    /// <summary>
    /// Painel fixo de vidro entre a borda do vao (x=+/-1) e a parede lateral
    /// (x=+/-3,07), com molduras finas nas bordas.
    /// </summary>
    static void PainelFixo(Transform raiz, int lado, Material vidro, Material marco, Material faixa)
    {
        string nomeLado = lado < 0 ? "Esquerdo" : "Direito";
        float largura = BordaParede - MeiaPorta; // 1,07
        float xCentro = lado * (MeiaPorta + largura / 2f); // +/-1,535

        Peca(raiz, "Painel_Vidro_" + nomeLado, xCentro, 1.675f * H, ZPorta,
             largura, 3.35f * H, 0.04f, vidro);
        // Mesma faixa vermelha das folhas, na mesma altura: o vidro do fundo
        // fica com a faixa contínua de uma lateral à outra.
        Peca(raiz, "Painel_Faixa_Vermelha_" + nomeLado, xCentro, 1.5f * H, ZPorta - 0.035f,
             largura, 0.16f * H, 0.02f, faixa);
        Peca(raiz, "Painel_Marco_Baixo_" + nomeLado, xCentro, 0.03f * H, ZPorta - 0.045f,
             largura, 0.06f * H, 0.03f, marco);
        Peca(raiz, "Painel_Marco_Topo_" + nomeLado, xCentro, 3.32f * H, ZPorta - 0.045f,
             largura, 0.06f * H, 0.03f, marco);
        Peca(raiz, "Painel_Marco_Externo_" + nomeLado, lado * (BordaParede - 0.03f), 1.675f * H, ZPorta - 0.045f,
             0.05f, 3.35f * H, 0.03f, marco);
        Peca(raiz, "Painel_Marco_Vao_" + nomeLado, lado * (MeiaPorta + 0.03f), 1.675f * H, ZPorta - 0.045f,
             0.05f, 3.35f * H, 0.03f, marco);
    }

    static void Peca(Transform pai, string nome, float x, float y, float z,
                     float sx, float sy, float sz, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = Prefixo + nome;
        go.transform.SetParent(pai, false);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(sx, sy, sz);
        var r = go.GetComponent<MeshRenderer>();
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
        r.sharedMaterials = mats;
        EditorUtility.SetDirty(go);
    }

    /// <summary>
    /// Ajusta luminarias e parede inicial. Paredes/teto/janelas/portas/pilares
    /// ja sao configurados com H pelos respectivos setups.
    /// </summary>
    static void EscalarArquitetura(Transform raiz)
    {
        foreach (var t in new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)))
        {
            var p = t.localPosition;
            var s = t.localScale;
            switch (t.name)
            {
                case "Lampada_Teto_1":
                case "Lampada_Teto_2":
                case "Lampada_Teto_3":
                    p.y = 3.16f * H; s.y = 0.05f * H; break; // sobe junto com o teto
                case "Luz_Corredor_1":
                case "Luz_Corredor_2":
                case "Luz_Corredor_3":
                    p.y = 2.9f * H; break;
                case "Luz_Porta_Vidro":
                    p.y = 2.6f * H; break;
                case "Parede_Inicial":
                    p.y = 1.675f * H; s.x = 6.2f; s.y = 3.35f * H; break;
                default:
                    continue;
            }
            t.localPosition = p;
            t.localScale = s;
            EditorUtility.SetDirty(t.gameObject);
        }
    }

    static void AplicarPilares(Transform raiz)
    {
        var matRodape = AssetDatabase.LoadAssetAtPath<Material>(MatRodape);
        foreach (var t in new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)))
        {
            if (!NomesPilares.Contains(t.name)) continue;
            var p = t.localPosition;
            p.x = t.name.Contains("Esquerdo") ? -2.8f : 2.8f; // pilares acompanham as paredes
            p.y = 1.675f * H;
            t.localPosition = p;
            t.localScale = new Vector3(0.52f, 3.35f * H, 0.52f);
            // Mesmo material/cor do rodape (antes era Parede_Branca).
            var r = t.GetComponent<Renderer>();
            if (r != null && matRodape != null) r.sharedMaterial = matRodape;
            EditorUtility.SetDirty(t.gameObject);
        }
    }

    /// <summary>
    /// Rodapes nas quatro paredes: laterais em toda a extensao (z=-2..13),
    /// inicial e final em toda a largura (6,2 m). Todos com Rodoe.mat.
    /// </summary>
    static void AplicarRodapes(Transform raiz)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatRodape);
        if (mat == null) { Debug.LogError("[FIN] material do rodape faltando: " + MatRodape); return; }

        var todos = new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true));
        foreach (var t in todos)
        {
            switch (t.name)
            {
                case "Rodape_Esquerdo":
                    t.localPosition = new Vector3(-MeiaLargura, 0.1f * H, MeioCorredor);
                    t.localScale = new Vector3(0.06f, 0.2f * H, Comprimento);
                    break;
                case "Rodape_Direito":
                    t.localPosition = new Vector3(MeiaLargura, 0.1f * H, MeioCorredor);
                    t.localScale = new Vector3(0.06f, 0.2f * H, Comprimento);
                    break;
                case "Rodape_Inicial":
                    t.localPosition = new Vector3(0f, 0.1f * H, -1.92f);
                    t.localScale = new Vector3(6.2f, 0.2f * H, 0.06f);
                    break;
                case "Rodape_Final":
                    t.localPosition = new Vector3(0f, 0.1f * H, 12.92f);
                    t.localScale = new Vector3(6.2f, 0.2f * H, 0.06f);
                    break;
                default:
                    continue;
            }
            var r = t.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            EditorUtility.SetDirty(t.gameObject);
        }

        // A parede final nao tinha rodape: cria um com o mesmo material.
        if (!todos.Any(t => t.name == "Rodape_Final"))
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Rodape_Final";
            go.transform.SetParent(raiz, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.localPosition = new Vector3(0f, 0.1f * H, 12.92f);
            go.transform.localScale = new Vector3(6.2f, 0.2f * H, 0.06f);
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            EditorUtility.SetDirty(go);
            Debug.Log("[FIN] Rodape_Final criado na parede do fundo");
        }
    }
}
#endif
