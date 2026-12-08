using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace SeriusGames.Entrada
{
    /// <summary>
    /// Adaptador de IMU por UDP/JSON. Generaliza o antigo EegUdpReceiver:
    /// qualquer ponte que envie o mesmo pacote vira um IDispositivoEntrada.
    ///
    /// O componente NAO move o jogador. Ele apenas publica sinais:
    ///   "forward" (0/1), "turn" (-1..1), "yaw", "pitch" e "roll".
    /// O watchdog de freshness zera tudo quando a ponte para de enviar.
    ///
    /// Por padrao vem desligado (ativo = false): o comportamento atual dos
    /// jogos so muda quando voce ligar este componente e configurar o perfil.
    /// </summary>
    public class AdaptadorImuUdp : MonoBehaviour, IDispositivoEntrada
    {
        [Serializable]
        public class Pacote
        {
            public int v;
            public int seq;
            public double t;
            public string device;
            public string source;
            public string act;
            public float pow;
            public bool forward;
            public float turn;
            public float yaw;
            public float pitch;
            public float roll;
            public bool headVivo;
            public bool vivo;
            public float quality;
            // Trava de segurança por foco (replicado da cadeira real).
            public float focus;
            public bool gateOpen;
            // Estado da calibração espelhado pela ponte Python.
            public bool calibAtiva;
            public bool calibOk;
            public string calibFase;
            public string calibInstrucao;
            public string calibTempo;
            public string calibMensagem;
        }

        [Header("Identidade")]
        [Tooltip("Mesmo id usado no campo origem do PerfilEntrada.")]
        public string id = "IMU";
        [Tooltip("Desligado por padrao: nao abre porta nem produz comandos.")]
        public bool ativo = false;

        [Header("Rede")]
        [Tooltip("Mesma porta usada pela ponte Python (--udp-port).")]
        public int port = 5005;
        [Tooltip("Tempo maximo sem pacote antes de considerar sinal perdido.")]
        public float timeout = 0.6f;

        public string Id { get { return id; } }
        public bool Ativo { get { return ativo && isActiveAndEnabled; } }

        // Acesso somente leitura para componentes de controle (ex.: CadeiraRealControl).
        public float Yaw { get { lock (trava) { return cabecaYaw; } } }
        public float Pitch { get { lock (trava) { return cabecaPitch; } } }
        public float Roll { get { lock (trava) { return cabecaRoll; } } }
        public bool TemCabeca { get { lock (trava) { return temCabeca; } } }
        public bool Vivo { get { lock (trava) { return Time.realtimeSinceStartup - ultimoPacoteLocal <= timeout; } } }
        public float UltimoPacote { get { lock (trava) { return ultimoPacoteLocal; } } }

        private readonly ConcurrentQueue<string> fila = new ConcurrentQueue<string>();
        private readonly object trava = new object();
        private Thread thread;
        private volatile bool rodando;
        private int ultimoSeq;
        private float ultimoPacoteLocal;
        private bool frente;
        private float giro;
        private float cabecaYaw;
        private float cabecaPitch;
        private float cabecaRoll;
        private bool temCabeca;
        private float focusRx;
        private bool gateOpenRx;
        private bool calibAtivaRx;
        private bool calibOkRx;
        private string calibFaseRx = "";
        private string calibInstrucaoRx = "";
        private string calibTempoRx = "";
        private string calibMensagemRx = "";

        /// <summary>True enquanto a ponte está enviando pacotes frescos.</summary>
        public bool Recebendo
        {
            get
            {
                lock (trava)
                    return Time.realtimeSinceStartup - ultimoPacoteLocal <= timeout;
            }
        }

        public bool CalibracaoAtiva
        {
            get { lock (trava) return calibAtivaRx; }
        }

        public bool CalibracaoOk
        {
            get { lock (trava) return calibOkRx; }
        }

        /// <summary>Valor do foco (attention) da ponte Python (0..1).</summary>
        public float Focus
        {
            get { lock (trava) return focusRx; }
        }

        /// <summary>Trava de segurança por foco (replicado da cadeira real).</summary>
        public bool GateOpen
        {
            get { lock (trava) return gateOpenRx; }
        }

        public string CalibracaoFase
        {
            get { lock (trava) return calibFaseRx ?? ""; }
        }

        public string CalibracaoInstrucao
        {
            get { lock (trava) return calibInstrucaoRx ?? ""; }
        }

        public string CalibracaoTempo
        {
            get { lock (trava) return calibTempoRx ?? ""; }
        }

        public string CalibracaoMensagem
        {
            get { lock (trava) return calibMensagemRx ?? ""; }
        }

        void OnEnable()
        {
            if (ativo) Iniciar();
        }

        void OnDisable()
        {
            Parar();
        }

        void Update()
        {
            // Permite ligar/desligar pelo Inspector durante o Play.
            if (ativo && thread == null) Iniciar();
            if (!ativo && thread != null) Parar();

            while (fila.TryDequeue(out string json))
            {
                Pacote p;
                try { p = JsonUtility.FromJson<Pacote>(json); }
                catch (Exception) { continue; }
                if (p == null || p.v < 3) continue;

                bool reinicio = p.seq <= 1 || p.seq < ultimoSeq - 100;
                if (!reinicio && p.seq <= ultimoSeq) continue;
                ultimoSeq = p.seq;

                bool sinalOk = p.v >= 4 && p.vivo;
                bool cabecaOk = p.v >= 4 && p.headVivo;

                lock (trava)
                {
                    frente = sinalOk && p.forward;
                    giro = sinalOk ? Mathf.Clamp(p.turn, -1f, 1f) : 0f;
                    temCabeca = cabecaOk;
                    cabecaYaw = cabecaOk ? Mathf.Clamp(p.yaw, -1f, 1f) : 0f;
                    cabecaPitch = cabecaOk ? Mathf.Clamp(p.pitch, -1f, 1f) : 0f;
                    cabecaRoll = cabecaOk ? Mathf.Clamp(p.roll, -1f, 1f) : 0f;
                    ultimoPacoteLocal = Time.realtimeSinceStartup;

                    calibAtivaRx = p.calibAtiva;
                    calibOkRx = p.calibOk;
                    focusRx = p.focus;
                    gateOpenRx = p.gateOpen;
                    calibFaseRx = p.calibFase ?? "";
                    calibInstrucaoRx = p.calibInstrucao ?? "";
                    calibTempoRx = p.calibTempo ?? "";
                    calibMensagemRx = p.calibMensagem ?? "";
                }
            }

            lock (trava)
            {
                if (Time.realtimeSinceStartup - ultimoPacoteLocal > timeout)
                {
                    frente = false;
                    giro = 0f;
                    temCabeca = false;
                    cabecaYaw = cabecaPitch = cabecaRoll = 0f;
                    calibAtivaRx = false;
                    focusRx = 0f;
                    gateOpenRx = false;
                }
            }
        }

        public void Iniciar()
        {
            if (thread != null) return;
            rodando = true;
            thread = new Thread(ReceiveLoop) { IsBackground = true };
            thread.Start();
        }

        public void Parar()
        {
            rodando = false;
            if (thread != null && thread.IsAlive) thread.Join(100);
            thread = null;
            lock (trava)
            {
                frente = false;
                giro = 0f;
                temCabeca = false;
                cabecaYaw = cabecaPitch = cabecaRoll = 0f;
            }
        }

        void ReceiveLoop()
        {
            try
            {
                using (var cliente = new UdpClient(port))
                {
                    cliente.Client.ReceiveTimeout = 200;
                    while (rodando)
                    {
                        try
                        {
                            var remoto = new IPEndPoint(IPAddress.Any, 0);
                            byte[] dados = cliente.Receive(ref remoto);
                            fila.Enqueue(Encoding.UTF8.GetString(dados));
                        }
                        catch (SocketException) { }
                        catch (ObjectDisposedException) { break; }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ENTRADA] receptor UDP indisponivel na porta " + port + ": " + e.Message);
            }
        }

        public IEnumerable<SinalEntrada> Coletar()
        {
            if (!Ativo) yield break;

            bool fresco;
            bool f;
            float g, y, p, r;
            bool cabeca;
            lock (trava)
            {
                fresco = Time.realtimeSinceStartup - ultimoPacoteLocal <= timeout;
                f = frente;
                g = giro;
                y = cabecaYaw;
                p = cabecaPitch;
                r = cabecaRoll;
                cabeca = temCabeca;
            }

            if (!fresco) yield break;
            // Trava de segurança por foco: sem foco, nenhum sinal é publicado
            // (replicado da cadeira real).
            if (!gateOpenRx) yield break;
            if (f) yield return new SinalEntrada(id, "forward", 1f);
            if (Mathf.Abs(g) > 0.0001f) yield return new SinalEntrada(id, "turn", g);
            if (cabeca)
            {
                yield return new SinalEntrada(id, "yaw", y);
                yield return new SinalEntrada(id, "pitch", p);
                yield return new SinalEntrada(id, "roll", r);
            }
        }
    }
}
