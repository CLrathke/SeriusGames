using UnityEngine;

/// <summary>
/// Especificacoes da Permobil C400 (Owner's Manual, "Technical Specifications").
/// Valores convertidos para o SI (metros, m/s, graus).
///
/// Referencias do manual:
/// - Dimensoes: 44 x 24 x 45 pol. (C400; Corpus II).
/// - Velocidade maxima: 4 mph frente e aprox. 2,5 mph re.
/// - Raio minimo de giro: 26 pol.
/// - Obstaculo maximo: 2,4 pol.
/// - Inclinacao maxima: 10 graus (subida, descida e lateral).
/// - Pneus: dianteiro 2.50 x 8; traseiro 200 x 50.
///
/// A velocidade de nivel 1 NAO e informada pelo manual. Adotamos uma escala de
/// 5 niveis, comum nos controladores VSI/Pilot+: nivel 1 = velocidade maxima/5.
/// </summary>
public static class CadeiraC400Specs
{
    public const float Comprimento = 1.1176f;      // 44 pol.
    public const float Largura = 0.6096f;          // 24 pol.
    public const float Altura = 1.1430f;           // 45 pol.
    public const float AlturaLowrider = 1.0795f;   // 42,5 pol.
    public const float MassaKg = 151.0f;           // 333 lb, aproximado

    public const float VelocidadeMaximaFrente = 1.78816f; // 4 mph
    public const float VelocidadeMaximaRe = 1.11760f;     // 2,5 mph
    public const float FatorRe = VelocidadeMaximaRe / VelocidadeMaximaFrente; // 0,625
    public const float VelocidadeNivel1 = VelocidadeMaximaFrente / 5f;        // 0,357632

    public const float RaioMinimoGiro = 0.6604f;   // 26 pol.
    public const float ObstaculoMaximo = 0.06096f; // 2,4 pol.
    public const float InclinacaoMaximaGraus = 10f;

    // O pneu 2.50 x 8 tem diametro externo aproximado de 312 mm no modelo.
    public const float RaioRodaDianteira = 0.156f;
    // Pneu traseiro 200 x 50: diametro 200 mm -> raio 100 mm.
    public const float RaioRodaTraseira = 0.100f;

    public static string Resumo()
    {
        return "C400: " + Comprimento.ToString("0.000") + " x "
             + Largura.ToString("0.000") + " x " + Altura.ToString("0.000")
             + " m | Vmax " + VelocidadeMaximaFrente.ToString("0.00")
             + " m/s | nivel 1 " + VelocidadeNivel1.ToString("0.00")
             + " m/s | degrau " + ObstaculoMaximo.ToString("0.000")
             + " m | rampa " + InclinacaoMaximaGraus + " graus";
    }
}
