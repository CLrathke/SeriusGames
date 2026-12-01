#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Renova as janelas do corredor: faixas horizontais extensas, centralizadas
/// no meio da parede, com vaos reais abertos na parede (a parede nao fica
/// sobre o vidro) e tres faixas verticais divisorias.
/// A parede esquerda mantem duas janelas (z=2,30 e z=6,30). A parede direita
/// passa a ter apenas a janela de z=6,30, ao lado direito da porta (z=4,30) e
/// proxima ao pilar de z=8,00; a janela de z=2,30 e removida com seu vao.
/// Tambem ajusta o corredor para 6 m de largura e 15 m de comprimento:
/// termina em z=13, deixando 1 m apos a porta de vidro do fundo (z=12) com
/// uma parede final levemente azulada. Nao mexe na cadeira/NPC.
/// </summary>
public static class JanelasCorredorSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Dest = "Assets/VR_Cross/Materials/Realistas/";
    const float InicioCorredor = -2f;
    const float FimCorredor = 13f; // 1 m alem da porta de vidro (z=12)
    // Arquitetura 20% mais alta que no estado anterior (0,70 -> 0,84).
    // Cadeira, NPC e camera continuam na altura atual.
    const float H = 0.84f;
    // Corredor 1 m mais largo de cada lado: 4 -> 6 m entre paredes.
    const float MeiaLargura = 3f;          // superficie interna das paredes
    const float ParedeX = 3.05f;           // centro da parede (0,10 de espessura)
    const float SuperficieX = 2.99f;       // vidros/portas/pilares encostados na parede

    class Info
    {
        public string Nome;
        public float X;
        public float Z;
        public string Modelo; // objeto usado como molde quando ainda nao existe.
    }

    static readonly Info[] Janelas =
    {
        new Info { Nome = "Janela_01", X = -SuperficieX, Z = 2.30f, Modelo = "Janela_01" },
        new Info { Nome = "Janela_02", X =  SuperficieX, Z = 6.30f, Modelo = "Janela_02" },
        new Info { Nome = "Janela_03", X = -SuperficieX, Z = 6.30f, Modelo = "Janela_01" },
    };

    // Janela removida a pedido: ficava na parede direita antes da porta.
    // Nao pode voltar a ser criada por GarantirJanelas().
    static readonly string[] Removidas = { "Janela_04" };

    const float JanelaComp = 2.3f;
    // Teto junto com a arquitetura: face inferior em 3,19*H=2,680.
    // Topo do vidro permanece em 3,13*H=2,629; a altura cresce 20% para BAIXO
    // (1,2*H -> 1,44*H), então o centro desce de 2,53*H para 2,41*H.
    const float JanelaAlt = 1.2f * H * 1.2f;
    const float JanelaY = 3.13f * H - JanelaAlt / 2f;

    [MenuItem("VR_Cross/Renovar janelas horizontais")]
    public static void Run()
    {
        var vidro = VidroTransparente();
        var marco = AssetDatabase.LoadAssetAtPath<Material>(Dest + "Marco_Preto_Real.mat");
        if (marco == null) marco = AssetDatabase.LoadAssetAtPath<Material>(Dest + "Madeira_Marco_HD.mat");
        if (vidro == null || marco == null)
        {
            Debug.LogError("[JAN] materiais de vidro/marco faltando");
            return;
        }

        // ---------- prefab ----------
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        AjustarDimensoes(conteudo.transform);
        int n = Aplicar(conteudo.transform, vidro, marco);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        // ---------- cena (a instancia tem overrides) ----------
        var cena = EditorSceneManager.OpenScene(Cena);
        var corredor = cena.GetRootGameObjects()
            .Select(g => g.transform).FirstOrDefault(t => t.name == "Corredor");
        if (corredor != null) AjustarDimensoes(corredor);
        else Debug.LogError("[JAN] Corredor nao encontrado na cena");
        foreach (var root in cena.GetRootGameObjects()) n += Aplicar(root.transform, vidro, marco);
        MoverLuzFim(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[JAN] OK: " + n + " janelas renovadas (prefab + cena) com vidro e marcos centrais; " +
                  "corredor 6,0 m x 15,0 m com parede final azulada");
    }

    /// <summary>
    /// Largura util entre paredes = 6,0 m (piso x=6, paredes em x=+/-3,05
    /// com 0,10 de espessura). Comprimento: centro z=5,5, de z=-2 a z=13
    /// (15 m). A porta de vidro fica em z=12 e sobra 1 m ate a parede final.
    /// </summary>
    static void AjustarDimensoes(Transform raiz)
    {
        float meio = (InicioCorredor + FimCorredor) / 2f;
        float comprimento = FimCorredor - InicioCorredor;
        Definir(raiz, "Piso", new Vector3(0f, -0.05f * H, meio), new Vector3(2f * MeiaLargura, 0.1f * H, comprimento));
        Definir(raiz, "Teto", new Vector3(0f, 3.25f * H, meio), new Vector3(2f * MeiaLargura + 0.3f, 0.12f * H, comprimento + 0.4f));
        Definir(raiz, "Parede_Esquerda", new Vector3(-ParedeX, 1.675f * H, meio), new Vector3(0.1f, 3.35f * H, comprimento));
        Definir(raiz, "Parede_Direita", new Vector3(ParedeX, 1.675f * H, meio), new Vector3(0.1f, 3.35f * H, comprimento));
        Definir(raiz, "Rodape_Esquerdo", new Vector3(-MeiaLargura, 0.1f * H, meio), new Vector3(0.06f, 0.2f * H, comprimento));
        Definir(raiz, "Rodape_Direito", new Vector3(MeiaLargura, 0.1f * H, meio), new Vector3(0.06f, 0.2f * H, comprimento));
        ParedeFinalAzulada(raiz);

        // Remove a janela da direita que ficava antes da porta (e seus marcos)
        // antes de recriar qualquer coisa; o vao e fechado por AbrirVao abaixo.
        RemoverJanelasRemovidas(raiz);

        // Cria as janelas que falta (aproveitando o mesh das existentes).
        GarantirJanelas(raiz);

        // Vao real em cada janela: a parede e dividida em segmentos.
        AbrirVao(raiz, "Parede_Esquerda", Janelas.Where(j => j.X < 0).Select(j => j.Z).ToArray());
        AbrirVao(raiz, "Parede_Direita", Janelas.Where(j => j.X > 0).Select(j => j.Z).ToArray());

        int movidos = 0;
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
        {
            if (t == raiz || t.localPosition.z < 9f) continue;
            bool fundo = t.name.StartsWith("Porta_Vidro_", System.StringComparison.Ordinal) ||
                         t.name.StartsWith("Vidro_Moldura_", System.StringComparison.Ordinal) ||
                         t.name.StartsWith("Porta_Traco_", System.StringComparison.Ordinal);
            if (!fundo) continue;
            var p = t.localPosition;
            p.z = ZFundo(t.name);
            t.localPosition = p;
            EditorUtility.SetDirty(t.gameObject);
            movidos++;
        }
        Debug.Log("[JAN] corredor 6,0 x 15,0 m (z=-2..13); porta de vidro e " + movidos +
                  " pecas em z=12; 1 m final com parede azulada");
    }

    static float ZFundo(string nome)
    {
        if (nome == "Porta_Vidro_Folha") return 12f;
        if (nome == "Porta_Vidro_Faixa_Vermelha") return 11.965f;
        if (nome.StartsWith("Vidro_Moldura_", System.StringComparison.Ordinal)) return 11.955f;
        return 11.95f; // Tracos e macanetas.
    }

    static void Definir(Transform raiz, string nome, Vector3 pos, Vector3 escala)
    {
        var t = Achamar(raiz, nome);
        if (t == null) { Debug.LogError("[JAN] objeto faltando: " + nome); return; }
        t.localPosition = pos;
        t.localScale = escala;
        EditorUtility.SetDirty(t.gameObject);
    }

    /// <summary>
    /// Apaga a janela removida da parede direita (pane, peitoril, marcos e
    /// quaisquer filhos). Chamado antes de GarantirJanelas para que uma
    /// reexecucao nao a recrie nem deixe o vao aberto na parede.
    /// </summary>
    static void RemoverJanelasRemovidas(Transform raiz)
    {
        foreach (var nome in Removidas)
        {
            foreach (var t in raiz.GetComponentsInChildren<Transform>(true)
                         .Where(t => t.name == nome || t.name.StartsWith(nome + "_", System.StringComparison.Ordinal))
                         .ToArray())
            {
                if (t == null) continue;
                Object.DestroyImmediate(t.gameObject);
            }
        }
    }

    /// <summary>
    /// Duplica o mesh das janelas existentes para criar Janela_03, mantendo o
    /// modelo original de vidro. Janela_04 nao e criada: foi removida a pedido.
    /// </summary>
    static void GarantirJanelas(Transform raiz)
    {
        foreach (var info in Janelas)
        {
            if (Achamar(raiz, info.Nome) != null) continue;
            var molde = Achamar(raiz, info.Modelo);
            if (molde == null) { Debug.LogError("[JAN] molde faltando: " + info.Modelo); continue; }

            var copia = Object.Instantiate(molde.gameObject, molde.parent);
            copia.name = info.Nome;
            EditorUtility.SetDirty(copia);

            var baseMolde = Achamar(raiz, info.Modelo + "_Base");
            if (baseMolde != null && Achamar(raiz, info.Nome + "_Base") == null)
            {
                var baseCopia = Object.Instantiate(baseMolde.gameObject, baseMolde.parent);
                baseCopia.name = info.Nome + "_Base";
                EditorUtility.SetDirty(baseCopia);
            }
            Debug.Log("[JAN] janela criada: " + info.Nome + " (molde " + info.Modelo + ")");
        }
    }

    /// <summary>
    /// Divide a parede lateral em segmentos, deixando um vazio em cada janela.
    /// Assim a face da parede nao aparece sobre o vidro.
    /// </summary>
    static void AbrirVao(Transform raiz, string nomeParede, float[] zJanelas)
    {
        var parede = Achamar(raiz, nomeParede);
        if (parede == null) { Debug.LogError("[JAN] parede faltando: " + nomeParede); return; }

        foreach (var t in raiz.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith(nomeParede + "_Vao_", System.StringComparison.Ordinal)).ToArray())
            Object.DestroyImmediate(t.gameObject);

        var zs = zJanelas.OrderBy(z => z).ToArray();
        float inicio = InicioCorredor, fim = FimCorredor;
        float fundo = JanelaY - JanelaAlt / 2f;
        float topo = JanelaY + JanelaAlt / 2f;
        float alturaParede = 3.35f * H;
        float x = parede.localPosition.x;
        var mat = parede.GetComponent<MeshRenderer>() != null
            ? parede.GetComponent<MeshRenderer>().sharedMaterial : null;

        // O objeto original passa a ser o trecho antes do primeiro vao.
        float primeiroIni = zs[0] - JanelaComp / 2f;
        parede.localPosition = new Vector3(x, alturaParede / 2f, (inicio + primeiroIni) / 2f);
        parede.localScale = new Vector3(0.1f, alturaParede, primeiroIni - inicio);
        EditorUtility.SetDirty(parede.gameObject);

        for (int i = 0; i < zs.Length; i++)
        {
            float vaoIni = zs[i] - JanelaComp / 2f;
            float vaoFim = zs[i] + JanelaComp / 2f;
            float proxIni = i + 1 < zs.Length ? zs[i + 1] - JanelaComp / 2f : fim;
            SegmentoParede(parede.parent, nomeParede + "_Vao_Depois_" + i, mat, x,
                alturaParede / 2f, (vaoFim + proxIni) / 2f, 0.1f, alturaParede, proxIni - vaoFim);
            SegmentoParede(parede.parent, nomeParede + "_Vao_Abaixo_" + i, mat, x,
                fundo / 2f, zs[i], 0.1f, fundo, JanelaComp);
            SegmentoParede(parede.parent, nomeParede + "_Vao_Acima_" + i, mat, x,
                (topo + alturaParede) / 2f, zs[i], 0.1f, alturaParede - topo, JanelaComp);
            Debug.Log("[JAN] vao " + nomeParede + " #" + i + " z=" + vaoIni.ToString("F2") +
                      ".." + vaoFim.ToString("F2"));
        }
    }

    static void SegmentoParede(Transform pai, string nome, Material mat,
                               float x, float y, float z, float sx, float sy, float sz)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(sx, sy, sz);
        if (mat != null)
        {
            var r = go.GetComponent<MeshRenderer>();
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }
        EditorUtility.SetDirty(go);
    }

    /// <summary>
    /// Parede do novo trecho final (1 m apos a porta de vidro), em azul-claro
    /// puro: cor solida, sem as texturas da parede branca.
    /// </summary>
    static void ParedeFinalAzulada(Transform raiz)
    {
        string caminho = "Assets/VR_Cross/Materials/Parede_Azulada.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            var branca = AssetDatabase.LoadAssetAtPath<Material>("Assets/VR_Cross/Materials/Parede_Branca.mat");
            var shader = branca != null ? branca.shader : Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("[JAN] shader da parede faltando"); return; }
            mat = new Material(shader) { name = "Parede_Azulada" };
            AssetDatabase.CreateAsset(mat, caminho);
        }
        // Azul puro e leve: nenhuma textura clara altera o tom da cor solida.
        foreach (var prop in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_OcclusionMap", "_MetallicGlossMap" })
            if (mat.HasProperty(prop)) mat.SetTexture(prop, null);
        var azulClaro = new Color(0.55f, 0.75f, 1f, 1f);
        mat.SetColor("_BaseColor", azulClaro);
        mat.SetColor("_Color", azulClaro);
        mat.SetFloat("_Smoothness", 0.3f);
        EditorUtility.SetDirty(mat);

        var parede = Achamar(raiz, "Parede_Final_Azulada");
        if (parede == null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Parede_Final_Azulada";
            go.transform.SetParent(raiz, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            parede = go.transform;
        }
        parede.localPosition = new Vector3(0f, 1.675f * H, FimCorredor);
        parede.localRotation = Quaternion.identity;
        parede.localScale = new Vector3(2f * MeiaLargura + 0.2f, 3.35f * H, 0.12f);
        var r = parede.GetComponent<MeshRenderer>();
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
        r.sharedMaterials = mats;
        EditorUtility.SetDirty(parede.gameObject);
        Debug.Log("[JAN] parede final azulada em z=" + FimCorredor.ToString("F1"));
    }

    static void MoverLuzFim(Scene cena)
    {
        foreach (var root in cena.GetRootGameObjects())
        {
            var luz = Achamar(root.transform, "Luz_Porta_Vidro");
            if (luz == null) continue;
            var p = luz.localPosition;
            p.y = 2.6f * H;
            p.z = 12.4f; // ilumina tambem o novo trecho de 1 m
            luz.localPosition = p;
            EditorUtility.SetDirty(luz.gameObject);
            Debug.Log("[JAN] Luz_Porta_Vidro em z=" + p.z.ToString("F1"));
            return;
        }
    }

    static Material VidroTransparente()
    {
        string caminho = Dest + "Janela_Vidro_Transparente.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>(Dest + "Vidro_Real.mat");
            if (baseMat == null) { Debug.LogError("[JAN] Vidro_Real nao encontrado"); return null; }
            mat = Object.Instantiate(baseMat);
            mat.name = "Janela_Vidro_Transparente";
            AssetDatabase.CreateAsset(mat, caminho);
        }
        // Vidro leitoso branco: parece luz entrando de fora e atravessando o
        // vidro, mantendo um pouco de transparencia para ver as molduras.
        var branco = new Color(0.96f, 0.98f, 1f, 0.68f);
        mat.SetColor("_BaseColor", branco);
        mat.SetColor("_Color", branco);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.96f);
        // Emissao quente e suave (HDR) para o vidro se comportar como fonte
        // de luz difusa, sem ofuscar os detalhes do corredor.
        mat.SetColor("_EmissionColor", new Color(1.35f, 1.30f, 1.18f, 1f));
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = 3000;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        EditorUtility.SetDirty(mat);
        Debug.Log("[JAN] vidro branco luminoso (emissao HDR) aplicado");
        return mat;
    }

    static int Aplicar(Transform raiz, Material vidro, Material marco)
    {
        int n = 0;
        foreach (var info in Janelas)
        {
            var pane = Achamar(raiz, info.Nome);
            if (pane == null) continue;
            string nome = info.Nome;

            float x = info.X;
            float z = info.Z;
            float yCentro = JanelaY;
            float comp = JanelaComp;
            float alt = JanelaAlt;
            float fundo = yCentro - alt / 2f;
            float topo = yCentro + alt / 2f;

            // Vidro: faixa horizontal extensa, centralizada na parede.
            pane.localPosition = new Vector3(x, yCentro, z);
            pane.localScale = new Vector3(0.03f, alt, comp);
            var r = pane.GetComponent<MeshRenderer>();
            if (r != null)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = vidro;
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }

            // Peitoril acompanha a base da janela.
            var baseJanela = Achamar(raiz, nome + "_Base");
            if (baseJanela != null)
            {
                baseJanela.localPosition = new Vector3(x < 0 ? -(SuperficieX + 0.01f) : SuperficieX + 0.01f, fundo - 0.03f * H, z);
                baseJanela.localScale = new Vector3(0.10f, 0.07f * H, comp + 0.2f);
                var rb = baseJanela.GetComponent<MeshRenderer>();
                if (rb != null)
                {
                    var mb = rb.sharedMaterials;
                    for (int i = 0; i < mb.Length; i++) mb[i] = marco;
                    rb.sharedMaterials = mb;
                    EditorUtility.SetDirty(rb);
                }
            }

            RemoverMarcos(raiz, nome);
            var pai = pane.parent;

            // Trilhos superiores/inferior e laterais.
            Marco(pai, nome, "Topo", x, topo + 0.03f * H, z, 0.08f, 0.06f * H, comp + 0.14f, marco);
            Marco(pai, nome, "Baixo", x, fundo - 0.03f * H, z, 0.08f, 0.06f * H, comp + 0.14f, marco);
            Marco(pai, nome, "Esquerda", x, yCentro, z - comp / 2f, 0.08f, alt + 0.08f * H, 0.06f, marco);
            Marco(pai, nome, "Direita", x, yCentro, z + comp / 2f, 0.08f, alt + 0.08f * H, 0.06f, marco);

            // Tres faixas verticais divisorias (sem travessa horizontal).
            Marco(pai, nome, "Faixa_0", x, yCentro, z - comp / 4f, 0.07f, alt, 0.05f, marco);
            Marco(pai, nome, "Faixa_1", x, yCentro, z, 0.07f, alt, 0.05f, marco);
            Marco(pai, nome, "Faixa_2", x, yCentro, z + comp / 4f, 0.07f, alt, 0.05f, marco);
            Debug.Log("[JAN] " + nome + " vidro=" + (r != null ? r.sharedMaterial.name : "-") +
                      " pos=" + pane.localPosition.ToString("F2") +
                      " scale=" + pane.localScale.ToString("F2"));
            n++;
        }
        return n;
    }

    static Transform Achamar(Transform raiz, string nome)
    {
        return raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nome);
    }

    static void RemoverMarcos(Transform raiz, string nome)
    {
        foreach (var t in raiz.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith(nome + "_Marco_", System.StringComparison.Ordinal)).ToArray())
            Object.DestroyImmediate(t.gameObject);
    }

    static void Marco(Transform pai, string janela, string parte, float x, float y, float z,
                      float sx, float sy, float sz, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = janela + "_Marco_" + parte;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(pai, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(sx, sy, sz);
        var r = go.GetComponent<MeshRenderer>();
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
        r.sharedMaterials = mats;
        EditorUtility.SetDirty(go);
    }
}
#endif
