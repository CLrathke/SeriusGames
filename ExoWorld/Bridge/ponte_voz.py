# -*- coding: utf-8 -*-
"""
Ponte de voz -> Unity (UDP/JSON v4), no mesmo contrato do AdaptadorVozUdp.

Pacote enviado (20 vezes por segundo):
  {"v":4,"seq":n,"t":...,"device":"voz","source":"speech","cmd":"frente",
   "forward":true,"backward":false,"turn":0.0,
   "iniciar":false,"parar":false,"vivo":true,"quality":1.0}

Comandos em portugues (sem acento tambem funciona):
  frente / para frente / pra frente / avanca / vai / anda
  tras / para tras / re / volta
  esquerda / vira a esquerda
  direita / vira a direita
  para / pare / parar / pausa / stop
  inicia / iniciar / comeca / start

Motores:
  --motor auto    (padrao) usa Vosk se --vosk-model existir; senao Google; senao texto
  --motor vosk    reconhecimento offline (precisa de vosk + sounddevice + modelo)
  --motor google  reconhecimento online (precisa de SpeechRecognition + PyAudio)
  --motor texto   digite os comandos no terminal (nao precisa de microfone)

Exemplos:
  python ponte_voz.py
  python ponte_voz.py --motor texto
  python ponte_voz.py --motor vosk --vosk-model C:\\vosk\\modelo-pt
  python ponte_voz.py --udp-ip 192.168.0.10 --udp-port 5006

Instalacao tipica:
  pip install sounddevice            (Vosk)
  pip install vosk
  pip install SpeechRecognition pyaudio   (Google)
"""

import argparse
import json
import os
import queue
import re
import socket
import threading
import time
import unicodedata

# ---------------------------------------------------------------------------
# Estado compartilhado (thread de reconhecimento -> thread de envio)
# ---------------------------------------------------------------------------

trava = threading.Lock()
parar = threading.Event()

estado = {
    "forward_ate": 0.0,
    "backward_ate": 0.0,
    "turn": 0.0,
    "turn_ate": 0.0,
    "iniciar_ate": 0.0,
    "parar_ate": 0.0,
    "cmd": "",
}

# Duracoes (segundos). Ajuste pela linha de comando.
HOLD_FRENTE = 2.0
HOLD_TRAS = 2.0
HOLD_GIRO = 0.7
HOLD_PULSO = 0.4


def normalizar(texto):
    """Minusculas, sem acentos e com espacos simples."""
    if not texto:
        return ""
    texto = unicodedata.normalize("NFKD", texto)
    texto = "".join(c for c in texto if not unicodedata.combining(c))
    return " ".join(texto.lower().split())


def contem(texto, palavras):
    """Casa palavras/frases inteiras (evita 're' dentro de 'frente')."""
    return any(re.search(r"\b" + re.escape(p) + r"\b", texto) for p in palavras)


# Ordem importa: "para tras"/"para frente" antes de "para" (parar).
COMANDOS = (
    # "back" costuma ser confundido pelo Vosk com "bat/bag/pack".
    # Essas variantes tambem sao aceitas como re.
    ("reverse", ("reverse", "back", "bat", "bag", "pack", "backward",
                "re", "volta")),
    ("go", ("go", "forward", "avanca", "avance", "anda")),
    ("left", ("left",)),
    ("right", ("right",)),
    ("stop", ("stop", "parar", "pare", "pausa", "parado")),
    ("start", ("start", "inicia", "iniciar", "comeca", "comecar")),
)


def aplicar_comando(texto):
    """Converte uma frase reconhecida em comandos com validade (hold)."""
    t = normalizar(texto)
    if not t:
        return

    agora = time.time()
    alvo = None
    for nome, palavras in COMANDOS:
        if contem(t, palavras):
            alvo = nome
            break

    if alvo is None:
        print(f"[voz] ignorado: {texto!r}")
        return

    with trava:
        estado["cmd"] = alvo

        if alvo == "go":
            # Continuo ate "stop" (mesma logica de left/right).
            estado["forward_ate"] = float("inf")
            estado["backward_ate"] = 0.0
        elif alvo == "reverse":
            estado["backward_ate"] = float("inf")
            estado["forward_ate"] = 0.0
        elif alvo == "left":
            # Giro continuo ate "stop" (ou outro comando de direcao).
            estado["turn"] = -1.0
            estado["turn_ate"] = float("inf")
        elif alvo == "right":
            estado["turn"] = 1.0
            estado["turn_ate"] = float("inf")
        elif alvo == "stop":
            estado["forward_ate"] = 0.0
            estado["backward_ate"] = 0.0
            estado["turn"] = 0.0
            estado["turn_ate"] = 0.0
            estado["iniciar_ate"] = 0.0
            estado["parar_ate"] = agora + HOLD_PULSO
        elif alvo == "start":
            estado["iniciar_ate"] = agora + HOLD_PULSO

    print(f"[voz] {texto!r} -> {alvo}")


def montar_pacote(agora, seq):
    with trava:
        frente = agora < estado["forward_ate"]
        tras = agora < estado["backward_ate"]
        girando = agora < estado["turn_ate"]
        iniciar = agora < estado["iniciar_ate"]
        parar_agora = agora < estado["parar_ate"]
        giro = estado["turn"] if girando else 0.0
        cmd = estado["cmd"]

    # Nunca manda frente e tras ao mesmo tempo.
    if frente and tras:
        tras = False

    return {
        "v": 4,
        "seq": seq,
        "t": agora,
        "device": "voz",
        "source": "speech",
        "cmd": cmd,
        "forward": bool(frente),
        "backward": bool(tras),
        "turn": round(float(giro), 3),
        "iniciar": bool(iniciar),
        "parar": bool(parar_agora),
        "vivo": True,
        "quality": 1.0,
    }


def loop_envio(ip, porta, hz):
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    seq = 0
    intervalo = 1.0 / max(1.0, hz)
    print(f"[udp] enviando para {ip}:{porta} a {hz:.0f} Hz")
    try:
        while not parar.is_set():
            agora = time.time()
            pacote = montar_pacote(agora, seq)
            try:
                sock.sendto(json.dumps(pacote).encode("utf-8"), (ip, porta))
            except Exception as e:
                print(f"[udp] erro: {e}")
            seq += 1
            time.sleep(intervalo)
    finally:
        sock.close()


# ---------------------------------------------------------------------------
# Motores de reconhecimento
# ---------------------------------------------------------------------------

def loop_texto():
    print("[texto] digite comandos e Enter (Ctrl+C para sair).")
    while not parar.is_set():
        try:
            linha = input("> ")
        except (EOFError, KeyboardInterrupt):
            parar.set()
            break
        aplicar_comando(linha)


# Comandos reconhecidos pelo Vosk. Restringir o vocabulario melhora muito a
# precisao (ideia de vosk_commands.py): o reconhecedor so tenta essas palavras.
COMANDOS_VOSK = ["go", "back", "bat", "bag", "pack", "reverse",
                 "left", "right", "stop", "start"]
MIN_CONFIDENCE = 0.55
DEBOUNCE_SEC = 0.2
FAST_MODE = True


def loop_vosk(caminho_modelo, mic_device=None):
    # mic_device pode ser indice (int) ou parte do nome (str).
    try:
        import vosk
        from vosk import KaldiRecognizer, Model, SetLogLevel
        import sounddevice as sd
    except ImportError as e:
        print(f"[vosk] indisponivel: {e}. Use --motor google ou --motor texto.")
        return

    SetLogLevel(-1)

    # Usa a taxa nativa do microfone, como em vosk_commands.py, para evitar
    # erros de "invalid sample rate". Escolhe automaticamente um microfone
    # Bluetooth JBL hands-free (16 kHz) quando mic_device nao for informado.
    def escolher_microfone(mic_device):
        entradas = [d for d in sd.query_devices()
                    if d["max_input_channels"] > 0]

        if mic_device is None:
            candidatos = [d for d in entradas
                          if "780NC" in d["name"].upper()
                          and int(d["default_samplerate"]) == 16000]
            if not candidatos:
                candidatos = [d for d in entradas
                              if "JBL" in d["name"].upper()
                              and int(d["default_samplerate"]) == 16000]
            if candidatos:
                return candidatos[0]
            return sd.query_devices(None, "input")

        try:
            idx = int(mic_device)
            return sd.query_devices(idx, "input")
        except ValueError:
            candidatos = [d for d in entradas
                          if str(mic_device).lower() in d["name"].lower()]
            if not candidatos:
                raise RuntimeError("microfone nao encontrado: " + str(mic_device))
            # Prefere 16 kHz, depois 8 kHz, depois a maior taxa.
            def prioridade(d):
                sr = int(d["default_samplerate"])
                if sr == 16000:
                    return (0, -sr)
                if sr == 8000:
                    return (1, -sr)
                return (2, -sr)
            candidatos.sort(key=prioridade)
            return candidatos[0]

    try:
        info = escolher_microfone(mic_device)
        sample_rate = int(info["default_samplerate"])
        device_index = info.get("index")
        print(f"[vosk] microfone: {info['name']} "
              f"({sample_rate} Hz, device {device_index})")
    except Exception as e:
        print(f"[vosk] microfone indisponivel: {e}")
        return

    try:
        if caminho_modelo and os.path.isdir(caminho_modelo):
            modelo = Model(caminho_modelo)
        else:
            # Sem caminho: o Vosk baixa/cacheia um modelo em portugues.
            modelo = Model(lang="pt")
    except Exception as e:
        print(f"[vosk] erro ao carregar modelo: {e}")
        return

    # Grammar: o reconhecedor so tenta essas palavras (mais [unk] para ruido).
    grammar = json.dumps(COMANDOS_VOSK + ["[unk]"])
    rec = KaldiRecognizer(modelo, sample_rate, grammar)
    rec.SetWords(True)

    fila = queue.Queue()

    def callback(indata, frames, time_info, status):
        if status:
            print(f"[vosk] {status}")
        fila.put(bytes(indata))

    print(f"[vosk] microfone aberto ({sample_rate} Hz). Fale: "
          + ", ".join(COMANDOS_VOSK))

    last_cmd = None
    last_time = 0.0
    fired = 0

    def fire(cmd):
        nonlocal last_cmd, last_time
        now = time.monotonic()
        if cmd == last_cmd and now - last_time < DEBOUNCE_SEC:
            return
        last_cmd, last_time = cmd, now
        aplicar_comando(cmd)

    # Alguns microfones Bluetooth (hands-free/WDM-KS) nao abrem no sounddevice.
    # Nesse caso, tenta automaticamente o microfone padrao do sistema.
    dispositivos_para_tentar = [device_index]
    try:
        padrao = sd.query_devices(None, "input").get("index")
        if padrao not in dispositivos_para_tentar:
            dispositivos_para_tentar.append(padrao)
    except Exception:
        pass

    stream_aberto = False
    for dev in dispositivos_para_tentar:
        try:
            if dev != device_index:
                print(f"[vosk] tentando microfone padrao (device {dev})...")
            with sd.RawInputStream(samplerate=sample_rate,
                                   blocksize=sample_rate // 4,
                                   dtype="int16", channels=1,
                                   device=dev,
                                   callback=callback):
                stream_aberto = True
                while not parar.is_set():
                    dados = fila.get()
                    if rec.AcceptWaveform(dados):
                        result = json.loads(rec.Result())
                        palavras = [w["word"] for w in result.get("result", [])
                                    if w.get("word") in COMANDOS_VOSK
                                    and w.get("conf", 1.0) >= MIN_CONFIDENCE]
                        for cmd in palavras[fired:]:
                            fire(cmd)
                        fired = 0
                    elif FAST_MODE:
                        partial = json.loads(rec.PartialResult()).get("partial", "")
                        palavras = [w for w in partial.split()
                                    if w in COMANDOS_VOSK]
                        for cmd in palavras[fired:]:
                            fire(cmd)
                        fired = max(fired, len(palavras))
                break
        except Exception as e:
            print(f"[vosk] nao foi possivel abrir device {dev}: {str(e)[:120]}")
            continue

    if not stream_aberto:
        print("[vosk] nenhum microfone disponivel. Verifique o dispositivo de entrada do Windows.")


def loop_google(idioma):
    try:
        import speech_recognition as sr
    except ImportError as e:
        print(f"[google] indisponivel: {e}. Use --motor vosk ou --motor texto.")
        return

    r = sr.Recognizer()
    r.dynamic_energy_threshold = True

    try:
        with sr.Microphone() as fonte:
            print("[google] calibrar ruido por 1s...")
            r.adjust_for_ambient_noise(fonte, duration=1.0)
            print(f"[google] microfone aberto ({idioma}). Fale os comandos.")

            while not parar.is_set():
                try:
                    audio = r.listen(fonte, timeout=2.0, phrase_time_limit=4.0)
                except sr.WaitTimeoutError:
                    continue

                try:
                    texto = r.recognize_google(audio, language=idioma)
                except sr.UnknownValueError:
                    continue
                except sr.RequestError as e:
                    print(f"[google] sem internet/servico: {e}")
                    time.sleep(1.0)
                    continue

                aplicar_comando(texto)
    except Exception as e:
        print(f"[google] erro no microfone: {e}")


def escolher_motor(args):
    if args.motor != "auto":
        return args.motor

    if args.vosk_model and os.path.isdir(args.vosk_model):
        try:
            import vosk  # noqa: F401
            import sounddevice  # noqa: F401
            return "vosk"
        except ImportError:
            pass

    try:
        import speech_recognition  # noqa: F401
        return "google"
    except ImportError:
        return "texto"


# ---------------------------------------------------------------------------

def main():
    global HOLD_FRENTE, HOLD_TRAS, HOLD_GIRO, HOLD_PULSO

    p = argparse.ArgumentParser(description="Ponte de voz -> Unity (UDP/JSON v4)")
    p.add_argument("--udp-ip", default="127.0.0.1",
                   help="IP do Unity/Quest na rede (padrao 127.0.0.1)")
    p.add_argument("--udp-port", type=int, default=5006,
                   help="Porta do AdaptadorVozUdp (padrao 5006)")
    p.add_argument("--hz", type=float, default=50.0,
                   help="Pacotes por segundo (padrao 50; maior = menor latencia)")
    p.add_argument("--motor", default="auto",
                   choices=["auto", "vosk", "google", "texto"])
    p.add_argument("--vosk-model", default=os.environ.get("VOSK_MODEL", ""),
                   help="Pasta do modelo Vosk em portugues")
    p.add_argument("--mic-device", default=None,
                   help="Microfone do sounddevice: indice ou parte do nome. "
                        "Ex.: 41 ou 'JBL'")
    p.add_argument("--idioma", default="pt-BR",
                   help="Idioma do Google (padrao pt-BR)")
    p.add_argument("--forward-hold", type=float, default=2.0,
                   help="Tempo que 'frente' continua andando (s)")
    p.add_argument("--backward-hold", type=float, default=2.0,
                   help="Tempo que 'tras' continua andando (s)")
    p.add_argument("--turn-hold", type=float, default=0.5,
                   help="Tempo que 'esquerda/direita' continua girando (s)")
    p.add_argument("--stop-hold", type=float, default=0.4,
                   help="Duracao do pulso de 'parar' (s)")
    args = p.parse_args()

    HOLD_FRENTE = max(0.1, args.forward_hold)
    HOLD_TRAS = max(0.1, args.backward_hold)
    HOLD_GIRO = max(0.1, args.turn_hold)
    HOLD_PULSO = max(0.1, args.stop_hold)

    motor = escolher_motor(args)
    print(f"[modo] motor de voz: {motor}")

    envio = threading.Thread(target=loop_envio,
                             args=(args.udp_ip, args.udp_port, args.hz),
                             daemon=True)
    envio.start()

    if motor == "texto":
        loop_texto()
    elif motor == "vosk":
        loop_vosk(args.vosk_model, args.mic_device)
    elif motor == "google":
        loop_google(args.idioma)
    else:
        print(f"[erro] motor desconhecido: {motor}")

    parar.set()
    envio.join(timeout=1.0)
    print("[fim] ponte de voz encerrada.")


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        parar.set()
        print("\n[fim] interrompido.")
