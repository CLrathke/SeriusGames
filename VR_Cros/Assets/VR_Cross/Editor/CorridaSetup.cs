#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Rodada do "game" da cadeira ate o cone. Idempotente: pode rodar quantas
/// vezes for preciso sem duplicar faixa, menu, audio ou cronometro.
///
///  - cone centralizado (x=0) a 6,00 m da cadeira, com material URP Lit e as
///    texturas do proprio pacote StylizedTrafficCone;
///  - faixa branca no piso em z=1,00 (1 m a frente da cadeira, visivel);
///  - faixa guia contínua amarela, em laço ao redor do cone, sem colisor;
///  - sem menu: o jogo ja comeca ativo ao abrir a cena;
///  - audio de aviso leve no inicio da contagem;
///  - CorridaCronometro: cruzar a faixa para frente inicia; voltar a cruzar
///    encerra a volta completa e salva tempo + controle em PlayerPrefs + JSON;
///  - o tempo e o controle só aparecem depois de concluido.
/// Nao mexe em controles, maos, joysticks, locomocao, NPC ou camera.
/// </summary>
public static class CorridaSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PastaCone = "Assets/StylizedTrafficCone/";
    const string MatCone = "Assets/VR_Cross/Materials/Cone_Laranja_URP.mat";
    const string MatFaixa = "Assets/VR_Cross/Materials/Faixa_Partida_Branca.mat";
    const string Audio = "Assets/VR_Cross/Audio/inicio_contagem.wav";
    const string Fonte = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    const float DistanciaCone = 6f;
    const float ZFaixa = 1f; // 1 m a frente da cadeira (z=0), dentro do campo de visao
    const float EscalaCanvas = 0.0011f;

    [MenuItem("VR_Cross/Corrida: cone, faixa e cronometro (sem menu)")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[CORRIDA] cone a 6 m, faixa a 1 m e cronometro na 1ª passagem aplicados (sem menu)");
    }

    public static void Aplicar(Scene cena)
    {
        PrepararTexturas();
        var material = MaterialCone();
        var cone = AjustarCone();
        if (cone == null) { Debug.LogError("[CORRIDA] Traffic_Cone nao encontrado na cena"); return; }
        var renderer = cone.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        var faixa = FaixaBranca();
        var rig = GameObject.Find("XR Origin (VR)");
        var cronometro = Cronometro();
        // Menu removido a pedido: nada deve cobrir a visao ao abrir a cena.
        var menuAntigo = GameObject.Find("Game_Menu");
        if (menuAntigo != null) UnityEngine.Object.DestroyImmediate(menuAntigo);
        var resultado = Resultado();
        var texto = resultado.GetComponentInChildren<TextMeshProUGUI>(true);

        cronometro.cadeira = rig != null ? rig.transform : null;
        cronometro.cone = cone;
        cronometro.zFaixa = ZFaixa;
        cronometro.passagensParaIniciar = 1;
        cronometro.raioChegada = 1.0f;
        cronometro.somInicio = cronometro.GetComponent<AudioSource>();
        cronometro.resultado = resultado;
        cronometro.textoResultado = texto;
        EditorUtility.SetDirty(cronometro);

        // Faixa guia contínua + métrica de controle (idempotente).
        FaixaGuiaSetup.Aplicar(cena);

        Debug.Log("[CORRIDA] cone=" + cone.position.ToString("F2") +
                  " faixa=" + faixa.transform.position.ToString("F2") +
                  " distancia cadeira-cone=" +
                  (rig != null ? Vector3.Distance(rig.transform.position, cone.position) : -1f).ToString("F2") + " m");
    }

    /// <summary>Texturas importadas do pacote: albedo em sRGB, dados em linear.</summary>
    static void PrepararTexturas()
    {
        foreach (var nome in new[] { "T_Traffic_Cone_BC", "T_Traffic_Cone_N", "T_Traffic_Cone_MS", "T_Traffic_Cone_AO" })
        {
            string caminho = PastaCone + "Textures/" + nome + ".png";
            var importer = AssetImporter.GetAtPath(caminho) as TextureImporter;
            if (importer == null) { Debug.LogError("[CORRIDA] textura faltando: " + caminho); continue; }
            bool srgb = nome.EndsWith("_BC");
            if (importer.sRGBTexture != srgb || importer.textureCompression != TextureImporterCompression.Compressed)
            {
                importer.sRGBTexture = srgb;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }
        if (AssetImporter.GetAtPath(Audio) is AudioImporter ai)
        {
            var cfg = ai.defaultSampleSettings;
            if (!ai.forceToMono || cfg.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                ai.forceToMono = true;
                cfg.loadType = AudioClipLoadType.DecompressOnLoad;
                ai.defaultSampleSettings = cfg;
                ai.SaveAndReimport();
            }
        }
    }

    static Material MaterialCone()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatCone);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("[CORRIDA] shader URP Lit faltando"); return null; }
            mat = new Material(shader) { name = "Cone_Laranja_URP" };
            AssetDatabase.CreateAsset(mat, MatCone);
        }
        Tex(mat, "_BaseMap", "T_Traffic_Cone_BC");
        Tex(mat, "_BumpMap", "T_Traffic_Cone_N");
        Tex(mat, "_MetallicGlossMap", "T_Traffic_Cone_MS");
        Tex(mat, "_OcclusionMap", "T_Traffic_Cone_AO");
        // Branco puro preserva o laranja e as faixas reflexivas da textura BC.
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.35f);
        mat.SetFloat("_BumpScale", 1f);
        mat.SetFloat("_OcclusionStrength", 1f);
        mat.SetFloat("_SmoothnessTextureChannel", 0f);
        mat.SetFloat("_Cull", 2f);
        // Realce minimo: o cone fica legivel a 6 m sem perder a textura nem
        // parecer autoiluminado (a iluminacao do corredor e bastante suave).
        if (mat.HasProperty("_EmissionMap") && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            var bc = AssetDatabase.LoadAssetAtPath<Texture>(PastaCone + "Textures/T_Traffic_Cone_BC.png");
            mat.SetTexture("_EmissionMap", bc);
            mat.SetColor("_EmissionColor", new Color(0.85f, 0.30f, 0.11f, 1f));
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Tex(Material mat, string prop, string nome)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture>(PastaCone + "Textures/" + nome + ".png");
        if (t == null) Debug.LogError("[CORRIDA] textura " + nome + " faltando");
        else mat.SetTexture(prop, t);
    }

    static Transform AjustarCone()
    {
        var go = GameObject.Find("Traffic_Cone");
        if (go == null)
        {
            var instancias = Resources.FindObjectsOfTypeAll<Transform>()
                .Where(t => t.gameObject.scene.IsValid() && t.name.Contains("Cone")).ToArray();
            if (instancias.Length == 0) return null;
            go = instancias[0].gameObject;
        }
        var t = go.transform;
        t.position = new Vector3(0f, 0f, DistanciaCone);
        t.rotation = Quaternion.identity;
        // Mantem a escala original do prefab (nao a altera).
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        EditorUtility.SetDirty(go);
        return t;
    }

    static Transform FaixaBranca()
    {
        var existente = GameObject.Find("Faixa_Partida_Branca");
        GameObject go;
        if (existente == null)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Faixa_Partida_Branca";
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }
        else
        {
            go = existente;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }
        go.transform.position = new Vector3(0f, 0.004f, ZFaixa);
        go.transform.rotation = Quaternion.identity;
        // 0,22 m de profundidade: continua sendo uma faixa fina, mas aparece
        // com um leve olhar para baixo sem exigir que o usuario se incline.
        go.transform.localScale = new Vector3(5.6f, 0.008f, 0.22f);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatFaixa);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                mat = new Material(shader) { name = "Faixa_Partida_Branca" };
                AssetDatabase.CreateAsset(mat, MatFaixa);
            }
        }
        if (mat != null)
        {
            foreach (var p in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_OcclusionMap", "_MetallicGlossMap" })
                if (mat.HasProperty(p)) mat.SetTexture(p, null);
            mat.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.96f, 1f));
            mat.SetColor("_Color", new Color(0.96f, 0.96f, 0.96f, 1f));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.25f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.26f, 0.26f, 0.26f, 1f));
            }
            EditorUtility.SetDirty(mat);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        EditorUtility.SetDirty(go);
        return go.transform;
    }

    static CorridaCronometro Cronometro()
    {
        var go = GameObject.Find("Game_Cronometro");
        if (go == null) go = new GameObject("Game_Cronometro");
        var c = go.GetComponent<CorridaCronometro>();
        if (c == null) c = go.AddComponent<CorridaCronometro>();
        var src = go.GetComponent<AudioSource>();
        if (src == null) src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = false;
        src.spatialBlend = 0f; // ouvido direto, sinal discreto
        src.volume = 0.9f;
        src.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Audio);
        if (src.clip == null) Debug.LogError("[CORRIDA] clip de audio faltando: " + Audio);
        EditorUtility.SetDirty(src);
        EditorUtility.SetDirty(c);
        return c;
    }

    static GameObject Resultado()
    {
        // Painel maior para acomodar tempo + controle + desvio/equilíbrio.
        var canvas = CanvasObject("Game_Resultado", new Vector3(0f, 1.58f, 1.10f), 1200f, 260f);
        Fundo(canvas.transform, new Color(0.04f, 0.04f, 0.05f, 0.80f));
        Txt(canvas.transform, "Tempo", "", 46, new Vector2(0f, 0f), new Vector2(1120f, 220f));
        canvas.SetActive(false);
        EditorUtility.SetDirty(canvas);
        return canvas;
    }

    static GameObject CanvasObject(string nome, Vector3 pos, float largura, float altura)
    {
        // O painel fica inativo entre tentativas. GameObject.Find ignora objetos
        // inativos, entao usamos uma busca que inclui inativos para nao criar um
        // canvas novo a cada rodada.
        var go = EncontrarInclusivo(nome);
        if (go == null)
            go = new GameObject(nome, typeof(RectTransform), typeof(Canvas),
                                typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = false;
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(largura, altura);
        rect.localScale = Vector3.one * EscalaCanvas;
        rect.position = pos;
        rect.rotation = Quaternion.Euler(0f, 180f, 0f); // voltado para o sentado
        if (go.GetComponent<CanvasScaler>() == null) go.AddComponent<CanvasScaler>();
        if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
        EditorUtility.SetDirty(go);
        return go;
    }

    static void Fundo(Transform pai, Color cor)
    {
        var existente = pai.Find("Fundo");
        GameObject go;
        if (existente != null)
        {
            go = existente.gameObject;
        }
        else
        {
            go = new GameObject("Fundo", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(pai, false);
        }
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = cor;
        img.raycastTarget = false;
    }

    static TextMeshProUGUI Txt(Transform pai, string nome, string texto, int tamanho,
                               Vector2 pos, Vector2 tam)
    {
        var existente = pai.Find(nome);
        GameObject go;
        if (existente != null)
        {
            go = existente.gameObject;
        }
        else
        {
            go = new GameObject(nome, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(pai, false);
        }
        var r = go.GetComponent<RectTransform>();
        r.sizeDelta = tam;
        r.anchoredPosition = pos;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (t == null) t = go.AddComponent<TextMeshProUGUI>();
        var fonte = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonte);
        if (fonte != null) t.font = fonte;
        t.text = texto;
        t.fontSize = tamanho;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>
    /// Busca um objeto da cena incluindo os inativos (GameObject.Find nao acha
    /// o painel de resultado enquanto ele esta escondido entre tentativas).
    /// </summary>
    static GameObject EncontrarInclusivo(string nome) =>
        Resources.FindObjectsOfTypeAll<Transform>()
            .Where(t => t.gameObject.scene.IsValid() && t.name == nome)
            .Select(t => t.gameObject)
            .FirstOrDefault();
}
#endif
