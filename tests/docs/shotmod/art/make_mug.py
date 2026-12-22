"""Writes Mug.obj beside this file: the model of the page "A prop from your own model" (docs\\weenies\\item-prop-from-model.md),
made for the docs from nothing but numbers, so the pictures show no one's work. In meters, y up, the base on y = 0.

    python make_mug.py

Two objects, as a modeling program would export them:
  Body     an open cup: 8 cm across, 9.5 cm tall, walls 5 mm thick, a 8 mm thick bottom
  Handle   half a ring on the +x side, 5 cm high, 12 mm thick
Faces turn counterclockwise seen from outside. Unity computes the normals at import.
"""
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
SIDES = 32


def cup():
    """-> vertices, faces (1-based within the object)"""
    r_out, r_in, h, floor = 0.04, 0.035, 0.095, 0.008
    v, f = [], []
    rings = [(r_out, 0.0), (r_out, h), (r_in, h), (r_in, floor)]
    for r, y in rings:
        for i in range(SIDES):
            a = 2 * math.pi * i / SIDES
            v.append((r * math.cos(a), y, r * math.sin(a)))

    def at(ring, i):
        return ring * SIDES + i % SIDES + 1

    for i in range(SIDES):
        f.append((at(0, i), at(1, i), at(1, i + 1), at(0, i + 1)))        # outer wall
        f.append((at(1, i), at(2, i), at(2, i + 1), at(1, i + 1)))        # rim
        f.append((at(2, i), at(3, i), at(3, i + 1), at(2, i + 1)))        # inner wall
    bottom = len(v) + 1
    v.append((0.0, 0.0, 0.0))
    inner = len(v) + 1
    v.append((0.0, floor, 0.0))
    for i in range(SIDES):
        f.append((bottom, at(0, i), at(0, i + 1)))                         # underside, seen from below
        f.append((inner, at(3, i + 1), at(3, i)))                          # the floor inside, seen from above
    return v, f


def handle():
    cx, cy, major, minor, around = 0.04, 0.05, 0.025, 0.006, 12
    steps = 16
    v, f = [], []
    for s in range(steps + 1):
        t = -math.pi / 2 + math.pi * s / steps
        px, py = cx + major * math.cos(t), cy + major * math.sin(t)
        nx, ny = math.cos(t), math.sin(t)
        for k in range(around):
            b = 2 * math.pi * k / around
            v.append((px + minor * math.cos(b) * nx, py + minor * math.cos(b) * ny, minor * math.sin(b)))

    def at(s, k):
        return s * around + k % around + 1

    for s in range(steps):
        for k in range(around):
            f.append((at(s, k), at(s + 1, k), at(s + 1, k + 1), at(s, k + 1)))
    return v, f


def main():
    lines = ["# Mug: the model of TubeKit 4 Weenies' page A prop from your own model, made by make_mug.py", "# meters, y up"]
    base = 0
    for name, (v, f) in (("Body", cup()), ("Handle", handle())):
        lines += [f"o {name}", f"g {name}"]
        lines += [f"v {x:.5f} {y:.5f} {z:.5f}" for x, y, z in v]
        lines += ["f " + " ".join(str(i + base) for i in face) for face in f]
        base += len(v)
    with open(os.path.join(HERE, "Mug.obj"), "w", encoding="utf-8", newline="\n") as out:
        out.write("\n".join(lines) + "\n")
    print("Mug.obj:", base, "vertices")


if __name__ == "__main__":
    main()
