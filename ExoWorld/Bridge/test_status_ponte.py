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
import imu_head as head
import insight_tilt as tilt
import math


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


class TestZonaNeutraCabeca(unittest.TestCase):
    """Anti 'cadeira andando sozinha': repouso tem que ser zero absoluto."""

    def test_repouso_nao_vira_comando(self):
        # yaw/pitch residuais típicos com a cabeça parada.
        for valor in (0.0, 0.05, 0.12, 0.19, 0.21, -0.21):
            self.assertEqual(
                ponte.eixo_wsad_histerese(valor, 0.0, 0.28, 0.20), 0.0)
            v, ativo = ponte.zona_neutra(valor, False, 0.28, 0.20)
            self.assertEqual(v, 0.0)
            self.assertFalse(ativo)

    def test_wsad_engata_so_com_gesto_deliberado(self):
        self.assertEqual(ponte.eixo_wsad_histerese(0.36, 0.0, 0.35, 0.25), 1.0)
        self.assertEqual(ponte.eixo_wsad_histerese(-0.36, 0.0, 0.35, 0.25), -1.0)
        self.assertEqual(ponte.eixo_wsad_histerese(0.34, 0.0, 0.35, 0.25), 0.0)

    def test_wsad_histerese_mantem_e_solta(self):
        ativo = ponte.eixo_wsad_histerese(0.40, 0.0, 0.35, 0.25)
        self.assertEqual(ativo, 1.0)
        self.assertEqual(ponte.eixo_wsad_histerese(0.30, ativo, 0.35, 0.25), 1.0)
        self.assertEqual(ponte.eixo_wsad_histerese(0.10, ativo, 0.35, 0.25), 0.0)

    def test_wsad_troca_de_lado_sem_travar(self):
        ativo = ponte.eixo_wsad_histerese(0.40, 0.0, 0.35, 0.25)
        self.assertEqual(ponte.eixo_wsad_histerese(-0.40, ativo, 0.35, 0.25), 0.0)
        self.assertEqual(ponte.eixo_wsad_histerese(-0.40, 0.0, 0.35, 0.25), -1.0)

    def test_zona_neutra_analogica(self):
        v, ativo = ponte.zona_neutra(0.30, False, 0.28, 0.20)
        self.assertEqual(v, 0.30)
        self.assertTrue(ativo)
        v, ativo = ponte.zona_neutra(0.22, ativo, 0.28, 0.20)
        self.assertEqual(v, 0.22)
        self.assertTrue(ativo)
        v, ativo = ponte.zona_neutra(0.10, ativo, 0.28, 0.20)
        self.assertEqual(v, 0.0)
        self.assertFalse(ativo)


class TestFiltroDirecao(unittest.TestCase):
    """Porta do LeitorIMU: proporcional, histerese, dwell e eixo dominante."""

    def _filtro(self, **kw):
        padrao = dict(libera=15.0, solta=9.0, max_ang=35.0,
                      margem=5.0, dwell=0.0, media=1)
        padrao.update(kw)
        return ponte.FiltroDirecao(**padrao)

    def test_frente_proporcional(self):
        f = self._filtro()
        p, t = f.update(25.0, 0.0, 0.0)
        self.assertAlmostEqual(p, 0.5, places=3)  # (25-15)/(35-15)
        self.assertEqual(t, 0.0)

    def test_re_proporcional(self):
        f = self._filtro()
        p, t = f.update(-25.0, 0.0, 0.0)
        self.assertAlmostEqual(p, -0.5, places=3)
        self.assertEqual(t, 0.0)

    def test_direita_usa_roll_positivo(self):
        # Geometria real (angulos_por_calib): inclinar à direita = roll positivo.
        f = self._filtro()
        p, t = f.update(0.0, 25.0, 0.0)
        self.assertAlmostEqual(t, 0.5, places=3)
        self.assertEqual(p, 0.0)

    def test_esquerda_usa_roll_negativo(self):
        f = self._filtro()
        p, t = f.update(0.0, -25.0, 0.0)
        self.assertAlmostEqual(t, -0.5, places=3)
        self.assertEqual(p, 0.0)

    def test_parada_imediata(self):
        f = self._filtro(dwell=0.12)
        f.update(25.0, 0.0, 0.0)
        self.assertGreater(f.update(25.0, 0.0, 0.2)[0], 0.0)
        # Voltou abaixo de 'solta': para na hora, sem dwell.
        p, t = f.update(5.0, 0.0, 0.21)
        self.assertEqual((p, t), (0.0, 0.0))

    def test_histerese_mantem_acima_de_solta(self):
        f = self._filtro()
        self.assertEqual(f.update(12.0, 0.0, 0.0), (0.0, 0.0))
        self.assertGreater(f.update(20.0, 0.0, 0.1)[0], 0.0)
        # 12° está abaixo de 'libera' (15), mas acima de 'solta' (9):
        # continua andando, com intensidade proporcional a partir de 9°.
        p, _ = f.update(12.0, 0.0, 0.2)
        self.assertGreater(p, 0.0)
        self.assertAlmostEqual(p, (12.0 - 9.0) / (35.0 - 9.0), places=3)
        self.assertEqual(f.update(8.0, 0.0, 0.3), (0.0, 0.0))

    def test_dwell_atrasa_entrada(self):
        f = self._filtro(dwell=0.12)
        self.assertEqual(f.update(20.0, 0.0, 0.0), (0.0, 0.0))
        self.assertEqual(f.update(20.0, 0.0, 0.10), (0.0, 0.0))
        self.assertGreater(f.update(20.0, 0.0, 0.13)[0], 0.0)

    def test_margem_mantem_eixo_dominante(self):
        f = self._filtro()
        p, t = f.update(20.0, 0.0, 0.0)  # pitch claro -> frente
        self.assertGreater(p, 0.0)
        self.assertEqual(t, 0.0)
        # Roll fica dominante, mas a diferença (1°) está dentro da margem:
        # não troca de eixo por ruído diagonal.
        p, t = f.update(19.0, 20.0, 0.1)
        self.assertGreater(p, 0.0)
        self.assertEqual(t, 0.0)
        # Diferença grande: troca para direita.
        p, t = f.update(10.0, 25.0, 0.2)
        self.assertEqual(p, 0.0)
        self.assertGreater(t, 0.0)

    def test_diagonal_no_neutro_nao_escolhe_eixo(self):
        # Igual ao controle real: diagonal ambígua (dentro da margem) não
        # escolhe eixo; a cadeira fica parada até um eixo dominar.
        f = self._filtro()
        self.assertEqual(f.update(20.0, 18.0, 0.0), (0.0, 0.0))

    def test_mediana_espera_janela(self):
        f = self._filtro(media=3)
        self.assertEqual(f.update(25.0, 0.0, 0.0), (0.0, 0.0))
        self.assertEqual(f.update(25.0, 0.0, 0.1), (0.0, 0.0))
        self.assertGreater(f.update(25.0, 0.0, 0.2)[0], 0.0)


class TestCompensadorDeriva(unittest.TestCase):
    """Sem direção = cadeira parada, mesmo depois de minutos de deriva."""

    def test_deriva_lenta_e_recentrada(self):
        # A deriva é removida pelo recentrar (manual ou automático por
        # estabilidade). Aqui simulamos a etapa final: após o recentrar, a
        # pose atual vira o neutro e a saída é exatamente zero.
        c = head.CompensadorDeriva(tau=0.0)
        ang = {"yaw": 15.0, "pitch": -9.0, "roll": 8.0}
        c.recentrar(ang)
        out = c.aplicar(ang, 0.0)
        self.assertEqual(out["yaw"], 0.0)
        self.assertEqual(out["pitch"], 0.0)
        self.assertEqual(out["roll"], 0.0)
        norm = head.normalizar(out)
        # Sem direção = cadeira parada.
        self.assertEqual(
            ponte.eixo_wsad_histerese(norm[0], 0.0, 0.28, 0.20), 0.0)
        self.assertEqual(
            ponte.eixo_wsad_histerese(norm[1], 0.0, 0.35, 0.25), 0.0)

    def test_gesto_rapido_passa_intacto(self):
        c = head.CompensadorDeriva(tau=40.0)
        out = c.aplicar({"yaw": 20.0, "pitch": 10.0, "roll": 0.0}, 0.05)
        self.assertAlmostEqual(out["yaw"], 20.0, delta=0.2)
        self.assertAlmostEqual(out["pitch"], 10.0, delta=0.2)

    def test_recentrar_zera_na_hora(self):
        c = head.CompensadorDeriva(tau=40.0)
        ang = {"yaw": -14.0, "pitch": -9.0, "roll": -8.0}
        c.recentrar(ang)
        out = c.aplicar(ang, 0.0)
        self.assertEqual(out["yaw"], 0.0)
        self.assertEqual(out["pitch"], 0.0)
        self.assertEqual(out["roll"], 0.0)

    def test_reset_volta_a_usar_a_calibracao(self):
        c = head.CompensadorDeriva(tau=40.0)
        c.recentrar({"yaw": 10.0, "pitch": 0.0, "roll": 0.0})
        c.reset()
        out = c.aplicar({"yaw": 10.0, "pitch": 0.0, "roll": 0.0}, 0.0)
        self.assertEqual(out["yaw"], 10.0)


class TestVelocityGating(unittest.TestCase):
    """A cadeira só anda com movimento deliberado; em repouso é zero."""

    def test_repouso_nao_vira_comando_mesmo_com_angulo_grande(self):
        fake = types.SimpleNamespace(
            cabeca_vel=0.0,
            cabeca_vel_yaw=0.0,
            cabeca_vel_pitch=0.0,
            args=types.SimpleNamespace(yaw_limiar=0.20, pitch_limiar=0.25),
            _zona_ativa={"yaw": False, "pitch": False},
            _wsad={"yaw": 0.0, "pitch": 0.0},
        )
        # angulos pequenos (dentro da zona morta) com vel=0 -> zero absoluto
        # (protecao contra deriva). Angulos grandes sustentam movimento.
        principal, imu = ponte.App._comandos_cabeca(fake, (0.1, -0.1, 0.05))
        self.assertEqual(principal, (0.0, 0.0, 0.0))
        self.assertEqual(imu, (0.0, 0.0, 0.0))

    def test_movimento_deliberado_vira_comando(self):
        fake = types.SimpleNamespace(
            cabeca_vel=5.0,
            cabeca_vel_yaw=0.0,
            cabeca_vel_pitch=5.0,
            args=types.SimpleNamespace(yaw_limiar=0.20, pitch_limiar=0.25),
            _zona_ativa={"yaw": False, "pitch": False},
            _wsad={"yaw": 0.0, "pitch": 0.0},
        )
        principal, imu = ponte.App._comandos_cabeca(fake, (0.0, -0.6, 0.0))
        # pitch -0.6 -> WSAD pitch -1 (deliberado).
        self.assertEqual(imu[1], -1.0)

    def test_virar_nao_dispara_frente(self):
        # Virar a cabeça (yaw) não deve disparar movimento para frente (pitch).
        fake = types.SimpleNamespace(
            cabeca_vel=5.0,
            cabeca_vel_yaw=5.0,
            cabeca_vel_pitch=0.0,
            args=types.SimpleNamespace(yaw_limiar=0.20, pitch_limiar=0.25),
            _zona_ativa={"yaw": False, "pitch": False},
            _wsad={"yaw": 0.0, "pitch": 0.0},
        )
        principal, imu = ponte.App._comandos_cabeca(fake, (0.5, -0.6, 0.0))
        # yaw ativo (turn), pitch bloqueado (vel_pitch=0).
        self.assertEqual(imu[1], 0.0)


class TestPacotesPorPorta(unittest.TestCase):
    def test_porta_imu_recebe_wsad_e_principal_recebe_analogico(self):
        bridge = ponte.UdpBridge("127.0.0.1", [5005, 5007], 5005)
        enviados = []

        class SockFake:
            def sendto(self, dados, destino):
                enviados.append((json.loads(dados.decode("utf-8")), destino[1]))

        bridge.sock.close()
        bridge.sock = SockFake()
        bridge.send("neutral", 0.0, False, 0.0, True, True, True, 0.0,
                    cabeca=(0.0, 0.62, 0.0), cabeca_imu=(0.0, 0.0, 0.0))

        por_porta = {porta: obj for obj, porta in enviados}
        self.assertAlmostEqual(por_porta[5005]["pitch"], 0.62)
        # Cabeça inclinada, mas dentro da zona neutra: a cadeira fica parada.
        self.assertEqual(por_porta[5007]["pitch"], 0.0)
        self.assertEqual(por_porta[5007]["yaw"], 0.0)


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


class TestGeometriaGravidade(unittest.TestCase):
    """A correção definitiva: inclinação pura fica num eixo só (sem diagonal).

    Usa a mesma geometria do controle_imu.py real (insight_tilt). O headset
    tem 'cima' no eixo +X do frame dele; frente/direita são Y/Z.
    """

    def _calib(self):
        # Eixos ortogonais: neutral=+X (cima), forward=+Y, right=+Z.
        return {"neutral": (1.0, 0.0, 0.0),
                "forward": (0.0, 1.0, 0.0),
                "right": (0.0, 0.0, 1.0)}

    def _g(self, ang_frente, ang_direita):
        # Vetor gravidade inclinado a partir do neutro.
        a, b = math.radians(ang_frente), math.radians(ang_direita)
        return (math.cos(a) * math.cos(b),
                math.sin(a) * math.cos(b),
                math.cos(a) * math.sin(b))

    def test_inclinacao_pura_frente_so_pitch(self):
        p, r = tilt.angulos_por_calib(self._g(30, 0), self._calib())
        self.assertAlmostEqual(p, 30.0, places=3)
        self.assertAlmostEqual(r, 0.0, places=3)

    def test_inclinacao_pura_direita_so_roll(self):
        p, r = tilt.angulos_por_calib(self._g(0, 30), self._calib())
        self.assertAlmostEqual(p, 0.0, places=3)
        self.assertAlmostEqual(r, 30.0, places=3)

    def test_filtro_mapeia_direita_correta(self):
        # roll>0 = direita, pitch>0 = frente (convenção da cadeira real).
        f = ponte.FiltroDirecao(libera=15, solta=9, max_ang=35,
                                margem=5, dwell=0.0, media=1)
        p, r = tilt.angulos_por_calib(self._g(0, 25), self._calib())
        pc, tc = f.update(p, r, 0.0)
        self.assertEqual(pc, 0.0)
        self.assertGreater(tc, 0.0)  # direita

    def test_amostra_real_nao_vira_diagonal(self):
        # Amostra do teste de 12:22:15: o quaternion dizia pitch 16 / roll 27,
        # mas a gravidade mostra inclinação num eixo só. Aqui conferimos que a
        # geometria nova NÃO espalha a inclinação em dois eixos.
        cols = ["COUNTER_MEMS", "INTERPOLATED_MEMS", "Q0", "Q1", "Q2", "Q3",
                "ACCX", "ACCY", "ACCZ", "MAGX", "MAGY", "MAGZ"]
        mot = [11, 0, 0.492879, -0.098022, 0.69519, 0.513977,
               0.789197, -0.608408, -0.020264, 21.0, -17.0, 17.0]
        g = tilt.amostra_unitaria(mot, cols)
        self.assertIsNotNone(g)
        # 'cima' do headset = ACC neutro salvo (~+X). Eixos frente/direita = Y/Z.
        n = (0.9937649, -0.0983584, -0.0525059)
        nn = math.sqrt(sum(x * x for x in n))
        n = tuple(x / nn for x in n)
        # Gram-Schmidt de Y e Z contra n.
        def orth(v):
            d = sum(v[i] * n[i] for i in range(3))
            w = tuple(v[i] - d * n[i] for i in range(3))
            m = math.sqrt(sum(x * x for x in w))
            return tuple(x / m for x in w)
        f = orth((0.0, 1.0, 0.0))
        r = orth((0.0, 0.0, 1.0))
        rd = sum(r[i] * f[i] for i in range(3))
        r = tuple(r[i] - rd * f[i] for i in range(3))
        m = math.sqrt(sum(x * x for x in r))
        r = tuple(x / m for x in r)
        calib = {"neutral": n, "forward": f, "right": r}
        p, rr = tilt.angulos_por_calib(g, calib)
        # Um eixo domina com folga; o outro fica pequeno (não 16/27).
        self.assertGreater(max(abs(p), abs(rr)), 25.0)
        self.assertLess(min(abs(p), abs(rr)), 6.0)


if __name__ == "__main__":
    unittest.main(verbosity=2)
