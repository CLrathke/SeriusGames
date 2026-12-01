using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// Recebe o JSON v4 da ponte Emotiv Insight por UDP e expõe:
/// - Forward: autorizado pela imagética (push) do classificador do Cortex.
/// - Turn: fallback v3 (-1 esquerda, +1 direita).
/// - HeadYaw/HeadPitch/HeadRoll: orientação contínua dos 3 eixos da IMU.
/// Nunca move o rig diretamente: apenas entrega estado para os controladores.
/// </summary>
public class EegUdpReceiver : MonoBehaviour
{
    [Serializable]
    public class EegPacket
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
    }

    [Header("Rede")]
    [Tooltip("Mesma porta usada pela ponte Python (--udp-port).")]
    public int port = 5005;
    [Tooltip("Tempo máximo sem pacote antes de considerar sinal perdido.")]
    public float timeout = 0.6f;

    private readonly ConcurrentQueue<string> fila = new ConcurrentQueue<string>();
    private readonly object trava = new object();
    private Thread thread;
    private volatile bool rodando;
    private int ultimoSeq;
    private float ultimoPacoteLocal;
    private bool fresco;
    private bool frente;
    private float giro;
    private float cabecaYaw;
    private float cabecaPitch;
    private float cabecaRoll;
    private bool temCabeca;
    private float forca;
    private string acao = "neutral";
    private string fonte = "imagery";

    public bool Fresh { get { lock (trava) return fresco; } }
    public bool Forward { get { lock (trava) return frente; } }
    public float Turn { get { lock (trava) return giro; } }
    public float HeadYaw { get { lock (trava) return cabecaYaw; } }
    public float HeadPitch { get { lock (trava) return cabecaPitch; } }
    public float HeadRoll { get { lock (trava) return cabecaRoll; } }
    public bool HasHeadOrientation { get { lock (trava) return temCabeca; } }
    public float Pow { get { lock (trava) return forca; } }
    public string Act { get { lock (trava) return acao; } }
    public string Source { get { lock (trava) return fonte; } }

    private void Awake()
    {
        rodando = true;
        thread = new Thread(ReceiveLoop) { IsBackground = true };
        thread.Start();
    }

    private void OnDestroy()
    {
        rodando = false;
        if (thread != null && thread.IsAlive) thread.Join(100);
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
            Debug.LogWarning($"[EEG] receptor UDP indisponível na porta {port}: {e.Message}");
        }
    }

    private void Update()
    {
        while (fila.TryDequeue(out string json))
        {
            EegPacket p;
            try { p = JsonUtility.FromJson<EegPacket>(json); }
            catch (Exception) { continue; }
            if (p == null || p.v < 3) continue;

            // Aceita sequência nova. seq baixa também é aceita quando a ponte
            // foi reiniciada (o contador dela volta a 1).
            bool reinicio = p.seq <= 1 || p.seq < ultimoSeq - 100;
            if (!reinicio && p.seq <= ultimoSeq) continue;

            ultimoSeq = p.seq;

            // O pacote v4 NÃO tem campo 'quality'. Usar p.quality aqui fazia
            // sinalOk ser sempre false e a imagética nunca chegava ao Unity.
            // 'vivo' já significa: stream com fresco e classificador ativo.
            bool sinalOk = p.v >= 4 && p.vivo;
            bool cabecaOk = p.v >= 4 && p.headVivo;

            lock (trava)
            {
                if (!string.IsNullOrEmpty(p.source)) fonte = p.source;
                // act/pow sempre são expostos (para o HUD mostrar a modulação),
                // mas o movimento só é autorizado quando o sinal está vivo.
                acao = string.IsNullOrEmpty(p.act) ? "neutral" : p.act;
                forca = Mathf.Clamp01(p.pow);
                frente = sinalOk && p.forward;
                giro = sinalOk ? Mathf.Clamp(p.turn, -1f, 1f) : 0f;

                temCabeca = cabecaOk;
                cabecaYaw = cabecaOk ? Mathf.Clamp(p.yaw, -1f, 1f) : 0f;
                cabecaPitch = cabecaOk ? Mathf.Clamp(p.pitch, -1f, 1f) : 0f;
                cabecaRoll = cabecaOk ? Mathf.Clamp(p.roll, -1f, 1f) : 0f;
                ultimoPacoteLocal = Time.realtimeSinceStartup;
            }
        }

        // Não usamos o 't' do pacote: o watchdog local abaixo já garante
        // freshness e evita problema de relógio dessincronizado (PC x Quest).
        lock (trava)
        {
            fresco = Time.realtimeSinceStartup - ultimoPacoteLocal <= timeout;
            if (!fresco)
            {
                frente = false;
                giro = 0f;
                temCabeca = false;
                cabecaYaw = cabecaPitch = cabecaRoll = 0f;
                forca = 0f;
            }
        }
    }
}
