using UnityEngine;

namespace SeriusGames.Entrada
{
    /// <summary>
    /// Sinal neutro publicado por um dispositivo. Ex.: ("IMU", "forward", 1)
    /// ou ("Joystick_USB", "axisY", 0.73). O roteador converte isso em acao.
    /// </summary>
    [System.Serializable]
    public struct SinalEntrada
    {
        public string Origem;
        public string Nome;
        public float Valor;
        public Vector3 Vetor;
        public bool Fresco;

        public SinalEntrada(string origem, string nome, float valor, bool fresco = true)
        {
            Origem = origem;
            Nome = nome;
            Valor = valor;
            Vetor = Vector3.zero;
            Fresco = fresco;
        }
    }
}
