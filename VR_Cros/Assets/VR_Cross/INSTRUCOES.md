# INSTRUCOES - VR_Cros / Corredor

Cena principal: `Assets/VR_Cross/Scenes/Cena_Corredor.unity` (única cena do Build Settings).

## Como jogar
1. Abra a cena e entre no Play/óculos. **Não há menu**: a corrida já começa ativa.
2. A cadeira C400 está à sua frente, com o NPC sentado. Olhe para frente e avance.
3. A **faixa branca no piso**, 1 m à frente da cadeira (`z=1,00`), marca a
   largada e a chegada. Olhe levemente para baixo para vê-la.
4. Siga a **faixa guia amarela contínua**: ela sobe pelo centro, contorna o
   cone e volta ao ponto de partida. Mantenha a faixa igualmente entre as duas
   rodas traseiras para obter a melhor nota de controle.
5. **Cruzar a faixa branca para frente** inicia a contagem, com um beep suave.
   Durante a corrida aparece apenas um texto discreto ("Contando..."), sem o
   tempo.
6. O **cone laranja** está centralizado a 6,00 m da cadeira (`z=6,00`) e marca
   o ponto de retorno. A faixa passa com folga ao redor dele.
7. **Cruzar a faixa de volta** (volta completa) encerra a tentativa: o tempo
   para e é salvo junto com a nota de controle, o desvio e o equilíbrio.
8. O resultado ("Tempo: XX.XX s" + controle) aparece **somente depois** de
   concluir e continua visível até a próxima contagem começar. Para tentar de
   novo, cruze a faixa para frente novamente; os registros anteriores
   permanecem salvos.

## Como o controle é medido
- O ponto médio entre as duas rodas traseiras escolhe o ramo da faixa; as duas
  rodas são medidas contra a mesma tangente.
- **Desvio do centro:** distância lateral do ponto médio à linha (ideal 0 cm).
- **Equilíbrio:** diferença entre a distância da roda esquerda e da direita à
  linha (ideal 0 cm = faixa centrada entre elas).
- **Nota 0–100:** desvio médio (60%), equilíbrio médio (30%) e pior folga de
  borda (10%). A faixa tem 14 cm de largura; a linha pintada tem 13,26 m
  (percurso ida+volta de 15,86 m).

## Onde ficam os tempos e as métricas
- `PlayerPrefs["VR_Cros_Corrida_Tempos"]`
- `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json`
  (um registro por tentativa com `data`, `segundos`, `controle`,
  `desvioMedioCm`, `equilibrioRodasCm`, `desvioMaximoCm`, `folgaMinimaCm`)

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
| `Scripts/FaixaGuiaController.cs` | traçado e malha única da faixa guia contínua |
| `Scripts/AvaliadorControleFaixa.cs` | métrica das rodas e nota de controle |
| `Scripts/DirectLocomotion.cs` | locomoção frente/trás |
| `Scripts/CadeiraC400Controller.cs` | cadeira com giro pelo olhar |
| `Materials/Cone_Laranja_URP.mat` | cone com texturas do pacote StylizedTrafficCone |
| `Materials/Faixa_Guia_Continua.mat` | faixa guia amarela |
| `Materials/Faixa_Partida_Branca.mat` | faixa de partida |
| `Audio/inicio_contagem.wav` | beep leve de início |

## Manutenção (Editor)
- `VR_Cross > Corrida: cone, faixa e cronometro (sem menu)` — reaplica tudo de forma idempotente.
- `VR_Cross > Faixa continua + metrica de controle` — recria a faixa e liga o avaliador.
- `VR_Cross > Limpeza de duplicados da cena` — mantém um único Corredor, folha, interfone e painel de resultado.
- Ao abrir o Editor sem cena (estado deixado por batchmode), `AbrirCenaPrincipal` restaura `Cena_Corredor` automaticamente.
- `VR_Cross > Verificacao da corrida` — valida posições, materiais, UI e simula a largada/chegada.
- `VR_Cross > Verificacao faixa continua + controle` — valida geometria da faixa, folga do cone e nota.
- `VR_Cross > Auditoria de imersao (capturas)` — gera capturas em `Logs/` e o relatório `Logs/auditoria_immersao.log`.
- `VR_Cross > Rodada corrida ate o cone` — limpa duplicados, aplica e roda todas as validações.

## Medidas
Corredor com 6 m de largura e 15 m de comprimento; paredes em `x=±3,05` e teto
em `y=2,68`. Cadeira/XR Origin em `(0, 0,05 / 0)`; olhos sentados em
~`(0, 1,329 / 0,170)`. Faixa guia: `13,26 m` de linha pintada (`15,86 m`
ida+volta), `0,14 m` de largura, laço de `1,33 m` ao redor do cone (folga livre
de `1,02 m` além do raio).
