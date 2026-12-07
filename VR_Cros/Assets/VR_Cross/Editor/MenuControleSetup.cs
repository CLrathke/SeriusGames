#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SeriusGames.Entrada;

/// <summary>
/// Cria/reconstrói um menu de escolha do método de controle (IMU, voz,
/// joystick, teclado/XR) na Cena_Corredor. Idempotente.
/// </summary>
public static class MenuControleSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string PrefabEntrada = "Assets/VR_Cross/Prefabs/EntradaModular.prefab";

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

        // Garante EventSystem para interação com o dropdown/botão.
        if (GameObject.Find("EventSystem") == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        // Limpa filhos antigos.
        for (int i = canvasGO.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(canvasGO.transform.GetChild(i).gameObject);

        // Painel
        var painel = new GameObject("Painel");
        painel.transform.SetParent(canvasGO.transform, false);
        var img = painel.AddComponent<Image>();
        img.color = new Color(0.05f, 0.08f, 0.18f, 0.85f);
        var rt = painel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(460, 300);

        // Título
        var tituloGO = CriarTexto(painel.transform, "Titulo", "Método de controle", 24, FontStyles.Bold,
            new Color(0.4f, 0.95f, 1f, 1f));
        var titulo = tituloGO.GetComponent<TMP_Text>();
        var rtt = titulo.GetComponent<RectTransform>();
        rtt.anchoredPosition = new Vector2(0, 110);
        rtt.sizeDelta = new Vector2(420, 32);

        // Dropdown
        var ddGO = new GameObject("DropdownMetodo");
        ddGO.transform.SetParent(painel.transform, false);
        var ddRt = ddGO.AddComponent<RectTransform>();
        ddRt.anchoredPosition = new Vector2(0, 40);
        ddRt.sizeDelta = new Vector2(400, 40);
        var ddImg = ddGO.AddComponent<Image>();
        ddImg.color = new Color(0.08f, 0.14f, 0.30f, 0.95f);
        var dd = ddGO.AddComponent<TMP_Dropdown>();
        dd.targetGraphic = ddImg;

        var captionGO = CriarTexto(ddGO.transform, "Caption", "Teclado / XR", 18, FontStyles.Normal,
            new Color(0.9f, 0.96f, 1f, 1f));
        var caption = captionGO.GetComponent<TMP_Text>();
        var cRt = caption.GetComponent<RectTransform>();
        cRt.anchorMin = Vector2.zero; cRt.anchorMax = Vector2.one;
        cRt.offsetMin = new Vector2(12, 4); cRt.offsetMax = new Vector2(-30, -4);
        dd.captionText = caption;
        dd.ClearOptions();
        dd.AddOptions(new System.Collections.Generic.List<string> { "Teclado / XR", "IMU (UDP)", "Voz", "Joystick USB" });
        dd.value = 0;

        // Botão confirmar
        var btnGO = new GameObject("BotaoConfirmar");
        btnGO.transform.SetParent(painel.transform, false);
        var btnImg = btnGO.AddComponent<Image>();
        btnImg.color = new Color(0.05f, 0.65f, 0.95f, 1f);
        var btn = btnGO.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        var btnRt = btnGO.GetComponent<RectTransform>();
        btnRt.anchoredPosition = new Vector2(0, -30);
        btnRt.sizeDelta = new Vector2(200, 44);
        var btnTxtGO = CriarTexto(btnGO.transform, "Text", "CONFIRMAR", 20, FontStyles.Bold, Color.white);
        var btnTxt = btnTxtGO.GetComponent<TMP_Text>();
        var btRt = btnTxt.GetComponent<RectTransform>();
        btRt.anchorMin = Vector2.zero; btRt.anchorMax = Vector2.one;
        btRt.offsetMin = Vector2.zero; btRt.offsetMax = Vector2.zero;

        // Status
        var statusGO = CriarTexto(painel.transform, "Status", "Método salvo: Teclado / XR", 14, FontStyles.Italic,
            new Color(0.7f, 0.8f, 0.95f, 0.9f));
        var status = statusGO.GetComponent<TMP_Text>();
        var stRt = status.GetComponent<RectTransform>();
        stRt.anchoredPosition = new Vector2(0, -90);
        stRt.sizeDelta = new Vector2(420, 40);

        // Controller
        var ctrlGO = new GameObject("MenuControle");
        var ctrl = ctrlGO.AddComponent<MenuControle>();
        ctrl.dropdownMetodo = dd;
        ctrl.botaoConfirmar = btn;
        ctrl.textoStatus = status;
        if (entrada != null)
        {
            ctrl.roteador = entrada.GetComponent<RoteadorEntrada>();
            ctrl.adaptadorImu = entrada.GetComponent<AdaptadorImuUdp>();
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[MENU_CONTROLE] menu de controle criado na cena.");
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
        return go;
    }
}
#endif