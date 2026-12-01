"""Generate the unchanged pavement-joint layout as one authored OBJ mesh."""
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "game/Assets/_Game/Resources/TownArt/PavingJoints.obj"
OUT.parent.mkdir(parents=True, exist_ok=True)


def cube(vertices, faces, x, y, z, sx, sy, sz):
    start = len(vertices) + 1
    for dx, dy, dz in ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1),
                       (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)):
        vertices.append((x + dx * sx / 2, y + dy * sy / 2, z + dz * sz / 2))
    for a, b, c, d in ((4, 3, 2, 1), (5, 6, 7, 8), (1, 2, 6, 5),
                       (4, 8, 7, 3), (1, 5, 8, 4), (2, 3, 7, 6)):
        faces.append((start + a - 1, start + b - 1, start + c - 1, start + d - 1))


vertices, faces = [], []
for i in range(-60, 86):
    cube(vertices, faces, i * 1.4, 0.067, -12.45, 0.025, 0.008, 1.55)
    cube(vertices, faces, i * 1.4, 0.067, -4.7, 0.025, 0.008, 3.2)

with OUT.open("w", encoding="ascii", newline="\n") as file:
    file.write("o PavingJoints\n")
    for x, y, z in vertices:
        file.write(f"v {x:.6f} {y:.6f} {z:.6f}\n")
    for face in faces:
        file.write("f " + " ".join(map(str, face)) + "\n")

print(f"{OUT}: {len(vertices)} vertices, {len(faces)} faces")
