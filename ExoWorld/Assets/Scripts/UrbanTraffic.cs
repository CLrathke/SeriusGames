using UnityEngine;

/// <summary>
/// Tráfego previsível da Fase 2. Cada veículo permanece na sua faixa e no
/// seu sentido (nunca inverte a direção): ao sair de um extremo ele reaparece
/// no início da MESMA faixa. Os carros reduzem a velocidade antes da linha de
/// parada quando o sinal não está verde, respeitando amarelo/vermelho.
/// Não há colisão com o jogador: o objetivo é treinar a travessia no sinal,
/// sem risco de "atropelamento" na reabilitação.
/// </summary>
public class UrbanTraffic : MonoBehaviour
{
    [System.Serializable]
    public class Carro
    {
        public string nome = "Carro";
        public Transform transform;
        [Tooltip("Sentido do trânsito: +1 vai para X positivo, -1 para X negativo.")]
        public int sentido = 1;
        [Min(0.5f)] public float velocidade = 4f;
        [Tooltip("Posição X onde o carro para quando o sinal fecha.")]
        public float linhaParadaX = -7f;
        [HideInInspector] public float x;
        [HideInInspector] public float velocidadeAtual;
        [Tooltip("Transforms das rodas. Giram em torno do eixo local X do modelo.")]
        public Transform[] rodas;
        [Tooltip("Raio da roda em metros, usado para converter velocidade em rotação.")]
        public float raioRoda = 0.34f;
        [Tooltip("Sentido do giro das rodas. -1 quando a frente do modelo está em -Z.")]
        public float sinalGiroRodas = 1f;
    }

    [Header("Referências")]
    public TrafficLight semaforo;
    public Carro[] carros;

    [Header("Comportamento")]
    [Tooltip("Extensão da rua. Ao passar deste limite o veículo volta ao início da sua faixa.")]
    public float limiteX = 85f;
    [Tooltip("Distância antes da linha em que o carro começa a frear.")]
    [Min(2f)] public float distanciaFrenagem = 14f;
    [Min(0.5f)] public float aceleracao = 3.5f;

    private void Start()
    {
        if (carros == null) return;
        foreach (var c in carros)
        {
            if (c == null || c.transform == null) continue;
            c.x = c.transform.position.x;
            c.velocidadeAtual = c.velocidade;
        }
    }

    private void Update()
    {
        if (carros == null || Time.timeScale <= 0f) return;

        foreach (var c in carros)
        {
            if (c == null || c.transform == null) continue;

            // Distância restante até a linha de parada (positiva antes dela).
            float dist = (c.linhaParadaX - c.x) * c.sentido;

            bool podePassar = PodePassar(c, dist);
            float alvo = c.velocidade;

            if (!podePassar && dist >= -1f && dist < distanciaFrenagem)
            {
                float f = Mathf.Clamp01((dist + 1f) / distanciaFrenagem);
                alvo = c.velocidade * f * f;
            }

            c.velocidadeAtual = Mathf.MoveTowards(c.velocidadeAtual, alvo, aceleracao * Time.deltaTime);
            c.x += c.sentido * c.velocidadeAtual * Time.deltaTime;

            // Retorno somente no extremo para o qual o veículo está indo.
            // Assim ele nunca "inverte" ou volta para a faixa contrária.
            if (c.sentido > 0 && c.x > limiteX)
                c.x = -limiteX;
            else if (c.sentido < 0 && c.x < -limiteX)
                c.x = limiteX;

            Vector3 p = c.transform.position;
            p.x = c.x;
            c.transform.position = p;

            // Giro das rodas: velocidade linear / raio = velocidade angular.
            // O eixo de cada roda é o X local do modelo (o modelo já vem
            // girado 90°/270° para andar no eixo X da avenida).
            if (c.rodas != null && c.rodas.Length > 0 && c.velocidadeAtual > 0f)
            {
                float graus = c.sinalGiroRodas * c.velocidadeAtual /
                              Mathf.Max(0.05f, c.raioRoda) * Mathf.Rad2Deg * Time.deltaTime;
                foreach (var roda in c.rodas)
                    if (roda != null) roda.Rotate(Vector3.right, graus, Space.Self);
            }
        }
    }

    /// <summary>
    /// Verde: passa, desde que a faixa esteja livre. Vermelho: para antes da
    /// linha, mas quem já cruzou segue. Amarelo: quem ainda tem espaço para
    /// frear para; quem está muito perto continua (evita parada brusca).
    /// Pedestre na faixa: o carro espera mesmo no verde — respeito mútuo.
    /// </summary>
    private bool PodePassar(Carro c, float dist)
    {
        if (semaforo == null) return true;

        // Quem já cruzou a linha conclui a travessia; nunca freia no cruzamento.
        if (dist < -1f) return true;

        // Pedestre ainda terminando a travessia: sinal verde não libera o carro.
        if (semaforo.FaixaOcupada) return false;

        var estado = semaforo.EstadoAtual;
        if (estado == TrafficLight.Estado.Verde) return true;

        if (estado == TrafficLight.Estado.Amarelo && dist >= 0f &&
            dist < distanciaFrenagem * 0.4f)
            return true;

        return false;
    }
}
