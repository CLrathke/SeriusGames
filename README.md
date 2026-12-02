# SeriusGames — introdução aos nossos projetos Unity

Este repositório reúne os **dois projetos Unity** que estamos desenvolvendo. A ideia é simples: clonar em qualquer computador, abrir no Unity Hub e continuar de onde paramos.

## Resumo rápido

| Pasta | Nome amigável | O que é | Cena principal | Versão do Unity |
|---|---|---|---|---|
| `VR_Cros/` | **VR Cros** | Corrida em corredor com cadeira C400, NPC e cronômetro | `Assets/VR_Cross/Scenes/Cena_Corredor.unity` | `6000.6.9f1` |
| `ExoWorld/` | **ExoWorld XR** | Caminhada/reabilitação em uma Avenida Paulista virtual | `Assets/Scenes/Fase2_SaoPaulo.unity` | `6000.6.8f1` |

> Dica: o Unity `6000.6.9f1` abre os dois. Se ele perguntar sobre a versão do ExoWorld, aceite a atualização para `6000.6.9f1`.

---

## 1. VR_Cros — a corrida no corredor

**Em uma frase:** você senta na cadeira C400, atravessa a faixa branca, vai até o cone e o Unity mostra quanto tempo levou.

### Como funciona
1. Ao abrir a cena, **o jogo já começa ativo** — não existe menu.
2. A faixa branca fica em `z = 1,00`, bem à frente da cadeira.
3. A **faixa guia amarela contínua** ("pirulito", `0,14 m` de largura, `13,26 m` de linha pintada / `15,86 m` ida+volta) sai de `z = 1,00`, contorna o cone em `z = 6,00` com raio de `1,33 m` (folga livre `1,02 m`) e retorna ao início.
4. A **1ª passagem para frente** pela faixa branca inicia a contagem, com um beep leve.
5. Contorne o cone mantendo a faixa amarela centrada entre as duas rodas traseiras e **cruze a faixa branca de volta**: o tempo para e é salvo junto com a nota de controle (0–100), o desvio e o equilíbrio entre as rodas.
6. O resultado aparece **somente depois** de concluir e **fica na tela até você começar outra contagem**. Assim você consegue voltar ao ponto de partida e ainda ver o tempo e o controle.

### Coisas que já ajustamos
- A cadeira **não sobe no cone**: ela para na horizontal e o eixo Y só muda na rampa.
- Não adicionamos mãos, joysticks ou controles novos. Continuam apenas: `DirectLocomotion`, `CameraHeightFix`, `RampGroundFollow`, `FootstepController`, `CharacterController` e `XR Origin`.
- Janelas: **2 na esquerda** (`z=2,30` e `z=6,30`) e **1 na direita** (`z=6,30`, ao lado da porta), com as 3 faixas divisórias internas.
- Cronômetro: começa na **1ª passagem para frente** e para ao **cruzar a faixa de volta** (volta completa). Durante a corrida aparece apenas um texto discreto ("Contando..."); o tempo e o controle só aparecem ao concluir.
- Os tempos e métricas reais ficam salvos em `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json`, e os dados/figuras da trajetória ficam exportados em `VR_Cros/Dados_Trajetoria/`.
### Onde ler mais
- `VR_Cros/Assets/VR_Cross/INSTRUCOES.md` — regras do jogo.
- `VR_Cros/Assets/VR_Cross/README.md` — visão geral do projeto.
- `VR_Cros/Dados_Trajetoria/README.md` — CSVs brutos e figuras da trajetória.
- `VR_Cros/HISTORICO_ALTERACOES.md` — tudo o que foi mudado e validado.

---

## 2. ExoWorld XR — a Avenida Paulista em VR

**Em uma frase:** uma simulação urbana realista para caminhada/reabilitação, com prédios reais, trânsito, pedestres e semáforos.

### O que tem na cena
- **5.787 prédios** georreferenciados da Avenida Paulista (cerca de 1,1 km de cada lado), vindos do OpenStreetMap.
- **MASP** ajustado manualmente e preservado na posição `(-19,26 ; 2,94 ; -19,03)`, escala 2.
- **150 pedestres**, **14 carros**, **6 semáforos visuais**, **10 motoboys**, mobiliário, árvores, faixas, placas e grade de ciclovia.
- Materiais PBR do Poly Haven (CC0), HDRIs para reflexo e skybox `Epic_BlueSunset` mantido para não mudar a iluminação.
- Calibração: velocidade `0,97`, passo `1,1 s`, altura dos olhos `1,80 m`, bob `0,02 / 0,01 / 0,8`.
- Sem HUD de imagética, EEG/IMU desligados, iluminação fixa.
- Validação final: **29/29 critérios OK**.

### Onde ler mais
- `ExoWorld/docs/MANIFESTO_FASE2.md` — ponto de restauração e resumo da Fase 2.
- `ExoWorld/Assets/Urban/CREDITOS_TEXTURAS.md` — créditos e licenças (OpenStreetMap ODbL, Poly Haven CC0, referências CET-SP etc.).

---

## Como abrir em qualquer computador

1. Instale o **Unity Hub**, o **Git** e o **Git LFS**.
2. No terminal:
   ```bash
   git lfs install
   # SSH (recomendado neste Mac, já autorizado no GitHub):
   git clone git@github.com:CLrathke/SeriusGames.git
   # Ou HTTPS, se preferir entrar com login/senha no navegador:
   git clone https://github.com/CLrathke/SeriusGames.git
   ```
3. No Unity Hub: **Add → Add project from disk**.
4. Selecione **uma** das pastas:
   - `SeriusGames/VR_Cros` para a corrida;
   - `SeriusGames/ExoWorld` para a Paulista.
5. Abra a cena principal indicada na tabela do início.

> Como o repositório contém **dois projetos** dentro dele, o botão "Add from repository" do Hub pode não reconhecer a raiz. O caminho garantido é clonar e usar **Add project from disk** em cada pasta.

---

## Entrada modular (Fase 1)

Os dois projetos agora compartilham o pacote `Shared/com.seriusgames.entrada`.
Ele permite ligar **IMU**, e nas próximas fases **voz** e **joystick serial/USB**,
sem editar o código do jogo.

- Dispositivos publicam sinais neutros (`Origem`, `Nome`, `Valor`).
- Um asset `PerfilEntrada` diz o que cada sinal faz (`MovimentoY`, `Giro`, `Iniciar`...).
- Um `RoteadorEntrada` por cena aplica o perfil e entrega o estado ao
  `DirectLocomotion` pelo novo campo **Entrada Modular**.
- Tudo vem **desligado por padrão**: se o campo estiver vazio, o jogo se
  comporta exatamente como antes.
- Teclado/XR continuam com prioridade; o cronômetro do VR_Cros começa na
  1ª passagem para frente e encerra ao retornar.

Como configurar: `Shared/com.seriusgames.entrada/README.md`.

Atalho no VR_Cros: prefab pronto em
`Assets/VR_Cross/Prefabs/EntradaModular.prefab`.

Explicação visual completa: `MODULARIDADE.md`.---

## Arquivos grandes (importante)

As texturas 4K, FBX, HDRIs e arquivos `.asset` grandes estão no **Git LFS**. Se você clonar sem o LFS, esses arquivos aparecem como pequenos arquivos de texto (ponteiros) e o Unity não consegue usá-los.

Se isso acontecer:
```bash
git lfs install
git lfs pull
```

---

## Melhorias recentes

- **Entrada modular (Fase 1):** pacote compartilhado `Shared/com.seriusgames.entrada` com `IDispositivoEntrada`, `SinalEntrada`, `PerfilEntrada`, `RoteadorEntrada` e `AdaptadorImuUdp`. `DirectLocomotion` ganhou o campo opcional **Entrada Modular**, sem alterar o comportamento padrão.
- **Projeto VR mais leve:** removidos **122 arquivos pesados não usados** (texturas 4K, modelos e áudio não referenciados pelas cenas), liberando **711 MB**. Scripts, materiais, prefabs, settings, XR e documentação foram preservados.
- **Validações:** entrada modular e corrida validadas com **100% OK** no VR_Cros; entrada modular validada com **100% OK** no ExoWorld.
- **GitHub:** autenticação por SSH configurada; Git LFS usado para os arquivos grandes.

---

## Histórico

Cada mudança importante foi registrada em:
- `VR_Cros/HISTORICO_ALTERACOES.md`
- `ExoWorld/docs/MANIFESTO_FASE2.md`

Feito para continuarmos de onde paramos, em qualquer máquina. 🚀
