using UnityEngine;

/// <summary>Balanço suave (vento) aplicado à rotação do objeto, com ruído Perlin.</summary>
public class WindSway : MonoBehaviour
{
    public float amplitude = 1.2f; // graus
    public float speed = 0.6f;

    private Quaternion baseRotation;
    private float phase;

    private void Awake()
    {
        baseRotation = transform.localRotation;
        phase = Random.value * 100f;
    }

    private void Update()
    {
        float t = Time.time * speed + phase;
        float x = (Mathf.PerlinNoise(t, 0.1f) - 0.5f) * 2f;
        float z = (Mathf.PerlinNoise(0.3f, t) - 0.5f) * 2f;
        transform.localRotation = baseRotation * Quaternion.Euler(x * amplitude, 0f, z * amplitude);
    }
}
