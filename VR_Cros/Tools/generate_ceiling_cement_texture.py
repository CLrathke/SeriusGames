"""Gera o albedo do teto: concreto real com tom levemente cimentado.

Usa o scan concrete_panels_diff_1k.jpg (juntas e granulado reais) e tinta com
um cinza-cimento claro. O normal e o AO reais do mesmo scan ja estao no material.
"""
from PIL import Image, ImageChops, ImageEnhance, ImageStat
from pathlib import Path
import math

BASE = Path("/Users/christianlang/VR_Cros/Assets/VR_Cross/Textures")
ORIGEM = BASE / "EXO/concrete_panels_diff_1k.jpg"
SAIDA = BASE / "Teto_Concreto_Cinza_Claro.png"
# Cinza claro neutro: mantem o relevo de concreto, mas sem o tom quente do cimento.
ALVO = (216.0, 216.0, 216.0)


def constante(im, valor):
    return Image.new("L", im.size, int(valor))


def soma_ou_subtrai(im, valor):
    if valor >= 0:
        return ImageChops.add(im, constante(im, valor))
    return ImageChops.subtract(im, constante(im, -valor))


def acertar_media(canal, alvo):
    diff = alvo - ImageStat.Stat(canal).mean[0]
    inteiro = math.floor(diff)
    frac = diff - inteiro
    canal = soma_ou_subtrai(canal, inteiro)
    if frac > 0.001:
        w, h = canal.size
        n = round(frac * w * h)
        mascara = Image.new("L", canal.size, 0)
        px = mascara.load()
        for i in range(n):
            p = i * (w * h) // n
            px[p % w, p // h] = 1
        canal = ImageChops.add(canal, mascara)
    return canal


src = Image.open(ORIGEM).convert("RGB")
lum = src.convert("L")
st = ImageStat.Stat(lum)

desvio = soma_ou_subtrai(lum, 128 - st.mean[0])
d_g = ImageEnhance.Contrast(desvio).enhance(12.0 / st.stddev[0])
fatores = (ALVO[0] / ALVO[1], 1.0, ALVO[2] / ALVO[1])
d_r = ImageEnhance.Contrast(d_g).enhance(fatores[0])
d_b = ImageEnhance.Contrast(d_g).enhance(fatores[2])

canais = [
    soma_ou_subtrai(d_r, ALVO[0] - 128),
    soma_ou_subtrai(d_g, ALVO[1] - 128),
    soma_ou_subtrai(d_b, ALVO[2] - 128),
]
for i, canal in enumerate(canais):
    canais[i] = acertar_media(canal, ALVO[i])

Image.merge("RGB", tuple(canais)).save(SAIDA, optimize=True)

img = Image.open(SAIDA)
print("Teto_Concreto_Cinza_Claro.png", img.size, img.mode,
      "mean", [round(v, 2) for v in ImageStat.Stat(img).mean],
      "std", [round(v, 2) for v in ImageStat.Stat(img).stddev])
