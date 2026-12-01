using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRCross
{
    /// <summary>
    /// Interacao com a cadeira: pegar, soltar e encaixar no ponto de sentar.
    /// Anexe ao prefab da cadeira (já vem com XRGrabInteractable + Rigidbody).
    /// </summary>
    public class InteracaoCadeira : XRGrabInteractable
    {
        [Header("Configuracao da Cadeira")]
        [Tooltip("Transform onde a cadeira deve ser encaixada.")]
        public Transform pontoSentar;
        public bool cadeiraPosicionada;
        [Range(0.1f, 2f)] public float distanciaSnap = 0.5f;

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            Debug.Log("[VR_Cross] Cadeira selecionada.");
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            Debug.Log("[VR_Cross] Cadeira solta.");

            if (pontoSentar == null || cadeiraPosicionada) return;
            if (Vector3.Distance(transform.position, pontoSentar.position) <= distanciaSnap)
                PosicionarCadeira();
        }

        [ContextMenu("Posicionar Cadeira no Ponto")]
        public void PosicionarCadeira()
        {
            if (pontoSentar == null) return;

            transform.SetPositionAndRotation(pontoSentar.position, pontoSentar.rotation);
            cadeiraPosicionada = true;
            SoltarSelectors();

            Debug.Log("[VR_Cross] Cadeira posicionada no ponto de sentar.");
        }

        private void SoltarSelectors()
        {
            if (interactionManager == null) return;
            var seletores = interactorsSelecting;
            for (int i = seletores.Count - 1; i >= 0; i--)
                interactionManager.SelectExit(seletores[i], this);
        }
    }
}
