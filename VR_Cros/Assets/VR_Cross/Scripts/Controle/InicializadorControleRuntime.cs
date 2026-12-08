using SeriusGames.Entrada;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRCross.Controle
{
    /// <summary>
    /// Garante que o conjunto de controle (roteador, adaptadores, gerenciador e
    /// menu) exista em tempo de execucao, mesmo que o setup de Editor
    /// (VR_Cross > Controle > Configurar Controle Completo) nao tenha sido
    /// executado.
    ///
    /// Regras:
    /// - Se ja existe um GerenciadorModoControle na cena, nao cria nada.
    /// - So age em cenas que tenham DirectLocomotion ou CadeiraC400Controller,
    ///   para nao colocar o menu em cenas de menu/teste sem cadeira.
    /// - O objeto criado pertence a cena atual; ao trocar de cena ele e
    ///   recriado se a nova cena tambem tiver a cadeira.
    /// - O modo inicial e o Joystick (nativo) e a preferencia NAO e salva,
    ///   para uma sessao de teste nao deixar a cadeira parada na proxima.
    /// </summary>
    public static class InicializadorControleRuntime
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Instalar()
        {
            SceneManager.sceneLoaded -= AoCarregarCena;
            SceneManager.sceneLoaded += AoCarregarCena;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void GarantirNoInicio()
        {
            Garantir();
        }

        private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
        {
            Garantir();
        }

        /// <summary>
        /// Cria o controle de modos na cena atual se ele ainda nao existir.
        /// Publico porque o DirectLocomotion chama no OnEnable: assim o menu
        /// aparece mesmo com Reload Domain/Scene desligados no Editor.
        /// </summary>
        public static void Garantir()
        {
            if (Object.FindAnyObjectByType<GerenciadorModoControle>(FindObjectsInactive.Include) != null)
            {
                // Garante o controlador real mesmo em cenas ja configuradas.
                if (Object.FindAnyObjectByType<CadeiraRealControl>(FindObjectsInactive.Include) == null)
                {
                    var existente = Object.FindAnyObjectByType<GerenciadorModoControle>(FindObjectsInactive.Include);
                    if (existente != null)
                    {
                        var raizExistente = existente.gameObject;
                        var roteadorExistente = raizExistente.GetComponent<RoteadorEntrada>();
                        var locomotionExistente = existente.locomotion;
                        var cadeiraExistente = existente.cadeira;
                        var emotivExistente = existente.adaptadorEmotiv;
                        var controladorReal = raizExistente.AddComponent<CadeiraRealControl>();
                        controladorReal.adaptador = emotivExistente;
                        controladorReal.roteador = roteadorExistente;
                        controladorReal.locomotion = locomotionExistente;
                        controladorReal.cadeira = cadeiraExistente;
                        controladorReal.gerenciador = existente;
                        Debug.Log("[CONTROLE] CadeiraRealControl adicionado a cena existente.");
                    }
                }
                return;
            }

            var locomotion = Object.FindAnyObjectByType<DirectLocomotion>(FindObjectsInactive.Include);
            var cadeira = Object.FindAnyObjectByType<CadeiraC400Controller>(FindObjectsInactive.Include);

            if (locomotion == null && cadeira == null) return;

            var raiz = new GameObject("ControleModos_Cadeira");

            var roteador = raiz.AddComponent<RoteadorEntrada>();
            roteador.perfil = CriarPerfil();
            roteador.ativo = false;

            var emotiv = CriarImu(raiz, "EMOTIV", 5005);
            var voz = CriarVoz(raiz, "Voz", 5006);
            var imu = CriarImu(raiz, "IMU", 5007);
            var joystick = CriarJoystick(raiz, "Joystick");

            roteador.dispositivos.Clear();
            roteador.dispositivos.Add(emotiv);
            roteador.dispositivos.Add(voz);
            roteador.dispositivos.Add(imu);
            roteador.dispositivos.Add(joystick);

            var gerenciador = raiz.AddComponent<GerenciadorModoControle>();
            gerenciador.locomotion = locomotion;
            gerenciador.cadeira = cadeira;
            gerenciador.entradaModular = roteador;
            gerenciador.adaptadorEmotiv = emotiv;
            gerenciador.adaptadorVoz = voz;
            gerenciador.adaptadorImu = imu;
            gerenciador.adaptadorJoystick = joystick;
            gerenciador.modoInicial = ModoControle.Joystick;
            gerenciador.salvarPreferencia = false;
            gerenciador.usarJoystickNativo = true;

            var menu = raiz.AddComponent<MenuModoControle>();
            menu.gerenciador = gerenciador;
            menu.mostrarAoIniciar = true;

            // Controle real da C400: mediana, histerese, dwell, eixo dominante
            // e velocity-gating, portados do controle_imu.py.
            var real = raiz.AddComponent<CadeiraRealControl>();
            real.adaptador = emotiv;
            real.roteador = roteador;
            real.locomotion = locomotion;
            real.cadeira = cadeira;
            real.gerenciador = gerenciador;

            if (locomotion != null)
            {
                locomotion.entradaModular = roteador;
                locomotion.aceitarControlesNativos = true;
                locomotion.aceitarGiroModular = false;
                locomotion.moverNaDirecaoDoRig = false;
            }

            if (cadeira != null && cadeira.locomotion == null)
                cadeira.locomotion = locomotion;

            Debug.Log("[CONTROLE] Menu criado automaticamente em runtime (sem setup de Editor).");
        }

        private static PerfilEntrada CriarPerfil()
        {
            var perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
            perfil.name = "PerfilEntrada_Runtime";
            perfil.mapeamentos.Clear();

            // EMOTIV: imagética move para frente; yaw calibrado da cabeça gira.
            // pitch também é mapeado para o modo IMU-only (--somente-mot), em
            // que a ponte envia comandos digitais estáveis (-1/0/+1).
            Add(perfil, "EMOTIV", "forward", AcaoEntrada.MovimentoY, 1.3f, 0.08f, false);
            Add(perfil, "EMOTIV", "pitch", AcaoEntrada.MovimentoY, 1.0f, 0.15f, false);
            Add(perfil, "EMOTIV", "yaw", AcaoEntrada.Giro, 1.2f, 0.25f, false);

            // Voz: comandos pontuais da ponte_voz.py.
            Add(perfil, "Voz", "forward", AcaoEntrada.MovimentoY, 1f, 0.10f, false);
            Add(perfil, "Voz", "backward", AcaoEntrada.MovimentoY, 1f, 0.10f, true);
            Add(perfil, "Voz", "turn", AcaoEntrada.Giro, 1f, 0.05f, false);
            Add(perfil, "Voz", "iniciar", AcaoEntrada.Iniciar, 1f, 0.50f, false);
            Add(perfil, "Voz", "parar", AcaoEntrada.Parar, 1f, 0.50f, false);

            // IMU genérico (porta 5007): mesmo contrato do EMOTIV.
            Add(perfil, "IMU", "pitch", AcaoEntrada.MovimentoY, 1.3f, 0.10f, false);
            Add(perfil, "IMU", "yaw", AcaoEntrada.Giro, 1.2f, 0.25f, false);

            // Joystick modular opcional.
            Add(perfil, "Joystick", "axisY", AcaoEntrada.MovimentoY, 1f, 0.12f, false);
            Add(perfil, "Joystick", "axisX", AcaoEntrada.Giro, 1f, 0.12f, false);
            Add(perfil, "Joystick", "iniciar", AcaoEntrada.Iniciar, 1f, 0.50f, false);
            Add(perfil, "Joystick", "parar", AcaoEntrada.Parar, 1f, 0.50f, false);

            return perfil;
        }

        private static void Add(PerfilEntrada perfil, string origem, string sinal,
            AcaoEntrada acao, float escala, float zonaMorta, bool inverter)
        {
            perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
            {
                origem = origem,
                sinal = sinal,
                acao = acao,
                escala = escala,
                zonaMorta = zonaMorta,
                inverter = inverter
            });
        }

        private static AdaptadorImuUdp CriarImu(GameObject raiz, string id, int porta)
        {
            var a = raiz.AddComponent<AdaptadorImuUdp>();
            a.id = id;
            a.port = porta;
            a.ativo = false;
            a.timeout = 0.6f;
            return a;
        }

        private static AdaptadorVozUdp CriarVoz(GameObject raiz, string id, int porta)
        {
            var a = raiz.AddComponent<AdaptadorVozUdp>();
            a.id = id;
            a.port = porta;
            a.ativo = false;
            a.timeout = 0.6f;
            return a;
        }

        private static AdaptadorJoystick CriarJoystick(GameObject raiz, string id)
        {
            var a = raiz.AddComponent<AdaptadorJoystick>();
            a.id = id;
            a.ativo = false;
            return a;
        }
    }
}
