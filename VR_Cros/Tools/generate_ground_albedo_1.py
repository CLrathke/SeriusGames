"""Gera ground_albedo_1.png: albedo real Ground_1 recolorido com o verde atual.

O detalhe fotografico vem de Ground_1_Albedo.png. A cor media e exatamente a
do piso atual (PisoReal_Verde_BaseColor.png), entao nada muda na cor.
"""
from PIL import Image, ImageChops, ImageEnhance, ImageStat
from pathlib import Path
import math

RAIZ = Path("/Users/christianlang/VR_Cros/Assets")
BASE = RAIZ / "VR_Cross/Textures"
ORIGEM = RAIZ / "CaptainCatSparrow/PBR_Materials/500_Materials/Textures/Ground/Ground_1_Albedo.png"
ALVO_IMG = BASE / "PisoReal_Verde_BaseColor.png"
SAIDA = BASE / "ground_albedo_1.png"
W, H = 1024, 2048


def estender(im):
    out = Image.new(im.mode, (W, H))
    out.paste(im, (0, 0))
    out.paste(im.transpose(Image.FLIP_TOP_BOTTOM), (0, 1024))
    return out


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
        n = round(frac * W * H)
        mascara = Image.new("L", canal.size, 0)
        px = mascara.load()
        for i in range(n):
            p = i * (W * H) // n
            px[p % W, p // W] = 1
        canal = ImageChops.add(canal, mascara)
    return canal


alvo = ImageStat.Stat(Image.open(ALVO_IMG).convert("RGB")).mean
src = Image.open(ORIGEM).convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
painel = estender(src)
lum = painel.convert("L")
st = ImageStat.Stat(lum)

desvio = soma_ou_subtrai(lum, 128 - st.mean[0])
d_g = ImageEnhance.Contrast(desvio).enhance(10.5 / st.stddev[0])
fatores = (alvo[0] / alvo[1], 1.0, alvo[2] / alvo[1])
d_r = ImageEnhance.Contrast(d_g).enhance(fatores[0])
d_b = ImageEnhance.Contrast(d_g).enhance(fatores[2])

canais = [
    soma_ou_subtrai(d_r, alvo[0] - 128),
    soma_ou_subtrai(d_g, alvo[1] - 128),
    soma_ou_subtrai(d_b, alvo[2] - 128),
]
for i, canal in enumerate(canais):
    canais[i] = acertar_media(canal, alvo[i])

Image.merge("RGB", tuple(canais)).save(SAIDA, optimize=True)

img = Image.open(SAIDA)
print("ground_albedo_1.png", img.size, img.mode,
      "mean", [round(v, 2) for v in ImageStat.Stat(img).mean],
      "std", [round(v, 2) for v in ImageStat.Stat(img).stddev])
print("alvo (piso atual)", [round(v, 2) for v in alvo])
