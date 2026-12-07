# -*- coding: utf-8 -*-
"""Ponte EMOTIV -> Unity usando APENAS o stream 'mot' (IMU).

Atalho para emotiv_imagery_to_unity.py --somente-mot, seguindo a referencia
controle_imu.py: sem stream 'com', sem imagetica e sem perfil mental.

Uso:
    python emotiv_imu_to_unity.py
    python emotiv_imu_to_unity.py --teste
    python emotiv_imu_to_unity.py --udp-ip 192.168.0.50 --udp-port 5005

No Unity, escolha o modo EMOTIV (só IMU), comportamento WSAD:
    cabeca para baixo = W (frente)
    cabeca para cima = S (re)
    olhar levemente a esquerda = A (girar a esquerda)
    olhar levemente a direita = D (girar a direita)

Este atalho NAO tem imagetica. Para usar o modo "EMOTIV (imagética)",
rode a ponte completa: python emotiv_imagery_to_unity.py --auto-conectar

Calibracao sem a janela:
    O menu do jogo (Tab/Start) tem o botao "Calibrar IMU". Ele envia um
    comando UDP para esta ponte na porta --cmd-port (padrao 5008) e mostra
    as fases/instrucoes no proprio menu. Assim da para calibrar no iOS/VR
    sem enxergar o Tkinter.

Ajustes de sensibilidade: --pitch-limiar e --yaw-limiar.
"""

import sys

import emotiv_imagery_to_unity as ponte


if __name__ == "__main__":
    if "--somente-mot" not in sys.argv:
        sys.argv.append("--somente-mot")
    ponte.main()
