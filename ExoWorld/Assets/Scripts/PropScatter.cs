using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Espalha prefabs (árvores, arbustos, pedras, arquibancadas...) por um mundo infinito.
/// O mundo é dividido em células; só as células perto do jogador existem.
/// A posição de cada objeto é determinística (mesma semente = mesmo mundo ao voltar).
/// Arraste seus prefabs para a lista "Prefabs".
/// </summary>
public class PropScatter : MonoBehaviour
{
    public Transform target;
    public GameObject[] prefabs;
    public int seed = 12345;

    [Header("Células")]
    public float cellSize = 24f;
    [Tooltip("Raio em células. 24 m x 8 = ~190 m de alcance.")]
    public int cellRadius = 8;
    public int propsPerCell = 4;
    public int maxCellsPerUpdate = 2;
    public float updateInterval = 0.25f;

    [Header("Posicionamento")]
    [Tooltip("Faixa livre ao redor da pista (a pista corre ao longo do eixo X).")]
    public float corridorHalfWidth = 8f;
    public float trackZ = 0f;
    public float groundY = 0f;
    public Vector2 scaleRange = new Vector2(0.8f, 1.3f);

    [Header("Vento")]
    public bool applyWind = true;
    public float windAmplitude = 1.2f;

    private readonly Dictionary<Vector2Int, GameObject> cells = new Dictionary<Vector2Int, GameObject>();
    private readonly List<Vector2Int> toRemove = new List<Vector2Int>();
    private float nextUpdate;
    private bool warned;

    private void Start()
    {
        if (target == null && Camera.main != null)
            target = Camera.main.transform;
    }

    private void Update()
    {
        if (target == null) return;

        if (prefabs == null || prefabs.Length == 0)
        {
            if (!warned)
            {
                Debug.Log("PropScatter: nenhum prefab na lista. Importe árvores/objetos e arraste para 'Prefabs'.");
                warned = true;
            }
            return;
        }

        if (Time.time < nextUpdate) return;
        nextUpdate = Time.time + updateInterval;

        Vector2Int center = new Vector2Int(
            Mathf.FloorToInt(target.position.x / cellSize),
            Mathf.FloorToInt(target.position.z / cellSize));

        // Cria células, das mais próximas para as mais distantes
        int created = 0;
        for (int r = 0; r <= cellRadius && created < maxCellsPerUpdate; r++)
        {
            for (int dz = -r; dz <= r && created < maxCellsPerUpdate; dz++)
            {
                for (int dx = -r; dx <= r && created < maxCellsPerUpdate; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;

                    var key = new Vector2Int(center.x + dx, center.y + dz);
                    if (cells.ContainsKey(key)) continue;

                    cells[key] = SpawnCell(key);
                    created++;
                }
            }
        }

        // Remove células distantes
        toRemove.Clear();
        foreach (var kv in cells)
        {
            int dist = Mathf.Max(Mathf.Abs(kv.Key.x - center.x), Mathf.Abs(kv.Key.y - center.y));
            if (dist > cellRadius + 1) toRemove.Add(kv.Key);
        }
        foreach (var key in toRemove)
        {
            if (cells[key] != null) Destroy(cells[key]);
            cells.Remove(key);
        }
    }

    private GameObject SpawnCell(Vector2Int cell)
    {
        var parent = new GameObject($"Cell {cell.x},{cell.y}");
        parent.transform.SetParent(transform, false);

        int h;
        unchecked { h = seed * 31 + cell.x * 73856093 ^ cell.y * 83492791; }
        var rng = new System.Random(h);

        for (int i = 0; i < propsPerCell; i++)
        {
            float px = (cell.x + (float)rng.NextDouble()) * cellSize;
            float pz = (cell.y + (float)rng.NextDouble()) * cellSize;
            int prefabIndex = rng.Next(prefabs.Length);
            float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * 360f;

            if (Mathf.Abs(pz - trackZ) < corridorHalfWidth) continue; // mantém a pista livre
            if (prefabs[prefabIndex] == null) continue;

            var go = Instantiate(prefabs[prefabIndex], new Vector3(px, groundY, pz),
                                 Quaternion.Euler(0f, yaw, 0f), parent.transform);
            go.transform.localScale *= scale;

            if (applyWind)
            {
                var sway = go.AddComponent<WindSway>();
                sway.amplitude = windAmplitude;
            }
        }

        return parent;
    }
}
