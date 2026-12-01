"""Author the original angry customer emote as a PNG asset, not a runtime texture."""
from pathlib import Path
from PIL import Image, ImageDraw

out = Path(__file__).resolve().parents[1] / "game/Assets/_Game/Resources/Emotes/urgent_angry.png"
scale = 4
im = Image.new("RGBA", (128 * scale, 128 * scale), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
S = lambda box: tuple(int(v * scale) for v in box)
d.ellipse(S((8, 8, 120, 120)), fill="#F4C594", outline="#232D3C", width=7 * scale)
d.ellipse(S((15, 15, 113, 113)), fill="#F5745F")
d.line(S((33, 46, 53, 55)), fill="#232D3C", width=7 * scale)
d.line(S((95, 46, 75, 55)), fill="#232D3C", width=7 * scale)
d.ellipse(S((41, 59, 51, 70)), fill="#232D3C")
d.ellipse(S((77, 59, 87, 70)), fill="#232D3C")
d.arc(S((41, 76, 87, 117)), 190, 350, fill="#232D3C", width=6 * scale)
im.resize((128, 128), Image.Resampling.LANCZOS).save(out)
print(out)
