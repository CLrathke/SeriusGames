using System;
using System.Collections.Generic;
using UnityEngine;

namespace SeriusGames.Entrada
{
    /// <summary>
    /// Asset editavel no Inspector: cada linha diz "quando chegar este sinal
    /// deste dispositivo, execute esta acao". Trocar de hardware nao exige
    /// mexer em codigo: basta trocar origem/sinal/escala/zona morta.
    /// </summary>
    [CreateAssetMenu(fileName = "PerfilEntrada", menuName = "SeriusGames/Perfil de Entrada")]
    public class PerfilEntrada : ScriptableObject
    {
        [Serializable]
        public class Mapeamento
        {
            [Tooltip("Id do dispositivo, ex.: IMU, IMU_Braco, Voz, Joystick_USB.")]
            public string origem = "IMU";
            [Tooltip("Nome do sinal, ex.: forward, turn, yaw, axisY, btn0, iniciar.")]
            public string sinal = "forward";
            [Tooltip("O que o jogo deve fazer com esse sinal.")]
            public AcaoEntrada acao = AcaoEntrada.MovimentoY;
            [Tooltip("Multiplicador aplicado ao valor recebido.")]
            public float escala = 1f;
            [Tooltip("Inverte o sinal (util para eixo de joystick invertido).")]
            public bool inverter;
            [Range(0f, 1f)]
            [Tooltip("Abaixo deste valor o sinal vira zero absoluto.")]
            public float zonaMorta = 0.15f;
        }

        public List<Mapeamento> mapeamentos = new List<Mapeamento>();
    }
}
