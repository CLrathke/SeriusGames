#!/usr/bin/env python3
"""Gera os dados brutos (CSV/JSON) e as figuras da faixa guia do VR_Cros.

Fonte da geometria: os mesmos waypoints, largura e amostragem usados por
FaixaGuiaController/FaixaGuiaSetup na cena Cena_Corredor.

Saída:
    Dados_Trajetoria/dados_brutos/*.csv
    Dados_Trajetoria/dados_brutos/resumo.json
    Dados_Trajetoria/figuras/*.png

Uso:
    Tools/.venv/bin/python Tools/gerar_dados_trajetoria.py
"""

from __future__ import annotations

import csv
import json
import math
import plistlib
import statistics
from datetime import datetime
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from matplotlib.patches import Circle, Rectangle

# ---------------------------------------------------------------------------
# Constantes da cena (espelham FaixaGuiaSetup / FaixaGuiaController)
# ---------------------------------------------------------------------------
WAYPOINTS = [
    (0.0000, 0.0, 1.0000),
    (0.0000, 0.0, 2.1000),
    (0.0000, 0.0, 3.5920),  # entroncamento do laço
    (0.4730, 0.0, 4.2370),
    (0.9460, 0.0, 4.7960),
    (1.2470, 0.0, 5.4410),
    (1.3330, 0.0, 6.1720),
    (1.2212, 0.0, 6.9030),
    (0.8600, 0.0, 7.4620),
    (0.3010, 0.0, 7.7200),
    (0.0000, 0.0, 7.7630),
    (-0.3010, 0.0, 7.7200),
    (-0.8600, 0.0, 7.4620),
    (-1.2212, 0.0, 6.9030),
    (-1.3330, 0.0, 6.1720),
    (-1.2470, 0.0, 5.4410),
    (-0.9460, 0.0, 4.7960),
    (-0.4730, 0.0, 4.2370),
    (0.0000, 0.0, 3.5920),
]
AMOSTRAS_POR_TRECHO = 20
LARGURA = 0.14
ALTURA = 0.006
CONE = (0.0, 0.0, 6.0)
RAIO_BASE_CONE = 0.24
BITOLA = 0.55  # distância entre as rodas traseiras
Z_INICIO = 1.0
PAREDE_X = 3.05

# Fases do percurso dirigido (ida + laço + volta pela haste).
INDICE_ENTRONCAMENTO = 40  # waypoint (0, 0, 3.5920), início do laço
FASES = ["Haste (ida)", "Laço", "Haste (volta)"]

# Perfil de velocidade da volta de referência (simulada).
V_MAX = 1.80       # m/s
V_MIN = 0.50       # m/s (piso de velocidade nas curvas apertadas)
A_ACEL = 0.85      # m/s²
A_FREIO = 1.40     # m/s²
A_LATERAL = 1.15   # m/s² (limite de conforto nas curvas)
TAXA_HZ = 60.0

# Caminhos
RAIZ = Path(__file__).resolve().parents[1]
SAIDA = RAIZ / "Dados_Trajetoria"
DADOS = SAIDA / "dados_brutos"
FIGURAS = SAIDA / "figuras"

ARQUIVO_TEMPOS = (
    Path.home()
    / "Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json"
)
ARQUIVO_PREFS = Path.home() / "Library/Preferences/unity.DefaultCompany.VR_Cros.plist"
CHAVE_PREFS = "VR_Cros_Corrida_Tempos"


# ---------------------------------------------------------------------------
# Geometria
# ---------------------------------------------------------------------------
def catmull_rom(p0, p1, p2, p3, t):
    t2 = t * t
    t3 = t2 * t
    return tuple(
        0.5
        * (
            2 * p1[i]
            + (-p0[i] + p2[i]) * t
            + (2 * p0[i] - 5 * p1[i] + 4 * p2[i] - p3[i]) * t2
            + (-p0[i] + 3 * p1[i] - 3 * p2[i] + p3[i]) * t3
        )
        for i in range(3)
    )


def construir_caminho():
    pontos = []
    for i in range(len(WAYPOINTS) - 1):
        p0 = WAYPOINTS[max(0, i - 1)]
        p1 = WAYPOINTS[i]
        p2 = WAYPOINTS[i + 1]
        p3 = WAYPOINTS[min(len(WAYPOINTS) - 1, i + 2)]
        if sum((p2[j] - p1[j]) ** 2 for j in range(3)) < 1e-8:
            continue
        for k in range(AMOSTRAS_POR_TRECHO):
            pontos.append(catmull_rom(p0, p1, p2, p3, k / AMOSTRAS_POR_TRECHO))
    pontos.append(WAYPOINTS[-1])

    limpos = []
    for p in pontos:
        if limpos and sum((p[j] - limpos[-1][j]) ** 2 for j in range(3)) < 1e-8:
            continue
        limpos.append(p)
    return limpos


def distancias_acumuladas(pontos):
    s = [0.0]
    for a, b in zip(pontos, pontos[1:]):
        s.append(s[-1] + math.dist(a, b))
    return s


def rumos(pontos):
    """Rumo em radianos: 0 = +Z, +pi/2 = +X (mesma convenção da cena)."""
    h = []
    n = len(pontos)
    for i in range(n):
        a = pontos[max(0, i - 1)]
        b = pontos[min(n - 1, i + 1)]
        h.append(math.atan2(b[0] - a[0], b[2] - a[2]))
    return h


def curvaturas(pontos, s):
    """Curvatura assinada (1/m) por diferença central do rumo destorcido."""
    h = np.unwrap(np.asarray(rumos(pontos), dtype=float))
    k = np.zeros(len(pontos))
    for i in range(1, len(pontos) - 1):
        ds = s[i + 1] - s[i - 1]
        if ds > 1e-9:
            k[i] = (h[i + 1] - h[i - 1]) / ds
    return k


def tangentes(pontos):
    t = []
    n = len(pontos)
    for i in range(n):
        a = pontos[max(0, i - 1)]
        b = pontos[min(n - 1, i + 1)]
        vx, vz = b[0] - a[0], b[2] - a[2]
        norma = math.hypot(vx, vz)
        t.append((vx / norma, vz / norma) if norma > 1e-9 else (0.0, 1.0))
    return t


def media_movel(x, janela=5):
    """Média móvel simples, com padding pelas bordas."""
    janela = max(1, int(janela))
    if janela % 2 == 0:
        janela += 1
    pad = janela // 2
    valores = np.asarray(x, dtype=float)
    return np.convolve(
        np.pad(valores, pad, mode="edge"), np.ones(janela) / janela, mode="valid"
    )


def nome_secao(segmento):
    if segmento <= 1:
        return "Haste de acesso"
    if segmento <= 5:
        return "Aproximação ao cone"
    if segmento <= 8:
        return "Lateral direita"
    if segmento <= 10:
        return "Topo do laço"
    if segmento <= 13:
        return "Lateral esquerda"
    return "Retorno à haste"


def construir_dados_faixa():
    pontos = construir_caminho()
    s = distancias_acumuladas(pontos)
    n = len(pontos)
    rumo = rumos(pontos)
    curv = curvaturas(pontos, s)
    tang = tangentes(pontos)

    meia = LARGURA * 0.5
    borda_esq, borda_dir = [], []
    for i in range(n):
        dx, dz = tang[i][1], -tang[i][0]  # direita = (tz, -tx), como no mesh
        cx, _, cz = pontos[i]
        borda_esq.append((cx - dx * meia, cz - dz * meia))
        borda_dir.append((cx + dx * meia, cz + dz * meia))

    raio = [1.0 / abs(k) if abs(k) > 1e-6 else float("inf") for k in curv]
    dist_cone = [math.hypot(p[0] - CONE[0], p[2] - CONE[2]) for p in pontos]

    segmentos = [min(i // AMOSTRAS_POR_TRECHO, len(WAYPOINTS) - 2) for i in range(n)]
    secoes = [nome_secao(seg) for seg in segmentos]

    return {
        "pontos": pontos,
        "s": s,
        "n": n,
        "rumo": rumo,
        "curv": curv,
        "tang": tang,
        "borda_esq": borda_esq,
        "borda_dir": borda_dir,
        "raio": raio,
        "dist_cone": dist_cone,
        "segmentos": segmentos,
        "secoes": secoes,
    }


def resumo_faixa(d):
    s = d["s"]
    pts = d["pontos"]
    n = d["n"]
    total = s[-1]
    entroncamento = s[INDICE_ENTRONCAMENTO]
    laco = total - entroncamento
    xs = [p[0] for p in pts]
    zs = [p[2] for p in pts]
    dc = d["dist_cone"]
    idx_min = min(range(n), key=lambda i: dc[i])
    laco_raio = [
        math.hypot(pts[i][0] - CONE[0], pts[i][2] - CONE[2])
        for i in range(INDICE_ENTRONCAMENTO, n)
    ]
    rumo_abs = np.asarray(d["rumo"], dtype=float)
    giro_total = math.degrees(
        float(np.sum(np.abs(np.diff(np.unwrap(rumo_abs)))))
    )
    giro_laco = math.degrees(
        float(np.sum(np.abs(np.diff(np.unwrap(rumo_abs[INDICE_ENTRONCAMENTO:])))))
    )
    return {
        "total": total,
        "entroncamento": entroncamento,
        "laco": laco,
        "percurso": 2 * entroncamento + laco,
        "n": n,
        "bbox_x": (min(xs), max(xs)),
        "bbox_z": (min(zs), max(zs)),
        "dc_min": dc[idx_min],
        "dc_min_idx": idx_min,
        "dc_min_s": s[idx_min],
        "dc_max": max(dc),
        "raio_laco_min": min(laco_raio),
        "raio_laco_max": max(laco_raio),
        "raio_laco_medio": statistics.fmean(laco_raio),
        "giro_total": giro_total,
        "giro_laco": giro_laco,
        "curv_max": float(np.max(np.abs(d["curv"]))),
        "raio_min": 1.0 / float(np.max(np.abs(d["curv"]))),
    }


# ---------------------------------------------------------------------------
# Volta de referência (simulada a partir da geometria)
# ---------------------------------------------------------------------------
def construir_rota(d):
    """Percurso dirigido: haste de ida + laço + haste de volta."""
    pts = d["pontos"]
    indices = list(range(len(pts))) + list(range(INDICE_ENTRONCAMENTO - 1, -1, -1))
    rota = [pts[i] for i in indices]
    limpa = [rota[0]]
    for p in rota[1:]:
        if math.dist(p, limpa[-1]) > 1e-9:
            limpa.append(p)
    return limpa


def perfil_velocidade(s, k):
    v_curva = [
        min(V_MAX, max(V_MIN, math.sqrt(A_LATERAL / max(abs(ki), 1e-6))))
        for ki in k
    ]
    v = v_curva[:]
    v[0] = 0.0
    for i in range(1, len(v)):
        ds = s[i] - s[i - 1]
        v[i] = min(v[i], math.sqrt(v[i - 1] ** 2 + 2 * A_ACEL * ds))
    v[-1] = 0.0
    for i in range(len(v) - 2, -1, -1):
        ds = s[i + 1] - s[i]
        v[i] = min(v[i], math.sqrt(v[i + 1] ** 2 + 2 * A_FREIO * ds))
    return v


def construir_referencia(d, r):
    rota = construir_rota(d)
    s = distancias_acumuladas(rota)
    k = curvaturas(rota, s)
    v = perfil_velocidade(s, k)

    t = [0.0]
    for i in range(1, len(v)):
        ds = s[i] - s[i - 1]
        vmed = max(0.05, (v[i] + v[i - 1]) * 0.5)
        t.append(t[-1] + ds / vmed)

    total = s[-1]
    # Reamostra em 60 Hz para uma série temporal regular.
    tt = np.arange(0.0, t[-1], 1.0 / TAXA_HZ)
    tt = np.append(tt, t[-1])
    ss = np.interp(tt, t, s)
    xx = np.interp(tt, t, [p[0] for p in rota])
    zz = np.interp(tt, t, [p[2] for p in rota])
    vv = np.interp(tt, t, v)
    kk = np.interp(tt, t, k)
    hh = np.interp(tt, t, np.unwrap(np.asarray(rumos(rota), dtype=float)))

    aa = np.gradient(vv, tt)
    aa[0] = 0.0
    aa[-1] = 0.0

    meia_faixa = LARGURA * 0.5
    meia_bitola = BITOLA * 0.5
    folga_roda = meia_bitola - meia_faixa  # centro da roda até a borda da faixa

    def fase(sv):
        if sv < r["entroncamento"] - 1e-6:
            return FASES[0]
        if sv < total - r["entroncamento"] + 1e-6:
            return FASES[1]
        return FASES[2]

    fases = [fase(x) for x in ss]
    linhas = []
    for i in range(len(tt)):
        linhas.append(
            {
                "tempo_s": float(tt[i]),
                "distancia_m": float(ss[i]),
                "x_m": float(xx[i]),
                "z_m": float(zz[i]),
                "velocidade_m_s": float(vv[i]),
                "aceleracao_m_s2": float(aa[i]),
                "rumo_graus": math.degrees(float(hh[i])) % 360.0,
                "curvatura_1_por_m": float(kk[i]),
                "desvio_lateral_centro_m": 0.0,
                "deslocamento_roda_esq_m": -meia_bitola,
                "deslocamento_roda_dir_m": meia_bitola,
                "equilibrio_rodas_m": 0.0,
                "folga_borda_esq_m": folga_roda,
                "folga_borda_dir_m": folga_roda,
                "folga_minima_borda_m": folga_roda,
                "fase": fases[i],
            }
        )

    fases_arr = np.asarray(fases)

    def ultimo_tempo(fase):
        idx = np.where(fases_arr == fase)[0]
        return float(tt[idx[-1]]) if len(idx) else 0.0

    t_haste = ultimo_tempo(FASES[0])
    t_laco_fim = ultimo_tempo(FASES[1])
    tempos_fase = {
        FASES[0]: t_haste,
        FASES[1]: t_laco_fim - t_haste,
        FASES[2]: float(t[-1]) - t_laco_fim,
    }

    # Métricas de suavidade e direção, calculadas fora das transições de fase
    # e das bordas (onde o perfil de velocidade muda de derivada).
    jerk_bruto = np.gradient(media_movel(aa, 15), tt)
    yaw_bruto = np.gradient(hh, tt)  # rad/s
    yaw_suave = media_movel(yaw_bruto, 15)
    mascara = np.ones(len(tt), dtype=bool)
    for bt in (t_haste, t_laco_fim):
        mascara &= np.abs(tt - bt) > 0.35
    mascara &= (tt > 0.15) & (tt < tt[-1] - 0.15)

    jerk_val = jerk_bruto[mascara]
    yaw_val = np.degrees(yaw_suave[mascara])
    sinais = np.sign(yaw_val)
    validos = sinais[np.abs(yaw_val) > 2.0]
    correcoes = int(np.sum(validos[1:] != validos[:-1])) if len(validos) > 1 else 0
    tempo_movimento = float(np.sum(vv > 0.1) / TAXA_HZ)
    tempo_baixa = float(np.sum(vv < 0.3) / TAXA_HZ)

    return {
        "linhas": linhas,
        "tempo_total": float(t[-1]),
        "distancia_total": float(total),
        "v_media": float(total / t[-1]),
        "v_max": float(np.max(vv)),
        "a_max": float(np.max(aa)),
        "a_min": float(np.min(aa)),
        "jerk_rms": float(math.sqrt(float(np.mean(jerk_val**2)))),
        "jerk_p95": float(np.percentile(np.abs(jerk_val), 95)),
        "jerk_max_abs": float(np.max(np.abs(jerk_val))),
        "yaw_rate_rms_graus_s": float(
            math.sqrt(float(np.mean(yaw_val**2)))
        ),
        "yaw_rate_p95_graus_s": float(np.percentile(np.abs(yaw_val), 95)),
        "yaw_rate_max_graus_s": float(np.max(np.abs(yaw_val))),
        "correcoes_direcao": correcoes,
        "correcoes_por_metro": float(correcoes / total),
        "tempo_movimento_s": tempo_movimento,
        "tempo_baixa_velocidade_s": tempo_baixa,
        "tempos_fase": tempos_fase,
        "limites_fase": {
            FASES[0]: (0.0, t_haste),
            FASES[1]: (t_haste, t_laco_fim),
            FASES[2]: (t_laco_fim, float(t[-1])),
        },
    }


# ---------------------------------------------------------------------------
# Histórico real de corridas
# ---------------------------------------------------------------------------
def carregar_registros():
    registros = None
    if ARQUIVO_PREFS.exists():
        try:
            with ARQUIVO_PREFS.open("rb") as f:
                prefs = plistlib.load(f)
            bruto = prefs.get(CHAVE_PREFS)
            if bruto:
                registros = json.loads(bruto).get("registros")
        except Exception as exc:  # noqa: BLE001
            print(f"[aviso] PlayerPrefs: {exc}")
    if not registros and ARQUIVO_TEMPOS.exists():
        try:
            registros = json.loads(ARQUIVO_TEMPOS.read_text()).get("registros")
        except Exception as exc:  # noqa: BLE001
            print(f"[aviso] JSON de tempos: {exc}")
    return registros or []


def preparar_corridas(registros, percurso):
    linhas = []
    for i, reg in enumerate(registros, start=1):
        tempo = float(reg.get("segundos", 0.0))
        atual = tempo >= 10.0
        campos_ctrl = (
            reg.get("controle"),
            reg.get("desvioMedioCm"),
            reg.get("equilibrioRodasCm"),
            reg.get("desvioMaximoCm"),
            reg.get("folgaMinimaCm"),
        )
        tem_ctrl = any(v not in (None, "", 0, 0.0) for v in campos_ctrl)
        linha = {
            "n": i,
            "data": reg.get("data", ""),
            "tempo_s": tempo,
            "pontuacao_controle": reg.get("controle", "") if tem_ctrl else "",
            "desvio_medio_cm": reg.get("desvioMedioCm", "") if tem_ctrl else "",
            "equilibrio_rodas_cm": reg.get("equilibrioRodasCm", "") if tem_ctrl else "",
            "desvio_maximo_cm": reg.get("desvioMaximoCm", "") if tem_ctrl else "",
            "folga_minima_cm": reg.get("folgaMinimaCm", "") if tem_ctrl else "",
            "distancia_m": percurso if atual else "",
            "velocidade_media_m_s": percurso / tempo if atual and tempo > 0 else "",
            "velocidade_media_km_h": (percurso / tempo) * 3.6 if atual and tempo > 0 else "",
            "ritmo_min_por_km": (tempo / 60.0) / (percurso / 1000.0) if atual else "",
            "layout_provavel": "atual (pirulito)" if atual else "anterior (rota menor)",
            "observacao": "" if atual else "tempo anterior à faixa contínua; distância não comparável",
        }
        linhas.append(linha)

    atuais = [x["tempo_s"] for x in linhas if x["distancia_m"] != ""]
    stats = {}
    if atuais:
        stats = {
            "n": len(atuais),
            "media_s": statistics.fmean(atuais),
            "mediana_s": statistics.median(atuais),
            "min_s": min(atuais),
            "max_s": max(atuais),
            "desvio_padrao_s": statistics.pstdev(atuais) if len(atuais) > 1 else 0.0,
        }
    return linhas, stats


# ---------------------------------------------------------------------------
# Escrita dos arquivos
# ---------------------------------------------------------------------------
def fmt(x, casas=6):
    if x is None or x == "":
        return ""
    if isinstance(x, float) and (math.isnan(x) or math.isinf(x)):
        return ""
    # CSV no padrão brasileiro: separador ';' e vírgula decimal (abre no Excel).
    return f"{x:.{casas}f}".replace(".", ",")


def salvar_csv(caminho, cabecalho, linhas):
    caminho.parent.mkdir(parents=True, exist_ok=True)
    with caminho.open("w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f, delimiter=";", lineterminator="\n")
        writer.writerow(cabecalho)
        writer.writerows(linhas)


def escrever_dados(d, r, ref, corridas, stats_corridas):
    DADOS.mkdir(parents=True, exist_ok=True)

    # faixa_pontos.csv ------------------------------------------------------
    linhas = []
    for i in range(d["n"]):
        p = d["pontos"][i]
        be = d["borda_esq"][i]
        bd = d["borda_dir"][i]
        raio = d["raio"][i]
        linhas.append(
            [
                i,
                fmt(d["s"][i]),
                fmt(p[0]),
                fmt(p[2]),
                fmt(0.0),
                fmt(math.degrees(d["rumo"][i]) % 360.0, 3),
                fmt(d["curv"][i], 6),
                fmt(raio, 6),
                fmt(d["dist_cone"][i]),
                d["segmentos"][i],
                d["secoes"][i],
                fmt(be[0]),
                fmt(be[1]),
                fmt(bd[0]),
                fmt(bd[1]),
            ]
        )
    salvar_csv(
        DADOS / "faixa_pontos.csv",
        [
            "indice",
            "distancia_m",
            "x_m",
            "z_m",
            "y_m",
            "rumo_graus",
            "curvatura_1_por_m",
            "raio_curvatura_m",
            "distancia_cone_m",
            "secao_id",
            "secao_nome",
            "borda_esq_x_m",
            "borda_esq_z_m",
            "borda_dir_x_m",
            "borda_dir_z_m",
        ],
        linhas,
    )

    # faixa_trechos.csv -----------------------------------------------------
    linhas = []
    for seg in range(len(WAYPOINTS) - 1):
        i0 = seg * AMOSTRAS_POR_TRECHO
        i1 = min((seg + 1) * AMOSTRAS_POR_TRECHO, d["n"] - 1)
        a = WAYPOINTS[seg]
        b = WAYPOINTS[seg + 1]
        linhas.append(
            [
                seg,
                nome_secao(seg),
                fmt(a[0]),
                fmt(a[2]),
                fmt(b[0]),
                fmt(b[2]),
                fmt(d["s"][i1] - d["s"][i0]),
                fmt(d["s"][i0]),
                fmt(d["s"][i1]),
            ]
        )
    salvar_csv(
        DADOS / "faixa_trechos.csv",
        [
            "secao_id",
            "secao_nome",
            "de_x_m",
            "de_z_m",
            "para_x_m",
            "para_z_m",
            "comprimento_m",
            "distancia_inicio_m",
            "distancia_fim_m",
        ],
        linhas,
    )

    # faixa_resumo.csv ------------------------------------------------------
    bbox_x = r["bbox_x"]
    bbox_z = r["bbox_z"]
    resumo = [
        ("comprimento_total_linha", r["total"], "m", "Centro da faixa pintada, do início ao fim do laço"),
        ("comprimento_haste", r["entroncamento"], "m", "Trecho reto do início até o entroncamento"),
        ("comprimento_laco", r["laco"], "m", "Laço em volta do cone"),
        ("comprimento_percurso_ida_volta", r["percurso"], "m", "Haste ida + laço + haste volta (caminho dirigido)"),
        ("largura_faixa", LARGURA, "m", "Largura da fita"),
        ("area_pintada_aprox", r["total"] * LARGURA, "m2", "Comprimento x largura"),
        ("altura_faixa", ALTURA, "m", "Altura da fita acima do piso"),
        ("num_amostras", r["n"], "amostras", "Pontos do caminho suavizado"),
        ("espacamento_medio", r["total"] / (r["n"] - 1), "m", "Distância média entre amostras"),
        ("bbox_x_min", bbox_x[0], "m", "Menor x do centro da faixa"),
        ("bbox_x_max", bbox_x[1], "m", "Maior x do centro da faixa"),
        ("bbox_z_min", bbox_z[0], "m", "Menor z do centro da faixa"),
        ("bbox_z_max", bbox_z[1], "m", "Maior z do centro da faixa"),
        ("cone_x", CONE[0], "m", "Centro do cone"),
        ("cone_z", CONE[2], "m", "Centro do cone"),
        ("distancia_min_cone", r["dc_min"], "m", "Menor distância do centro da faixa ao centro do cone"),
        ("distancia_min_cone_s", r["dc_min_s"], "m", "Distância ao longo da faixa no ponto mais próximo"),
        ("distancia_max_cone", r["dc_max"], "m", "Maior distância ao centro do cone"),
        ("raio_laco_min", r["raio_laco_min"], "m", "Menor raio medido a partir do centro do cone"),
        ("raio_laco_max", r["raio_laco_max"], "m", "Maior raio medido a partir do centro do cone"),
        ("raio_laco_medio", r["raio_laco_medio"], "m", "Raio médio do laço"),
        ("giro_total", r["giro_total"], "graus", "Soma das mudanças absolutas de rumo"),
        ("giro_laco", r["giro_laco"], "graus", "Soma das mudanças absolutas de rumo no laço"),
        ("curvatura_maxima", r["curv_max"], "1/m", "Pico de curvatura (inclui entroncamentos)"),
        ("raio_minimo_curvatura", r["raio_min"], "m", "Raio no pico de curvatura"),
        ("bitola_traseira", BITOLA, "m", "Distância entre as rodas traseiras"),
        ("folga_ideal_roda_borda", BITOLA / 2 - LARGURA / 2, "m", "Centro da roda até a borda, com a faixa centrada"),
        ("pontuacao_ideal", 100, "pontos", "Nota com a faixa exatamente entre as rodas"),
        ("tempo_referencia", ref["tempo_total"], "s", "Volta de referência simulada"),
        ("velocidade_media_referencia", ref["v_media"], "m/s", "Volta de referência simulada"),
        ("velocidade_maxima_referencia", ref["v_max"], "m/s", "Volta de referência simulada"),
    ]
    salvar_csv(
        DADOS / "faixa_resumo.csv",
        ["metrica", "valor", "unidade", "descricao"],
        [[m, fmt(v, 6) if not isinstance(v, int) else v, u, desc] for m, v, u, desc in resumo],
    )

    # corridas_registradas.csv ---------------------------------------------
    linhas = []
    for x in corridas:
        linhas.append(
            [
                x["n"],
                x["data"],
                fmt(x["tempo_s"], 6),
                fmt(x["pontuacao_controle"], 2),
                fmt(x["desvio_medio_cm"], 2),
                fmt(x["equilibrio_rodas_cm"], 2),
                fmt(x["desvio_maximo_cm"], 2),
                fmt(x["folga_minima_cm"], 2),
                fmt(x["distancia_m"], 3),
                fmt(x["velocidade_media_m_s"], 4),
                fmt(x["velocidade_media_km_h"], 3),
                fmt(x["ritmo_min_por_km"], 3),
                x["layout_provavel"],
                x["observacao"],
            ]
        )
    salvar_csv(
        DADOS / "corridas_registradas.csv",
        [
            "n",
            "data",
            "tempo_s",
            "pontuacao_controle",
            "desvio_medio_cm",
            "equilibrio_rodas_cm",
            "desvio_maximo_cm",
            "folga_minima_cm",
            "distancia_m",
            "velocidade_media_m_s",
            "velocidade_media_km_h",
            "ritmo_min_por_km",
            "layout_provavel",
            "observacao",
        ],
        linhas,
    )

    # metricas_trajetoria.csv ----------------------------------------------
    metricas = [
        ("tempo_total", ref["tempo_total"], "s", "referência", "Tempo da volta de referência"),
        ("distancia_percorrida", ref["distancia_total"], "m", "referência", "Percurso dirigido (ida + laço + volta)"),
        ("velocidade_media", ref["v_media"], "m/s", "referência", "Distância ÷ tempo"),
        ("velocidade_media_km_h", ref["v_media"] * 3.6, "km/h", "referência", "Distância ÷ tempo"),
        ("velocidade_maxima", ref["v_max"], "m/s", "referência", "Maior velocidade do perfil"),
        ("aceleracao_maxima", ref["a_max"], "m/s²", "referência", "Maior aceleração positiva"),
        ("desaceleracao_maxima", abs(ref["a_min"]), "m/s²", "referência", "Maior desaceleração"),
        ("jerk_rms", ref["jerk_rms"], "m/s³", "referência", "RMS do jerk, fora das transições de fase"),
        ("jerk_p95", ref["jerk_p95"], "m/s³", "referência", "Percentil 95 do jerk, fora das transições"),
        ("jerk_maximo_abs", ref["jerk_max_abs"], "m/s³", "referência", "Pico de jerk fora das transições"),
        ("yaw_rate_rms", ref["yaw_rate_rms_graus_s"], "graus/s", "referência", "RMS da taxa de guinada, fora das transições"),
        ("yaw_rate_p95", ref["yaw_rate_p95_graus_s"], "graus/s", "referência", "Percentil 95 da taxa de guinada"),
        ("yaw_rate_maximo", ref["yaw_rate_max_graus_s"], "graus/s", "referência", "Pico da taxa de guinada fora das transições"),
        ("correcoes_direcao", ref["correcoes_direcao"], "unidades", "referência", "Trocas de sinal da guinada acima de 2°/s, fora das transições"),
        ("correcoes_por_metro", ref["correcoes_por_metro"], "1/m", "referência", "Correções de direção por metro"),
        ("tempo_haste_ida", ref["tempos_fase"][FASES[0]], "s", "referência", "Tempo da haste de ida"),
        ("tempo_laco", ref["tempos_fase"][FASES[1]], "s", "referência", "Tempo dentro do laço"),
        ("tempo_haste_volta", ref["tempos_fase"][FASES[2]], "s", "referência", "Tempo da haste de volta"),
        ("tempo_em_movimento", ref["tempo_movimento_s"], "s", "referência", "Tempo com velocidade acima de 0,1 m/s"),
        ("tempo_baixa_velocidade", ref["tempo_baixa_velocidade_s"], "s", "referência", "Tempo com velocidade abaixo de 0,3 m/s"),
        ("desvio_medio", 0.0, "cm", "referência", "Desvio lateral médio do centro (ideal)"),
        ("desvio_rms", 0.0, "cm", "referência", "RMS do desvio lateral (ideal)"),
        ("desvio_maximo", 0.0, "cm", "referência", "Maior desvio lateral (ideal)"),
        ("equilibrio_medio_rodas", 0.0, "cm", "referência", "Diferença média entre as rodas (ideal)"),
        ("equilibrio_maximo_rodas", 0.0, "cm", "referência", "Maior diferença entre as rodas (ideal)"),
        ("folga_minima_borda", (BITOLA / 2 - LARGURA / 2) * 100.0, "cm", "referência", "Folga de cada roda até a borda (ideal)"),
        ("percentual_tempo_na_faixa", 100.0, "%", "referência", "Tempo com o centro dentro da faixa"),
        ("eficiencia_percurso", r["percurso"] / r["total"], "adimensional", "geometria", "Percurso dirigido ÷ linha pintada"),
        ("pontuacao_controle", 100.0, "pontos", "referência", "Nota da métrica de controle (ideal)"),
    ]
    if stats_corridas:
        metricas += [
            ("corridas_layout_atual_n", stats_corridas["n"], "corridas", "corridas reais (layout atual)", "Tentativas comparáveis"),
            ("corridas_layout_atual_media", stats_corridas["media_s"], "s", "corridas reais (layout atual)", "Tempo médio"),
            ("corridas_layout_atual_mediana", stats_corridas["mediana_s"], "s", "corridas reais (layout atual)", "Tempo mediano"),
            ("corridas_layout_atual_melhor", stats_corridas["min_s"], "s", "corridas reais (layout atual)", "Menor tempo"),
            ("corridas_layout_atual_pior", stats_corridas["max_s"], "s", "corridas reais (layout atual)", "Maior tempo"),
            ("corridas_layout_atual_desvio_padrao", stats_corridas["desvio_padrao_s"], "s", "corridas reais (layout atual)", "Desvio-padrão dos tempos"),
        ]
    salvar_csv(
        DADOS / "metricas_trajetoria.csv",
        ["metrica", "valor", "unidade", "escopo", "descricao"],
        [[m, fmt(v, 6), u, e, desc] for m, v, u, e, desc in metricas],
    )

    # volta_referencia.csv -------------------------------------------------
    cabecalho = list(ref["linhas"][0].keys())
    linhas = []
    for x in ref["linhas"]:
        linhas.append(
            [
                fmt(x["tempo_s"], 4),
                fmt(x["distancia_m"], 4),
                fmt(x["x_m"], 4),
                fmt(x["z_m"], 4),
                fmt(x["velocidade_m_s"], 4),
                fmt(x["aceleracao_m_s2"], 4),
                fmt(x["rumo_graus"], 2),
                fmt(x["curvatura_1_por_m"], 5),
                fmt(x["desvio_lateral_centro_m"], 4),
                fmt(x["deslocamento_roda_esq_m"], 4),
                fmt(x["deslocamento_roda_dir_m"], 4),
                fmt(x["equilibrio_rodas_m"], 4),
                fmt(x["folga_borda_esq_m"], 4),
                fmt(x["folga_borda_dir_m"], 4),
                fmt(x["folga_minima_borda_m"], 4),
                x["fase"],
            ]
        )
    salvar_csv(DADOS / "volta_referencia.csv", cabecalho, linhas)

    # gabarito_marcacao_piso.csv -------------------------------------------
    descricoes_wp = [
        "Início da faixa (sobre a linha de largada)",
        "Meio da haste reta",
        "Entroncamento do laço (início da abertura)",
        "Saída direita do entroncamento",
        "Aproximação direita ao cone",
        "Entrada lateral direita (perto da menor distância ao cone)",
        "Largura máxima direita do laço",
        "Saída lateral direita (após o cone)",
        "Curva superior direita",
        "Aproximação ao topo (direita)",
        "Topo do laço (ponto mais distante atrás do cone)",
        "Aproximação ao topo (esquerda)",
        "Curva superior esquerda",
        "Saída lateral esquerda (após o cone)",
        "Largura máxima esquerda do laço",
        "Entrada lateral esquerda (perto da menor distância ao cone)",
        "Aproximação esquerda ao cone",
        "Entrada esquerda no entroncamento",
        "Retorno ao entroncamento (fecha o laço)",
    ]
    linhas_gab = []
    meia_fita_cm = (LARGURA * 0.5) * 100.0
    raio_cone_cm = RAIO_BASE_CONE * 100.0
    for idx_wp, (wx, _, wz) in enumerate(WAYPOINTS):
        avanco_m = wz - Z_INICIO
        dz_cone_m = wz - CONE[2]
        rad_cone_m = math.hypot(wx - CONE[0], wz - CONE[2])
        folga_borda_cone_cm = rad_cone_m * 100.0 - meia_fita_cm - raio_cone_cm
        linhas_gab.append(
            [
                f"P{idx_wp:02d}",
                fmt(wx, 4),
                fmt(wx * 100.0, 2),
                fmt(wz, 4),
                fmt(wz * 100.0, 2),
                fmt(avanco_m, 4),
                fmt(avanco_m * 100.0, 2),
                fmt(dz_cone_m, 4),
                fmt(dz_cone_m * 100.0, 2),
                fmt(rad_cone_m, 4),
                fmt(rad_cone_m * 100.0, 2),
                fmt(folga_borda_cone_cm, 2),
                descricoes_wp[idx_wp],
            ]
        )
    salvar_csv(
        DADOS / "gabarito_marcacao_piso.csv",
        [
            "ponto",
            "x_m",
            "x_cm",
            "z_desde_cadeira_m",
            "z_desde_cadeira_cm",
            "avanco_desde_largada_m",
            "avanco_desde_largada_cm",
            "z_relativo_cone_m",
            "z_relativo_cone_cm",
            "distancia_centro_cone_m",
            "distancia_centro_cone_cm",
            "folga_borda_interna_ate_base_cone_cm",
            "descricao",
        ],
        linhas_gab,
    )

    # resumo.json ----------------------------------------------------------
    payload = {
        "gerado_em": datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
        "fonte": {
            "geometria": "FaixaGuiaSetup/FaixaGuiaController (Cena_Corredor)",
            "tempos_reais": str(ARQUIVO_PREFS),
            "volta_referencia": "simulada a partir da geometria (perfil de velocidade)",
        },
        "faixa": {
            "comprimento_total_m": r["total"],
            "comprimento_haste_m": r["entroncamento"],
            "comprimento_laco_m": r["laco"],
            "comprimento_percurso_ida_volta_m": r["percurso"],
            "largura_m": LARGURA,
            "altura_m": ALTURA,
            "area_pintada_aprox_m2": r["total"] * LARGURA,
            "amostras": r["n"],
            "bbox_x_m": list(bbox_x),
            "bbox_z_m": list(bbox_z),
            "cone_m": list(CONE),
            "raio_base_cone_m": RAIO_BASE_CONE,
            "distancia_min_cone_m": r["dc_min"],
            "distancia_min_cone_s_m": r["dc_min_s"],
            "distancia_max_cone_m": r["dc_max"],
            "raio_laco_m": {
                "min": r["raio_laco_min"],
                "max": r["raio_laco_max"],
                "medio": r["raio_laco_medio"],
            },
            "giro_total_graus": r["giro_total"],
            "giro_laco_graus": r["giro_laco"],
            "curvatura_maxima_1_por_m": r["curv_max"],
            "raio_minimo_curvatura_m": r["raio_min"],
        },
        "rodas": {
            "bitola_traseira_m": BITOLA,
            "folga_ideal_centro_roda_borda_m": BITOLA / 2 - LARGURA / 2,
            "desvio_ideal_m": 0.0,
            "equilibrio_ideal_m": 0.0,
            "pontuacao_ideal": 100,
        },
        "volta_referencia": {
            "tempo_total_s": ref["tempo_total"],
            "distancia_total_m": ref["distancia_total"],
            "velocidade_media_m_s": ref["v_media"],
            "velocidade_media_km_h": ref["v_media"] * 3.6,
            "velocidade_maxima_m_s": ref["v_max"],
            "aceleracao_maxima_m_s2": ref["a_max"],
            "desaceleracao_maxima_m_s2": ref["a_min"],
            "jerk_rms_m_s3": ref["jerk_rms"],
            "jerk_p95_m_s3": ref["jerk_p95"],
            "jerk_maximo_abs_m_s3": ref["jerk_max_abs"],
            "yaw_rate_rms_graus_s": ref["yaw_rate_rms_graus_s"],
            "yaw_rate_p95_graus_s": ref["yaw_rate_p95_graus_s"],
            "yaw_rate_maximo_graus_s": ref["yaw_rate_max_graus_s"],
            "correcoes_direcao": ref["correcoes_direcao"],
            "correcoes_por_metro": ref["correcoes_por_metro"],
            "tempo_em_movimento_s": ref["tempo_movimento_s"],
            "tempo_baixa_velocidade_s": ref["tempo_baixa_velocidade_s"],
            "tempos_fase_s": ref["tempos_fase"],
            "perfil_velocidade": {
                "v_max_m_s": V_MAX,
                "v_min_m_s": V_MIN,
                "aceleracao_m_s2": A_ACEL,
                "freio_m_s2": A_FREIO,
                "aceleracao_lateral_m_s2": A_LATERAL,
                "taxa_amostragem_hz": TAXA_HZ,
            },
            "pontuacao": 100,
        },
        "corridas_reais": {
            "total_registros": len(corridas),
            "registros_layout_atual": stats_corridas,
            "obs": "O jogo grava apenas o tempo final de cada tentativa; não há telemetria por amostra.",
        },
        "limitacoes": [
            "Os CSVs de geometria e a volta de referência são calculados a partir da cena, não de uma corrida real.",
            "Os tempos reais têm só o valor final; não existe registro de posição/velocidade por frame.",
            "Corridas abaixo de 10 s são anteriores à faixa contínua e não são comparáveis ao percurso de %.2f m." % r["percurso"],
        ],
    }
    (DADOS / "resumo.json").write_text(
        json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
    )


# ---------------------------------------------------------------------------
# Figuras
# ---------------------------------------------------------------------------
def configurar_estilo():
    plt.rcParams.update(
        {
            "figure.dpi": 140,
            "savefig.dpi": 170,
            "font.family": "DejaVu Sans",
            "font.size": 10,
            "axes.titlesize": 12,
            "axes.titleweight": "semibold",
            "axes.labelsize": 10,
            "axes.grid": True,
            "grid.alpha": 0.22,
            "grid.linewidth": 0.7,
            "axes.spines.top": False,
            "axes.spines.right": False,
            "legend.framealpha": 0.92,
            "legend.fontsize": 9,
        }
    )


COR_FAIXA = "#f2c230"
COR_BORDA = "#b8890b"
COR_CENTRO = "#7a5a00"
COR_CONE = "#e07b00"
COR_INICIO = "#1f6fd1"
COR_REF = "#6a4c93"
COR_ATUAL = "#2e9e5b"
COR_ANTIGO = "#9aa0a6"


def sombrear_fases_eixo_s(ax, entroncamento, total):
    ax.axvspan(0, entroncamento, color="#dbeafe", alpha=0.55, lw=0)
    ax.axvspan(entroncamento, total, color="#dcfce7", alpha=0.55, lw=0)


def fig_planta(d, r):
    pts = np.asarray(d["pontos"])
    esq = np.asarray(d["borda_esq"])
    dir_ = np.asarray(d["borda_dir"])
    poligono = np.vstack([esq, dir_[::-1]])

    fig, ax = plt.subplots(figsize=(7.4, 10.6), constrained_layout=True)
    ax.fill(
        poligono[:, 0],
        poligono[:, 1],
        color=COR_FAIXA,
        alpha=0.9,
        edgecolor=COR_BORDA,
        linewidth=1.0,
        zorder=2,
        label="Faixa pintada (14 cm)",
    )
    ax.plot(
        pts[:, 0],
        pts[:, 2],
        color=COR_CENTRO,
        lw=1.0,
        zorder=3,
        label="Centro da faixa (%.2f m)" % r["total"],
    )
    ax.scatter(
        pts[::20, 0],
        pts[::20, 2],
        s=7,
        color=COR_CENTRO,
        zorder=4,
    )

    # Cone e limite de segurança de 1,30 m.
    ax.add_patch(Circle((CONE[0], CONE[2]), RAIO_BASE_CONE, color=COR_CONE, zorder=6))
    ax.add_patch(
        Circle(
            (CONE[0], CONE[2]),
            1.30,
            fill=False,
            ls="--",
            ec=COR_CONE,
            lw=1.1,
            zorder=5,
        )
    )
    ax.annotate(
        "Cone\n(0; 6,00)",
        xy=(CONE[0], CONE[2]),
        xytext=(0.55, 6.75),
        fontsize=9,
        color="#8a4b00",
        arrowprops=dict(arrowstyle="-", color=COR_CONE, lw=1.0),
        zorder=7,
    )
    ax.annotate(
        f"limite de 1,30 m\n(menor distância: {r['dc_min']:.3f} m)".replace(".", ","),
        xy=(-1.12, 5.10),
        xytext=(-2.95, 4.45),
        fontsize=8,
        color="#8a4b00",
        arrowprops=dict(arrowstyle="->", color=COR_CONE, lw=1.0),
        zorder=7,
    )

    # Partida/chegada.
    ax.plot([-0.45, 0.45], [Z_INICIO, Z_INICIO], color=COR_INICIO, lw=4, solid_capstyle="butt", zorder=6)
    ax.annotate(
        "Partida / chegada\nz = 1,00",
        xy=(0.45, Z_INICIO),
        xytext=(0.95, 1.25),
        fontsize=9,
        color=COR_INICIO,
        arrowprops=dict(arrowstyle="-", color=COR_INICIO, lw=1.0),
        zorder=7,
    )

    # Entroncamento.
    z_ent = WAYPOINTS[2][2]
    ax.annotate(
        f"Entroncamento\nz = {z_ent:.2f}".replace(".", ","),
        xy=(0, z_ent),
        xytext=(0.75, 2.85),
        fontsize=9,
        color="#374151",
        arrowprops=dict(arrowstyle="-", color="#374151", lw=1.0),
        zorder=7,
    )

    # Paredes do corredor.
    for wx in (-PAREDE_X, PAREDE_X):
        ax.axvline(wx, color="#6b7280", ls=(0, (6, 3)), lw=1.2, zorder=1)
    ax.text(-PAREDE_X + 0.08, 0.15, "parede x = -3,05", rotation=90, fontsize=8, color="#4b5563")
    ax.text(PAREDE_X - 0.08, 0.15, "parede x = +3,05", rotation=90, fontsize=8, color="#4b5563", ha="right")

    # Setas de sentido em alguns pontos.
    for i in (12, 60, 110, 160, 220, 280, 330):
        j = min(i + 8, d["n"] - 1)
        ax.annotate(
            "",
            xy=(pts[j, 0], pts[j, 2]),
            xytext=(pts[i, 0], pts[i, 2]),
            arrowprops=dict(arrowstyle="-|>", color="#8a5a00", lw=1.2, mutation_scale=11),
            zorder=8,
        )

    ax.set_aspect("equal")
    ax.set_xlim(-3.3, 3.3)
    ax.set_ylim(-0.2, 8.65)
    ax.set_xlabel("x (m)")
    ax.set_ylabel("z (m) — sentido de marcha")
    ax.set_title("Planta da faixa guia contínua — “pirulito” em volta do cone")
    ax.legend(loc="upper left", framealpha=0.95)
    ax.text(
        0.99,
        0.012,
        (
            f"comprimento pintado: {r['total']:.2f} m\n"
            f"percurso ida + volta: {r['percurso']:.2f} m\n"
            f"haste: {r['entroncamento']:.2f} m | laço: {r['laco']:.2f} m\n"
            f"largura: {LARGURA:.2f} m"
        ).replace(".", ","),
        transform=ax.transAxes,
        ha="right",
        va="bottom",
        fontsize=8.5,
        linespacing=1.45,
        bbox=dict(boxstyle="round,pad=0.45", fc="white", ec="#d1d5db", alpha=0.95),
        zorder=9,
    )
    fig.savefig(FIGURAS / "01_planta_faixa.png", bbox_inches="tight")
    plt.close(fig)


def fig_perfil(d, r):
    s = np.asarray(d["s"])
    rumo = np.degrees(np.unwrap(np.asarray(d["rumo"], dtype=float)))
    rumo = rumo - rumo[0]

    # Curvatura suavizada só para visualização.
    k = np.asarray(d["curv"], dtype=float)
    k_suave = media_movel(k, 7)

    fig, axes = plt.subplots(2, 1, figsize=(10.2, 7.4), sharex=True, constrained_layout=True)

    ax = axes[0]
    sombrear_fases_eixo_s(ax, r["entroncamento"], r["total"])
    ax.plot(s, rumo, color=COR_REF, lw=1.8)
    ax.axvline(r["entroncamento"], color="#6b7280", ls="--", lw=1.0)
    ax.set_ylabel("Rumo acumulado (°)")
    ax.set_title("Rumo e curvatura ao longo do centro da faixa")
    ax.text(
        0.012,
        0.96,
        "Haste",
        transform=ax.get_xaxis_transform(),
        fontsize=8.5,
        color="#1e40af",
        va="top",
    )
    ax.text(
        r["entroncamento"] + 0.1,
        0.96,
        "Laço em volta do cone",
        transform=ax.get_xaxis_transform(),
        fontsize=8.5,
        color="#166534",
        va="top",
    )
    ax.annotate(
        f"giro total absoluto: {r['giro_total']:.1f}°\nno laço: {r['giro_laco']:.1f}°",
        xy=(0.985, 0.06),
        xycoords="axes fraction",
        ha="right",
        va="bottom",
        fontsize=8.5,
        bbox=dict(boxstyle="round,pad=0.35", fc="white", ec="#d1d5db", alpha=0.95),
    )

    ax = axes[1]
    sombrear_fases_eixo_s(ax, r["entroncamento"], r["total"])
    ax.plot(s, k_suave, color="#b45309", lw=1.5)
    ax.axhline(0, color="#6b7280", lw=0.8)
    ax.axvline(r["entroncamento"], color="#6b7280", ls="--", lw=1.0)
    ax.set_ylim(-2.0, 2.0)
    ax.set_ylabel("Curvatura (1/m)")
    ax.set_xlabel("Distância ao longo da faixa (m)")
    ax.text(
        0.985,
        0.06,
        "positivo = curva para a direita\npicos nos entroncamentos são descontinuidades do traçado",
        transform=ax.transAxes,
        ha="right",
        va="bottom",
        fontsize=8,
        color="#4b5563",
    )
    fig.savefig(FIGURAS / "02_perfil_distancia.png", bbox_inches="tight")
    plt.close(fig)


def fig_distancia_cone(d, r):
    s = np.asarray(d["s"])
    dc = np.asarray(d["dist_cone"])
    fig, ax = plt.subplots(figsize=(10.2, 5.2), constrained_layout=True)
    sombrear_fases_eixo_s(ax, r["entroncamento"], r["total"])
    ax.plot(s, dc, color="#0f766e", lw=2.0)
    ax.axhline(r["dc_min"], color=COR_CONE, ls="--", lw=1.0)
    ax.axhline(1.30, color="#b91c1c", ls=":", lw=1.2)
    ax.scatter([r["dc_min_s"]], [r["dc_min"]], color=COR_CONE, s=45, zorder=5)
    ax.annotate(
        f"mais próximo: {r['dc_min']:.3f} m\nem s = {r['dc_min_s']:.2f} m",
        xy=(r["dc_min_s"], r["dc_min"]),
        xytext=(r["dc_min_s"] + 1.4, r["dc_min"] + 0.35),
        fontsize=9,
        color="#8a4b00",
        arrowprops=dict(arrowstyle="->", color=COR_CONE, lw=1.0),
        bbox=dict(boxstyle="round,pad=0.3", fc="white", ec="#f3d19b", alpha=0.95),
    )
    ax.text(
        r["total"] - 0.1,
        1.30,
        "limite 1,30 m",
        ha="right",
        va="bottom",
        fontsize=8.5,
        color="#b91c1c",
    )
    ax.set_xlim(0, r["total"])
    ax.set_ylim(1.0, max(dc) + 0.45)
    ax.set_xlabel("Distância ao longo da faixa (m)")
    ax.set_ylabel("Distância ao centro do cone (m)")
    ax.set_title("Distância do centro da faixa ao cone (raio de base 0,24 m)")
    ax.text(
        0.012,
        0.94,
        f"folga livre até a base do cone no ponto mais próximo: {r['dc_min'] - RAIO_BASE_CONE:.3f} m",
        transform=ax.transAxes,
        fontsize=8.5,
        va="top",
        color="#374151",
    )
    fig.savefig(FIGURAS / "03_distancia_cone.png", bbox_inches="tight")
    plt.close(fig)


def fig_referencia(ref):
    t = np.asarray([x["tempo_s"] for x in ref["linhas"]])
    v = np.asarray([x["velocidade_m_s"] for x in ref["linhas"]])
    a = np.asarray([x["aceleracao_m_s2"] for x in ref["linhas"]])
    dist = np.asarray([x["distancia_m"] for x in ref["linhas"]])

    t_haste = ref["limites_fase"][FASES[0]][1]
    t_laco_fim = ref["limites_fase"][FASES[2]][0]
    total = ref["tempo_total"]

    fig, axes = plt.subplots(3, 1, figsize=(10.4, 9.0), sharex=True, constrained_layout=True)
    for ax in axes:
        ax.axvspan(0, t_haste, color="#dbeafe", alpha=0.55, lw=0)
        ax.axvspan(t_haste, t_laco_fim, color="#dcfce7", alpha=0.55, lw=0)
        ax.axvspan(t_laco_fim, total, color="#fef3c7", alpha=0.55, lw=0)

    ax = axes[0]
    ax.plot(t, v, color=COR_REF, lw=2.0, label="velocidade")
    ax.axhline(ref["v_media"], color="#6b7280", ls="--", lw=1.0, label=f"média {ref['v_media']:.2f} m/s")
    imax = int(np.argmax(v))
    ax.scatter([t[imax]], [v[imax]], color=COR_CONE, s=40, zorder=5)
    ax.annotate(
        f"máx. {v[imax]:.2f} m/s",
        xy=(t[imax], v[imax]),
        xytext=(t[imax] + 0.35, v[imax] - 0.28),
        fontsize=8.5,
        arrowprops=dict(arrowstyle="->", color=COR_CONE, lw=1.0),
    )
    ax.set_ylabel("Velocidade (m/s)")
    ax.set_title("Volta de referência simulada — tempo, velocidade e aceleração")
    ax.legend(loc="lower right")
    ax.text(0.012, 0.95, "Haste (ida)", transform=ax.get_xaxis_transform(), fontsize=8, color="#1e40af", va="top")
    ax.text(t_haste + 0.1, 0.95, "Laço", transform=ax.get_xaxis_transform(), fontsize=8, color="#166534", va="top")
    ax.text(t_laco_fim + 0.1, 0.95, "Haste (volta)", transform=ax.get_xaxis_transform(), fontsize=8, color="#92400e", va="top")

    ax = axes[1]
    ax.plot(t, a, color="#b45309", lw=1.6)
    ax.axhline(0, color="#6b7280", lw=0.8)
    ax.set_ylabel("Aceleração (m/s²)")
    ax.text(
        0.985,
        0.08,
        f"máx. +{ref['a_max']:.2f} m/s²   |   máx. -{abs(ref['a_min']):.2f} m/s²",
        transform=ax.transAxes,
        ha="right",
        va="bottom",
        fontsize=8.5,
        color="#4b5563",
    )

    ax = axes[2]
    ax.plot(t, dist, color="#0f766e", lw=2.0)
    ax.axhline(ref["distancia_total"], color="#6b7280", ls=":", lw=1.0)
    ax.set_ylabel("Distância (m)")
    ax.set_xlabel("Tempo (s)")
    ax.text(
        0.012,
        0.08,
        f"tempo total: {ref['tempo_total']:.2f} s\n"
        f"haste ida: {ref['tempos_fase'][FASES[0]]:.2f} s | "
        f"laço: {ref['tempos_fase'][FASES[1]]:.2f} s | "
        f"volta: {ref['tempos_fase'][FASES[2]]:.2f} s",
        transform=ax.transAxes,
        fontsize=8.5,
        va="bottom",
        bbox=dict(boxstyle="round,pad=0.35", fc="white", ec="#d1d5db", alpha=0.95),
    )
    fig.savefig(FIGURAS / "04_volta_referencia.png", bbox_inches="tight")
    plt.close(fig)


def fig_corridas(corridas, stats, tempo_ref):
    if not corridas:
        return
    rotulos = []
    for x in corridas:
        data = x["data"]
        try:
            dt = datetime.strptime(data, "%Y-%m-%d %H:%M:%S")
            rotulos.append(dt.strftime("%d/%m\n%H:%M"))
        except ValueError:
            rotulos.append(data)
    tempos = [x["tempo_s"] for x in corridas]
    atual = [x["layout_provavel"].startswith("atual") for x in corridas]
    cores = [COR_ATUAL if a else COR_ANTIGO for a in atual]

    fig, axes = plt.subplots(
        2, 1, figsize=(10.4, 7.4), sharex=True,
        gridspec_kw={"height_ratios": [2.1, 1.0]}, constrained_layout=True,
    )
    ax = axes[0]
    barras = ax.bar(range(len(corridas)), tempos, color=cores, width=0.62, zorder=3)
    ax.axhline(tempo_ref, color=COR_REF, ls="--", lw=1.4, label=f"referência simulada: {tempo_ref:.2f} s")
    for i, (barra, valor) in enumerate(zip(barras, tempos)):
        ax.text(barra.get_x() + barra.get_width() / 2, valor + 0.22, f"{valor:.2f}", ha="center", va="bottom", fontsize=8.5)
    ax.set_ylabel("Tempo (s)")
    ax.set_ylim(0, max(tempos) + 2.2)
    ax.set_title("Tempos reais registrados e velocidade média no percurso atual")
    ax.legend(loc="upper left")
    if stats:
        ax.text(
            0.985,
            0.95,
            f"layout atual: n={stats['n']}\nmédia {stats['media_s']:.2f} s | "
            f"melhor {stats['min_s']:.2f} s\ndesvio-padrão {stats['desvio_padrao_s']:.2f} s",
            transform=ax.transAxes,
            ha="right",
            va="top",
            fontsize=8.5,
            bbox=dict(boxstyle="round,pad=0.35", fc="white", ec="#d1d5db", alpha=0.95),
        )

    ax = axes[1]
    idx = [i for i, a in enumerate(atual) if a]
    vel = [corridas[i]["velocidade_media_km_h"] for i in idx]
    ax.bar(idx, vel, color=COR_ATUAL, width=0.62, zorder=3)
    for i, valor in zip(idx, vel):
        ax.text(i, valor + 0.08, f"{valor:.2f}", ha="center", va="bottom", fontsize=8.5)
    ax.set_ylabel("Vel. média (km/h)")
    ax.set_xlabel("Tentativa (data e hora)")
    ax.set_xticks(range(len(corridas)))
    ax.set_xticklabels(rotulos, fontsize=8)
    ax.set_ylim(0, max(vel) * 1.35 if vel else 1)
    ax.text(
        0.012,
        0.92,
        "barras cinzas = corridas anteriores à faixa contínua (rota menor, não comparáveis)",
        transform=ax.transAxes,
        fontsize=8,
        va="top",
        color="#4b5563",
    )
    fig.savefig(FIGURAS / "05_corridas_registradas.png", bbox_inches="tight")
    plt.close(fig)


def fig_secao_transversal():
    fig, ax = plt.subplots(figsize=(9.2, 5.0), constrained_layout=True)
    meia_faixa = LARGURA / 2
    meia_bitola = BITOLA / 2

    ax.add_patch(
        Rectangle(
            (-meia_faixa, -0.38),
            LARGURA,
            0.76,
            facecolor=COR_FAIXA,
            edgecolor=COR_BORDA,
            lw=1.2,
            zorder=2,
            label="faixa guia (0,14 m)",
        )
    )
    for lado, nome in ((-1, "roda traseira\nesquerda"), (1, "roda traseira\ndireita")):
        ax.add_patch(
            Rectangle(
                (lado * meia_bitola - 0.05, -0.13),
                0.10,
                0.26,
                facecolor="#374151",
                edgecolor="#111827",
                lw=1.0,
                zorder=4,
            )
        )
        ax.text(
            lado * meia_bitola,
            -0.19,
            nome,
            ha="center",
            va="top",
            fontsize=8.5,
            color="#374151",
        )

    # Cotas.
    ax.annotate(
        "",
        xy=(-meia_bitola, 0.28),
        xytext=(meia_bitola, 0.28),
        arrowprops=dict(arrowstyle="<->", color="#111827", lw=1.2),
    )
    ax.text(0, 0.315, "bitola 0,55 m", ha="center", va="bottom", fontsize=9)
    for lado in (-1, 1):
        ax.annotate(
            "",
            xy=(lado * meia_bitola, 0.13),
            xytext=(0, 0.13),
            arrowprops=dict(arrowstyle="<->", color="#1f6fd1", lw=1.1),
        )
        ax.text(
            lado * meia_bitola / 2,
            0.155,
            "0,275 m",
            ha="center",
            va="bottom",
            fontsize=8.5,
            color="#1f6fd1",
        )
    ax.annotate(
        "",
        xy=(-meia_faixa, -0.30),
        xytext=(meia_faixa, -0.30),
        arrowprops=dict(arrowstyle="<->", color="#8a6400", lw=1.1),
    )
    ax.text(0, -0.345, "0,14 m", ha="center", va="top", fontsize=8.5, color="#8a6400")

    ax.set_xlim(-0.42, 0.42)
    ax.set_ylim(-0.52, 0.46)
    ax.set_aspect("equal")
    ax.set_xlabel("x lateral (m)")
    ax.set_ylabel("z (sentido de marcha)")
    ax.set_title("Seção transversal ideal: faixa centrada entre as rodas traseiras")
    ax.text(
        0.5,
        0.02,
        "faixa centrada → desvio = 0 | equilíbrio = 0 | folga de cada roda até a borda = 0,205 m | nota 100",
        transform=ax.transAxes,
        ha="center",
        va="bottom",
        fontsize=8.7,
        bbox=dict(boxstyle="round,pad=0.4", fc="white", ec="#d1d5db", alpha=0.95),
    )
    ax.legend(loc="upper right")
    fig.savefig(FIGURAS / "06_secao_transversal.png", bbox_inches="tight")
    plt.close(fig)


def fig_gabarito_real(d, r):
    pts = np.asarray(d["pontos"])
    esq = np.asarray(d["borda_esq"])
    dir_ = np.asarray(d["borda_dir"])
    poligono = np.vstack([esq, dir_[::-1]])

    fig = plt.figure(figsize=(18.0, 11.8), constrained_layout=True)
    gs = fig.add_gridspec(1, 2, width_ratios=[1.15, 1.0])

    # =========================================================================
    # Painel esquerdo: Planta técnica cotada em metros (m) e centímetros (cm)
    # =========================================================================
    ax = fig.add_subplot(gs[0, 0])

    # Paredes do corredor.
    for wx in (-PAREDE_X, PAREDE_X):
        ax.axvline(wx, color="#4b5563", ls=(0, (6, 3)), lw=1.4, zorder=1)
    ax.text(
        -PAREDE_X + 0.07,
        7.15,
        "Parede esq.: x = -3,05 m (-305 cm)",
        rotation=90,
        fontsize=8.0,
        color="#374151",
        va="center",
    )
    ax.text(
        PAREDE_X - 0.07,
        7.15,
        "Parede dir.: x = +3,05 m (+305 cm)",
        rotation=90,
        fontsize=8.0,
        color="#374151",
        va="center",
        ha="right",
    )

    # Cota de largura do corredor no topo.
    z_cota_corr = 8.32
    ax.annotate(
        "",
        xy=(-PAREDE_X, z_cota_corr),
        xytext=(PAREDE_X, z_cota_corr),
        arrowprops=dict(arrowstyle="<->", color="#1f2937", lw=1.3),
        zorder=8,
    )
    ax.text(
        0.0,
        z_cota_corr + 0.07,
        "Largura entre paredes: 6,10 m (610 cm)  |  Piso: 6,00 m (600 cm)",
        ha="center",
        va="bottom",
        fontsize=8.8,
        fontweight="semibold",
        color="#1f2937",
        bbox=dict(boxstyle="round,pad=0.22", fc="white", ec="#d1d5db", alpha=0.95),
        zorder=9,
    )

    # Cadeira C400 na origem (0, 0) e rodas traseiras.
    meia_bitola = BITOLA * 0.5
    ax.scatter([0.0], [0.0], color="#111827", s=38, zorder=7)
    for lado in (-1, 1):
        ax.add_patch(
            Rectangle(
                (lado * meia_bitola - 0.04, -0.14),
                0.08,
                0.28,
                facecolor="#374151",
                edgecolor="#111827",
                lw=1.0,
                zorder=6,
            )
        )
    ax.annotate(
        "",
        xy=(-meia_bitola, -0.24),
        xytext=(meia_bitola, -0.24),
        arrowprops=dict(arrowstyle="<->", color="#111827", lw=1.1),
        zorder=7,
    )
    ax.text(
        0.0,
        -0.30,
        "Cadeira (0; 0)\nBitola: 0,55 m (55,0 cm) [±27,5 cm]",
        ha="center",
        va="top",
        fontsize=7.8,
        color="#111827",
        bbox=dict(boxstyle="round,pad=0.18", fc="white", ec="#d1d5db", alpha=0.95),
        zorder=8,
    )

    # Faixa branca de largada/chegada em z = 1,00 m (5,60 m x 0,22 m).
    ax.add_patch(
        Rectangle(
            (-2.80, Z_INICIO - 0.11),
            5.60,
            0.22,
            facecolor="#eff6ff",
            edgecolor=COR_INICIO,
            lw=1.5,
            ls="-",
            alpha=0.85,
            zorder=2,
        )
    )
    ax.text(
        2.75,
        Z_INICIO + 0.15,
        "Faixa branca largada/chegada\nz = 1,00 m (100 cm)\n5,60 m (560 cm) × 0,22 m (22 cm)",
        ha="right",
        va="bottom",
        fontsize=8.0,
        color=COR_INICIO,
        bbox=dict(boxstyle="round,pad=0.25", fc="white", ec="#93c5fd", alpha=0.95),
        zorder=8,
    )

    # Faixa guia contínua amarela (largura 0,14 m / 14 cm).
    ax.fill(
        poligono[:, 0],
        poligono[:, 1],
        color=COR_FAIXA,
        alpha=0.92,
        edgecolor=COR_BORDA,
        linewidth=1.1,
        zorder=3,
        label="Faixa guia amarela: larg. 0,14 m (14 cm)",
    )
    ax.plot(
        pts[:, 0],
        pts[:, 2],
        color=COR_CENTRO,
        lw=1.2,
        zorder=4,
        label=f"Eixo central: {r['total']:.3f} m ({r['total']*100:.1f} cm)".replace(".", ","),
    )

    # Pontos de controle numerados no desenho (P0..P17).
    desloc_rotulo = {
        0: (0.14, -0.02, "left"),
        1: (0.14, 0.00, "left"),
        2: (0.16, -0.05, "left"),
        3: (0.14, -0.04, "left"),
        4: (0.14, -0.04, "left"),
        5: (0.14, -0.02, "left"),
        6: (0.14, 0.00, "left"),
        7: (0.14, 0.04, "left"),
        8: (0.12, 0.08, "left"),
        9: (0.06, 0.13, "left"),
        10: (0.00, 0.15, "center"),
        11: (-0.06, 0.13, "right"),
        12: (-0.12, 0.08, "right"),
        13: (-0.14, 0.04, "right"),
        14: (-0.14, 0.00, "right"),
        15: (-0.14, -0.02, "right"),
        16: (-0.14, -0.04, "right"),
        17: (-0.14, -0.04, "right"),
    }
    for idx_wp in range(len(WAYPOINTS) - 1):
        wx, _, wz = WAYPOINTS[idx_wp]
        ax.scatter([wx], [wz], color="#7c2d12", s=26, zorder=7)
        dx, dz, ha_align = desloc_rotulo.get(idx_wp, (0.12, 0.0, "left"))
        rot = "P2/P18" if idx_wp == 2 else f"P{idx_wp}"
        ax.text(
            wx + dx,
            wz + dz,
            rot,
            fontsize=7.6,
            fontweight="semibold",
            color="#7c2d12",
            ha=ha_align,
            va="center",
            zorder=8,
        )

    # Cone em (0; 6,00 m / 600 cm) + círculo de menor distância.
    ax.add_patch(
        Circle(
            (CONE[0], CONE[2]),
            RAIO_BASE_CONE,
            facecolor=COR_CONE,
            edgecolor="#7c2d12",
            lw=1.2,
            zorder=7,
            label="Cone: r = 0,24 m (24 cm) | Ø 0,48 m (48 cm)",
        )
    )
    ax.add_patch(
        Circle(
            (CONE[0], CONE[2]),
            r["dc_min"],
            fill=False,
            ls=":",
            ec="#b45309",
            lw=1.1,
            zorder=5,
        )
    )
    ax.text(
        0.0,
        CONE[2] - 0.36,
        "Cone (0; 6,00 m / 600 cm)\nbase Ø 0,48 m (48 cm) | r = 24 cm",
        ha="center",
        va="top",
        fontsize=8.0,
        fontweight="semibold",
        color="#7c2d12",
        bbox=dict(boxstyle="round,pad=0.22", fc="white", ec="#fed7aa", alpha=0.95),
        zorder=8,
    )

    # Cota radial direita no ponto de largura máxima P6 (z = 6,172 m).
    z_p6 = WAYPOINTS[6][2]
    x_p6 = WAYPOINTS[6][0]
    ax.plot([0.0, x_p6], [z_p6, z_p6], color="#0f766e", ls="--", lw=0.9, zorder=5)
    ax.annotate(
        "",
        xy=(0.0, z_p6),
        xytext=(x_p6, z_p6),
        arrowprops=dict(arrowstyle="<->", color="#0f766e", lw=1.2),
        zorder=8,
    )
    ax.text(
        x_p6 * 0.5,
        z_p6 + 0.10,
        f"{x_p6:.3f} m ({x_p6*100:.1f} cm)".replace(".", ","),
        ha="center",
        va="bottom",
        fontsize=8.0,
        fontweight="semibold",
        color="#0f766e",
        bbox=dict(boxstyle="round,pad=0.18", fc="white", ec="#99f6e4", alpha=0.95),
        zorder=9,
    )

    # Cota da folga livre mínima (base do cone até borda interna da faixa).
    folga_livre_m = r["dc_min"] - RAIO_BASE_CONE - LARGURA * 0.5
    ang_min = math.atan2(
        pts[r["dc_min_idx"], 2] - CONE[2], pts[r["dc_min_idx"], 0] - CONE[0]
    )
    x_base = CONE[0] - RAIO_BASE_CONE * math.cos(ang_min)
    z_base = CONE[2] + RAIO_BASE_CONE * math.sin(ang_min)
    x_borda_int = CONE[0] - (r["dc_min"] - LARGURA * 0.5) * math.cos(ang_min)
    z_borda_int = CONE[2] + (r["dc_min"] - LARGURA * 0.5) * math.sin(ang_min)
    ax.annotate(
        "",
        xy=(x_base, z_base),
        xytext=(x_borda_int, z_borda_int),
        arrowprops=dict(arrowstyle="<->", color="#b91c1c", lw=1.3),
        zorder=8,
    )
    ax.text(
        -0.62,
        5.22,
        (
            f"Folga livre mín.:\n{folga_livre_m:.3f} m ({folga_livre_m*100:.1f} cm)\n"
            f"[centro-cone: {r['dc_min']:.3f} m / {r['dc_min']*100:.1f} cm]"
        ).replace(".", ","),
        ha="center",
        va="top",
        fontsize=7.7,
        color="#991b1b",
        bbox=dict(boxstyle="round,pad=0.22", fc="white", ec="#fecaca", alpha=0.95),
        zorder=9,
    )

    # Cota de largura máxima externa do laço (abaixo do topo).
    z_cota_laco = 6.60
    ax.annotate(
        "",
        xy=(-x_p6, z_cota_laco),
        xytext=(x_p6, z_cota_laco),
        arrowprops=dict(arrowstyle="<->", color="#1d4ed8", lw=1.1),
        zorder=7,
    )
    ax.text(
        0.0,
        z_cota_laco + 0.08,
        (
            f"Abertura máx. centro a centro: {2*x_p6:.3f} m ({2*x_p6*100:.1f} cm)\n"
            f"Borda externa a externa: {2*x_p6 + LARGURA:.3f} m ({(2*x_p6 + LARGURA)*100:.1f} cm)"
        ).replace(".", ","),
        ha="center",
        va="bottom",
        fontsize=7.8,
        color="#1e40af",
        bbox=dict(boxstyle="round,pad=0.2", fc="white", ec="#bfdbfe", alpha=0.95),
        zorder=8,
    )

    # Cadeia de cotas verticais (eixo Z) à esquerda: x = -2,15 m e x = -2,75 m.
    z_ent = WAYPOINTS[2][2]
    z_topo = WAYPOINTS[10][2]
    x_cota1 = -2.05
    for z_ref in (0.0, Z_INICIO, z_ent, CONE[2], z_topo):
        ax.plot([x_cota1 - 0.08, 0.0], [z_ref, z_ref], color="#9ca3af", ls=":", lw=0.8, zorder=1)

    trechos_z = [
        (0.0, Z_INICIO, "1,000 m\n(100,0 cm)"),
        (Z_INICIO, z_ent, f"{z_ent - Z_INICIO:.3f} m\n({(z_ent - Z_INICIO)*100:.1f} cm)".replace(".", ",")),
        (z_ent, CONE[2], f"{CONE[2] - z_ent:.3f} m\n({(CONE[2] - z_ent)*100:.1f} cm)".replace(".", ",")),
        (CONE[2], z_topo, f"{z_topo - CONE[2]:.3f} m\n({(z_topo - CONE[2])*100:.1f} cm)".replace(".", ",")),
    ]
    for z0, z1, txt in trechos_z:
        ax.annotate(
            "",
            xy=(x_cota1, z0),
            xytext=(x_cota1, z1),
            arrowprops=dict(arrowstyle="<->", color="#374151", lw=1.15),
            zorder=7,
        )
        ax.text(
            x_cota1 - 0.06,
            0.5 * (z0 + z1),
            txt,
            ha="right",
            va="center",
            fontsize=7.8,
            color="#1f2937",
            bbox=dict(boxstyle="round,pad=0.16", fc="white", ec="#e5e7eb", alpha=0.94),
            zorder=8,
        )

    # Cota acumulada na direita: Largada (z=1,00) -> Cone (z=6,00) e Largada -> Topo (z=7,763).
    x_cota2 = 1.92
    for z_ref in (Z_INICIO, CONE[2], z_topo):
        ax.plot([0.0, x_cota2 + 0.08], [z_ref, z_ref], color="#9ca3af", ls=":", lw=0.8, zorder=1)
    ax.annotate(
        "",
        xy=(x_cota2, Z_INICIO),
        xytext=(x_cota2, CONE[2]),
        arrowprops=dict(arrowstyle="<->", color="#9a3412", lw=1.2),
        zorder=7,
    )
    ax.text(
        x_cota2 + 0.06,
        0.5 * (Z_INICIO + CONE[2]),
        "Largada → Cone:\n5,000 m (500,0 cm)\n[Cadeira → Cone:\n6,000 m / 600,0 cm]",
        ha="left",
        va="center",
        fontsize=7.8,
        color="#9a3412",
        bbox=dict(boxstyle="round,pad=0.2", fc="white", ec="#fed7aa", alpha=0.95),
        zorder=8,
    )

    ax.set_aspect("equal")
    ax.set_xlim(-3.32, 3.32)
    ax.set_ylim(-0.65, 8.65)
    ax.set_xlabel("X lateral em metros (m)")
    ax.set_ylabel("Z longitudinal em metros (m) — origem z = 0 na cadeira")
    ax.set_title("Planta Técnica Cotada (m e cm) — Setup Completo no Piso")

    # Eixos secundários em centímetros (cm) no topo e na direita.
    sec_x = ax.secondary_xaxis("top", functions=(lambda m: m * 100.0, lambda cm: cm / 100.0))
    sec_x.set_xlabel("X lateral em centímetros (cm)")
    sec_y = ax.secondary_yaxis("right", functions=(lambda m: m * 100.0, lambda cm: cm / 100.0))
    sec_y.set_ylabel("Z longitudinal em centímetros (cm)")

    ax.legend(loc="lower right", bbox_to_anchor=(0.95, 0.16), fontsize=7.8, framealpha=0.95)

    # =========================================================================
    # Coluna direita: Resumo de especificações + Tabela de pontos P00..P18
    # =========================================================================
    gs_dir = gs[0, 1].subgridspec(2, 1, height_ratios=[0.92, 1.38])

    # --- Painel superior direito: Especificações completas em m e cm ---
    ax_info = fig.add_subplot(gs_dir[0, 0])
    ax_info.axis("off")
    ax_info.set_title(
        "Medidas Exatas dos Elementos do Setup (em metros e centímetros)",
        fontsize=11.5,
        fontweight="semibold",
        pad=6,
    )

    linhas_spec = [
        ["Elemento / Medida", "Em metros (m)", "Em centímetros (cm)", "Referência para montagem física"],
        ["Corredor (paredes / piso)", "6,100 m / 6,000 m", "610,0 cm / 600,0 cm", "Paredes x = ±3,05 m (±305 cm) | comp. 15 m (1500 cm)"],
        ["Cadeira C400 e bitola", "x = 0,000 | z = 0,000", "x = 0,0 cm | z = 0,0 cm", "Bitola traseira: 0,550 m (55,0 cm) → rodas x = ±27,5 cm"],
        ["Faixa branca (largada)", "z = 1,000 m", "z = 100,0 cm", "Comp. 5,60 m (560 cm) [x = ±280 cm] × larg. 22,0 cm"],
        ["Cone laranja (centro/base)", "x = 0,000 | z = 6,000 m", "x = 0,0 cm | z = 600,0 cm", "5,00 m (500 cm) após largada | Base Ø 48 cm (r = 24 cm)"],
        ["Faixa guia amarela (fita)", "0,140 m", "14,0 cm", "±7,0 cm do eixo central | folga roda-borda = 20,5 cm"],
        ["Haste reta (P0 → P2)", "2,595 m", "259,5 cm", "De z = 1,000 m (100 cm) até P2 em z = 3,592 m (359,2 cm)"],
        ["Entroncamento (P2) → cone", "2,408 m", "240,8 cm", "De z = 3,592 m (359,2 cm) até o cone em z = 6,000 m (600 cm)"],
        ["Abertura máx. laço (P6/P14)", "±1,333 m (2,666 m)", "±133,3 cm (266,6 cm)", "Em z = 6,172 m (617,2 cm) | borda ext.-ext. = 280,6 cm"],
        ["Topo do laço (P10)", "z = 7,763 m (+1,763 m)", "z = 776,3 cm (+176,3 cm)", "Borda ext. z = 7,833 m (783,3 cm) | int. = 769,3 cm"],
        ["Menor distância ao cone", "1,329 m (centro)", "132,9 cm (centro)", "Folga livre base do cone → borda interna = 1,019 m (101,9 cm)"],
        ["Comprimento da faixa", "13,263 m (pintada)", "1326,3 cm (pintada)", "Laço: 10,668 m (1066,8 cm) | Ida+volta: 15,858 m (1585,8 cm)"],
    ]

    tab_spec = ax_info.table(
        cellText=linhas_spec[1:],
        colLabels=linhas_spec[0],
        loc="center",
        cellLoc="left",
        colWidths=[0.20, 0.17, 0.18, 0.45],
    )
    tab_spec.auto_set_font_size(False)
    tab_spec.set_fontsize(7.2)
    tab_spec.scale(1.0, 1.28)
    for (row, col), cell in tab_spec.get_celld().items():
        cell.set_edgecolor("#d1d5db")
        if row == 0:
            cell.set_facecolor("#1f2937")
            cell.get_text().set_color("white")
            cell.get_text().set_weight("bold")
        elif row % 2 == 1:
            cell.set_facecolor("#f9fafb")
        else:
            cell.set_facecolor("#ffffff")

    # --- Painel inferior direito: Tabela de marcação dos waypoints P0..P18 ---
    ax_tab = fig.add_subplot(gs_dir[1, 0])
    ax_tab.axis("off")
    ax_tab.set_title(
        "Gabarito de Marcação no Piso — Coordenadas Exatas do Eixo Central da Faixa (P00 a P18)",
        fontsize=11.2,
        fontweight="semibold",
        pad=6,
    )

    cab_wp = [
        "Ponto",
        "X lateral\n(m  |  cm)",
        "Z desde Cadeira\n(m  |  cm)",
        "Avanço Largada\n(m  |  cm)",
        "Z rel. ao Cone\n(m  |  cm)",
        "Dist. Centro Cone\n(m  |  cm)",
        "Folga Borda\n(cm)",
    ]
    linhas_wp = []
    meia_fita_cm = (LARGURA * 0.5) * 100.0
    raio_cone_cm = RAIO_BASE_CONE * 100.0
    for idx_wp, (wx, _, wz) in enumerate(WAYPOINTS):
        av_m = wz - Z_INICIO
        dz_m = wz - CONE[2]
        rc_m = math.hypot(wx - CONE[0], wz - CONE[2])
        folga_cm = rc_m * 100.0 - meia_fita_cm - raio_cone_cm
        linhas_wp.append(
            [
                f"P{idx_wp:02d}",
                f"{wx:+.3f} m | {wx*100:+.1f} cm".replace(".", ","),
                f"{wz:.3f} m | {wz*100:.1f} cm".replace(".", ","),
                f"{av_m:.3f} m | {av_m*100:.1f} cm".replace(".", ","),
                f"{dz_m:+.3f} m | {dz_m*100:+.1f} cm".replace(".", ","),
                f"{rc_m:.3f} m | {rc_m*100:.1f} cm".replace(".", ","),
                f"{folga_cm:.1f} cm".replace(".", ","),
            ]
        )

    tab_wp = ax_tab.table(
        cellText=linhas_wp,
        colLabels=cab_wp,
        loc="center",
        cellLoc="center",
        colWidths=[0.07, 0.16, 0.16, 0.17, 0.16, 0.17, 0.11],
    )
    tab_wp.auto_set_font_size(False)
    tab_wp.set_fontsize(7.5)
    tab_wp.scale(1.0, 1.15)
    for (row, col), cell in tab_wp.get_celld().items():
        cell.set_edgecolor("#d1d5db")
        if row == 0:
            cell.set_facecolor("#78350f")
            cell.get_text().set_color("white")
            cell.get_text().set_weight("bold")
        elif row in (1, 3, 7, 11, 15, 19):
            cell.set_facecolor("#fef3c7")
            if col == 0:
                cell.get_text().set_weight("bold")
        elif row % 2 == 1:
            cell.set_facecolor("#f9fafb")
        else:
            cell.set_facecolor("#ffffff")

    fig.savefig(FIGURAS / "07_gabarito_medidas_reais.png", bbox_inches="tight")
    plt.close(fig)


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------
def main():
    SAIDA.mkdir(parents=True, exist_ok=True)
    DADOS.mkdir(parents=True, exist_ok=True)
    FIGURAS.mkdir(parents=True, exist_ok=True)
    configurar_estilo()

    d = construir_dados_faixa()
    r = resumo_faixa(d)
    ref = construir_referencia(d, r)
    registros = carregar_registros()
    corridas, stats = preparar_corridas(registros, r["percurso"])

    escrever_dados(d, r, ref, corridas, stats)

    fig_planta(d, r)
    fig_perfil(d, r)
    fig_distancia_cone(d, r)
    fig_referencia(ref)
    fig_corridas(corridas, stats, ref["tempo_total"])
    fig_secao_transversal()
    fig_gabarito_real(d, r)

    print("Linha pintada ........: %.6f m" % r["total"])
    print("Haste ................: %.6f m" % r["entroncamento"])
    print("Laço .................: %.6f m" % r["laco"])
    print("Percurso ida + volta .: %.6f m" % r["percurso"])
    print("Amostras .............: %d" % r["n"])
    print("Menor distância cone .: %.6f m" % r["dc_min"])
    print("Volta de referência ..: %.2f s" % ref["tempo_total"])
    print("Corridas reais .......: %d (layout atual: %d)" % (len(corridas), stats.get("n", 0)))
    print("Saída ................: %s" % SAIDA)


if __name__ == "__main__":
    main()
