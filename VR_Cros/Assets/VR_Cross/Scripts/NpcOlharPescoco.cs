using Unity.XR.CoreUtils;
using UnityEngine;

namespace VRCross
{
    /// <summary>
    /// Faz o pescoco/cabeca do NPC sentado acompanharem a direcao do olhar
    /// (HMD/camera), sem criar controles, sem mexer na cadeira e sem escrever
    /// na rotacao da camera. A cabeça reage primeiro e o pescoco acompanha,
    /// como em um movimento humano natural.
    /// </summary>
    public class NpcOlharPescoco : MonoBehaviour
    {
        [Header("Referencias")]
        [Tooltip("Camera usada como direcao do olhar. Se vazia, usa a do XR Origin.")]
        public Camera cameraOlhar;
        [Tooltip("Osso Neck do NPC (caminho curto, sem o cabelo duplicado).")]
        public Transform pescoco;
        [Tooltip("Osso Head do NPC.")]
        public Transform cabeca;
        [Tooltip("Corpo/CadeiraC400: referencia para medir o angulo relativo.")]
        public Transform corpo;

        [Header("Limites realistas (graus)")]
        [Range(0f, 45f)] public float yawMaximo = 32f;
        [Range(0f, 30f)] public float pitchMaximo = 18f;
        [Range(0f, 8f)] public float rollMaximo = 3.5f;
        [Range(0f, 5f)] public float zonaMorta = 1.5f;

        [Header("Suavidade e distribuicao")]
        [Tooltip("Constante de tempo da cabeca (reage primeiro).")]
        [Range(0.03f, 0.5f)] public float suavizacaoCabeca = 0.10f;
        [Tooltip("Constante de tempo do pescoco (acompanha com atraso).")]
        [Range(0.03f, 0.6f)] public float suavizacaoPescoco = 0.22f;
        [Tooltip("Quanto do angulo fica no pescoco; o resto fica na cabeca.")]
        [Range(0f, 1f)] public float pesoPescoco = 0.45f;

        [HideInInspector] public bool repousoCapturado;
        [HideInInspector] public Quaternion repousoPescoco;
        [HideInInspector] public Quaternion repousoCabeca;

        private float yawCabeca, yawPescoco;
        private float pitchCabeca, pitchPescoco;
        private float rollCabeca;

        private void Start()
        {
            ResolverReferencias();
            if (!repousoCapturado) CapturarRepouso();
        }

        private void LateUpdate()
        {
            SimularPasso(Time.deltaTime);
        }

        /// <summary>
        /// Passo publico para diagnostico em batchmode (onde deltaTime e' zero).
        /// </summary>
        public void SimularPasso(float deltaTempo)
        {
            if (pescoco == null || cabeca == null || corpo == null) return;
            if (!repousoCapturado) CapturarRepouso();

            float dt = Mathf.Clamp(deltaTempo, 0f, 0.1f);
            Vector3 olhar = cameraOlhar != null ? cameraOlhar.transform.forward : corpo.forward;
            Vector3 frenteCorpo = corpo.forward;

            Vector3 olharH = Vector3.ProjectOnPlane(olhar, Vector3.up);
            Vector3 corpoH = Vector3.ProjectOnPlane(frenteCorpo, Vector3.up);
            float yaw = 0f;
            if (olharH.sqrMagnitude > 0.000001f && corpoH.sqrMagnitude > 0.000001f)
            {
                float anguloCorpo = Mathf.Atan2(corpoH.x, corpoH.z) * Mathf.Rad2Deg;
                float anguloOlhar = Mathf.Atan2(olharH.x, olharH.z) * Mathf.Rad2Deg;
                yaw = Mathf.DeltaAngle(anguloCorpo, anguloOlhar);
            }

            // Pitch positivo = olhar para baixo (convencao de Euler do Unity).
            float pitch = Mathf.Asin(Mathf.Clamp(-olhar.y, -1f, 1f)) * Mathf.Rad2Deg;
            float pitchCorpo = Mathf.Asin(Mathf.Clamp(-frenteCorpo.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitch -= pitchCorpo;

            if (Mathf.Abs(yaw) < zonaMorta) yaw = 0f;
            if (Mathf.Abs(pitch) < zonaMorta) pitch = 0f;
            yaw = Mathf.Clamp(yaw, -yawMaximo, yawMaximo);
            pitch = Mathf.Clamp(pitch, -pitchMaximo, pitchMaximo);

            // Inclinacao minima da cabeca para o lado: sinal oposto ao yaw.
            float roll = Mathf.Clamp(-yaw * 0.12f, -rollMaximo, rollMaximo);

            float pesoCabeca = 1f - Mathf.Clamp01(pesoPescoco);
            float kh = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, suavizacaoCabeca));
            float kp = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, suavizacaoPescoco));

            yawCabeca = Mathf.Lerp(yawCabeca, yaw * pesoCabeca, kh);
            pitchCabeca = Mathf.Lerp(pitchCabeca, pitch * pesoCabeca, kh);
            rollCabeca = Mathf.Lerp(rollCabeca, roll, kh);
            yawPescoco = Mathf.Lerp(yawPescoco, yaw * Mathf.Clamp01(pesoPescoco), kp);
            pitchPescoco = Mathf.Lerp(pitchPescoco, pitch * Mathf.Clamp01(pesoPescoco), kp);

            pescoco.localRotation = repousoPescoco * Quaternion.Euler(pitchPescoco, yawPescoco, 0f);
            cabeca.localRotation = repousoCabeca * Quaternion.Euler(pitchCabeca, yawCabeca, rollCabeca);
        }

        /// <summary>Registra a pose sentada atual como neutra.</summary>
        public void CapturarRepouso()
        {
            if (pescoco == null || cabeca == null) return;
            repousoPescoco = pescoco.localRotation;
            repousoCabeca = cabeca.localRotation;
            repousoCapturado = true;
            yawCabeca = yawPescoco = pitchCabeca = pitchPescoco = rollCabeca = 0f;
        }

        private void ResolverReferencias()
        {
            if (cameraOlhar == null)
            {
                var origem = FindAnyObjectByType<XROrigin>();
                cameraOlhar = origem != null ? origem.Camera : Camera.main;
            }
            if (corpo == null) corpo = transform.parent;

            if (pescoco == null || cabeca == null)
            {
                // Caminho curto: ignora o no' npc_haircut_c_02 (cabelo duplicado)
                // que fica abaixo de Head na hierarquia importada.
                var neck = transform.Find("Visual/npc_csl_00_character_01f_02/Root/Hips/Spine/Spine1/Neck");
                if (neck != null)
                {
                    pescoco = neck;
                    cabeca = neck.Find("Head");
                }
            }
        }
    }
}
