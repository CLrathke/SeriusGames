"""Gera um set PBR de resina verde epoxi continuo para o piso do corredor.

A cor base original e preservada (Piso_Verde_BaseColor.png). Sao acrescentados
marmoreado suave, microgranulados e variacao de brilho, tipicos de resina.
O repeat continua 1x1: uma unica textura cobre todo o piso.
"""
from PIL import Image, ImageChops, ImageEnhance, ImageDraw, ImageFilter
import random

BASE = "/Users/christianlang/VR_Cros/Assets/VR_Cross/Textures/"
ORIGINAL = BASE + "Piso_Verde_BaseColor.png"
W, H = 1024, 2048
random.seed(4007)


def noise(size, sigma, blur):
    img = Image.effect_noise(size, sigma)
    return img.filter(ImageFilter.GaussianBlur(blur)) if blur else img


def shift(img, delta):
    """Soma um valor escalar a uma imagem L sem estourar os extremos."""
    if delta > 0:
        return ImageChops.add(img, Image.new("L", img.size, 0), 1, int(delta))
    if delta < 0:
        return ImageChops.subtract(img, Image.new("L", img.size, int(-delta)))
    return img


def center128(img):
    mean = sum(img.getdata()) / (img.width * img.height)
    return shift(img, 128 - mean)


def as_rgb(img):
    return Image.merge("RGB", (img, img, img))


# --- base: a textura original, preservada e ampliada ---
base = Image.open(ORIGINAL).convert("RGB").resize((W, H), Image.Resampling.BICUBIC)

# --- marmoreado de resina (baixa + media + alta frequencia) ---
n_low = noise((W, H), 45, 90)
n_mid = noise((W, H), 32, 18)
n_fine = noise((W, H), 20, 3)
mottle = Image.blend(Image.blend(n_low, n_mid, 0.42), n_fine, 0.18)
mottle = ImageEnhance.Contrast(center128(mottle)).enhance(0.30)
base = ImageChops.add(base, as_rgb(mottle), 1, -128)

# --- microgranulado (pequenas inclusoes na resina) ---
specks = Image.new("L", (W, H), 0)
draw = ImageDraw.Draw(specks)
for _ in range(9000):
    x = random.randrange(W)
    y = random.randrange(H)
    r = random.choice((1, 1, 2))
    v = random.choice((90, 110, 130, 160))
    draw.ellipse((x, y, x + r, y + r), fill=v)
specks = specks.filter(ImageFilter.GaussianBlur(0.8))
specks = ImageEnhance.Contrast(specks).enhance(0.22)
base = ImageChops.add(base, as_rgb(specks), 1, 0)
base.save(BASE + "Resina_Verde_BaseColor.png", optimize=True)

# --- normal map suave: resina e lisa, com ondulacoes discretas ---
height = Image.blend(noise((W, H), 24, 1.2), noise((W, H), 16, 0), 0.65)
dx = ImageChops.subtract(ImageChops.offset(height, 1, 0),
                         ImageChops.offset(height, -1, 0), 3.0, 128)
dy = ImageChops.subtract(ImageChops.offset(height, 0, 1),
                         ImageChops.offset(height, 0, -1), 3.0, 128)
normal = Image.merge("RGB", (dx, dy, Image.new("L", (W, H), 252)))
normal.save(BASE + "Resina_Verde_Normal.png", optimize=True)

# --- mascara URP: metalico 0, suavidade variavel (brilho de resina) ---
smooth = center128(Image.blend(noise((W, H), 30, 12), noise((W, H), 22, 2), 0.45))
smooth = shift(ImageEnhance.Contrast(smooth).enhance(1.6), 22)
mask = Image.merge("RGBA", (
    Image.new("L", (W, H), 0),
    Image.new("L", (W, H), 255),
    Image.new("L", (W, H), 0),
    smooth,
))
mask.save(BASE + "Resina_Verde_Mask.png", optimize=True)

for name in ("Resina_Verde_BaseColor.png", "Resina_Verde_Normal.png", "Resina_Verde_Mask.png"):
    img = Image.open(BASE + name)
    print(name, img.size, img.mode)
