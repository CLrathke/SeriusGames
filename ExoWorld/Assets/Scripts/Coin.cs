using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Moeda coletável para realidade mista.
/// Gira, flutua e é coletada quando a mão/cabeça/controle do jogador encosta no trigger.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Coin : MonoBehaviour
{
    /// <summary>Disparado sempre que qualquer moeda é coletada (útil para placar).</summary>
    public static event Action<Coin> OnAnyCoinCollected;

    [Header("Valor")]
    public int value = 1;
    [HideInInspector] public bool isBonus;

    [Header("Animação")]
    [Tooltip("Objeto visual que gira e flutua (filho da moeda).")]
    public Transform visual;
    public float rotationSpeed = 180f;   // graus por segundo
    public float bobHeight = 0.02f;      // metros
    public float bobSpeed = 2f;

    [Header("Coleta")]
    [Tooltip("Tag de quem pode coletar (ex.: Player). Vazio = qualquer objeto com Rigidbody/Collider.")]
    public string collectorTag = "";
    [Tooltip("Distância da mão/cabeça para coletar sem depender de colliders.")]
    public float collectRadius = 0.22f;
    public float collectAnimTime = 0.15f;
    public AudioClip collectSound;
    [Range(0f, 1f)] public float soundVolume = 1f;
    public GameObject collectEffectPrefab;

    [Header("Eventos")]
    public UnityEvent onCollected;

    private bool collected;
    private Vector3 visualStartLocalPos;
    private Transform[] collectors;

    private void Awake()
    {
        if (visual == null && transform.childCount > 0)
            visual = transform.GetChild(0);

        if (visual != null)
            visualStartLocalPos = visual.localPosition;

        // Garante que o collider seja trigger
        foreach (var col in GetComponents<Collider>())
            col.isTrigger = true;

        // Coleta por proximidade: funciona mesmo sem colliders nas mãos XR.
        var list = new System.Collections.Generic.List<Transform>();
        var cam = Camera.main;
        if (cam != null)
        {
            list.Add(cam.transform);
            var offset = cam.transform.parent;
            if (offset != null)
            {
                var left = offset.Find("Left Controller");
                var right = offset.Find("Right Controller");
                if (left != null) list.Add(left);
                if (right != null) list.Add(right);
            }
        }
        collectors = list.ToArray();
    }

    private void Update()
    {
        if (collected) return;

        if (collectors != null)
        {
            float radius = collectRadius * Mathf.Max(1f, transform.lossyScale.x * 0.35f);
            float sqr = radius * radius;
            foreach (var c in collectors)
            {
                if (c != null && (c.position - transform.position).sqrMagnitude <= sqr)
                {
                    Collect();
                    return;
                }
            }
        }

        if (visual == null) return;

        visual.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.Self);

        float offset = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        visual.localPosition = visualStartLocalPos + Vector3.up * offset;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        if (!IsValidCollector(other)) return;

        Collect();
    }

    private bool IsValidCollector(Collider other)
    {
        if (string.IsNullOrEmpty(collectorTag)) return true;

        if (other.CompareTag(collectorTag)) return true;
        if (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(collectorTag)) return true;
        return other.transform.root.CompareTag(collectorTag);
    }

    public void Collect()
    {
        if (collected) return;
        collected = true;

        if (collectSound != null)
            AudioSource.PlayClipAtPoint(collectSound, transform.position, soundVolume);

        if (collectEffectPrefab != null)
            Instantiate(collectEffectPrefab, transform.position, Quaternion.identity);

        onCollected?.Invoke();
        OnAnyCoinCollected?.Invoke(this);

        StartCoroutine(CollectAnimation());
    }

    private IEnumerator CollectAnimation()
    {
        Vector3 startScale = transform.localScale;
        Vector3 startPos = transform.position;
        float t = 0f;

        while (t < collectAnimTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / collectAnimTime);
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, k);
            transform.position = startPos + Vector3.up * (0.05f * k);
            if (visual != null) visual.Rotate(0f, 900f * Time.deltaTime, 0f, Space.Self);
            yield return null;
        }

        Destroy(gameObject);
    }
}
