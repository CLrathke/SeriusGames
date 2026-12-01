using System.Collections.Generic;

namespace SeriusGames.Entrada
{
    /// <summary>
    /// Contrato de qualquer dispositivo de entrada (IMU, voz, joystick serial,
    /// gamepad USB etc.). O dispositivo so entrega sinais; quem decide o que
    /// eles fazem no jogo e o PerfilEntrada + RoteadorEntrada.
    /// </summary>
    public interface IDispositivoEntrada
    {
        /// <summary>Identificador usado no perfil, ex.: "IMU_Braco".</summary>
        string Id { get; }
        /// <summary>Quando falso, o dispositivo e ignorado pelo roteador.</summary>
        bool Ativo { get; }
        void Iniciar();
        void Parar();
        /// <summary>Sinais disponiveis neste frame. Vazio = sem comando.</summary>
        IEnumerable<SinalEntrada> Coletar();
    }
}
