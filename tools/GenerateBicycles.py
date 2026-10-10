"""Create two original, lightweight bicycle FBX models with Blender 5.2.

Usage: blender -b --python tools/GenerateBicycles.py -- <output-directory>
The FBX files are original Repair Town Tycoon assets; no third-party meshes.
"""
import math
import os
import sys

import bpy
from mathutils import Vector


def material(name, color, metallic=0.0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1.0)
    mat.use_nodes = True
    principled = mat.node_tree.nodes.get("Principled BSDF")
    principled.inputs["Base Color"].default_value = (*color, 1.0)
    principled.inputs["Metallic"].default_value = metallic
    principled.inputs["Roughness"].default_value = 0.48
    return mat


def tube(name, start, end, radius, mat, vertices=10):
    direction = Vector(end) - Vector(start)
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius,
                                        depth=direction.length,
                                        location=(Vector(start) + Vector(end)) / 2)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
    obj.data.materials.append(mat)
    bevel = obj.modifiers.new("soft edges", "BEVEL")
    bevel.width = min(radius * 0.35, 0.012)
    bevel.segments = 2
    obj.modifiers.new("weighted normals", "WEIGHTED_NORMAL")
    return obj


def box(name, center, scale, mat, bevel=0.025):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    if bevel:
        mod = obj.modifiers.new("rounded corners", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        obj.modifiers.new("weighted normals", "WEIGHTED_NORMAL")
    return obj


def ring(name, center, radius, thickness, mat):
    bpy.ops.mesh.primitive_torus_add(major_segments=32, minor_segments=8,
                                    location=center, major_radius=radius,
                                    minor_radius=thickness)
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(mat)
    return obj


def bicycle(city, output_dir):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    is_city = "City" if city else "Sport"
    frame = material(is_city + " frame", (0.08, 0.60, 0.64) if city else (0.91, 0.25, 0.19), 0.35)
    accent = material(is_city + " accent", (0.99, 0.69, 0.28) if city else (0.16, 0.22, 0.32))
    rubber = material("dark rubber", (0.04, 0.055, 0.065))
    steel = material("brushed steel", (0.56, 0.62, 0.66), 0.8)
    wheel_x = (-0.72, 0.72)
    for index, x in enumerate(wheel_x):
        ring("%s tire %d" % (is_city, index), (x, 0.52, 0), 0.49, 0.047, rubber)
        ring("%s rim %d" % (is_city, index), (x, 0.52, 0), 0.44, 0.012, steel)
        for spoke in range(12):
            a = spoke * math.tau / 12
            tube("spoke", (x, 0.52, 0),
                 (x + 0.42 * math.cos(a), 0.52 + 0.42 * math.sin(a), 0),
                 0.004, steel, 6)
        tube("hub", (x, 0.52, -0.075), (x, 0.52, 0.075), 0.045, steel)
    rear = (-0.72, 0.52, 0)
    front = (0.72, 0.52, 0)
    crank = (-0.12, 0.50, 0)
    saddle = (-0.31, 1.29, 0)
    stem = (0.24, 1.29, 0)
    for name, a, b in [
        ("chain stay", rear, crank), ("seat stay", rear, saddle),
        ("seat tube", crank, saddle), ("down tube", crank, stem),
        ("top tube", saddle, stem), ("fork", front, stem),
    ]:
        tube(name, a, b, 0.026 if city else 0.036, frame)
    ring("chain wheel", crank, 0.13, 0.012, steel)
    tube("pedal axle", (-0.12, 0.50, -0.18), (-0.12, 0.50, 0.18), 0.019, steel)
    box("left pedal", (-0.12, 0.50, -0.21), (0.25, 0.035, 0.07), rubber)
    box("right pedal", (-0.12, 0.50, 0.21), (0.25, 0.035, 0.07), rubber)
    tube("seat post", saddle, (-0.34, 1.51, 0), 0.025, steel)
    box("soft saddle", (-0.40, 1.54, 0), (0.35, 0.07, 0.21), accent, 0.035)
    tube("handle post", stem, (0.29, 1.52, 0), 0.024, steel)
    tube("handlebar", (0.29, 1.52, -0.30 if city else -0.24),
         (0.29, 1.52, 0.30 if city else 0.24), 0.018, steel)
    if city:
        box("rear luggage deck", (-0.75, 1.15, 0), (0.59, 0.045, 0.38), accent)
        box("front basket base", (0.68, 1.33, 0), (0.42, 0.035, 0.37), accent)
        for x in (0.48, 0.88):
            for z in (-0.18, 0.18):
                tube("basket upright", (x, 1.34, z), (x, 1.58, z), 0.010, steel, 8)
        for y in (1.40, 1.57):
            tube("basket rail", (0.48, y, -0.18), (0.88, y, -0.18), 0.010, steel, 8)
            tube("basket rail", (0.48, y, 0.18), (0.88, y, 0.18), 0.010, steel, 8)
        box("front lamp", (0.42, 1.50, -0.07), (0.12, 0.12, 0.12), accent)
    else:
        tube("sport rear brace", rear, (-0.35, 1.07, 0), 0.020, accent)
        tube("sport front brace", front, (0.18, 1.10, 0), 0.020, accent)
        box("sports bottle", (-0.10, 0.87, -0.06), (0.08, 0.23, 0.08), accent)
    bpy.ops.object.select_all(action="SELECT")
    path = os.path.join(output_dir, "Bicycle%s.fbx" % is_city)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True,
                             object_types={"MESH"}, apply_unit_scale=True,
                             bake_space_transform=False, add_leaf_bones=False)
    print("EXPORTED " + path)


if __name__ == "__main__":
    output = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(output, exist_ok=True)
    bicycle(True, output)
    bicycle(False, output)
