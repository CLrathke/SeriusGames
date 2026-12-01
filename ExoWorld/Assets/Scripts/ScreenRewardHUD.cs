using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD de recompensas fixo no canto inferior da tela (Screen Space Overlay).
/// Duas barras: moedas (dourado) e nível (ciano). Não acompanha a cabeça.
/// </summary>
public class ScreenRewardHUD : MonoBehaviour
{
    [Header("Cores")]
    public Color coinColor = new Color(1f, 0.83f, 0.27f, 1f);
    public Color levelColor = new Color(0.42f, 0.9f, 1f, 1f);
    public Color panelColor = new Color(0.03f, 0.05f, 0.08f, 0.72f);

    [Header("Layout (pixels @ 1920x1080)")]
    public Vector2 margin = new Vector2(36f, 36f);
    public float panelWidth = 420f;
    public float panelHeight = 132f;
    public float barHeight = 18f;

    [Header("Progresso")]
    [Tooltip("Quantas moedas enchem a barra de moedas.")]
    public int coinsPerFill = 25;

    [Header("Feedback de coleta")]
    [Tooltip("Duração do texto '+N' que aparece ao coletar.")]
    public float popupLife = 1.1f;
    public float popupRise = 42f;

    private TMP_Text popupText;
    private Vector2 popupBasePos;
    private float popupTime = -1f;
    private int lastLevel = 1;

    private Image coinFill;
    private Image levelFill;
    private TMP_Text coinText;
    private TMP_Text levelText;
    private float coinShown;
    private float levelShown;
    // Evita reatribuir TMP toda frame (e o aviso de glifo ausente na fonte).
    private int ultimoScore = -1;
    private int ultimoLevel = -1;
    private int ultimoInto = -1;
    private int ultimoPerLevel = -1;

    private void OnEnable()
    {
        Coin.OnAnyCoinCollected += HandleCoinCollected;
    }

    private void OnDisable()
    {
        Coin.OnAnyCoinCollected -= HandleCoinCollected;
    }

    private void Start()
    {
        lastLevel = RewardSystem.Instance != null ? RewardSystem.Instance.Level : 1;
        Build();
    }

    private void HandleCoinCollected(Coin coin)
    {
        var rewards = RewardSystem.Instance;
        string text = "+" + (coin != null ? coin.value : 1);
        if (rewards != null && rewards.Multiplier > 1) text += "  x" + rewards.Multiplier;
        Color color = coin != null && coin.isBonus
            ? new Color(0.4f, 0.95f, 1f)
            : coinColor;
        ShowPopup(text, color);
    }

    private void ShowPopup(string text, Color color)
    {
        if (popupText == null) return;
        popupText.text = "<b>" + text + "</b>";
        popupText.color = color;
        popupTime = 0f;
        popupText.gameObject.SetActive(true);
    }

    private void Build()
    {
        var canvasGo = new GameObject("Reward Canvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        var panel = Rect("Painel", canvasGo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                         new Vector2(panelWidth, panelHeight), new Vector2(0f, 0f));
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(0f, 0f);
        panel.pivot = new Vector2(0f, 0f);
        panel.anchoredPosition = margin;
        var panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = panelColor;
        panelImage.raycastTarget = false;

        coinText = Label("Texto Moedas", panel, new Vector2(16f, panelHeight - 30f), new Vector2(panelWidth - 32f, 26f), coinColor, 26f);
        coinFill = Bar("Barra Moedas", panel, 16f, panelHeight - 56f, coinColor);
        levelText = Label("Texto Nivel", panel, new Vector2(16f, panelHeight - 88f), new Vector2(panelWidth - 32f, 26f), levelColor, 24f);
        levelFill = Bar("Barra Nivel", panel, 16f, 14f, levelColor);

        coinText.text = "<b><color=#FFD447>MOEDAS 0</color></b>";
        levelText.text = "<b><color=#6BE6FF>NÍVEL 1</color></b>  <size=75%><color=#D8F4FF>0/10</color></size>";

        popupBasePos = new Vector2(0f, panelHeight + 6f);
        popupText = Label("Texto Coleta", panel, popupBasePos,
                          new Vector2(panelWidth, 40f), coinColor, 34f);
        popupText.alignment = TextAlignmentOptions.Center;
        popupText.gameObject.SetActive(false);
    }

    private RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
                               Vector2 size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0f, 0f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        return rt;
    }

    private TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, Color color, float fontSize)
    {
        var rt = Rect(name, parent, Vector2.zero, Vector2.zero, size, position);
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = fontSize;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private Image Bar(string name, Transform parent, float x, float y, Color color)
    {
        float width = panelWidth - 32f;
        var back = Rect(name + " Fundo", parent, Vector2.zero, Vector2.zero, new Vector2(width, barHeight), new Vector2(x, y));
        var backImage = back.gameObject.AddComponent<Image>();
        backImage.color = new Color(0.01f, 0.02f, 0.03f, 0.9f);
        backImage.raycastTarget = false;

        var fill = Rect(name + " Preenchimento", back, Vector2.zero, Vector2.zero, new Vector2(width, barHeight), Vector2.zero);
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = color;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = 0;
        fillImage.fillAmount = 0f;
        fillImage.raycastTarget = false;
        return fillImage;
    }

    private void Update()
    {
        var spawner = CoinSpawner.Instance;
        var rewards = RewardSystem.Instance;

        int score = spawner != null ? spawner.Score : 0;
        int into = rewards != null ? rewards.CoinsIntoLevel : 0;
        int perLevel = rewards != null ? Mathf.Max(1, rewards.coinsPerLevel) : 1;
        int level = rewards != null ? rewards.Level : 1;

        float k = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        coinShown = Mathf.Lerp(coinShown, Mathf.Clamp01((float)score / Mathf.Max(1, coinsPerFill)), k);
        levelShown = Mathf.Lerp(levelShown, Mathf.Clamp01((float)into / perLevel), k);

        if (coinFill != null) coinFill.fillAmount = coinShown;
        if (levelFill != null) levelFill.fillAmount = levelShown;

        if (coinText != null && score != ultimoScore)
        {
            ultimoScore = score;
            coinText.text = "<b><color=#FFD447>MOEDAS " + score + "</color></b>";
        }
        if (levelText != null && (level != ultimoLevel || into != ultimoInto || perLevel != ultimoPerLevel))
        {
            ultimoLevel = level;
            ultimoInto = into;
            ultimoPerLevel = perLevel;
            levelText.text = "<b><color=#6BE6FF>NÍVEL " + level + "</color></b>  <size=75%><color=#D8F4FF>" +
                             into + "/" + perLevel + "</color></size>";
        }

        if (level > lastLevel)
        {
            lastLevel = level;
            ShowPopup("NÍVEL " + level + "!", levelColor);
        }
        else if (level < lastLevel)
        {
            lastLevel = level;
        }

        if (popupTime >= 0f && popupText != null)
        {
            popupTime += Time.unscaledDeltaTime;
            float t = popupTime / Mathf.Max(0.1f, popupLife);
            if (t >= 1f)
            {
                popupTime = -1f;
                popupText.gameObject.SetActive(false);
            }
            else
            {
                popupText.rectTransform.anchoredPosition = popupBasePos + Vector2.up * (popupRise * t);
                Color c = popupText.color;
                c.a = 1f - t * t;
                popupText.color = c;
            }
        }
    }
}
