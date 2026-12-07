# Calibrar a IMU no jogo (iOS / VR / PC)

A calibração continua acontecendo na **ponte Python**, que é a fonte única
(`ExoWorld/Bridge/calibracao_imu.json`). O que mudou: **o menu do jogo controla
e mostra tudo**, inclusive se a ponte está online, e isso funciona em
**qualquer modo** de controle — você não precisa enxergar a janela Tkinter.

## O que roda onde

- **Ponte Python + Cortex + headset EMOTIV**: no Mac/PC. O iOS **não** roda a
  ponte nem o Cortex.
- **Jogo Unity**: no Mac, no Quest ou no iOS (iPhone/iPad).

Quando são aparelhos diferentes, os dois precisam estar na **mesma rede
local**.

## 1. Iniciar a ponte no Mac/PC

O jeito mais simples (Mac):

```bash
cd ExoWorld/Bridge
./iniciar_ponte.sh
```

Ou manualmente (ponte **completa**, com imagética + IMU):

```bash
cd ExoWorld/Bridge
python3 emotiv_imagery_to_unity.py --auto-conectar
```

Se o **Unity estiver em outro aparelho** (iOS/Quest), aponte os dados para o IP
dele:

```bash
python3 emotiv_imagery_to_unity.py --auto-conectar --udp-ip IP_DO_UNITY
```

Portas usadas:

| Uso | Porta |
|---|---|
| Comandos do jogo (calibrar/estado) | **5008/UDP** |
| Dados para os modos EMOTIV e IMU | **5005 e 5007/UDP** |

A ponte escuta comandos em `0.0.0.0:5008` e responde para a mesma porta de onde
o jogo enviou. Por isso o menu consegue mostrar **CALIBRAÇÃO: ONLINE** mesmo sem você
configurar o IP da ponte.

## 2. Calibrar pelo menu do jogo

1. Abra o menu:
   - **PC**: tecla `Tab`
   - **Controle VR**: botão **Start/Menu**
2. Clique em **Calibrar IMU (cabeça)** (ou tecle `C`).
   - **Não é mais necessário escolher EMOTIV/IMU antes.** O botão e o status
     funcionam em qualquer modo.
3. O painel mostra o estado real:
   - `CALIBRAÇÃO: ONLINE | ...` quando a ponte responde;
   - a fase e o tempo restante durante a calibração;
   - `CALIBRAÇÃO: OFFLINE` com instrução quando a ponte não responde.
4. Siga as instruções no próprio menu:
   - postura neutra;
   - virar à direita;
   - virar à esquerda;
   - olhar para cima;
   - olhar para baixo;
   - inclinar a cabeça para a direita.
5. No fim aparece **CALIBRAÇÃO CONCLUÍDA**. Depois escolha o modo
   **EMOTIV (imagética)** (`1`) ou **EMOTIV (só IMU)** (`2`) para usar a cabeça
   no controle.

## Se o menu disser CALIBRAÇÃO: OFFLINE

Siga nesta ordem:

1. **A ponte está rodando?** O terminal deve mostrar
   `[cmd] ouvindo comandos do Unity em 0.0.0.0:5008`.
2. **O headset está conectado no EMOTIV Launcher/Cortex?**
   Sem isso a calibração não inicia, mas a ponte ainda responde como online.
3. **Mesma rede?** Mac/PC e iPhone/Quest precisam estar no mesmo Wi-Fi/LAN.
4. **Firewall**: libere **UDP 5008** (comandos) e **UDP 5005/5007** (dados) no
   Mac/PC.
5. **iOS 14+**: na primeira vez o sistema pergunta se o app pode acessar a
   **rede local**. Autorize em *Ajustes → Privacidade → Rede Local*. O projeto
   já inclui `NSLocalNetworkUsageDescription` no build iOS.
6. **IP fixo**: se a descoberta por broadcast falhar na sua rede (Wi-Fi com
   isolamento de clientes, VLAN etc.), preencha o campo `host` do componente
   `CalibradorImuRemoto` (no objeto `ControleModos_Cadeira`) com o IP do
   Mac/PC.

Se o modo **EMOTIV (imagética)** ou **EMOTIV (só IMU)** aparecer com “sem dados
na porta”, a ponte está viva mas o headset/stream não está entregando IMU:
confira o Cortex e o `--udp-ip` quando o Unity está em outro aparelho. No modo
**Voz**, o aviso “VOZ sem dados na porta 5006” indica que a ponte de voz
(`ponte_voz.py`) não está rodando — ele é independente da ponte de calibração.

## Observação

O botão não recalibra o hardware: ele pede para a ponte repetir a calibração
por quaternion que já existia. A fonte da calibração continua sendo uma só, e o
arquivo `calibracao_imu.json` é preservado.
