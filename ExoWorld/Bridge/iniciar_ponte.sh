#!/usr/bin/env bash
# Inicia a ponte EMOTIV -> Unity (modo IMU/cabeca) no Mac.
#
# Uso:
#   ./iniciar_ponte.sh                    # Unity no mesmo Mac
#   ./iniciar_ponte.sh --udp-ip 192.168.0.50   # Unity no iOS/Quest
#
# O headset deve estar conectado no EMOTIV Launcher/Cortex antes.
set -euo pipefail

cd "$(dirname "$0")"

PY="${PYTHON:-python3}"

if ! command -v "$PY" >/dev/null 2>&1; then
  echo "Python 3 nao encontrado. Instale o Python 3 ou defina PYTHON=/caminho/python3." >&2
  exit 1
fi

if ! "$PY" -c "import websocket" >/dev/null 2>&1; then
  echo "Dependencia ausente: websocket-client." >&2
  echo "Instale com: $PY -m pip install websocket-client" >&2
  exit 1
fi

echo "== Ponte EMOTIV (imagética + IMU) -> Unity =="
echo "Comando do jogo: UDP 5008 (escuta em 0.0.0.0)"
echo "Dados para o Unity: UDP 5005 (EMOTIV imagética) e 5007 (EMOTIV só IMU)"
echo "Abra o EMOTIV Launcher e conecte o headset antes de calibrar."
echo

# --auto-conectar tenta conectar sozinho; os argumentos extras permitem
# --udp-ip IP_DO_UNITY, --udp-port, --cmd-port, etc.
# Usa a ponte COMPLETA: a imagética alimenta o modo "EMOTIV (imagética)" e
# o stream mot alimenta o modo "EMOTIV (só IMU)".
exec "$PY" emotiv_imagery_to_unity.py --auto-conectar "$@"
