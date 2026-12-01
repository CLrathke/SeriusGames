# Ponto de restauração — Fase 2 EXOWORLD XR (realismo máximo)
Data: 2026-11-24 23:52

## Conteúdo
- Assets/Scenes/Fase2_SaoPaulo.unity (cena salva, MASP e calibração preservados)
- Assets/Editor/ (RealismoPaulista, RealismoUrbano, RealismoSemaforos, RealismoIluminacao e ferramentas permanentes)
- Assets/Scripts/ (inclui MotoboyMover.cs)
- Assets/Urban/ (texturas PBR, modelos CC0, prédios OSM, HDRIs, créditos)
- Assets/XR/XRGeneralSettingsPerBuildTarget.asset
- Logs relevantes (validação final e aplicação dos patches)

## Validação final
[VRM] RESUMO OK — 29/29 critérios
Prédios: 5 renderers / 329.640 vértices / sombras só no grupo próximo
Detalhes: 10 motoboys, 16 mobiliário, 12 telas CC0, 8 árvores, 2 faixas, 3 placas, 1 grade
Simulação: 150 nós de pedestres, 14 carros, 1 TrafficLight, 6 semáforos visuais
Calibração: speed 0,97 | passo 1,1 s | olhos 1,80 m | bob 0,02/0,01/0,8
EEG/IMU off, sem HUD de imagética, iluminação fixa, XR init 1
MASP: (-19,26; 2,94; -19,03) scale 2

## Notas
- Não é repo Git; este zip é o ponto de restauração.
- Backup anterior (pré-realismo) em /private/var/folders/48/3bm7z90x59s8d7_2bt5d64mr0000gn/T/Fase2_SaoPaulo_antes_realismo_max_20261124_232505.unity
- Skybox Epic_BlueSunset mantido para não alterar iluminação ambiente fixa.
- iFood: apenas referência visual; modelo procedural, sem asset oficial.
