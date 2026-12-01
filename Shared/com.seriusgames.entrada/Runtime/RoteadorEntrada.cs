using System.Collections.Generic;
using UnityEngine;

namespace SeriusGames.Entrada
{
    /// <summary>
    /// Um por cena. Le todos os dispositivos ativos, aplica o PerfilEntrada e
    /// publica um EstadoControle neutro. Nao conhece DirectLocomotion, cena ou
    /// hardware: essa separacao e o que torna o sistema modular.
    /// </summary>
    public class RoteadorEntrada : MonoBehaviour
    {
        [Tooltip("Perfil com os mapeamentos origem+sinal -> acao.")]
        public PerfilEntrada perfil;
        [Tooltip("Desligado = estado sempre zerado, como se nao houvesse dispositivo.")]
        public bool ativo = true;
        [Tooltip("Componentes da cena que implementam IDispositivoEntrada.")]
        public List<MonoBehaviour> dispositivos = new List<MonoBehaviour>();

        public EstadoControle Estado { get; private set; } = new EstadoControle();

        void Update()
        {
            Estado.Limpar();
            if (!ativo || perfil == null) return;

            foreach (var componente in dispositivos)
            {
                if (componente == null || !componente.isActiveAndEnabled) continue;
                if (!(componente is IDispositivoEntrada dispositivo) || !dispositivo.Ativo) continue;
                foreach (var sinal in dispositivo.Coletar())
                    ProcessarSinal(sinal);
            }
        }

        /// <summary>
        /// Aplica um sinal ao estado atual. Publico para os testes de Editor
        /// conseguirem injetar sinais sem hardware conectado.
        /// </summary>
        public void ProcessarSinal(SinalEntrada sinal)
        {
            if (!ativo || perfil == null || !sinal.Fresco) return;

            foreach (var m in perfil.mapeamentos)
            {
                if (m == null || m.origem != sinal.Origem || m.sinal != sinal.Nome) continue;

                float valor = sinal.Valor * m.escala * (m.inverter ? -1f : 1f);
                if (Mathf.Abs(valor) < m.zonaMorta) continue;

                switch (m.acao)
                {
                    case AcaoEntrada.MovimentoY:
                        Estado.Movimento.y = Mathf.Clamp(Estado.Movimento.y + valor, -1f, 1f);
                        break;
                    case AcaoEntrada.Giro:
                        Estado.Giro = Mathf.Clamp(Estado.Giro + valor, -1f, 1f);
                        break;
                    case AcaoEntrada.Iniciar:
                        if (valor > 0.5f) Estado.Iniciar = true;
                        break;
                    case AcaoEntrada.Parar:
                        if (valor > 0.5f) Estado.Parar = true;
                        break;
                    case AcaoEntrada.Confirmar:
                        if (valor > 0.5f) Estado.Confirmar = true;
                        break;
                }
            }
        }
    }
}
