#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Cria/reconstrói a faixa guia contínua e liga a métrica de controle.
///
/// Traçado em "pirulito": começa na linha de partida (z=1), sobe pelo centro,
/// contorna o cone com raio de aproximadamente 1,33 m e retorna ao mesmo
/// ponto. A faixa tem 14 cm de largura e nenhum colisor.
///
/// Idempotente: pode ser executado quantas vezes forem necessárias.
/// </summary>
public static class FaixaGuiaSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string MaterialPath = "Assets/VR_Cross/Materials/Faixa_Guia_Continua.mat";
    const string MeshFolder = "Assets/VR_Cross/Meshes";
    const string MeshPath = MeshFolder + "/FaixaGuiaContinua.asset";
    const string NomeFaixa = "Faixa_Guia_Continua";

    public const float Largura = 0.14f;
    public const float Altura = 0.006f;
    public const float RaioLaco = 1.33f;
    public const float ZInicio = 1.0f;

    // Pontos de controle do pirulito. O laço foi encolhido em 14% em torno do
    // cone (fator 0,86 em x e z-6) para passar mais perto sem perder a folga
    // de manobra. O último ponto volta ao entroncamento; o trecho de volta usa
    // a mesma linha do trecho de ida.
    static readonly Vector3[] Waypoints =
    {
        new Vector3(0f, 0f, 1.0000f),
        new Vector3(0f, 0f, 2.1000f),
        new Vector3(0f, 0f, 3.5920f), // entroncamento do laço
        new Vector3(0.4730f, 0f, 4.2370f),
        new Vector3(0.9460f, 0f, 4.7960f),
        new Vector3(1.2470f, 0f, 5.4410f),
        new Vector3(1.3330f, 0f, 6.1720f),
        new Vector3(1.2212f, 0f, 6.9030f),
        new Vector3(0.8600f, 0f, 7.4620f),
        new Vector3(0.3010f, 0f, 7.7200f),
        new Vector3(0f, 0f, 7.7630f),
        new Vector3(-0.3010f, 0f, 7.7200f),
        new Vector3(-0.8600f, 0f, 7.4620f),
        new Vector3(-1.2212f, 0f, 6.9030f),
        new Vector3(-1.3330f, 0f, 6.1720f),
        new Vector3(-1.2470f, 0f, 5.4410f),
        new Vector3(-0.9460f, 0f, 4.7960f),
        new Vector3(-0.4730f, 0f, 4.2370f),
        new Vector3(0f, 0f, 3.5920f)
    };

    [MenuItem("VR_Cross/Faixa continua + metrica de controle")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAIXA] faixa continua e metrica de controle aplicadas");
    }

    public static void Aplicar(Scene cena)
    {
        GarantirPasta(MeshFolder);

        var cone = Encontrar("Traffic_Cone");
        var rig = Encontrar("XR Origin (VR)");
        var cadeira = Encontrar("CadeiraC400");

        var faixa = CriarOuReutilizarFaixa();
        var controlador = faixa.GetComponent<FaixaGuiaController>();
        if (controlador == null) controlador = faixa.AddComponent<FaixaGuiaController>();
        controlador.DefinirWaypoints(Waypoints, Largura, Altura, 20);

        // Malha única, sem colisor: custo de física zero.
        var malha = ConstruirMalhaAsset(controlador);
        var filtro = faixa.GetComponent<MeshFilter>();
        if (filtro == null) filtro = faixa.AddComponent<MeshFilter>();
        filtro.sharedMesh = malha;

        var renderer = faixa.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = faixa.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = MaterialFaixa();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;

        foreach (var colisor in faixa.GetComponents<Collider>())
            Object.DestroyImmediate(colisor);

        faixa.transform.position = Vector3.zero;
        faixa.transform.rotation = Quaternion.identity;
        faixa.transform.localScale = Vector3.one;
        EditorUtility.SetDirty(faixa);

        // ------- métrica no mesmo objeto do cronômetro -------
        var cronometro = Encontrar("Game_Cronometro");
        var avaliador = cronometro != null
            ? cronometro.GetComponent<AvaliadorControleFaixa>()
            : null;
        if (avaliador == null)
        {
            var alvo = cronometro != null ? cronometro : new GameObject("Game_Controle_Faixa");
            avaliador = alvo.AddComponent<AvaliadorControleFaixa>();
        }

        var cron = cronometro != null ? cronometro.GetComponent<CorridaCronometro>() : null;
        avaliador.faixa = controlador;
        avaliador.cadeira = rig != null ? rig.transform : null;
        avaliador.rodaEsquerda = null;
        avaliador.rodaDireita = null;
        if (cadeira != null)
        {
            var c400 = cadeira.GetComponent<VRCross.CadeiraC400Controller>();
            if (c400 != null)
            {
                avaliador.rodaEsquerda = c400.rodaTraseiraEsq != null
                    ? c400.rodaTraseiraEsq : c400.rodaDianteiraEsq;
                avaliador.rodaDireita = c400.rodaTraseiraDir != null
                    ? c400.rodaTraseiraDir : c400.rodaDianteiraDir;
            }
        }
        if (avaliador.rodaEsquerda == null || avaliador.rodaDireita == null)
            avaliador.AutoLigar();

        if (cron != null)
        {
            cron.avaliadorControle = avaliador;
            EditorUtility.SetDirty(cron);
        }
        EditorUtility.SetDirty(avaliador);

        // ------- diagnóstico de segurança geométrica -------
        float menorDistancia = controlador.MenorDistanciaLinha(
            cone != null ? cone.transform.position : new Vector3(0f, 0f, 6f));
        float raioCone = cone != null ? RaioHorizontal(cone) : 0.25f;
        float maiorX = 0f;
        for (int i = 0; i < controlador.ContagemPontos; i++)
            maiorX = Mathf.Max(maiorX, Mathf.Abs(controlador.PontoMundo(i).x));

        Debug.Log(string.Format(
            "[FAIXA] comprimento={0:F2} m | largura={1:F3} m | pontos={2} | " +
            "menorDistanciaCentro-Cone={3:F2} m | raioCone={4:F2} m | " +
            "folgaLivreCone={5:F2} m | maior|x|={6:F2} m",
            controlador.ComprimentoCaminho, Largura, controlador.ContagemPontos,
            menorDistancia, raioCone, menorDistancia - raioCone - (Largura * 0.5f), maiorX));

        if (menorDistancia - raioCone < 1.05f)
            Debug.LogWarning("[FAIXA] A faixa pode estar perto demais do cone. Revise o raio do laço.");
    }

    static GameObject CriarOuReutilizarFaixa()
    {
        // Encontrar inclui objetos inativos; a faixa em si fica ativa, mas a
        // busca inclusiva evita criar uma segunda cópia se ela for desativada.
        var existente = Encontrar(NomeFaixa);
        if (existente != null)
        {
            existente.transform.SetParent(null, true);
            return existente;
        }
        return new GameObject(NomeFaixa);
    }

    static GameObject Encontrar(string nome)
    {
        var direto = GameObject.Find(nome);
        if (direto != null) return direto;
        return Resources.FindObjectsOfTypeAll<Transform>()
            .Where(t => t.gameObject.scene.IsValid() && t.name == nome)
            .Select(t => t.gameObject)
            .FirstOrDefault();
    }

    static void GarantirPasta(string caminho)
    {
        if (AssetDatabase.IsValidFolder(caminho)) return;
        string pai = System.IO.Path.GetDirectoryName(caminho)?.Replace('\\', '/');
        string nome = System.IO.Path.GetFileName(caminho);
        if (!string.IsNullOrEmpty(pai) && !AssetDatabase.IsValidFolder(pai))
            GarantirPasta(pai);
        AssetDatabase.CreateFolder(pai, nome);
    }

    static Mesh ConstruirMalhaAsset(FaixaGuiaController controlador)
    {
        var temporaria = controlador.ConstruirMalha();
        if (temporaria == null)
        {
            Debug.LogError("[FAIXA] nao foi possivel gerar a malha da faixa");
            return null;
        }

        var existente = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existente == null)
        {
            AssetDatabase.CreateAsset(temporaria, MeshPath);
            existente = temporaria;
        }
        else
        {
            // Copia os dados para o asset já existente, sem trocar referências.
            existente.Clear();
            existente.SetVertices(temporaria.vertices);
            existente.SetNormals(temporaria.normals);
            existente.SetUVs(0, temporaria.uv);
            existente.SetTriangles(temporaria.triangles, 0);
            existente.RecalculateBounds();
            existente.name = "FaixaGuiaContinua_Mesh";
            Object.DestroyImmediate(temporaria);
            EditorUtility.SetDirty(existente);
        }
        return existente;
    }

    static Material MaterialFaixa()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "Faixa_Guia_Continua" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        // Amarelo quente, opaco e com brilho próprio suave: lê bem no piso verde
        // sem competir com a faixa branca de largada.
        var cor = new Color(1.00f, 0.82f, 0.16f, 1f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", cor);
        if (material.HasProperty("_Color")) material.SetColor("_Color", cor);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.22f);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(0.42f, 0.31f, 0.04f, 1f));
            if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", null);
        }
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static float RaioHorizontal(GameObject objeto)
    {
        var renderers = objeto.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0.25f;
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return Mathf.Max(b.extents.x, b.extents.z);
    }

    /// <summary>Remove a faixa e a métrica, deixando a corrida como antes.</summary>
    [MenuItem("VR_Cross/Restaurar sem faixa continua")]
    public static void Remover()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        var faixa = GameObject.Find(NomeFaixa);
        if (faixa != null) Object.DestroyImmediate(faixa);

        var cron = GameObject.Find("Game_Cronometro");
        if (cron != null)
        {
            var avaliador = cron.GetComponent<AvaliadorControleFaixa>();
            if (avaliador != null) Object.DestroyImmediate(avaliador);
            var corrida = cron.GetComponent<CorridaCronometro>();
            if (corrida != null)
            {
                corrida.avaliadorControle = null;
                EditorUtility.SetDirty(corrida);
            }
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[FAIXA] faixa continua removida");
    }
}
#endif
