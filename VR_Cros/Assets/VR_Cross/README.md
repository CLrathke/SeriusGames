# VR_Cros

Projeto VR (Unity 6 / URP / XR Interaction Toolkit 3.6.1) com corredor
realista, cadeira C400, NPC sentado e uma corrida cronometrada até o cone.

## Cena principal
`Assets/VR_Cross/Scenes/Cena_Corredor.unity` — única cena do Build Settings.
Ao abrir, o jogo começa sozinho: **não existe menu**.

## Jogo
- Faixa branca 1 m à frente da cadeira (`z=1,00`): a 1ª passagem é silenciosa;
  o tempo começa na **2ª passagem para frente** (ida → volta → ida).
- Beep leve apenas no início real; o tempo só aparece na tela depois de concluir e fica visível até a próxima contagem começar.
- Cone centralizado a 6,00 m da cadeira (`z=6,00`).
- Tempos acumulados em `PlayerPrefs` e em
  `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json`.

## Estrutura
```
Assets/VR_Cross/
  Scenes/Cena_Corredor.unity   cena principal
  Prefabs/Corredor.prefab      ambiente (piso, paredes, teto, portas, janelas, placas)
  Scripts/
    CorridaCronometro.cs       cronômetro, som e persistência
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
  -logFile /Users/christianlang/VR_Cros/Logs/rodada_corrida.log \
  -acceptSoftwareTermsForThisRunOnly
```
Resultado esperado: `exit=0`, `[VERIFICACAO] 100% OK` em todas as suítes,
sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

Salve a cena no Editor antes de fechar o Unity para rodar o batchmode.
Ver detalhes em `HISTORICO_ALTERACOES.md` e `Assets/VR_Cross/INSTRUCOES.md`.
