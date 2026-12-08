"""Detecção de inclinação da cabeça para o Emotiv Insight (stream 'mot').

Uso (chamado por emotiv_imagery_to_unity.py):

    calib = calibrate(amostras_neutro, amostras_frente, amostras_direita, cols)
    direcao = detect_direction(mot, cols, calib, limiar_graus)

Retorna 'neutral', 'forward', 'right' ou 'left'. A ponte converte
'left' -> turn -1 e 'right' -> turn +1; 'forward'/'neutral' -> reto.

Só usa acelerômetro (ACCX/ACCY/ACCZ) e matemática pura, sem dependências.
"""

import math
import statistics

ACC_NOMES = ("accx", "accy", "accz")
PADRAO = (0, 1, 2)


def _indices_acc(cols):
    """Descobre onde ACCX/ACCY/ACCZ estão no vetor 'mot'."""
    nomes = [str(c).strip().lower() for c in (cols or [])]
    idx = []
    for nome in ACC_NOMES:
        idx.append(nomes.index(nome) if nome in nomes else None)
    if any(i is None for i in idx):
        return PADRAO
    if len(set(idx)) != 3 or max(idx) >= max(len(nomes), 3):
        return PADRAO
    return tuple(idx)


def _unitario(amostra, idx):
    try:
        v = [float(amostra[i]) for i in idx]
    except (TypeError, ValueError, IndexError):
        return None
    if not all(math.isfinite(x) for x in v):
        return None
    n = math.sqrt(sum(x * x for x in v))
    if n < 1e-6:
        return None
    return [x / n for x in v]


def _media_unitaria(amostras, idx):
    soma = [0.0, 0.0, 0.0]
    cnt = 0
    for s in amostras or []:
        v = _unitario(s, idx)
        if v is None:
            continue
        for k in range(3):
            soma[k] += v[k]
        cnt += 1
    if cnt == 0:
        return None
    n = math.sqrt(sum(x * x for x in soma))
    if n < 1e-6:
        return None
    return [x / n for x in soma]


def _angulo(a, b):
    d = sum(x * y for x, y in zip(a, b))
    d = max(-1.0, min(1.0, d))
    return math.degrees(math.acos(d))


def calibrate(neutro, frente, direita, cols):
    """Cria as referências de postura a partir das 3 fases gravadas."""
    idx = _indices_acc(cols)
    n = _media_unitaria(neutro, idx)
    f = _media_unitaria(frente, idx)
    d = _media_unitaria(direita, idx)
    if n is None or f is None or d is None:
        raise ValueError("Amostras ACC insuficientes na calibragem")

    # Referência de ESQUERDA é o espelho da direita em torno do neutro.
    proj = sum(d[k] * n[k] for k in range(3))
    desvio = [d[k] - proj * n[k] for k in range(3)]
    e = [n[k] - desvio[k] for k in range(3)]
    ne = math.sqrt(sum(x * x for x in e))
    if ne < 1e-3:
        raise ValueError("Incline a cabeca para DIREITA na calibragem")
    e = [x / ne for x in e]

    return {
        "idx": idx,
        "n": n,
        "f": f,
        "r": d,
        "l": e,
        "_ultimo": "neutral",
    }


def detect_direction(mot, cols, calib, threshold_deg=15.0):
    """Classifica a inclinação atual. Nunca retorna 'back' (sem TRÁS)."""
    if not calib:
        return "neutral"
    idx = tuple(calib.get("idx") or _indices_acc(cols))
    v = _unitario(mot, idx)
    if v is None:
        return "neutral"

    refs = (
        ("neutral", calib["n"]),
        ("forward", calib["f"]),
        ("right", calib["r"]),
        ("left", calib["l"]),
    )
    angulos = {nome: _angulo(v, ref) for nome, ref in refs}
    limiar = float(threshold_deg)

    # Perto do neutro, mantém reto: evita oscilação em inclinações leves.
    if angulos["neutral"] <= limiar:
        candidato, menor = "neutral", angulos["neutral"]
    else:
        menor, candidato = min(
            (angulos[nome], nome) for nome in ("forward", "right", "left")
        )
        if menor > limiar:
            candidato, menor = "neutral", angulos["neutral"]

    # Histerese: troca de direção só se a nova estiver claramente mais perto.
    anterior = calib.get("_ultimo", "neutral")
    if candidato != anterior and angulos.get(anterior, 999.0) - menor < 3.0:
        return anterior

    calib["_ultimo"] = candidato
    return candidato


# --- geometria REAL da cadeira (portada de EMOTIV_EVENTO/insight_tilt.py) -------------
# Usada pelo modo "só IMU" (drive). Projeta o vetor gravidade nos eixos
# calibrados: imune a yaw e SEM cross-coupling (uma inclinação pura fica num
# eixo só). É o que o controle_imu.py da cadeira real usa. A API antiga acima
# continua intacta para quem ainda a chama.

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


def _mean(vectors):
    k = 1.0 / len(vectors)
    return (sum(v[0] for v in vectors) * k,
            sum(v[1] for v in vectors) * k,
            sum(v[2] for v in vectors) * k)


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
