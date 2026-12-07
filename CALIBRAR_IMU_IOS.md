# Calibrar a IMU no jogo (iOS / VR), sem a janela Python

A calibração continua acontecendo na ponte Python, mas agora **o menu do jogo
controla e mostra tudo**. Você não precisa enxergar a janela Tkinter.

## O que roda onde

- **Ponte Python + headset EMOTIV**: no Mac/PC.
- **Jogo Unity**: no Mac, no Quest ou no iOS (iPhone/iPad).

Os dois precisam estar na **mesma rede local** quando forem aparelhos
diferentes.

## 1. Iniciar a ponte no Mac/PC

```bash
cd ExoWorld/Bridge
python3 emotiv_imu_to_unity.py --auto-conectar --udp-ip IP_DO_UNITY
```

- Se o Unity estiver no **mesmo Mac/PC**, não precisa de `--udp-ip`:

```bash
python3 emotiv_imu_to_unity.py --auto-conectar
```

- A ponte escuta comandos do jogo na porta **5008/UDP**.
- Se o firewall perguntar, permita a entrada nessa porta.

## 2. Calibrar pelo menu do jogo

1. Abra o menu:
   - **PC**: tecla `Tab`
   - **Controle VR**: botão **Start/Menu**
2. Escolha o modo **EMOTIV (3)** ou **IMU (5)**.
3. Clique em **Calibrar IMU (cabeça)** (ou tecle `C`).
4. Siga as instruções que aparecem **no próprio menu**:
   - postura neutra;
   - virar à direita;
   - virar à esquerda;
   - olhar para cima;
   - olhar para baixo;
   - inclinar a cabeça para a direita.
5. O menu mostra a fase e o tempo restante. No fim aparece
   **CALIBRAÇÃO CONCLUÍDA**.

A ponte salva a calibração em:

```text
ExoWorld/Bridge/calibracao_imu.json
```

## Se o menu disser "sem dados da ponte"

- Confirme que a ponte está rodando.
- Confirme que o jogo está no modo **EMOTIV (3)** ou **IMU (5)**.
- Confirme que os dois aparelhos estão na mesma rede.
- Libere a porta **5008/UDP** no firewall do Mac/PC.
- Para fixar o IP da ponte, preencha o campo `host` no componente
  `CalibradorImuRemoto` (no objeto `ControleModos_Cadeira`).

## Observação

O botão não recalibra o hardware: ele pede para a ponte repetir a calibração
por quaternion que já existia. A fonte da calibração continua sendo uma só.
