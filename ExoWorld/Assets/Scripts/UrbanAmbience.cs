using UnityEngine;

/// <summary>
/// Sons da cidade gerados proceduralmente: ruído de tráfego contínuo e
/// buzinas esporádicas. Não depende de assets externos e respeita o volume
/// do menu porque usa AudioSource comum (AudioListener.volume).
/// </summary>
public class UrbanAmbience : MonoBehaviour
{
    [Header("Volume")]
    [Range(0f, 1f)] public float volumeTrafego = 0.10f;
    [Range(0f, 1f)] public float volumeBuzina = 0.13f;

    [Header("Buzinas")]
    [Min(2f)] public float intervaloMinimo = 7f;
    [Min(2f)] public float intervaloMaximo = 17f;

    private AudioSource trafego;
    private AudioSource buzina;
    private float proximaBuzina;

    private void Awake()
    {
        trafego = CriarFonte("TrafegoUrbano", CriarClipTrafego(), true, volumeTrafego);
        buzina = CriarFonte("BuzinaUrbana", CriarClipBuzina(), false, volumeBuzina);
        trafego.Play();
        proximaBuzina = Random.Range(intervaloMinimo, intervaloMaximo);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || buzina == null) return;
        proximaBuzina -= Time.deltaTime;
        if (proximaBuzina > 0f) return;
        buzina.Play();
        proximaBuzina = Random.Range(intervaloMinimo, intervaloMaximo);
    }

    private AudioSource CriarFonte(string nome, AudioClip clip, bool loop, float volume)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = loop;
        src.volume = volume;
        src.spatialBlend = 0f; // ambiente envolvente, como o vento/pássaros da Fase 1
        src.playOnAwake = false;
        return src;
    }

    private static AudioClip CriarClipTrafego()
    {
        const int taxa = 22050;
        const int segundos = 8;
        const int n = taxa * segundos;
        var dados = new float[n];
        float marrom = 0f;
        var rng = new System.Random(20261124);

        for (int i = 0; i < n; i++)
        {
            float branco = (float)(rng.NextDouble() * 2.0 - 1.0);
            marrom = (marrom + 0.022f * branco) / 1.022f;
            float t = i / (float)taxa;
            float fluxo = 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * 2f * 0.11f);
            dados[i] = Mathf.Clamp(marrom * 5.5f * fluxo, -1f, 1f);
        }

        Crossfade(dados, taxa / 4);
        var clip = AudioClip.Create("Trafego_SP_Loop", n, 1, taxa, false);
        clip.SetData(dados, 0);
        return clip;
    }

    private static AudioClip CriarClipBuzina()
    {
        const int taxa = 22050;
        const float duracao = 0.55f;
        int n = Mathf.RoundToInt(taxa * duracao);
        var dados = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)taxa;
            float envelope = Mathf.Min(1f, t / 0.025f) * Mathf.Min(1f, (duracao - t) / 0.12f);
            float som = 0.62f * Mathf.Sin(2f * Mathf.PI * 415f * t)
                      + 0.38f * Mathf.Sin(2f * Mathf.PI * 523f * t);
            dados[i] = som * envelope * 0.7f;
        }

        var clip = AudioClip.Create("Buzina_SP", n, 1, taxa, false);
        clip.SetData(dados, 0);
        return clip;
    }

    // Iguala as bordas do loop para evitar clique a cada repetição.
    private static void Crossfade(float[] dados, int n)
    {
        for (int i = 0; i < n; i++)
        {
            float w = i / (float)n;
            float inicio = dados[i];
            float fim = dados[dados.Length - n + i];
            dados[i] = Mathf.Lerp(fim, inicio, w);
        }
    }
}
