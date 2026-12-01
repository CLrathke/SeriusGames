"""Detecção de inclinação da cabeça para o Emotiv Insight (stream 'mot').

Uso (chamado por emotiv_imagery_to_unity.py):

    calib = calibrate(amostras_neutro, amostras_frente, amostras_direita, cols)
    direcao = detect_direction(mot, cols, calib, limiar_graus)

Retorna 'neutral', 'forward', 'right' ou 'left'. A ponte converte
'left' -> turn -1 e 'right' -> turn +1; 'forward'/'neutral' -> reto.

Só usa acelerômetro (ACCX/ACCY/ACCZ) e matemática pura, sem dependências.
"""

import math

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
