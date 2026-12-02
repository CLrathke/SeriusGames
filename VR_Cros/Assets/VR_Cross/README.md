# VR_Cros

Projeto VR (Unity 6 / URP / XR Interaction Toolkit 3.6.1) com corredor
realista, cadeira C400, NPC sentado e uma corrida cronometrada até o cone.

## Cena principal
`Assets/VR_Cross/Scenes/Cena_Corredor.unity` — única cena do Build Settings.
Ao abrir, o jogo começa sozinho: **não existe menu**.

## Jogo
- **Faixa guia amarela contínua** em “pirulito”: começa na linha de partida
  (`z=1,00`), sobe pelo centro, contorna o cone e retorna pelo mesmo trecho até
  a partida. Tem `0,14 m` de largura e `13,26 m` de linha pintada (`15,86 m` de
  percurso ida+volta), cabe entre as rodas traseiras e não tem colisor.
- A faixa branca em `z=1,00` marca largada e chegada: **a 1ª passagem para
  frente inicia a contagem**; a passagem de volta (volta completa) encerra e
  salva. O beep toca só no início.
- Cone centralizado a 6,00 m da cadeira (`z=6,00`); o laço da faixa passa a
  `1,33 m` do centro do cone, deixando `1,02 m` livres além do raio do cone.
- **Controle do paciente:** a cada quadro o sistema mede a distância das duas
  rodas traseiras à faixa. O ideal é a faixa exatamente no ponto médio entre
  elas. A nota de 0–100 combina desvio do centro (60%), equilíbrio entre as
  rodas (30%) e folga mínima de borda (10%). O resultado mostra tempo, nota de
  controle, desvio e equilíbrio.
- Tempos e métricas acumulados em `PlayerPrefs` e em
  `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json`.
- **Dados exportados:** `Dados_Trajetoria/` reúne CSVs brutos (geometria da
  faixa, tempos reais e volta de referência), `resumo.json` e 6 figuras. Gerado
  por `Tools/gerar_dados_trajetoria.py`.

## Estrutura
```
Assets/VR_Cross/
  Scenes/Cena_Corredor.unity   cena principal
  Prefabs/Corredor.prefab      ambiente (piso, paredes, teto, portas, janelas, placas)
  Scripts/
    CorridaCronometro.cs       cronômetro, som e persistência
    FaixaGuiaController.cs     traçado e malha única da faixa guia
    AvaliadorControleFaixa.cs  métrica das rodas (desvio/equilíbrio/nota)
    DirectLocomotion.cs        frente/trás (sem strafe)
    CadeiraC400Controller.cs   cadeira com giro pelo olhar
    CameraHeightFix.cs         altura/estabilidade da câmera sentada
    RampGroundFollow.cs        acompanhamento do piso
    FootStepController.cs      passos/som da cadeira
  Materials/                   URP Lit (cone, faixa, paredes, piso, portas, mesa)
  Audio/                       som da cadeira + beep da partida
  Editor/                      setups idempotentes e validações (MenuItem VR_Cross)
  VR_Kit/                      Starter Assets do XR Interaction Toolkit
```

## Controles
Somente frente/trás pelo `DirectLocomotion` (stick Y ou W/S). A cadeira gira
com o olhar. Não há mão, joystick ou locomoção novos. Encostar no cone para na
horizontal sem elevar a cadeira; a rampa continua sendo o único ajuste de Y
(`RampGroundFollow`).

## Validação
```
'/Applications/Unity/Hub/Editor/6000.6.9f1/Unity.app/Contents/MacOS/Unity' \
  -batchmode -quit -projectPath /Users/christianlang/VR_Cros \
  -executeMethod RodadaCorrida.Run \
  -logFile /Users/christianlang/VR_Cros/Logs/rodada_faixa_controle.log \
  -acceptSoftwareTermsForThisRunOnly
```
Resultado esperado: `exit=0`, `[VERIFICACAO] 100% OK` em todas as suítes,
sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

Salve a cena no Editor antes de fechar o Unity para rodar o batchmode.
Ver detalhes em `HISTORICO_ALTERACOES.md` e `Assets/VR_Cross/INSTRUCOES.md`.
