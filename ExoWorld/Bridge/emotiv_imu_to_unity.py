# -*- coding: utf-8 -*-
"""Ponte EMOTIV -> Unity usando APENAS o stream 'mot' (IMU).

Atalho para emotiv_imagery_to_unity.py --somente-mot, seguindo a referencia
controle_imu.py: sem stream 'com', sem imagetica e sem perfil mental.

Uso:
    python emotiv_imu_to_unity.py
    python emotiv_imu_to_unity.py --teste
    python emotiv_imu_to_unity.py --udp-ip 192.168.0.50 --udp-port 5005

No Unity, escolha o modo EMOTIV (só IMU). O comando e ANALOGICO e segue o
mesmo filtro do controle_imu.py (a cadeira real):
    inclinar a cabeca para baixo = frente (velocidade proporcional)
    inclinar a cabeca para cima  = re
    inclinar para a direita      = girar a direita
    inclinar para a esquerda     = girar a esquerda
So o eixo dominante age por vez; a parada e imediata ao voltar ao neutro.

Este atalho NAO tem imagetica. Para usar o modo "EMOTIV (imagética)",
rode a ponte completa: python emotiv_imagery_to_unity.py --auto-conectar

Calibracao sem a janela:
    O menu do jogo (Tab/Start) tem o botao "Calibrar IMU". Ele envia um
    comando UDP para esta ponte na porta --cmd-port (padrao 5008) e mostra
    as fases/instrucoes no proprio menu. Assim da para calibrar no iOS/VR
    sem enxergar o Tkinter.

Ajustes de sensibilidade (graus): --drive-libera 15, --drive-solta 9,
--drive-max 35, --drive-margem 5, --drive-dwell 0.12.
"""

import sys

import emotiv_imagery_to_unity as ponte


if __name__ == "__main__":
    if "--somente-mot" not in sys.argv:
        sys.argv.append("--somente-mot")
    ponte.main()
