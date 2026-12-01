"""Author small original OBJ assets for the Usta action guide (run once before Unity import)."""
from pathlib import Path
from math import cos, sin, pi

OUT = Path(__file__).resolve().parents[1] / "game/Assets/_Game/Resources/GuideArt"
OUT.mkdir(parents=True, exist_ok=True)


def rounded_square(half=0.62, radius=0.17, steps=5):
    points = []
    for cx, cy, start in ((half-radius, half-radius, 0),
                          (-half+radius, half-radius, 90),
                          (-half+radius, -half+radius, 180),
                          (half-radius, -half+radius, 270)):
        for i in range(steps + 1):
            a = (start + i * 90 / steps) * pi / 180
            points.append((cx + radius*cos(a), cy + radius*sin(a)))
    return points


def write_prism(name, points, depth, floor=False):
    """A small extruded polygon; source geometry is stored in OBJ, never built in game."""
    n = len(points)
    vertices = []
    for side in range(2):
        for x, y in points:
            vertices.append((x, depth if side == 0 else 0, y) if floor
                            else (x, y, -depth if side == 0 else 0))
    vertices += [(0, depth, 0) if floor else (0, 0, -depth),
                 (0, 0, 0)]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        if floor:
            faces.append((2*n+1, j+1, i+1))
            faces.append((2*n+2, n+i+1, n+j+1))
        else:
            faces.append((2*n+1, i+1, j+1))
            faces.append((2*n+2, n+j+1, n+i+1))
        faces.append((i+1, n+i+1, n+j+1))
        faces.append((i+1, n+j+1, j+1))
    if not floor:
        # The isometric camera sees both sides as it pans around the room.
        faces += [tuple(reversed(face)) for face in faces]
    path = OUT / f"{name}.obj"
    with path.open("w", encoding="ascii", newline="\n") as f:
        f.write(f"o {name}\n")
        for x, y, z in vertices:
            f.write(f"v {x:.6f} {y:.6f} {z:.6f}\n")
        for face in faces:
            f.write("f " + " ".join(str(v) for v in face) + "\n")


arrow = [(-0.24, 0.55), (0.24, 0.55), (0.24, -0.05),
         (0.47, -0.05), (0, -0.62), (-0.47, -0.05), (-0.24, -0.05)]
write_prism("GuideArrowRim", [(x*1.14, y*1.14) for x, y in arrow], 0.16)
write_prism("GuideArrowFace", arrow, 0.08)
write_prism("GuidePadRim", rounded_square(), 0.035, floor=True)
write_prism("GuidePadFace", rounded_square(0.52, 0.14), 0.045, floor=True)
write_prism("GuideBox", [(-.25,-.22),(.25,-.22),(.25,.22),(-.25,.22)], .055, floor=True)
write_prism("GuideCoin", [(cos(2*pi*i/16)*.27, sin(2*pi*i/16)*.27) for i in range(16)], .055, floor=True)
write_prism("GuideTool", [(-.30,-.18),(-.18,-.30),(.20,.08),(.29,.04),(.33,.20),(.20,.32),(.05,.26),(.03,.17)], .055, floor=True)
write_prism("UrgentClockRim", [(cos(2*pi*i/24)*.58, sin(2*pi*i/24)*.58) for i in range(24)], .08)
write_prism("UrgentClockFace", [(cos(2*pi*i/24)*.47, sin(2*pi*i/24)*.47) for i in range(24)], .07)
write_prism("UrgentClockNeedle", [(-.045,-.01),(.045,-.01),(.045,.42),(-.045,.42)], .04)

# Dashed four-sided border for walk-to-buy areas, authored as an OBJ asset.
vertices, faces = [], []
for side in range(4):
    for dash in range(4):
        start = -0.55 + dash * 0.28
        end = start + 0.18
        if side == 0: rect = [(start, -.58), (end, -.58), (end, -.53), (start, -.53)]
        elif side == 1: rect = [(start, .53), (end, .53), (end, .58), (start, .58)]
        elif side == 2: rect = [(-.58, start), (-.53, start), (-.53, end), (-.58, end)]
        else: rect = [(.53, start), (.58, start), (.58, end), (.53, end)]
        offset = len(vertices)
        vertices += [(x, .005, z) for x, z in rect]
        faces.append((offset+1, offset+2, offset+3))
        faces.append((offset+1, offset+3, offset+4))
with (OUT / "PurchaseDashes.obj").open("w", encoding="ascii", newline="\n") as f:
    f.write("o PurchaseDashes\n")
    for x, y, z in vertices: f.write(f"v {x:.6f} {y:.6f} {z:.6f}\n")
    for face in faces: f.write("f " + " ".join(str(v) for v in face) + "\n")
print(f"Wrote 11 source meshes to {OUT}")
