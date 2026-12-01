using UnityEngine;

/// <summary>
/// Faz o XR Origin acompanhar a altura da rampa quando o jogador está sobre ela.
/// Fora da rampa, o rig retorna suavemente à altura original. Não altera a
/// locomoção nem o balanço: só ajusta o Y do rig.
/// </summary>
[DefaultExecutionOrder(-50)]
public class RampGroundFollow : MonoBehaviour
{
    [Tooltip("Layer onde está a rampa.")]
    public LayerMask rampLayer;
    [Tooltip("Altura do rig acima da superfície da rampa, em metros.")]
    public float rigAboveSurface = 0.2f;
    [Tooltip("Velocidade de subida/descida suave, em metros por segundo.")]
    public float followSpeed = 4f;

    private float baseY;

    private void Start()
    {
        baseY = transform.position.y;
    }

    private void LateUpdate()
    {
        if (rampLayer.value == 0) return;

        Vector3 rayOrigin = transform.position + Vector3.up * 2f;
        float targetY = baseY;

        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 6f,
                            rampLayer, QueryTriggerInteraction.Ignore))
        {
            targetY = hit.point.y + rigAboveSurface;
        }

        Vector3 p = transform.position;
        p.y = Mathf.MoveTowards(p.y, targetY, followSpeed * Time.deltaTime);
        transform.position = p;
    }
}
