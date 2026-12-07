# Permobil C400 — especificações aplicadas ao VR

Fonte: `C400.pdf`, seção **Technical Specifications** (p. 73 do manual).

## 1. Dados do manual convertidos

| Característica | Manual | Aplicado no projeto |
|---|---:|---:|
| Comprimento | 44 pol. | **1,1176 m** |
| Largura | 24 pol. | **0,6096 m** |
| Altura C400 | 45 pol. | **1,1430 m** |
| Altura Lowrider | 42,5 pol. | **1,0795 m** |
| Peso com baterias/assento | 333 lb | **≈ 151 kg** |
| Velocidade máxima frente | 4 mph | **1,78816 m/s** (6,44 km/h) |
| Velocidade máxima ré | ≈ 2,5 mph | **1,1176 m/s** (4,02 km/h) |
| Raio mínimo de giro | 26 pol. | **0,6604 m** |
| Obstáculo/degrau máximo | 2,4 pol. | **0,06096 m** |
| Inclinação (subida/descida/lateral) | 10° | **10°** |
| Pneu dianteiro | 2.50 x 8 | raio do modelo: **0,156 m** |
| Pneu traseiro | 200 x 50 | **raio 0,100 m** |

Os valores ficam centralizados em
`VR_Cros/Assets/VR_Cross/Scripts/CadeiraC400Specs.cs`.

## 2. Correções aplicadas

- **Nível 1 de velocidade:** `DirectLocomotion.speed = 0,357632 m/s`
  (≈ **1,29 km/h**). O manual não informa os níveis; foi adotada uma escala de
  5 níveis, portanto nível 1 = 4 mph / 5 = 0,8 mph.
- **Ré mais lenta:** novo `DirectLocomotion.backwardSpeedFactor = 0,625`,
  seguindo a relação do manual (2,5 mph / 4 mph).
- **Degrau:** `stepHeight` passou de `0,20 m` para **`0,06096 m`**.
- **Inclinação:** `slopeLimit` passou de `45°` para **`10°`**.
- **Roda traseira:** `raioTraseiro` passou de `0,083 m` para **`0,100 m`**,
  conforme pneu **200 x 50**. As rodas traseiras do prefab também foram
  escaladas por `1,204819` e reposicionadas em `y = 0,100`, para o diametro
  visual passar de 166 mm para 200 mm e continuar tocando o chão.

## 3. Medição do modelo 3D

Medição dos vértices dos arquivos OBJ (antes da correção das rodas traseiras):

| Parte | Dimensão medida |
|---|---|
| Corpo da cadeira | **1,1656 m** comprimento × **0,7300 m** largura × **1,2628 m** altura |
| Roda dianteira | **0,312 m** de diâmetro |
| Roda traseira | **0,166 m** de diâmetro → corrigida para **0,200 m** |

O corpo está razoavelmente próximo do comprimento manual, porém mais largo e
mais alto que a configuração de referência do manual. **Não foi aplicada escala
não uniforme no corpo**, para não deformar assento, rodas e proporções do
modelo. Ajustes finos de escala visual devem ser feitos no Blender ou com uma
referência fotográfica/dimensional mais específica.

## 4. Limites da simulação

- O `CharacterController` do XR Origin continua sendo uma **capsula de colisão
  do jogador**, não uma representação retangular exata da cadeira.
- O raio mínimo de giro de **0,6604 m** está documentado nas especificações,
  mas o controle atual usa cinemática diferencial com giro no próprio eixo;
  não foi adicionado um modelo veicular de raio de viragem.
- O manual alerta que, com elevação/inclinação do assento, a estabilidade muda.
  Essas funções não são simuladas no projeto.
