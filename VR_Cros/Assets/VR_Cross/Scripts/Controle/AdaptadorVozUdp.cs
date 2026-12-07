using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using SeriusGames.Entrada;
using UnityEngine;

namespace VRCross.Controle
{
    /// <summary>
    /// Ponte de voz por UDP/JSON. Segue o mesmo contrato do AdaptadorImuUdp:
    /// o componente nao move nada, apenas publica sinais para o RoteadorEntrada.
    ///
    /// Pacote esperado (ponte_voz.py):
    /// {"v":4,"seq":n,"forward":true,"turn":0.0,"iniciar":false,"parar":false,"vivo":true}
    ///
    /// Sinais publicados: "forward", "turn", "iniciar", "parar".
    /// Por padrao vem desligado (ativo = false).
    /// </summary>
    public class AdaptadorVozUdp : MonoBehaviour, IDispositivoEntrada
    {
        [Serializable]
        public class Pacote
        {
            public int v;
            public int seq;
            public double t;
            public string device;
            public string source;
            public string cmd;
            public bool forward;
            public bool backward;
            public float turn;
            public bool iniciar;
            public bool parar;
            public bool vivo;
            public float quality;
        }

        [Header("Identidade")]
        [Tooltip("Mesmo id usado no campo origem do PerfilEntrada.")]
        public string id = "Voz";
        [Tooltip("Ligado/desligado pelo GerenciadorModoControle.")]
        public bool ativo = false;

        [Header("Rede")]
        [Tooltip("Porta UDP usada pela ponte de voz (ponte_voz.py --udp-port).")]
        public int port = 5006;
        [Tooltip("Tempo maximo sem pacote antes de considerar sinal perdido.")]
        public float timeout = 0.6f;

        public string Id { get { return id; } }
        public bool Ativo { get { return ativo && isActiveAndEnabled; } }

        /// <summary>True enquanto a ponte de voz está enviando pacotes frescos.</summary>
        public bool Recebendo
        {
            get
            {
                lock (trava)
                    return Time.realtimeSinceStartup - ultimoPacoteLocal <= timeout;
            }
        }

        private readonly ConcurrentQueue<string> fila = new ConcurrentQueue<string>();
        private readonly object trava = new object();
        private Thread thread;
        private volatile bool rodando;

        private int ultimoSeq;
        private float ultimoPacoteLocal;
        private bool frente;
        private bool tras;
        private float giro;
        private bool iniciarFlag;
        private bool pararFlag;

        private void OnEnable()
        {
            if (ativo) Iniciar();
        }

        private void OnDisable()
        {
            Parar();
        }

        private void Update()
        {
            // Permite ligar/desligar pelo GerenciadorModoControle em tempo real.
            if (ativo && thread == null) Iniciar();
            if (!ativo && thread != null) Parar();

            while (fila.TryDequeue(out string json))
            {
                Pacote p;
                try { p = JsonUtility.FromJson<Pacote>(json); }
                catch (Exception) { continue; }
                if (p == null || p.v < 1) continue;

                bool reinicio = p.seq <= 1 || p.seq < ultimoSeq - 100;
                if (!reinicio && p.seq <= ultimoSeq) continue;
                ultimoSeq = p.seq;

                bool sinalOk = p.vivo;
                lock (trava)
                {
                    frente = sinalOk && p.forward;
                    tras = sinalOk && p.backward;
                    giro = sinalOk ? Mathf.Clamp(p.turn, -1f, 1f) : 0f;
                    iniciarFlag = sinalOk && p.iniciar;
                    pararFlag = sinalOk && p.parar;
                    ultimoPacoteLocal = Time.realtimeSinceStartup;
                }
            }

            // Watchdog: sem pacote recente, zera tudo.
            lock (trava)
            {
                if (Time.realtimeSinceStartup - ultimoPacoteLocal > timeout)
                {
                    frente = false;
                    tras = false;
                    giro = 0f;
                    iniciarFlag = false;
                    pararFlag = false;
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
                tras = false;
                giro = 0f;
                iniciarFlag = false;
                pararFlag = false;
            }
        }

        private void ReceiveLoop()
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
                Debug.LogWarning("[VOZ] receptor UDP indisponivel na porta " + port + ": " + e.Message);
            }
        }

        public IEnumerable<SinalEntrada> Coletar()
        {
            if (!Ativo) yield break;

            bool fresco, f, b, ini, par;
            float g;
            lock (trava)
            {
                fresco = Time.realtimeSinceStartup - ultimoPacoteLocal <= timeout;
                f = frente;
                b = tras;
                g = giro;
                ini = iniciarFlag;
                par = pararFlag;
            }

            if (!fresco) yield break;
            if (f && !b) yield return new SinalEntrada(id, "forward", 1f);
            if (b && !f) yield return new SinalEntrada(id, "backward", 1f);
            if (Mathf.Abs(g) > 0.0001f) yield return new SinalEntrada(id, "turn", g);
            if (ini) yield return new SinalEntrada(id, "iniciar", 1f);
            if (par) yield return new SinalEntrada(id, "parar", 1f);
        }
    }
}
