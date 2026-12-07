using System.Collections.Generic;
using SeriusGames.Entrada;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VRCross.Controle
{
    /// <summary>
    /// Joystick/controle VR como dispositivo modular.
    ///
    /// Normalmente o modo Joystick usa o DirectLocomotion nativo (comportamento
    /// atual do VR Cros). Este adaptador existe para quem quiser passar o
    /// joystick pelo PerfilEntrada e ajustar zona morta/inversao sem codigo.
    ///
    /// Sinais publicados: "axisY" (frente/tras), "axisX" (giro),
    /// "iniciar" (gatilho/botao A) e "parar" (grip/botao B).
    /// </summary>
    public class AdaptadorJoystick : MonoBehaviour, IDispositivoEntrada
    {
        [Header("Identidade")]
        [Tooltip("Mesmo id usado no campo origem do PerfilEntrada.")]
        public string id = "Joystick";
        [Tooltip("Ligado/desligado pelo GerenciadorModoControle.")]
        public bool ativo = false;

        [Header("Leitura")]
        [Range(0f, 0.9f)] public float zonaMorta = 0.15f;
        [Range(0f, 0.95f)] public float suavizacao = 0.35f;
        public bool inverterY = false;
        public bool inverterX = false;

        public string Id { get { return id; } }
        public bool Ativo { get { return ativo && isActiveAndEnabled; } }

        private InputAction stickAction;
        private InputAction iniciarAction;
        private InputAction pararAction;
        private Vector2 suave;

        private void OnEnable()
        {
            CriarAcoes();
        }

        private void OnDisable()
        {
            DestruirAcoes();
        }

        private void CriarAcoes()
        {
            if (stickAction != null) return;

            stickAction = new InputAction("JoystickModular", InputActionType.Value,
                expectedControlType: "Vector2");
            stickAction.AddBinding("<XRController>{LeftHand}/joystick");
            stickAction.AddBinding("<XRController>{LeftHand}/primary2DAxis");
            stickAction.AddBinding("<XRController>{RightHand}/joystick");
            stickAction.AddBinding("<XRController>{RightHand}/primary2DAxis");
            stickAction.AddBinding("<Gamepad>/leftStick");
            stickAction.Enable();

            iniciarAction = new InputAction("JoystickIniciar", InputActionType.Button);
            iniciarAction.AddBinding("<XRController>{RightHand}/triggerPressed");
            iniciarAction.AddBinding("<Gamepad>/buttonSouth");
            iniciarAction.Enable();

            pararAction = new InputAction("JoystickParar", InputActionType.Button);
            pararAction.AddBinding("<XRController>{RightHand}/gripPressed");
            pararAction.AddBinding("<Gamepad>/buttonEast");
            pararAction.Enable();

            suave = Vector2.zero;
        }

        private void DestruirAcoes()
        {
            if (stickAction != null) { stickAction.Disable(); stickAction.Dispose(); stickAction = null; }
            if (iniciarAction != null) { iniciarAction.Disable(); iniciarAction.Dispose(); iniciarAction = null; }
            if (pararAction != null) { pararAction.Disable(); pararAction.Dispose(); pararAction = null; }
            suave = Vector2.zero;
        }

        public void Iniciar() { CriarAcoes(); }
        public void Parar() { suave = Vector2.zero; }

        public IEnumerable<SinalEntrada> Coletar()
        {
            if (!Ativo) yield break;
            if (stickAction == null) yield break;

            Vector2 bruto = stickAction.ReadValue<Vector2>();
            if (inverterX) bruto.x = -bruto.x;
            if (inverterY) bruto.y = -bruto.y;

            float fator = suavizacao <= 0f ? 1f : Mathf.Clamp01(suavizacao);
            suave = Vector2.Lerp(suave, bruto, fator);

            if (Mathf.Abs(suave.y) > zonaMorta)
                yield return new SinalEntrada(id, "axisY", suave.y);
            if (Mathf.Abs(suave.x) > zonaMorta)
                yield return new SinalEntrada(id, "axisX", suave.x);

            if (iniciarAction != null && iniciarAction.IsPressed())
                yield return new SinalEntrada(id, "iniciar", 1f);
            if (pararAction != null && pararAction.IsPressed())
                yield return new SinalEntrada(id, "parar", 1f);
        }
    }
}
