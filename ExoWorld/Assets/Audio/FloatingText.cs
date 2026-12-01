using TMPro;
using UnityEngine;

/// <summary>Texto 3D que "pula", sobe e desaparece (ex.: "+5  x3"). Criado por código via FloatingText.Spawn.</summary>
public class FloatingText : MonoBehaviour
{
    private TextMeshPro tmp;
    private Transform head;
    private Vector3 startPos;
    private Color baseColor;
    private float rise;
    private float life;
    private float t;

    public static FloatingText Spawn(Vector3 position, string text, Color color, float size,
                                     Transform head, float rise = 0.5f, float life = 1.1f)
    {
        var go = new GameObject("FloatingText");
        go.transform.position = position;

        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(4f, 1f);

        var ft = go.AddComponent<FloatingText>();
        ft.tmp = tmp;
        ft.head = head;
        ft.startPos = position;
        ft.baseColor = color;
        ft.rise = rise;
        ft.life = Mathf.Max(0.1f, life);
        return ft;
    }

    private void LateUpdate()
    {
        t += Time.deltaTime / life;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        float ease = 1f - (1f - t) * (1f - t);
        transform.position = startPos + Vector3.up * (rise * ease);

        // "Pop": cresce rápido no início e assenta
        float pop = t < 0.12f
            ? Mathf.Lerp(0.5f, 1.2f, t / 0.12f)
            : Mathf.Lerp(1.2f, 1f, Mathf.Clamp01((t - 0.12f) / 0.1f));
        transform.localScale = Vector3.one * pop;

        // Some no último trecho
        Color c = baseColor;
        c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
        tmp.color = c;

        if (head != null)
        {
            Vector3 away = transform.position - head.position;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
