# SeriusGames Entrada Modular (Fase 1)

Pacote compartilhado entre **VR_Cros** e **ExoWorld**. Ele transforma qualquer
dispositivo em sinais neutros e usa um **PerfilEntrada** (asset editavel no
Inspector) para decidir o que cada sinal faz no jogo.

## Pecas

- `IDispositivoEntrada` — contrato de um dispositivo (IMU, voz, joystick...).
- `SinalEntrada` — sinal neutro: `Origem`, `Nome`, `Valor`, `Fresco`.
- `PerfilEntrada` — lista de mapeamentos `origem + sinal -> acao`.
- `RoteadorEntrada` — um por cena; le os dispositivos e publica `Estado`.
- `AdaptadorImuUdp` — IMU por UDP/JSON (generaliza o antigo `EegUdpReceiver`).

## Como ativar em uma cena

1. Menu **SeriusGames → Criar Perfil de Entrada (IMU)**.
   Isso cria `Assets/Settings/PerfilEntrada_IMU.asset` com `forward` e `turn`.
2. Crie um GameObject `EntradaModular` e adicione **RoteadorEntrada**.
   Arraste o perfil criado para o campo `Perfil`.
3. No mesmo GameObject, adicione **AdaptadorImuUdp**.
   - `id`: `IMU` (tem que ser igual ao campo `origem` do perfil).
   - `port`: `5005` (mesma porta da ponte Python).
   - `ativo`: ligue **somente quando for usar a IMU**.
4. No campo `Dispositivos` do RoteadorEntrada, arraste o proprio
   `AdaptadorImuUdp` (ou o GameObject que o contem).
5. No `DirectLocomotion` do jogador, arraste o `RoteadorEntrada` para o novo
   campo **Entrada Modular**.

## Regras de seguranca

- Tudo vem **desligado por padrao**: sem `entradaModular` e sem `ativo`, o jogo
  se comporta exatamente como antes.
- Teclado/XR tem prioridade: a entrada modular so e usada quando o manual esta
  parado (`LerManual()` retorna zero).
- O movimento continua passando por `MoveWithInput`, entao deadzone,
  suavizacao, histerese e o clamp anti-cone continuam valendo.
- O cronometro do VR_Cros nao foi alterado: continua comecando na 2a passagem.

## Proximas fases

- Fase 2: `AdaptadorJoystickUdp` + ponte serial/USB em Python.
- Fase 3: `AdaptadorVozUdp` + ponte Vosk offline em portugues.

As pontes falam o mesmo JSON por UDP, entao o Unity nao precisa conhecer os
detalhes de cada hardware.
