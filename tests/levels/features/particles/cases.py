"""The vectors of the level feature "particles" (make_vectors.py writes them into tests\\levels\\vectors\\particles).

The every-module case sets each field of particles_spec.py to the first value of its round trip case
(tools\\gen_particles.py). A mistake inside a system leaves the system out with a warning, and the level is read. The
level's limits leave the level out.
"""
import copy
import os
import sys

from make_vectors import FLOOR, ITEMS, level, top

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
for p in (os.path.join(ROOT, "python"), os.path.join(ROOT, "tools")):
    if p not in sys.path:
        sys.path.insert(0, p)
from tubekit_py.levelfeatures import particles_spec as S  # noqa: E402
import gen_particles as G  # noqa: E402

ITEMS9 = copy.deepcopy(ITEMS)
ITEMS9["version"] = 9
ITEMS9["materials"] += [{"id": "Spark", "blend": "additive", "particle": {}},
                        {"id": "Trail", "blend": "transparent", "particle": {"flipbookBlending": True}}]

MIN = {"main": {"maxParticles": 100}, "renderer": {"material": "Spark"}}


def every_module():
    """a system with every module and every field, each at its first round trip value"""
    sysd = {}
    for m in S.MODULES:
        if m == "subEmitters":
            sysd[m] = [{"node": 2, "type": "Death", "inherit": ["Color", "Size"], "probability": 0.5}]
            continue
        o = {}
        for n, k in S.FIELDS[m]:
            vals = G.case_values(m, n, k)
            if vals and vals[0][1] != "*":
                o[n] = vals[0][1]
        sysd[m] = o
    sysd["shape"]["shapeType"] = "Mesh"
    sysd["shape"]["mesh"] = 0
    sysd["renderer"]["renderMode"] = "Mesh"
    sysd["renderer"]["mesh"] = 0
    sysd["renderer"]["material"] = "Spark"
    sysd["renderer"]["trailMaterial"] = "Trail"
    sysd["renderer"]["activeVertexStreams"] = ["Position", "Color", "UV", "UV2", "AnimBlend"]
    sysd["emission"]["bursts"] = [{"time": 0.5, "count": {"c2": [3, 7]}, "cycles": 2, "interval": 0.25, "probability": 0.5}]
    sysd["main"]["maxParticles"] = 500
    return sysd


def node(name, particles, **over):
    n = {"name": name, "pos": [0, 1, 0], "particles": particles}
    n.update(over)
    return n


def with_(base, **mods):
    s = copy.deepcopy(base)
    for k, v in mods.items():
        if v is None:
            s.pop(k, None)
        else:
            s[k] = v
    return s


LEFT = "The particle system is left out."

CASES = {
    "ok_every_module": {
        "items": ITEMS9,
        "levels": top([level("Yard", nodes=[FLOOR, node("Fountain", every_module()), node("Splash", MIN)])], version=2),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": []},
    },
    # the join with the motion feature: a listener's action words playParticles and stopParticles
    # (ParticlesFeature.SignalWords) are read by the motion feature's readers and kept
    "ok_signal_words": {
        "items": ITEMS9,
        "levels": top([level("Fire", nodes=[FLOOR, node("Campfire", MIN)],
                             triggers=[{"node": 0, "when": "load", "send": "Light", "delay": 1}],
                             listeners=[{"node": 1, "signal": "Light", "do": "playParticles"},
                                        {"node": 1, "signal": "Douse", "do": "stopParticles"}])], version=2),
        "expected": {"error": None, "levels": ["Fire"], "skipped": [], "warnings": []},
    },
    "system_warnings": {
        "items": ITEMS9,
        "levels": top([level("Yard", nodes=[
            FLOOR,
            node("Lights", with_(MIN, lights={"ratio": 1})),
            node("TooMany", with_(MIN, main={"maxParticles": 2000})),
            node("NoRenderer", with_(MIN, renderer=None)),
            node("NotParticle", with_(MIN, renderer={"material": "Gray"})),
            node("NoMaterial", with_(MIN, renderer={"material": "Nothing"})),
            node("TwoCurves", with_(MIN, main={"startSize": {"c": 1, "c2": [1, 2]}})),
            node("MixedVelocity", with_(MIN, velocityOverLifetime={"x": {"c": 1}, "y": {"c2": [0, 1]}})),
            node("NoShapeMesh", with_(MIN, shape={"shapeType": "Mesh"})),
            node("NoTrailMaterial", with_(MIN, trails={"ratio": 1})),
            node("SelfSub", with_(MIN, subEmitters=[{"node": 10, "type": "Death"}])),
            node("BadEnum", with_(MIN, shape={"shapeType": "Sprite"})),
            node("BadKeys", with_(MIN, sizeOverLifetime={"size": {"k": [[0, -1, 0, 0, 0, 0, 0]]}})),
            node("OnACube", MIN, primitive="cube", materials=["Gray"]),
        ])], version=2),
        "expected": {"error": None, "levels": ["Yard"], "skipped": [], "warnings": [
            "Yard: nodes[1].particles.lights: the game does not draw particle lights: each would be a real light. " + LEFT,
            "Yard: nodes[2].particles.main.maxParticles: must be from 0 to 1000. " + LEFT,
            "Yard: nodes[3].particles.renderer: is required. " + LEFT,
            "Yard: nodes[4].particles.renderer.material: the material Gray is not a particle material. " + LEFT,
            "Yard: nodes[5].particles.renderer.material: items.json has no material Nothing. " + LEFT,
            "Yard: nodes[6].particles.main.startSize: must have one of c, c2, k, and k2. " + LEFT,
            "Yard: nodes[7].particles.velocityOverLifetime: x, y, and z must be curves of one kind. " + LEFT,
            "Yard: nodes[8].particles.shape.mesh: is required when shapeType is Mesh. " + LEFT,
            "Yard: nodes[9].particles.renderer.trailMaterial: is required when the system has trails. " + LEFT,
            "Yard: nodes[11].particles.shape.shapeType: must be one of " + ", ".join(S.SHAPES[:-1]) + ", or " + S.SHAPES[-1] + ". " + LEFT,
            "Yard: nodes[12].particles.sizeOverLifetime.size.k[0]: its value must be 0 or more. " + LEFT,
            "Yard: nodes[13].particles: a node with a mesh or a primitive cannot have a particle system. " + LEFT,
            "Yard: nodes[10].particles.subEmitters[0].node: names no other node with a particle system. " + LEFT,
        ]},
    },
    "skips_limits": {
        "items": ITEMS9,
        "levels": top([
            level("Fine", nodes=[FLOOR] + [node("P%d" % k, MIN) for k in range(64)]),
            level("Systems", nodes=[FLOOR] + [node("P%d" % k, MIN) for k in range(65)]),
            level("Particles", nodes=[FLOOR] + [node("P%d" % k, with_(MIN, main={"maxParticles": 1000})) for k in range(11)]),
            level("Trails", nodes=[FLOOR] + [node("P%d" % k, with_(MIN, trails={}, renderer={"material": "Spark", "trailMaterial": "Trail"})) for k in range(17)]),
            level("Collision", nodes=[FLOOR] + [node("P%d" % k, with_(MIN, collision={})) for k in range(17)]),
            level("Subs", nodes=[FLOOR, node("Target", MIN)] + [node("P%d" % k, with_(MIN, subEmitters=[{"node": 1, "type": "Birth"}] * 3)) for k in range(11)]),
        ], version=2),
        "expected": {"error": None, "levels": ["Fine"], "skipped": [
            ["Systems", "nodes[65].particles: the level has more than 64 particle systems."],
            ["Particles", "nodes[11].particles: the level's particle systems have more than 10000 particles in all (their maxParticles added up)."],
            ["Trails", "nodes[17].particles: more than 16 particle systems of the level have trails."],
            ["Collision", "nodes[17].particles: more than 16 particle systems of the level have collision."],
            ["Subs", "nodes[12].particles: the level has more than 32 sub emitters."],
        ], "warnings": []},
    },
}
