using SeriusGames.Entrada;
using UnityEngine;

namespace VRCross.Controle
{
    /// <summary>
    /// Traduz o comando ANALÓGICO já filtrado pela ponte para o EstadoControle.
    ///
    /// No modo "EMOTIV (só IMU)" a ponte roda, na thread do Cortex (~64 Hz), o
    /// mesmo filtro do controle_imu.py: mediana, zona neutra com histerese,
    /// dwell, eixo dominante, margem e velocidade proporcional (15°/9°/35°).
    /// Aqui não há mediana/dwell/velocity-gating duplicados: o Unity apenas
    /// publica o valor recebido e o DirectLocomotion aplica a rampa curta.
    ///
    /// O modo EMOTIV (imagética) continua com o roteador (porta 5005), como
    /// antes; este componente só assume o estado no modo Imu (3).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class CadeiraRealControl : MonoBehaviour
    {
        [Header("Referencias")]
        [Tooltip("Adaptador de fallback. Em uso normal o adaptador do modo atual e escolhido automaticamente.")]
        public AdaptadorImuUdp adaptador;
        public RoteadorEntrada roteador;
        public DirectLocomotion locomotion;
        public CadeiraC400Controller cadeira;
        public GerenciadorModoControle gerenciador;

        [Header("Fail-safe")]
        [Tooltip("Tempo sem pacote antes de parar (segundos).")]
        public float timeout = 0.6f;

        private bool ativoNoModo;

        private void OnEnable()
        {
            if (roteador == null) roteador = GetComponent<RoteadorEntrada>();
            if (gerenciador == null) gerenciador = GetComponent<GerenciadorModoControle>();
            if (gerenciador == null) gerenciador = FindAnyObjectByType<GerenciadorModoControle>();
            if (locomotion == null) locomotion = FindAnyObjectByType<DirectLocomotion>();
            if (cadeira == null) cadeira = FindAnyObjectByType<CadeiraC400Controller>();

            if (locomotion != null)
                locomotion.speed = CadeiraC400Specs.VelocidadeNivel1;
        }

        private void OnDisable()
        {
            Soltar();
        }

        private void Update()
        {
            if (roteador == null) return;

            ModoControle modo = gerenciador != null
                ? gerenciador.ModoAtual
                : ModoControle.Joystick;

            // Somente o modo "só IMU" (3) usa o comando analógico da ponte.
            // O modo EMOTIV (imagética, 2) continua com o roteador.
            if (modo != ModoControle.Imu)
            {
                if (ativoNoModo) Soltar();
                return;
            }

            if (locomotion != null)
            {
                locomotion.aceitarControlesNativos = false;
                locomotion.aceitarGiroModular = true;
                locomotion.moverNaDirecaoDoRig = true;
                // Caminho analógico direto: sem zona morta/confirmação/
                // suavização duplicadas. Rampa curta dentro do locomotion.
                locomotion.entradaModularDireta = true;
                // Rampa curta (~0,05 s): a cadeira real não tem rampa longa.
                // Reduz o atraso na partida/parada sem reintroduzir filtro.
                locomotion.rampaAceleracao = 0.05f;
                locomotion.rampaDesaceleracao = 0.05f;
            }
            if (cadeira != null) cadeira.girarComOlhar = false;

            // Assumir o estado ANTES de o DirectLocomotion ler (order -40).
            roteador.usarEstadoExterno = true;
            ativoNoModo = true;

            AdaptadorImuUdp atual = ResolverAdaptador();

            float agora = Time.realtimeSinceStartup;
            bool recebendo = atual != null
                && atual.Ativo
                && atual.Vivo
                && (agora - atual.UltimoPacote) <= timeout;

            if (!recebendo)
            {
                PublicarEstado(0f, 0f);
                return;
            }

            // A ponte entrega yaw = giro e pitch = frente/ré, ambos em -1..1,
            // já com zona neutra, histerese, dwell e eixo dominante.
            PublicarEstado(atual.Yaw, atual.Pitch);
        }

        /// <summary>Devolve o controle ao roteador ao sair do modo 3.</summary>
        private void Soltar()
        {
            if (roteador != null) roteador.usarEstadoExterno = false;
            if (locomotion != null) locomotion.entradaModularDireta = false;
            ativoNoModo = false;
        }

        private AdaptadorImuUdp ResolverAdaptador()
        {
            if (gerenciador != null)
            {
                AdaptadorImuUdp alvo = gerenciador.AdaptadorImuAtual();
                if (alvo != null && alvo.Ativo) return alvo;

                if (gerenciador.adaptadorImu != null && gerenciador.adaptadorImu.Ativo)
                    return gerenciador.adaptadorImu;
            }

            if (adaptador != null && adaptador.Ativo) return adaptador;
            return adaptador;
        }

        private void PublicarEstado(float giro, float frente)
        {
            var estado = new EstadoControle();
            estado.Movimento = new Vector2(0f, Mathf.Clamp(frente, -1f, 1f));
            estado.Giro = Mathf.Clamp(giro, -1f, 1f);
            estado.Parar = false;
            roteador.DefinirEstado(estado);
        }
    }
}
