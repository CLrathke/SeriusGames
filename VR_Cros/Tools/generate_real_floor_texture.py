"""Gera um PBR de piso real (scan de concreto) recolorido com o verde exato do projeto.

A textura fotografica concrete_panels_* fornece juntas, granulado e relevo reais.
O BaseColor e recolorido para a media exata de Resina_Verde_BaseColor.png, entao
o material continua com a mesma cor de antes. O scan 1k e espelhado verticalmente
para cobrir o piso 6 x 15 m sem quadriculo e sem costura no meio.
"""
from PIL import Image, ImageChops, ImageEnhance, ImageStat
from pathlib import Path
import math
import shutil

BASE = Path("/Users/christianlang/VR_Cros/Assets/VR_Cross/Textures")
EXO = BASE / "EXO"
W, H = 1024, 2048


def estender(im):
    """1k -> 2k: segunda metade espelhada (borda continua no meio)."""
    out = Image.new(im.mode, (W, H))
    out.paste(im, (0, 0))
    out.paste(im.transpose(Image.FLIP_TOP_BOTTOM), (0, 1024))
    return out


def constante(im, valor):
    return Image.new("L", im.size, int(valor))


def soma_ou_subtrai(im, valor):
    """Soma um deslocamento em L sem estourar os extremos."""
    if valor >= 0:
        return ImageChops.add(im, constante(im, valor))
    return ImageChops.subtract(im, constante(im, -valor))


def acertar_media(canal, alvo):
    """Ajusta a media com deslocamento inteiro + dithering da fracao."""
    diff = alvo - ImageStat.Stat(canal).mean[0]
    inteiro = math.floor(diff)
    frac = diff - inteiro
    canal = soma_ou_subtrai(canal, inteiro)
    if frac > 0.001:
        n = round(frac * W * H)
        mascara = Image.new("L", canal.size, 0)
        px = mascara.load()
        for i in range(n):
            p = i * (W * H) // n
            px[p % W, p // W] = 1
        canal = ImageChops.add(canal, mascara)
    return canal


# --- alvo: cor media exata da textura usada hoje ---
ref = Image.open(BASE / "Resina_Verde_BaseColor.png").convert("RGB")
alvo = ImageStat.Stat(ref).mean  # ~(63.3, 138.7, 126.8)

# --- BaseColor: luminancia real do scan, tingida de verde ---
diff = estender(Image.open(EXO / "concrete_panels_diff_1k.jpg").convert("RGB"))
lum = diff.convert("L")
st = ImageStat.Stat(lum)
desvio = soma_ou_subtrai(lum, 128 - st.mean[0])  # media 128
# Contraste escolhido para manter o verde suave, mas mostrar as juntas reais.
d_g = ImageEnhance.Contrast(desvio).enhance(11.5 / st.stddev[0])
fatores = (alvo[0] / alvo[1], 1.0, alvo[2] / alvo[1])
d_r = ImageEnhance.Contrast(d_g).enhance(fatores[0])
d_b = ImageEnhance.Contrast(d_g).enhance(fatores[2])

# desvio (media 128) + cor alvo, sem clip (amplitude maxima ~ +-60)
canais = [
    soma_ou_subtrai(d_r, alvo[0] - 128),
    soma_ou_subtrai(d_g, alvo[1] - 128),
    soma_ou_subtrai(d_b, alvo[2] - 128),
]
# Ajuste fino: acerta a media exata (inclusive casas decimais) por canal.
for i, canal in enumerate(canais):
    canais[i] = acertar_media(canal, alvo[i])
base = Image.merge("RGB", tuple(canais))
base.save(BASE / "PisoReal_Verde_BaseColor.png", optimize=True)

# --- Normal: relevo real do scan, suavizado para nao agressivo em VR ---
nor = estender(Image.open(EXO / "concrete_panels_nor_gl_1k.jpg").convert("RGB"))
r, g, _ = nor.split()
fator_normal = 0.30
nx = ImageEnhance.Contrast(r).enhance(fator_normal)
ny = ImageEnhance.Contrast(g).enhance(fator_normal)

# z = sqrt(1 - vx^2 - vy^2), reconstruido em byte (OpenGL, Y+)
luta_quadrado = [min(255, int(v * v / 64.2)) for v in range(256)]
ax = ImageChops.difference(nx, constante(nx, 128)).point(luta_quadrado)
ay = ImageChops.difference(ny, constante(ny, 128)).point(luta_quadrado)
sobra = ImageChops.subtract(constante(nx, 255), ImageChops.add(ax, ay))
luta_raiz = [int(math.sqrt(255 * v)) for v in range(256)]
z = sobra.point(luta_raiz)
Image.merge("RGB", (nx, ny, z)).save(BASE / "PisoReal_Verde_Normal.png", optimize=True)

# --- AO: real, com media igual a atual (nao escurece o piso) ---
ao = estender(Image.open(EXO / "concrete_panels_ao_1k.jpg").convert("L"))
# Comprime o intervalo para clarear sem estourar o branco: media ~251, igual a atual.
ao = ao.point([min(255, int(0.80 * v + 67)) for v in range(256)])
ao.save(BASE / "PisoReal_Verde_AO.png", optimize=True)

# --- mascara metalico/brilho: inalterada (mesma resina de antes) ---
shutil.copyfile(BASE / "Resina_Verde_Mask.png", BASE / "PisoReal_Verde_Mask.png")

for nome in ("PisoReal_Verde_BaseColor.png", "PisoReal_Verde_Normal.png",
             "PisoReal_Verde_AO.png", "PisoReal_Verde_Mask.png"):
    im = Image.open(BASE / nome)
    print(nome, im.size, im.mode,
          [round(v, 2) for v in ImageStat.Stat(im).mean],
          [round(v, 2) for v in ImageStat.Stat(im).stddev])
