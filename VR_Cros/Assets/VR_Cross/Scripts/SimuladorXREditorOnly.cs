using UnityEngine;

/// <summary>
/// Mantém o XR Device Simulator ativo apenas no Editor/PC de teste.
/// Em build (Quest/PCVR) o objeto é desativado para não criar dispositivos
/// simulados que possam competir com o headset real.
/// </summary>
[DefaultExecutionOrder(-10000)]
public class SimuladorXREditorOnly : MonoBehaviour
{
    private void Awake()
    {
#if !UNITY_EDITOR
        gameObject.SetActive(false);
#endif
    }
}
