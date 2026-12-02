# Dados da trajetória — faixa guia contínua

Pasta gerada em **02/12/2026** a partir de três fontes:

1. **Geometria da cena** `Cena_Corredor` (mesmos waypoints, largura e amostragem de `FaixaGuiaSetup`/`FaixaGuiaController`).
2. **Histórico real de tempos** salvo pelo jogo em `PlayerPrefs` / `tempos_corrida.json`.
3. **Volta de referência simulada** a partir da geometria (perfil de velocidade), usada para dar eixo de tempo às figuras.

> Importante: o jogo grava **apenas o tempo final** de cada tentativa. Ainda não existe telemetria por frame de uma corrida real. Por isso, os arquivos de geometria e a `volta_referencia.csv` são calculados/simulados, não capturados de uma sessão de VR.

---

## Resumo rápido

| Medida | Valor |
|---|---|
| Comprimento da linha pintada (centro) | **13,262786 m** |
| Haste (início até o entroncamento) | 2,594841 m |
| Laço em volta do cone | 10,667946 m |
| Percurso dirigido (ida + laço + volta) | **15,857627 m** |
| Largura da faixa | 0,14 m |
| Área pintada aproximada | 1,857 m² |
| Amostras do caminho | 361 (espaçamento médio 3,68 cm) |
| Caixa envolvente | x = ±1,333418 m; z = 1,000000 a 7,763344 m |
| Cone | (0; 0; 6,00) m; raio de base 0,24 m |
| Menor distância ao centro do cone | **1,328953 m** (em s = 5,336146 m; folga livre de borda 1,019 m) |
| Raio do laço (a partir do cone) | 1,328953 a 2,408000 m (médio 1,633691 m) |
| Giro absoluto total | 342,35° |
| Giro absoluto no laço | 324,45° |
| Pico de curvatura | 1,889359 1/m (raio 0,529280 m, nos entroncamentos) |
| Bitola traseira | 0,55 m |
| Folga ideal de cada roda até a borda | 0,205 m |
| Pontuação com a faixa centrada | 100 |
| Volta de referência simulada | **13,798 s** (média 1,149 m/s; máx. 1,800 m/s) |
| Fases da referência | haste ida 2,60 s; laço 8,55 s; volta 2,65 s |
| Suavidade da referência | jerk RMS 5,07 m/s³; 7 correções de direção (0,44/m) |
| Corridas reais no layout atual | n = 5; mediana 14,26 s; melhor 14,20 s; pior 29,09 s |

As 3 primeiras corridas registradas (6,89 s, 8,15 s e 7,35 s) são anteriores à faixa contínua e provavelmente usaram uma rota menor. Elas aparecem no CSV marcadas como `anterior (rota menor)` e **não** são comparáveis ao percurso de 15,86 m.

---

## Estrutura

```
Dados_Trajetoria/
├── README.md
├── dados_brutos/
│   ├── faixa_pontos.csv            # 361 amostras do centro da faixa + bordas
│   ├── faixa_trechos.csv           # 18 trechos Catmull-Rom com comprimentos
│   ├── faixa_resumo.csv            # métricas de geometria (chave;valor;unidade)
│   ├── gabarito_marcacao_piso.csv  # 19 pontos de controle (P00..P18) em m e cm
│   ├── corridas_registradas.csv    # tempos reais salvos pelo jogo
│   ├── metricas_trajetoria.csv     # métricas da volta de referência + tempos reais
│   ├── volta_referencia.csv        # série temporal simulada a 60 Hz
│   └── resumo.json                 # tudo em formato JSON (para código)
└── figuras/
    ├── 01_planta_faixa.png
    ├── 02_perfil_distancia.png
    ├── 03_distancia_cone.png
    ├── 04_volta_referencia.png
    ├── 05_corridas_registradas.png
    ├── 06_secao_transversal.png
    └── 07_gabarito_medidas_reais.png
```

Formato dos CSVs: separador `;`, decimal com vírgula (abre direto no Excel em português). Para ler no Python:

```python
import pandas as pd
df = pd.read_csv("dados_brutos/faixa_pontos.csv", sep=";", decimal=",")
```

---

## Dicionário dos arquivos

### `faixa_pontos.csv` (361 linhas)

| Coluna | Significado |
|---|---|
| `indice` | Ordem da amostra (0 a 360) |
| `distancia_m` | Distância acumulada ao longo do centro da faixa, em metros |
| `x_m`, `z_m` | Posição do centro da faixa no mundo |
| `y_m` | Altura do centro lógico (0); a fita renderizada fica 0,006 m acima do piso |
| `rumo_graus` | Direção da faixa: 0° = +Z, 90° = +X, 180° = −Z |
| `curvatura_1_por_m` | Curvatura assinada; positivo = curva para a direita |
| `raio_curvatura_m` | `1 / |curvatura|`; **vazio em trechos retos** |
| `distancia_cone_m` | Distância horizontal do ponto ao centro do cone |
| `secao_id` | Índice do trecho Catmull-Rom (0 a 17) |
| `secao_nome` | Nome legível do trecho |
| `borda_esq_x_m`, `borda_esq_z_m` | Borda esquerda da fita (0,07 m para a esquerda) |
| `borda_dir_x_m`, `borda_dir_z_m` | Borda direita da fita (0,07 m para a direita) |

### `faixa_trechos.csv` (18 linhas)

Um trecho por par de waypoints: coordenadas de início/fim, comprimento, distância acumulada no início e no fim e o nome da seção.

### `faixa_resumo.csv` (31 linhas)

Tabela `metrica;valor;unidade;descricao` com os números do resumo acima, incluindo comprimentos, caixa envolvente, distância ao cone, raios, giros, bitola e valores ideais da métrica de controle.

### `corridas_registradas.csv` (8 linhas)

| Coluna | Significado |
|---|---|
| `n` | Número da tentativa no histórico |
| `data` | Data/hora gravada pelo jogo |
| `tempo_s` | Tempo final da tentativa |
| `pontuacao_controle` | Nota de 0–100 (vazia nos registros antigos, que não tinham a métrica) |
| `desvio_medio_cm` | Desvio médio do centro em cm |
| `equilibrio_rodas_cm` | Diferença média entre as rodas em cm |
| `desvio_maximo_cm` | Maior desvio em cm |
| `folga_minima_cm` | Pior folga de borda em cm |
| `distancia_m` | 15,858 m no layout atual; vazio nas corridas antigas |
| `velocidade_media_m_s` | Distância ÷ tempo (somente layout atual) |
| `velocidade_media_km_h` | Mesma velocidade em km/h |
| `ritmo_min_por_km` | Minutos por quilômetro |
| `layout_provavel` | `atual (pirulito)` ou `anterior (rota menor)` |
| `observacao` | Explica por que os tempos antigos não são comparáveis |

As cinco colunas de controle ficam vazias nas 7 primeiras tentativas (anteriores à métrica) e aparecem preenchidas a partir da 8ª tentativa.

### `metricas_trajetoria.csv`

Tabela `metrica;valor;unidade;escopo;descricao` com as métricas discutidas, materializadas para a volta de referência e para o histórico real:

| Métrica (exemplos) | Valor | Escopo |
|---|---|---|
| Tempo total | 13,798 s | referência |
| Tempo por fase | 2,60 / 8,55 / 2,65 s | referência |
| Velocidade média / máxima | 1,15 / 1,80 m/s | referência |
| Aceleração / desaceleração máxima | 0,85 / 1,40 m/s² | referência |
| Jerk RMS / P95 | 5,07 / 9,00 m/s³ | referência |
| Yaw rate RMS / P95 | 32,66 / 62,93 °/s | referência |
| Correções de direção | 7 (0,44 por metro) | referência |
| Desvio médio / máximo | 0 / 0 cm | referência (ideal) |
| Equilíbrio médio / máximo | 0 / 0 cm | referência (ideal) |
| Folga mínima de borda | 20,5 cm | referência (ideal) |
| Eficiência do percurso | 1,196 | geometria |
| Corridas atuais: n / mediana / melhor | 5 / 14,26 s / 14,20 s | reais |

As métricas de suavidade (jerk e yaw rate) excluem uma janela de 0,35 s nas transições de fase e nas bordas, onde o perfil simulado muda de derivada. Nos dados reais ainda não há telemetria para calculá-las.

### `volta_referencia.csv` (829 linhas, 60 Hz)

Série temporal de uma volta **simulada** com a faixa perfeitamente centrada entre as rodas:

| Coluna | Significado |
|---|---|
| `tempo_s` | Tempo desde a partida |
| `distancia_m` | Distância percorrida no percurso de 15,858 m |
| `x_m`, `z_m` | Posição do centro entre as rodas |
| `velocidade_m_s` | Velocidade do perfil simulado |
| `aceleracao_m_s2` | Derivada da velocidade |
| `rumo_graus` | Direção do movimento (0–360°) |
| `curvatura_1_por_m` | Curvatura do percurso |
| `desvio_lateral_centro_m` | Desvio do centro (0 na referência) |
| `deslocamento_roda_esq_m` | −0,275 m (roda esquerda, lado negativo) |
| `deslocamento_roda_dir_m` | +0,275 m (roda direita, lado positivo) |
| `equilibrio_rodas_m` | Diferença entre as distâncias das rodas (0 na referência) |
| `folga_borda_esq_m`, `folga_borda_dir_m` | 0,205 m em cada lado |
| `folga_minima_borda_m` | Menor das duas folgas (0,205 m) |
| `fase` | `Haste (ida)`, `Laço` ou `Haste (volta)` |

O perfil de velocidade usa: máxima 1,80 m/s, mínima 0,50 m/s nas curvas, aceleração 0,85 m/s², frenagem 1,40 m/s² e aceleração lateral 1,15 m/s². O resultado (13,798 s) fica próximo da melhor corrida real no layout atual (14,203 s), servindo como referência visual — não como meta oficial.

### `resumo.json`

Tudo o que está nos CSVs em formato aninhado, mais as limitações e a origem dos dados.

---

## Figuras

1. **`01_planta_faixa.png`** — vista de cima com a fita, as bordas, o cone, o limite de 1,30 m, a partida/chegada, o entroncamento, as paredes e setas de sentido.
2. **`02_perfil_distancia.png`** — rumo acumulado e curvatura ao longo dos 13,26 m, com as fases sombreadas.
3. **`03_distancia_cone.png`** — distância ao centro do cone ao longo da faixa, com o ponto mais próximo e o limite de 1,30 m.
4. **`04_volta_referencia.png`** — velocidade, aceleração e distância em função do tempo, com as três fases.
5. **`05_corridas_registradas.png`** — tempos reais (cinza = layout antigo; verde = layout atual), linha da referência e velocidade média.
6. **`06_secao_transversal.png`** — esquema da bitola de 0,55 m, da faixa de 0,14 m e da folga ideal de 0,205 m de cada roda.
7. **`07_gabarito_medidas_reais.png`** — planta técnica cotada em **metros (m) e centímetros (cm)** com eixos duplos (`m` e `cm`), todas as medidas dos elementos do setup e a tabela de coordenadas `P00..P18` para reproduzir o circuito em ambiente físico real.

---

## Como regenerar

O gerador é `Tools/gerar_dados_trajetoria.py`. O ambiente virtual `Tools/.venv` já tem `matplotlib` e `numpy`:

```bash
cd /Users/christianlang/VR_Cros
Tools/.venv/bin/python Tools/gerar_dados_trajetoria.py
```

O script é idempotente: recria as pastas `dados_brutos/` e `figuras/` e sobrescreve os arquivos. Ele lê os tempos reais do `PlayerPrefs` e, se não encontrar, usa `~/Library/Application Support/DefaultCompany/VR_Cros/VR_Cros/tempos_corrida.json`.

Para usar outro Python, instale as dependências:

```bash
python3 -m pip install matplotlib numpy
python3 Tools/gerar_dados_trajetoria.py
```

---

## Limitações e próximo passo

- A geometria é exata em relação à cena, mas calculada em ponto flutuante de 64 bits; o Unity serializa `13,262787 m` (diferença < 0,00001 m).
- Os tempos reais não têm posição, velocidade nem desvio por frame. Para gerar CSV de corridas reais com todas as métricas, é necessário gravar uma amostra por frame no `AvaliadorControleFaixa`/`CorridaCronometro` durante a corrida.
- A `volta_referencia.csv` é uma simulação suave; não representa o comportamento de um paciente específico.

Se quiser, o próximo passo é adicionar esse gravador de telemetria ao jogo para que cada tentativa real gere um CSV completo (tempo, posição, velocidade, desvio, equilíbrio das rodas e folga de borda).
