# Modularidade da entrada — como conectar qualquer sensor ao jogo

> Esta página explica, de forma visual e simples, como o VR_Cros (e o ExoWorld)
> podem receber comandos de **IMU, voz, joystick serial/USB** sem reescrever o jogo.
> A ideia é que **qualquer pessoa consiga trocar de dispositivo mexendo em uma tabela**,
> não em código.

---

## 1. A ideia em uma frase

**O jogo não conhece o hardware. Ele conhece apenas “sinais” e “ações”.**
Qualquer dispositivo que consiga enviar um sinal vira um controle válido.

---

## 2. Analogia: a tomada universal

Imagine uma **tomada padrão** na parede:

- O jogo é a **tomada**.
- O dispositivo (IMU, voz, joystick) é o **aparelho**.
- O adaptador é o **plugue certo** para aquela tomada.
- O perfil é o **manual** dizendo qual botão faz o quê.

Você pode trocar o aparelho, mas a tomada continua a mesma.

```mermaid
flowchart LR
    A[Dispositivo físico<br/>IMU, voz, joystick] --> B[Adaptador<br/>tradutor]
    B --> C[Sinal padrão<br/>SinalEntrada]
    C --> D[Roteador<br/>maestro]
    E[Perfil de entrada<br/>tabela de comandos] --> D
    D --> F[Estado do controle<br/>movimento, giro, iniciar...]
    F --> G[Jogo<br/>DirectLocomotion / CorridaCronometro]
```

---

## 3. Antes e depois

| Situação | Antes | Agora (Fase 1) |
|---|---|---|
| IMU | `EegUdpReceiver` fixo no `DirectLocomotion` | `AdaptadorImuUdp` publica sinais neutros |
| Voz | não existia | pronto para entrar como adaptador |
| Joystick serial/USB | não existia | pronto para entrar como adaptador |
| Trocar dispositivo | editar código | editar um asset (`PerfilEntrada`) |
| Movimento | direto no script | passa pelo `RoteadorEntrada` |
| Segurança | dependia de `usarEeg` | tudo desligado por padrão |

---

## 4. Os 6 personagens do sistema

### 4.1. Dispositivo físico
É o hardware real:

- IMU no braço/cabeça;
- microfone para comandos de voz;
- Arduino/ESP32 com joystick;
- gamepad USB.

**Ele não sabe nada do jogo.** Só envia dados.

### 4.2. Adaptador
É o “tradutor”. Cada dispositivo tem um adaptador que implementa
`IDispositivoEntrada`.

Exemplo já implementado:

- `AdaptadorImuUdp`

O adaptador recebe dados (UDP, serial, voz) e transforma em `SinalEntrada`.

### 4.3. Sinal padrão (`SinalEntrada`)
É a “frase comum” que todos os dispositivos usam:

```csharp
public struct SinalEntrada
{
    public string Origem;   // "IMU", "Voz", "Joystick_USB"
    public string Nome;     // "forward", "turn", "axisY", "iniciar"
    public float Valor;     // -1..1 ou 0..1
    public bool Fresco;     // sinal recente?
}
```

Exemplo:

```text
("IMU", "forward", 1.0, fresco=true)
("Voz", "iniciar", 1.0, fresco=true)
("Joystick_USB", "axisY", 0.73, fresco=true)
```

### 4.4. Perfil de entrada (`PerfilEntrada`)
É o **dicionário de comandos**. Você edita no Inspector:

| Origem | Sinal | Ação | Escala | Inverter | Zona morta |
|---|---|---|---:|---|---:|
| `IMU` | `forward` | `MovimentoY` | 1.0 | não | 0.15 |
| `IMU` | `turn` | `Giro` | 0.5 | sim | 0.05 |
| `Voz` | `iniciar` | `Iniciar` | 1.0 | — | 0.50 |
| `Joystick_USB` | `axisY` | `MovimentoY` | 1.0 | sim | 0.15 |

**Trocar de dispositivo = trocar ou editar esta tabela.**

### 4.5. Roteador (`RoteadorEntrada`)
É o “maestro”. A cada frame:

1. Limpa o estado.
2. Pergunta aos adaptadores ativos quais sinais chegaram.
3. Aplica o perfil.
4. Aplica zona morta, escala, inversão e limites.
5. Publica um `EstadoControle`.

### 4.6. Jogo
O jogo não sabe de onde veio o comando. Ele só lê:

```csharp
if (raw.sqrMagnitude <= 0.0001f && entradaModular != null)
    raw = entradaModular.Estado.Movimento;
```

Ou seja:

- teclado/XR continuam com prioridade;
- se estiverem parados, a entrada modular entra;
- o movimento continua passando por `MoveWithInput`, com deadzone, suavização, histerese e bloqueio do cone.

---

## 5. Fluxo de um comando (passo a passo)

```mermaid
sequenceDiagram
    participant D as Dispositivo físico
    participant A as Adaptador
    participant S as SinalEntrada
    participant R as RoteadorEntrada
    participant P as PerfilEntrada
    participant G as Jogo

    D->>A: envia dado bruto (UDP/serial/voz)
    A->>S: cria sinal padrão
    S->>R: entrega sinal
    P->>R: fornece mapeamento
    R->>R: aplica zona morta, escala, inversão
    R->>G: publica Estado.Movimento
    G->>G: chama MoveWithInput()
```

---

## 6. Como integrar (passo a passo prático)

### 6.1. Abrir o projeto
1. Abra o Unity Hub.
2. Abra `SeriusGames/VR_Cros`.
3. Abra a cena:
   `Assets/VR_Cross/Scenes/Cena_Corredor.unity`

### 6.2. Criar o perfil
1. Menu: `SeriusGames → Criar Perfil de Entrada (IMU)`
2. Arquivo criado:
   `Assets/Settings/PerfilEntrada_IMU.asset`

### 6.3. Criar o roteador

**Atalho:** arraste o prefab pronto
`Assets/VR_Cross/Prefabs/EntradaModular.prefab` para a cena. Ele já vem com
perfil, roteador e adaptador IMU configurados.

Ou manualmente:

1. Crie um GameObject chamado `EntradaModular`.
2. Adicione `RoteadorEntrada`.
3. Arraste o perfil para o campo **Perfil**.
4. Deixe **Ativo** ligado.

### 6.4. Adicionar o adaptador IMU
1. No mesmo GameObject, adicione `AdaptadorImuUdp`.
2. Configure:
   - `Id`: `IMU`
   - `Port`: `5005`
   - `Timeout`: `0.6`
   - `Ativo`: desligado por enquanto
3. Arraste esse GameObject para a lista **Dispositivos** do roteador.

### 6.5. Conectar ao jogador
1. Selecione o objeto com `DirectLocomotion`.
2. Arraste `EntradaModular` para o campo **Entrada Modular**.

### 6.6. Testar
1. Dê Play com `AdaptadorImuUdp.Ativo = false`.
   - O jogo deve se comportar exatamente como antes.
2. Ligue a IMU e `AdaptadorImuUdp.Ativo = true`.
3. O movimento externo só entra quando teclado/XR estão parados.

### 6.7. Validar
- Menu: `SeriusGames → Verificacao entrada modular`
- Resultado esperado:

```text
[VERIFICACAO] 100% OK: nenhuma falha
```

---

## 7. Formato esperado dos dispositivos externos

Todos os dispositivos futuros podem falar o mesmo JSON por UDP:

### IMU

```json
{"device":"imu","forward":true,"turn":0.4,"yaw":0.2,"pitch":0.0,"roll":0.0,"vivo":true,"headVivo":true}
```

### Voz

```json
{"device":"voz","sinal":"iniciar","valor":1,"fresco":true}
```

### Joystick serial/USB

```json
{"device":"joystick_usb","sinal":"axisY","valor":0.73,"fresco":true}
{"device":"joystick_usb","sinal":"btn0","valor":1,"fresco":true}
```

O Unity não precisa conhecer o hardware: basta um adaptador que implemente
`IDispositivoEntrada` e publique `SinalEntrada`.

---

## 8. Segurança e padrão desligado

- `entradaModular` vem vazio por padrão.
- `AdaptadorImuUdp.ativo` vem `false`.
- Teclado/XR têm prioridade.
- O movimento continua passando por `MoveWithInput`.
- O cronômetro do VR_Cros continua começando na **2ª passagem**.
- O bloqueio do cone e a regra de Y da rampa não foram alterados.

---

## 9. Para quem é da área (detalhes técnicos)

### Estrutura do pacote

```text
Shared/com.seriusgames.entrada/
  package.json
  Runtime/
    IDispositivoEntrada.cs
    SinalEntrada.cs
    AcaoEntrada.cs
    EstadoControle.cs
    PerfilEntrada.cs
    RoteadorEntrada.cs
    Adaptadores/AdaptadorImuUdp.cs
  Editor/
    CriarPerfilEntrada.cs
    VerificacaoEntradaModular.cs
```

### Referência no projeto

Em `Packages/manifest.json`:

```json
"com.seriusgames.entrada": "file:../../Shared/com.seriusgames.entrada"
```

### Interface

```csharp
public interface IDispositivoEntrada
{
    string Id { get; }
    bool Ativo { get; }
    void Iniciar();
    void Parar();
    IEnumerable<SinalEntrada> Coletar();
}
```

### Integração mínima no `DirectLocomotion`

```csharp
using SeriusGames.Entrada;

public RoteadorEntrada entradaModular;

void Update()
{
    Vector2 raw = LerManual();

    if (raw.sqrMagnitude <= 0.0001f && entradaModular != null)
        raw = entradaModular.Estado.Movimento;

    // resto do fluxo original permanece igual
}
```

### Testes

O editor injeta sinais falsos no roteador e verifica:

- zona morta;
- escala e inversão;
- roteador desligado;
- sinal não fresco;
- origem/sinal fora do perfil;
- comando de voz;
- soma limitada a 1;
- ausência de perfil.

---

## 10. Próximas fases

### Fase 2 — joystick serial/USB

- ponte Python lê serial (`AXIS_Y=0.73;BTN0=1`);
- converte para JSON UDP;
- Unity usa o mesmo adaptador genérico.

### Fase 3 — voz

- ponte Python com Vosk offline em português;
- comandos como `iniciar`, `parar`, `esquerda`;
- mesmo JSON UDP.

```mermaid
flowchart LR
    A[Arduino/ESP32] --> B[Ponte Python serial->UDP]
    B --> C[AdaptadorJoystickUdp]
    D[Microfone] --> E[Ponte Vosk->UDP]
    E --> F[AdaptadorVozUdp]
    C --> G[RoteadorEntrada]
    F --> G
    G --> H[DirectLocomotion]
```

---

## 11. FAQ

### Preciso programar para trocar de dispositivo?
Não. Você edita o `PerfilEntrada` e liga/desliga o adaptador.

### Posso usar dois dispositivos ao mesmo tempo?
Sim. O roteador soma os sinais e limita o resultado a 1.

### Isso muda a corrida do VR_Cros?
Não. O cronômetro continua começando na 2ª passagem e o cone continua parando o tempo.

### Isso cria controles novos?
Não. Continuam apenas `DirectLocomotion`, `CameraHeightFix`, `RampGroundFollow`, `FootstepController`, `CharacterController` e `XR Origin`.

### E se a ponte parar de enviar dados?
O watchdog zera o sinal. O jogador para, em vez de ficar andando sozinho.

---

## 12. Resumo final

```text
Hardware -> Adaptador -> SinalEntrada -> RoteadorEntrada + PerfilEntrada -> EstadoControle -> Jogo
```

A modularidade está em **não deixar o jogo conhecer o hardware**.
O jogo só conhece sinais e ações. O resto é configuração.
