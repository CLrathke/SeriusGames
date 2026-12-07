using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace VRCross.Controle
{
    /// <summary>
    /// Envia comandos de calibracao da IMU para a ponte Python por UDP.
    ///
    /// A calibracao em si continua na ponte (fonte unica). Este componente
    /// apenas pede "calibrar" e o menu in-game mostra as fases/instrucoes que
    /// voltam nos pacotes de dados. Assim funciona no Editor, no Quest e no
    /// iOS sem depender da janela Tkinter.
    ///
    /// Quando 'host' fica vazio, o comando vai para 127.0.0.1 e para o
    /// broadcast da rede local (255.255.255.255). Isso cobre o caso de o jogo
    /// rodar em outro aparelho (iOS) e a ponte rodar no Mac/PC.
    /// </summary>
    public class CalibradorImuRemoto : MonoBehaviour
    {
        [Tooltip("IP da ponte Python. Vazio = localhost + broadcast da rede local.")]
        public string host = "";
        [Tooltip("Porta de comando da ponte (--cmd-port, padrao 5008).")]
        public int porta = 5008;

        private UdpClient udp;
        private IPEndPoint destinoLocal;
        private IPEndPoint destinoBroadcast;
        private IPEndPoint destinoFixo;

        public void EnviarCalibrar()
        {
            Enviar("{\"cmd\":\"calibrar\"}");
        }

        public void EnviarEstado()
        {
            Enviar("{\"cmd\":\"estado\"}");
        }

        public void Enviar(string json)
        {
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                Garantir();
                byte[] dados = Encoding.UTF8.GetBytes(json);

                // Loopback cobre Editor/PC. O broadcast cobre iOS/Quest na
                // mesma rede do Mac, sem precisar configurar IP no Inspector.
                udp.Send(dados, dados.Length, destinoLocal);
                if (destinoBroadcast != null)
                    udp.Send(dados, dados.Length, destinoBroadcast);
                if (destinoFixo != null)
                    udp.Send(dados, dados.Length, destinoFixo);

                Debug.Log("[IMU] comando enviado para a ponte: " + json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[IMU] falha ao enviar comando para a ponte: " + e.Message);
            }
        }

        private void Garantir()
        {
            if (udp != null) return;

            udp = new UdpClient();
            udp.EnableBroadcast = true;

            destinoLocal = new IPEndPoint(IPAddress.Loopback, porta);
            destinoBroadcast = new IPEndPoint(IPAddress.Broadcast, porta);

            if (!string.IsNullOrWhiteSpace(host) && host != "auto")
            {
                IPAddress ip;
                if (IPAddress.TryParse(host, out ip))
                {
                    destinoFixo = new IPEndPoint(ip, porta);
                }
                else
                {
                    IPAddress[] enderecos = Dns.GetHostAddresses(host);
                    foreach (IPAddress a in enderecos)
                    {
                        if (a.AddressFamily != AddressFamily.InterNetwork) continue;
                        destinoFixo = new IPEndPoint(a, porta);
                        break;
                    }
                }
            }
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
