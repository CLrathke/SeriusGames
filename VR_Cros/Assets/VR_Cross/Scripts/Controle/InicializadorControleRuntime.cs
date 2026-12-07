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
            if (Object.FindAnyObjectByType<GerenciadorModoControle>(FindObjectsInactive.Include) != null) return;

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

            // EMOTIV (imagética): o "push" da imagética move para frente.
            // O yaw calibrado da cabeça gira; a imagética não gera giro.
            Add(perfil, "EMOTIV", "forward", AcaoEntrada.MovimentoY, 1.3f, 0.08f, false);
            Add(perfil, "EMOTIV", "yaw", AcaoEntrada.Giro, 1.2f, 0.08f, false);

            // Voz: comandos pontuais da ponte_voz.py.
            Add(perfil, "Voz", "forward", AcaoEntrada.MovimentoY, 1f, 0.10f, false);
            Add(perfil, "Voz", "backward", AcaoEntrada.MovimentoY, 1f, 0.10f, true);
            Add(perfil, "Voz", "turn", AcaoEntrada.Giro, 1f, 0.05f, false);
            Add(perfil, "Voz", "iniciar", AcaoEntrada.Iniciar, 1f, 0.50f, false);
            Add(perfil, "Voz", "parar", AcaoEntrada.Parar, 1f, 0.50f, false);

            // EMOTIV (só IMU): usa apenas a cabeça, sem imagética.
            // pitch = frente/ré; yaw = girar. Funciona com --somente-mot e
            // com a ponte completa (que envia pitch/yaw calibrados).
            Add(perfil, "IMU", "pitch", AcaoEntrada.MovimentoY, 1.3f, 0.05f, false);
            Add(perfil, "IMU", "yaw", AcaoEntrada.Giro, 1.2f, 0.08f, false);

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
