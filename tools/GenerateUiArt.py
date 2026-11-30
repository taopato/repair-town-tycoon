"""Renders Repair Town's v24 UI art (icons and button skins) into game/Assets/_Game/Resources/UI.
Chunky mobile-game style: dark outline, vertical gradients, glossy highlight, soft drop shadow.
Run: python tools/GenerateUiArt.py   (needs Pillow)"""
import math, os
from PIL import Image, ImageDraw, ImageFilter, ImageChops

S = 4                      # supersampling
N = 192                    # output icon size
W = N * S
OUT = os.path.join(os.path.dirname(__file__), '..', 'game', 'Assets', '_Game', 'Resources', 'UI')
OUTLINE = (40, 28, 52, 255)

def hexc(h, a=255):
    h = h.lstrip('#'); return tuple(int(h[i:i+2], 16) for i in (0, 2, 4)) + (a,)

def mask():
    return Image.new('L', (W, W), 0)

def p(v):  # 0..1 (of 192) -> px
    return v * W

def ellipse(cx, cy, rx, ry, m=None):
    m = m or mask(); ImageDraw.Draw(m).ellipse([p(cx - rx), p(cy - ry), p(cx + rx), p(cy + ry)], fill=255); return m

def rrect(x0, y0, x1, y1, r, m=None):
    m = m or mask(); ImageDraw.Draw(m).rounded_rectangle([p(x0), p(y0), p(x1), p(y1)], radius=p(r), fill=255); return m

def poly(points, m=None):
    m = m or mask(); ImageDraw.Draw(m).polygon([(p(x), p(y)) for x, y in points], fill=255); return m

def line(points, width, m=None):
    m = m or mask(); d = ImageDraw.Draw(m)
    d.line([(p(x), p(y)) for x, y in points], fill=255, width=int(p(width)), joint='curve')
    for x, y in (points[0], points[-1]):
        d.ellipse([p(x) - p(width) / 2, p(y) - p(width) / 2, p(x) + p(width) / 2, p(y) + p(width) / 2], fill=255)
    return m

def union(*ms):
    out = mask()
    for m in ms: out = ImageChops.lighter(out, m)
    return out

def sub(a, b):
    return ImageChops.subtract(a, b)

def gradient(top, bottom, m):
    box = m.getbbox() or (0, 0, W, W)
    g = Image.new('RGBA', (W, W))
    h = max(1, box[3] - box[1])
    col = Image.new('RGBA', (1, W))
    for y in range(W):
        t = min(1, max(0, (y - box[1]) / h))
        col.putpixel((0, y), tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,))
    g = col.resize((W, W))
    out = Image.new('RGBA', (W, W), (0, 0, 0, 0)); out.paste(g, (0, 0), m); return out

def dilate(m, r):
    return m.filter(ImageFilter.MaxFilter(int(r) * 2 + 1)) if r < 40 else m.filter(ImageFilter.GaussianBlur(r / 2)).point(lambda v: 255 if v > 8 else 0)

def render(parts, outline=0.045, gloss=True, shadow=True):
    """parts: list of (mask, top, bottom[, gloss_bool])."""
    sil = union(*[pt[0] for pt in parts])
    ow = int(p(outline))
    out_m = sil
    for _ in range(3): out_m = out_m.filter(ImageFilter.MaxFilter(min(ow // 3 * 2 + 1, 255) | 1))
    img = Image.new('RGBA', (W, W), (0, 0, 0, 0))
    if shadow:
        sh = out_m.filter(ImageFilter.GaussianBlur(p(0.02)))
        sh_img = Image.new('RGBA', (W, W), (20, 10, 30, 0)); sh_img.putalpha(sh.point(lambda v: int(v * 0.35)))
        img.alpha_composite(sh_img, (0, int(p(0.035))))
    o = Image.new('RGBA', (W, W), OUTLINE); o.putalpha(out_m); img.alpha_composite(o)
    for pt in parts:
        m, top, bottom = pt[0], pt[1], pt[2]
        img.alpha_composite(gradient(top, bottom, m))
        # thin inner dark edge between parts
        edge = sub(m, m.filter(ImageFilter.MinFilter(int(p(0.012)) | 1)))
        e = Image.new('RGBA', (W, W), OUTLINE[:3] + (0,)); e.putalpha(edge.point(lambda v: int(v * 0.55))); img.alpha_composite(e)
        if gloss and (len(pt) < 4 or pt[3]):
            box = m.getbbox()
            if box:
                hl = m.filter(ImageFilter.MinFilter(int(p(0.03)) | 1))
                cut = mask(); ImageDraw.Draw(cut).rectangle([0, 0, W, box[1] + (box[3] - box[1]) * 0.42], fill=255)
                hl = ImageChops.multiply(hl, cut).filter(ImageFilter.GaussianBlur(p(0.006)))
                g = Image.new('RGBA', (W, W), (255, 255, 255, 0)); g.putalpha(hl.point(lambda v: int(v * 0.32))); img.alpha_composite(g)
    return img.resize((N, N), Image.LANCZOS)

def save(img, name):
    os.makedirs(os.path.join(OUT, 'Icons'), exist_ok=True)
    img.save(os.path.join(OUT, 'Icons', name + '.png'))

def star(cx, cy, r, inner=0.45, n=5, rot=-90):
    pts = []
    for i in range(n * 2):
        a = math.radians(rot + i * 180 / n); rr = r if i % 2 == 0 else r * inner
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    return pts

GOLD = (hexc('#ffe27a'), hexc('#f0a51c'))
GOLD_D = (hexc('#f7c443'), hexc('#c97a10'))

# ---------------- icons ----------------
def coin():
    return render([(ellipse(.5, .5, .40, .40), *GOLD_D), (ellipse(.5, .5, .31, .31), *GOLD), (poly(star(.5, .51, .2)), hexc('#fff3b8'), hexc('#f4b52c'), False)])

def gem():
    top = poly([(.22, .38), (.34, .2), (.66, .2), (.78, .38)])
    body = poly([(.22, .38), (.78, .38), (.5, .84)])
    face = poly([(.36, .38), (.64, .38), (.5, .8)])
    crown = poly([(.36, .38), (.43, .2), (.57, .2), (.64, .38)])
    return render([(top, hexc('#9ef0ff'), hexc('#3fb6f0')), (body, hexc('#3fb0f5'), hexc('#1d62d6')), (face, hexc('#71d3ff'), hexc('#2f86e8'), False), (crown, hexc('#d6fbff'), hexc('#7fd8ff'), False)])

def city():
    walls = rrect(.2, .44, .66, .84, .03)
    roof = poly([(.13, .48), (.43, .16), (.73, .48)])
    door = rrect(.37, .6, .5, .84, .03)
    tower = rrect(.6, .3, .84, .84, .03)
    tower_roof = poly([(.56, .33), (.72, .14), (.88, .33)])
    win = union(rrect(.66, .42, .78, .53, .02), rrect(.66, .6, .78, .71, .02))
    return render([(tower, hexc('#ffe1b0'), hexc('#e8b47a')), (tower_roof, hexc('#7fb6ff'), hexc('#2f6fd6')),
                   (walls, hexc('#fff3dc'), hexc('#efc995')), (roof, hexc('#ff8a6b'), hexc('#d63c2f')),
                   (door, hexc('#a96a3d'), hexc('#6e3f22'), False), (win, hexc('#bdf3ff'), hexc('#57b8e6'), False)])

def goals():
    rings = [(ellipse(.46, .54, .34, .34), hexc('#ff6b6b'), hexc('#d02b3a')), (ellipse(.46, .54, .25, .25), hexc('#ffffff'), hexc('#e8e2dc')),
             (ellipse(.46, .54, .16, .16), hexc('#ff6b6b'), hexc('#d02b3a')), (ellipse(.46, .54, .07, .07), hexc('#ffffff'), hexc('#e8e2dc'), False)]
    arrow = line([(.47, .53), (.8, .2)], .06)
    fl = poly([(.74, .16), (.9, .1), (.84, .26)])
    return render(rings + [(arrow, hexc('#9b6b3d'), hexc('#6b4424'), False), (fl, hexc('#7ee08a'), hexc('#2fa64a'))])

def gift():
    box = rrect(.18, .44, .82, .86, .04)
    lid = rrect(.13, .32, .87, .48, .04)
    band = union(rrect(.44, .32, .56, .86, .0))
    bow = union(ellipse(.38, .25, .13, .09), ellipse(.62, .25, .13, .09))
    return render([(box, hexc('#c58cff'), hexc('#7c3fd6')), (lid, hexc('#d9adff'), hexc('#9254e8')), (band, hexc('#ffe27a'), hexc('#e8a21c'), False), (bow, hexc('#ffe27a'), hexc('#e8a21c'))])

def trophy():
    cup = poly([(.24, .18), (.76, .18), (.7, .46), (.6, .56), (.4, .56), (.3, .46)])
    cup = union(cup, ellipse(.5, .44, .22, .14))
    handles = union(line([(.26, .26), (.14, .3), (.2, .44), (.32, .46)], .06), line([(.74, .26), (.86, .3), (.8, .44), (.68, .46)], .06))
    stem = rrect(.44, .54, .56, .7, .01)
    base = rrect(.28, .7, .72, .86, .04)
    plate = rrect(.38, .74, .62, .81, .02)
    return render([(handles, *GOLD_D, False), (stem, *GOLD_D), (cup, *GOLD), (base, hexc('#a0623a'), hexc('#6b3d1f')), (plate, *GOLD, False),
                   (poly(star(.5, .34, .1)), hexc('#fff6c8'), hexc('#f6c440'), False)])

def wrench(color=('#e9eef5', '#9aa6b8')):
    handle = line([(.3, .72), (.64, .38)], .14)
    head = ellipse(.68, .32, .17, .17)
    jaw = poly([(.66, .14), (.86, .16), (.86, .3), (.72, .3)])
    head = sub(head, jaw)
    grip = line([(.24, .78), (.4, .62)], .16)
    return [(handle, hexc(color[0]), hexc(color[1])), (head, hexc(color[0]), hexc(color[1])), (grip, hexc('#ff8a5c'), hexc('#d6452c'))]

def manage():
    gear = gear_mask(.36, .62, .24, .17, 8)
    hole = ellipse(.36, .62, .08, .08)
    return render([(sub(gear, hole), hexc('#ffd36b'), hexc('#e09018'))] + wrench())

def gear_mask(cx, cy, r, inner, teeth):
    pts = []
    for i in range(teeth * 4):
        a = math.radians(i * 360 / (teeth * 4) + 8)
        rr = r if (i % 4) in (0, 1) else inner
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    return union(poly(pts), ellipse(cx, cy, inner * 1.02, inner * 1.02))

def settings():
    g = gear_mask(.5, .5, .38, .29, 9)
    return render([(sub(g, ellipse(.5, .5, .12, .12)), hexc('#c9d6e6'), hexc('#7d8ea8')), (sub(ellipse(.5, .5, .2, .2), ellipse(.5, .5, .12, .12)), hexc('#9fb2cc'), hexc('#5a6b85'), False)])

def hardhat():
    dome = union(ellipse(.5, .58, .3, .3))
    cut = mask(); ImageDraw.Draw(cut).rectangle([0, p(.6), W, W], fill=255)
    dome = sub(dome, cut)
    brim = rrect(.12, .56, .88, .68, .05)
    ridge = rrect(.45, .26, .55, .58, .03)
    face = ellipse(.5, .8, .2, .14)
    return render([(face, hexc('#ffd2a8'), hexc('#e7a777')), (dome, hexc('#ffe25c'), hexc('#f0a414')), (ridge, hexc('#fff1a0'), hexc('#f3b52a'), False), (brim, hexc('#ffd447'), hexc('#d9890c'))])

def toolbox():
    box = rrect(.12, .4, .88, .84, .05)
    lid = rrect(.1, .36, .9, .5, .04)
    handle = sub(rrect(.34, .2, .66, .4, .06), rrect(.41, .27, .59, .4, .03))
    latch = rrect(.44, .46, .56, .56, .02)
    return render([(handle, hexc('#cfd6e0'), hexc('#7d8797')), (box, hexc('#ff7a5c'), hexc('#cc2f2a')), (lid, hexc('#ff9677'), hexc('#e04a36')), (latch, *GOLD, False)])

def stopwatch():
    body = ellipse(.5, .56, .33, .33)
    face = ellipse(.5, .56, .25, .25)
    crown = rrect(.43, .12, .57, .24, .03)
    bolt = poly([(.54, .34), (.38, .6), (.5, .6), (.44, .8), (.64, .5), (.52, .5)])
    return render([(crown, hexc('#cfd6e0'), hexc('#7d8797')), (body, hexc('#5ee0d0'), hexc('#139a8e')), (face, hexc('#ffffff'), hexc('#dfe8ef'), False), (bolt, *GOLD, False)])

def people():
    b1 = ellipse(.34, .78, .22, .2); h1 = ellipse(.34, .44, .13, .13)
    b2 = ellipse(.66, .78, .22, .2); h2 = ellipse(.66, .44, .13, .13)
    cut = mask(); ImageDraw.Draw(cut).rectangle([0, p(.86), W, W], fill=255)
    return render([(sub(b2, cut), hexc('#7fb6ff'), hexc('#2f6fd6')), (h2, hexc('#ffd2a8'), hexc('#e7a777')), (sub(b1, cut), hexc('#ff9a7a'), hexc('#d6452c')), (h1, hexc('#ffd2a8'), hexc('#e7a777'))])

def storefront():
    body = rrect(.16, .42, .84, .86, .03)
    awning = poly([(.1, .44), (.18, .2), (.82, .2), (.9, .44)])
    stripes = mask()
    for i in range(4):
        x = .18 + i * .16
        poly([(x - .03, .44), (x, .2), (x + .08, .2), (x + .05, .44)], stripes)
    stripes = ImageChops.multiply(stripes, awning)
    door = rrect(.56, .56, .74, .86, .03)
    win = rrect(.24, .54, .5, .72, .03)
    return render([(body, hexc('#fff3dc'), hexc('#efc995')), (awning, hexc('#ff8a6b'), hexc('#d63c2f')), (stripes, hexc('#ffffff'), hexc('#f1e6da'), False), (door, hexc('#7fb6ff'), hexc('#2f6fd6'), False), (win, hexc('#bdf3ff'), hexc('#57b8e6'), False)])

def roller():
    roll = rrect(.14, .16, .74, .38, .08)
    nap = rrect(.18, .2, .7, .34, .06)
    arm = line([(.74, .27), (.86, .27), (.86, .5), (.52, .54), (.52, .62)], .05)
    handle = rrect(.45, .6, .59, .88, .05)
    drip = union(ellipse(.3, .44, .04, .05), ellipse(.44, .46, .035, .06))
    return render([(arm, hexc('#cfd6e0'), hexc('#7d8797'), False), (roll, hexc('#ff9ad5'), hexc('#d6449a')), (nap, hexc('#ffc4e6'), hexc('#ee6db6'), False), (handle, hexc('#ffe27a'), hexc('#e09018')), (drip, hexc('#ff9ad5'), hexc('#d6449a'), False)])

def moon():
    m = sub(ellipse(.46, .52, .32, .32), ellipse(.62, .4, .28, .28))
    return render([(m, hexc('#ffe9a0'), hexc('#f2b632')), (poly(star(.74, .7, .1)), hexc('#fff6c8'), hexc('#f6c440')), (poly(star(.8, .3, .06)), hexc('#fff6c8'), hexc('#f6c440'), False)])

def register():
    body = rrect(.12, .46, .88, .86, .05)
    screen = rrect(.22, .16, .62, .42, .04)
    disp = rrect(.27, .21, .57, .35, .02)
    drawer = rrect(.2, .72, .8, .8, .02)
    keys = mask()
    for r in range(2):
        for c in range(4): rrect(.2 + c * .16, .52 + r * .09, .3 + c * .16, .58 + r * .09, .015, keys)
    return render([(screen, hexc('#7d8ea8'), hexc('#4a5a73')), (disp, hexc('#a6ffb5'), hexc('#36c46b'), False), (body, hexc('#5ee0a0'), hexc('#16935a')), (keys, hexc('#ffffff'), hexc('#d8e6df'), False), (drawer, *GOLD, False)])

def hourglass():
    frame = union(rrect(.2, .1, .8, .2, .04), rrect(.2, .8, .8, .9, .04))
    glass = poly([(.28, .2), (.72, .2), (.54, .5), (.72, .8), (.28, .8), (.46, .5)])
    sand = union(poly([(.36, .28), (.64, .28), (.52, .46), (.48, .46)]), poly([(.5, .6), (.66, .78), (.34, .78)]))
    return render([(glass, hexc('#e9fbff'), hexc('#a9dcef')), (sand, *GOLD, False), (frame, hexc('#b98053'), hexc('#7a4a27'))])

def play():
    tv = rrect(.1, .2, .9, .78, .1)
    scr = rrect(.17, .27, .83, .7, .07)
    tri = poly([(.42, .36), (.42, .62), (.64, .49)])
    legs = union(line([(.3, .78), (.24, .88)], .05), line([(.7, .78), (.76, .88)], .05))
    return render([(legs, hexc('#7d8ea8'), hexc('#4a5a73'), False), (tv, hexc('#ff8a6b'), hexc('#d63c2f')), (scr, hexc('#5a6b85'), hexc('#2b3850'), False), (tri, hexc('#ffffff'), hexc('#dfe8ef'), False)])

def gamepad():
    body = union(rrect(.12, .34, .88, .7, .17), ellipse(.27, .66, .14, .14), ellipse(.73, .66, .14, .14))
    cross = union(rrect(.22, .47, .38, .53, .01), rrect(.27, .42, .33, .58, .01))
    btns = union(ellipse(.66, .45, .045, .045), ellipse(.74, .53, .045, .045))
    return render([(body, hexc('#9a8cff'), hexc('#5b45d6')), (cross, hexc('#ffffff'), hexc('#dfe8ef'), False), (btns, hexc('#ffe27a'), hexc('#f0a51c'), False)])

def calendar():
    page = rrect(.14, .2, .86, .86, .07)
    head = rrect(.14, .2, .86, .4, .07)
    rings = union(rrect(.3, .12, .38, .28, .03), rrect(.62, .12, .7, .28, .03))
    check = line([(.36, .62), (.46, .72), (.66, .5)], .07)
    return render([(page, hexc('#ffffff'), hexc('#e3e8ee')), (head, hexc('#ff6b6b'), hexc('#d02b3a')), (rings, hexc('#cfd6e0'), hexc('#7d8797'), False), (check, hexc('#7ee08a'), hexc('#2fa64a'), False)])

def check():
    return render([(ellipse(.5, .5, .38, .38), hexc('#8ef0a0'), hexc('#25a24a')), (line([(.32, .52), (.45, .65), (.7, .38)], .09), hexc('#ffffff'), hexc('#e8f5ec'), False)])

def starI():
    return render([(poly(star(.5, .53, .4, .48)), hexc('#fff08a'), hexc('#f0a51c'))])

def camera():
    body = rrect(.1, .3, .9, .8, .08)
    top = rrect(.32, .2, .6, .34, .04)
    lens = ellipse(.5, .55, .19, .19)
    glass = ellipse(.5, .55, .12, .12)
    return render([(top, hexc('#5a6b85'), hexc('#2b3850')), (body, hexc('#7fb6ff'), hexc('#2f6fd6')), (lens, hexc('#5a6b85'), hexc('#2b3850'), False), (glass, hexc('#bdf3ff'), hexc('#3f8fd6'))])

def sun():
    rays = mask()
    for i in range(12):
        a = math.radians(i * 30)
        poly([(.5 + math.cos(a - .14) * .25, .5 + math.sin(a - .14) * .25), (.5 + math.cos(a) * .44, .5 + math.sin(a) * .44), (.5 + math.cos(a + .14) * .25, .5 + math.sin(a + .14) * .25)], rays)
    return render([(rays, hexc('#ffd36b'), hexc('#f08a18'), False), (ellipse(.5, .5, .25, .25), hexc('#fff08a'), hexc('#f6b52a'))])

def noads():
    t = play()
    ring = sub(ellipse(.5, .5, .44, .44), ellipse(.5, .5, .35, .35))
    slash = line([(.22, .78), (.78, .22)], .08)
    r = render([(union(ring, ImageChops.multiply(slash, ellipse(.5, .5, .4, .4))), hexc('#ff6b6b'), hexc('#d02b3a'))], shadow=False)
    t.alpha_composite(r); return t

def chest():
    body = rrect(.12, .44, .88, .86, .05)
    lid = union(rrect(.12, .3, .88, .48, .04), ellipse(.5, .34, .38, .13))
    bands = union(rrect(.22, .3, .3, .86, .0), rrect(.7, .3, .78, .86, .0))
    lock = rrect(.43, .44, .57, .6, .03)
    return render([(body, hexc('#c98a4f'), hexc('#8a5226')), (lid, hexc('#dfa264'), hexc('#a8652f')), (bands, *GOLD_D, False), (lock, *GOLD, False)])

ICONS = dict(coin=coin, gem=gem, city=city, goals=goals, gift=gift, trophy=trophy, manage=manage, settings=settings, hardhat=hardhat,
             toolbox=toolbox, stopwatch=stopwatch, people=people, storefront=storefront, roller=roller, moon=moon, register=register,
             hourglass=hourglass, play=play, gamepad=gamepad, calendar=calendar, check=check, star=starI, camera=camera, sun=sun,
             noads=noads, chest=chest, wrench=lambda: render(wrench()))

# ---------------- skins (white, tinted in Unity) ----------------
def skin_button():
    n = 128 * S
    img = Image.new('RGBA', (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    r = 44 * S
    d.rounded_rectangle([0, 10 * S, n - 1, n - 1], radius=r, fill=(150, 150, 150, 255))      # lip
    body = Image.new('L', (n, n), 0); ImageDraw.Draw(body).rounded_rectangle([0, 0, n - 1, n - 14 * S], radius=r, fill=255)
    grad = Image.new('RGBA', (1, n))
    for y in range(n): v = int(255 - 30 * y / n); grad.putpixel((0, y), (v, v, v, 255))
    img.paste(grad.resize((n, n)), (0, 0), body)
    gl = Image.new('L', (n, n), 0); ImageDraw.Draw(gl).rounded_rectangle([10 * S, 7 * S, n - 10 * S, n * 0.42], radius=r * 0.7, fill=70)
    gl = gl.filter(ImageFilter.GaussianBlur(2 * S)); w = Image.new('RGBA', (n, n), (255, 255, 255, 0)); w.putalpha(gl); img.alpha_composite(w)
    return img.resize((128, 128), Image.LANCZOS)

def skin_tile():
    n = 128 * S
    img = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    m = Image.new('L', (n, n), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, n - 1, n - 1], radius=34 * S, fill=255)
    grad = Image.new('RGBA', (1, n))
    for y in range(n): v = int(255 - 38 * y / n); grad.putpixel((0, y), (v, v, v, 255))
    img.paste(grad.resize((n, n)), (0, 0), m)
    inner = Image.new('L', (n, n), 0); ImageDraw.Draw(inner).rounded_rectangle([5 * S, 5 * S, n - 5 * S, n - 5 * S], radius=29 * S, outline=90, width=3 * S)
    w = Image.new('RGBA', (n, n), (255, 255, 255, 0)); w.putalpha(inner); img.alpha_composite(w)
    return img.resize((128, 128), Image.LANCZOS)

def skin_pill():
    n = 128 * S
    img = Image.new('RGBA', (n, n), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, n - 1, n - 1], radius=n // 2 - 1, fill=(255, 255, 255, 255))
    inner = Image.new('L', (n, n), 0); ImageDraw.Draw(inner).rounded_rectangle([6 * S, 6 * S, n - 6 * S, n - 6 * S], radius=n // 2 - 6 * S, fill=255)
    dark = Image.new('RGBA', (n, n), (200, 200, 200, 255)); img.paste(dark, (0, 0), inner)
    return img.resize((128, 128), Image.LANCZOS)

if __name__ == '__main__':
    for name, fn in ICONS.items():
        save(fn(), name); print('icon', name)
    os.makedirs(os.path.join(OUT, 'Skins'), exist_ok=True)
    skin_button().save(os.path.join(OUT, 'Skins', 'button.png'))
    skin_tile().save(os.path.join(OUT, 'Skins', 'tile.png'))
    skin_pill().save(os.path.join(OUT, 'Skins', 'pill.png'))
    print('skins done')
