import argparse
import collections
import json
import math
import os
import queue
import traceback
import socket
import ssl
import statistics
import threading
import time
import traceback
import tkinter as tk
from tkinter import messagebox

import websocket

import imu_head as head
import insight_tilt as tilt


# --- Credenciais (BCI.py) -----------------------------------------------------------
CLIENT_ID = "W68NmSYgHeEGOOHr6G71IkwluHRE43jrRH4mJpJF"
CLIENT_SECRET = (
    "fy8d6c41ZaBLnjLHDYjKRKBRahX2kowxO2Re7TzqIU49tpeDHb47MtA3lmQ2qk8rx7aPHPz7tLObUsbjuf0ljjNE9tzmlgW4ngyoqYmQb0PeEty28TkkAUs6AaT03yS4"
)
CORTEX_URL = "wss://localhost:6868"
# Perfil com 'push' treinado. Sem perfil carregado, o stream 'com' só emite
# neutral/pow=0 e a imagética nunca modula.
PERFIL_MC = "christian"
BASE_DIR = os.path.dirname(os.path.abspath(__file__))
CALIB_FILE = os.path.join(BASE_DIR, "calibracao_imu.json")
CALIB_DEBUG_FILE = os.path.join(BASE_DIR, "calib_debug.json")
COM_LOG_FILE = os.path.join(BASE_DIR, "com_debug.json")
IMU_DEBUG_FILE = os.path.join(BASE_DIR, "imu_debug.json")
DEFAULT_COM_COLS = ["act", "pow"]
DEFAULT_MOT_COLS = [
    "Q0", "Q1", "Q2", "Q3",
    "ACCX", "ACCY", "ACCZ", "GYROX", "GYROY", "GYROZ",
    "MAGX", "MAGY", "MAGZ", "BATT", "SRC",
]
# Mantidos por compatibilidade com o formato antigo da serial.
PARAR, FRENTE, DIREITA, ESQUERDA, TRAS = range(5)
NOMES = {0: "PARAR", 1: "FRENTE", 2: "DIREITA", 3: "ESQUERDA", 4: "TRAS"}
SETAS = {0: "●", 1: "↑", 2: "→", 3: "←", 4: "↓"}

BG, FG, GRAY = "#1e1e24", "#f2f2f2", "#5c5c66"
RED, YELLOW, GREEN, BLUE = "#e74c3c", "#f1c40f", "#2ecc71", "#4a90e2"
FRAME_MS = 16  # ~60 Hz: publica o comando da cadeira sem esperar o tick de 30 Hz

# --- Focus Gate (replicado de emotiv_espnow.py) ------------------------------------
# A cadeira real usa o FOCO (attention/engagement) como trava de segurança:
# só se move quando o foco está alto. Sem foco, para. Isso evita movimento
# involuntário quando o usuário não está concentrado.
class FocusGate:
    def __init__(self, on, off):
        self.on, self.off, self.open = on, off, False

    def update(self, value):
        if self.open and value < self.off:
            self.open = False
        elif not self.open and value >= self.on:
            self.open = True
        return self.open


def ler_foco(arr, met_cols, campo, flag):
    """Lê o foco do stream 'met' tratando null/NaN que o Cortex às vezes envia."""
    bruto = None
    if campo and campo in met_cols:
        i = met_cols.index(campo)
        if i < len(arr):
            bruto = arr[i]
    else:
        nums = [v for v in arr
                if isinstance(v, (int, float)) and not isinstance(v, bool)]
        bruto = nums[0] if nums else None

    valido = bruto is not None
    try:
        valor = float(bruto)
        valido = valido and math.isfinite(valor)
    except (TypeError, ValueError):
        valor, valido = 0.0, False

    ativo = valido
    if flag and flag in met_cols:
        i = met_cols.index(flag)
        ativo = ativo and (bool(arr[i]) if i < len(arr) else True)
    return valor, ativo
STALE_S = 3.0
# Porta UDP que recebe comandos do Unity (ex.: botao "Calibrar IMU").
# E separada da porta de dados (5005/5007) para nao conflitar com o Unity.
CMD_PORT = 5008

# Imagética: só FRENTE. Não existe TRAS.
ACOES_FRENTE = {"push", "frente", "forward", "up"}
ACOES_PARAR = {"neutral", "parar", "stop"}


def eixo_wsad(valor, limiar):
    """Converte a IMU em botao digital: -1, 0 ou +1 (igual WSAD).

    Passou do limiar, ativa a direcao; voltou para dentro do limiar, solta.
    """
    if valor >= limiar:
        return 1.0
    if valor <= -limiar:
        return -1.0
    return 0.0


def eixo_wsad_histerese(valor, anterior, ligar, desligar):
    """WSAD com zona neutra e histerese (a cadeira NUNCA anda por deriva).

    Em repouso o eixo precisa passar de 'ligar' para virar comando; depois de
    ativo, só solta quando voltar abaixo de 'desligar'. Entre os dois limites
    o valor anterior é mantido, então não existe tremulação nem movimento
    proporcional a uma inclinação pequena/involuntária da cabeça.
    """
    if anterior > 0.0:
        return anterior if valor >= desligar else 0.0
    if anterior < 0.0:
        return anterior if valor <= -desligar else 0.0
    if valor >= ligar:
        return 1.0
    if valor <= -ligar:
        return -1.0
    return 0.0


def eixo_wsad_gate(valor, anterior, ligar, desligar, velocidade, vel_min=2.0):
    """WSAD com histerese + velocity-gating apenas na ENTRADA.

    Drift lento nunca entra (velocidade baixa). Uma vez ativo, o comando se
    sustenta enquanto o angulo continuar alem de 'desligar' — a cabeca pode
    ficar parada inclinada que a cadeira continua andando. So solta quando
    voltar ao neutro.
    """
    novo = eixo_wsad_histerese(valor, anterior, ligar, desligar)
    if novo != 0.0 and anterior == 0.0 and velocidade < vel_min:
        return 0.0
    return novo


def zona_neutra(valor, ativo, ligar, desligar):
    """Versão analógica da zona neutra (usada no giro do modo imagética).

    Retorna (valor, ativo). Dentro da zona neutra o eixo é EXATAMENTE zero:
    sem isso o Unity recebe yaw=0.21 com a cabeça parada e a cadeira gira
    sozinha (a zona morta do perfil é 0.20). Fora dela, mantém o valor
    analógico para o giro continuar proporcional.
    """
    if ativo:
        if abs(valor) < desligar:
            return 0.0, False
        return valor, True
    if abs(valor) >= ligar:
        return valor, True
    return 0.0, False

class FiltroDirecao:
    """Porta do LeitorIMU de controle_imu.py para o modo "só IMU".

    Recebe pitch/roll em GRAUS da geometria real (insight_tilt.angulos_por_calib)
    a cada amostra 'mot' e devolve um comando analógico assinado:

        (pitch_cmd, turn_cmd)
        pitch_cmd > 0 = frente, pitch_cmd < 0 = ré
        turn_cmd  > 0 = direita, turn_cmd  < 0 = esquerda

    Convenção da cadeira real: pitch > 0 = frente, roll > 0 = direita.

    Regras iguais às da cadeira real:
    - mediana das últimas N amostras (tremor da IMU);
    - histerese: entra em 'libera', só volta ao neutro abaixo de 'solta';
    - 'dwell' evita que um pico isolado mude a direção;
    - 'margem' evita oscilar entre eixos em inclinações diagonais;
    - parada é imediata (sem dwell);
    - velocidade proporcional ao ângulo entre 'libera' e 'max_ang';
    - só o eixo dominante fica ativo, como no controle real.
    """

    def __init__(self, libera=15.0, solta=9.0, max_ang=35.0,
                 margem=5.0, dwell=0.12, media=5):
        self.libera = float(libera)
        self.solta = min(float(solta), self.libera)
        self.max_ang = max(self.libera + 1.0, float(max_ang))
        self.margem = max(0.0, float(margem))
        self.dwell = max(0.0, float(dwell))
        self.media_n = max(1, int(media))
        self.hist = collections.deque(maxlen=self.media_n)
        self.reset()

    def reset(self):
        self.pitch = self.roll = self.mag = 0.0
        self.direcao = "PARAR"
        self.desde = None
        self.pitch_cmd = 0.0
        self.turn_cmd = 0.0
        self.hist.clear()

    def update(self, pitch, roll, agora):
        p, r = float(pitch), float(roll)
        if not (math.isfinite(p) and math.isfinite(r)):
            self.reset()
            return 0.0, 0.0

        self.hist.append((p, r))
        if len(self.hist) < self.media_n:
            return 0.0, 0.0

        p = statistics.median(item[0] for item in self.hist)
        r = statistics.median(item[1] for item in self.hist)
        self.pitch, self.roll = p, r
        mag = max(abs(p), abs(r))
        self.mag = mag

        # Histerese de movimento: neutro exige 'libera'; ativo solta em 'solta'.
        base = self.solta if self.direcao != "PARAR" else self.libera
        if mag < base:
            d = "PARAR"
        else:
            # Geometria real: pitch + = frente, roll + = direita (igual ao
            # controle_imu.py). Sem adivinhação de sinal.
            if abs(p) >= abs(r):
                d = "FRENTE" if p > 0 else "TRAS"
            else:
                d = "DIREITA" if r > 0 else "ESQUERDA"
            # Inclinação diagonal: mantém a direção atual dentro da margem.
            if (d != self.direcao
                    and abs(abs(p) - abs(r)) <= self.margem):
                d = self.direcao

        if d != self.direcao:
            self.direcao, self.desde = d, agora
            if d == "PARAR":  # parada imediata, sem dwell
                self.pitch_cmd = self.turn_cmd = 0.0
                return 0.0, 0.0

        if self.direcao == "PARAR":
            self.pitch_cmd = self.turn_cmd = 0.0
            return 0.0, 0.0

        if self.desde is None:
            self.desde = agora
        if agora - self.desde < self.dwell:
            self.pitch_cmd = self.turn_cmd = 0.0
            return 0.0, 0.0

        f = (mag - base) / max(1e-6, self.max_ang - base)
        intens = min(1.0, max(0.0, f))
        if self.direcao == "FRENTE":
            self.pitch_cmd, self.turn_cmd = intens, 0.0
        elif self.direcao == "TRAS":
            self.pitch_cmd, self.turn_cmd = -intens, 0.0
        elif self.direcao == "DIREITA":
            self.pitch_cmd, self.turn_cmd = 0.0, intens
        else:  # ESQUERDA
            self.pitch_cmd, self.turn_cmd = 0.0, -intens
        return self.pitch_cmd, self.turn_cmd

def mix(c1, c2, t):
    t = min(max(t, 0.0), 1.0)
    a = [int(c1[i:i + 2], 16) for i in (1, 3, 5)]
    z = [int(c2[i:i + 2], 16) for i in (1, 3, 5)]
    return "#%02x%02x%02x" % tuple(round(x + (y - x) * t) for x, y in zip(a, z))


def portas_udp(args):
    """Portas do Unity para onde a ponte envia dados.

    Sempre inclui --udp-port (padrao 5005) e, por padrao, tambem 5007 (o
    adaptador "IMU da cabeca" da cena). Assim os modos EMOTIV e IMU recebem
    com a mesma ponte. --udp-port-extra 0 desliga a porta adicional.
    """
    valores = [getattr(args, "udp_port", 5005)]
    extra = getattr(args, "udp_port_extra", "5007")
    if extra:
        valores.extend(str(extra).split(","))

    portas = []
    for valor in valores:
        try:
            p = int(valor)
        except (TypeError, ValueError):
            continue
        if p > 0 and p not in portas:
            portas.append(p)
    return portas


def montar_status(calib_estado, conectado=False, somente_mot=False,
                  udp_port=5005, cmd_port=CMD_PORT, mensagem_extra=""):
    """Resposta de status enviada ao Unity quando ele manda um comando.

    E independente do fluxo de dados: o menu in-game consegue mostrar se a
    ponte esta viva e o estado da calibracao em QUALQUER modo, mesmo quando
    o adaptador IMU daquele modo esta desligado.
    """
    c = calib_estado or {}
    return {
        "tipo": "status",
        "ponte": True,
        "calibAtiva": bool(c.get("ativa", False)),
        "calibOk": bool(c.get("ok", False)),
        "calibFase": str(c.get("fase", "")),
        "calibInstrucao": str(c.get("instrucao", "")),
        "calibTempo": str(c.get("tempo", "")),
        "calibMensagem": str(c.get("mensagem", "")),
        "cabecaConectada": bool(conectado),
        "somenteMot": bool(somente_mot),
        "udpPort": int(udp_port or 0),
        "cmdPort": int(cmd_port or 0),
        "mensagemPonte": mensagem_extra or "Ponte ativa.",
    }


# --- Cortex -------------------------------------------------------------------------

class Cortex:
    def __init__(self):
        self.ws = websocket.create_connection(
            CORTEX_URL, sslopt={"cert_reqs": ssl.CERT_NONE})
        self.ws.settimeout(0.2)
        self._id = 0
        self.pending = collections.deque()

    def call(self, method, timeout=10.0, **params):
        self._id += 1
        rid = self._id
        self.ws.send(json.dumps({
            "jsonrpc": "2.0", "method": method, "params": params, "id": rid,
        }))
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            msg = self._next()
            if msg is None:
                continue
            if msg.get("id") == rid:
                if "error" in msg:
                    raise RuntimeError(f"{method}: {msg['error']}")
                return msg.get("result") or {}
            self.pending.append(msg)
        raise TimeoutError(f"Sem resposta para {method}")

    def read(self):
        while self.pending:
            yield self.pending.popleft()
        msg = self._next()
        if msg is not None:
            yield msg

    def _next(self):
        try:
            return json.loads(self.ws.recv())
        except websocket.WebSocketTimeoutException:
            return None

    def close(self):
        try:
            self.ws.close()
        except Exception:
            pass


def autorizar(cx):
    """authorize com retry: o cloud token pode estar sendo renovado (-32130)."""
    ultimo = None
    for tentativa in range(4):
        try:
            return cx.call("authorize", clientId=CLIENT_ID,
                           clientSecret=CLIENT_SECRET, debit=10)
        except RuntimeError as e:
            ultimo = e
            if tentativa < 3:
                time.sleep(1.5 * (tentativa + 1))
    raise ultimo


def open_session(cx, q=None, stop=None, somente_mot=False):
    """Fluxo oficial: getUserLogin -> requestAccess -> authorize.

    somente_mot=True segue a referencia controle_imu.py: inscreve apenas o
    stream 'mot' (IMU), sem perfil/stream de imagetica ('com').
    """
    def aviso(txt, cor=YELLOW):
        if q is not None:
            q.put(("status", txt, cor))

    usuarios = cx.call("getUserLogin") or []
    if not usuarios:
        raise RuntimeError("EmotivID nao logado. Entre no EMOTIV Launcher.")
    usuario = usuarios[0].get("username", "?")
    aviso(f"EmotivID {usuario} | verificando permissao do app...")

    acesso = cx.call("hasAccessRight", clientId=CLIENT_ID,
                     clientSecret=CLIENT_SECRET) or {}
    if not acesso.get("accessGranted"):
        cx.call("requestAccess", clientId=CLIENT_ID, clientSecret=CLIENT_SECRET)
        aviso("APROVE o app no EMOTIV Launcher (aguardando...)", YELLOW)
        deadline = time.monotonic() + 90
        while time.monotonic() < deadline:
            if stop is not None and stop.is_set():
                raise RuntimeError("Conexao cancelada")
            time.sleep(1.0)
            acesso = cx.call("hasAccessRight", clientId=CLIENT_ID,
                             clientSecret=CLIENT_SECRET) or {}
            if acesso.get("accessGranted"):
                aviso("Aplicativo aprovado no Launcher.", GREEN)
                break
        else:
            raise RuntimeError(
                "App nao aprovado no EMOTIV Launcher. "
                "Aprove a solicitacao e clique em Conectar de novo.")

    auth = autorizar(cx)
    token = auth["cortexToken"]

    headsets = cx.call("queryHeadsets") or []
    if not headsets:
        raise RuntimeError("Nenhum headset (Cortex Service / EmotivID aberto?)")

    hsid = headsets[0]["id"]
    if headsets[0].get("status") != "connected":
        cx.call("controlDevice", command="connect", headset=hsid)
        deadline = time.monotonic() + 15
        while time.monotonic() < deadline:
            hs = next((h for h in (cx.call("queryHeadsets") or [])
                       if h["id"] == hsid), None)
            if hs and hs.get("status") == "connected":
                break
            time.sleep(0.5)
        else:
            raise RuntimeError("Headset nao conectou a tempo")

    # O stream 'com' só modula com um perfil treinado carregado. No modo
    # somente_mot ele nem e inscrito, entao nao existe perfil para carregar.
    if not somente_mot:
        try:
            atual = cx.call("getCurrentProfile", cortexToken=token,
                            headset=hsid) or {}
            if atual.get("name") != PERFIL_MC:
                cx.call("setupProfile", cortexToken=token, headset=hsid,
                        profile=PERFIL_MC, status="load")
            atual = cx.call("getCurrentProfile", cortexToken=token,
                            headset=hsid) or {}
            aviso(f"Perfil de imagética: {atual.get('name') or 'NENHUM'}",
                  GREEN if atual.get("name") else YELLOW)
        except Exception as e:
            aviso(f"Nao foi possivel carregar o perfil '{PERFIL_MC}': {e}", YELLOW)

    try:
        session = cx.call("createSession", cortexToken=token,
                          headset=hsid, status="active")["id"]
    except Exception:
        session = cx.call("createSession", cortexToken=token,
                          headset=hsid, status="open")["id"]
        cx.call("activateSession", cortexToken=token, session=session)

    # com = IMAGÉTICA (push/neutral) -> FRENTE/PARAR; mot = IMU (cabeça).
    # somente_mot segue controle_imu.py e inscreve apenas 'mot'.
    # Assina 'met' (foco/atenção) para a trava de segurança, além de 'mot' (IMU)
    # e 'com' (imagética, se não for somente_mot).
    streams = (["met", "mot"] if somente_mot
               else ["met", "mot", "com"])
    sub = cx.call("subscribe", cortexToken=token, session=session,
                  streams=streams)

    lista = sub.get("success") or sub.get("streams") or []
    cols = {}
    for s in lista:
        nome = s.get("streamName") or s.get("stream") or ""
        if nome:
            cols[nome] = s.get("cols") or []

    if not somente_mot and not cols.get("com"):
        aviso("Stream de IMAGÉTICA (com) indisponível", YELLOW)

    try:
        info = cx.call("getDetectionInfo", detection="mentalCommand") or {}
        acoes = info.get("actions") or info.get("controls") or []
    except Exception:
        acoes = []

    return token, session, hsid, cols, acoes


class SharedState:
    def __init__(self, mot_cols):
        self.lock = threading.Lock()
        self.mot_cols = list(mot_cols) or DEFAULT_MOT_COLS
        self.calib = None
        self.head_calib = None
        self.samples = collections.deque(maxlen=4000)
        self._recentrar = False

    def pedir_recentrar(self):
        """Botão/comando 'Recentrar': a pose atual vira o neutro."""
        with self.lock:
            self._recentrar = True

    def consumir_recentrar(self):
        with self.lock:
            pedido = self._recentrar
            self._recentrar = False
        return pedido

    def add_mot(self, s):
        with self.lock:
            self.samples.append(s)

    def take_samples(self):
        with self.lock:
            out = list(self.samples)
            self.samples.clear()
        return out

    def count_samples(self):
        with self.lock:
            return len(self.samples)

    def ultima_amostra(self):
        """Última amostra sem consumir a fila de calibração."""
        with self.lock:
            return self.samples[-1] if self.samples else None

    def ultimas_amostras(self, n=12):
        """Janela recente (sem consumir) para mediana estável do IMU."""
        with self.lock:
            return list(self.samples)[-n:]

    def set_calib(self, c):
        with self.lock:
            self.calib = c

    def get_calib(self):
        with self.lock:
            return self.calib

    def set_head_calib(self, c):
        with self.lock:
            self.head_calib = c

    def get_head_calib(self):
        with self.lock:
            return self.head_calib


def headset_worker(q, stop, state, args):
    cx, token, session = None, None, None
    # Janela curta para mediana da cabeça: o ACC é ruidoso e uma amostra
    # sozinha faz a visão tremer.
    janela_cabeca = collections.deque(maxlen=15)
    # Modo "só IMU" (cadeira real): janela curta (5 quaternions) e filtro de
    # direção portado do controle_imu.py. Roda aqui, na thread do Cortex, a
    # ~64 Hz — não na thread da interface.
    janela_drive = collections.deque(
        maxlen=max(1, int(getattr(args, "drive_janela", 5))))
    filtro_drive = FiltroDirecao(
        libera=getattr(args, "drive_libera", 15.0),
        solta=getattr(args, "drive_solta", 9.0),
        max_ang=getattr(args, "drive_max", 35.0),
        margem=getattr(args, "drive_margem", 5.0),
        dwell=getattr(args, "drive_dwell", 0.12),
        media=getattr(args, "drive_media", 5))
    # Compensação de deriva: o quaternion do Insight deriva alguns graus por
    # minuto mesmo com a cabeça parada. Sem correção, isso ultrapassa qualquer
    # zona morta e a cadeira anda sozinha.
    #
    # Estratégia em duas etapas:
    #  1) Na partida, assim que a cabeça estiver estável por ~0.5 s, a pose
    #     atual vira o neutro (snap). Isso cobre o caso "usuário olhando para
    #     a tela" sem exigir calibração perfeita.
    #  2) Depois disso, uma EMA lenta (tau ~30 s) corrige a deriva residual
    #     sem "grudar" em poses deliberadas.
    # Complementa o botão 'Recentrar neutro' (manual, imediato).
    tau_ema = float(getattr(args, "deriva_tau", 30.0))
    compensador = head.CompensadorDeriva(tau_ema)
    calib_vista = None
    ultimo_mot_t = time.monotonic()
    ang_comp = None
    estavel_desde = None
    prev_ang = None
    inicial_recentre_feito = False
    ESTABILIDADE = 2.0
    # Diagnóstico da imagética: amostras 'com' agregadas a cada 2 s.
    com_amostras = []
    com_desde = time.monotonic()
    imu_debug_desde = 0.0
    try:
        q.put(("status", "Conectando ao Cortex...", YELLOW))
        cx = Cortex()
        token, session, hsid, cols, acoes = open_session(
            cx, q, stop, somente_mot=args.somente_mot)

        com_cols = list(cols.get("com") or DEFAULT_COM_COLS)
        mot_cols = list(cols.get("mot") or [])
        if not mot_cols:
            mot_cols = DEFAULT_MOT_COLS
            q.put(("status", "Aviso: colunas 'mot' padrao", YELLOW))
        state.mot_cols = mot_cols
        met_cols = list(cols.get("met") or [])

        try:
            i_act = com_cols.index("act")
        except ValueError:
            i_act = 0
        try:
            i_pow = com_cols.index("pow")
        except ValueError:
            i_pow = 1 if len(com_cols) > 1 else None

        # Foco: campo do stream 'met' usado como trava de segurança.
        candidatos_met = ["attention", "eng", "int", "exc", "foc"]
        campo_met = next((c for c in candidatos_met if c in met_cols), None)
        if campo_met is None and met_cols:
            campo_met = next((c for c in met_cols
                              if not c.endswith(".isActive")), None)
        flag_ativo = (campo_met + ".isActive") if campo_met else None
        gate = FocusGate(getattr(args, "focus_on", 0.5),
                         getattr(args, "focus_off", 0.35))

        mapa_eixos = head._mapa(mot_cols)
        eixos = "+".join(k.upper() for k, v in mapa_eixos.items() if v) or "?"
        origem = ("SOMENTE IMU (mot)" if args.somente_mot
                  else f"IMAGÉTICA={com_cols}")
        q.put(("status",
               f"Headset {hsid} OK | {origem} | "
               f"eixos={eixos} | acoes={acoes}",
               GREEN))
        q.put(("headset", True))
        if state.get_head_calib() is None:
            # Aguarda 2 s de estabilidade antes de auto-calibrar, para não
            # capturar o neutro enquanto o usuário ainda está colocando o
            # headset ou olhando para a tela.
            time.sleep(2.0)
            q.put(("auto_calib",))

        while not stop.is_set():
            recebeu = False
            for msg in cx.read():
                recebeu = True
                if "met" in msg:
                    arr = msg["met"]
                    if arr:
                        value, active = ler_foco(arr, met_cols, campo_met,
                                                flag_ativo)
                        gate.update(value)
                        q.put(("focus", value, gate.open, active,
                               time.monotonic()))
                if "com" in msg:
                    arr = msg["com"]
                    if not arr or len(arr) <= i_act:
                        continue
                    act = str(arr[i_act])
                    powv = None
                    if (i_pow is not None and len(arr) > i_pow
                            and isinstance(arr[i_pow], (int, float))
                            and not isinstance(arr[i_pow], bool)):
                        powv = float(arr[i_pow])
                        if not math.isfinite(powv):
                            powv = None
                    q.put(("mc", act, powv, msg.get("time"), time.monotonic()))
                    if powv is not None:
                        com_amostras.append((act, powv))

                if "mot" in msg:
                    mot = list(msg["mot"])
                    state.add_mot(mot)
                    janela_cabeca.append(mot)
                    # Drive por GRAVIDADE: guarda o vetor unitário do ACC (não
                    # o quaternion). É a geometria real da cadeira, imune a yaw.
                    g_drive = tilt.amostra_unitaria(mot, mot_cols)
                    if g_drive is not None and all(math.isfinite(x) for x in g_drive):
                        janela_drive.append(g_drive)
                    agora = time.monotonic()

                    hcalib = state.get_head_calib()
                    if hcalib is not calib_vista:
                        calib_vista = hcalib
                        compensador.reset()
                        estavel_desde = None
                        prev_ang = None
                        filtro_drive.reset()
                        janela_drive.clear()
                    dt_mot = min(0.2, max(0.0, agora - ultimo_mot_t))
                    ultimo_mot_t = agora

                    yaw = pitch = roll = 0.0
                    vel = 0.0
                    vel_y = 0.0
                    vel_p = 0.0
                    ang_comp = None
                    if hcalib is not None and len(janela_cabeca) >= 3:
                        try:
                            ang = head.angulos_graus(
                                list(janela_cabeca), state.mot_cols, hcalib)
                            if state.consumir_recentrar():
                                compensador.recentrar(ang)
                                estavel_desde = None
                                filtro_drive.reset()
                                janela_drive.clear()
                                q.put(("status",
                                       "Neutro recentrado nesta pose.", GREEN))
                            # Estabilidade: variação angular < 1°/s.
                            vel = 0.0
                            vel_y = 0.0
                            vel_p = 0.0
                            if prev_ang is not None and dt_mot > 0.0:
                                vel = max(
                                    abs(ang[k] - prev_ang[k])
                                    for k in ang) / dt_mot
                                vel_y = abs(ang["yaw"] - prev_ang["yaw"]) / dt_mot
                                vel_p = abs(ang["pitch"] - prev_ang["pitch"]) / dt_mot
                            prev_ang = dict(ang)
                            now = time.monotonic()
                            if vel < 3.0:
                                if estavel_desde is None:
                                    estavel_desde = now
                                # Primeira recentragem: imediata, estabelece o
                                # neutro inicial (evita andar no arranque).
                                # Depois: só recentra perto do neutro (deriva),
                                # nunca durante uma inclinação sustentada.
                                yaw_limiar_deg = (getattr(args, "yaw_limiar", 0.20)
                                                 * head.FAIXAS["yaw"])
                                pitch_limiar_deg = (getattr(args, "pitch_limiar", 0.25)
                                                    * head.FAIXAS["pitch"])
                                would_move = (abs(ang.get("yaw", 0.0)) > yaw_limiar_deg
                                              or abs(ang.get("pitch", 0.0)) > pitch_limiar_deg)
                                limite = 0.0 if not inicial_recentre_feito else ESTABILIDADE
                                pode_recentrar = ((not inicial_recentre_feito)
                                                  or (not would_move))
                                if (pode_recentrar
                                        and (now - estavel_desde) >= limite):
                                    compensador.recentrar(ang)
                                    estavel_desde = None
                                    inicial_recentre_feito = True
                                    q.put(("status",
                                           "Neutro recentrado (deriva).", GRAY))
                            else:
                                estavel_desde = None
                            ang_comp = compensador.aplicar(ang, 0.0)
                            yaw, pitch, roll = head.normalizar(ang_comp)
                        except Exception:
                            pass
                    q.put(("head", yaw, pitch, roll, agora, vel, vel_y, vel_p))

                    # Comando do modo "só IMU": analógico, calculado a cada
                    # amostra 'mot' (64 Hz), como no controle_imu.py. O Unity
                    # só traduz o valor; não repete mediana/dwell.
                    #
                    # Fonte dos ângulos = GRAVIDADE projetada nos eixos
                    # calibrados (tilt.angulos_por_calib). Sem cross-coupling
                    # e sem deriva: uma inclinação pura fica num eixo só.
                    #
                    # Calculado SEMPRE (não só em --somente-mot): a porta 5007
                    # do modo 3 recebe este comando nas duas formas de iniciar
                    # a ponte. A porta 5005 (imagética) fica intacta.
                    tilt_calib = (hcalib or {}).get("tilt")
                    if tilt_calib is not None and len(janela_drive) >= filtro_drive.media_n:
                        try:
                            g_med = tilt.mediana_vetores(list(janela_drive))
                            p_deg, r_deg = tilt.angulos_por_calib(g_med, tilt_calib)
                            p_cmd, t_cmd = filtro_drive.update(p_deg, r_deg, agora)
                        except Exception:
                            p_cmd = t_cmd = 0.0
                    else:
                        if tilt_calib is None:
                            filtro_drive.reset()
                        p_cmd = t_cmd = 0.0
                    q.put(("drive", p_cmd, t_cmd, agora))

                    # Diagnóstico bruto (não vai para o Unity): permite conferir
                    # Q0..Q3, ACC e MAG de cada movimento e o sinal aplicado.
                    if agora - imu_debug_desde >= 1.0:
                        imu_debug_desde = agora
                        try:
                            bruto = {
                                "t": time.strftime("%H:%M:%S"),
                                "cols": mot_cols,
                                "mot": mot,
                                "qcal": (hcalib or {}).get("qcal"),
                                "angulos": (head.angulos_graus(
                                    list(janela_cabeca), mot_cols, hcalib)
                                    if hcalib else None),
                                "sinais": dict(head.SINAIS),
                                "normalizado": [yaw, pitch, roll],
                                "compensado": ang_comp,
                                "deriva": dict(compensador.base),
                                "estavel_desde": estavel_desde,
                                "vel_angular": vel,
                                "deriva_tau": compensador.tau,
                                "tilt_calibrado": tilt_calib is not None,
                                "drive": [p_cmd, t_cmd],
                            }
                            # I/O FORA do loop de 64 Hz: a pasta é OneDrive e a
                            # sincronização podia travar a leitura do socket.
                            # Quem grava é a thread da interface (_tick).
                            q.put(("imu_debug", bruto))
                        except Exception:
                            pass

            if not recebeu:
                stop.wait(0.02)

            agora = time.monotonic()
            if agora - com_desde >= 2.0:
                pows = [p for _, p in com_amostras]
                resumo = {
                    "t": time.strftime("%H:%M:%S"),
                    "amostras": len(com_amostras),
                    "acts": dict(collections.Counter(a for a, _ in com_amostras)),
                    "pow_max": round(max(pows), 3) if pows else 0.0,
                    "pow_media": round(sum(pows) / len(pows), 3) if pows else 0.0,
                }
                com_amostras.clear()
                com_desde = agora
                try:
                    with open(COM_LOG_FILE, "w", encoding="utf-8") as fh:
                        json.dump(resumo, fh)
                except Exception:
                    pass

    except Exception as e:
        traceback.print_exc()
        q.put(("status", f"Erro Cortex: {e}", RED))
    finally:
        if cx is not None:
            if session:
                try:
                    cx.call("updateSession", cortexToken=token,
                            session=session, status="close", timeout=2)
                except Exception:
                    pass
            cx.close()
        q.put(("status", "Headset desconectado", GRAY))
        q.put(("headset", False))


# --- UDP direto para o Unity --------------------------------------------------------

class UdpBridge:
    """Envia os dados da cabeça para o Unity.

    A cena tem dois adaptadores IMU em portas diferentes (EMOTIV=5005 e
    IMU=5007):
    - a porta principal (5005) recebe o yaw analógico com zona neutra, usado
      pelo modo EMOTIV;
    - as demais (5007) recebem o WSAD digital (-1/0/+1), usado pelo modo
      "só IMU".
    Enviar para as duas evita que o modo "IMU da cabeça" fique mudo quando a
    ponte roda com a porta padrão 5005.
    """

    def __init__(self, ip, ports, porta_principal=None):
        if isinstance(ports, int):
            ports = [ports]
        self.ip = ip
        self.ports = []
        for p in ports:
            try:
                p = int(p)
            except (TypeError, ValueError):
                continue
            if p > 0 and p not in self.ports:
                self.ports.append(p)
        # Porta principal (5005, modo imagética) recebe o yaw analógico com
        # zona neutra; as demais (5007, modo "só IMU") recebem WSAD digital.
        self.porta_principal = (int(porta_principal) if porta_principal
                                else (self.ports[0] if self.ports else None))
        self.seq = 0
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)

    def send(self, act, powv, forward, turn, com_vivo, imu_vivo,
             calibrado, now, cabeca=(0.0, 0.0, 0.0), calib=None,
             cabeca_imu=None, focus=0.0, gate_open=True):
        self.seq += 1
        # Imagética NÃO depende da IMU/calibração: se o Cortex detecta push,
        # o movimento é autorizado. A cabeça é independente (headVivo).
        vivo = com_vivo
        cabeca_viva = imu_vivo and calibrado
        # Cabeça: cada porta recebe o seu formato (analógico x digital).
        digital = cabeca_imu if cabeca_imu is not None else cabeca
        # Espelha o estado da calibração para o Unity. Assim o menu in-game
        # mostra as mesmas fases/instruções da janela Python, sem precisar
        # enxergar o Tkinter.
        c = calib or {}

        def montar(tripla):
            yaw, pitch, roll = tripla
            return {
                "v": 4,
                "seq": self.seq,
                "t": time.time(),
                "device": "insight",
                "source": "imagery",
                "act": act,
                "pow": round(powv, 3) if powv is not None else 0.0,
                "forward": bool(forward and vivo),
                "turn": round(turn, 3) if vivo else 0.0,
                "yaw": round(yaw, 3) if cabeca_viva else 0.0,
                "pitch": round(pitch, 3) if cabeca_viva else 0.0,
                "roll": round(roll, 3) if cabeca_viva else 0.0,
                "headVivo": bool(cabeca_viva),
                "vivo": bool(vivo),
                "quality": 1.0 if vivo else 0.0,
                "calibAtiva": bool(c.get("ativa", False)),
                "calibOk": bool(c.get("ok", calibrado)),
                "calibFase": str(c.get("fase", "")),
                "calibInstrucao": str(c.get("instrucao", "")),
                "calibTempo": str(c.get("tempo", "")),
                "calibMensagem": str(c.get("mensagem", "")),
                "focus": round(float(focus), 3),
                "gateOpen": bool(gate_open),
            }

        try:
            for porta in self.ports:
                tripla = cabeca if porta == self.porta_principal else digital
                dados = json.dumps(montar(tripla)).encode("utf-8")
                try:
                    self.sock.sendto(dados, (self.ip, porta))
                except Exception as e:
                    print(f"[udp] {self.ip}:{porta}: {e}")
        except Exception as e:
            print(f"[udp] {e}")

    def close(self):
        self.sock.close()


# --- Interface ----------------------------------------------------------------------

class App:
    # Uma única fase, automática: não existe mais gesto para errar.
    TEXTO_CAL = (
        "UM CLIQUE calibra tudo (~14 s). Siga as SETAS da tela: neutro, direita, "
        "esquerda, cima, baixo e incline. Não clique em mais nada até terminar.")

    # (título, instrução, duração, eixo medido, sinal esperado no eixo cru)
    # sinal esperado: +1 = valor crescente; -1 = valor decrescente.
    FASES_CAL = (
        ("1/6  POSTURA NEUTRA",
         "Fique ereto, olhando reto à frente. NÃO mexa a cabeça.",
         1.5, None, None),
        ("2/6  VIRE À DIREITA",
         "Vire a cabeça para a DIREITA e segure até o tempo acabar.",
         1.5, "yaw", +1),
        ("3/6  VIRE À ESQUERDA",
         "Vire a cabeça para a ESQUERDA e segure até o tempo acabar.",
         1.5, "yaw", -1),
        ("4/6  OLHE PARA CIMA",
         "Incline o olhar para CIMA e segure.",
         1.2, "pitch", -1),
        ("5/6  OLHE PARA BAIXO",
         "Incline o olhar para BAIXO e segure.",
         1.2, "pitch", +1),
        ("6/6  INCLINE À DIREITA",
         "Incline a cabeça para o lado DIREITO e segure.",
         1.2, "roll", -1),
    )

    def __init__(self, args):
        self.args = args
        self.q = queue.Queue()
        self.headset_stop = None
        self.headset_thread = None
        self.conectado = False
        self.state = SharedState(DEFAULT_MOT_COLS)
        self.udp = UdpBridge(args.udp_ip, portas_udp(args), args.udp_port)
        self.sinais = {"yaw": 1.0, "pitch": 1.0, "roll": 1.0}
        head.set_signs(**self.sinais)

        # O formato novo guarda só o quaternion de referência (qcal). O antigo,
        # com 'amplitude'/'eixos'/'base', era da calibração por gestos e é
        # descartado: ele é que causava headVivo:false no Unity.
        try:
            with open(CALIB_FILE, encoding="utf-8") as fh:
                dados = json.load(fh)
            h = dados.get("head") or {}
            s = dados.get("sinais") or {}
            for eixo in self.sinais:
                if eixo in s:
                    self.sinais[eixo] = -1.0 if s[eixo] < 0 else 1.0
            head.set_signs(**self.sinais)
            if h.get("qcal") and h.get("mapa"):
                self.state.set_head_calib(h)
                if h.get("tilt"):
                    self.q.put(("status",
                                "Calibração IMU carregada (drive por gravidade).", GREEN))
                else:
                    self.q.put(("status",
                                "Calibração carregada, mas o modo só IMU precisa "
                                "recalibrar (gravidade). Clique em 'Calibrar IMU'.",
                                YELLOW))
            elif h:
                self.q.put(("status",
                            "Calibração antiga ignorada. Clique em 'Calibrar IMU'.",
                            YELLOW))
        except Exception:
            pass

        # Fonte fixa: IMAGÉTICA (push/neutral). O foco (met/attention) foi removido.
        self.fonte = "imagery"
        self.udp.fonte = self.fonte
        self.act = "neutral"
        self.pow = 0.0
        self.last_mc = None
        self.forward_atual = False
        self.cabeca = (0.0, 0.0, 0.0)
        self.last_head = None
        self._cabeca_smooth = None
        self.candidate = None
        self.candidate_since = 0.0
        self.calibrating = False
        # Etapa atual do guia visual (0..5, 6 = concluído, -1 = ocioso).
        self.calib_passo_atual = -1

        # Estado da calibração espelhado para o Unity (botão in-game).
        calib_carregada = self.state.get_head_calib() is not None
        self.calib_estado = {
            "ativa": False,
            "ok": calib_carregada,
            "fase": "IMU pronta" if calib_carregada else "IMU sem calibração",
            "instrucao": ("Calibração carregada do arquivo."
                          if calib_carregada else
                          "Use 'Calibrar IMU' no menu do jogo ou nesta janela."),
            "tempo": "",
            "mensagem": "Calibração carregada." if calib_carregada
                        else "Calibração pendente.",
        }
        self.cmd_sock = None
        self.cmd_thread = None

        self.test_forward = False
        self.test_turn = 0.0
        self.shown = 0.0
        self.last_tick = time.monotonic()
        self.cabeca_vel = 0.0
        # Comando do modo "só IMU" calculado na thread do Cortex (FiltroDirecao).
        self.drive_pitch = 0.0
        self.drive_turn = 0.0
        self.drive_ts = None
        self._debug_desde = 0.0
        # Foco (trava de segurança, replicado da cadeira real).
        # Por padrão DESLIGADO: o usuário quer controle só pela IMU.
        self.usar_foco = getattr(args, "usar_foco", False)
        self.focus_value = 1.0 if not self.usar_foco else 0.0
        self.gate_open = not self.usar_foco
        # Estados da zona neutra/histerese da cabeça (anti "cadeira andando
        # sozinha"): um por eixo, separados por tipo de saída.
        self._zona_ativa = {"yaw": False, "pitch": False}
        self._wsad = {"yaw": 0.0, "pitch": 0.0}

        self.root = tk.Tk()
        self.root.title("Emotiv Insight -> IMAGÉTICA + IMU -> Unity")
        self.root.configure(bg=BG)
        self.root.resizable(False, False)
        self._build()

        if args.teste:
            self.q.put(("status", "MODO TESTE - use os botoes", BLUE))
        elif args.auto_conectar:
            self.q.put(("status", "Conectando automaticamente ao Cortex...", BLUE))
            self.root.after(800, self.conectar)
        else:
            self.q.put(("status", "Conecte o headset e calibre a IMU", YELLOW))
        self.root.lift()
        self.root.attributes("-topmost", True)
        # Mantém a janela à frente do Unity: o gizmo precisa estar sempre visível.
        self.root.after(1500, lambda: self.root.attributes("-topmost", True))

        self.root.protocol("WM_DELETE_WINDOW", self.close)
        self.root.bind("<Escape>", lambda e: self.close())
        self._iniciar_listener_comandos()
        self._tick()

    def _label(self, text="", size=11, color=FG, bold=False, **kw):
        lb = tk.Label(self.root, text=text, bg=BG, fg=color,
                      font=("Arial", size, "bold" if bold else "normal"), **kw)
        lb.pack(pady=4)
        return lb

    def _build(self):
        if self.args.teste:
            titulo = "TESTE - IMU + frente manual"
        elif self.args.somente_mot:
            titulo = "SOMENTE IMU (mot) - modo WSAD"
        else:
            titulo = "IMAGÉTICA anda / IMU move a cabeça"
        self._label(titulo, 15, BLUE, True).pack_configure(pady=(4, 0))
        instrucao = ("Baixo=W · Cima=S · Olhar esquerda=A · Olhar direita=D."
                     if self.args.somente_mot else
                     "Pense em FRENTE (push) para andar. A cabeça controla a visão.")
        self._label(instrucao, 10, GRAY)
        self.status = self._label("Iniciando...", 10, YELLOW, wraplength=480)

        # --- Painel de calibragem visual ---------------------------------------
        self.calib_frame = tk.Frame(self.root, bg="#25252d")
        self.calib_frame.pack(fill=tk.X, padx=12, pady=(4, 0))

        # Trilha das 6 etapas: mostra onde você está e o que já concluiu.
        self.calib_steps = tk.Frame(self.calib_frame, bg="#25252d")
        self.calib_steps.pack(fill=tk.X, padx=8, pady=(6, 3))
        self.step_labels = []
        for nome in ("NEUTRO", "DIR", "ESQ", "CIMA", "BAIXO", "LADO"):
            lb = tk.Label(self.calib_steps, text=nome, bg="#15151a", fg=GRAY,
                          font=("Arial", 8, "bold"), padx=4, pady=2)
            lb.pack(side=tk.LEFT, expand=True, fill=tk.X, padx=1)
            self.step_labels.append(lb)

        # Desenho grande: a cabeça mostra a pose e a seta mostra o movimento.
        self.calib_visual = tk.Canvas(
            self.calib_frame, width=480, height=124, bg="#1b1b22",
            highlightthickness=0)
        self.calib_visual.pack(fill=tk.X, padx=8, pady=(0, 4))
        self._atualizar_passos(-1)
        self._desenhar_cabeca(-1)

        self.calib_fase = tk.Label(
            self.calib_frame, text="IMU: calibração guiada", bg="#25252d",
            fg=BLUE, font=("Arial", 13, "bold"), anchor="w")
        self.calib_fase.pack(fill=tk.X, padx=8)
        self.calib_instr = tk.Label(
            self.calib_frame,
            text=("Como calibrar: 1) conecte o headset  2) clique em 'Calibrar IMU'  "
                  "3) siga as setas na tela (neutro, direita, esquerda, cima, baixo, inclinar)."),
            bg="#25252d", fg=FG, font=("Arial", 9), anchor="w",
            wraplength=480, justify="left")
        self.calib_instr.pack(fill=tk.X, padx=8)

        linha = tk.Frame(self.calib_frame, bg="#25252d")
        linha.pack(fill=tk.X, padx=8, pady=(2, 0))
        self.calib_tempo = tk.Label(
            linha, text="—", bg="#25252d", fg=YELLOW,
            font=("Arial", 20, "bold"), anchor="w")
        self.calib_tempo.pack(side=tk.LEFT)
        self.calib_info = tk.Label(
            linha, text="", bg="#25252d", fg=GRAY,
            font=("Arial", 8), anchor="e")
        self.calib_info.pack(side=tk.RIGHT)

        self.calib_bar = tk.Canvas(self.calib_frame, width=480, height=12,
                                   bg="#15151a", highlightthickness=0)
        self.calib_bar.pack(padx=8, pady=(2, 4))
        self.calib_fill = self.calib_bar.create_rectangle(
            0, 0, 0, 12, fill=BLUE, outline="")

        self.calib_live = tk.Label(
            self.calib_frame, text="", bg="#25252d", fg=GRAY,
            font=("Arial", 9, "bold"), anchor="w", wraplength=480)
        self.calib_live.pack(fill=tk.X, padx=8, pady=(0, 4))

        self.invert_vars = {}
        invert_frame = tk.Frame(self.calib_frame, bg="#25252d")
        invert_frame.pack(fill=tk.X, padx=8, pady=(0, 6))
        tk.Label(invert_frame, text="Inverter eixo:", bg="#25252d", fg=GRAY,
                 font=("Arial", 9)).pack(side=tk.LEFT)
        for eixo in ("yaw", "pitch", "roll"):
            var = tk.BooleanVar(value=self.sinais[eixo] < 0)
            self.invert_vars[eixo] = var
            tk.Checkbutton(
                invert_frame, text=eixo, variable=var, bg="#25252d", fg=FG,
                activebackground="#25252d", selectcolor="#15151a",
                font=("Arial", 9),
                command=lambda e=eixo: self._set_sinal(e)).pack(side=tk.LEFT, padx=6)

        if not self.args.teste:
            conect = tk.Frame(self.root, bg=BG)
            conect.pack(pady=(2, 0))
            self.btn_conectar = tk.Button(
                conect, text="Conectar headset", command=self.conectar,
                bg=GREEN, fg="white", font=("Arial", 9, "bold"), width=18)
            self.btn_conectar.pack(side=tk.LEFT, padx=4)
            self.btn_desconectar = tk.Button(
                conect, text="Desconectar", command=self.desconectar,
                bg=GRAY, fg="white", font=("Arial", 9, "bold"), width=13,
                state=tk.DISABLED)
            self.btn_desconectar.pack(side=tk.LEFT, padx=4)

            origem = tk.Label(
                self.root,
                text=("SINAL: SOMENTE IMU (mot)" if self.args.somente_mot else
                      "SINAL PARA ANDAR: IMAGÉTICA (push / neutral)"),
                bg=BG, fg=GREEN, font=("Arial", 9, "bold"))
            origem.pack(pady=(2, 0))

        self.eixos_txt = self._label(
            "yaw +0.00   pitch +0.00   roll +0.00", 10, BLUE, True)
        self.focus_txt = self._label(
            "Foco: 0.00  |  trava: fechada", 9, GRAY)

        self.state_label = self._label("AGUARDANDO", 19, GRAY, True)

        self.mod_label = self._label(
            ("CADEIRA REAL  (pitch = frente/re, roll = giro)" if self.args.somente_mot else
             "IMAGÉTICA / MODULAÇÃO  (verde = mais 'push')"),
            12, FG, True)
        self.mod_label.pack_configure(pady=(6, 0))
        self.bar = tk.Canvas(self.root, width=520, height=50,
                             bg=BG, highlightthickness=0)
        self.bar.pack()
        self.bar.create_rectangle(0, 0, 520, 30, fill="#2c2c34", outline="")
        self.fill = self.bar.create_rectangle(0, 0, 0, 30, fill=RED, outline="")
        for v, name in ((self.args.pow_off, "para"), (self.args.pow_on, "anda")):
            x = 520 * v
            self.bar.create_line(x, 0, x, 35, fill=FG, width=2)
            self.bar.create_text(x, 43, text=f"{name} {v:.2f}",
                                 fill=GRAY, font=("Arial", 8))
        self.pct = self._label("0 %", 16, GREEN, True)

        frame = tk.Frame(self.root, bg=BG)
        frame.pack(pady=(4, 14))
        if self.args.teste:
            tk.Button(frame, text="←", width=4, height=2,
                      font=("Arial", 16, "bold"), bg=BLUE, fg="white",
                      command=lambda: self._set_teste(-1.0, False)).pack(side=tk.LEFT, padx=3)
            tk.Button(frame, text="↑ FRENTE", width=9, height=2,
                      font=("Arial", 11, "bold"), bg=GREEN, fg="white",
                      command=lambda: self._set_teste(0.0, True)).pack(side=tk.LEFT, padx=3)
            tk.Button(frame, text="→", width=4, height=2,
                      font=("Arial", 16, "bold"), bg=BLUE, fg="white",
                      command=lambda: self._set_teste(1.0, False)).pack(side=tk.LEFT, padx=3)
        else:
            self.btn_cal = tk.Button(frame, text="Calibrar IMU",
                                     command=self.calibrar, bg=BLUE, fg="white",
                                     font=("Arial", 9, "bold"), width=14)
            self.btn_cal.pack(side=tk.LEFT, padx=4)
            self.btn_recent = tk.Button(
                frame, text="Recentrar neutro", command=self.recentrar,
                bg=GREEN, fg="white", font=("Arial", 9, "bold"), width=15)
            self.btn_recent.pack(side=tk.LEFT, padx=4)
        tk.Button(frame, text="PARAR", command=self.parar, bg=RED, fg="white",
                  font=("Arial", 9, "bold"), width=10).pack(side=tk.LEFT, padx=4)

        self._label(f"Unity UDP: {self.args.udp_ip}:{self.args.udp_port}",
                    9, BLUE)

    # --- comandos vindos do Unity (botao in-game) -------------------------------

    def _iniciar_listener_comandos(self):
        """Escuta comandos simples do Unity em UDP (sem depender do Tkinter).

        O Unity envia algo como {"cmd":"calibrar"} para a porta --cmd-port.
        A thread apenas enfileira o pedido; quem executa a calibração é a
        thread principal do Tkinter, que já é dona dos widgets.
        """
        porta = getattr(self.args, "cmd_port", CMD_PORT)
        try:
            sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
            sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            sock.bind(("0.0.0.0", porta))
            sock.settimeout(0.5)
        except OSError as e:
            self.q.put(("status",
                        f"Porta de comando {porta} indisponível: {e}. "
                        "O botão in-game não vai funcionar.", YELLOW))
            print(f"[cmd] porta {porta} indisponivel: {e}")
            return

        self.cmd_sock = sock
        self.cmd_thread = threading.Thread(
            target=self._loop_comandos, args=(sock,), daemon=True)
        self.cmd_thread.start()
        print(f"[cmd] ouvindo comandos do Unity em 0.0.0.0:{porta}")

    def _loop_comandos(self, sock):
        while True:
            try:
                dados, remoto = sock.recvfrom(4096)
            except socket.timeout:
                continue
            except OSError:
                break

            texto = dados.decode("utf-8", "ignore").strip()
            if not texto:
                continue
            try:
                msg = json.loads(texto) if texto.startswith("{") else {"cmd": texto}
            except Exception:
                msg = {"cmd": texto}

            cmd = str(msg.get("cmd", "")).strip().lower()
            origem = remoto[0] if remoto else "?"

            # Responde ao Unity com o estado atual (alcance + calibracao).
            # O Unity escuta na mesma porta efemera de onde enviou, entao
            # isso nao precisa abrir nenhuma porta extra.
            try:
                resposta = montar_status(
                    self.calib_estado,
                    conectado=self.conectado,
                    somente_mot=getattr(self.args, "somente_mot", False),
                    udp_port=getattr(self.args, "udp_port", 0),
                    cmd_port=getattr(self.args, "cmd_port", CMD_PORT),
                    mensagem_extra="Ponte ativa.")
                sock.sendto(json.dumps(resposta).encode("utf-8"), remoto)
            except Exception as e:
                print(f"[cmd] falha ao responder status: {e}")

            if cmd in ("calibrar", "calibrar_imu", "calib", "recalibrar"):
                print(f"[cmd] calibracao solicitada por {origem}")
                self.q.put(("calibrar_cmd", origem))
            elif cmd in ("recentrar", "recentro", "centralizar", "recenter"):
                print(f"[cmd] recentrar solicitado por {origem}")
                self.q.put(("recentrar_cmd", origem))
            elif cmd in ("estado", "status", "ping"):
                print(f"[cmd] consulta de estado por {origem}")
                self.q.put(("status_ping",))
            else:
                print(f"[cmd] comando ignorado de {origem}: {texto[:80]}")

    def _fechar_listener_comandos(self):
        if self.cmd_sock is not None:
            try:
                self.cmd_sock.close()
            except Exception:
                pass
            self.cmd_sock = None

    def _set_teste(self, turn, forward):
        self.test_turn, self.test_forward = turn, forward
        self.act = "push" if forward else "neutral"
        self.pow = 1.0 if forward else 0.0
        self.last_mc = time.monotonic()
        self.last_head = time.monotonic()

    # -- conexao / calibragem ---------------------------------------------------------

    def conectar(self):
        if self.headset_thread and self.headset_thread.is_alive():
            return
        self.headset_stop = threading.Event()
        self.headset_thread = threading.Thread(
            target=headset_worker,
            args=(self.q, self.headset_stop, self.state, self.args),
            daemon=True)
        self.headset_thread.start()
        self.btn_conectar.config(state=tk.DISABLED)
        self.btn_desconectar.config(state=tk.DISABLED)
        self.q.put(("status", "Conectando ao Cortex...", YELLOW))

    def desconectar(self):
        if self.headset_stop:
            self.headset_stop.set()
        if self.headset_thread:
            self.headset_thread.join(timeout=2)
        self.headset_thread = None
        self.headset_stop = None
        self.conectado = False
        self.last_mc = self.last_head = None
        self.forward_atual = False
        self.focus_value = 0.0
        self.gate_open = False
        self.act, self.pow = "neutral", 0.0
        self.candidate = None
        self.cabeca = (0.0, 0.0, 0.0)
        self.udp.send("neutral", 0.0, False, 0.0, False, False, False,
                      time.monotonic())
        self.btn_conectar.config(state=tk.NORMAL)
        self.btn_desconectar.config(state=tk.DISABLED)
        self.q.put(("status", "Headset desconectado", GRAY))

    def calibrar(self, auto=False):
        if self.calibrating:
            return
        if not self.conectado:
            if not auto:
                messagebox.showwarning("Calibragem", "Conecte o headset primeiro.")
            self.calib_estado.update(
                ativa=False, ok=False,
                fase="HEADSET NÃO CONECTADO",
                instrucao="Conecte o headset no Cortex e tente de novo.",
                tempo="", mensagem="Calibração não iniciada: headset desconectado.")
            self.q.put(("status",
                        "Calibração pedida, mas o headset não está conectado.",
                        YELLOW))
            return
        self.calibrating = True
        self._zona_ativa = {"yaw": False, "pitch": False}
        self._wsad = {"yaw": 0.0, "pitch": 0.0}
        self.calib_estado.update(
            ativa=True, ok=False, fase="CALIBRANDO A IMU",
            instrucao=self.TEXTO_CAL, tempo="PREPARE-SE",
            mensagem="Calibração em andamento. Siga as instruções.")
        self.btn_cal.config(state=tk.DISABLED)
        self.calib_fase.config(text="CALIBRANDO A IMU", fg=BLUE)
        self.calib_instr.config(text=self.TEXTO_CAL, fg=FG)
        self.calib_passo_atual = 0
        self._atualizar_passos(0)
        self._desenhar_cabeca(0)
        self.calib_tempo.config(text="PREPARE-SE", fg=YELLOW)
        self.calib_live.config(text="Siga as instruções. Não clique em mais nada.", fg=GRAY)
        self.calib_info.config(text="Calibração guiada: 6 etapas")
        self.calib_bar.coords(self.calib_fill, 0, 0, 0, 12)
        if not auto:
            self.root.lift()
            self.root.attributes("-topmost", True)
            self.root.attributes("-topmost", True)
        threading.Thread(target=self._calibrate_thread, daemon=True).start()

    def _set_sinal(self, eixo):
        """Inverte um eixo ao vivo e persiste a escolha junto da calibração."""
        self.sinais[eixo] = -1.0 if self.invert_vars[eixo].get() else 1.0
        head.set_signs(**self.sinais)
        calib = self.state.get_head_calib()
        if calib is not None:
            self._salvar_calib(calib)
        self.q.put(("status", f"Eixo {eixo} "
                    f"{'invertido' if self.sinais[eixo] < 0 else 'normal'}", BLUE))

    # --- desenho do guia visual da calibração -----------------------------------

    def _atualizar_passos(self, indice):
        """Pinta a trilha de etapas: feitas em verde, atual em azul."""
        for i, lb in enumerate(self.step_labels):
            if indice >= 6 or (indice >= 0 and i < indice):
                lb.config(bg="#1d3a26", fg=GREEN)
            elif i == indice:
                lb.config(bg=BLUE, fg="white")
            else:
                lb.config(bg="#15151a", fg=GRAY)

    def _desenhar_cabeca(self, indice=0, check=False, erro=False):
        """Desenha cabeça + seta grande da direção pedida na etapa atual.

        indice: 0..5 fases, 6 concluído, -1 ocioso (aguardando calibração).
        check: movimento na direção esperada detectado -> seta verde + ✓.
        erro: falha na etapa atual -> desenho vermelho.
        """
        cv = getattr(self, "calib_visual", None)
        if cv is None:
            return
        cv.delete("all")
        if erro:
            cor = RED
        elif check or indice >= 6:
            cor = GREEN
        elif indice < 0:
            cor = GRAY
        else:
            cor = BLUE

        cx, cy = 106, 66
        tilt = math.radians(16.0) if indice == 5 else 0.0
        ct, st = math.cos(tilt), math.sin(tilt)

        def gira(x, y):
            return cx + x * ct - y * st, cy + x * st + y * ct

        # Pescoço (acompanha a inclinação).
        nx1, ny1 = gira(0, 34)
        nx2, ny2 = gira(0, 58)
        cv.create_line(nx1, ny1, nx2, ny2, fill="#2e2e38", width=12)

        # Cabeça: elipse rotacionada (inclina no passo do roll).
        pts = []
        for k in range(48):
            a = 2.0 * math.pi * k / 48
            pts.extend(gira(42 * math.cos(a), 48 * math.sin(a)))
        cv.create_polygon(pts, fill="#34343f", outline=cor, width=3)

        # Olhos acompanham a direção pedida.
        dx = {1: 5.0, 2: -5.0}.get(indice, 0.0)
        dy = {3: -4.0, 4: 4.0}.get(indice, 0.0)
        for ex in (-15.0, 15.0):
            ox, oy = gira(ex, -6)
            cv.create_oval(ox - 5, oy - 5, ox + 5, oy + 5,
                           fill=FG, outline="")
            px, py = gira(ex + dx, -6 + dy)
            cv.create_oval(px - 2, py - 2, px + 2, py + 2,
                           fill="#1b1b22", outline="")

        # Nariz e boca.
        cv.create_line(*gira(0, 4), *gira(0, 15), fill=cor, width=3)
        cv.create_line(*gira(-10, 25), *gira(10, 25), fill=cor, width=2)

        # Seta/alvo da direita.
        ax, ay = 340, 66
        if indice == 6:
            cv.create_text(ax, ay, text="✓", fill=GREEN,
                           font=("Arial", 52, "bold"))
            cv.create_text(ax, ay + 44, text="CALIBRADO",
                           fill=GREEN, font=("Arial", 9, "bold"))
        elif indice == 1:
            cv.create_line(250, ay, 440, ay, fill=cor, width=8,
                           arrow=tk.LAST, arrowshape=(16, 20, 8))
            cv.create_text(ax, 22, text="VIRE À DIREITA", fill=cor,
                           font=("Arial", 10, "bold"))
        elif indice == 2:
            cv.create_line(440, ay, 250, ay, fill=cor, width=8,
                           arrow=tk.LAST, arrowshape=(16, 20, 8))
            cv.create_text(ax, 22, text="VIRE À ESQUERDA", fill=cor,
                           font=("Arial", 10, "bold"))
        elif indice == 3:
            cv.create_line(ax, 108, ax, 22, fill=cor, width=8,
                           arrow=tk.LAST, arrowshape=(16, 20, 8))
            cv.create_text(ax, 118, text="OLHE PARA CIMA", fill=cor,
                           font=("Arial", 10, "bold"))
        elif indice == 4:
            cv.create_line(ax, 22, ax, 108, fill=cor, width=8,
                           arrow=tk.LAST, arrowshape=(16, 20, 8))
            cv.create_text(ax, 118, text="OLHE PARA BAIXO", fill=cor,
                           font=("Arial", 10, "bold"))
        elif indice == 5:
            cv.create_line(255, 20, 320, 26, 390, 62, 372, 104,
                           smooth=True, fill=cor, width=8,
                           arrow=tk.LAST, arrowshape=(16, 20, 8))
            cv.create_text(ax, 118, text="INCLINE A CABEÇA", fill=cor,
                           font=("Arial", 10, "bold"))
        else:
            cv.create_oval(ax - 34, ay - 34, ax + 34, ay + 34,
                           outline=cor, width=2)
            cv.create_line(ax, ay - 46, ax, ay + 46, fill=cor, width=1)
            cv.create_line(ax - 46, ay, ax + 46, ay, fill=cor, width=1)
            cv.create_text(ax, ay + 55, text=("AGUARDANDO" if indice < 0 else "OLHE RETO"),
                           fill=cor, font=("Arial", 9, "bold"))

        if check and indice != 6:
            cv.create_oval(430, 6, 462, 38, fill=GREEN, outline="")
            cv.create_text(446, 22, text="✓", fill="white",
                           font=("Arial", 14, "bold"))

    # --- calibração por quaternion (uma pose, sem gestos) -------------------------

    def _salvar_calib(self, calib, debug=None):
        """Persiste calibração + sinais. Falha nunca apaga uma calibração boa."""
        if calib is not None:
            try:
                with open(CALIB_FILE, "w", encoding="utf-8") as fh:
                    json.dump({"head": calib, "sinais": self.sinais}, fh)
            except Exception as e:
                self.q.put(("status", f"Calibração ativa, mas não salva: {e}", YELLOW))
        if debug is not None:
            try:
                with open(CALIB_DEBUG_FILE, "w", encoding="utf-8") as fh:
                    json.dump(debug, fh)
            except Exception:
                pass

    def _calibrate_thread(self):
        """Um clique: neutra + 5 direções. Descobre o sinal de cada eixo."""
        amostras = {}
        diag = {}
        ref = None
        medidas = []
        try:
            # Descarta a transição do clique (a mão estava mexendo no mouse).
            self.state.take_samples()
            time.sleep(0.25)
            self.state.take_samples()

            for indice, (titulo, instr, duracao, eixo, alvo) in enumerate(self.FASES_CAL):
                if self.headset_stop is not None and self.headset_stop.is_set():
                    raise RuntimeError("Conexao encerrada durante a calibragem")

                self.q.put(("calib_visual", indice))
                self.q.put(("calib_check", False))
                self.q.put(("calib_fase", titulo, instr, BLUE))
                self.q.put(("calib_tempo", "PREPARE-SE", YELLOW))
                self.q.put(("calib_progress", 0.0, 0, duracao, BLUE))
                # Descarta o movimento de transição entre uma fase e outra.
                self.state.take_samples()
                time.sleep(0.20)
                self.state.take_samples()

                # Contagem 3-2-1: dá tempo de assumir a pose antes de medir.
                for n in (3, 2, 1):
                    self.q.put(("calib_tempo", str(n), YELLOW))
                    time.sleep(0.45)
                self.state.take_samples()

                inicio = time.monotonic()
                coletadas = []
                while True:
                    decorrrido = time.monotonic() - inicio
                    restante = max(0.0, duracao - decorrrido)
                    coletadas.extend(self.state.take_samples())

                    if eixo is None and ref is None and len(coletadas) >= 10:
                        try:
                            ref = head.referencia(
                                coletadas[-10:], self.state.mot_cols)
                        except Exception:
                            ref = None

                    if len(coletadas) >= 10 and ref is not None:
                        try:
                            a = head.angulos_relativos(
                                coletadas[-10:], self.state.mot_cols, ref)
                            if eixo is None:
                                vivo = (f"estabilidade  yaw {a['yaw']:+.1f}°  "
                                        f"pitch {a['pitch']:+.1f}°  "
                                        f"roll {a['roll']:+.1f}°  — NÃO mexa")
                            else:
                                certo = abs(a[eixo]) >= 2.0 and a[eixo] * alvo > 0
                                vivo = (f"medido  {eixo} {a[eixo]:+.1f}°   "
                                        f"esperado: "
                                        f"{'CRESCENTE (+)' if alvo > 0 else 'DECRESCENTE (-)'}"
                                        f"{'   ✓ movimento detectado' if certo else ''}")
                                self.q.put(("calib_check", certo))
                        except Exception:
                            vivo = "Capturando quaternion..."
                    else:
                        vivo = "Capturando quaternion..."

                    self.q.put(("calib_tempo", f"{restante:.1f} s",
                                GREEN if restante < duracao * 0.5 else YELLOW))
                    self.q.put(("calib_live", vivo, BLUE))
                    self.q.put(("calib_progress",
                                min(1.0, decorrrido / duracao),
                                len(coletadas), restante, BLUE))
                    if restante <= 0.0:
                        break
                    time.sleep(0.04)

                if len(coletadas) < 8:
                    raise RuntimeError(
                        "Poucas amostras do headset. Verifique se ele está "
                        "conectado e se o stream 'mot' está ativo.")

                if eixo is None:
                    amostras["neutro"] = coletadas
                    ref = head.calibrate(amostras, self.state.mot_cols, diag)
                    self.state.set_head_calib(ref)
                    self.q.put(("status",
                                "Neutra capturada. Agora siga as direções.", BLUE))
                    continue

                # Fases de GRAVIDADE para o drive (modo só IMU):
                # 4 = olhe para baixo (frente), 5 = incline à direita.
                if indice == 4:
                    amostras["frente"] = coletadas
                elif indice == 5:
                    amostras["direita"] = coletadas

                a = head.angulos_relativos(
                    coletadas[-12:], self.state.mot_cols, ref)
                valor = a[eixo]
                if abs(valor) >= 2.0:
                    necessario = 1.0 if valor * alvo > 0 else -1.0
                    medidas.append((eixo, valor, alvo, necessario))
                    self.sinais[eixo] = necessario
                    head.set_signs(**self.sinais)
                    self.q.put(("status",
                                f"{eixo}: {'normal' if necessario > 0 else 'invertido'} "
                                f"(medido {valor:+.1f}°)", GREEN))
                else:
                    self.q.put(("status",
                                f"{eixo}: movimento fraco ({valor:+.1f}°), "
                                "sinal mantido", YELLOW))

            # Votação: direita e esquerda devem concordar para o yaw.
            resumo = []
            for eixo in ("yaw", "pitch", "roll"):
                votos = [n for ex, _, _, n in medidas if ex == eixo]
                if votos:
                    sinal = 1.0 if sum(votos) > 0 else -1.0
                    self.sinais[eixo] = sinal
                    resumo.append(f"{eixo} "
                                  f"{'normal' if sinal > 0 else 'invertido'}")
                else:
                    resumo.append(f"{eixo} mantido")
            head.set_signs(**self.sinais)

            # Calibração por GRAVIDADE (drive do modo só IMU). Reaproveita as
            # fases neutro / olhe-para-baixo / incline-à-direita já capturadas.
            # Geometria real da cadeira: sem cross-coupling e sem deriva.
            try:
                tilt_calib, tilt_info = tilt.calibrar_robusto(
                    amostras, self.state.mot_cols)
                ref["tilt"] = dict(tilt_calib)
                ref["tilt"]["info"] = tilt_info
                self.state.set_head_calib(ref)
                resumo.append("drive por gravidade OK")
            except ValueError as e:
                self.q.put(("status",
                            "Drive por gravidade não calibrado: " + str(e)
                            + " — recalibre inclinando mais.", YELLOW))

            debug = {"fases": [f[0] for f in self.FASES_CAL],
                     "medidas": medidas, "diag": diag,
                     "amostras_por_fase": {k: len(v)
                                           for k, v in amostras.items()}}
            self._salvar_calib(ref, debug)
            self.q.put(("calib_sinais", dict(self.sinais)))
            self.q.put(("calib_visual", 6))
            self.q.put(("calib_tempo", "PRONTO", GREEN))
            self.q.put(("calib_fase", "CALIBRAÇÃO CONCLUÍDA",
                        "Sinais ajustados: " + " | ".join(resumo), GREEN))
            self.q.put(("calib_live",
                        "Um clique ajustou todas as direções. "
                        "O corpo agora acompanha o olhar.", GREEN))
            self.q.put(("calib_progress", 1.0, 0, 0.0, GREEN))
            self.q.put(("status", "IMU calibrada: " + " | ".join(resumo), GREEN))
            self.calib_estado.update(
                ativa=False, ok=True, fase="CALIBRAÇÃO CONCLUÍDA",
                instrucao="Sinais ajustados: " + " | ".join(resumo),
                tempo="PRONTO", mensagem="IMU calibrada.")
        except Exception as e:
            traceback.print_exc()
            self._salvar_calib(None, {"amostras": amostras, "diag": diag,
                                      "erro": str(e)})
            self.q.put(("calib_erro",))
            self.q.put(("calib_tempo", "ERRO", RED))
            self.q.put(("calib_fase", "FALHA NA CALIBRAÇÃO", str(e), RED))
            self.q.put(("status", f"Falha na calibragem: {e}", RED))
            self.calib_estado.update(
                ativa=False, ok=False, fase="FALHA NA CALIBRAÇÃO",
                instrucao=str(e), tempo="ERRO",
                mensagem="Falha na calibragem.")
        finally:
            self.calibrating = False
            self.q.put(("calib_done",))


    def _comandos_cabeca(self, bruto):
        """Orientação contínua -> comandos com zona neutra e histerese.

        Retorna (principal, imu):
        - principal: yaw analógico com zona neutra (o modo imagética gira a
          cadeira pelo yaw), pitch/roll contínuos para a câmera.
        - imu: WSAD digital (-1/0/+1) para o modo 'só IMU' (pitch = W/S,
          yaw = A/D). Na zona neutra é SEMPRE zero, então a cadeira não anda
          por deriva nem por uma inclinação pequena e involuntária.
        """
        y, p, r = bruto
        # Velocity-gating: a ENTRADA de um comando exige gesto deliberado
        # (bloqueia drift lento). Depois de ativo, o comando se sustenta
        # enquanto a cabeça continuar inclinada — pode ficar parada inclinada
        # que a cadeira continua andando; só solta ao voltar ao neutro.
        limiar_y = max(0.01, float(getattr(self.args, "yaw_limiar", 0.20)))
        limiar_p = max(0.01, float(getattr(self.args, "pitch_limiar", 0.25)))
        solta_y = max(0.01, float(getattr(self.args, "yaw_solta",
                                            limiar_y * 0.55)))
        solta_p = max(0.01, float(getattr(self.args, "pitch_solta",
                                            limiar_p * 0.55)))
        vel_y = getattr(self, "cabeca_vel_yaw", 0.0)
        vel_p = getattr(self, "cabeca_vel_pitch", 0.0)

        # WSAD digital com histerese. Cada eixo é independente: virar a
        # cabeça (yaw) não dispara frente (pitch) e vice-versa.
        self._wsad["yaw"] = eixo_wsad_gate(
            y, self._wsad["yaw"], limiar_y * 1.4, solta_y, vel_y)
        self._wsad["pitch"] = eixo_wsad_gate(
            p, self._wsad["pitch"], limiar_p * 1.4, solta_p, vel_p)

        # Nada ativo e cabeça parada: saída exatamente zero (anti-drift).
        if (self._wsad["yaw"] == 0.0 and self._wsad["pitch"] == 0.0
                and vel_y < 2.0 and vel_p < 2.0):
            self._zona_ativa["yaw"] = False
            self._zona_ativa["pitch"] = False
            return (0.0, 0.0, 0.0), (0.0, 0.0, 0.0)

        # Yaw analógico (zona neutra) para a porta principal / modo EMOTIV.
        yz, self._zona_ativa["yaw"] = zona_neutra(
            y, self._zona_ativa["yaw"], limiar_y * 1.4, solta_y)
        if self._wsad["yaw"] == 0.0:
            self._zona_ativa["yaw"] = False
            yz = 0.0
        return (yz, p, r), (self._wsad["yaw"], self._wsad["pitch"], 0.0)

    def recentrar(self):
        """Neutro = pose atual. Solta qualquer comando preso na hora."""
        self.state.pedir_recentrar()
        self._zona_ativa = {"yaw": False, "pitch": False}
        self._wsad = {"yaw": 0.0, "pitch": 0.0}
        self.cabeca = (0.0, 0.0, 0.0)
        self._cabeca_smooth = None
        self.cabeca_vel = 0.0
        self.q.put(("status",
                    "Recentrando: olhe reto à frente e não mexa a cabeça.", BLUE))

    def parar(self):
        self.q.put(("status", "Parada manual", YELLOW))
        self.candidate = None
        self.udp.send("neutral", 0.0, False, 0.0, False, False, False,
                      time.monotonic())

    def _tick(self):
        now = time.monotonic()
        dt, self.last_tick = now - self.last_tick, now
        try:
            while True:
                msg = self.q.get_nowait()
                if msg[0] == "status":
                    self.status.config(text=msg[1], fg=msg[2])
                elif msg[0] == "mc":
                    _, self.act, powv, _, ts = msg
                    self.pow = powv if powv is not None else 0.0
                    self.last_mc = ts
                elif msg[0] == "auto_calib":
                    self.calib_fase.config(text="IMU: CALIBRANDO SOZINHA", fg=BLUE)
                    self.calib_instr.config(text=self.TEXTO_CAL, fg=FG)
                    self.root.after(700, lambda: self.calibrar(auto=True))
                elif msg[0] == "calibrar_cmd":
                    # Pedido vindo do botão in-game (UDP). Roda no thread do Tk.
                    self.calibrar(auto=True)
                elif msg[0] == "recentrar_cmd":
                    self.recentrar()
                elif msg[0] == "status_ping":
                    self.calib_estado["mensagem"] = "Ponte ativa."
                elif msg[0] == "head":
                    novo = (float(msg[1]), float(msg[2]), float(msg[3]))
                    # Filtro passa-baixa (EMA) para suavizar tremor: responde a
                    # movimento claro e ignora ruido de alta frequencia.
                    tau = float(getattr(self.args, "suavizacao", 0.15))
                    agora = msg[4] if len(msg) > 4 else time.monotonic()
                    if tau <= 0:
                        self._cabeca_smooth = novo
                    elif (getattr(self, "_cabeca_smooth", None) is None
                            or self.last_head is None):
                        self._cabeca_smooth = novo
                    else:
                        dt = max(1e-3, agora - self.last_head)
                        alpha = dt / (tau + dt)
                        self._cabeca_smooth = tuple(
                            alpha * n + (1.0 - alpha) * s
                            for n, s in zip(novo, self._cabeca_smooth))
                    self.cabeca = self._cabeca_smooth
                    self.cabeca_vel = msg[5] if len(msg) > 5 else 0.0
                    self.cabeca_vel_yaw = msg[6] if len(msg) > 6 else 0.0
                    self.cabeca_vel_pitch = msg[7] if len(msg) > 7 else 0.0
                    self.last_head = agora
                elif msg[0] == "drive":
                    # Comando analógico já filtrado na thread do Cortex.
                    _, self.drive_pitch, self.drive_turn, self.drive_ts = msg
                elif msg[0] == "imu_debug":
                    # Gravado aqui (thread da GUI), não no loop de 64 Hz.
                    try:
                        with open(IMU_DEBUG_FILE, "w", encoding="utf-8") as fh:
                            json.dump(msg[1], fh)
                    except Exception:
                        pass
                elif msg[0] == "focus":
                    if self.usar_foco:
                        self.focus_value = float(msg[1])
                        self.gate_open = bool(msg[2])
                    else:
                        # Foco desligado: trava sempre aberta.
                        self.focus_value = 1.0
                        self.gate_open = True
                elif msg[0] == "calib_fase":
                    _, titulo, texto, cor = msg
                    self.calib_fase.config(text=titulo, fg=cor)
                    self.calib_instr.config(text=texto, fg=FG)
                    self.calib_estado["fase"] = titulo
                    if texto:
                        self.calib_estado["instrucao"] = texto
                elif msg[0] == "calib_visual":
                    self.calib_passo_atual = msg[1]
                    self._calib_check_estado = False
                    self._atualizar_passos(self.calib_passo_atual)
                    self._desenhar_cabeca(self.calib_passo_atual)
                elif msg[0] == "calib_check":
                    novo = bool(msg[1])
                    if novo != getattr(self, "_calib_check_estado", None):
                        self._calib_check_estado = novo
                        self._desenhar_cabeca(self.calib_passo_atual,
                                              check=novo)
                elif msg[0] == "calib_erro":
                    self._desenhar_cabeca(self.calib_passo_atual, erro=True)
                    if 0 <= self.calib_passo_atual < len(self.step_labels):
                        self.step_labels[self.calib_passo_atual].config(
                            bg="#3a1d1d", fg=RED)
                elif msg[0] == "calib_sinais":
                    for eixo, valor in msg[1].items():
                        if eixo in self.invert_vars:
                            self.invert_vars[eixo].set(valor < 0)
                elif msg[0] == "calib_tempo":
                    _, texto, cor = msg
                    self.calib_tempo.config(text=texto, fg=cor)
                    self.calib_estado["tempo"] = texto
                elif msg[0] == "calib_live":
                    _, texto, cor = msg
                    self.calib_live.config(text=texto, fg=cor)
                elif msg[0] == "calib_progress":
                    _, fracao, amostras, restante, cor = msg
                    self.calib_bar.coords(self.calib_fill, 0, 0, 480 * fracao, 12)
                    self.calib_bar.itemconfig(self.calib_fill, fill=cor)
                    self.calib_info.config(
                        text=f"{amostras} amostras  |  {restante:.1f}s restantes")
                elif msg[0] == "calib_done":
                    self.calib_estado["ativa"] = False
                    if hasattr(self, "btn_cal"):
                        self.btn_cal.config(state=tk.NORMAL)
                elif msg[0] == "headset":
                    self.conectado = msg[1]
                    self.btn_conectar.config(state=tk.DISABLED if msg[1] else tk.NORMAL)
                    self.btn_desconectar.config(state=tk.NORMAL if msg[1] else tk.DISABLED)
        except queue.Empty:
            pass

        # A imagética NÃO depende da IMU: basta o stream 'com' estar fresco.
        # A cabeça depende somente do stream 'mot' + quaternion calibrado.
        calibrado = self.state.get_head_calib() is not None

        if self.args.teste:
            sinal_vivo = imu_vivo = calibrado = True
            forward = self.test_forward
            turn = self.test_turn
            # No modo EMOTIV/IMU (WSAD), pitch = W/S e yaw = A/D.
            cabeca = (self.test_turn, 1.0 if self.test_forward else 0.0, 0.0)
            cabeca_imu = cabeca
            self.cabeca_vel = 10.0
        else:
            imu_vivo = (self.last_head is not None
                        and now - self.last_head <= STALE_S)
            turn = 0.0  # o corpo gira junto com o olhar (CameraHeightFix)

            if self.args.somente_mot:
                # Modo "cadeira real": a ponte JÁ calculou o comando analógico
                # a 64 Hz na thread do Cortex (FiltroDirecao), com a mesma
                # lógica do controle_imu.py. Aqui só publicamos o último
                # comando — sem mediana/dwell/EMA duplicados no Unity.
                sinal_vivo = imu_vivo and calibrado
                drive_vivo = (self.drive_ts is not None
                              and now - self.drive_ts <= 0.5)
                if sinal_vivo and drive_vivo:
                    turn_cmd = float(self.drive_turn)
                    pitch_cmd = float(self.drive_pitch)
                else:
                    turn_cmd = pitch_cmd = 0.0
                # Campo 'yaw' do pacote = giro; 'pitch' = frente/ré.
                cabeca = (turn_cmd, pitch_cmd, 0.0)
                cabeca_imu = cabeca
                forward = False
                self.candidate = None
            else:
                bruto = (self.cabeca if (imu_vivo and calibrado)
                         else (0.0, 0.0, 0.0))
                cabeca, cabeca_imu = self._comandos_cabeca(bruto)
                # A porta 5007 (modo "só IMU") usa o comando analógico da
                # cadeira real, igual ao modo somente-mot. A porta 5005
                # (imagética) continua com o comando calculado acima.
                drive_vivo = (self.drive_ts is not None
                              and now - self.drive_ts <= 0.5)
                if drive_vivo and imu_vivo and calibrado:
                    cabeca_imu = (float(self.drive_turn),
                                  float(self.drive_pitch), 0.0)
                sinal_vivo = (self.last_mc is not None
                              and now - self.last_mc <= STALE_S)
                if not sinal_vivo or self.pow < self.args.pow_off:
                    forward = False
                    self.candidate = None
                else:
                    alvo = str(self.act).strip().lower()
                    if alvo in ACOES_FRENTE and self.pow >= self.args.pow_on:
                        if alvo != self.candidate:
                            self.candidate, self.candidate_since = alvo, now
                        forward = (now - self.candidate_since >= self.args.dwell)
                    else:
                        forward = False
                        self.candidate = None

        self.forward_atual = forward
        self.cabeca_imu_atual = cabeca_imu
        # 'ativa' sempre reflete a thread de calibração, mesmo que a janela
        # Python não esteja visível para o usuário.
        self.calib_estado["ativa"] = bool(self.calibrating)
        self.calib_estado["ok"] = bool(calibrado)
        # Trava de segurança por foco (replicado da cadeira real): a cadeira
        # só se move quando o usuário está focado. Sem foco, para.
        # Desligada por padrão (--usar-foco para ativar).
        if self.usar_foco and not getattr(self, "gate_open", True):
            forward = False
            turn = 0.0
            cabeca = (0.0, 0.0, 0.0)
            cabeca_imu = (0.0, 0.0, 0.0)
            self.focus_txt.config(
                text=f"Foco: {getattr(self, 'focus_value', 0.0):.2f}  |  "
                     f"trava de seguranca: fechada",
                fg=RED)

        self.udp.send(self.act, self.pow, forward, turn,
                      sinal_vivo, imu_vivo, calibrado, now, cabeca,
                      self.calib_estado, cabeca_imu,
                      focus=getattr(self, "focus_value", 0.0),
                      gate_open=getattr(self, "gate_open", True))
        # Diagnóstico do comando efetivamente enviado à cadeira. A pasta fica
        # no OneDrive, então gravamos no máximo 2x/s (antes era a cada frame).
        if now - self._debug_desde >= 0.5:
            self._debug_desde = now
            try:
                with open(os.path.join(BASE_DIR, "cadeira_debug.json"), "w",
                          encoding="utf-8") as fh:
                    json.dump({
                        "t": time.strftime("%H:%M:%S"),
                        "cabeca_vel": getattr(self, "cabeca_vel", None),
                        "focus": getattr(self, "focus_value", None),
                        "gate_open": getattr(self, "gate_open", None),
                        "cabeca_principal": cabeca,
                        "cabeca_imu": cabeca_imu,
                        "drive": [self.drive_turn, self.drive_pitch],
                        "forward": bool(forward),
                        "turn": turn,
                        "sinal_vivo": bool(sinal_vivo),
                        "imu_vivo": bool(imu_vivo),
                        "calibrado": bool(calibrado),
                    }, fh)
            except Exception:
                pass

        alvo = self.pow if sinal_vivo else 0.0
        self.shown += (alvo - self.shown) * min(1.0, dt * 6)
        self._render(sinal_vivo, imu_vivo, calibrado, forward, turn, cabeca)
        self.root.after(FRAME_MS, self._tick)

    def _render(self, sinal_vivo, imu_vivo, calibrado, forward, turn, cabeca):
        if self.args.teste:
            texto, cor = ("FRENTE + VIRANDO" if forward and turn else
                          "FRENTE" if forward else
                          "VIRANDO" if turn else "PARADO"), GREEN if (forward or turn) else YELLOW
        elif not self.conectado:
            if self.headset_thread and self.headset_thread.is_alive():
                texto, cor = "CONECTANDO...", YELLOW
            else:
                texto, cor = "HEADSET DESCONECTADO", GRAY
        elif not calibrado:
            texto, cor = "CALIBRE A IMU", YELLOW
        elif not sinal_vivo:
            texto, cor = ("SEM IMU" if self.args.somente_mot
                          else "SEM IMAGETICA"), RED
        elif not imu_vivo:
            texto, cor = "SEM IMU", RED
        elif self.args.somente_mot:
            yi, pi, _ = getattr(self, "cabeca_imu_atual", (0.0, 0.0, 0.0))
            sufixo = " + DIREITA" if yi > 0.01 else " + ESQUERDA" if yi < -0.01 else ""
            if pi > 0.01:
                texto, cor = "FRENTE" + sufixo, GREEN
            elif pi < -0.01:
                texto, cor = "RÉ" + sufixo, GREEN
            elif yi > 0.01:
                texto, cor = "VIRANDO DIREITA", GREEN
            elif yi < -0.01:
                texto, cor = "VIRANDO ESQUERDA", GREEN
            else:
                texto, cor = "PARADO - incline a cabeca", YELLOW
        elif not self.args.somente_mot and self.pow < self.args.pow_off:
            texto, cor = "PARADO - aumente a forca", YELLOW
        elif not forward and self.candidate is not None:
            texto, cor = "CONFIRMANDO FRENTE...", YELLOW
        elif forward and turn > 0:
            texto, cor = "FRENTE + DIREITA", GREEN
        elif forward and turn < 0:
            texto, cor = "FRENTE + ESQUERDA", GREEN
        elif forward:
            texto, cor = "FRENTE", GREEN
        elif turn > 0:
            texto, cor = "VIRANDO DIREITA", GREEN
        elif turn < 0:
            texto, cor = "VIRANDO ESQUERDA", GREEN
        else:
            texto, cor = ("PARADO - incline a cabeca" if self.args.somente_mot
                          else "PARADO - pense em FRENTE"), YELLOW

        self.state_label.config(text=texto, fg=cor)

        # Barra de modulação: quanto maior a força, mais verde e mais longa.
        cor_barra = mix(RED, GREEN, self.shown)
        self.bar.coords(self.fill, 0, 0, 520 * self.shown, 30)
        self.bar.itemconfig(self.fill, fill=cor_barra)
        self.pct.config(text=f"{self.shown * 100:.0f} %  (pow {self.pow:.2f})",
                        fg=cor_barra)

        if self.args.somente_mot:
            # No modo 3 'cabeca' é o comando; mostramos os ângulos reais
            # (suavizados só para diagnóstico).
            y, p, r = getattr(self, "cabeca", (0.0, 0.0, 0.0))
        else:
            y, p, r = cabeca
        gy, gp, gr = (y * head.FAIXAS["yaw"],
                      p * head.FAIXAS["pitch"],
                      r * head.FAIXAS["roll"])
        lado = "direita" if gy > 1 else "esquerda" if gy < -1 else "centro"
        yi, pi, _ = getattr(self, "cabeca_imu_atual", (0.0, 0.0, 0.0))
        comando = "FRENTE" if pi > 0.01 else "RÉ" if pi < -0.01 else "parada"
        if yi > 0.01:
            comando += " + direita"
        elif yi < -0.01:
            comando += " + esquerda"
        self.eixos_txt.config(
            text=(f"yaw {gy:+.0f}° ({lado})   pitch {gp:+.0f}°   roll {gr:+.0f}°\n"
                  f"comando p/ cadeira (só IMU): {comando}"),
            fg=GREEN if (imu_vivo and calibrado) else GRAY)
        if getattr(self, "usar_foco", False):
            foco = getattr(self, "focus_value", 0.0)
            trava = "ABERTA" if getattr(self, "gate_open", False) else "fechada"
            cor_foco = GREEN if getattr(self, "gate_open", False) else RED
            self.focus_txt.config(
                text=f"Foco: {foco:.2f}  |  trava de seguranca: {trava}",
                fg=cor_foco)
        else:
            self.focus_txt.config(
                text="Foco: desligado (controle só pela IMU)",
                fg=GRAY)

    def close(self):
        self._fechar_listener_comandos()
        if not self.args.teste:
            self.desconectar()
        self.udp.close()
        self.root.destroy()


def main():
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--udp-ip", default="127.0.0.1",
                    help="IP do Unity (ex.: 127.0.0.1 ou IP do Quest)")
    ap.add_argument("--udp-port", type=int, default=5005)
    ap.add_argument("--udp-port-extra", default="5007",
                    help="Porta(s) adicional(is) do Unity, separadas por "
                         "virgula. Padrao 5007 para o modo 'IMU da cabeca'. "
                         "Use 0 para desligar.")
    ap.add_argument("--cmd-port", type=int, default=CMD_PORT,
                    help="Porta UDP que recebe o botao 'Calibrar IMU' do Unity "
                         f"(padrao {CMD_PORT})")
    ap.add_argument("--teste", action="store_true",
                    help="Modo manual, sem headset")
    ap.add_argument("--somente-mot", action="store_true",
                    help="Usa apenas o stream 'mot' (IMU), como controle_imu.py; "
                         "nao inscreve nem usa imagetica ('com')")
    ap.add_argument("--pitch-limiar", type=float, default=0.15,
                    help="WSAD: inclinacao para ativar W/S (0.15 ~= 3.0 graus)")
    ap.add_argument("--pitch-solta", type=float, default=0.08,
                    help="WSAD: volta ao neutro para desativar W/S")
    ap.add_argument("--yaw-limiar", type=float, default=0.15,
                    help="WSAD: olhar para o lado para ativar A/D (0.15 ~= 6.75 graus)")
    ap.add_argument("--yaw-solta", type=float, default=0.08,
                    help="WSAD: volta ao neutro para desativar A/D")
    ap.add_argument("--drive-libera", type=float, default=15.0,
                    help="Modo só IMU: inclinação (graus) para começar a andar")
    ap.add_argument("--drive-solta", type=float, default=9.0,
                    help="Modo só IMU: inclinação (graus) para voltar ao neutro")
    ap.add_argument("--drive-max", type=float, default=35.0,
                    help="Modo só IMU: inclinação (graus) que dá velocidade máxima")
    ap.add_argument("--drive-margem", type=float, default=5.0,
                    help="Modo só IMU: margem (graus) para trocar de eixo")
    ap.add_argument("--drive-dwell", type=float, default=0.12,
                    help="Modo só IMU: tempo (s) para confirmar a direção")
    ap.add_argument("--drive-media", type=int, default=5,
                    help="Modo só IMU: amostras da mediana de ângulos")
    ap.add_argument("--drive-janela", type=int, default=5,
                    help="Modo só IMU: quaternions na janela curta")
    ap.add_argument("--auto-conectar", action="store_true",
                    help="Conecta ao Cortex e calibra a IMU automaticamente")
    ap.add_argument("--pow-on", type=float, default=0.55,
                    help="Força mínima para autorizar FRENTE")
    ap.add_argument("--pow-off", type=float, default=0.35,
                    help="Abaixo disso, parada imediata (histerese)")
    ap.add_argument("--dwell", type=float, default=0.5,
                    help="Segundos que o comando deve se manter")
    ap.add_argument("--tilt-threshold", type=float, default=15.0,
                    help="Limiar de inclinação da IMU em graus")
    ap.add_argument("--head-range", type=float, default=35.0,
                    help="Graus que geram deflexão máxima (yaw/pitch/roll = 1.0)")
    ap.add_argument("--focus-on", type=float, default=0.5,
                    help="Foco minimo para liberar movimento (trava de seguranca, "
                         "replicado da cadeira real)")
    ap.add_argument("--focus-off", type=float, default=0.35,
                    help="Foco abaixo disso fecha a trava (histerese)")
    ap.add_argument("--usar-foco", action="store_true",
                    help="Ativa a trava de segurança por foco (replicado da "
                         "cadeira real). Por padrão desligado: controle só "
                         "pela IMU.")
    ap.add_argument("--deriva-tau", type=float, default=15.0,
                    help="Constante de tempo (s) da compensação EMA de deriva. "
                         "0 = desligada (usa apenas o recentrar automático).")
    ap.add_argument("--suavizacao", type=float, default=0.15,
                    help="Filtro passa-baixa (EMA) sobre a orientacao da cabeca "
                         "(segundos). Maior = mais suave/lento, menor = mais "
                         "responsivo. 0 desliga a suavizacao.")
    ap.add_argument("--estabilidade", type=float, default=4.0,
                    help="Segundos de cabeça estável antes de recentrar o "
                         "neutro automaticamente. 0 desliga o recentrar "
                         "automático.")
    args = ap.parse_args()

    if not 0 <= args.pow_off < args.pow_on <= 1:
        ap.error("Exija 0 <= pow-off < pow-on <= 1")
    if not 0 <= args.focus_off < args.focus_on <= 1:
        ap.error("Exija 0 <= focus-off < focus-on <= 1")
    if (not 0 <= args.pitch_limiar < 1 or not 0 <= args.yaw_limiar < 1
            or not 0 <= args.pitch_solta < args.pitch_limiar
            or not 0 <= args.yaw_solta < args.yaw_limiar):
        ap.error("Os limiares WSAD devem ficar entre 0 e 1, "
                 "com solta < limiar")
    if not 0 <= args.drive_solta < args.drive_libera < args.drive_max:
        ap.error("Exija 0 <= drive-solta < drive-libera < drive-max")

    App(args).root.mainloop()


if __name__ == "__main__":
    main()
