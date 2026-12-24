"""Writes tests\\stack\\vectors\\stack.json: made-up magazines (no game numbers), each a template round list, a package's
magazine, and the counts of rounds loaded, with what stack_ref.py says the package leaves and where each round, dummy
round, and follower is placed. test_stack.py holds the C# rule (src\\Items\\Backend\\Templates\\MagazineStack.cs) and
the reference to these numbers. Run it after changing a case or the rule.

    python make_vectors.py
"""
import copy
import json
import math
import os

import stack_ref

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "vectors", "stack.json")


def qx(deg):
    """a turn about x"""
    h = math.radians(deg) / 2
    return [math.sin(h), 0.0, 0.0, math.cos(h)]


def qz(deg):
    h = math.radians(deg) / 2
    return [0.0, 0.0, math.sin(h), math.cos(h)]


def tilt(deg):
    """the stack's direction and its bend's direction on a grip slanted back by deg"""
    r = math.radians(deg)
    return [0.0, -math.cos(r), -math.sin(r)], [0.0, -math.sin(r), math.cos(r)]


COLUMN = {
    "arrangement": 0, "capacity": 10, "visibleRounds": 10, "spacing": 0.0099,
    "topPos": [0.0, 0.024, -0.013], "topRot": [0.0, 0.0, 0.0, 1.0],
    "perRoundPos": [0.0, 0.0, 0.0], "perRoundRot": [0.0, 0.0, 0.0, 1.0],
    "axis": [0.0, -1.0, 0.0], "curveAxis": [0.0, 0.0, 1.0], "curvature": 0.0, "straight": 0.0, "roundLength": False,
    "doubleAngle": 0.0, "startSide": False, "straightRounds": 0, "blendRounds": 1,
    "followerMoves": True, "followerRestPos": [0.0, 0.02, -0.002], "followerRestRot": [0.0, 0.0, 0.0, 1.0],
    "followerParentPos": None, "followerParentRot": None, "followerOffset": 0.0,
    "followerPosePos": [0.0, 0.0, 0.0], "followerPoseRot": [0.0, 0.0, 0.0, 1.0], "followerByLastRound": False,
    "dummies": 0, "dummyStart": 0, "topSteps": None,
}

NO_PACKAGE = {"capacity": None, "visibleRounds": None, "stack": None}


def col(**kw):
    c = copy.deepcopy(COLUMN)
    c.update(kw)
    return c


def pkg(capacity=None, visibleRounds=None, **stack):
    return {"capacity": capacity, "visibleRounds": visibleRounds, "stack": stack if stack else None}


AX, CURVE = tilt(17.5)

CASES = [
    # one straight column, the template as it is
    ("straight", col(), NO_PACKAGE, False, [0, 1, 5, 10]),
    # two columns fed from the middle on a slanted grip, its rounds turned with it, the capacity raised (straight: no lengthening)
    ("slanted double", col(arrangement=1, capacity=17, visibleRounds=17, axis=AX, curveAxis=CURVE, topRot=qx(-4.0), doubleAngle=31.0,
                           straightRounds=1, blendRounds=2, startSide=True), pkg(capacity=20), False, [1, 2, 3, 8, 20]),
    # a curved stack of two columns fed from both sides, lengthened to the new capacity, only 12 drawn
    ("curved lengthened", col(arrangement=2, capacity=20, visibleRounds=20, curvature=4.0, straight=0.02, doubleAngle=28.0, spacing=0.0079),
     pkg(capacity=30, visibleRounds=12), False, [4, 13, 30]),
    # a template that draws one round keeps drawing one when the capacity grows
    ("draws one", col(capacity=10, visibleRounds=1), pkg(capacity=15), False, [0, 6]),
    # a stack of the package's own: spacing, a curve on the template's side, a step and a turn per round (a drum)
    ("own drum", col(curvature=-2.0, straight=0.01), pkg(spacing=0.011, curveRadius=0.25, perRoundPos=[0.0, -0.0005, 0.001], perRoundRot=qz(8.0)),
     False, [1, 3, 10]),
    # a step per round with no turn, and a straightened stack
    ("own step straightened", col(curvature=3.0, straight=0.005), pkg(straighten=True, straight=0.0, perRoundPos=[0.0005, 0.0, 0.0002]), False, [2, 10]),
    # top steps on two columns fed from the middle, with dummy rounds and a follower that rides one round lower and offset
    ("steps and dummies", col(arrangement=1, capacity=17, visibleRounds=17, doubleAngle=30.0, straightRounds=0, blendRounds=1, dummies=2, dummyStart=0,
                              followerOffset=0.0015, followerByLastRound=True, followerPosePos=[0.0, -0.001, 0.0], followerPoseRot=qx(3.0)),
     pkg(topSteps=[0.0017, 0.0017, 0.0038]), False, [0, 1, 2, 5, 17]),
    # dummy rounds placed as if at least 3 rounds were loaded, under a magazine that draws its top round only
    ("dummy start", col(capacity=8, visibleRounds=1, dummies=2, dummyStart=3), NO_PACKAGE, False, [1, 4]),
    # top steps refused on a curved stack: the game's steps stay
    ("steps refused", col(curvature=5.0, straight=0.03), pkg(topSteps=[0.002]), False, [6]),
    # a top round of the package's own on a fit of its own: the stack and the follower move and turn with it
    ("own top", col(arrangement=1, capacity=15, visibleRounds=15, doubleAngle=25.0, curvature=2.5, straight=0.03),
     pkg(topPos=[0.0, 0.03, -0.01], topRot=qx(-10.0)), True, [1, 15]),
    # the same with the follower under another object of the magazine
    ("own top, follower below a part", col(followerParentPos=[0.0, 0.005, 0.0], followerParentRot=qx(5.0), followerRestPos=[0.0, 0.015, -0.002]),
     pkg(topPos=[0.0, 0.026, -0.015], topRot=qx(6.0)), True, [3]),
    # a top round of the package's own on the template's fit: ignored
    ("top on the template's fit", col(), pkg(topPos=[0.0, 0.05, 0.0]), False, [4]),
    # format 9: the same top round used on the template's fit, raised and turned nose up, on two columns
    ("format 9 top on the template's fit", col(arrangement=1, capacity=17, visibleRounds=17, doubleAngle=31.0, straightRounds=1, blendRounds=2),
     pkg(topPos=[0.0, 0.027, -0.012], topRot=qx(-4.0), topAnyFit=True), False, [1, 9, 17]),
    # format 9's lean: a straight single stack leaned forward, the follower carried along the leaned line
    ("lean forward", col(), pkg(lean=6.0), False, [1, 5, 10]),
    # a lean back on two columns from a slanted grip, with a top round of its own and top steps along the leaned line
    ("lean back, two columns, top, steps", col(arrangement=1, capacity=17, visibleRounds=17, axis=AX, curveAxis=CURVE, doubleAngle=31.0, straightRounds=1, blendRounds=2),
     pkg(lean=-4.0, topRot=qx(-3.0), topAnyFit=True, topSteps=[0.0017, 0.0017]), False, [2, 17]),
    # a lean on a curved stack turns the curve with it
    ("lean on a curve", col(curvature=4.0, straight=0.02, capacity=20, visibleRounds=20), pkg(lean=10.0), False, [20]),
    # a lean on a stack that runs along the round: nothing to lean to, the line stays
    ("lean along the round", col(axis=[0.0, 0.0, 1.0], curveAxis=[0.0, 1.0, 0.0]), pkg(lean=8.0), False, [3]),
    # a follower that does not move by the stack, and one round list with no follower
    ("follower still", col(followerMoves=False), NO_PACKAGE, False, [5]),
    ("no follower", col(followerRestPos=None, followerRestRot=None), NO_PACKAGE, False, [5]),
    # places of its own: the rule places nothing
    ("places of its own", col(arrangement=3), NO_PACKAGE, False, [5]),
]


def r6(x):
    if x is None:
        return None
    if isinstance(x, list):
        return [r6(y) for y in x]
    if isinstance(x, float):
        v = round(x, 7)
        return 0.0 if v == 0 else v
    return x


def main():
    out = []
    for name, column, package, own_fit, counts in CASES:
        applied, ignored, steps_no = stack_ref.apply(column, package, own_fit)
        out.append({
            "name": name, "column": column, "package": package, "ownFit": own_fit,
            "applied": {k: r6(applied[k]) for k in sorted(applied)}, "topIgnored": ignored, "stepsNo": steps_no,
            "places": [{"loaded": n, "at": r6(stack_ref.places(applied, n))} for n in counts],
        })
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        # one case per line
        f.write('{"note": "Made up by make_vectors.py. Nothing of the game.", "cases": [\n')
        f.write(",\n".join(json.dumps(c) for c in out))
        f.write("\n]}\n")
    print(f"wrote {len(out)} cases to {OUT}")


if __name__ == "__main__":
    main()
