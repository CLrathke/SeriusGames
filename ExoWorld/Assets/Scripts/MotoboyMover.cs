using UnityEngine;

/// <summary>
/// Motoboy de entrega na Avenida Paulista. Movimento previsível e contínuo na
/// mesma faixa, sem colisor (o paciente treina a travessia sem risco). A frente
/// do modelo é -Z, então a rotação é 270° para +X e 90° para -X.
/// </summary>
public class MotoboyMover : MonoBehaviour
{
    [Tooltip("+1 vai para X positivo, -1 para X negativo.")]
    public int sentido = 1;
    [Min(0.5f)] public float velocidade = 6f;
    public float limiteX = 180f;
    public float zFaixa = -11.4f;
    public float faseOscilacao;

    private void Update()
    {
        var p = transform.position;
        p.x += sentido * velocidade * Time.deltaTime;
        if (sentido > 0 && p.x > limiteX) p.x = -limiteX;
        if (sentido < 0 && p.x < -limiteX) p.x = limiteX;
        p.z = zFaixa + Mathf.Sin(Time.time * 0.7f + faseOscilacao) * 0.12f;
        transform.position = p;
    }
}
