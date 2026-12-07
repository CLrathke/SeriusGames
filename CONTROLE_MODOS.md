# Controle da cadeira por modos (EMOTIV imagética, EMOTIV só IMU, joystick e voz)

Integração feita sobre o projeto **VR_CROS_SeriusGames** (`VR_Cros`), mantendo o
comportamento atual da cadeira (DirectLocomotion + CadeiraC400Controller, giro
pelo olhar, cena do corredor) e adicionando quatro modos selecionáveis por um
menu: **EMOTIV imagética**, **EMOTIV só IMU**, **Joystick** e **Voz**.

---

## 1. O que foi adicionado

Pasta `VR_Cros/Assets/VR_Cross/Scripts/Controle/`:

| Arquivo | Função |
|---|---|
| `ModoControle.cs` | Enum com os modos: `Emotiv` (imagética), `Imu` (só IMU), `Joystick`, `Voz`. |
| `GerenciadorModoControle.cs` | Liga/desliga adaptadores, controles nativos e giro pelo olhar conforme o modo. |
| `AdaptadorVozUdp.cs` | Recebe os comandos de voz da ponte Python por UDP (porta 5006). |
| `AdaptadorJoystick.cs` | Joystick/controle VR como dispositivo modular opcional. |
| `MenuModoControle.cs` | Menu world-space + atalhos de teclado e controle. |

Também foram alterados:

| Arquivo | Alteração |
|---|---|
| `VR_Cross/Scripts/DirectLocomotion.cs` | Aceita giro modular, direção pela frente do rig e comando `Parar`. |
| `VR_Cross/Scripts/CadeiraC400Controller.cs` | `AlinharComRig()` e giro pelo olhar robusto quando o rig já girou. |
| `VR_Cross/Editor/ConfigurarControleCompleto.cs` | Monta tudo com um clique pelo menu do Unity. |
| `ExoWorld/Bridge/ponte_voz.py` | Ponte de voz em português (UDP/JSON), com Vosk, Google e modo texto. |

O perfil de entrada (`PerfilEntrada_ControleCompleto.asset`) é criado pelo script
de Editor em `Assets/Settings/`.

---

## 2. Como aplicar no Unity (um clique)

1. Abra o projeto `VR_Cros` no Unity.
2. Abra a cena `Assets/VR_Cross/Scenes/Cena_Corredor.unity`.
3. No menu superior, clique em:
   **VR_Cross → Controle → Configurar Controle Completo**
4. Salve a cena (`Ctrl+S`).

O script:

- cria/reaproveita `Assets/Settings/PerfilEntrada_ControleCompleto.asset`;
- cria o objeto `ControleModos_Cadeira` na cena com:
  - `RoteadorEntrada`
  - `AdaptadorImuUdp` **EMOTIV** (porta 5005)
  - `AdaptadorVozUdp` **Voz** (porta 5006)
  - `AdaptadorImuUdp` **IMU** (porta 5007)
  - `AdaptadorJoystick` **Joystick**
  - `GerenciadorModoControle`
  - `MenuModoControle`
- liga o `DirectLocomotion` e a `CadeiraC400Controller` da cena ao gerenciador;
- deixa o modo inicial como **Joystick** (controle nativo + giro pelo olhar,
  comportamento anterior).

Pode rodar o menu quantas vezes quiser: ele reaproveita o que já existe.

> **Automático:** ao abrir `Cena_Corredor` (ou terminar uma compilação com ela
> aberta), o `ConfiguracaoAutomaticaControle` executa o setup acima sozinho se o
> objeto ainda não existir. Basta conferir `ControleModos_Cadeira` na Hierarchy,
> salvar com `Ctrl+S` e dar **Play**. Se preferir forçar, use
> **VR_Cross → Controle → Garantir Controle Na Cena Aberta**.
>
> **Fallback em runtime:** se mesmo assim a cena estiver sem o objeto, o
> `InicializadorControleRuntime` cria tudo ao dar Play — e o próprio
> `DirectLocomotion` chama essa garantia no `OnEnable`, que executa em todo Play
> mesmo com Reload Domain/Scene desligados. O menu aparece no
> **Game view/headset**, não na Scene view. O modo inicial é sempre o
> **Joystick**, sem salvar preferência.

---

## 3. Modos de controle

| Modo | Tecla | Comportamento |
|---|---|---|
| **EMOTIV (imagética)** | `1` | O “push” da imagética anda para frente; o yaw calibrado gira. Usa o adaptador **EMOTIV**, porta **5005**, e exige a **ponte completa** (`emotiv_imagery_to_unity.py`). |
| **EMOTIV (só IMU)** | `2` | Só a cabeça, sem imagética: pitch = frente/ré, yaw = girar. Usa o adaptador **IMU**, porta **5007**; a ponte completa também alimenta esta porta. |
| **Joystick** | `3` | Joystick/controle nativo + giro pelo olhar (comportamento anterior). |
| **Voz** | `4` | Comandos de voz: frente, ré, esquerda, direita, parar (porta **5006**). |

Abrir/fechar o menu:

- **PC:** `Tab` abre/fecha, `Esc` fecha, `1` a `4` escolhem direto.
- **Controle VR:** botão **Start/menu** abre/fecha; **A/X** avança para o
  próximo modo. Os botões do painel também funcionam com mouse ou com o raio do
  controle (se a cena tiver ray interactor).

Nos modos modulares (EMOTIV imagética, EMOTIV só IMU e voz):

- o teclado e o joystick nativos ficam **desligados** para não competir;
- o giro pelo olhar fica **desligado**;
- a cadeira é alinhada com a frente do rig;
- o movimento anda na direção da **frente da cadeira**, não na direção do olhar.

No modo **Joystick** nada disso é ativado: o comportamento nativo (controles +
giro pelo olhar) é preservado.

---

## 4. Portas UDP

| Dispositivo | Porta | Ponte |
|---|---|---|
| EMOTIV (imagética) | **5005** | `ExoWorld/Bridge/emotiv_imagery_to_unity.py` |
| Voz | **5006** | `ExoWorld/Bridge/ponte_voz.py` |
| EMOTIV (só IMU) | **5007** | mesma ponte do EMOTIV (stream `mot`) |
| Comandos (calibrar/estado) | **5008** | `emotiv_imagery_to_unity.py` (ponte completa) |

A ponte completa (`emotiv_imagery_to_unity.py`) envia os dados **para 5005 e
5007 ao mesmo tempo** (ajustável com `--udp-port-extra`), então os dois modos
EMOTIV funcionam com a mesma janela Python. O launcher `iniciar_ponte.sh` já
sobe essa ponte completa. O adaptador do modo escolhido é o único que alimenta o
`RoteadorEntrada`.

Os adaptadores ficam **desligados** até o modo correspondente ser escolhido. Isso
evita abrir portas desnecessárias e não altera o jogo atual. O status da ponte e
da calibração, porém, é lido por um heartbeat na porta de comando, então
aparece em qualquer modo.

---

## 5. Teste rápido no PC

### 5.1 Menu e modo padrão

1. Dê Play na cena.
2. Use o joystick/teclado: deve andar e girar como antes.
3. Aperte `Tab`: o menu aparece com os quatro modos.
4. Escolha **Joystick** (`3`) para voltar ao comportamento original.

### 5.2 Voz sem microfone (modo texto)

No terminal (na pasta `ExoWorld/Bridge`):

```bat
python ponte_voz.py --motor texto
```

No Unity:

1. Aperte `Tab` e escolha **Voz** (ou tecle `4`).
2. No terminal, digite e dê Enter:
   - `go` → anda por ~2 s
   - `right` → gira por ~0,7 s
   - `left` → gira para o outro lado
   - `reverse` → dá ré
   - `stop` → para na hora

O terminal mostra o que foi reconhecido: `[voz] 'frente' -> frente`.

### 5.3 Voz com microfone

Instale as dependências conforme o motor:

```bat
pip install vosk sounddevice
python ponte_voz.py --motor vosk --vosk-model C:\caminho\modelo-pt
```

ou, com internet:

```bat
pip install SpeechRecognition pyaudio
python ponte_voz.py --motor google
```

Com `--motor auto`, o script tenta Vosk (se `--vosk-model` existir), depois
Google, e por fim o modo texto.

### 5.4 EMOTIV (imagética e só IMU)

Os dois modos EMOTIV usam a **mesma ponte completa**, que inscreve tanto o
stream de imagética (`com`) quanto o de IMU (`mot`):

```bat
python emotiv_imagery_to_unity.py --auto-conectar
```

O atalho `iniciar_ponte.sh` já executa esse comando. A ponte envia os dados
**para 5005 e 5007 ao mesmo tempo**:

| Modo no menu | Adaptador | Porta | O que move |
|---|---|---|---|
| **EMOTIV (imagética)** (`1`) | EMOTIV | 5005 | `forward` (push da imagética) → frente; `yaw` calibrado → giro. |
| **EMOTIV (só IMU)** (`2`) | IMU | 5007 | `pitch` → frente/ré; `yaw` → giro. Sem imagética. |

No modo **EMOTIV (só IMU)** o controle fica **igual a botões WSAD**:

- cabeça para baixo = **W** (frente);
- cabeça para cima = **S** (ré);
- olhar levemente para a esquerda = **A** (girar à esquerda);
- olhar levemente para a direita = **D** (girar à direita).

A ponte converte a IMU em `-1`, `0` ou `+1`: passou do limiar, ativa; voltou ao
centro, para. Nesse modo a imagética (`forward`/"push") e `roll` não são usados.

No modo **EMOTIV (imagética)** o `forward` funciona **sem calibração** (depende
do stream `com` do Cortex); o giro pelo `yaw` precisa de calibração. Se um eixo
estiver invertido, use as caixas **Inverter eixo** da própria ponte
(yaw/pitch/roll).

> Use sempre a **ponte completa** para o modo imagética. O atalho
> `emotiv_imu_to_unity.py` (ou `--somente-mot`) desliga o stream `com` e serve
> apenas para o modo **EMOTIV (só IMU)**.

#### Calibração no jogo (iOS/VR), sem enxergar a janela Python

A ponte escuta comandos UDP em `--cmd-port` (padrão **5008**) e responde ao
mesmo endereço/porta de origem. No jogo:

1. Abra o menu (`Tab` no PC ou **Start/Menu** no controle VR).
2. Clique em **Calibrar IMU (cabeça)** ou tecle `C`. Funciona em **qualquer
   modo** — não precisa selecionar EMOTIV/IMU antes.
3. O painel mostra **CALIBRAÇÃO: ONLINE/OFFLINE** e, durante a calibração, a fase e o
   tempo restante, iguais aos da janela Python.
4. Siga as instruções: postura neutra, virar à direita/esquerda, olhar para
   cima/baixo e inclinar.
5. Ao terminar, a ponte salva `ExoWorld/Bridge/calibracao_imu.json` e o menu
   mostra **CALIBRAÇÃO CONCLUÍDA**. Depois escolha **EMOTIV (imagética)** (`1`)
   ou **EMOTIV (só IMU)** (`2`) para usar a cabeça no controle.

O jogo envia o comando para `127.0.0.1`, para o broadcast dirigido de cada
interface e para o host fixo opcional. Cada destino é tentado separadamente: uma
falha de broadcast não impede o envio para o host fixo. Se a ponte estiver em
outro Mac/PC, mantenha os dois na mesma rede, libere a porta **5008/UDP** no
firewall e, se necessário, preencha `host` no componente `CalibradorImuRemoto`
(criado automaticamente no `ControleModos_Cadeira`).

O menu também mostra quando o modo atual está sem dados (“EMOTIV imagética / EMOTIV
só IMU / VOZ sem dados na porta …”), o que diferencia “ponte offline” de “ponte
online, headset parado”. O rótulo **CALIBRAÇÃO:** deixa claro que o status é da
ponte de calibração/IMU; no modo Voz, a ponte de voz (`ponte_voz.py`, UDP 5006) é
independente.

Sensibilidade (valores normalizados da IMU):

```bat
python emotiv_imagery_to_unity.py --auto-conectar --pitch-limiar 0.25 --yaw-limiar 0.20
```

- `--pitch-limiar`: `0,25` ≈ **5°** para ativar W/S;
- `--yaw-limiar`: `0,20` ≈ **9°** para ativar A/D;
- aumente o valor se estiver ativando com movimento pequeno demais.

### 5.5 Joystick modular (opcional)

O modo **Joystick** usa o joystick nativo do DirectLocomotion, igual a hoje.
Se quiser passar o joystick pelo perfil (para ajustar zona morta/inversão sem
código), desmarque `usarJoystickNativo` no `GerenciadorModoControle`; aí o
`AdaptadorJoystick` entra e o perfil mapeia `axisY`, `axisX`, `iniciar` e
`stop`.

---

## 6. Usando o Quest / outro PC na rede

Se o Unity roda no PC e a ponte roda em outro computador (ou vice-versa):

1. Descubra o IP do PC que roda o Unity (ex.: `192.168.0.10`).
2. Rode a ponte apontando para esse IP:
   ```bat
   python ponte_voz.py --udp-ip 192.168.0.10 --udp-port 5006
   ```
3. Libere as portas **UDP 5005, 5006, 5007 e 5008** no firewall do Windows.
4. Os dois dispositivos precisam estar na mesma rede.

### Meta Quest: qual IP usar

- **Quest Link / Air Link:** o Unity roda no PC. As pontes também rodam no PC e
  usam `127.0.0.1` (padrão). Não precisa mexer em IP.
- **Build standalone no Quest:** o Unity roda no headset. Quem recebe o UDP é o
  Quest, então a ponte no PC deve apontar para o **IP do Quest**:
  ```bat
  python ponte_voz.py --udp-ip 192.168.0.50 --udp-port 5006
  ```
  Substitua `192.168.0.50` pelo IP do Quest na rede Wi-Fi. O PC e o Quest
  precisam estar na mesma rede.

> Para testar com o headset real, desative o objeto **XR Device Simulator** na
> Hierarchy da `Cena_Corredor`. Ele serve para simular o VR com teclado/mouse no
> PC e pode disputar a entrada com os controles reais. Para voltar a testar sem
> headset, ative-o de novo.

---

## 7. Ajustes úteis

### Velocidade da cadeira (nível 1)

No `DirectLocomotion` do XR Origin, o campo **`Speed`** está em
**`0,357632` m/s (≈ 1,29 km/h)**, seguindo o manual da C400: máximo de 4 mph
dividido em 5 níveis. A ré usa **`backwardSpeedFactor = 0,625`**, pois o manual
informa aproximadamente 2,5 mph de ré contra 4 mph de frente.

Também foram aplicados do manual: degrau máximo de **0,06096 m**, inclinação
máxima de **10°** e roda traseira de **0,100 m** de raio. Detalhes em
`C400_ESPECIFICACOES.md`.

### Raio de giro modular

No modo modular (EMOTIV imagética, EMOTIV só IMU, voz ou joystick modular), A/D
giram no próprio eixo quando a cadeira está parada. Quando W/S estão ativos, o
giro é limitado ao **raio mínimo de 0,6604 m** da C400, para o movimento seguir
um arco em vez de girar no lugar.

### Velocidade do giro modular

No `DirectLocomotion` (componente do XR Origin):

- `Giro Modular Velocidade` (padrão `90` graus/s).
- `Aceitar Controles Nativos` / `Aceitar Giro Modular` /
  `Mover Na Direcao Do Rig` são controlados pelo gerenciador; não precisa mexer.

### Sensibilidade dos sinais

No asset `Assets/Settings/PerfilEntrada_ControleCompleto.asset`, cada linha tem:

- `escala` — multiplicador;
- `zonaMorta` — abaixo disso o sinal vira zero;
- `inverter` — inverte o sentido.

Exemplo: se "esquerda" da voz estiver invertendo, marque `inverter` no
mapeamento `Voz / turn` ou troque o sinal na ponte.

### Duração dos comandos de voz

```bat
python ponte_voz.py --motor texto --forward-hold 3 --turn-hold 0.5
```

- `--forward-hold` / `--backward-hold`: quanto tempo "frente"/"ré" continua.
- `--turn-hold`: quanto tempo "esquerda"/"direita" continua girando.
- `--stop-hold`: duração do pulso de "parar".

---

## 8. Se o menu não montar sozinho

Você pode ligar manualmente:

1. Crie um objeto vazio `ControleModos_Cadeira`.
2. Adicione os componentes:
   `RoteadorEntrada`, `AdaptadorImuUdp` (2×), `AdaptadorVozUdp`,
   `AdaptadorJoystick`, `GerenciadorModoControle`, `MenuModoControle`.
3. No `RoteadorEntrada`, arraste o perfil
   `Assets/Settings/PerfilEntrada_ControleCompleto.asset` e os quatro
   adaptadores para a lista `dispositivos`.
4. No `GerenciadorModoControle`, arraste:
   - `DirectLocomotion` do XR Origin;
   - `CadeiraC400Controller`;
   - o `RoteadorEntrada`;
   - os adaptadores EMOTIV, Voz, IMU e Joystick.
5. No `MenuModoControle`, arraste o `GerenciadorModoControle`.
6. No `DirectLocomotion`, arraste o `RoteadorEntrada` para `entradaModular`.

---

## 9. Diagnóstico

- **Menu não aparece:** o menu só existe em **Play mode** (não aparece na
  Scene view) e deve abrir sozinho na frente da câmera. Faça nesta ordem:
  1. Pare o Play e pressione `Ctrl+R` para recompilar.
  2. Com `Cena_Corredor` aberta, confira na Hierarchy se existe
     `ControleModos_Cadeira`. Se não existir, use
     **VR_Cross → Controle → Garantir Controle Na Cena Aberta** (ou
     **Configurar Controle Completo**) e salve com `Ctrl+S`.
  3. Dê Play e olhe o **Game view** (ou o headset). No Console deve aparecer
     `[CONTROLE] Menu pronto...` e `[CONTROLE] Modo: Joystick...`.
  4. Se o painel estiver fechado, aperte `Tab` (PC) ou o botão Start/menu do
     controle VR. `1` a `4` escolhem o modo direto, mesmo com o painel fechado.
  Se o Console mostrar `error CS`, o menu não é criado até o erro ser corrigido.
- **Quest Link/Air Link: nada aparece no headset:** confira
  **Edit → Project Settings → XR Plug-in Management → aba Windows →
  Initialize XR on Startup**. Ele precisa estar **ligado** para o XR iniciar no
  Play do Editor. O runtime OpenXR do Windows deve ser o **Meta Horizon**
  (`oculus_openxr_64.json`). Desative também o `XR Device Simulator` da cena.
- **A cadeira não anda ao abrir a cena:** o último modo escolhido é salvo em
  `PlayerPrefs`. Se ele era Voz/EMOTIV e a ponte não está rodando, volte ao
  **Joystick** pelo menu (`3`) ou desligue `salvarPreferencia` no
  `GerenciadorModoControle`.
- **Voz não anda:** confira se o modo **Voz** está selecionado e se o terminal
  mostra os comandos reconhecidos. O adaptador considera o sinal perdido após
  `0,6 s` sem pacote.
- **Porta ocupada:** feche outras instâncias da ponte. Cada adaptador abre uma
  porta UDP exclusiva.
- **Giro invertido:** marque `inverter` no mapeamento correspondente do perfil.
- **Cadeira desalinhada ao trocar de modo:** o gerenciador chama
  `AlinharComRig()` ao entrar em modo modular; se a cena tiver sido alterada,
  confirme que a cadeira é filha do XR Origin (como na cena do corredor).
- **Nada muda no modo Joystick:** é o esperado. O comportamento nativo só é
  alterado quando você escolhe EMOTIV imagética, EMOTIV só IMU, Voz ou o
  joystick modular.
