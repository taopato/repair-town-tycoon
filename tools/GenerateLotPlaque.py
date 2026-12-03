"""Bake the construction-lot sign face as a transparent art asset."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
import math


WIDTH, HEIGHT = 960, 296
SCALE = 2
image = Image.new("RGBA", (WIDTH * SCALE, HEIGHT * SCALE), (0, 0, 0, 0))
draw = ImageDraw.Draw(image)


def rounded(box, radius, fill, outline=None, width=1):
    draw.rounded_rectangle(tuple(v * SCALE for v in box), radius * SCALE,
                           fill=fill, outline=outline, width=width * SCALE)


# The silhouette has a restrained shadow and brass mounting points; all detail
# is authored here, so the player does not build a texture at startup.
rounded((16, 16, 954, 292), 42, (32, 47, 45, 55))
rounded((7, 5, 945, 278), 35, (68, 47, 32, 255))
for y in range(13, 273, 5):
    strength = 8 + int(4 * math.sin(y * 0.16))
    draw.line((36 * SCALE, y * SCALE, 918 * SCALE, y * SCALE),
              fill=(119, 78, 45, strength), width=3 * SCALE)
rounded((20, 16, 932, 266), 30, (109, 75, 47, 255), (221, 171, 91, 255), 5)
rounded((39, 32, 913, 248), 23, (247, 231, 197, 255), (71, 91, 81, 255), 5)
rounded((49, 42, 903, 238), 17, (255, 246, 220, 255), (204, 166, 103, 255), 2)
draw.rounded_rectangle((75 * SCALE, 157 * SCALE, 877 * SCALE, 169 * SCALE),
                       radius=5 * SCALE, fill=(202, 166, 112, 255))
for x in (31, 921):
    for y in (28, 255):
        r = 8 * SCALE
        draw.ellipse((x*SCALE-r, y*SCALE-r, x*SCALE+r, y*SCALE+r),
                     fill=(202, 153, 76, 255), outline=(255, 224, 157, 255), width=2*SCALE)
image = image.resize((WIDTH, HEIGHT), Image.Resampling.LANCZOS)
dest = Path(__file__).resolve().parents[1] / "game/Assets/_Game/Resources/SignArt/LotPlaque.png"
dest.parent.mkdir(parents=True, exist_ok=True)
image.save(dest)
print(dest)
