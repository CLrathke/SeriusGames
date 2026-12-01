# INSTRUCOES - VR_Cros / Corredor

Cena principal: `Assets/VR_Cross/Scenes/Cena_Corredor.unity` (única cena do Build Settings).

## Como jogar
1. Abra a cena e entre no Play/óculos. **Não há menu**: a corrida já começa ativa.
2. A cadeira C400 está à sua frente, com o NPC sentado. Olhe para frente e avance.
3. A **faixa branca no piso**, 1 m à frente da cadeira (`z=1,00`), marca a
   largada. Olhe levemente para baixo para vê-la. A **1ª passagem** para frente
   é silenciosa: nada é contado nem salvo. Volte para trás da faixa.
4. Na **2ª passagem** para frente, um beep suave avisa que a contagem começou —
   nenhum número aparece nesse momento.
5. O **cone laranja** está centralizado a 6,00 m da cadeira (`z=6,00`). Chegue
   a ~1 m dele para parar o tempo.
6. O resultado ("Tempo: XX.XX s") aparece **somente depois** de chegar e
   continua visível até a próxima contagem começar, para você poder voltar ao
   ponto de partida e ainda ver o tempo. Para tentar de novo, faça outra ida,
   volte e cruze a faixa pela 2ª vez: a nova contagem começa e os tempos
   anteriores permanecem salvos.

## Onde ficam os tempos
- `PlayerPrefs["VR_Cros_Corrida_Tempos"]`
- `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json`
  (um registro `{data, segundos}` por tentativa)

## Controles (inalterados)
- `DirectLocomotion`: somente frente/trás (stick Y ou W/S). Eixo X, A/D e
  giro por joystick não deslocam. A altura é travada durante o movimento:
  encostar no cone bloqueia na horizontal, mas não faz a cadeira subir nele.
- `CadeiraC400Controller`: a cadeira gira com o olhar.
- `CharacterController` no XR Origin, `CameraHeightFix`, `RampGroundFollow` e
  `FootstepController` permanecem como estavam. Nenhuma mão/joystick/controle
  novo foi adicionado.

## Estrutura relevante
| Caminho | Descrição |
|---------|-----------|
| `Prefabs/Corredor.prefab` | piso, paredes, teto, pilares, portas, janelas, placas |
| `Scripts/CorridaCronometro.cs` | cronômetro, som e persistência da corrida |
| `Scripts/DirectLocomotion.cs` | locomoção frente/trás |
| `Scripts/CadeiraC400Controller.cs` | cadeira com giro pelo olhar |
| `Materials/Cone_Laranja_URP.mat` | cone com texturas do pacote StylizedTrafficCone |
| `Materials/Faixa_Partida_Branca.mat` | faixa de partida |
| `Audio/inicio_contagem.wav` | beep leve de início |

## Manutenção (Editor)
- `VR_Cross > Corrida: cone, faixa e cronometro (sem menu)` — reaplica tudo de forma idempotente.
- `VR_Cross > Verificacao da corrida` — valida posições, materiais, UI e simula a regra da 2ª passagem + chegada.
- `VR_Cross > Auditoria de imersao (capturas)` — gera capturas em `Logs/` e o relatório `Logs/auditoria_immersao.log`.
- `VR_Cross > Rodada corrida ate o cone` — aplica + roda todas as validações.

## Medidas
Corredor com 4 m de largura, 12 m de comprimento, paredes de 3 m e teto de 3,2 m.
Cadeira/XR Origin em `(0, 0,05 / 0)`; olhos sentados em ~`(0, 1,329 / 0,170)`.
