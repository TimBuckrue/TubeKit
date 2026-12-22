"""End to end, outside the game: convert one of the first game's flashlight attachments into an item package and
check it. Needs H3VR installed (found through Steam, or give --h3vr). Writes only into the folder given.

    <RETUBED>\\app\\python\\python.exe -B tests\\import\\e2e_flashlight.py <empty scratch folder> [--h3vr <H3VR folder>]

It writes <folder>\\recipe.json, runs "python -m tubekit_py convert" on it into <folder>\\package, then
"python -m tubekit_py verify", and prints what the package holds. Exit 0 when every step passed.
The package is the first game's content: it stays in the scratch folder. Never ship it.
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PY_DIR = os.path.normpath(os.path.join(HERE, "..", "..", "python"))

RECIPE = {
    "format": "tubekit.recipe", "version": 1, "name": "One first-game flashlight",
    "sources": [{"id": "game", "h3vr": "h3vr_Data/StreamingAssets/assets_resources_objectids_weaponry_attachments",
                 "own": False}],
    "defaults": {"grab": {"copyFrom": "Laser_Nstar"}, "railSoundsFrom": "Laser_Nstar",
                 "vendo": {"description": "Converted from H3VR on this PC."}},
    "items": [{"source": "game", "prefab": "CompactFlashlight1", "id": "CompactFlashlight1"}],
}


def run(args):
    print(">", "python -m tubekit_py", " ".join(args[3:]))
    r = subprocess.run([sys.executable, "-B", "-m", "tubekit_py"] + args[3:], cwd=PY_DIR, capture_output=True,
                       text=True, encoding="utf-8", errors="replace")
    print(r.stdout.rstrip())
    if r.stderr.strip():
        print(r.stderr.rstrip())
    return r.returncode


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 1
    folder = os.path.abspath(sys.argv[1])
    extra = sys.argv[2:]
    os.makedirs(folder, exist_ok=True)
    rp = os.path.join(folder, "recipe.json")
    with open(rp, "w", encoding="utf-8") as f:
        json.dump(RECIPE, f, indent=1)
    out = os.path.join(folder, "package")
    code = run([None, None, None, "convert", rp, "--out", out, "--quiet"] + extra)
    if code != 0:
        print(f"convert stopped with exit code {code}.")
        return code
    code = run([None, None, None, "verify", out])
    with open(os.path.join(out, "items.json"), encoding="utf-8") as f:
        doc = json.load(f)
    it = doc["items"][0]
    print()
    print(f"item {it['id']}: {it['kind']}, mass {it['mass']} kg, drag {it['drag']}, angular drag {it['angularDrag']}")
    for n in it["nodes"]:
        extra_ = []
        if n.get("mesh") is not None:
            m = doc["meshes"][n["mesh"]]
            extra_.append(f"mesh {m['name']} {m['v']} vertices {m['i']} indices flags {m['flags']}")
        if n.get("colliders"):
            extra_.append(f"{len(n['colliders'])} {n['colliders'][0]['shape']} collider(s)")
        if n.get("primitive"):
            extra_.append(f"primitive {n['primitive']}")
        if n.get("role"):
            extra_.append("role " + n["role"])
        if n.get("light"):
            extra_.append(f"light {n['light']}")
        if n.get("showWhen"):
            extra_.append(f"shown while {n['showWhen']} is on")
        if extra_:
            print(f"  node {n['name']}: " + ", ".join(extra_))
    for m in doc["materials"]:
        print(f"material {m['id']}: base {m['base']}, normal {m['normal']}, packed {m['packed']}, color {m['color']}, "
              f"blend {m['blend']}")
    for name in sorted(os.listdir(os.path.join(out, "tex"))):
        with open(os.path.join(out, "tex", name), "rb") as f:
            h = f.read(28)
        w, hh, fmt, mips = (int.from_bytes(h[i:i + 4], "little") for i in (8, 12, 16, 20))
        print(f"texture {name}: {w}x{hh}, Unity format {fmt}, {mips} mips")
    print(f"attachment: {it['attachment']}")
    print(f"grab point: {it['grab']['points'][0]['pos']} copied from {it['grab']['points'][0]['copyFrom']}")
    print(f"sounds: {it['sounds']}")
    print(f"toggles: {it.get('toggles')}")
    with open(os.path.join(out, "tubekit.origin.json"), encoding="utf-8") as f:
        print("shippable:", json.load(f)["shippable"])
    print("PASS" if code == 0 else "FAIL")
    return code


if __name__ == "__main__":
    sys.exit(main())
