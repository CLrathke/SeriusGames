using UnityEngine;

namespace SeriusGames.Entrada
{
    /// <summary>Estado consolidado produzido pelo roteador a cada frame.</summary>
    [System.Serializable]
    public class EstadoControle
    {
        public Vector2 Movimento;
        public float Giro;
        public bool Iniciar;
        public bool Parar;
        public bool Confirmar;

        public void Limpar()
        {
            Movimento = Vector2.zero;
            Giro = 0f;
            Iniciar = false;
            Parar = false;
            Confirmar = false;
        }
    }
}
