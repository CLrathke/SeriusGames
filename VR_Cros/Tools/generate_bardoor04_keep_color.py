"""Gera o albedo BarnDoor_04 com a cor que ja estamos usando nas portas.

O desenho/paineis vem de BarnDoor_04_Base_color.png. A cor media e ajustada
para a do albedo atual das portas (BarnDoor_01_Base_color.png), para que a
textura mude mas o tom de madeira continue o mesmo.
"""
from PIL import Image, ImageStat
from pathlib import Path
import math

BASE = Path("/Users/christianlang/VR_Cros/Assets")
PACK = BASE / "BarnDoorAssetPack/Textures/Door_Textures"
ORIGEM = PACK / "BarnDoor_04/BarnDoor_04_Base_color.png"
REFERENCIA = PACK / "BarnDoor_01/BarnDoor_01_Base_color.png"
SAIDA = BASE / "VR_Cross/Textures/Porta_BarnDoor04_CorAtual.png"
TAM = 1024


def acertar_media(canal, alvo):
    """Ajusta a media exata sem mudar o relevo (soma 1 em poucos pixels)."""
    diff = alvo - ImageStat.Stat(canal).mean[0]
    inteiro = math.floor(diff)
    frac = diff - inteiro
    if inteiro:
        canal = canal.point(lambda p: max(0, min(255, p + inteiro)))
    if frac > 0.001:
        w, h = canal.size
        n = round(frac * w * h)
        mascara = Image.new("L", canal.size, 0)
        px = mascara.load()
        for i in range(n):
            p = i * (w * h) // n
            px[p % w, p // h] = 1
        canal = Image.frombytes("L", canal.size, bytes(
            min(255, a + b) for a, b in zip(canal.tobytes(), mascara.tobytes())))
    return canal


ref = Image.open(REFERENCIA).convert("RGB")
st_ref = ImageStat.Stat(ref)
alvo = st_ref.mean

src = Image.open(ORIGEM).convert("RGB").resize((TAM, TAM), Image.Resampling.LANCZOS)
lum = src.convert("L")
st = ImageStat.Stat(lum)

# Mapeia o relevo do BarnDoor_04 para a media de cada canal do albedo atual.
# Usa fatores diferentes abaixo/acima da media para nao recortar os escuros.
min_l, max_l = lum.getextrema()
media_l = st.mean[0]
canais = []
for i in range(3):
    f_neg = min(st_ref.stddev[i] / st.stddev[0], alvo[i] / (media_l - min_l))
    f_pos = min(f_neg * 2.0, (255 - alvo[i]) / max(1, max_l - media_l))
    canal = lum.point(lambda v, i=i, fn=f_neg, fp=f_pos: max(0, min(255,
        round(alvo[i] + (v - media_l) * (fn if v <= media_l else fp)))))
    canais.append(acertar_media(canal, alvo[i]))

Image.merge("RGB", tuple(canais)).save(SAIDA, optimize=True)

img = Image.open(SAIDA)
st_out = ImageStat.Stat(img)
print("Porta_BarnDoor04_CorAtual.png", img.size, img.mode,
      "mean", [round(v, 2) for v in st_out.mean],
      "std", [round(v, 2) for v in st_out.stddev])
print("cor atual (BarnDoor_01)", [round(v, 2) for v in alvo],
      "std", [round(v, 2) for v in st_ref.stddev])
