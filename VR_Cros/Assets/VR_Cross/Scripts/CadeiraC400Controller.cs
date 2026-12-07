using UnityEngine;

namespace VRCross
{
    /// <summary>
    /// Cadeira C400 atrelada ao XR Origin do EXO_WORLD.
    ///
    /// NAO cria locomotion: a posicao vem do proprio rig (CharacterController do
    /// DirectLocomotion). A cadeira aplica a fisica de uma cadeira de rodas sobre
    /// essa translacao: inercia na partida, atrito na parada e cinematica
    /// diferencial nas 4 rodas (v_esq = v - w*L/2, v_dir = v + w*L/2).
    /// </summary>
    public class CadeiraC400Controller : MonoBehaviour
    {
        [Header("Rig EXO - nao substituir")]
        [Tooltip("XR Origin. Se vazio, usa o pai.")]
        public Transform rig;
        [Tooltip("Camera usada como direcao do olhar. Se vazio, usa Camera.main.")]
        public Transform head;
        [Tooltip("DirectLocomotion do rig (somente leitura).")]
        public DirectLocomotion locomotion;

        [Header("Rodas - visuais")]
        public Transform rodaDianteiraEsq;
        public Transform rodaDianteiraDir;
        public Transform rodaTraseiraEsq;
        public Transform rodaTraseiraDir;

        [Header("Geometria da C400 (metros)")]
        [Tooltip("Pneu dianteiro 2.50 x 8; no modelo, diametro externo de 312 mm.")]
        public float raioDianteiro = CadeiraC400Specs.RaioRodaDianteira;
        [Tooltip("Pneu traseiro 200 x 50 do manual: diametro 200 mm, raio 100 mm.")]
        public float raioTraseiro = CadeiraC400Specs.RaioRodaTraseira;
        public float tracksDianteiro = 0.63f;
        public float tracksTraseiro = 0.55f;

        [Header("Fisica da cadeira de rodas")]
        [Tooltip("Aceleracao ao empurrar as rodas (m/s^2).")]
        public float aceleracaoLinear = 2.5f;
        [Tooltip("Desaceleracao por atrito de rolamento (m/s^2).")]
        public float atritoLinear = 4.0f;
        [Tooltip("Aceleracao do giro no proprio eixo (graus/s^2).")]
        public float aceleracaoAngular = 180f;
        [Tooltip("Desaceleracao do giro (graus/s^2).")]
        public float atritoAngular = 240f;

        [Header("Giro pelo olhar")]
        [Tooltip("Gira a cadeira para apontar onde voce olha.")]
        public bool girarComOlhar = true;
        [Tooltip("Permite girar no proprio eixo mesmo sem andar (empurrando um lado só).")]
        public bool girarParado = true;
        [Range(10f, 240f)] public float velocidadeGiro = 30f;
        [Range(0f, 45f)] public float zonaMortaGiro = 8f;

        [Header("Som da cadeira (baixo volume)")]
        [Tooltip("AudioSource com o som de roda/motor. Se vazio, usa o do proprio objeto.")]
        public AudioSource somCadeira;
        [Range(0f, 1f)] [Tooltip("Volume maximo quando a cadeira esta andando.")]
        public float volumeMaximo = 0.16f;
        [Tooltip("Velocidade (m/s) que leva ao volume maximo.")]
        public float velocidadeParaVolumeMaximo = 1.2f;

        [Header("Leituras (somente leitura)")]
        public float velocidadeLinear;
        public float velocidadeAngular;
        public float empurramentoLinear;
        public float empurramentoAngular;
        public float voltaDianteiraEsq;
        public float voltaDianteiraDir;
        public float voltaTraseiraEsq;
        public float voltaTraseiraDir;

        private Vector3 ultimaPosicao;
        private float yaw;
        private bool iniciado;
        private float aFEsq, aFDir, aTEsq, aTDir;
        private float vAtual, wAtual;

        private void Start()
        {
            if (rig == null) rig = transform.parent != null ? transform.parent : transform;
            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (locomotion == null && rig != null) locomotion = rig.GetComponent<DirectLocomotion>();
            if (somCadeira == null) somCadeira = GetComponent<AudioSource>();
            if (somCadeira != null)
            {
                somCadeira.loop = true;
                somCadeira.playOnAwake = true;
                somCadeira.spatialBlend = 0f; // som da propria cadeira, sem distancia
                somCadeira.volume = 0f;       // silencioso enquanto parado
            }

            Vector3 e = transform.localEulerAngles;
            yaw = e.y > 180f ? e.y - 360f : e.y;
            ultimaPosicao = rig.position;
            iniciado = true;
        }

        private void LateUpdate()
        {
            SimularPasso(Time.deltaTime);
        }

        /// <summary>
        /// Alinha a cadeira com a frente do rig. Usado ao entrar nos modos
        /// modulares (EMOTIV/voz/IMU), em que a direcao vem do dispositivo e o
        /// DirectLocomotion move o rig para frente.
        /// </summary>
        public void AlinharComRig()
        {
            yaw = 0f;
            wAtual = 0f;
            empurramentoAngular = 0f;
            transform.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Passo unico da fisica diferencial. Publico para diagnostico em
        /// batchmode (onde Time.deltaTime e' zero); em jogo e' chamado por LateUpdate.
        /// </summary>
        public void SimularPasso(float deltaTempo)
        {
            if (!iniciado || rig == null) return;

            float dt = Mathf.Clamp(deltaTempo, 0.0001f, 0.1f);
            Vector3 delta = rig.position - ultimaPosicao;
            ultimaPosicao = rig.position;

            // O rig e o dono da posicao: a cadeira fica na origem dele, sem
            // rigidbody proprio e sem segundo CharacterController.
            if (transform.parent == rig)
                transform.localPosition = Vector3.zero;
            else
                transform.position = rig.position;

            Vector3 deltaH = new Vector3(delta.x, 0f, delta.z);
            float vBruta = Mathf.Min(deltaH.magnitude / dt, 20f);
            if (vBruta < 0.002f) vBruta = 0f;

            // Frente = +Z local da cadeira, tras = -Z.
            float sinal = 1f;
            if (vBruta > 0f)
                sinal = Vector3.Dot(deltaH.normalized, transform.forward) >= 0f ? 1f : -1f;
            empurramentoLinear = vBruta * sinal;

            // Giro pelo olhar: um lado da cadeira empurra mais que o outro.
            float omegaAlvo = 0f;
            if (girarComOlhar && head != null && (vBruta > 0.01f || girarParado))
            {
                Vector3 olhar = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (olhar.sqrMagnitude > 0.000001f)
                {
                    olhar.Normalize();

                    // 'yaw' e' local em relacao ao pai (rig). Converter o olhar
                    // para o espaco do pai evita giro duplo quando o rig ja foi
                    // rotacionado por um modo modular.
                    Vector3 olharLocal = transform.parent != null
                        ? transform.parent.InverseTransformDirection(olhar)
                        : olhar;
                    olharLocal.y = 0f;

                    if (olharLocal.sqrMagnitude > 0.000001f)
                    {
                        olharLocal.Normalize();
                        float alvo = Mathf.Atan2(olharLocal.x, olharLocal.z) * Mathf.Rad2Deg;
                        float diff = Mathf.DeltaAngle(yaw, alvo);
                        if (Mathf.Abs(diff) > zonaMortaGiro)
                            omegaAlvo = Mathf.Clamp(diff, -velocidadeGiro, velocidadeGiro);
                    }
                }
            }
            empurramentoAngular = omegaAlvo;

            // Inercia: a cadeira nao parte nem para instantaneamente.
            vAtual = Mover(vAtual, empurramentoLinear,
                empurramentoLinear != 0f ? aceleracaoLinear : atritoLinear, dt);
            wAtual = Mover(wAtual, omegaAlvo,
                omegaAlvo != 0f ? aceleracaoAngular : atritoAngular, dt);
            if (Mathf.Abs(vAtual) < 0.002f) vAtual = 0f;
            if (Mathf.Abs(wAtual) < 0.05f) wAtual = 0f;

            yaw += wAtual * dt;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Diferencial: rodas de fora e de dentro giram em sentidos opostos
            // quando a cadeira gira no proprio eixo.
            float omega = wAtual * Mathf.Deg2Rad; // rad/s
            float metadeF = tracksDianteiro * 0.5f;
            float metadeT = tracksTraseiro * 0.5f;
            float vfEsq = vAtual - omega * metadeF;
            float vfDir = vAtual + omega * metadeF;
            float vtEsq = vAtual - omega * metadeT;
            float vtDir = vAtual + omega * metadeT;

            // Integra o angulo de cada roda (topo da roda vai para frente).
            aFEsq += vfEsq / raioDianteiro * Mathf.Rad2Deg * dt;
            aFDir += vfDir / raioDianteiro * Mathf.Rad2Deg * dt;
            aTEsq += vtEsq / raioTraseiro * Mathf.Rad2Deg * dt;
            aTDir += vtDir / raioTraseiro * Mathf.Rad2Deg * dt;

            if (rodaDianteiraEsq != null) rodaDianteiraEsq.localRotation = Quaternion.Euler(aFEsq, 0f, 0f);
            if (rodaDianteiraDir != null) rodaDianteiraDir.localRotation = Quaternion.Euler(aFDir, 0f, 0f);
            if (rodaTraseiraEsq != null) rodaTraseiraEsq.localRotation = Quaternion.Euler(aTEsq, 0f, 0f);
            if (rodaTraseiraDir != null) rodaTraseiraDir.localRotation = Quaternion.Euler(aTDir, 0f, 0f);

            AtualizarSom(dt);

            velocidadeLinear = vAtual;
            velocidadeAngular = wAtual;
            voltaDianteiraEsq = vfEsq;
            voltaDianteiraDir = vfDir;
            voltaTraseiraEsq = vtEsq;
            voltaTraseiraDir = vtDir;
        }

        /// <summary>
        /// O som so emerge quando a cadeira esta se movendo: volume proporcional
        /// a velocidade, limitado a volumeMaximo (baixo), com subida/descida suave.
        /// </summary>
        private void AtualizarSom(float dt)
        {
            if (somCadeira == null) return;
            float movimento = Mathf.Clamp01(
                (Mathf.Abs(vAtual) + Mathf.Abs(wAtual) * 0.012f) /
                Mathf.Max(0.01f, velocidadeParaVolumeMaximo));
            float alvo = movimento > 0.001f ? movimento * volumeMaximo : 0f;
            somCadeira.volume = Mathf.MoveTowards(
                somCadeira.volume, alvo, Mathf.Max(0.01f, volumeMaximo) * 3f * dt);
            somCadeira.pitch = 1f + movimento * 0.04f;
        }

        private static float Mover(float atual, float alvo, float taxa, float dt)
        {
            return Mathf.MoveTowards(atual, alvo, Mathf.Max(0f, taxa) * dt);
        }
    }
}
