# -*- coding: utf-8 -*-
"""Testes rapidos do contrato de status da ponte (sem abrir a janela Tk).

Rode na pasta ExoWorld/Bridge:

    python3 test_status_ponte.py
"""

import json
import queue
import socket
import threading
import types
import unittest

import emotiv_imagery_to_unity as ponte


CAMPOS_STATUS = {
    "tipo",
    "ponte",
    "calibAtiva",
    "calibOk",
    "calibFase",
    "calibInstrucao",
    "calibTempo",
    "calibMensagem",
    "cabecaConectada",
    "somenteMot",
    "udpPort",
    "cmdPort",
    "mensagemPonte",
}


class TestPortasUdp(unittest.TestCase):
    def test_padrao_inclui_5005_e_5007(self):
        args = types.SimpleNamespace(udp_port=5005, udp_port_extra="5007")
        self.assertEqual(ponte.portas_udp(args), [5005, 5007])

    def test_deduplica_quando_primaria_e_5007(self):
        args = types.SimpleNamespace(udp_port=5007, udp_port_extra="5007")
        self.assertEqual(ponte.portas_udp(args), [5007])

    def test_extra_zero_desliga(self):
        args = types.SimpleNamespace(udp_port=5005, udp_port_extra="0")
        self.assertEqual(ponte.portas_udp(args), [5005])

    def test_lista_extra_com_virgula(self):
        args = types.SimpleNamespace(udp_port=5005, udp_port_extra="5007,5009")
        self.assertEqual(ponte.portas_udp(args), [5005, 5007, 5009])


class TestStatus(unittest.TestCase):
    def test_campos_do_contrato(self):
        estado = {
            "ativa": True,
            "ok": False,
            "fase": "2/6 VIRE A DIREITA",
            "instrucao": "Vire a cabeca para a direita.",
            "tempo": "1.0 s",
            "mensagem": "Calibrando.",
        }
        status = ponte.montar_status(
            estado, conectado=True, somente_mot=True,
            udp_port=5005, cmd_port=5008)

        self.assertEqual(set(status), CAMPOS_STATUS)
        self.assertEqual(status["tipo"], "status")
        self.assertTrue(status["ponte"])
        self.assertTrue(status["calibAtiva"])
        self.assertFalse(status["calibOk"])
        self.assertEqual(status["calibFase"], "2/6 VIRE A DIREITA")
        self.assertTrue(status["cabecaConectada"])
        self.assertTrue(status["somenteMot"])
        self.assertEqual(status["udpPort"], 5005)
        self.assertEqual(status["cmdPort"], 5008)
        self.assertEqual(json.loads(json.dumps(status)), status)

    def test_resposta_volta_pela_porta_do_remetente(self):
        """Simula o listener: cliente manda comando, servidor responde."""
        servidor = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        cliente = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        try:
            servidor.bind(("127.0.0.1", 0))
            cliente.bind(("127.0.0.1", 0))
            cliente.settimeout(2.0)

            cliente.sendto(b'{"cmd":"estado"}', servidor.getsockname())
            dados, remoto = servidor.recvfrom(4096)
            self.assertEqual(json.loads(dados)["cmd"], "estado")

            resposta = ponte.montar_status(
                {"ativa": False, "ok": True, "fase": "IMU pronta"},
                conectado=False, somente_mot=True,
                udp_port=5005, cmd_port=5008)
            servidor.sendto(
                json.dumps(resposta).encode("utf-8"), remoto)

            recebido, _ = cliente.recvfrom(4096)
            obj = json.loads(recebido)
            self.assertEqual(obj["tipo"], "status")
            self.assertTrue(obj["ponte"])
            self.assertTrue(obj["calibOk"])
            self.assertFalse(obj["cabecaConectada"])
        finally:
            cliente.close()
            servidor.close()


class TestListenerComandos(unittest.TestCase):
    """Exercita o _loop_comandos real, sem abrir a janela Tk."""

    def _fake_app(self):
        return types.SimpleNamespace(
            q=queue.Queue(),
            calib_estado={
                "ativa": False,
                "ok": True,
                "fase": "IMU pronta",
                "instrucao": "Calibracao carregada.",
                "tempo": "",
                "mensagem": "Calibracao carregada.",
            },
            conectado=True,
            args=types.SimpleNamespace(
                somente_mot=True, udp_port=5005, cmd_port=5008),
        )

    def _rodar(self, comando):
        fake = self._fake_app()
        servidor = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        servidor.bind(("127.0.0.1", 0))
        servidor.settimeout(0.2)

        thread = threading.Thread(
            target=ponte.App._loop_comandos, args=(fake, servidor), daemon=True)
        thread.start()

        cliente = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        cliente.bind(("127.0.0.1", 0))
        cliente.settimeout(2.0)
        try:
            cliente.sendto(
                json.dumps({"cmd": comando}).encode("utf-8"),
                servidor.getsockname())
            dados, _ = cliente.recvfrom(4096)
            return fake, json.loads(dados)
        finally:
            cliente.close()
            servidor.close()
            thread.join(1.0)

    def test_estado_responde_e_enfileira_ping(self):
        fake, resposta = self._rodar("estado")
        self.assertEqual(resposta["tipo"], "status")
        self.assertTrue(resposta["ponte"])
        self.assertTrue(resposta["calibOk"])
        self.assertEqual(resposta["calibFase"], "IMU pronta")
        self.assertEqual(fake.q.get_nowait(), ("status_ping",))

    def test_calibrar_responde_e_enfileira_pedido(self):
        fake, resposta = self._rodar("calibrar")
        self.assertEqual(resposta["tipo"], "status")
        self.assertTrue(resposta["ponte"])
        tipo, origem = fake.q.get_nowait()
        self.assertEqual(tipo, "calibrar_cmd")
        self.assertIn(origem, ("127.0.0.1", "localhost"))


if __name__ == "__main__":
    unittest.main(verbosity=2)
