# Créditos dos recursos reais da Fase 2 — Avenida Paulista

Todos os arquivos desta pasta são locais ao projeto EXOWORLD XR. Nada foi commitado.

## Texturas PBR — Poly Haven (CC0)

Fachadas, asfalto, calçada, concreto e painéis: https://polyhaven.com/license

- `asphalt_02` — asfalto da pista (desgaste, trincas, marcas de pneu)
- `concrete_pavement` — placas de concreto da calçada paulistana
- `pavement_02` — concreto geral
- `concrete_tile_facade`, `rectangular_facade_tiles`, `rectangular_facade_tiles_02`,
  `concrete_panels` — fachadas dos edifícios
- `concrete_panels` (1K) — painéis de concreto adicionais

Mapas Diffuse/Normal (OpenGL)/Roughness/AO em 1K. Os arquivos
`*_metallicSmooth_1k.png` foram gerados localmente a partir do Roughness
(R = metallic 0, A = smoothness = 1 − roughness) para o URP/Lit.

Licença CC0 (domínio público; crédito opcional).

## Geometria dos prédios — OpenStreetMap (ODbL)

**5.787 edifícios** georreferenciados cobrindo aproximadamente 1,1 km em cada
lado da Avenida Paulista (x −1148…1149 m, z −800…799 m, altura máxima 132 m).

- Fonte: `https://api.openstreetmap.org/api/0.6/map` (9 quadrantes mesclados,
  287.910 nós e 39.887 ways).
- Dados © **OpenStreetMap contributors**, licenciados sob
  [Open Database License (ODbL)](https://www.openstreetmap.org/copyright).
- Polígonos projetados em metros, alinhados ao eixo da avenida (45°) e
  extrudados com `height` / `building:levels` do próprio OSM.
- O MASP foi **excluído** da malha procedural porque o modelo ajustado
  manualmente na cena é preservado.
- Divididos em 5 OBJs: `EdificiosPaulista_A…D` (distantes, sem sombra) e
  `EdificiosPaulista_E` (36 prédios próximos, com sombra projetada/recebida).
  O importador OBJ do Unity faz *welding*: 337.337 vértices nos arquivos →
  329.640 na malha importada.

A atribuição à OpenStreetMap é obrigatória conforme a ODbL.

## Modelos 3D — Poly Haven (CC0)

Pasta `Assets/Urban/Models/CC0/`. Todos baixados em FBX 1k:

- `street_lamp_01`, `street_lamp_02` — postes de iluminação
- `fire_hydrant` — hidrantes
- `metal_trash_can` — lixeiras
- `modular_street_seating` — bancos
- `modular_chainlink_fence` — **tela da ciclovia** (malha 5 × 20 cm, fio ~5 mm)
- `water_manhole_cover` — tampões
- `modular_urban_apartments_facade` — fachada modular (referência)
- `utility_box_01` — caixas de utilidades

Licença CC0: https://polyhaven.com/license

O jacarandá do Poly Haven (132 MB) foi **removido** por ser pesado demais para
Quest; as árvores da calçada são procedurais e leves (`ArvorePaulista.obj`).

## HDRIs — Poly Haven (CC0)

Pasta `Assets/Urban/HDRI/`:

- `crosswalk_1k.hdr`
- `urban_street_01_1k.hdr` — usado como `RenderSettings.customReflection`
  (reflexo global dos vidros, cromo e asfalto), intensidade 0,70
- `potsdamer_platz_1k.hdr`

O skybox `Epic_BlueSunset` foi **mantido** porque `RenderSettings.ambientMode`
é `Skybox`: substituí-lo mudaria a iluminação ambiente fixa da simulação.
O HDRI atua somente nos reflexos, sem alterar luz direcional, sombras,
`dayDurationMinutes = 0` ou controles de brilho.

## Referências de semáforos — CET-SP (documentação técnica)

- CETSP V06PII — `https://cetsp.com.br/media/1294880/V06PIISemafRev02.pdf`
  (Tabela 3.1: lentes veiculares circulares Ø200 mm, pedestres quadradas 200 mm)
- CET MSU Vol. 13 — `https://cetsp.com.br/media/1100702/MSU-Vol-13-Espaco-Cicloviario-Rev01.pdf`
  (conjunto vertical vermelho/amarelo/verde; postes e braços em aço fosco)

Corpo, braço, caixa preta fosca e visores refeitos em `RealismoSemaforos.cs`.
As referências das lâmpadas do `TrafficLight` foram preservadas: o
`MaterialPropertyBlock` continua controlando cores e emissão.

## Referências da grade da ciclovia — Morlan / Wikimedia

- Catálogo Morlan: `https://morlan.com.br/wp-content/uploads/2025/12/GRADILMORLAN_CATALOGO.pdf`
  (painel 2,50 m, alturas 1,03–2,43 m, malha 5 × 20 cm, postes 4 × 6 cm)
- Fotos da Ciclovia da Avenida Paulista (Wikimedia Commons, CC BY 3.0 BR /
  CC BY-SA 4.0): Marcelo Camargo/ABr, Karla Galvão, Mauro Cateb
  `https://commons.wikimedia.org/wiki/Category:Ciclovia_da_Avenida_Paulista`
- Foto de semáforo da Av. Paulista (CC BY-SA 4.0, Guilherme B Alves):
  `https://commons.wikimedia.org/wiki/File:Sem%C3%A1foro_Avenida_Paulista.jpg`

Fotos usadas apenas como referência visual, não incorporadas à cena.

## Motoboys — iFood (referência visual, sem asset oficial)

- EPIs iFood: `https://entregador.ifood.com.br/noticias/equipamentos-de-seguranca-5-principais-epis-para-motoboy`
- Bag térmica: ~46 × 49 cm, 80 L (`lojadoentregadorifood.com.br`)

**A marca iFood é protegida por direitos autorais.** Não foi baixado nenhum
asset oficial. O motoboy é um modelo procedural (`MotoboyIFood.obj`) com
capacete, viseira, jaqueta vermelha e mochila térmica com adesivo genérico
vermelho/branco inspirado na referência. Uso apenas como ambientação.

## Ferramentas permanentes (Assets/Editor)

- `RealismoPaulista.cs` — PBR + 5.787 prédios reais (patch cirúrgico)
- `RealismoUrbano.cs` — grade, telas CC0, árvores, motoboys, placas, mobiliário
- `RealismoSemaforos.cs` — semáforos conforme CET-SP
- `RealismoIluminacao.cs` — reflexo HDRI global (sem mexer na iluminação)

Probes temporários (`ValidarRealismoMax.cs`, `InspectCC0.cs`) são removidos
ao finalizar.
