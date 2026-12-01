namespace Nuggets10.PedestrianSystem
{
    using System;
    using System.Collections;
    using UnityEngine;

    /// <summary>
    /// Movimentação node-a-node do Pedestrian Navigation System.
    /// Mantida a API original do asset e acrescentados: direção determinística,
    /// rotação para onde anda, balanço leve do corpo e espera no semáforo da Fase 2.
    /// </summary>
    public class PedestrianMover : MonoBehaviour
    {
        private float speed;
        private bool hasWaitTime;
        private float minWaitTime;
        private float maxWaitTime;
        private PedestrianSystemNode currentNode;
        private System.Random rng;
        private Transform visual;
        private Vector3 visualBase;
        private float phase;
        private Animator animador;
        private bool registradoNaFaixa;

        [Tooltip("Filho com a malha do NPC. Se vazio, usa o primeiro filho chamado Visual.")]
        public Transform visualRoot;
        [Tooltip("Animator Humanoid com os clips de Idle/Walk. Se vazio, procura nos filhos.")]
        public Animator animadorNpc;
        [Tooltip("Bool do Animator que alterna Idle e Walk.")]
        public string parametroCaminhada = "Caminhando";

        public float Velocidade => speed;
        public bool AguardandoSemaforo { get; private set; }

        /// <summary>API original do pacote (mantida para compatibilidade).</summary>
        public void Initialize(PedestrianSystemNode startNode, float pedestrianSpeed,
                               bool waitTimeEnabled, float minWait, float maxWait)
        {
            Initialize(startNode, pedestrianSpeed, waitTimeEnabled, minWait, maxWait, Environment.TickCount);
        }

        /// <summary>API usada pelo gerador da Fase 2: semente fixa = travessias reproduzíveis.</summary>
        public void Initialize(PedestrianSystemNode startNode, float pedestrianSpeed,
                               bool waitTimeEnabled, float minWait, float maxWait, int seed)
        {
            currentNode = startNode;
            speed = Mathf.Max(0.05f, pedestrianSpeed);
            hasWaitTime = waitTimeEnabled;
            minWaitTime = Mathf.Min(minWait, maxWait);
            maxWaitTime = Mathf.Max(minWait, maxWait);
            rng = new System.Random(seed);
            phase = (float)(rng.NextDouble() * Math.PI * 2.0);

            visual = visualRoot;
            if (visual == null)
            {
                var found = transform.Find("Visual");
                if (found != null) visual = found;
            }
            visualBase = visual != null ? visual.localPosition : Vector3.zero;

            animador = animadorNpc;
            if (animador == null) animador = GetComponentInChildren<Animator>(true);
            if (animador != null)
            {
                animador.applyRootMotion = false;
                // Um ciclo de Walk01 cobre ~0,8 s para ~1,15 m de passada.
                animador.speed = Mathf.Clamp(speed / 1.15f, 0.6f, 1.6f);
                animador.SetBool(parametroCaminhada, false);
            }

            StartCoroutine(WalkPath());
        }

        private void AnimarCaminhada(bool andando)
        {
            if (animador == null) return;
            animador.SetBool(parametroCaminhada, andando);
        }

        // Avisa o semáforo que este pedestre está sobre a pista/refúgio. O
        // UrbanTraffic usa essa contagem para não avançar no verde com alguém
        // ainda terminando a travessia. A borda da calçada não entra na conta.
        private void RegistrarEntradaNaFaixa()
        {
            if (registradoNaFaixa || currentNode == null || currentNode.semaforo == null ||
                !currentNode.dentroDaFaixa) return;
            currentNode.semaforo.PedestreEntrou(this);
            registradoNaFaixa = true;
        }

        private void RegistrarSaidaDaFaixa()
        {
            if (!registradoNaFaixa || currentNode == null || currentNode.semaforo == null) return;
            currentNode.semaforo.PedestreSaiu(this);
            registradoNaFaixa = false;
        }

        private IEnumerator WalkPath()
        {
            if (currentNode == null) yield break;

            RegistrarEntradaNaFaixa();

            while (true)
            {
                if (currentNode.adiacentNodes == null || currentNode.adiacentNodes.Count == 0)
                {
                    AnimarCaminhada(false);
                    Debug.LogWarning(gameObject.name + " não tem nós adjacentes.");
                    RegistrarSaidaDaFaixa();
                    yield break;
                }

                // Espera o semáforo deste nó liberar a saída. O tempo mínimo evita
                // que o pedestre entre na faixa no fim do vermelho e fique no meio da pista.
                if (currentNode.semaforo != null)
                {
                    AguardandoSemaforo = true;
                    AnimarCaminhada(false);
                    while (!currentNode.semaforo.PedestrePodePassar ||
                           currentNode.semaforo.TempoRestante < currentNode.tempoMinimoParaSair)
                    {
                        yield return null;
                    }
                    AguardandoSemaforo = false;
                }

                int idx = rng != null
                    ? rng.Next(currentNode.adiacentNodes.Count)
                    : UnityEngine.Random.Range(0, currentNode.adiacentNodes.Count);

                GameObject nextNode = currentNode.adiacentNodes[idx];
                if (nextNode == null) { AnimarCaminhada(false); RegistrarSaidaDaFaixa(); yield break; }
                Vector3 targetPosition = nextNode.transform.position;
                AnimarCaminhada(true);

                while (Vector3.Distance(transform.position, targetPosition) > 0.08f)
                {
                    Vector3 before = transform.position;
                    transform.position = Vector3.MoveTowards(transform.position, targetPosition,
                                                             speed * Time.deltaTime);
                    Vector3 delta = transform.position - before;

                    // Enfrenta o sentido do movimento, mantendo os pés no chão.
                    Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                    if (flat.sqrMagnitude > 0.000001f)
                    {
                        Quaternion alvo = Quaternion.LookRotation(flat.normalized, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, alvo,
                                                              Mathf.Clamp01(Time.deltaTime * 9f));
                    }

                    // Balanço sutil apenas para NPCs sem Animator. Com animação,
                    // o próprio clip já move a pelve e evitamos somar dois balanços.
                    if (visual != null && animador == null && Time.deltaTime > 0f)
                    {
                        float movimento = Mathf.Clamp01(flat.magnitude / Mathf.Max(0.0001f, speed * Time.deltaTime));
                        phase += Time.deltaTime * speed * 7.5f;
                        float y = visualBase.y + Mathf.Abs(Mathf.Sin(phase)) * 0.022f * movimento;
                        float z = visualBase.z + Mathf.Sin(phase * 0.5f) * 0.008f * movimento;
                        visual.localPosition = new Vector3(visualBase.x, y, z);
                    }

                    yield return null;
                }

                AnimarCaminhada(false);
                if (visual != null) visual.localPosition = visualBase;
                RegistrarSaidaDaFaixa();
                currentNode = nextNode.GetComponent<PedestrianSystemNode>();
                if (currentNode == null) yield break;
                RegistrarEntradaNaFaixa();

                if (hasWaitTime)
                {
                    float waitTime = rng != null
                        ? (float)(minWaitTime + rng.NextDouble() * Mathf.Max(0f, maxWaitTime - minWaitTime))
                        : UnityEngine.Random.Range(minWaitTime, maxWaitTime);
                    yield return new WaitForSeconds(waitTime);
                }
            }
        }
    }
}
