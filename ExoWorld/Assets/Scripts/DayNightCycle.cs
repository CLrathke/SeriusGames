using UnityEngine;

/// <summary>
/// Iluminação estável do EXOWORLD XR.
/// O ciclo dia/noite vem DESLIGADO (dayDurationMinutes = 0): a luz não oscila.
/// ApplyLighting() só é chamado quando algo muda no Inspector, nunca por frame.
/// </summary>
[ExecuteAlways]
public class DayNightCycle : MonoBehaviour
{
    public Light sun;

    [Range(0f, 24f)] public float timeOfDay = 16f;
    [Tooltip("0 = tempo parado (padrão). Mantém a iluminação FIXA.")]
    public float dayDurationMinutes = 0f;
    [Range(0f, 360f)] public float sunAzimuth = 150f;

    [Header("Intensidades")]
    public float maxSunIntensity = 1.4f;
    [Range(0f, 1f)] public float minAmbient = 0.15f;
    [Range(0f, 2f)] public float maxAmbient = 1f;

    private void OnEnable() { ApplyLighting(); }
    private void OnValidate() { ApplyLighting(); }

    private void Update()
    {
        // Tempo parado = zero custo por frame. Ativa apenas se o usuário
        // deliberadamente ligar o ciclo no Inspector.
        if (!Application.isPlaying || dayDurationMinutes <= 0f) return;

        timeOfDay += 24f * Time.deltaTime / (dayDurationMinutes * 60f);
        if (timeOfDay >= 24f) timeOfDay -= 24f;
        ApplyLighting();
    }

    public void ApplyLighting()
    {
        if (sun == null) return;

        float elevation = (timeOfDay - 6f) / 12f * 180f;
        sun.transform.rotation = Quaternion.Euler(elevation, sunAzimuth, 0f);

        float h = Mathf.Sin(elevation * Mathf.Deg2Rad);
        float dayFactor = Mathf.Clamp01(h * 3f);

        sun.enabled = h > 0.01f;
        sun.intensity = maxSunIntensity * dayFactor;
        sun.color = Color.Lerp(new Color(1f, 0.50f, 0.25f), new Color(1f, 0.96f, 0.88f),
                               Mathf.Clamp01(h * 2.5f));

        RenderSettings.sun = sun;
        RenderSettings.ambientIntensity = Mathf.Lerp(minAmbient, maxAmbient, Mathf.Clamp01(h * 2f + 0.3f));

        Color night = new Color(0.02f, 0.03f, 0.06f);
        Color sunset = new Color(0.95f, 0.60f, 0.42f);
        Color day = new Color(0.70f, 0.80f, 0.92f);
        Color dayMix = Color.Lerp(sunset, day, Sstep(0f, 0.35f, h));
        RenderSettings.fogColor = Color.Lerp(night, dayMix, Sstep(-0.12f, 0.08f, h));

        Material sky = RenderSettings.skybox;
        if (sky != null && sky.HasProperty("_AtmosphereThickness"))
            sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(h * 4f)));
    }

    private static float Sstep(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f);
    }
}
