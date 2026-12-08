"""Geometria de inclinação da cabeça para o Emotiv Insight (stream 'mot').

Portada de EMOTIV_EVENTO/insight_tilt.py — a mesma geometria que o
controle_imu.py da cadeira real usa. Projeta o vetor GRAVIDADE nos eixos
calibrados (neutro/frente/direita):

    calib, info = calibrar_robusto({'neutro': [...], 'frente': [...],
                                    'direita': [...]}, cols)
    g = amostra_unitaria(mot, cols)
    pitch, roll = angulos_por_calib(g, calib)

Vantagens sobre o quaternion: imune a yaw e SEM cross-coupling (uma
inclinação pura fica num eixo só) e sem deriva (o ACC é absoluto).
Convenção: pitch > 0 = frente, roll > 0 = direita.

Só usa acelerômetro (ACCX/ACCY/ACCZ) e matemática pura, sem dependências.
"""

import math
import statistics

RAW_OFFSET = 8192


def _dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _scale(a, k):
    return (a[0] * k, a[1] * k, a[2] * k)


def _unit(a):
    n = math.sqrt(_dot(a, a))
    if n == 0:
        raise ValueError("Vetor acelerômetro de comprimento zero")
    return _scale(a, 1.0 / n)


def _accel(mot, cols):
    """Extrai (ACCX, ACCY, ACCZ) de uma amostra 'mot' usando as cols do subscribe."""
    i = cols.index("ACCX")
    ax, ay, az = float(mot[i]), float(mot[i + 1]), float(mot[i + 2])
    if "GYROX" in cols:
        ax, ay, az = ax - RAW_OFFSET, ay - RAW_OFFSET, az - RAW_OFFSET
    return (ax, ay, az)


def amostra_unitaria(s, cols):
    """Vetor de gravidade unitário de uma amostra 'mot', ou None se inválida."""
    try:
        return _unit(_accel(s, cols))
    except (ValueError, TypeError, IndexError, ZeroDivisionError):
        return None


def mediana_vetores(vetores):
    """Mediana componente a componente — ignora picos isolados de ruído."""
    if not vetores:
        raise ValueError("Sem vetores para calcular a mediana")
    return tuple(statistics.median(v[i] for v in vetores) for i in range(3))


def angulo_entre(a, b):
    """Ângulo em graus entre dois vetores."""
    c = _dot(_unit(a), _unit(b))
    return math.degrees(math.acos(max(-1.0, min(1.0, c))))


def desvio_maximo(vetores, centro):
    """Maior desvio angular em relação ao centro (medida de ruído/movimento)."""
    return max((angulo_entre(v, centro) for v in vetores), default=0.0)


def calibrar_robusto(por_fase, cols, min_amostras=15, min_angulo=8.0,
                     max_desvio=20.0):
    """Calibra pela mediana dos vetores normalizados e valida a geometria.

    por_fase: {'neutro': [...], 'frente': [...], 'direita': [...]}
    Retorna (calib, info). calib = {'neutral','forward','right'} (eixos
    ortogonais). Levanta ValueError com mensagem clara se a inclinação foi
    fraca, houve movimento demais na captura ou os eixos ficaram incoerentes.
    """
    centros, info = {}, {}
    for chave in ("neutro", "frente", "direita"):
        vetores = []
        for s in por_fase.get(chave, []):
            v = amostra_unitaria(s, cols)
            if v is not None:
                vetores.append(v)
        if len(vetores) < min_amostras:
            raise ValueError("%s: %d amostras válidas (mínimo %d)"
                             % (chave, len(vetores), min_amostras))
        centro = _unit(mediana_vetores(vetores))
        desvio = desvio_maximo(vetores, centro)
        if desvio > max_desvio:
            raise ValueError("%s: movimento demais na captura (%.1f° > %.1f°)"
                             % (chave, desvio, max_desvio))
        centros[chave] = centro
        info[chave] = {"n": len(vetores), "desvio": round(desvio, 1)}

    n = centros["neutro"]
    gf, gr = centros["frente"], centros["direita"]
    ang_f, ang_r = angulo_entre(n, gf), angulo_entre(n, gr)
    if ang_f < min_angulo or ang_r < min_angulo:
        raise ValueError("Incline mais: neutro→frente %.1f°, neutro→direita %.1f° "
                         "(mínimo %.0f°)" % (ang_f, ang_r, min_angulo))

    # Gram-Schmidt: eixos ortogonais entre si e ao vetor de gravidade.
    f = _unit(_sub(gf, _scale(n, _dot(gf, n))))
    r = _sub(gr, _scale(n, _dot(gr, n)))
    r = _unit(_sub(r, _scale(f, _dot(r, f))))
    ang_fr = angulo_entre(f, r)
    if not 60.0 <= ang_fr <= 120.0:
        raise ValueError("Eixos frente/direita incoerentes (%.1f°)" % ang_fr)

    info["ang_f"] = round(ang_f, 1)
    info["ang_r"] = round(ang_r, 1)
    info["ang_fr"] = round(ang_fr, 1)
    return {"neutral": n, "forward": f, "right": r}, info


def angulos_por_calib(g, calib):
    """Pitch (frente/trás) e roll (direita/esquerda) a partir da calibragem.

    Convenção da cadeira real: pitch > 0 = frente, roll > 0 = direita.
    """
    n, f, r = calib["neutral"], calib["forward"], calib["right"]
    up = _dot(g, n)
    return (math.degrees(math.atan2(_dot(g, f), up)),
            math.degrees(math.atan2(_dot(g, r), up)))