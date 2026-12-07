using SeriusGames.Entrada;
using UnityEngine;

namespace VRCross.Controle
{
    /// <summary>
    /// Centraliza a troca de modo de controle da cadeira sem quebrar o
    /// comportamento atual do VR Cros.
    ///
    /// Regras:
    /// - PadraoVRCros / Joystick nativo: roteador modular desligado, controles
    ///   nativos ligados e giro pelo olhar ligado (igual a hoje).
    /// - Emotiv / Voz / Imu: roteador modular ligado, controles nativos
    ///   desligados e giro pelo olhar desligado; a direcao vem do dispositivo
    ///   escolhido (Estado.Giro) e o DirectLocomotion aplica no rig.
    ///
    /// Os adaptadores continuam sendo donos do hardware; este script apenas
    /// liga/desliga cada um e mantem as referencias coerentes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GerenciadorModoControle : MonoBehaviour
    {
        [Header("Referencias da cena")]
        public DirectLocomotion locomotion;
        public CadeiraC400Controller cadeira;
        public RoteadorEntrada entradaModular;

        [Header("Adaptadores de hardware")]
        public AdaptadorImuUdp adaptadorEmotiv;
        public AdaptadorVozUdp adaptadorVoz;
        public AdaptadorImuUdp adaptadorImu;
        public AdaptadorJoystick adaptadorJoystick;

        [Header("Modo")]
        [Tooltip("Modo usado quando nao existe preferencia salva.")]
        public ModoControle modoInicial = ModoControle.PadraoVRCros;
        [Tooltip("No modo Joystick, usa o joystick nativo do DirectLocomotion (comportamento atual).")]
        public bool usarJoystickNativo = true;
        [Tooltip("Guarda o ultimo modo escolhido entre sessoes.")]
        public bool salvarPreferencia = true;

        private const string ChavePref = "VRCross.ModoControle";

        public ModoControle ModoAtual { get; private set; } = ModoControle.PadraoVRCros;

        /// <summary>Disparado sempre que o modo muda (usado pelo menu/HUD).</summary>
        public event System.Action<ModoControle> AoMudarModo;

        private void Awake()
        {
            AutoLigar();
        }

        private void Start()
        {
            ModoControle inicial = modoInicial;
            if (salvarPreferencia && PlayerPrefs.HasKey(ChavePref))
                inicial = (ModoControle)PlayerPrefs.GetInt(ChavePref, (int)modoInicial);

            DefinirModo(inicial, false);
        }

        /// <summary>Preenche referencias vazias procurando na cena.</summary>
        public void AutoLigar()
        {
            if (locomotion == null) locomotion = FindAnyObjectByType<DirectLocomotion>();
            if (cadeira == null) cadeira = FindAnyObjectByType<CadeiraC400Controller>();
            if (entradaModular == null) entradaModular = GetComponent<RoteadorEntrada>();
            if (entradaModular == null) entradaModular = FindAnyObjectByType<RoteadorEntrada>();

            if (adaptadorEmotiv == null) adaptadorEmotiv = BuscarImuPorId("EMOTIV");
            if (adaptadorImu == null) adaptadorImu = BuscarImuPorId("IMU");
            if (adaptadorVoz == null) adaptadorVoz = GetComponentInChildren<AdaptadorVozUdp>(true);
            if (adaptadorJoystick == null) adaptadorJoystick = GetComponentInChildren<AdaptadorJoystick>(true);
        }

        private AdaptadorImuUdp BuscarImuPorId(string id)
        {
            foreach (var a in GetComponentsInChildren<AdaptadorImuUdp>(true))
                if (a != null && a.id == id) return a;
            return null;
        }

        /// <summary>
        /// Adaptador IMU que está recebendo dados no modo atual.
        /// Usado pelo menu para mostrar o estado da calibração in-game.
        /// </summary>
        public AdaptadorImuUdp AdaptadorImuAtual()
        {
            if (ModoAtual == ModoControle.Emotiv) return adaptadorEmotiv;
            if (ModoAtual == ModoControle.Imu) return adaptadorImu;
            return null;
        }

        /// <summary>
        /// Troca o modo de controle. Chamado pelo menu ou por atalhos.
        /// </summary>
        public void DefinirModo(ModoControle modo)
        {
            DefinirModo(modo, true);
        }

        public void DefinirModo(ModoControle modo, bool salvar)
        {
            ModoAtual = modo;

            bool joystickModular = modo == ModoControle.Joystick && !usarJoystickNativo;
            bool modular = modo == ModoControle.Emotiv
                        || modo == ModoControle.Voz
                        || modo == ModoControle.Imu
                        || joystickModular;

            if (entradaModular != null)
                entradaModular.ativo = modular;

            if (locomotion != null)
            {
                // No modo modular o teclado/stick nativos nao podem competir, e a
                // direcao passa a ser a frente do rig/cadeira (nao o olhar).
                locomotion.aceitarControlesNativos = !modular;
                locomotion.aceitarGiroModular = modular;
                locomotion.moverNaDirecaoDoRig = modular;
            }

            if (cadeira != null)
            {
                // Mantem o giro pelo olhar apenas no comportamento atual.
                cadeira.girarComOlhar = !modular;

                // Ao entrar num modo modular a cadeira precisa apontar para a
                // frente do rig, senao o visual fica desalinhado do movimento.
                if (modular) cadeira.AlinharComRig();
            }

            LigarImu(adaptadorEmotiv, modo == ModoControle.Emotiv);
            LigarVoz(adaptadorVoz, modo == ModoControle.Voz);
            LigarImu(adaptadorImu, modo == ModoControle.Imu);
            LigarJoystick(adaptadorJoystick, joystickModular);

            if (salvar && salvarPreferencia)
            {
                PlayerPrefs.SetInt(ChavePref, (int)modo);
                PlayerPrefs.Save();
            }

            Debug.Log("[CONTROLE] Modo: " + NomeModo(modo)
                    + (modular ? " (modular)" : " (padrao/nativo)"));

            if (AoMudarModo != null) AoMudarModo(modo);
        }

        public static string NomeModo(ModoControle modo)
        {
            switch (modo)
            {
                case ModoControle.PadraoVRCros: return "Padrao VR Cros (olhar)";
                case ModoControle.Joystick: return "Joystick / Controle VR";
                case ModoControle.Emotiv: return "EMOTIV IMU (WSAD)";
                case ModoControle.Voz: return "Voz (comandos)";
                case ModoControle.Imu: return "IMU da cabeca";
                default: return modo.ToString();
            }
        }

        private static void LigarImu(AdaptadorImuUdp a, bool on)
        {
            if (a != null) a.ativo = on;
        }

        private static void LigarVoz(AdaptadorVozUdp a, bool on)
        {
            if (a != null) a.ativo = on;
        }

        private static void LigarJoystick(AdaptadorJoystick a, bool on)
        {
            if (a != null) a.ativo = on;
        }
    }
}
