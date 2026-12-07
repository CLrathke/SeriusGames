#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using SeriusGames.Entrada;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Cria/reconstrói o menu de escolha do método de controle na Cena_Corredor.
/// Usa botões (não Dropdown/TMP template) para evitar o erro
/// "The dropdown template is not assigned". Idempotente.
/// </summary>
public static class MenuControleSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabEntrada = "Assets/VR_Cross/Prefabs/EntradaModular.prefab";

    static readonly string[] Rotulos =
    {
        "Teclado / XR",
        "IMU (UDP)",
        "Voz",
        "Joystick USB"
    };

    [MenuItem("VR_Cross/Menu de controle (IMU/voz/joystick)")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);

        // Garante o EntradaModular na cena.
        var entrada = GameObject.Find("EntradaModular");
        if (entrada == null && File.Exists(PrefabEntrada))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabEntrada);
            if (prefab != null) entrada = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cena);
        }

        // Canvas de menu.
        var canvasGO = GameObject.Find("Canvas_MenuControle");
        if (canvasGO == null)
        {
            canvasGO = new GameObject("Canvas_MenuControle");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGO.AddComponent<GraphicRaycaster>();
        }
        if (canvasGO.GetComponent<GraphicRaycaster>() == null)
            canvasGO.AddComponent<GraphicRaycaster>();

        GaranteEventSystem();

        // Remove TODOS os controllers antigos para não duplicar listeners.
        var antigosCtrl = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var go in antigosCtrl)
            if (go != null && go.name == "MenuControle") Object.DestroyImmediate(go);

        // Limpa filhos antigos do canvas.
        for (int i = canvasGO.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(canvasGO.transform.GetChild(i).gameObject);

        // Painel
        var painel = new GameObject("Painel");
        painel.transform.SetParent(canvasGO.transform, false);
        var imgPainel = painel.AddComponent<Image>();
        imgPainel.color = new Color(0.05f, 0.08f, 0.18f, 0.88f);
        var rtPainel = painel.GetComponent<RectTransform>();
        rtPainel.anchorMin = new Vector2(0.5f, 0.5f);
        rtPainel.anchorMax = new Vector2(0.5f, 0.5f);
        rtPainel.sizeDelta = new Vector2(520, 440);

        var tituloGO = CriarTexto(painel.transform, "Titulo", "Método de controle", 26, FontStyles.Bold,
            new Color(0.40f, 0.95f, 1f, 1f));
        Posicionar(tituloGO, new Vector2(0, 178), new Vector2(480, 34));

        var instrucaoGO = CriarTexto(painel.transform, "Instrucao", "Selecione uma opção e clique em CONFIRMAR", 14, FontStyles.Italic,
            new Color(0.72f, 0.82f, 0.96f, 0.9f));
        Posicionar(instrucaoGO, new Vector2(0, 146), new Vector2(480, 26));

        // Botões de método (radio-style).
        var botoes = new Button[Rotulos.Length];
        float[] ys = { 92f, 38f, -16f, -70f };
        for (int i = 0; i < Rotulos.Length; i++)
        {
            botoes[i] = CriarBotao(
                painel.transform,
                "BotaoMetodo_" + i,
                Rotulos[i],
                new Vector2(0, ys[i]),
                new Vector2(420, 44),
                new Color(0.08f, 0.14f, 0.30f, 0.95f));
        }

        var btnConfirmar = CriarBotao(
            painel.transform,
            "BotaoConfirmar",
            "CONFIRMAR",
            new Vector2(0, -142),
            new Vector2(240, 50),
            new Color(0.05f, 0.65f, 0.95f, 1f));

        var statusGO = CriarTexto(painel.transform, "Status", "Método salvo: Teclado / XR", 14, FontStyles.Normal,
            new Color(0.75f, 0.86f, 1f, 0.95f));
        Posicionar(statusGO, new Vector2(0, -194), new Vector2(480, 40));

        // Controller
        var ctrlGO = new GameObject("MenuControle");
        var ctrl = ctrlGO.AddComponent<MenuControle>();
        ctrl.botoesMetodo = botoes;
        ctrl.botaoConfirmar = btnConfirmar;
        ctrl.textoStatus = statusGO.GetComponent<TMP_Text>();
        if (entrada != null)
        {
            ctrl.roteador = entrada.GetComponent<RoteadorEntrada>();
            ctrl.adaptadorImu = entrada.GetComponent<AdaptadorImuUdp>();
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[MENU_CONTROLE] menu reconstruido com " + botoes.Length +
            " botoes de metodo; roteador=" + (ctrl.roteador != null) +
            "; adaptadorImu=" + (ctrl.adaptadorImu != null) + ".");
    }

    static void GaranteEventSystem()
    {
        var es = GameObject.Find("EventSystem");
        if (es == null)
        {
            es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
        }

        if (es.GetComponent<BaseInputModule>() == null)
        {
#if ENABLE_INPUT_SYSTEM
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }
    }

    static void Posicionar(GameObject go, Vector2 pos, Vector2 size)
    {
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static GameObject CriarTexto(Transform pai, string nome, string texto, int tamanho, FontStyles estilo, Color cor)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = texto;
        tmp.fontSize = tamanho;
        tmp.fontStyle = estilo;
        tmp.color = cor;
        tmp.alignment = TextAlignmentOptions.Center;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        return go;
    }

    static Button CriarBotao(Transform pai, string nome, string texto, Vector2 pos, Vector2 size, Color cor)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        var img = go.AddComponent<Image>();
        img.color = cor;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.95f, 1f, 1f);
        colors.pressedColor = new Color(0.65f, 0.80f, 0.95f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;

        var txtGO = CriarTexto(go.transform, "Text", texto, 18, FontStyles.Bold, Color.white);
        var rtTxt = txtGO.GetComponent<RectTransform>();
        rtTxt.anchorMin = Vector2.zero;
        rtTxt.anchorMax = Vector2.one;
        rtTxt.offsetMin = Vector2.zero;
        rtTxt.offsetMax = Vector2.zero;

        return btn;
    }
}
#endif
