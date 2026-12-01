using UnityEngine;

/// <summary>
/// Faz o objeto acompanhar o alvo em "saltos" de grade.
/// Como o salto é múltiplo do tamanho do tile da textura, o piso parece infinito e a textura não "desliza".
/// </summary>
public class InfiniteFollow : MonoBehaviour
{
    public Transform target;
    [Tooltip("Tamanho da grade (X, Z) em metros. Use o tamanho do tile da textura.")]
    public Vector2 gridSize = new Vector2(8f, 8f);
    public bool followX = true;
    public bool followZ = true;

    private void Start()
    {
        if (target == null && Camera.main != null)
            target = Camera.main.transform;
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 p = transform.position;
        if (followX && gridSize.x > 0f) p.x = Mathf.Round(target.position.x / gridSize.x) * gridSize.x;
        if (followZ && gridSize.y > 0f) p.z = Mathf.Round(target.position.z / gridSize.y) * gridSize.y;
        transform.position = p;
    }
}
