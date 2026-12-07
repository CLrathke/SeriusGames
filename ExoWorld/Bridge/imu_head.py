"""Orientação da cabeça em 3 eixos a partir do stream 'mot' do Insight.

ABORDAGEM DEFINITIVA (sem gestos de calibração)
-----------------------------------------------
O exemplo oficial da Emotiv (NeuroGaming/Program.cs) faz exatamente isto:

    q       = (Q0=w, Q1=x, Q2=y, Q3=z) normalizado
    q_cal   = primeiro quaternion recebido (postura neutra)
    q_rel   = q · conj(q_cal)          # rotação relativa, de q_cal até q
    pitch   = 2 * x_rel                # radianos (aproximação small-angle)
    roll    = 2 * y_rel
    yaw     = 2 * z_rel

Não existe matriz para inverter, não existem três movimentos guiados e não
existe "det" que possa falhar. A calibração é apenas capturar o quaternion da
postura neutra por ~1 segundo. Isso é impossível de errar.

Por que o quaternion funciona aqui e falhava antes: a implementação antiga
tentava *aprender* os eixos com três gestos e exigia que eles fossem
geometricamente independentes (det > 0.06). Na prática yaw e roll saíam quase
paralelos (ângulo de 10-26° nos dados reais), então a calibração falhava e o
Unity nunca recebia 'headVivo:true'.

O ACC/MAG continua sendo lido e enviado no debug para conferência: aplicando
q ao ACC obtemos [0, 0, -1g] em todos os movimentos, o que confirma que
Q0=w e que o eixo z é o vertical (yaw). Nenhuma conta adicional é necessária.

API:
    ref = referencia(amostras_neutro, cols)         # calibração
    angulos_graus(janela, cols, ref)                # graus, para feedback
    orientacao(janela, cols, ref, range_graus)      # (yaw, pitch, roll) [-1,1]
    calibrate({"neutro": [...]}, cols, diag)        # retorna ref
"""

import math
import statistics

EIXOS = ("pitch", "yaw", "roll")

# Faixas em graus que correspondem aos multiplicadores do CameraHeightFix.cs.
# Assim 10° de cabeça geram 10° de câmera (relação 1:1).
FAIXAS = {"yaw": 25.0, "pitch": 10.0, "roll": 15.0}

# Sinais aplicados antes de normalizar. A referência oficial usa these
# componentes cruas; o sinal é ajustado para a convenção do Unity, onde
# +Y vira à direita, +X olha para baixo e +Z inclina à esquerda.
# Se um eixo parecer invertido, use as caixas "Inverter" na janela da ponte.
SINAIS = {"yaw": 1.0, "pitch": 1.0, "roll": 1.0}


def set_signs(yaw=1.0, pitch=1.0, roll=1.0):
    """Ajusta o sinal de cada eixo sem editar código (usado pela janela)."""
    SINAIS["yaw"] = -1.0 if yaw < 0 else 1.0
    SINAIS["pitch"] = -1.0 if pitch < 0 else 1.0
    SINAIS["roll"] = -1.0 if roll < 0 else 1.0
    return dict(SINAIS)


# --- álgebra mínima -------------------------------------------------------------------

def _dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def _mapa(cols):
    nomes = [str(c).strip().lower() for c in (cols or [])]
    idx = [nomes.index(n) if n in nomes else None
           for n in ("q0", "q1", "q2", "q3")]
    mapa = {"quat": tuple(idx) if all(i is not None for i in idx) else None}
    # ACC/MAG mantidos apenas para o diagnóstico exibido na janela.
    for grupo, lista in (("acc", ("accx", "accy", "accz")),
                         ("mag", ("magx", "magy", "magz"))):
        pos = [nomes.index(n) if n in nomes else None for n in lista]
        mapa[grupo] = tuple(pos) if all(i is not None for i in pos) else None
    return mapa


def _quat(amostra, mapa):
    idx = mapa.get("quat")
    if idx is None or amostra is None:
        return None
    try:
        q = [float(amostra[i]) for i in idx]
    except (TypeError, ValueError, IndexError, KeyError):
        return None
    if not all(math.isfinite(x) for x in q):
        return None
    n = math.sqrt(sum(x * x for x in q))
    if n < 1e-9:
        return None
    q = [x / n for x in q]
    # Hemisferio comum: w >= 0. q e -q são a mesma rotação; sem isso a
    # mediana pode misturar os dois e gerar um quaternion nulo.
    if q[0] < 0.0:
        q = [-x for x in q]
    return q


def _quat_medio(amostras, mapa):
    """Média normalizada (nlerp) de vários quaternions alinhados."""
    if isinstance(amostras, (list, tuple)) and amostras \
            and isinstance(amostras[0], (list, tuple)):
        seq = amostras
    else:
        seq = [amostras]
    qs = [q for q in (_quat(s, mapa) for s in seq) if q is not None]
    if not qs:
        return None
    ref = qs[0]
    qs = [q if _dot(q, ref) >= 0.0 else [-x for x in q] for q in qs]
    soma = [sum(q[k] for q in qs) for k in range(4)]
    n = math.sqrt(sum(x * x for x in soma))
    return [x / n for x in soma] if n > 1e-9 else None


def _vetor(amostras, idx):
    """Mediana componente a componente (usada só no debug de ACC/MAG)."""
    if idx is None:
        return None
    if isinstance(amostras, (list, tuple)) and amostras \
            and isinstance(amostras[0], (list, tuple)):
        seq = amostras
    else:
        seq = [amostras]
    vs = []
    for s in seq:
        try:
            v = [float(s[i]) for i in idx]
        except (TypeError, ValueError, IndexError, KeyError):
            continue
        if all(math.isfinite(x) for x in v):
            n = math.sqrt(sum(x * x for x in v))
            if n > 1e-9:
                vs.append([x / n for x in v])
    if not vs:
        return None
    v = [statistics.median(x[k] for x in vs) for k in range(3)]
    n = math.sqrt(sum(x * x for x in v))
    return [x / n for x in v] if n > 1e-9 else None


def _relativo(q, qcal):
    """q_rel = q · conj(qcal) — rotação no frame do mundo (Q0 = w)."""
    w, x, y, z = q
    W, X, Y, Z = qcal
    return (
        w * W + x * X + y * Y + z * Z,
        -w * X + x * W - y * Z + z * Y,
        -w * Y + x * Z + y * W - z * X,
        -w * Z - x * Y + y * X + z * W,
    )


def _angulos(q, qcal):
    """Retorna pitch/roll/yaw em graus a partir do quaternion relativo."""
    if q is None or qcal is None:
        return {k: 0.0 for k in EIXOS}
    _, xr, yr, zr = _relativo(q, qcal)
    return {
        "pitch": math.degrees(2.0 * xr),
        "roll": math.degrees(2.0 * yr),
        "yaw": math.degrees(2.0 * zr),
    }


def _limite(v, amplitude):
    den = max(1e-3, abs(float(amplitude)))
    return max(-1.0, min(1.0, float(v) / den))


# --- API pública ----------------------------------------------------------------------

def referencia(amostras, cols):
    """Postura neutra: guarda o quaternion de referência e o mapa de colunas."""
    mapa = _mapa(cols)
    qcal = _quat_medio(amostras, mapa)
    if qcal is None:
        raise ValueError(
            "Stream 'mot' sem Q0,Q1,Q2,Q3 utilizáveis. "
            "Use um headset Insight com firmware que envie quaternion.")
    return {
        "mapa": mapa,
        "qcal": [round(x, 8) for x in qcal],
        "metodo": "quaternion Emotiv (sem gestos)",
        "acc": _vetor(amostras, mapa.get("acc")),
        "mag": _vetor(amostras, mapa.get("mag")),
    }


def calibrate(fases, cols, diagnosticos=None):
    """Calibra com UMA única fase: a postura neutra. Não pode falhar por gesto."""
    neutro = fases.get("neutro") or []
    ref = referencia(neutro, cols)
    if diagnosticos is not None:
        diagnosticos["metodo"] = ref["metodo"]
        diagnosticos["qcal"] = ref["qcal"]
        diagnosticos["amostras_neutro"] = len(neutro)
        diagnosticos["erro_quaternion"] = None
    return ref


def angulos_relativos(mot, cols, ref):
    """Ângulos em graus SEM aplicar os sinais da interface.

    Usado pela calibração guiada para descobrir o sinal correto de cada eixo.
    """
    if not ref or not ref.get("qcal"):
        return {k: 0.0 for k in EIXOS}
    mapa = ref.get("mapa") or _mapa(cols)
    q = _quat_medio(mot, mapa)
    return _angulos(q, ref["qcal"])


def angulos_graus(mot, cols, ref):
    """Ângulos em graus JÁ com os sinais (o que vai para o Unity)."""
    a = angulos_relativos(mot, cols, ref)
    return {k: a[k] * SINAIS[k] for k in EIXOS}


def angulos_brutos(mot, cols, ref):
    """Compatível com o painel de feedback: componentes x/y/z em graus."""
    a = angulos_graus(mot, cols, ref)
    return {"x": a["pitch"], "y": a["roll"], "z": a["yaw"]}


class CompensadorDeriva:
    """Remove a deriva lenta do giroscópio (a causa do 'neutro que anda').

    O quaternion do Insight deriva alguns graus por minuto mesmo com a cabeça
    parada. Sem correção, essa deriva acaba ultrapassando qualquer zona morta
    e a cadeira anda sozinha. Aqui o neutro é uma média exponencial MUITO
    lenta dos ângulos: gestos deliberados (rápidos) passam intactos e a
    deriva (lenta) é subtraída. 'tau' é a constante de tempo em segundos;
    tau <= 0 desliga a compensação.
    """

    def __init__(self, tau=40.0):
        self.tau = float(tau)
        self.base = {k: 0.0 for k in EIXOS}

    def reset(self):
        for k in self.base:
            self.base[k] = 0.0

    def recentrar(self, angulos):
        """A pose atual vira o neutro na hora (botão/comando 'Recentrar')."""
        if angulos:
            for k in self.base:
                self.base[k] = float(angulos.get(k, 0.0))

    def aplicar(self, angulos, dt):
        """Retorna os ângulos já sem a deriva acumulada."""
        if not angulos:
            return {k: 0.0 for k in self.base}
        if self.tau > 0.0 and dt > 0.0:
            k = min(1.0, dt / self.tau)
            for eixo in self.base:
                self.base[eixo] += (angulos[eixo] - self.base[eixo]) * k
        return {eixo: angulos[eixo] - self.base[eixo] for eixo in self.base}


def normalizar(angulos, inclinar=True):
    """Graus -> (yaw, pitch, roll) em [-1, 1], usando as FAIXAS do Unity."""
    return (
        _limite(angulos["yaw"], FAIXAS["yaw"]),
        _limite(angulos["pitch"], FAIXAS["pitch"]) if inclinar else 0.0,
        _limite(angulos["roll"], FAIXAS["roll"]) if inclinar else 0.0,
    )


def orientacao(mot, cols, calib, range_graus=35.0, inclinar=True):
    """Retorna (yaw, pitch, roll) em [-1, 1] para o Unity.

    'range_graus' é mantido por compatibilidade; as faixas reais são FAIXAS,
    iguais aos multiplicadores do CameraHeightFix (45°/20°/20°).
    """
    if not calib or not calib.get("qcal"):
        return (0.0, 0.0, 0.0)
    return normalizar(angulos_graus(mot, cols, calib), inclinar)


def quaternion_relativo(mot, cols, ref):
    """Quaternion (w,x,y,z) relativo à neutra, JÁ com os sinais da interface.

    É a mesma rotação que vai no UDP para o Unity. Usado pelo gizmo 3D da
    janela: o que você vê no eixo é o que o óculos vai mostrar.
    """
    if not ref or not ref.get("qcal"):
        return None
    mapa = ref.get("mapa") or _mapa(cols)
    q = _quat_medio(mot, mapa)
    if q is None:
        return None
    w, x, y, z = _relativo(q, ref["qcal"])
    if w < 0.0:  # hemisferio comum
        w, x, y, z = -w, -x, -y, -z
    # pitch -> X, roll -> Y, yaw -> Z (mesma associacao de _angulos).
    s = [w,
         x * SINAIS["pitch"],
         y * SINAIS["roll"],
         z * SINAIS["yaw"]]
    n = math.sqrt(sum(c * c for c in s))
    return [c / n for c in s] if n > 1e-9 else None


def calibrar_fase(amostras, cols, ref, chave):
    if not amostras:
        return 0.0
    return angulos_graus(amostras, cols, ref)[chave]
