using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace VRCross.Controle
{
    /// <summary>
    /// Conversa com a ponte Python (calibracao + diagnostico) por UDP.
    ///
    /// A calibracao em si continua na ponte (fonte unica). Este componente:
    /// - envia "calibrar" quando o menu pede;
    /// - envia "estado" periodicamente (heartbeat);
    /// - recebe a resposta de status na MESMA porta efemera de onde enviou.
    ///
    /// Assim o menu in-game sabe se a ponte esta viva e mostra as fases da
    /// calibracao em QUALQUER modo, mesmo quando o adaptador IMU do modo
    /// escolhido esta desligado.
    ///
    /// Quando 'host' fica vazio, o comando vai para 127.0.0.1, para o
    /// broadcast dirigido de cada interface de rede e para 255.255.255.255.
    /// Cada destino e tentado separadamente: uma falha de broadcast (comum em
    /// macOS/iOS) nao impede o envio para o host fixo nem para o loopback.
    /// </summary>
    public class CalibradorImuRemoto : MonoBehaviour
    {
        [Header("Ponte Python")]
        [Tooltip("IP da ponte Python. Vazio = localhost + broadcast de cada interface de rede.")]
        public string host = "";
        [Tooltip("Porta de comando da ponte (--cmd-port, padrao 5008).")]
        public int porta = 5008;

        [Header("Heartbeat / diagnostico")]
        [Tooltip("Envia 'estado' periodicamente. E o que mantem o status da ponte e da calibracao visivel em qualquer modo.")]
        public bool enviarHeartbeat = true;
        [Tooltip("Intervalo normal do heartbeat (segundos).")]
        public float intervaloHeartbeat = 1f;
        [Tooltip("Intervalo do heartbeat enquanto a calibracao esta ativa (segundos).")]
        public float intervaloCalibrando = 0.25f;
        [Tooltip("Tempo sem resposta para considerar a ponte offline (segundos).")]
        public float timeoutResposta = 3f;

        /// <summary>Espelho do pacote de status devolvido pela ponte.</summary>
        [Serializable]
        public class RespostaPonte
        {
            public string tipo;
            public bool ponte;
            public bool calibAtiva;
            public bool calibOk;
            public string calibFase;
            public string calibInstrucao;
            public string calibTempo;
            public string calibMensagem;
            public bool cabecaConectada;
            public bool somenteMot;
            public int udpPort;
            public int cmdPort;
            public string mensagemPonte;
        }

        private UdpClient udp;
        private readonly List<IPEndPoint> destinos = new List<IPEndPoint>();
        private readonly List<string> errosEnvio = new List<string>();
        private bool garantido;
        private float ultimoEnvioEstado = -999f;
        private float ultimaResposta = -999f;
        private bool estavaOnline;
        private RespostaPonte status = new RespostaPonte();

        /// <summary>True enquanto a ponte respondeu dentro de 'timeoutResposta'.</summary>
        public bool PonteOnline
        {
            get
            {
                return ultimaResposta > 0f
                    && Time.realtimeSinceStartup - ultimaResposta <= timeoutResposta;
            }
        }

        /// <summary>Ja recebeu pelo menos uma resposta da ponte nesta sessao.</summary>
        public bool RecebeuResposta { get { return ultimaResposta > 0f; } }

        public bool CalibracaoAtiva { get { return status != null && status.calibAtiva; } }
        public bool CalibracaoOk { get { return status != null && status.calibOk; } }

        public string CalibracaoFase
        {
            get { return status != null ? (status.calibFase ?? "") : ""; }
        }

        public string CalibracaoInstrucao
        {
            get { return status != null ? (status.calibInstrucao ?? "") : ""; }
        }

        public string CalibracaoTempo
        {
            get { return status != null ? (status.calibTempo ?? "") : ""; }
        }

        public string CalibracaoMensagem
        {
            get { return status != null ? (status.calibMensagem ?? "") : ""; }
        }

        public bool CabecaConectada { get { return status != null && status.cabecaConectada; } }
        public bool PonteSomenteMot { get { return status != null && status.somenteMot; } }
        public int PonteUdpPort { get { return status != null ? status.udpPort : 0; } }

        public string MensagemPonte
        {
            get { return status != null ? (status.mensagemPonte ?? "") : ""; }
        }

        /// <summary>Ultimo erro de rede, para diagnostico no menu.</summary>
        public string UltimoErroEnvio { get; private set; }

        public void EnviarCalibrar()
        {
            Enviar("{\"cmd\":\"calibrar\"}", true);
        }

        public void EnviarEstado()
        {
            Enviar("{\"cmd\":\"estado\"}", false);
        }

        private void Update()
        {
            if (!garantido)
            {
                try { Garantir(); }
                catch (Exception e) { UltimoErroEnvio = e.Message; return; }
            }

            LerRespostas();

            bool online = PonteOnline;
            if (online != estavaOnline)
            {
                estavaOnline = online;
                if (online)
                    Debug.Log("[IMU] ponte Python ONLINE (calibracao visivel no menu).");
                else
                    Debug.LogWarning("[IMU] ponte Python OFFLINE: sem resposta em "
                        + timeoutResposta.ToString("0.0") + " s. "
                        + "Inicie a ponte no Mac/PC e confira a rede/firewall.");
            }

            if (!enviarHeartbeat) return;

            float intervalo = CalibracaoAtiva ? intervaloCalibrando : intervaloHeartbeat;
            if (Time.realtimeSinceStartup - ultimoEnvioEstado < intervalo) return;

            ultimoEnvioEstado = Time.realtimeSinceStartup;
            EnviarEstado();
        }

        public void Enviar(string json, bool logar)
        {
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                Garantir();
            }
            catch (Exception e)
            {
                UltimoErroEnvio = e.Message;
                if (logar) Debug.LogWarning("[IMU] nao consegui abrir o socket: " + e.Message);
                return;
            }

            byte[] dados = Encoding.UTF8.GetBytes(json);
            errosEnvio.Clear();
            int enviados = 0;

            // Uma falha em um destino (ex.: broadcast sem rota) NAO pode
            // cancelar os outros. Antes, o broadcast abortava o envio para o
            // host fixo e o comando nunca chegava no iOS.
            for (int i = 0; i < destinos.Count; i++)
            {
                IPEndPoint destino = destinos[i];
                try
                {
                    udp.Send(dados, dados.Length, destino);
                    enviados++;
                }
                catch (Exception e)
                {
                    errosEnvio.Add(destino.Address + ": " + e.Message);
                }
            }

            if (errosEnvio.Count > 0)
                UltimoErroEnvio = string.Join(" | ", errosEnvio.ToArray());

            if (enviados > 0)
            {
                if (logar)
                    Debug.Log("[IMU] comando enviado para a ponte ("
                        + enviados + "/" + destinos.Count + " destinos): " + json);
            }
            else if (logar)
            {
                Debug.LogWarning("[IMU] falha ao enviar comando: " + UltimoErroEnvio);
            }
        }

        private void Garantir()
        {
            if (garantido) return;

            // Monta os destinos antes de abrir o socket: se algo falhar aqui,
            // nenhum socket fica pendurado.
            destinos.Clear();

            // 1) Editor/PC: a ponte costuma estar no mesmo aparelho.
            AdicionarDestino(IPAddress.Loopback);

            // 2) iOS/Quest: broadcast dirigido de cada interface. Mais
            //    confiavel que 255.255.255.255, que falha em alguns sistemas.
            AdicionarBroadcastsLocais();

            // 3) Host fixo opcional, resolvido por IP ou DNS.
            if (!string.IsNullOrWhiteSpace(host) && host != "auto")
            {
                IPAddress ip = Resolver(host);
                if (ip != null) AdicionarDestino(ip);
            }

            // 4) Ultimo recurso.
            AdicionarDestino(IPAddress.Broadcast);

            UdpClient novo = null;
            try
            {
                novo = new UdpClient(AddressFamily.InterNetwork);
                novo.Client.SetSocketOption(
                    SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                // Bind explicito: garante que a resposta da ponte volte para
                // esta porta efemera e que udp.Available funcione.
                novo.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                novo.EnableBroadcast = true;
            }
            catch (Exception)
            {
                if (novo != null)
                {
                    try { novo.Close(); }
                    catch (Exception) { }
                }
                throw;
            }

            udp = novo;
            garantido = true;

            Debug.Log("[IMU] destinos da ponte: " + string.Join(", ",
                destinos.ConvertAll(d => d.ToString()).ToArray()));
        }

        private static IPAddress Resolver(string nome)
        {
            IPAddress ip;
            if (IPAddress.TryParse(nome, out ip)) return ip;

            try
            {
                IPAddress[] enderecos = Dns.GetHostAddresses(nome);
                foreach (IPAddress a in enderecos)
                    if (a.AddressFamily == AddressFamily.InterNetwork) return a;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IMU] nao resolvi '" + nome + "': " + e.Message);
            }
            return null;
        }

        private void AdicionarBroadcastsLocais()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni == null) continue;
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    IPInterfaceProperties props;
                    try { props = ni.GetIPProperties(); }
                    catch (Exception) { continue; }
                    if (props == null) continue;

                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua == null || ua.Address == null) continue;
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;

                        IPAddress mascara;
                        try { mascara = ua.IPv4Mask; }
                        catch (Exception) { continue; }
                        if (mascara == null) continue;

                        byte[] ip = ua.Address.GetAddressBytes();
                        byte[] m = mascara.GetAddressBytes();
                        if (ip.Length != 4 || m.Length != 4) continue;

                        byte[] bruto = new byte[4];
                        bool temHost = false;
                        for (int i = 0; i < 4; i++)
                        {
                            bruto[i] = (byte)(ip[i] | (byte)~m[i]);
                            if ((byte)~m[i] != 0) temHost = true;
                        }
                        if (!temHost) continue;

                        AdicionarDestino(new IPAddress(bruto));
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IMU] nao listei as interfaces de rede: " + e.Message);
            }
        }

        private void AdicionarDestino(IPAddress ip)
        {
            if (ip == null) return;

            IPEndPoint ep = new IPEndPoint(ip, porta);
            for (int i = 0; i < destinos.Count; i++)
            {
                IPEndPoint d = destinos[i];
                if (d.Port == ep.Port && d.Address.Equals(ep.Address)) return;
            }
            destinos.Add(ep);
        }

        private void LerRespostas()
        {
            if (udp == null) return;

            try
            {
                int limite = 0;
                while (udp.Available > 0 && limite++ < 16)
                {
                    IPEndPoint remoto = new IPEndPoint(IPAddress.Any, 0);
                    byte[] dados = udp.Receive(ref remoto);
                    if (dados == null || dados.Length == 0) continue;

                    RespostaPonte resposta = null;
                    try
                    {
                        resposta = JsonUtility.FromJson<RespostaPonte>(
                            Encoding.UTF8.GetString(dados));
                    }
                    catch (Exception) { continue; }

                    if (resposta == null) continue;
                    if (!string.IsNullOrEmpty(resposta.tipo) && resposta.tipo != "status")
                        continue;

                    status = resposta;
                    ultimaResposta = Time.realtimeSinceStartup;
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { UltimoErroEnvio = e.Message; }
        }

        private void OnDestroy()
        {
            if (udp != null)
            {
                try { udp.Close(); }
                catch (Exception) { }
                udp = null;
            }
        }
    }
}
