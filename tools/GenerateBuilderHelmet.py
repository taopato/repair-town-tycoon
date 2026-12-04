"""Create a small opaque hard-hat OBJ for construction workers."""
from math import cos, pi, sin
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "game/Assets/_Game/Resources/BuilderArt/Hardhat.obj"
OUT.parent.mkdir(parents=True, exist_ok=True)
vertices, faces = [], []
SEGMENTS = 24


def ring(radius, height, visor=0.0):
    result = []
    for i in range(SEGMENTS):
        angle = 2 * pi * i / SEGMENTS
        forward = sin(angle)
        vertices.append((radius * cos(angle), height, radius * forward + visor * max(0.0, forward) ** 2))
        result.append(len(vertices))
    return result


def join(lower, upper):
    for i in range(SEGMENTS):
        j = (i + 1) % SEGMENTS
        faces.append((lower[i], upper[i], upper[j], lower[j]))


# Broad, thick brim and a continuous crown; no transparent surface or scalp-facing hemisphere.
inner_brim = ring(0.35, -0.04)
underside = ring(0.48, -0.04, visor=0.11)
edge = ring(0.49, 0.015, visor=0.12)
base = ring(0.43, 0.037)
shoulder = ring(0.40, 0.155)
upper = ring(0.31, 0.275)
tip = ring(0.11, 0.335)
for a, b in ((inner_brim, underside), (underside, edge), (edge, base),
             (base, shoulder), (shoulder, upper), (upper, tip)):
    join(a, b)
vertices.append((0.0, 0.35, 0.0))
for i in range(SEGMENTS):
    faces.append((tip[i], len(vertices), tip[(i + 1) % SEGMENTS]))

with OUT.open("w", encoding="ascii", newline="\n") as output:
    output.write("o BuilderHardhat\n")
    for x, y, z in vertices:
        output.write(f"v {x:.6f} {y:.6f} {z:.6f}\n")
    for face in faces:
        output.write("f " + " ".join(map(str, face)) + "\n")
print(f"{OUT}: {len(vertices)} vertices, {len(faces)} faces")
