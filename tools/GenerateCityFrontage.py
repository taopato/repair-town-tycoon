"""Generate the original low-poly frontage models imported by Unity."""

from collections import defaultdict
from math import cos, pi, sin
from pathlib import Path

RESOURCES = Path(__file__).resolve().parents[1] / "game/Assets/_Game/Resources"
CITY_COLORS = {
    "Water": (0.15, 0.53, 0.65),
    "Foam": (0.58, 0.83, 0.86),
    "Quay": (0.69, 0.82, 0.77),
    "LightStone": (0.95, 0.90, 0.76),
    "Timber": (0.60, 0.39, 0.24),
    "Hull": (0.16, 0.35, 0.43),
    "Glass": (0.38, 0.65, 0.73),
    "Iron": (0.08, 0.18, 0.28),
    "BoatRoof": (0.84, 0.33, 0.25),
}


class Model:
    def __init__(self, name):
        self.name = name
        self.parts = defaultdict(list)

    def prism(self, part, outline, bottom, top):
        # Counterclockwise perimeter in the x/z plane. OBJ import mirrors x as needed.
        vertices = [(x, y, z) for y in (bottom, top) for x, z in outline]
        count = len(outline)
        faces = [tuple(range(count)), tuple(reversed(range(count, count * 2)))]
        faces.extend((i, i + count, (i + 1) % count + count, (i + 1) % count)
                     for i in range(count))
        self.parts[part].append((vertices, faces))

    def box(self, part, x, y, z, width, height, depth, angle=0):
        sx, sz = width / 2, depth / 2
        a = angle * pi / 180
        outline = [(x + dx * cos(a) - dz * sin(a), z + dx * sin(a) + dz * cos(a))
                   for dx, dz in ((-sx, -sz), (sx, -sz), (sx, sz), (-sx, sz))]
        self.prism(part, outline, y, y + height)

    def write(self, directory, colors=None):
        output = ["# Original Repair Town asset. Regenerate with tools/GenerateCityFrontage.py."]
        destination = RESOURCES / directory
        if colors:
            output.append(f"mtllib {self.name}.mtl")
            materials = []
            for part in self.parts:
                red, green, blue = colors[part]
                materials.extend((f"newmtl {part}", f"Kd {red:.3f} {green:.3f} {blue:.3f}", "d 1.0", "illum 1", ""))
            (destination / f"{self.name}.mtl").write_text("\n".join(materials), encoding="ascii")
        offset = 1
        for part, components in self.parts.items():
            output.append(f"g {part}")
            if colors:
                output.append(f"usemtl {part}")
            output.append("s off")
            for vertices, faces in components:
                output.extend(f"v {x:.5f} {y:.5f} {z:.5f}" for x, y, z in vertices)
                # Triangles and quads avoid importer-dependent n-gon triangulation.
                for face in faces:
                    for i in range(1, len(face) - 1):
                        output.append(f"f {face[0] + offset} {face[i] + offset} {face[i + 1] + offset}")
                offset += len(vertices)
        (destination / f"{self.name}.obj").write_text("\n".join(output) + "\n", encoding="ascii")


def plaque():
    model = Model("FacadePlaque")
    # A softly tapered enamel plaque, built horizontally then stood against the wall.
    vertices = []
    for x, y, start in ((1.83, .24, 0), (-1.83, .24, 90), (-1.83, -.24, 180), (1.83, -.24, 270)):
        vertices.extend((x + .18 * cos(a * pi / 180), y + .18 * sin(a * pi / 180))
                        for a in range(start, start + 91, 15))
    model.prism("Enamel", vertices, -.082, .082)
    for components in model.parts.values():
        for points, _ in components:
            points[:] = [(x, z, -y) for x, y, z in points]
    model.write("GuideArt")


def harbour():
    model = Model("HarbourQuay")
    model.box("Water", 0, .045, 0, 37, .09, 7.7)
    model.box("Quay", 0, .05, 3.45, 37, .27, .82)
    model.box("Quay", 0, .05, -3.45, 37, .18, .9)
    for x in range(-17, 18, 2):
        model.box("LightStone", x, .325, 3.45, 1.92, .07, .84)
    for index in range(15):
        x = -17 + 2.35 * index
        z = (-1.25, .2, 2.3)[index % 3]
        model.box("Foam", x, .136, z, .65 + (index % 4) * .44, .018, .07)
    for x in (-10.6, 2.4, 12.0):
        model.box("Timber", x, .28, 2.05, 1.2, .16, 3.0)
        for z in (1.03, 2.95):
            for dx in (-.53, .53):
                model.box("Iron", x + dx, .14, z, .14, .63, .14)
    for x, z, scale in ((-5.4, .1, 1.0), (6.2, -.96, .67)):
        footprint = ((-2.9, -.73), (1.65, -.73), (2.9, -.27), (3.2, 0),
                     (2.9, .27), (1.65, .73), (-2.9, .73), (-3.18, .37), (-3.18, -.37))
        model.prism("Hull", [(x + dx * scale, z + dz * scale) for dx, dz in footprint], .12, .12 + .48 * scale)
        model.box("Timber", x - .16, .12 + .48 * scale, z, 4.8 * scale, .08, 1.30 * scale)
        model.box("LightStone", x + .55 * scale, .12 + .55 * scale, z, 1.76 * scale, .78 * scale, 1.12 * scale)
        model.box("Iron", x + .58 * scale, .12 + 1.01 * scale, z, 1.75 * scale, .21 * scale, 1.14 * scale)
        model.box("BoatRoof", x + .55 * scale, .12 + 1.32 * scale, z, 1.95 * scale, .13, 1.24 * scale)
        model.box("Iron", x + .04 * scale, .12 + 1.45 * scale, z, .10, .78 * scale, .10)
        model.box("BoatRoof", x + .25 * scale, .18 + 1.95 * scale, z, .39 * scale, .18, .095)
    model.write("TownArt", CITY_COLORS)


def terminal():
    model = Model("MetroTerminal")
    model.box("Quay", 0, .03, 0, 22, .13, 7.6)
    for x in range(-10, 11, 2):
        model.box("LightStone", x, .16, 2.72, 1.93, .05, 1.76)
    model.box("Quay", 0, .16, -.62, 11.3, .28, 4.75)
    model.box("Iron", 0, .44, 1.93, 9.8, .23, .28)
    for x in (-4.43, -2.23, 2.23, 4.43):
        for z in (-1.76, 1.67):
            model.box("Iron", x, .44, z, .19, 2.65, .19)
    for x in (-3.35, 3.35):
        model.box("Glass", x, .55, 1.7, 2.06, 2.12, .17)
        model.box("LightStone", x, .73, 1.8, 2.07, .075, .06)
    model.box("Glass", 0, .53, -1.75, 8.6, 2.28, .13)
    model.box("Iron", 0, 2.92, .04, 9.88, .26, 4.5)
    model.box("BoatRoof", 0, 3.18, .04, 10.15, .17, 4.63)
    for x in (-3, -1.5, 0, 1.5, 3):
        model.box("Glass", x, 3.35, -.26, 1.28, .36, 1.46)
    model.box("Iron", -6.18, .19, 1.97, .19, 3.2, .19)
    model.box("BoatRoof", -6.18, 2.30, 1.97, 1.34, 1.06, .3)
    model.box("LightStone", -6.51, 2.49, 2.14, .105, .59, .06)
    model.box("LightStone", -5.85, 2.49, 2.14, .105, .59, .06)
    for start, end in ((-6.43, -6.25), (-5.93, -6.11)):
        for i in range(7):
            model.box("LightStone", start + (end - start) * i / 6, 2.98 - i * .05, 2.14, .13, .13, .06)
    model.write("TownArt", {**CITY_COLORS, "BoatRoof": (0.28, 0.57, 0.72)})


if __name__ == "__main__":
    plaque()
    harbour()
    terminal()
