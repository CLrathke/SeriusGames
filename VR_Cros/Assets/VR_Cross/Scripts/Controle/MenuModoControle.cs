using System.Collections.Generic;
using SeriusGames.Entrada;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VRCross.Controle
{
    /// <summary>
    /// Menu em world-space para escolher o modo de controle da cadeira.
    ///
    /// O menu NAO controla a cadeira: apenas chama
    /// GerenciadorModoControle.DefinirModo(). Toda a troca de hardware e de
    /// comportamento fica centralizada no gerenciador.
    ///
    /// Formas de usar:
    /// - Botoes do painel (mouse, ou raio do controle VR se a cena tiver ray
    ///   interactors).
    /// - Teclado: Tab abre/fecha; 1..5 escolhem o modo.
    /// - Controle VR: botao Start (menu) abre/fecha; A/X avanca para o proximo
    ///   modo. Isso funciona mesmo sem ray interactor na cena.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class MenuModoControle : MonoBehaviour
    {
        [Header("Referencias")]
        [Tooltip("Gerenciador de modos. Se vazio, procura na cena.")]
        public GerenciadorModoControle gerenciador;

        [Header("Posicao no mundo")]
        [Tooltip("Distancia do painel em frente aos olhos (metros).")]
        public float distancia = 1.15f;
        [Tooltip("Altura em relacao aos olhos (negativo = um pouco abaixo).")]
        public float alturaRelativa = -0.12f;
        [Tooltip("Escala do Canvas world-space.")]
        public float escala = 0.0018f;
        [Tooltip("Suavizacao do painel seguindo a cabeca.")]
        public float suavizacaoSeguir = 8f;

        [Header("Atalhos")]
        [Tooltip("Mostra o menu ao iniciar a cena.")]
        public bool mostrarAoIniciar = true;
        [Tooltip("Tecla que abre/fecha o menu no PC.")]
        public Key teclaAlternar = Key.Tab;

        private static readonly ModoControle[] Modos =
        {
            ModoControle.PadraoVRCros,
            ModoControle.Joystick,
            ModoControle.Emotiv,
            ModoControle.Voz,
            ModoControle.Imu
        };

        private Canvas canvas;
        private readonly List<Button> botoes = new List<Button>();
        private InputAction atalhoXr;
        private InputAction proximoXr;
        private bool visivel;
        private int indiceAtual;
        private static Font fontePadrao;
        private CalibradorImuRemoto calibrador;
        private Text textoCalib;
        private string ultimoStatusCalib;

        private void Awake()
        {
            if (gerenciador == null)
                gerenciador = FindAnyObjectByType<GerenciadorModoControle>();

            calibrador = GetComponent<CalibradorImuRemoto>();
            if (calibrador == null)
                calibrador = gameObject.AddComponent<CalibradorImuRemoto>();

            CriarUI();
        }

        private void OnEnable()
        {
            if (gerenciador != null) gerenciador.AoMudarModo += AoMudarModo;
            if (atalhoXr == null) CriarAtalhosXr();
        }

        private void OnDisable()
        {
            if (gerenciador != null) gerenciador.AoMudarModo -= AoMudarModo;

            if (atalhoXr != null) { atalhoXr.Disable(); atalhoXr.Dispose(); atalhoXr = null; }
            if (proximoXr != null) { proximoXr.Disable(); proximoXr.Dispose(); proximoXr = null; }
        }

        private void Start()
        {
            if (gerenciador != null) AtualizarSelecao(gerenciador.ModoAtual);
            DefinirVisivel(mostrarAoIniciar);
            Debug.Log("[CONTROLE] Menu pronto. Tab/Start abre-fecha; 1-5 escolhe o modo. " +
                      "Visivel ao iniciar: " + mostrarAoIniciar);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb[teclaAlternar].wasPressedThisFrame)
                    DefinirVisivel(!visivel);

                if (kb.escapeKey.wasPressedThisFrame && visivel)
                    DefinirVisivel(false);

                if (kb.digit1Key.wasPressedThisFrame) Selecionar(0);
                if (kb.digit2Key.wasPressedThisFrame) Selecionar(1);
                if (kb.digit3Key.wasPressedThisFrame) Selecionar(2);
                if (kb.digit4Key.wasPressedThisFrame) Selecionar(3);
                if (kb.digit5Key.wasPressedThisFrame) Selecionar(4);
                if (visivel && kb.cKey.wasPressedThisFrame) CalibrarImu();
            }

            if (atalhoXr != null && atalhoXr.WasPressedThisFrame())
                DefinirVisivel(!visivel);

            if (visivel && proximoXr != null && proximoXr.WasPressedThisFrame())
                Selecionar((indiceAtual + 1) % Modos.Length);

            if (visivel) SeguirOlhar(false);
            if (visivel) AtualizarCalibracao();
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void Selecionar(int indice)
        {
            if (indice < 0 || indice >= Modos.Length) return;

            indiceAtual = indice;
            AtualizarVisual();

            if (gerenciador != null) gerenciador.DefinirModo(Modos[indice]);
        }

        private void AoMudarModo(ModoControle modo)
        {
            AtualizarSelecao(modo);
        }

        private void AtualizarSelecao(ModoControle modo)
        {
            for (int i = 0; i < Modos.Length; i++)
            {
                if (Modos[i] != modo) continue;
                indiceAtual = i;
                break;
            }
            AtualizarVisual();
        }

        private void AtualizarVisual()
        {
            for (int i = 0; i < botoes.Count; i++)
            {
                var img = botoes[i].targetGraphic as Image;
                if (img == null) continue;

                img.color = (i == indiceAtual)
                    ? new Color(0.10f, 0.48f, 0.95f, 1f)
                    : new Color(0.16f, 0.18f, 0.24f, 1f);
            }
        }

        private void DefinirVisivel(bool mostrar)
        {
            visivel = mostrar;
            if (canvas != null) canvas.gameObject.SetActive(mostrar);
            if (mostrar) SeguirOlhar(true);
        }

        /// <summary>Pede a calibração da IMU para a ponte Python (via UDP).</summary>
        public void CalibrarImu()
        {
            if (calibrador == null) return;
            calibrador.EnviarCalibrar();
            DefinirTextoCalib("Comando enviado. Aguardando a ponte...");
        }

        /// <summary>
        /// Mostra no menu o estado real da ponte de calibração/IMU.
        ///
        /// O status vem do heartbeat do CalibradorImuRemoto, não do adaptador
        /// do modo atual. Assim "Calibrar IMU" funciona e mostra as fases em
        /// QUALQUER modo (Padrão, Joystick, Voz...), não só em EMOTIV/IMU.
        ///
        /// O rótulo "CALIBRAÇÃO:" deixa explícito que este painel é da ponte
        /// Python de calibração e não da ponte de voz (que é outra).
        /// </summary>
        private void AtualizarCalibracao()
        {
            if (textoCalib == null) return;

            if (calibrador == null)
            {
                DefinirTextoCalib("CALIBRAÇÃO: componente da ponte ausente.");
                return;
            }

            ModoControle modo = gerenciador != null
                ? gerenciador.ModoAtual
                : ModoControle.PadraoVRCros;

            string aviso = AvisoModo(modo);

            // 1) A ponte respondeu ao heartbeat: estado real, em qualquer modo.
            if (calibrador.PonteOnline)
            {
                string fase = calibrador.CalibracaoFase;
                string instrucao = calibrador.CalibracaoInstrucao;
                string tempo = calibrador.CalibracaoTempo;

                if (calibrador.CalibracaoAtiva)
                {
                    DefinirTextoCalib(MontarFase(
                        fase, tempo, instrucao, "CALIBRAÇÃO: EM ANDAMENTO") + aviso);
                    return;
                }

                if (!string.IsNullOrEmpty(fase))
                {
                    DefinirTextoCalib(MontarFase(
                        fase, tempo, instrucao, "CALIBRAÇÃO: ONLINE") + aviso);
                    return;
                }

                string ok = calibrador.CalibracaoOk
                    ? "Calibração: OK"
                    : "Calibração: pendente";
                DefinirTextoCalib("CALIBRAÇÃO: ONLINE\n" + ok + aviso);
                return;
            }

            // 2) Sem resposta de status, mas o adaptador do modo está com
            //    dados: a ponte está viva, só não responde ao comando
            //    (versão antiga). Usa o que o pacote de dados traz.
            AdaptadorImuUdp adaptador = gerenciador != null
                ? gerenciador.AdaptadorImuAtual()
                : null;

            if (adaptador != null && adaptador.Recebendo)
            {
                if (adaptador.CalibracaoAtiva)
                {
                    DefinirTextoCalib(MontarFase(
                        adaptador.CalibracaoFase, adaptador.CalibracaoTempo,
                        adaptador.CalibracaoInstrucao, "CALIBRAÇÃO: EM ANDAMENTO") + aviso);
                    return;
                }

                string ok = adaptador.CalibracaoOk
                    ? "Calibração: OK"
                    : "Calibração: pendente";
                DefinirTextoCalib("CALIBRAÇÃO: ONLINE (dados)\n" + ok + aviso);
                return;
            }

            // 3) Nada chegou: explica exatamente o que fazer.
            if (calibrador.RecebeuResposta)
                DefinirTextoCalib(
                    "CALIBRAÇÃO: OFFLINE (parou de responder).\n"
                    + "Confira a rede e reinicie a ponte Python." + aviso);
            else
                DefinirTextoCalib(
                    "CALIBRAÇÃO: OFFLINE\n"
                    + "Rode a ponte Python no Mac/PC (UDP 5008)." + aviso);
        }

        private static string MontarFase(
            string fase, string tempo, string instrucao, string prefixo)
        {
            string linha = string.IsNullOrEmpty(fase) ? "Calibrando..." : fase;
            if (!string.IsNullOrEmpty(prefixo)) linha = prefixo + "  |  " + linha;
            if (!string.IsNullOrEmpty(tempo)) linha += "  " + tempo;
            if (!string.IsNullOrEmpty(instrucao)) linha += "\n" + instrucao;
            return linha;
        }

        private string AvisoModo(ModoControle modo)
        {
            if (gerenciador == null) return "";

            if (modo == ModoControle.Emotiv)
            {
                AdaptadorImuUdp a = gerenciador.adaptadorEmotiv;
                if (a == null || !a.Recebendo)
                    return "\nEMOTIV sem dados na porta "
                        + (a != null ? a.port.ToString() : "5005") + ".";
            }
            else if (modo == ModoControle.Imu)
            {
                AdaptadorImuUdp a = gerenciador.adaptadorImu;
                if (a == null || !a.Recebendo)
                    return "\nIMU sem dados na porta "
                        + (a != null ? a.port.ToString() : "5007") + ".";
            }
            else if (modo == ModoControle.Voz)
            {
                AdaptadorVozUdp v = gerenciador.adaptadorVoz;
                if (v == null || !v.Recebendo)
                    return "\nVOZ sem dados na porta "
                        + (v != null ? v.port.ToString() : "5006") + ".";
            }
            return "";
        }

        private void DefinirTextoCalib(string texto)
        {
            if (textoCalib == null) return;
            if (texto == ultimoStatusCalib) return;
            ultimoStatusCalib = texto;
            textoCalib.text = texto;
            textoCalib.color = new Color(0.85f, 0.92f, 1f, 1f);
        }

        private void SeguirOlhar(bool instantaneo)
        {
            if (canvas == null) return;

            Camera cam = Camera.main;
            if (cam == null) cam = FindAnyObjectByType<Camera>();
            if (cam == null) return;

            if (canvas.worldCamera == null) canvas.worldCamera = cam;
            Transform cabeca = cam.transform;

            Vector3 frente = Vector3.ProjectOnPlane(cabeca.forward, Vector3.up);
            if (frente.sqrMagnitude < 0.0001f) frente = cabeca.forward;
            frente.Normalize();

            Vector3 alvoPos = cabeca.position + frente * distancia + Vector3.up * alturaRelativa;

            Vector3 deOnde = alvoPos - cabeca.position;
            deOnde.y = 0f;
            Quaternion alvoRot = deOnde.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(deOnde.normalized, Vector3.up)
                : cabeca.rotation;

            if (instantaneo)
            {
                canvas.transform.position = alvoPos;
                canvas.transform.rotation = alvoRot;
                return;
            }

            float k = 1f - Mathf.Exp(-Mathf.Max(0.01f, suavizacaoSeguir) * Time.deltaTime);
            canvas.transform.position = Vector3.Lerp(canvas.transform.position, alvoPos, k);
            canvas.transform.rotation = Quaternion.Slerp(canvas.transform.rotation, alvoRot, k);
        }

        private void CriarAtalhosXr()
        {
            atalhoXr = new InputAction("MenuModo_Alternar", InputActionType.Button);
            // 'start' (Oculus/Quest) e 'menu' (OpenVR) cobrem os layouts comuns.
            atalhoXr.AddBinding("<XRController>{LeftHand}/start");
            atalhoXr.AddBinding("<XRController>{RightHand}/start");
            atalhoXr.AddBinding("<XRController>{LeftHand}/menu");
            atalhoXr.AddBinding("<XRController>{RightHand}/menu");
            atalhoXr.Enable();

            proximoXr = new InputAction("MenuModo_Proximo", InputActionType.Button);
            proximoXr.AddBinding("<XRController>{LeftHand}/primaryButton");
            proximoXr.AddBinding("<XRController>{RightHand}/primaryButton");
            proximoXr.Enable();
        }

        private void CriarUI()
        {
            var goCanvas = new GameObject("MenuModoControle_Canvas",
                typeof(Canvas), typeof(GraphicRaycaster));
            goCanvas.transform.SetParent(transform, false);

            canvas = goCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.sortingOrder = 100;

            var rtCanvas = (RectTransform)goCanvas.transform;
            rtCanvas.sizeDelta = new Vector2(480f, 660f);
            rtCanvas.localScale = Vector3.one * escala;

            if (goCanvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                goCanvas.AddComponent<TrackedDeviceGraphicRaycaster>();

            var goFundo = new GameObject("Fundo",
                typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            goFundo.transform.SetParent(goCanvas.transform, false);

            var rtFundo = (RectTransform)goFundo.transform;
            rtFundo.anchorMin = Vector2.zero;
            rtFundo.anchorMax = Vector2.one;
            rtFundo.offsetMin = Vector2.zero;
            rtFundo.offsetMax = Vector2.zero;

            var imgFundo = goFundo.GetComponent<Image>();
            imgFundo.color = new Color(0.04f, 0.05f, 0.08f, 0.93f);
            imgFundo.raycastTarget = true;

            var layout = goFundo.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 22, 18, 18);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CriarTexto(goFundo.transform, "MODO DE CONTROLE", 26, FontStyle.Bold, 42f);
            CriarTexto(goFundo.transform, "Cadeira C400", 16, FontStyle.Italic, 26f);

            for (int i = 0; i < Modos.Length; i++)
            {
                ModoControle modo = Modos[i];
                Button b = CriarBotao(goFundo.transform, (i + 1) + ". " + GerenciadorModoControle.NomeModo(modo));
                b.onClick.AddListener(delegate { Selecionar(indiceDe(modo)); });
            }

            CriarTexto(goFundo.transform, "CALIBRAÇÃO DA IMU", 17, FontStyle.Bold, 30f);

            Button bCalibrar = CriarBotao(goFundo.transform,
                "Calibrar IMU (cabeça)", false);
            bCalibrar.onClick.AddListener(CalibrarImu);

            textoCalib = CriarTexto(goFundo.transform,
                "Calibração: procurando a ponte...",
                13, FontStyle.Normal, 72f);

            CriarTexto(goFundo.transform,
                "Tab / Start: abrir-fechar   |   1-5: escolher   |   C: calibrar",
                13, FontStyle.Normal, 30f);

            goCanvas.SetActive(false);
        }

        private static int indiceDe(ModoControle modo)
        {
            for (int i = 0; i < Modos.Length; i++)
                if (Modos[i] == modo) return i;
            return 0;
        }

        private Text CriarTexto(Transform pai, string texto, int tamanho, FontStyle estilo, float altura)
        {
            var go = new GameObject("Texto",
                typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(pai, false);

            var t = go.GetComponent<Text>();
            t.text = texto;
            t.font = FontePadrao();
            t.fontSize = tamanho;
            t.fontStyle = estilo;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(0.92f, 0.95f, 1f, 1f);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = altura;
            le.minHeight = altura;

            return t;
        }

        private Button CriarBotao(Transform pai, string texto, bool registrar = true)
        {
            var go = new GameObject("Botao",
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(pai, false);

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 46f;
            le.minHeight = 46f;

            var img = go.GetComponent<Image>();
            img.color = new Color(0.16f, 0.18f, 0.24f, 1f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            var cores = btn.colors;
            cores.normalColor = Color.white;
            cores.highlightedColor = new Color(0.72f, 0.84f, 1f);
            cores.pressedColor = new Color(0.50f, 0.72f, 1f);
            cores.selectedColor = new Color(0.78f, 0.88f, 1f);
            btn.colors = cores;

            Text rotulo = CriarTexto(go.transform, texto, 19, FontStyle.Normal, 46f);
            var rtRotulo = (RectTransform)rotulo.transform;
            rtRotulo.anchorMin = Vector2.zero;
            rtRotulo.anchorMax = Vector2.one;
            rtRotulo.offsetMin = Vector2.zero;
            rtRotulo.offsetMax = Vector2.zero;

            if (registrar) botoes.Add(btn);
            return btn;
        }

        private static Font FontePadrao()
        {
            if (fontePadrao != null) return fontePadrao;

            try { fontePadrao = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (System.Exception) { }

            if (fontePadrao == null)
            {
                try { fontePadrao = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch (System.Exception) { }
            }

            return fontePadrao;
        }
    }
}
