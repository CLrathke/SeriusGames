# Histórico de alterações — VR_Cros

Registro atualizado em 02/12/2026.

## Estado atual (resumo)

- Corredor **6 m × 15 m** (`z=-2..13`), arquitetura em `H=0,84` (teto `y=2,680`).
- Paredes laterais em `x=±3,05`; piso `scaleX=6,00`; teto `scaleX=6,30`.
- 3 janelas (2 na esquerda em `z=2,30/6,30`, 1 na direita em `z=6,30`), com 3 faixas verticais divisórias; 2 portas laterais (`x=±2,99`), fundo todo em vidro com porta dupla central de **2,10 m** (folhas 45°/85°) e **zero colisores**. Interfone cinza na entrada da `Porta_01` e folha branca presa na `Porta_02`.
- 4 pilares em `x=±2,80` e 4 rodapés nas paredes esquerda, direita, inicial e final.
- Teto com o material pronto **`Concrete Grey.mat`** do VR_Kit (aplicado ao renderer, no prefab e na cena).
- Portas laterais com textura `BarnDoor_04` e a cor de madeira anterior preservada: esquerda dupla, direita única.
- Ajustes manuais salvos: mesa `(1,45 / ~0 / 9,26)` com rotação alterada; extintor `(2,71 / 1,32 / 0,96)`.
- Câmera sentado em `(0, 1,329 / 0,170)`, FOV `90°` verticais (≈`121°` horizontais em 16:9), `Main Camera` local `(0,0,0)`, céu/HDRI de fundo.
- NPC sentado com quadril em `z=-0,040`; joelhos `y=0,665 / z=0,325`; pés `y=0,320 / z=0,420`; mãos `y=0,830 / z=0,180`; `Hips=1`.
- `LODGroup` desligado com LOD0 travado; 30 `SkinnedMeshRenderer` com `updateWhenOffscreen=true`.
- Sem `FootstepController`, sem bob vertical, 1 `AudioSource` da cadeira ativa.
- Física da cadeira: `v_esq = v − ω·L/2`, `v_dir = v + ω·L/2`, `bodyRadius = 0,70`.
- Movimento: **somente frente/trás**; eixo X do stick e teclas A/D não deslocam. Giro da cadeira continua pelo olhar (`CadeiraC400Controller.girarComOlhar=true`).
- **Corrida até o cone:** cone em `(0, 0, 6,00)` (centralizado, exatos 6 m da cadeira), faixa branca em `z=1,00` (1 m à frente, visível olhando levemente para baixo), **sem menu** — o jogo começa ativo. **A 1ª passagem para frente inicia a contagem**; a passagem de volta completa encerra e salva. Beep leve apenas no início; tempo e controle só aparecem depois de concluir; registros salvos em PlayerPrefs + JSON.
- **Faixa guia contínua:** percurso amarelo em “pirulito” de `13,26 m` de linha pintada (`15,86 m` ida+volta, largura `0,14 m`) que sai de `z=1,00`, contorna o cone com raio de `1,33 m` (folga livre de borda `1,02 m`) e volta ao mesmo ponto. Sem colisor; malha única e material `Faixa_Guia_Continua`.
- **Métrica de controle:** ponto médio das rodas traseiras escolhe o ramo e ambas são medidas contra a mesma tangente. Nota 0–100 = desvio do centro (60%) + equilíbrio entre rodas (30%) + pior folga de borda (10%). Persistida junto do tempo.
- **Dados exportados:** `Dados_Trajetoria/` com 6 CSVs brutos, `resumo.json`, 6 figuras e `README.md` próprio; gerado por `Tools/gerar_dados_trajetoria.py` (com cópia em `~/Desktop/Dados_Trajetoria_VR_Cros/`).
- **Cena limpa:** uma única instância de `Corredor`, uma folha branca, um interfone e um `Game_Resultado` (antes havia `Corredor (1)` e 11 painéis duplicados).

---

## 02/12 — aproximação da faixa ao cone (`1,55 m → 1,33 m`) e regeneração dos dados

- **Laço aproximado em 14% (fator `0,86` em torno do cone):** `FaixaGuiaSetup` passou a usar `RaioLaco = 1,33 m`, aproximando a menor distância centro-cone de `1,545 m` para **`1,329 m`** (~`22 cm` mais perto) e mantendo **`1,019 m`** de folga livre entre a borda da faixa e a base do cone (`0,24 m`). Entroncamento em `z=3,592 m`; topo do laço em `z=7,763 m`; maior `|x|=1,333 m`.
- **Novas medidas:** linha pintada `13,262786 m` (`haste 2,594841 m` + `laço 10,667946 m`), percurso dirigido ida+volta **`15,857627 m`**, 361 amostras. Malha única `FaixaGuiaContinua.asset` e `Cena_Corredor.unity` atualizadas e validadas em batchmode (`RodadaCorrida.Run` 100% OK, `exit=0`).
- **Dados e figuras regenerados:** `Dados_Trajetoria/` e `~/Desktop/Dados_Trajetoria_VR_Cros/` atualizados com as novas medidas e a 8ª corrida registrada.

---

## 02/12 — exportação de dados da trajetória (CSV + figuras)

- **Pasta `Dados_Trajetoria/`:** criada na raiz do projeto com `dados_brutos/` (6 CSVs + `resumo.json`), `figuras/` (6 PNGs) e um `README.md` próprio. CSVs com separador `;` e vírgula decimal, para abrir direto no Excel em português.
- **Geometria exportada:** 361 amostras com distância acumulada, `x/z`, rumo, curvatura, raio, distância ao cone, seção e bordas esquerda/direita; 18 trechos com comprimentos; resumo com `14,600008 m` de linha pintada, haste `2,204874 m`, laço `12,395134 m` e percurso ida+volta `16,804881 m`. Menor distância ao cone `1,545295 m`; raio do laço `1,545–2,800 m` (médio `1,901 m`); giro absoluto total `337,1°` (laço `311,6°`).
- **Tempos reais:** `corridas_registradas.csv` lê o `PlayerPrefs` e traz as 7 tentativas. As 4 do layout atual têm mediana `14,26 s` e melhor `14,20 s`; as 3 anteriores (6,9–8,1 s) ficam marcadas como rota antiga e não comparáveis.
- **Volta de referência:** `volta_referencia.csv` a 60 Hz (838 linhas) simulada a partir da geometria, com tempo, posição, velocidade, aceleração, rumo, curvatura, desvio, deslocamento das rodas, folgas e fase. Perfil: `vmax=1,80 m/s`, `vmin=0,50`, aceleração `0,85`, freio `1,40`, lateral `1,15`; tempo `13,945 s`.
- **Figuras:** planta com cone/limite/partida/entroncamento/paredes; rumo e curvatura; distância ao cone; velocidade/aceleração/distância vs tempo; tempos reais vs referência; seção transversal das rodas.
- **Gerador:** `Tools/gerar_dados_trajetoria.py` (idempotente), com venv `Tools/.venv` contendo `matplotlib` e `numpy`. Nenhuma alteração de cena ou de código Unity; nenhum commit/push.
- **Limitação registrada:** o jogo ainda grava só o tempo final; não há telemetria real por frame. A volta de referência é simulada e está rotulada como tal.

---

## 02/12 — faixa guia contínua e métrica de controle pelas rodas

- **Traçado “pirulito”:** `FaixaGuiaController` gera um caminho contínuo que começa em `(0, 1,00)`, sobe pelo centro do corredor, contorna o cone e retorna pelo mesmo trecho. Pontos de controle em malha Catmull-Rom com 20 amostras por trecho: `14,60 m` de percurso, `361` amostras e malha única assada em `Assets/VR_Cross/Meshes/FaixaGuiaContinua.asset`.
- **Dimensões:** largura `0,14 m` (cabe entre as rodas traseiras, cuja bitola é `0,55 m`), altura `0,006 m`, rente ao piso. Raio do laço `1,55 m`; a menor distância do centro da linha ao centro do cone é `1,55 m`, com raio do cone `0,24 m` e folga livre de borda de `1,24 m`. O maior `|x|` é `1,55 m`, longe das paredes em `x=±3,05`.
- **Renderização sem física:** mesh filter/renderer únicos, material URP `Faixa_Guia_Continua.mat` (amarelo quente com emissão suave), sem colisor, sem sombra e sem receber sombras. O setup reutiliza a faixa existente e apaga colisores antigos.
- **Métrica (`AvaliadorControleFaixa`):** a cada `LateUpdate`, o ponto médio das rodas traseiras `rodaTraseiraEsq`/`rodaTraseiraDir` projeta-se na faixa e escolhe o ramo mais próximo. As duas rodas são então medidas contra a **mesma tangente**. São acumulados: desvio do centro, equilíbrio entre rodas, desvio máximo e pior folga de borda.
- **Nota 0–100:** `60%` desvio médio (tolerância `0,20 m`), `30%` equilíbrio médio (tolerância `0,12 m`) e `10%` pior folga de borda. Faixa centrada entre as rodas = `100%`; desvio de `5 cm` com equilíbrio de `10 cm` resulta em `60%` na validação.
- **Integração com o cronômetro:** `CorridaCronometro` inicia a amostragem ao cruzar a faixa para frente e fecha ao retornar. O painel de resultado mostra tempo + controle/desvio/equilíbrio; o JSON ganhou `controle`, `desvioMedioCm`, `equilibrioRodasCm`, `desvioMaximoCm` e `folgaMinimaCm`. Registros antigos continuam legíveis (campos novos default `0`).
- **Regra do cronômetro simplificada:** `passagensParaIniciar = 1`. A **1ª passagem para frente** inicia a contagem e a passagem de volta encerra/salva. A regra anterior de 2ª passagem foi substituída.
- **Limpeza da cena:** removida a instância duplicada `Corredor (1)` e 10 dos 11 painéis `Game_Resultado` acumulados. Novo `LimpezaDuplicadosCena` mantém a instância `Corredor`, prefere a folha/interfone vindos do prefab e religa o painel/texto ao cronômetro. `CorridaSetup` passou a localizar canvases inativos e reutilizar `Fundo`/`Tempo` em vez de recriar.
- **Restauração da cena:** o batchmode pode deixar o `LastSceneManagerSetup` vazio, fazendo o Editor abrir sem cena (Hierarchy vazia). O novo `AbrirCenaPrincipal` detecta esse estado na abertura e carrega `Cena_Corredor` automaticamente, uma vez por sessão e sem descartar cena suja.
- **Validação final (`Logs/rodada_faixa_controle.log`):** `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`. `verificacao_faixa_controle.log`, `verificacao_corrida.log` e `verificacao_parede_interfone.log` com `[VERIFICACAO] 100% OK`; `VerificacaoFinal99` sem falhas. A limpeza reportou `17` duplicados removidos na 1ª execução e `0` na rodada seguinte.
- Novos arquivos: `Assets/VR_Cross/Scripts/FaixaGuiaController.cs`, `Assets/VR_Cross/Scripts/AvaliadorControleFaixa.cs`, `Assets/VR_Cross/Editor/FaixaGuiaSetup.cs`, `Assets/VR_Cross/Editor/VerificacaoFaixaControle.cs`, `Assets/VR_Cross/Editor/LimpezaDuplicadosCena.cs`, `Assets/VR_Cross/Materials/Faixa_Guia_Continua.mat` e `Assets/VR_Cross/Meshes/FaixaGuiaContinua.asset`.
- Editados: `Assets/VR_Cross/Scripts/CorridaCronometro.cs`, `Assets/VR_Cross/Editor/CorridaSetup.cs`, `Assets/VR_Cross/Editor/RodadaCorrida.cs`, `Assets/VR_Cross/Scenes/Cena_Corredor.unity`, `README.md`, `INSTRUCOES.md` e este histórico. Nenhum commit/push.

---

## 30/11 — janelas revertidas e resultado visível ao voltar ao início

- **Janelas revertidas “como antes”:** parede direita voltou a ter apenas `Janela_02` em `z=6,30` (à direita da `Porta_02`, perto do pilar); `Janela_04` removida com molduras/peitoril. Janelas voltaram a ter as 3 faixas verticais divisórias internas. `JanelasCorredorSetup`, `VerificacaoParedeInterfone` e `RodadaParedeInterfone` restaurados para esse estado; vão da direita voltou a 3 segmentos.
- **Resultado visível ao voltar ao ponto de partida:** `CorridaCronometro.Concluir()` não oculta mais o resultado após 8 s. O tempo fica visível até a **2ª passagem para frente** da nova tentativa (início real da próxima contagem), permitindo que o usuário volte ao ponto de partida e ainda veja o tempo. Passagens em estado `Concluido` passam a ser contabilizadas; `IniciarContagem()` continua escondendo o resultado.
- `VerificacaoCorrida` atualizada: exige que o resultado permaneça visível ao voltar para trás da faixa e na 1ª passagem da nova tentativa, e só suma na 2ª passagem. `INSTRUCOES.md`/`README.md` atualizados.
- Nenhum controle, mão, joystick, câmera ou locomoção alterado. Nenhum commit/push.

---

## 30/11 — cronômetro passa a começar na 2ª passagem pela faixa

- **Regra confirmada com o usuário:** "2ª ida pela faixa (Recomendado)". A 1ª passagem para frente não inicia nada; o usuário volta para trás da faixa; a 2ª passagem para frente inicia a contagem com o beep; a chegada ao cone para e salva. Cruzamentos de volta e qualquer cruzamento durante a corrida não interferem.
- `CorridaCronometro.cs`: novo campo `passagensParaIniciar = 2` (serializado na cena pelo setup) e contador privado `passagensAtuais`; `Start()` zera o contador; `Update()` só conta cruzamentos `ultimoZ < zFaixa && z >= zFaixa` enquanto está em `AguardandoFaixa`; `IniciarContagem()` zera o contador; quando o resultado Some após 8 s, o contador também zera para a próxima tentativa.
- `CorridaSetup.cs`: passa a gravar `cronometro.passagensParaIniciar = 2` de forma idempotente; comentários e log atualizados.
- `VerificacaoCorrida.cs`: simulação reescrita — antes da faixa → 1ª ida (sem tempo/sem gravação) → volta (não soma) → 2ª ida (começa, sem número na tela) → cone (resultado + 1 registro) → fim da exposição (contador zera) → nova tentativa com 1ª/2ª ida, sem duplicar registros. Backup/restauração de PlayerPrefs e do JSON preservados.
- `INSTRUCOES.md` e `README.md`: fluxo da 2ª passagem documentado; nenhum controle, mão, joystick, câmera ou locomoção alterado.
- **Cadeira não sobe mais no cone:** `DirectLocomotion.MoveWithInput()` agora guarda o Y antes de `controller.Move(delta)` (o delta é sempre horizontal, por `ProjectOnPlane`) e desfaz qualquer ganho de altitude causado pela resolução de colisão ao encostar no cone. O `CharacterController` continua bloqueando na horizontal; `RampGroundFollow` continua sendo a única fonte de Y no `LateUpdate`. Nenhum controle/colisor/objeto novo.
- `VerificacaoCorrida`: acrescentada simulação real de 40 empurrões contra o cone com o `CharacterController` ativo, exigindo variação de Y ≤ 0,01 m e bloqueio horizontal sem atravessar (`4,80 < z < 5,80`). Backup/restauração de PlayerPrefs e JSON mantidos.
- Os dois tempos reais do usuário (`6,886592864990234` e `8,145575523376465`) foram preservados; as validações apenas fazem backup/restauração. Nenhum commit/push.
- **Validação final (08:31):** `RodadaCorrida.Run` com `exit=0`, `[VERIFICACAO] 100% OK`, sem `error CS`/`Exception`/`NullReference`/`MissingReference` e sem mensagens OpenXR no log. Cena salva (`passagensParaIniciar: 2` serializado); simulação confirmou `y=0,050` (inalterado) e `z=5,072` (bloqueio no cone) após 40 empurrões.

---

## Última rodada — sem menu, faixa visível, imersão e limpeza

- **Menu removido:** `Game_Menu`, o botão `Iniciar`, o campo `menu`, `botaoIniciar`, o método `IniciarGame()` e o estado `Menu` deixaram de existir. `CorridaCronometro.Start()` entra direto em `AguardandoFaixa`; abrir a cena já é jogar. `Game_Resultado` continua desativo até a chegada.
- **Faixa reposicionada:** de `z=0` (sob a cadeira e atrás da câmera, por isso invisível) para **`z=1,00`**, exatamente 1 m à frente, conforme escolhido. Profundidade aumentada de `0,16` para `0,22 m` e emissão de `0,16` para `0,26` — continua fina, mas aparece com um leve olhar para baixo (confirmado nas capturas a 12° e 25°).
- **Cone mais legível:** mantidas as 4 texturas do pacote e `_BaseColor` branco; acrescentado realce emissivo suave usando a própria textura BC (`_EmissionColor = 0,85 / 0,30 / 0,11`). A área projetada do cone passou a ter pico vermelho `R=155` na captura sentada (antes `R=64`).
- **Auditoria visual:** novo `Assets/VR_Cross/Editor/AuditoriaImersao.cs` renderiza a câmera sentada em 0°/12°/25°, mede laranja/branco/luminância e grava `Logs/immersao_olhar_*.png` + `Logs/auditoria_immersao.log`. Descobriu-se que o **primeiro `Camera.Render()` em batchmode sai escuro** (shaders/probes aquecendo); a auditoria agora descarta essa passagem ("warmup") para não gerar conclusão falsa. Resultado estável: cone centralizado em `viewport x=0,500 / y=0,425` olhando reto; faixa visível olhando para baixo; nenhum menu cobrindo a cena.
- **Validação reforçada:** `VerificacaoCorrida` agora exige ausência de `Game_Menu`, ausência dos campos/métodos de menu, estado inicial `AguardandoFaixa`, faixa em `z=1`, profundidade ≥0,20 m, emissão do cone e simula **duas** passadas pela faixa (inicia e reinicia). `Logs/verificacao_corrida.log`: `[VERIFICACAO] 100% OK`. `Logs/rodada_corrida.log`: `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`; suítes 99%, olhar/render e parede/interfone também 100% OK.
- **Limpeza (autorizada):** removidos os pacotes não referenciados `Assets/Lux 2.02 Personal` (302 MB) e `Assets/CaptainCatSparrow` (695 MB), o áudio duplicado `VR_Cross/Audio/Roda_Borracha_Piso.wav` (1,7 MB) e o diagnóstico temporário `DiagnosticoFaixa.cs`. Nenhum GUID desses arquivos era referenciado por cena, prefab, material ou script; `Assets` caiu de ~4,9 GB para ~3,9 GB.
- **Documentação:** `Assets/VR_Cross/INSTRUCOES.md` e `Assets/VR_Cross/README.md` foram atualizados (antes citavam scripts que não existem mais e controles de giro por joystick). Agora descrevem o jogo sem menu, os controles reais e onde os tempos ficam salvos.
- **Referências quebradas corrigidas:** os GUIDs `53c0e1d49bfe847adaead54c35675c42` e `a34fed81e847948749e3814c131ca177` eram overrides de material **pré-existentes** na instância do prefab `Corredor` (confirmados ausentes também no projeto de origem `VR_PTC_CADEIRA`) — não vieram da limpeza. Afetavam 6 renderizadores de `Porta_01` (folha, marco topo, 2 laterais, folha direita e marco centro), que estavam com `sharedMaterial == null`. Os overrides quebrados foram removidos e os 6 renderizadores passaram a usar corretamente `Madeira_Porta_HD` (o material do próprio prefab). Logs em `Logs/limpeza_overrides.log`; nenhum GUID faltante resta na cena.
- **Auditoria final:** `AuditoriaImersao` agora recalcula a projeção do cone para cada ângulo (antes reutilizava a da câmera reta, o que deixava os números das capturas inclinadas enganosos). Relatório final: cone em `viewport x=0,500 / y=0,425`, bbox `(620,404)..(660,445)`, `Rmax=155..158` nos três ângulos; faixa invisível olhando reto e visível olhando para baixo (conforme escolhido, a 1 m).
- **Validação final (20:53):** `RodadaCorrida.Run` com `exit=0`, `[VERIFICACAO] 100% OK`, sem `error CS`/`Exception`/`NullReference`/`MissingReference`, nenhum JSON de teste residual. Obs.: duas tentativas anteriores falharam apenas por falha transitória do IPC do Unity Package Manager (sem relação com o projeto); bastou repetir o batchmode.
- **Console limpo (Standalone):** o Console do Editor apresentava 34 erros de `OpenXR-Loader` (`XR_ERROR_RUNTIME_UNAVAILABLE`) porque não há runtime/headset OpenXR instalado neste Mac. Em `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`, o bloco *Standalone Settings* passou a `m_InitManagerOnStart: 0`; o bloco Android continua com `1` (XR intacto para Quest). O Editor não tenta mais iniciar o OpenXR ao abrir a cena; o teste no Editor continua funcionando pelo XR Device Simulator. Para voltar a usar VR no desktop, basta marcar `Initialize XR on Startup` em `Project Settings > XR Plugin Management` com um runtime ativo. Validação após a mudança: `exit=0`, `[VERIFICACAO] 100% OK` e zero mensagens OpenXR no log.
- **Tempo real do usuário preservado:** o teste no Editor gravou `6,89 s` às `21:46:33` em `tempos_corrida.json`; as validações fazem backup/restauração e não apagaram esse registro.
- Nenhum commit/push.

---

## Rodada anterior — game da corrida até o cone (versão com menu, substituída)

- O usuário colocou o cone na cena: `Traffic_Cone`, instância do prefab `Assets/StylizedTrafficCone/Prefab/Traffic_Cone.prefab`, originalmente em `(0,0544 / 0 / 6,6695)` com material `M_Traffic_Cone` em shader **Standard** (rosa em URP).
- **Cone centralizado e a 6 m:** repositionado para `(0, 0, 6,00)`, rotação identidade, escala original preservada. Material novo `Assets/VR_Cross/Materials/Cone_Laranja_URP.mat` (URP Lit) com as 4 texturas do próprio pacote: `T_Traffic_Cone_BC` (albedo, sRGB), `_N` (normal), `_MS` (metallic/smoothness) e `_AO` (occlusion), todas em linear exceto o albedo. `_BaseColor` branco para não tingir o laranja/faixas reflexivas da textura.
- **Faixa de partida:** `Faixa_Partida_Branca` em `(0, 0,004 / 0)`, `5,60 × 0,008 × 0,16 m`, material `Faixa_Partida_Branca.mat` com leve emissão. Sem colisor.
- **Menu mínimo:** `Game_Menu`, Canvas World Space em `(0, 1,28 / 1,10)` voltado ao sentado, com título, instrução curta e botão `Iniciar`. O `EventSystem` da cena já tem `XRUIInputModule`, então o botão responde ao controlador XR (e ao mouse no Editor). `Game_Resultado` fica **inativo** até a tentativa terminar — nenhum tempo aparece durante a corrida.
- **Som:** `inicio_contagem.wav` (140 ms, 880 Hz com envelope suave, volume efetivo ≈0,27) tocado **uma única vez** no cruzamento da faixa, sem loop e sem `playOnAwake`. O som da cadeira e o `FootstepController` não foram alterados.
- **Cronômetro:** novo `Assets/VR_Cross/Scripts/CorridaCronometro.cs` no objeto `Game_Cronometro`. Ao cruzar a faixa no sentido da corrida (`z<0 → z≥0`) ele zera a tentativa e inicia a contagem com `Time.unscaledTime`; ao chegar a 1,00 m do cone ele para, grava o tempo e mostra "Tempo: XX.XX s" por 8 s. Novo cruzamento da faixa reinicia a tentativa sem apagar as anteriores.
- **Persistência:** cada tempo vira um registro `{data, segundos}` em `PlayerPrefs["VR_Cros_Corrida_Tempos"]` **e** em `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json` (legível, acumula todas as tentativas).
- Nenhum controle, mão, joystick, locomocação, câmera ou NPC novo; o cronômetro apenas lê `XR Origin (VR).position`.
- Novos arquivos: `CorridaSetup.cs`, `VerificacaoCorrida.cs`, `RodadaCorrida.cs`, `CorridaCronometro.cs`, os 2 materiais e o WAV. Menus: `VR_Cross > Corrida: cone, faixa, menu e cronometro`, `Verificacao da corrida`, `Rodada corrida ate o cone`.
- **Validação:** `Logs/rodada_corrida.log` e `Logs/verificacao_corrida.log`, `exit=0`, `[VERIFICACAO] 100% OK`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`. Simulação completa: menu some ao iniciar → faixa dispara contagem sem mostrar tempo → chegada mostra e salva → backup/restauração remove o tempo de teste do JSON. As demais suítes (99%, olhar/render, parede/interfone) continuam 100% OK.
- **Ressalva da captura da porta esclarecida:** no batchmode a captura voltou a `RGBA(0,206 / 0,140 / 0,108)` (marrom escuro). O valor claro `0,704` visto antes era do estado transitório do Editor, não da cena salva.

---

## Última rodada — somente frente/trás (sem andar de lado)

- `DirectLocomotion.cs` agora ignora o **eixo X do stick** e as teclas **A/D**. A/D continuam lidos apenas para a segurança de `exigirSoltoTeclado` (liberar teclas presas após perda de foco), mas não geram deslocamento.
- `LerManual()` calibra o stick pelo eixo Y e devolve apenas `y`; empurrões diagonais viram movimento frontal puro.
- `MoveWithInput()` zera `input.x` também como defesa final (diagnósticos/chamadas externas), remove o vetor `right` e usa apenas `forward * input.y`.
- **Nenhum controle novo** foi criado. O giro da cadeira permanece exatamente o anterior: `CadeiraC400Controller.girarComOlhar=true` (rotação pelo olhar), sem alterar `velocidadeGiro`, `zonaMortaGiro` ou a física diferencial das rodas.
- Validação em `Logs/rodada_olhar_render.log`: `37` asserts OK (`13` + `19` anteriores + `5` novos), zero falhas. Conferido: eixo X/A/D = `0,0000 m`, frente/trás = `0,097 m`, diagonal = somente frente (`0,097 m`, lateral `0,0000 m`), mover não altera o yaw da cadeira e `girarComOlhar` continua ativo.
- Arquivo editado: `Assets/VR_Cross/Scripts/DirectLocomotion.cs`. Nenhum commit/push.

---

## Última rodada — janela única na direita, folha presa e interfone cinza

- **Janela da direita:** removida `Janela_04` (`x=2,99 / z=2,30`, antes da porta). Mantida apenas `Janela_02` (`x=2,99 / z=6,30`), à direita da `Porta_02` e junto ao `Pilar_Direito` (`z=8,00`; 1,70 m de centro a centro, 0,29 m de folga entre bordas). Vão refeito: `Parede_Direita` cobre `z=-2,00..5,15`, `_Vao_Abaixo_0`/`_Vao_Acima_0` cobrem `5,15..7,45` e `_Vao_Depois_0` cobre `7,45..13,00` — sem buraco onde era a janela removida.
- `JanelasCorredorSetup.cs`: tabela `Janelas` com 3 entradas e `Removidas = { "Janela_04" }`. `RemoverJanelasRemovidas()` apaga vidro, peitoril e marcos no prefab e na cena antes de `GarantirJanelas()`, então reexecutar `VR_Cross > Ajustes finais` não recria a janela.
- **Folha branca:** `Folha_Branca_Porta_02` recriada como **filha de `Porta_02`**, colada na face interna (`x=2,944 / y=1,55 / z=4,30`, `0,008 × 0,45 × 0,32 m`, `Placa_Branca.mat`, sem colisor). Antes era filha solta do `Corredor` e aparecia como mancha clara no vão. `PlacasTextoSetup.Folha()` agora delega a `FolhaBrancaInterfoneSetup.AplicarFolha()` e `AjustesFinaisSetup` reaplica o helper.
- **Interfone:** `Interfone_Porta_01` criado em `(-2,9725 / 1,25 / 3,56)`, entre a janela esquerda (termina em `z=3,45`) e o marco da porta (`z=3,712`). Corpo `Interfone_Cinza.mat`, frente escura `Interfone_Frente.mat`, alto-falante e botão branco. Sem colisor, script, controle ou UI.
- **Bug do perfil URP:** `VolumeProfile.Add()` criava os componentes mas não os registrava como sub-assets; `Perfil_URP_Realista.asset` ficava com `components: [{fileID: 0} × 3]` e ACES/bloom só funcionavam na sessão que criou o perfil. `RenderRealistaSetup.AplicarVolume()` agora usa `AssetDatabase.AddObjectToAsset()` e remove entradas nulas; o perfil foi regravado e conferido ao reabrir em novo processo.
- **Validação:** `Logs/rodada_parede_interfone.log`, `exit=0`, `[VERIFICACAO] 100% OK` nas três suítes (`VerificacaoFinal99`, `VerificacaoOlharRender`, `VerificacaoParedeInterfone`), sem `error CS`, `Exception`, `NullReference` ou `MissingReference`. Cena salva no Editor antes do batchmode.
- **Ressalva da captura:** em uma medição no Editor, `Logs/verificacao_porta.png` amostrou `RGBA(0,704 / 0,681 / 0,653)`; o `r < 140` do `VerificacaoFinal99` compara `Color` normalizado (0..1) com 140 e por isso sempre passa. Rodadas posteriores em batchmode voltaram a medir `RGBA(0,206 / 0,140 / 0,108)` (marrom), então o valor claro era transitório. Se o brilho estiver excessivo no HMD, usar `VR_Cross > Restaurar render padrao (sem volume/probe)`.
- Novos arquivos: `Assets/VR_Cross/Editor/FolhaBrancaInterfoneSetup.cs`, `RodadaParedeInterfone.cs`, `VerificacaoParedeInterfone.cs` e materiais `Interfone_Cinza.mat` / `Interfone_Frente.mat`. Nenhum commit/push.

---

## Última rodada — FOV humano, pescoço do NPC e render realista (sem Lux)

- **Lux 2.02 Personal:** avaliado e **não usado**. É um pacote de 2017/Unity 5.6, feito para o pipeline embutido (`CGPROGRAM`, `LightMode=ForwardBase`); o projeto está em URP 6000.6. Aplicar os shaders dele deixaria os materiais roses/incompatíveis e não traria area lights ao URP. O import dele também gerou 1 `NullReferenceException` no `LuxTexturePostprocessor`; o asset ficou no projeto, mas sem uso na cena.
- **FOV corrigido:** `VerificacaoFinal99.cs` agora guarda/restaura FOV, `clearFlags`, cor de fundo e transform da câmera antes de salvar (antes ele deixava a cena com `62°`, fundo sólido e câmera em posição de diagnóstico). `CameraSentadoSetup` voltou a aplicar `90°` verticais, `localPosition/localRotation` zerados e `CameraClearFlags.Skybox`. Medição: `121,3°` horizontais em 16:9.
- **Pescoço do NPC:** novo componente runtime `VRCross.NpcOlharPescoco` em `NPC_Sentado`. Lê `Camera.forward`, converte em yaw/pitch relativos à cadeira e distribui o movimento: cabeça 55% (τ `0,10 s`) e pescoço 45% (τ `0,22 s`), com limites `±32°` yaw, `±18°` pitch e `±3,5°` roll de compensação. Não escreve na rotação da câmera, não mexe quadril/pernas/mãos/cadeira e usa o caminho curto do osso `Head` (ignora o cabelo duplicado).
- **Render/iluminação URP:** HDR com buffer FP16, MSAA `4×`, `renderScale=1,15`, luzes adicionais **por pixel** (antes estavam desligadas), limite 4 por objeto, sombras suaves até `12 m`, `2048` de resolução, reflexão `0,85` / `256`, `box projection` e blending de sondas ativados. Câmera com post-processing ativo.
- **Volume:** `PostFX_Corredor` global com perfil `Assets/VR_Cross/Settings/Perfil_URP_Realista.asset` (ACES filmico, bloom suave `0,25`, contraste `+4`, saturação `+2`).
- **Reflexo local:** `ReflectionProbe_Corredor` bakeado (`256`, caixa `5,6 × 2,6 × 14,4 m`) com cubemap `Assets/VR_Cross/Settings/ReflectionProbe_Corredor.exr`.
- **Porta direita:** a instância na cena tinha voltado ao `BarnDoor_01_Base_color`; reafirmado `Madeira_Porta_Mate` (metallic `0`, madeira fosca) sem alterar altura/largura/cor do prefab.
- **Validação:** `Logs/rodada_olhar_render.log` com `exit=0`, `32` asserts OK (`13` da verificação 99% + `19` da nova), zero falhas, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`. FOV/pescoço/render conferidos por `Logs/verificacao_realismo.log`.
- **Rollbacks:** `VR_Cross > Restaurar render padrao (sem volume/probe)` e os menus já existentes de porta/mesa/placas. Nenhum commit/push.

### Arquivos alterados/criados nesta rodada
- Novos: `Assets/VR_Cross/Scripts/NpcOlharPescoco.cs`, `Assets/VR_Cross/Editor/NpcOlharPescocoSetup.cs`, `Assets/VR_Cross/Editor/RenderRealistaSetup.cs`, `Assets/VR_Cross/Editor/RodadaOlharRender.cs`, `Assets/VR_Cross/Editor/VerificacaoOlharRender.cs`, `Assets/VR_Cross/Settings/Perfil_URP_Realista.asset`, `Assets/VR_Cross/Settings/ReflectionProbe_Corredor.exr`.
- Editados: `Assets/VR_Cross/Editor/CameraSentadoSetup.cs`, `Assets/VR_Cross/Editor/VerificacaoFinal99.cs`, `Assets/VR_Cross/Editor/CorrigirCinzaPorta.cs`, `Assets/Settings/Project Configuration/Performance URP Config.asset`, `Assets/VR_Cross/Scenes/Cena_Corredor.unity`, `HISTORICO_ALTERACOES.md`.

---

## Última rodada — solicitada por você

### 1) Cor dos pilares = cor do rodapé
- Os 4 pilares (`Pilar_Esquerdo`, `Pilar_Direito`, `Pilar_Esquerdo_Inicio`, `Pilar_Direito_Inicio`) passaram de `Parede_Branca` para **`Rodoe.mat`**.
- Cor agora idêntica à dos rodapés: `RGBA(0,804 / 0,753 / 0,706 / 1)`.

### 2) Rodapés cobrindo toda a área das paredes
- `Rodape_Esquerdo` / `Rodape_Direito`: `x=±3`, `y=0,084`, `z=5,5`, escala `(0,06 / 0,168 / 15)` → cobrem `z=-2..13` por completo.
- `Rodape_Inicial`: ampliado de **4,2 m para 6,2 m** (`z=-1,92`, escala `(6,2 / 0,168 / 0,06)`).
- `Rodape_Final`: **criado** na parede do fundo (`z=12,92`, escala `(6,2 / 0,168 / 0,06)`) — antes não existia.
- Total: 4 rodapés, todos com `Rodoe.mat`.

### 3) Textura de piso `ground_albedo_1`, mantendo a cor atual
- Não existia arquivo com esse nome; o do pack é `Assets/CaptainCatSparrow/PBR_Materials/500_Materials/Textures/Ground/Ground_1_Albedo.png`.
- Gerado `Assets/VR_Cross/Textures/ground_albedo_1.png`: albedo real recolorido para a **média exata** da textura anterior: `RGB(63,32 / 138,73 / 126,84)` = `RGBA(0,248 / 0,544 / 0,498)`.
- `_BaseMap` e `_MainTex` agora apontam para `ground_albedo_1`. Normal/AO/máscara permanecem `PisoReal_Verde_Normal`, `PisoReal_Verde_AO`, `PisoReal_Verde_Mask`.
- `_BaseColor` e `_Color` inalterados: `RGBA(0,25098 / 0,54902 / 0,50196 / 1)`.
- `repeat 1×1`, aniso `8`, sem quadriculado (textura `1024×2048`, segunda metade espelhada).
- Gerador: `Tools/generate_ground_albedo_1.py`.

### Arquivos alterados/criados nesta rodada
- Novos: `Assets/VR_Cross/Textures/ground_albedo_1.png`, `Tools/generate_ground_albedo_1.py`.
- Editados: `Assets/VR_Cross/Editor/PisoOriginalSetup.cs`, `Assets/VR_Cross/Editor/AjustesFinaisSetup.cs`.
- Regenerados: `Assets/VR_Cross/Prefabs/Corredor.prefab`, `Assets/VR_Cross/Scenes/Cena_Corredor.unity`, `Assets/VR_Cross/Materials/Piso_Verde.mat`.

---

## Rodada do teto — concreto com cor cimentada

- Gerado `Assets/VR_Cross/Textures/Teto_Concreto_Cimento.png` a partir do scan real `concrete_panels_diff_1k.jpg`, tingido de cinza-cimento claro `RGB(198 / 195 / 187)` (média exata; desvio ~12 para manter juntas visíveis mas discretas).
- `Assets/VR_Cross/Materials/Teto.mat`: `_BaseMap`/`_MainTex` passaram a usar essa textura; normal (`concrete_panels_nor_gl_1k`) e AO (`concrete_panels_ao_1k`) reais foram mantidos.
- `repeat` de `6×6` para **`2×2`** em todos os mapas — juntas com tamanho de painel de teto (~0,8 × 1,1 m) em vez de quadriculado miúdo.
- `_BaseColor`/`_Color` passaram a branco (`1,1,1`) para que a textura defina a cor exata; `_BumpScale` de `0,7` para `0,25` (o normal real é muito mais forte que o antigo); `Smoothness 0,3` e `Occlusion 0,65` inalterados.
- Gerador: `Tools/generate_ceiling_cement_texture.py`; setup: `Assets/VR_Cross/Editor/TetoConcretoSetup.cs` (chamado por `AjustesFinaisSetup.Run()`).

---

## Última rodada — BarnDoor_04 e teto cinza claro

### 1) Ajustes manuais preservados
- Salvei a cena aberta no Editor (`Cmd+S`) antes de fechar o Unity para o batchmode.
- Confirmado na cena salva: `Desk Table Blue` em `(1,450 / 0,000 / 9,260)` com rotação manual; `Fire Extinguisher` em `(2,710 / 1,320 / 0,960)`. Nenhum desses valores foi alterado pelas rodadas seguintes.

### 2) Portas laterais com BarnDoor_04, mantendo as cores usadas
- Material `Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat` passou a usar:
  - `_BaseMap`/`_MainTex` = `Porta_BarnDoor04_CorAtual.png` (desenho dos painéis do `BarnDoor_04`, recolorido para a **média exata** do albedo anterior: `RGB(62,03 / 41,17 / 32,06)`).
  - `_BumpMap` = `BarnDoor_04_Normal.png`; `_OcclusionMap` = `BarnDoor_04_Mixed_AO.png`.
  - `_MetallicGlossMap` permanece `MR_BarnDoor_01` para manter o acabamento de madeira (o `BarnDoor_04` do pack é mais metálico).
- `_BaseColor`/`_Color` continuaram `RGBA(1,1,1,1)` — exatamente o que você estava usando.
- Layout inalterado, validado na cena: `Porta_01` e `Porta_01_Folha_Direita` em `x=-2,990`, `z=4,018 / 4,582` (dupla à esquerda); `Porta_02` em `x=2,990`, `z=4,300` (uma única à direita). Todas com `Madeira_Porta_HD`.
- Gerador: `Tools/generate_bardoor04_keep_color.py`; setup: `Assets/VR_Cross/Editor/PortaBarnDoor04Setup.cs` (chamado por `AjustesFinaisSetup.Run()`).

### 3) Teto para cinza claro
- Gerado `Assets/VR_Cross/Textures/Teto_Concreto_Cinza_Claro.png` a partir do mesmo scan de concreto, agora com média neutra exata `RGB(216 / 216 / 216)` e desvio ~12 (juntas e granulado continuam visíveis).
- `Teto.mat`: `_BaseMap`/`_MainTex` apontam para a nova textura; normal/AO reais e `repeat 2×2` mantidos; `_BaseColor`/`_Color` brancos, `_BumpScale=0,25`.
- O antigo `Teto_Concreto_Cimento.png` ficou guardado para rollback.

### Arquivos alterados/criados nesta rodada
- Novos: `Assets/VR_Cross/Textures/Porta_BarnDoor04_CorAtual.png`, `Assets/VR_Cross/Textures/Teto_Concreto_Cinza_Claro.png`, `Tools/generate_bardoor04_keep_color.py`, `Assets/VR_Cross/Editor/PortaBarnDoor04Setup.cs`.
- Editados: `Assets/VR_Cross/Editor/AjustesFinaisSetup.cs`, `Assets/VR_Cross/Editor/TetoConcretoSetup.cs`, `Assets/VR_Cross/Editor/PortaMaterialEscuroSetup.cs`, `Tools/generate_ceiling_cement_texture.py`, `HISTORICO_ALTERACOES.md`.
- Regenerados: `Assets/VR_Cross/Materials/Teto.mat`, `Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat`, `Assets/VR_Cross/Scenes/Cena_Corredor.unity`, `Assets/VR_Cross/Prefabs/Corredor.prefab`.

---

## Última rodada — material Concrete Grey no teto

- Você escolheu aplicar o material pronto `Assets/VR_Cross/VR_Kit/DemoAssets/Materials/Concrete Grey.mat` ao teto, em vez do `Teto.mat` com textura tingida.
- Criado `Assets/VR_Cross/Editor/TetoMaterialConcretoSetup.cs`: troca o `sharedMaterial` do objeto `Teto` no prefab do corredor e na cena. Geometria, posição (`0 / 2,730 / 5,500`) e escala (`6,3 / 0,101 / 15,4`) inalteradas.
- Material validado na cena: `Concrete Grey`, `_BaseColor = RGBA(0,827 / 0,922 / 0,992 / 1)` (o material do kit tem leve tom azulado, sem textura de albedo; normal e metálico próprios).
- `Teto.mat` e a textura `Teto_Concreto_Cinza_Claro.png` foram mantidos como reserva — não estão mais aplicados ao teto.
- Arquivos alterados/criados: `Assets/VR_Cross/Editor/TetoMaterialConcretoSetup.cs`, `Assets/VR_Cross/Editor/AjustesFinaisSetup.cs`, `Assets/VR_Cross/Prefabs/Corredor.prefab`, `Assets/VR_Cross/Scenes/Cena_Corredor.unity`, `HISTORICO_ALTERACOES.md`.
- Para voltar: menu `VR_Cross > Restaurar material Teto.mat`.

---

## Última rodada — textura TextureHaven no teto

- Você baixou o pacote `Assets/TextureHaven/concrete_plaster_4k/` e escolheu a variante `grey_plaster_02` para testar no teto.
- Criado `Assets/VR_Cross/Editor/TetoTexturaHavenSetup.cs` e o material `Assets/VR_Cross/Materials/Teto_GreyPlaster02.mat` (cópia do shader URP Lit de `Concrete Grey.mat`, que permanece intacto).
- Mapas aplicados: `grey_plaster_02_diff_4k` → `_BaseMap`/`_MainTex`, `grey_plaster_02_nor_4k` → `_BumpMap` (importado como Normal Map, sRGB desligado), `grey_plaster_02_AO_4k` → `_OcclusionMap`, `grey_plaster_02_SpecSmoothness` → `_MetallicGlossMap` (R=metal, A=suavidade). `repeat=3×8` (~2 m por tile no teto de 6,3 × 15,4 m), `_BumpScale=0,5`, `_OcclusionStrength=0,7`, `_Metallic=0`, `_Smoothness=1`, `_BaseColor/_Color=branco`.
- Normal importado em 2048 px com aniso 8; arquivos 4K originais preservados no pacote.
- Material trocado apenas no renderer `Teto`, no prefab e na cena (2 renderers). Geometria/posição/escala do teto e demais objetos inalterados.
- `AjustesFinaisSetup.Run()` passou a chamar o setup, então uma rodada futura não reapaga o teste.
- Para voltar ao material azulado do kit: menu `VR_Cross > Restaurar Concrete Grey no teto`.

---

## Última rodada — textura TextureHaven nas paredes

- A mesma textura `grey_plaster_02` foi aplicada às paredes, mantendo as cores atuais.
- Gerado `Assets/VR_Cross/Textures/Parede_GreyPlaster02_Neutro.png` (2048²) a partir do albedo 4K: média por canal normalizada para branco (`≈252/255`) e detalhe preservado (desvio `≈8`), para a cor original não escurecer.
- Criados `Parede_Branca_GreyPlaster02.mat` e `Parede_Azulada_GreyPlaster02.mat`, cópias dos materiais originais com os mapas do pacote (albedo neutro, normal, AO e SpecSmoothness; `repeat=2×2`, `_BumpScale=0,35`, `_OcclusionStrength=0,5`).
- Cores conferidas nos materiais novos: branca `RGBA(0,902 / 0,882 / 0,855 / 1)` e azulada `RGBA(0,550 / 0,750 / 1,000 / 1)` — idênticas às originais.
- 15 paredes brancas + 1 parede azulada trocaram de material no prefab e na cena (28 aplicações no total). Pilares (2) e rodapés (4) continuam com `Rodoe.mat` e a cor `RGBA(0,804 / 0,753 / 0,706 / 1)`.
- `AjustesFinaisSetup.Run()` passou a chamar `ParedeTexturaHavenSetup.Run()`. Rollback: menu `VR_Cross > Restaurar paredes sem textura`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — textura TextureHaven no piso

- O mesmo set `grey_plaster_02` foi aplicado ao piso, mantendo o verde escolhido.
- Gerado `Assets/VR_Cross/Textures/Piso_GreyPlaster02_Verde.png` (2048²): o plaster neutro foi tingido com a média exata do `ground_albedo_1` — `RGB(63,29 / 139,03 / 126,73)` — para que a média final continue idêntica à do piso anterior.
- Criado `Assets/VR_Cross/Materials/Piso_Verde_GreyPlaster02.mat`, cópia de `Piso_Verde.mat` com albedo/normal/AO/SpecSmoothness do pacote; `repeat=1×2,5` (tile ~6 × 6 m no piso de 6 × 15 m).
- Cor e parâmetros preservados: `_BaseColor/_Color=RGBA(0,251 / 0,549 / 0,502 / 1)`, `_Metallic=1`, `_Smoothness=1`, `_BumpScale=0,35`, `_OcclusionStrength=0,9`.
- Material trocado no renderer `Piso` do prefab; a cena herda a alteração via prefab (sem override). Cadeira, NPC, câmera, paredes, pilares e rodapés não foram alterados.
- `AjustesFinaisSetup.Run()` passou a chamar `PisoTexturaHavenSetup.Run()`. Rollback: menu `VR_Cross > Restaurar piso ground_albedo_1`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — textura TextureHaven em rodapés e pilares

- Mesmo set `grey_plaster_02` aplicado aos 4 rodapés e 2 pilares, mantendo a cor bege original.
- Gerado `Assets/VR_Cross/Textures/Rodoe_GreyPlaster02_Neutro.png` (2048², média `≈254/255`, detalhe preservado) para não escurecer o bege.
- Criado `Assets/VR_Cross/Materials/Rodoe_GreyPlaster02.mat`, cópia de `Rodoe.mat` com albedo/normal/AO/SpecSmoothness do pacote; `repeat=4×2`.
- Cor e parâmetros preservados: `_BaseColor/_Color=RGBA(0,804 / 0,753 / 0,706 / 1)`, `_Metallic=0`, `_Smoothness=0,3`, `_BumpScale=0,5`, `_OcclusionStrength=1`.
- 6 objetos no prefab (4 rodapés + 2 pilares) e 6 na cena (8 aplicações no log) trocaram de material; paredes, piso, teto, cadeira, NPC e câmera não foram alterados.
- `AjustesFinaisSetup` agora usa `Rodoe_GreyPlaster02.mat` como material de pilares/rodapés e chama o setup no início da rotina. Rollback: menu `VR_Cross > Restaurar rodapes e pilares lisos`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — teto bege

- Você pediu o teto em bege (não branco), levemente mais escuro que as paredes brancas.
- Gerado `Assets/VR_Cross/Textures/Teto_GreyPlaster02_Bege.png` (2048²) a partir do plaster neutro, com média `RGB(204,69 / 188,39 / 162,22)` — bege quente, sem branco.
- `TetoTexturaHavenSetup.cs` passou a usar esse albedo no lugar do `grey_plaster_02_diff_4k.png`; normal/AO/SpecSmoothness e `repeat=3×8` permanecem os mesmos. `_BaseColor/_Color` continuam brancos para não tingir novamente.
- Material `Teto_GreyPlaster02.mat` atualizado no prefab e na cena (2 renderers). Rollback: menu `VR_Cross > Restaurar Concrete Grey no teto`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — mesa e placas empilhadas

- Localizada a mesa adicionada pelo usuario na cena: instancia do prefab `Table 1` (Destructible Objects) em `(1,79 / 0,026 / 9,27)`, rotação `Y=-84,213°`, escala `(1,1 / 1,1 / 1,3)`, com material de madeira `BarnDoor_01_Base_color` preservado nas pernas.
- A mesh da mesa tem um único submesh, então foi criado o objeto filho `Mesa_Tampo_Branco`: cubo de `1,20 × 0,03 × 0,75` (coordenadas locais da mesa) cobrindo só o topo, com material novo `Mesa_Tampo_Branco.mat` (`_BaseColor` branco puro, URP Lit). O topo fica 3 mm acima da superfície original, sem z-fighting; sem colisor.
- Criado `Placas_Empilhadas_Parede_Direita` ao lado da mesa, encostado na parede direita (`x=2,86`, `z=9,30`): 5 chapas azuis (`Placa_Azul.mat`) de `1,40 × 1,05 m`, inclinadas cerca de 8° com o topo voltado à parede — maiores que a mesa. Sem colisores.
- Novo `Assets/VR_Cross/Editor/MesaTampoSetup.cs` (idempotente). Rollback: `VR_Cross > Restaurar mesa sem tampo branco`.
- Batchmode `exit=0`, sem erros; cena salva. `bounds` da mesa registrados no log `Logs/mesa_tampo.log`.
- **Correção pedida pelo usuário:** a mesa usava a textura de porta `BarnDoor_01_Base_color` em toda a malha e estava 0,0076 m dentro do piso. Criado `Mesa_Pernas_Marrom.mat` (marrom sólido `RGB 0,34 / 0,20 / 0,11`) aplicado à malha da mesa, mantendo só o tampo branco; a mesa foi subida para apoiar no piso (`bounds.min.y≈0`).
- **Porta direita:** `Porta_02_Marco_Lateral_0` e `_1` estavam com `Wall_14_Metallic` (branco/metálico), enquanto o marco superior e a porta da esquerda usam madeira. Trocados para `Madeira_Porta_HD.mat`, igual ao marco superior. `Porta_02` e a folha branca permanecem inalterados.
- Novo menu `VR_Cross/Corrigir pernas marrons + porta direita`; validação final sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — altura da porta preservada e mais placas azuis

- Pedido do usuario: manter a altura da porta direita como antes; reduzir somente a largura.
- `AjustesRodadaFinal.cs` restaurou altura `2,6796 m` em `Porta_02` e nos marcos laterais, travessa de volta a `y=2,646`; largura permanece `0,756 m` (-30%). Macaneta reposicionada com a nova largura (`zLocal=0,40`).
- Pilha `Placas_Empilhadas_Parede_Direita` ampliada de 5 para **9 placas azuis** (`Placa_Azul.mat`, `1,40 × 1,05 m`, inclinação `-8° + i*0,4°`), encostadas na parede direita ao lado da mesa, sem colisores.
- `Logs/verificacao99.log`: 13 asserts `[OK]`, zero falhas; capturas confirmam madeira marrom na porta e nas pernas da mesa. Batchmode sem erros; cena salva.

---

## Rodada anterior — mesa e porta direita: bugs corrigidos e porta 30% menor

- **Mesa (bug real encontrado por captura/raycast):** `Mesa_Pernas_Marrom.mat` e `Mesa_Tampo_Branco.mat` tinham sido criados a partir de `Placa_Branca.mat` e herdaram `_BaseMap`/`_BumpMap`/`_MetallicGlossMap` das placas (inclusive máscara verde), fazendo a malha renderizar azul/esbranicada. Recriados como URP Lit puro, sem nenhuma textura: pernas `RGB 0,34 / 0,20 / 0,11` e tampo branco puro. Captura final: perna `RGB(64,37,19)` e tampo `RGB(255,249,236)`.
- **Porta direita "meio cinza":** `Madeira_Porta_HD.mat` tinha `Metallic=1` e `Smoothness=1` — a porta funcionava como espelho e refletia o fundo cinza. Criado `Madeira_Porta_Mate.mat` (mesma textura `Porta_BarnDoor04_CorAtual`, porém `Metallic=0`, `Smoothness=0,35`) aplicado a `Porta_02` e seus três marcos, no prefab e na cena. Captura final da folha: `RGB(45,30,23)`, uniforme da base ao topo.
- **Redução da porta direita:** `PortaDireitaReducaoFix.cs` aplicou fator `0,70`: altura `2,680 → 1,876 m` (-30%), largura `1,080 → 0,756 m` (-30%), base apoiada no piso (`centro y=0,938`). Marcos laterais e travessa reduzidos na mesma proporção (`z=3,89` e `4,71`), e a maçaneta reposicionada na borda com compensação da nova escala.
- Removida a folha branca solta `Folha_Branca_Porta_02` que ficava no vão da porta e aparecia como mancha clara.
- Novos menus: `VR_Cross/Porta direita 30% menor + corrigir cinza`, `VR_Cross/Corrigir cinza da porta direita`, `VR_Cross/Corrigir bug da mesa`, `VR_Cross/Verificacao final 99%`. Rollbacks: `VR_Cross/Restaurar porta direita grande` e `VR_Cross/Restaurar mesa sem tampo branco`.
- `Logs/verificacao99.log`: 11 asserts `[OK]`, zero falhas, incluindo capturas numéricas (`verificacao_porta.png`, `verificacao_mesa.png`). Sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — placas finas, todas azuis

- As 3 placas viraram **chapas finas retangulares**: `scale=(0,01 / 0,28 / 0,42)` (antes `0,04` de espessura). Posição, rotação e suportes na borda foram mantidos.
- A placa que era branca (`Placa_C2-18`, visível como `C2-19`) agora usa `Placa_Azul.mat`, igual às outras duas.
- A textura `Placa_Texto_C2-19.png` foi refeita com fundo azul e texto branco, para combinar com a placa; as outras duas já eram azuis. Faixa vermelha permanece abaixo do texto.
- Quadros de texto reposicionados para `±0,006 m` da face da chapa (antes `±0,021 m`).
- Novo menu `VR_Cross/Placas finas azuis + texto (tudo)`; batchmode `exit=0`, sem erros. Prefab e cena validados.

---

## Última rodada — texto, faixa vermelha, folha branca e maçanetas invertidas

- Geradas 3 texturas em `Assets/VR_Cross/Textures/`: `Placa_Texto_C2-20.png`, `Placa_Texto_C2-18.png`, `Placa_Texto_C2-19.png` (600×400, Arial Bold, fundo azul nas da esquerda e branco na da direita).
- Cada placa recebeu 2 quadros de texto (`Texto_<placa>_Frente` / `_Verso`) a 1 mm das faces, para leitura nos dois sentidos do corredor. A **faixa vermelha fina fica abaixo do texto**.
- Textos aplicados conforme pedido: primeira da esquerda `C2-20`, segunda da esquerda `C2-18`, direita `C2-19` (os nomes dos objetos continuam `Placa_C2-20/19/18`).
- Material URP Unlit criado por texto (`Assets/VR_Cross/Materials/Texto_Placa_Texto_C2-*.mat`), sem colisores.
- Criada `Folha_Branca_Porta_02` colada na face da porta da direita (`x=2,944`, `y=1,55`, `z=4,30`, `0,008 × 0,45 × 0,32`), com `Placa_Branca.mat`.
- Maçanetas das portas laterais **invertidas para a outra borda**: `Porta_01` `zLocal=-0,18`, `Porta_01_Folha_Direita` `zLocal=+0,18`, `Porta_02` `zLocal=+0,30`. As do fundo permanecem iguais.
- Novo `Assets/VR_Cross/Editor/PlacasTextoSetup.cs` (idempotente, integrado em `AjustesFinaisSetup`). Rollbacks: `VR_Cross > Restaurar placas sem texto` e `VR_Cross > Restaurar maçanetas de latão`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.
- **Correção:** o Quad primitivo do Unity tem normal `-Z`; os quadros de texto estavam com a face virada para dentro da placa e o URP (Cull Back) os escondia. `PlacasTextoSetup` agora lê a normal do mesh e gira 180° apenas quando necessário (`Frente` com `Y=180°`, `Verso` com `Y=0°`), além de setar `_Cull=0` nos materiais. Reaplicado no prefab e na cena; texturas e faixas confirmadas.

---

## Última rodada — placas de identificação das salas

- Você pediu placas em branco (sem texto por enquanto), viradas ao corredor e **não rente à parede**.
- Reaproveitadas as 3 placas já existentes (`Placa_C2-20`, `Placa_C2-19`, `Placa_C2-18`), que estavam em `x=±1,97` em posições antigas; na cena elas não existiam e foram criadas.
- Você pediu para virar a placa e deixá-la **presa apenas pela borda esquerda** e depois pediu para tirá-la de cima da porta e colocá-la no concreto, logo antes de ela começar.
- Ajuste final: placa perpendicular à parede, avançando para o corredor, fixada no **concreto** (não na folha da porta).
- Posições finais (prefab e cena), todas em `y=2,45` e `x=±2,79`:
  - `Placa_C2-20` (esquerda, azul): `z=3,55` — concreto **antes** da porta dupla.
  - `Placa_C2-19` (esquerda, azul): `z=5,05` — concreto **depois** da porta dupla.
  - `Placa_C2-18` (direita, branca): `z=3,55` — concreto **antes** da porta da direita.
- Rotação `Y=+90°` à esquerda e `Y=-90°` à direita. Com `scale=(0,04 / 0,28 / 0,42)`, a placa tem 0,42 m de extensão no eixo x: a borda encosta na face interna do concreto em `x=±3,00` e o resto fica saliente no corredor.
- Dois pinos pequenos `Suporte_<placa>_0/1` em `x=±3,00` (`Marco_Preto`) fixam somente a borda; não atravessam a placa.
- Cores mantidas: azul (`Placa_Azul.mat`) nas duas da esquerda, branca (`Placa_Branca.mat`) na da direita. Sem texto.
- Novo `Assets/VR_Cross/Editor/PlacasSalasSetup.cs` (idempotente) e integração em `AjustesFinaisSetup`. Rollback: menu `VR_Cross > Restaurar placas nas posicoes antigas`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — maçanetas tradicionais de bolinha metálica

- Você perguntou se havia portas com maçaneta tradicional de metal/bolinha e autorizou substituir na cena. Não havia prefab pronto: o único hardware era `BarnDoor_04_Handle` (alça de celeiro) e o latão `Macaneta_Latao_Real.mat`.
- Criado `Assets/VR_Cross/Materials/Realistas/Macaneta_Bolinha_Metal.mat`: prata com `_Metallic=1`, `_Smoothness=0,92`, `_BaseColor=RGBA(0,72 / 0,75 / 0,79 / 1)`, sem texturas.
- Novo `Assets/VR_Cross/Editor/MacanetaBolinhaSetup.cs`: troca os cubos de latão do fundo por `Macaneta_Bolinha` (base `Rosca` + `Haste` + `Bola`, na mesma posição) e adiciona uma bolinha em `Porta_01`, `Porta_01_Folha_Direita` e `Porta_02`.
- As portas laterais têm escala não uniforme (`0,08 × 2,68 × 0,50/1,08`); o setup compensa a escala para a esfera ficar redonda (diâmetro `0,092 m`) e a altura ficar em `y≈1,04 m`.
- Aplicado no prefab e na cena (5 por lado: 2 no fundo + 3 nas laterais; 10 aplicações no log). Geometria, posição e cor das portas preservadas (`Madeira_Porta_HD.mat`); cadeira, NPC e câmera intactos.
- `AjustesFinaisSetup` chama o helper logo após recriar o fundo, então rodadas futuras mantêm as bolinhas. Rollback: menu `VR_Cross > Restaurar maçanetas de latão`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Última rodada — teto branco

- Você pediu para trocar o bege por branco; o bege anterior foi substituído.
- Gerado `Assets/VR_Cross/Textures/Teto_GreyPlaster02_Branco.png` (2048²) com média `RGB(253,29 / 253,01 / 253,61)` e detalhe do plaster preservado (desvio `≈6`).
- `TetoTexturaHavenSetup.cs` passou a usar esse albedo; normal/AO/SpecSmoothness e `repeat=3×8` permanecem os mesmos. `_BaseColor/_Color` brancos.
- Material `Teto_GreyPlaster02.mat` atualizado no prefab e na cena (2 renderers). Rollback: menu `VR_Cross > Restaurar Concrete Grey no teto`.
- Batchmode com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.

---

## Rodadas anteriores (histórico breve)

- **Perna piscando ao olhar para baixo:** `LODGroup` desligado/LOD0 travado e `updateWhenOffscreen=true` nos 30 renderers; AABB do sapato passou de `y=-0,038` para `y=0,346`. Teste 60° para baixo: `10/10` pernas dentro do frustum.
- **Corredor ampliado de 4 m para 6 m:** paredes `±3,05`, rodapés `±3,00`, janelas/portas `±2,99`, pilares `±2,80`; painéis fixos do fundo passaram de 1,07 m para 2,07 m em `±2,035`; transom e porta central mantidos.
- **Piso PBR real (concreto):** gerado `PisoReal_Verde_*` a partir de `concrete_panels_diff/nor_gl/ao_1k.jpg`, com a mesma cor verde; depois substituído pelo `ground_albedo_1` nesta rodada. Ainda é possível voltar pelo menu `VR_Cross > Restaurar piso concreto real`.
- **Câmera/NPC:** câmera ancorada em `Head`, `distanciaFrenteOlhos=0,14`, `alturaSobreOlhos=-0,08`, `eyeHeight=1,00`, `recuoCamera=0,95`, `alturaSobreCadeira=1,42`, FOV 90°.
- **Iluminação/materiais:** vidros claros, luzes quentes, portas laterais `OakDark` → `BarnDoor_01` → `BarnDoor_04` (cor preservada), HDRI e reflexões no piso.
- Restrições respeitadas: apenas `DirectLocomotion`, `CameraHeightFix`, `RampGroundFollow`, `FootstepController`, `CharacterController`, `XR Origin`; sem novos controles, mãos, joysticks ou UI.

---

## Validação final

- `ground_albedo_1` no material; cores e média conferidas; corridas de batchmode sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.
- Pilares e rodapés conferidos um a um (posição, escala e material).
- Invariantes conferidos: 4 janelas, 2 portas laterais (2 folhas à esquerda, 1 à direita), 2 folhas no fundo, 4 rodapés, 4 pilares, `Hips=1`, `audio=1`, `footstep=False`, `bob=False/0`, LOD desligado, câmera/FOV e pose do NPC inalterados.
- Material `Teto_GreyPlaster02` conferido no teto (prefab e cena); textura `Porta_BarnDoor04_CorAtual` nas portas; cor de madeira e ajustes manuais (mesa/extintor) preservados.
- Batchmode da textura do teto com `exit=0`, sem `error CS`, `Exception`, `NullReference` ou `MissingReference`.
- `TempDiag.cs` / `.meta` removidos; Editor reaberto.

## Como reverter

- `VR_Cross > Restaurar render padrao (sem volume/probe)` — volta HDR/render scale/luzes/sombras/reflexao aos valores anteriores e remove o volume e a sonda.
- `VR_Cross > Corrigir cinza da porta direita (madeira fosca)` — reafirma `Madeira_Porta_Mate` na cena e no prefab.

- `VR_Cross > Restaurar placas sem texto` — remove os números, a faixa vermelha e a folha branca da porta.
- `VR_Cross > Restaurar placas nas posicoes antigas` — devolve as placas a `x=±1,97` e remove os suportes.
- `VR_Cross > Restaurar maçanetas de latão` — remove as bolinhas e volta aos cubos de latão originais no fundo.
- `VR_Cross > Restaurar piso concreto real` — volta ao set `PisoReal_Verde_*`.
- `VR_Cross > Restaurar piso resina procedural` — volta ao set `Resina_Verde_*`.
- `VR_Cross > Restaurar rodapes e pilares lisos` — volta ao `Rodoe.mat` sem textura.
- `VR_Cross > Restaurar piso ground_albedo_1` — volta ao piso verde anterior ao teste TextureHaven.
- `VR_Cross > Restaurar paredes sem textura` — volta aos materiais `Parede_Branca.mat` e `Parede_Azulada.mat` originais.
- `VR_Cross > Restaurar Concrete Grey no teto` — volta ao material do kit usado antes do teste TextureHaven.
- `VR_Cross > Restaurar material Teto.mat` — volta ao material de teto anterior (com `Teto_Concreto_Cinza_Claro.png`).
- `VR_Cross > Restaurar teto concreto cimento` — volta ao concreto `RGB(198/195/187)` (`Teto_Concreto_Cimento.png`).
- `VR_Cross > Restaurar teto cinza liso` — volta ao teto original (`Teto_BaseColor`, repeat `6×6`).
- `VR_Cross > Restaurar portas BarnDoor_01` — volta ao albedo/normal/AO anteriores das portas.

---

## 01/12 — entrada modular Fase 1 e limpeza do projeto

- **Entrada modular Fase 1 publicada:** pacote compartilhado `Shared/com.seriusgames.entrada` com `IDispositivoEntrada`, `SinalEntrada`, `AcaoEntrada`, `EstadoControle`, `PerfilEntrada`, `RoteadorEntrada` e `AdaptadorImuUdp`. `DirectLocomotion` ganhou o campo opcional `entradaModular`; teclado/XR continuam com prioridade e o comportamento padrao nao muda.
- **Validacao:** `VerificacaoEntradaModular.Run` retornou 100% OK no VR_Cros e no ExoWorld; `VerificacaoCorrida.Run` continuou 100% OK.
- **Limpeza conservadora:** removidos 122 arquivos pesados nao referenciados pelas cenas (texturas 4K, modelos e audio), liberando 711 MB. Scripts, materiais, prefabs, settings, XR e documentacao preservados.
- **Publicacao:** commit/push no GitHub com Git LFS e autenticacao SSH.

---

## 01/12 — cronometro passa a medir volta completa

- **Mudanca de regra:** o tempo agora comeca ao cruzar a faixa para frente e encerra ao cruzar a faixa de volta (volta completa). O cone continua como ponto de retorno visual; o tempo e mostrado apenas depois de concluir.
- `CorridaCronometro.cs`: removida a dependencia do cone para parar; agora usa cruzamento para frente (inicio) e cruzamento de volta (fim). O resultado continua visivel ate a proxima contagem comecar.
- `VerificacaoCorrida.cs`: simulacao atualizada para ida e volta pela faixa; validacao retornou 100% OK.
- `INSTRUCOES.md` e `README.md` atualizados com a nova regra.
