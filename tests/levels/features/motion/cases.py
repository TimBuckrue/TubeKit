"""The vectors of the level feature "motion" (make_vectors.py writes them into tests\\levels\\vectors\\motion)."""
import math
import struct

from make_vectors import FLOOR, level, top

# a door that slides 1.5 m to the side in 0.5 s, waiting for a signal
DOOR = {"name": "Door", "primitive": "cube", "materials": ["Gray"], "pos": [0, 1, 3], "scale": [1.5, 2, 0.1],
        "colliders": [{"shape": "box", "size": [1, 1, 1]}]}
DOOR_MOTION = {"node": 1, "length": 0.5, "starts": "signal", "tracks": [
    {"node": 1, "pos": [[0, 0, 1, 3], [0.5, 1.5, 1, 3]]}]}

# a rig: a pivot that turns, a panel under it with a collider, a lamp that blinks, and a lift that rises
RIG = [
    FLOOR,
    {"name": "Pivot", "pos": [2, 0, 0]},
    {"name": "Panel", "parent": 1, "primitive": "cube", "materials": ["Steel"], "pos": [0.5, 1, 0],
     "colliders": [{"shape": "box", "size": [1, 2, 0.1]}]},
    {"name": "Lamp", "pos": [0, 3, 0], "light": {"type": "point", "range": 6}},
    {"name": "Lift", "primitive": "cube", "materials": ["Gray"], "pos": [-3, 0, 0], "scale": [2, 0.2, 2],
     "colliders": [{"shape": "box", "size": [1, 1, 1]}]},
    {"name": "Secret", "primitive": "sphere", "materials": ["Gray"], "pos": [0, 1, -3], "hidden": True},
    {"name": "Bulb", "parent": 3, "primitive": "sphere", "materials": ["Gray"], "scale": [0.2, 0.2, 0.2], "hidden": False},
]
RIG_MOTIONS = [
    {"node": 1, "length": 1, "plays": "thereAndBack", "speed": 0.5, "sweep": [1.4, 0, -1.2, 3.1, 2, 1.2], "tracks": [
        {"node": 1, "rot": [[0, 0, 0, 0, 1], [1, 0, 0.7071068, 0, 0.7071068]]},
        {"node": 2, "scale": [[0, 1, 1, 1], [0.25, 1, 1.2, 1], [1, 1, 1, 1]]}]},
    {"node": 3, "length": 2, "plays": "loop", "tracks": [
        {"node": 3, "lightOn": [[0, 1], [1, 0]], "lightIntensity": [[0, 2], [0.5, 4], [2, 2]], "lightColor": [[0, 1, 0, 0], [2, 1, 0.5, 0]]},
        {"node": 6, "active": [[0, 1], [1, 0]]}]},
    {"node": 4, "length": 4, "starts": "load", "plays": "pingPong", "tracks": [
        {"node": 4, "pos": [[0, -3, 0, 0], [0.5, -3, 0.1, 0], [3.5, -3, 2.9, 0], [4, -3, 3, 0]]}]},
]


def motion(**over):
    m = {"node": 1, "length": 1, "tracks": [{"node": 1, "pos": [[0, 0, 0, 0], [1, 0, 1, 0]]}]}
    m.update(over)
    return m


def track(**over):
    t = {"node": 1, "pos": [[0, 0, 0, 0], [1, 0, 1, 0]]}
    t.update(over)
    return {k: v for k, v in t.items() if v is not None}


NODES = [FLOOR, DOOR]

# the test level of the in-game suite levels-motion (tests\levels\mod\make_package_motion.py writes it into the
# package package_motion, and SelfTestLevelMotion.cs names the same values): a part for each way of playing, a lift, a
# hidden node, a blinking bulb, a lamp, a part that rises far, and a backstop to shoot at
def cube(name, pos, scale, mat="Gray", solid=False, **more):
    n = {"name": name, "primitive": "cube", "materials": [mat], "pos": pos, "scale": scale}
    if solid:
        n["colliders"] = [{"shape": "box", "size": [1, 1, 1]}]
    n.update(more)
    return n


Q90, Q180, Q270 = [0, 0.7071068, 0, 0.7071068], [0, 1, 0, 0], [0, 0.7071068, 0, -0.7071068]
YARD = {
    "id": "MotionYard", "name": "Test Motion Yard", "description": "Moving parts for TubeKit's motion test.",
    "spawn": {"pos": [0, 0, 0]}, "vendo": {"pos": [-4, 0, -3]}, "surface": "Concrete_Solid",
    "nodes": [
        cube("Floor", [0, -0.5, 0], [40, 1, 40], solid=True),
        cube("Slider", [-6, 1, 6], [0.5, 0.5, 0.5], "Gray", solid=True),
        cube("Shuttle", [6, 1, 6], [0.5, 0.5, 0.5]),
        cube("Spinner", [-4, 2, 10], [1, 0.2, 0.2]),
        cube("Rail", [0, 1.3, 6], [2.4, 1.5, 0.1], "Gray", solid=True, surface="MildSteel_10mm"),
        cube("Fast", [10, 1, 6], [0.5, 0.5, 0.5]),
        cube("Lift", [8, -0.1, -6], [3, 0.2, 3], solid=True),
        {"name": "Secret", "primitive": "sphere", "materials": ["Gray"], "pos": [-2, 1, 3], "scale": [0.5, 0.5, 0.5], "hidden": True},
        {"name": "Blinker", "pos": [-8, 0, 0]},
        {"name": "Bulb", "parent": 8, "primitive": "sphere", "materials": ["Gray"], "pos": [0, 1.5, 0], "scale": [0.3, 0.3, 0.3]},
        {"name": "Lamp", "pos": [-8, 3, 0], "light": {"type": "point", "range": 6, "intensity": 2}},
        cube("Flyer", [12, 1, -12], [1, 1, 1], solid=True),
        cube("Backstop", [14, 1.3, 0], [2, 2, 0.3], "Gray", solid=True, surface="MildSteel_10mm"),
    ],
    "motions": [
        {"node": 1, "length": 2, "sweep": [-6.25, 0.75, 5.75, -3.75, 1.25, 6.25], "tracks": [{"node": 1, "pos": [[0, -6, 1, 6], [2, -4, 1, 6]]}]},
        {"node": 2, "length": 1, "plays": "thereAndBack", "tracks": [{"node": 2, "pos": [[0, 6, 1, 6], [1, 8, 1, 6]]}]},
        {"node": 3, "length": 4, "plays": "loop", "tracks": [{"node": 3, "rot": [[0, 0, 0, 0, 1], [1] + Q90, [2] + Q180, [3] + Q270, [4, 0, 0, 0, -1]]}]},
        {"node": 4, "length": 2, "plays": "pingPong", "tracks": [{"node": 4, "pos": [[0, -1, 1.3, 6], [2, 1, 1.3, 6]]}]},
        {"node": 5, "length": 2, "speed": 2, "tracks": [{"node": 5, "pos": [[0, 10, 1, 6], [2, 12, 1, 6]]}]},
        {"node": 6, "length": 8, "plays": "loop", "tracks": [{"node": 6, "pos": [
            [0, 8, -0.1, -6], [2, 8, -0.1, -6], [4, 8, 1.9, -6], [6, 8, 1.9, -6], [8, 8, -0.1, -6]]}]},
        {"node": 8, "length": 1, "plays": "loop", "tracks": [{"node": 9, "active": [[0, 1], [0.5, 0]]}]},
        {"node": 10, "length": 2, "plays": "loop", "tracks": [{"node": 10, "lightIntensity": [[0, 1], [1, 5], [2, 1]]}]},
        {"node": 11, "length": 10, "tracks": [{"node": 11, "pos": [[0, 12, 1, -12], [10, 12, 150, -12]]}]},
    ],
}



def tone(seconds, hz, volume=0.3, rate=22050):
    """a WAV file of one tone, 16-bit mono, for the level sounds"""
    n = int(seconds * rate)
    data = b"".join(struct.pack("<h", int(32767 * volume * math.sin(2 * math.pi * hz * i / rate))) for i in range(n))
    return (b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 1, rate, rate * 2, 2, 16)
            + b"data" + struct.pack("<I", len(data)) + data)


SOUND_FILES = {"snd/alarm.wav": tone(0.25, 880), "snd/hum.wav": tone(0.5, 110, 0.2)}

# the seven examples of the guide, one level (the suite levels-signals loads it from package_motion): a door that opens as
# you walk up, a door with a button, a lift, a pop-up target, a light switch, a target on a rail, a timed gate, an alarm,
# and a teleporter pad. SelfTestLevelSignals.cs names the same node indexes and signals
def empty(name, pos, **more):
    n = {"name": name, "pos": pos}
    n.update(more)
    return n


EXAMPLES = {
    "id": "SignalYard", "name": "Test Signal Yard", "description": "The guide's examples of signals for TubeKit's test.",
    "spawn": {"pos": [0, 0, 0]}, "vendo": {"pos": [-4, 0, -3]}, "surface": "Concrete_Solid",
    "nodes": [
        cube("Floor", [0, -0.5, 0], [40, 1, 40], solid=True),                                    # 0
        cube("Walk Door", [-6, 1.25, 8], [2, 2.5, 0.2], "Gray", solid=True),                    # 1
        empty("Walk Door Zone", [-6, 0, 6]),                                                     # 2
        cube("Button Door", [0, 1.25, 12], [2, 2.5, 0.2], "Gray", solid=True),                  # 3
        cube("Button", [2, 1.2, 10], [0.15, 0.15, 0.05], solid=True),                            # 4
        empty("Lift", [8, 0, 8]),                                                                # 5
        cube("Lift Floor", [0, -0.1, 0], [3, 0.2, 3], solid=True, parent=5),                     # 6
        empty("Lift Zone", [0, 0, 0], parent=5),                                                 # 7
        cube("Pop Target", [-3, -0.5, 14], [0.6, 0.8, 0.05], "Gray", solid=True),               # 8
        cube("Switch", [4, 1.2, 4], [0.1, 0.15, 0.05], solid=True),                              # 9
        empty("Lamp", [4, 3, 6], light={"type": "point", "range": 6, "intensity": 2}),           # 10
        {"name": "Bulb", "parent": 10, "primitive": "sphere", "materials": ["Gray"], "scale": [0.2, 0.2, 0.2]},  # 11
        cube("Rail Target", [-3, 1.3, 16], [0.6, 0.8, 0.05], "Gray", solid=True),               # 12
        cube("Gate", [-10, 1.25, 4], [0.2, 2.5, 3], "Gray", solid=True),                        # 13
        empty("Alarm Line", [0, 0, 2]),                                                          # 14
        empty("Alarm Light", [0, 3, 2], light={"type": "point", "range": 8, "color": [1, 0.1, 0.1], "intensity": 3}),  # 15
        {"name": "Alarm Sign", "primitive": "sphere", "materials": ["Gray"], "pos": [1, 2.5, 2], "scale": [0.3, 0.3, 0.3], "hidden": True},  # 16
        cube("Pad", [-10, 0.05, -6], [1, 0.1, 1], solid=True),                                   # 17
        empty("Pad Zone", [-10, 0, -6]),                                                         # 18
        empty("Pad End", [10, 0, -6], rot=[0, -0.7071068, 0, 0.7071068]),                        # 19
        empty("Speaker", [0, 2.5, 2]),                                                           # 20
        empty("Hum", [-4, 1, -2]),                                                               # 21
    ],
    "sounds": [
        {"node": 20, "file": "snd/alarm.wav", "loop": True, "minDistance": 2, "maxDistance": 40},
        {"node": 21, "file": "snd/hum.wav", "playOnLoad": True, "loop": True, "volume": 0.3, "spatial": 0, "rolloff": "linear", "spread": 90},
    ],
    "motions": [
        {"node": 1, "length": 0.6, "starts": "signal", "tracks": [{"node": 1, "pos": [[0, -6, 1.25, 8], [0.6, -8, 1.25, 8]]}]},
        {"node": 3, "length": 0.6, "starts": "signal", "tracks": [{"node": 3, "pos": [[0, 0, 1.25, 12], [0.6, 2, 1.25, 12]]}]},
        {"node": 4, "length": 0.3, "starts": "signal", "plays": "thereAndBack", "tracks": [{"node": 4, "pos": [[0, 2, 1.2, 10], [0.3, 2, 1.2, 10.03]]}]},
        {"node": 5, "length": 2, "starts": "signal", "tracks": [{"node": 5, "pos": [[0, 8, 0, 8], [2, 8, 2, 8]]}]},
        {"node": 8, "length": 0.5, "tracks": [{"node": 8, "pos": [[0, -3, -0.5, 14], [0.5, -3, 1, 14]]}]},
        {"node": 12, "length": 3, "plays": "pingPong", "tracks": [{"node": 12, "pos": [[0, -3, 1.3, 16], [3, 3, 1.3, 16]]}]},
        {"node": 13, "length": 1, "starts": "signal", "tracks": [{"node": 13, "pos": [[0, -10, 1.25, 4], [1, -10, 3.75, 4]]}]},
        {"node": 15, "length": 1, "starts": "signal", "plays": "loop", "tracks": [{"node": 15, "lightOn": [[0, 1], [0.5, 0]]}]},
    ],
    "triggers": [
        {"node": 2, "when": "enter", "send": "door open", "zone": {"shape": "box", "center": [0, 1.25, 0], "size": [4, 2.5, 3]}},
        {"node": 2, "when": "leave", "send": "door close", "zone": {"shape": "box", "center": [0, 1.25, 0], "size": [4, 2.5, 3]}},
        {"node": 4, "when": "touch", "send": "door"},
        {"node": 4, "when": "shot", "send": "door"},
        {"node": 7, "when": "enter", "delay": 1, "send": "lift", "zone": {"shape": "box", "center": [0, 1, 0], "size": [2.6, 2, 2.6]}},
        {"node": 8, "when": "shot", "send": "t1 down"},
        {"node": 8, "when": "start", "delay": 3, "send": "t1 up"},
        {"node": 9, "when": "touch", "send": "lamp"},
        {"node": 13, "when": "load", "repeat": 10, "send": "gate"},
        {"node": 14, "when": "enter", "once": True, "send": "alarm", "zone": {"shape": "box", "center": [0, 1, 0], "size": [6, 2, 0.2]}},
        {"node": 18, "when": "enter", "send": "beam", "zone": {"shape": "capsule", "center": [0, 1, 0], "radius": 0.5, "height": 2}},
    ],
    "listeners": [
        {"node": 1, "signal": "door open", "do": "play"},
        {"node": 1, "signal": "Door Close", "do": "reverse"},
        {"node": 4, "signal": "door", "do": "play"},
        {"node": 3, "signal": "door", "do": "toggle"},
        {"node": 5, "signal": "lift", "do": "toggle"},
        {"node": 8, "signal": "t1 down", "do": "reverse"},
        {"node": 8, "signal": "t1 up", "do": "play"},
        {"node": 10, "signal": "lamp", "do": "toggleShown"},
        {"node": 13, "signal": "gate", "do": "toggle"},
        {"node": 15, "signal": "alarm", "do": "play"},
        {"node": 16, "signal": "alarm", "do": "show"},
        {"node": 12, "signal": "alarm", "do": "stop"},
        {"node": 16, "signal": "gate", "do": "hide"},
        {"node": 19, "signal": "beam", "do": "teleport"},
        {"node": 20, "signal": "alarm", "do": "playSound"},
        {"node": 20, "signal": "quiet", "do": "stopSound"},
    ],
}


def trig(**over):
    t = {"node": 1, "when": "shot", "send": "go"}
    t.update(over)
    return {k: v for k, v in t.items() if v is not None}


SIG_NODES = [FLOOR, DOOR, {"name": "Empty", "pos": [0, 0, 5]}]

CASES = {
    "warn_sound_missing": {
        "levels": top([level("Quiet", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/gone.wav"}])], version=2),
        "expected": {"error": None, "levels": ["Quiet"], "skipped": [],
                     "warnings": ["Quiet: sounds[0].file: the file snd/gone.wav is missing, so this sound is left out."]},
    },
    "skips_sounds": {
        "levels": top([
            level("Good", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "rolloff": "linear"}], listeners=[{"node": 2, "signal": "go", "do": "playSound"}]),
            level("SoundsNotList", nodes=SIG_NODES, sounds={}),
            level("NoFile", nodes=SIG_NODES, sounds=[{"node": 2}]),
            level("FileKind", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.mp3"}]),
            level("FilePath", nodes=SIG_NODES, sounds=[{"node": 2, "file": "../alarm.wav"}]),
            level("Volume", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "volume": 2}]),
            level("Pitch", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "pitch": -1}]),
            level("Spatial", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "spatial": 1.5}]),
            level("MinDistance", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "minDistance": 0}]),
            level("MaxDistance", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "minDistance": 5, "maxDistance": 5}]),
            level("Rolloff", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "rolloff": "custom"}]),
            level("Spread", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav", "spread": 400}]),
            level("SoundNode", nodes=SIG_NODES, sounds=[{"node": 8, "file": "snd/alarm.wav"}]),
            level("TwoSounds", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav"}, {"node": 2, "file": "snd/alarm.wav"}]),
            level("PlayNoSound", nodes=SIG_NODES, listeners=[{"node": 2, "signal": "go", "do": "playSound"}]),
            level("TooManySounds", nodes=SIG_NODES, sounds=[{"node": 2, "file": "snd/alarm.wav"}] * 65),
        ], version=2),
        "files": {"snd/alarm.wav": SOUND_FILES["snd/alarm.wav"]},
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["SoundsNotList", "sounds: must be a list."],
            ["NoFile", "sounds[0].file: is required."],
            ["FileKind", "sounds[0].file: must be a .wav or .ogg file inside the package, with forward slashes."],
            ["FilePath", "sounds[0].file: must be a .wav or .ogg file inside the package, with forward slashes."],
            ["Volume", "sounds[0].volume: must be from 0 to 1."],
            ["Pitch", "sounds[0].pitch: must be from 0.1 to 3."],
            ["Spatial", "sounds[0].spatial: must be from 0 to 1."],
            ["MinDistance", "sounds[0].minDistance: must be above 0."],
            ["MaxDistance", "sounds[0].maxDistance: must be above minDistance, 5."],
            ["Rolloff", "sounds[0].rolloff: must be one of logarithmic or linear."],
            ["Spread", "sounds[0].spread: must be from 0 to 360."],
            ["SoundNode", "sounds[0].node: must be the index of a node."],
            ["TwoSounds", "sounds[1].node: nodes[2] has a sound already, sounds[0]."],
            ["PlayNoSound", "listeners[0].do: nodes[2] has no sound to play."],
            ["TooManySounds", "sounds: a level has at most 64 sounds, and this one has 65."],
        ], "warnings": []},
    },
    "ok_examples": {
        "levels": top([EXAMPLES], version=2, minReader=2),
        "files": SOUND_FILES,
        "expected": {"error": None, "levels": ["SignalYard"], "skipped": [], "warnings": []},
    },
    # an action a later TubeKit knows: the listener is left out with a warning, and the level reads
    "warn_unknown_action": {
        "levels": top([level("Later", nodes=NODES, motions=[DOOR_MOTION], listeners=[
            {"node": 1, "signal": "go", "do": "explode"}, {"node": 1, "signal": "go", "do": "play"}])], version=2),
        "expected": {"error": None, "levels": ["Later"], "skipped": [],
                     "warnings": ["Later: listeners[0].do: the action explode is not known to this TubeKit, so this listener is left out."]},
    },
    "skips_signals": {
        "levels": top([
            level("Good", nodes=SIG_NODES, motions=[DOOR_MOTION], triggers=[trig()], listeners=[{"node": 1, "signal": "go", "do": "toggle"}]),
            level("TrigNotList", nodes=SIG_NODES, triggers={}),
            level("When", nodes=SIG_NODES, triggers=[trig(when="smell")]),
            level("NoSend", nodes=SIG_NODES, triggers=[trig(send=None)]),
            level("BadName", nodes=SIG_NODES, triggers=[trig(send=" go")]),
            level("LongName", nodes=SIG_NODES, triggers=[trig(send="x" * 41)]),
            level("NoIn", nodes=SIG_NODES, triggers=[trig(when="signal")]),
            level("Delay", nodes=SIG_NODES, triggers=[trig(delay=4000)]),
            level("RepeatSmall", nodes=SIG_NODES, triggers=[trig(when="load", repeat=0.05)]),
            level("RepeatKind", nodes=SIG_NODES, triggers=[trig(repeat=2)]),
            level("Once", nodes=SIG_NODES, triggers=[trig(once=1)]),
            level("NoZone", nodes=SIG_NODES, triggers=[trig(node=2, when="enter")]),
            level("ZoneShape", nodes=SIG_NODES, triggers=[trig(node=2, when="enter", zone={"shape": "cone"})]),
            level("ZoneSize", nodes=SIG_NODES, triggers=[trig(node=2, when="enter", zone={"shape": "box", "size": [1, 0, 1]})]),
            level("ZoneRadius", nodes=SIG_NODES, triggers=[trig(node=2, when="leave", zone={"shape": "sphere", "radius": 0})]),
            level("ZoneAxis", nodes=SIG_NODES, triggers=[trig(node=2, when="leave", zone={"shape": "capsule", "radius": 1, "height": 2, "axis": 3})]),
            level("TrigNode", nodes=SIG_NODES, triggers=[trig(node=5)]),
            level("ShotNothing", nodes=SIG_NODES, triggers=[trig(node=2)]),
            level("TouchNothing", nodes=SIG_NODES, triggers=[trig(node=2, when="touch")]),
            level("EndNoMotion", nodes=SIG_NODES, triggers=[trig(when="end")]),
            level("TooManyTriggers", nodes=SIG_NODES, triggers=[trig()] * 257),
            level("ListenNode", nodes=SIG_NODES, listeners=[{"node": 9, "signal": "go", "do": "show"}]),
            level("ListenName", nodes=SIG_NODES, listeners=[{"node": 1, "signal": "go!", "do": "show"}]),
            level("ListenWord", nodes=SIG_NODES, listeners=[{"node": 1, "signal": "go", "do": "play it"}]),
            level("ListenNoDo", nodes=SIG_NODES, listeners=[{"node": 1, "signal": "go"}]),
            level("PlayNoMotion", nodes=SIG_NODES, listeners=[{"node": 2, "signal": "go", "do": "play"}]),
            level("TooManyListeners", nodes=SIG_NODES, listeners=[{"node": 1, "signal": "go", "do": "show"}] * 513),
        ], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["TrigNotList", "triggers: must be a list."],
            ["When", "triggers[0].when: must be one of enter, leave, touch, shot, load, signal, end, or start."],
            ["NoSend", "triggers[0].send: is required."],
            ["BadName", "triggers[0].send: must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."],
            ["LongName", "triggers[0].send: must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."],
            ["NoIn", "triggers[0].in: is required."],
            ["Delay", "triggers[0].delay: must be from 0 to 3600."],
            ["RepeatSmall", "triggers[0].repeat: must be 0, or from 0.1 to 3600."],
            ["RepeatKind", "triggers[0].repeat: repeats only for load and signal."],
            ["Once", "triggers[0].once: must be true or false."],
            ["NoZone", "triggers[0].zone: is required."],
            ["ZoneShape", "triggers[0].zone.shape: must be one of box, sphere, or capsule."],
            ["ZoneSize", "triggers[0].zone.size: must be 3 numbers above 0."],
            ["ZoneRadius", "triggers[0].zone.radius: must be above 0."],
            ["ZoneAxis", "triggers[0].zone.axis: must be from 0 to 2."],
            ["TrigNode", "triggers[0].node: must be the index of a node."],
            ["ShotNothing", "triggers[0].when: nodes[2] has no collider to shoot."],
            ["TouchNothing", "triggers[0].when: nodes[2] has no collider to touch."],
            ["EndNoMotion", "triggers[0].when: nodes[1] has no motion."],
            ["TooManyTriggers", "triggers: a level has at most 256 triggers, and this one has 257."],
            ["ListenNode", "listeners[0].node: must be the index of a node."],
            ["ListenName", "listeners[0].signal: must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores."],
            ["ListenWord", "listeners[0].do: must be an action's word, such as play or show."],
            ["ListenNoDo", "listeners[0].do: is required."],
            ["PlayNoMotion", "listeners[0].do: nodes[2] has no motion to play."],
            ["TooManyListeners", "listeners: a level has at most 512 listeners, and this one has 513."],
        ], "warnings": []},
    },
    "ok_yard": {
        "levels": top([YARD], version=2, minReader=2),
        "expected": {"error": None, "levels": ["MotionYard"], "skipped": [], "warnings": []},
    },
    "ok_door": {
        "levels": top([level("Door", nodes=NODES, motions=[DOOR_MOTION])], version=2, minReader=2),
        "expected": {"error": None, "levels": ["Door"], "skipped": [], "warnings": []},
    },
    "ok_rig": {
        "levels": top([level("Rig", nodes=RIG, motions=RIG_MOTIONS)], version=2, minReader=2),
        "expected": {"error": None, "levels": ["Rig"], "skipped": [], "warnings": []},
    },
    # no motions at all, an empty list, and a node that is shown: nothing for the feature
    "ok_none": {
        "levels": top([level("Plain"), level("Empty", motions=[], nodes=[dict(FLOOR, hidden=False)])], version=2),
        "expected": {"error": None, "levels": ["Plain", "Empty"], "skipped": [], "warnings": []},
    },
    "skips": {
        "levels": top([
            level("Good", nodes=NODES, motions=[DOOR_MOTION]),
            level("NotList", nodes=NODES, motions={"node": 1}),
            level("NotObject", nodes=NODES, motions=[3]),
            level("NoNode", nodes=NODES, motions=[{"length": 1, "tracks": [track()]}]),
            level("NoLength", nodes=NODES, motions=[{"node": 1, "tracks": [track()]}]),
            level("Short", nodes=NODES, motions=[motion(length=0.001)]),
            level("Long", nodes=NODES, motions=[motion(length=601)]),
            level("Starts", nodes=NODES, motions=[motion(starts="now")]),
            level("Plays", nodes=NODES, motions=[motion(plays="bounce")]),
            level("Speed", nodes=NODES, motions=[motion(speed=0)]),
            level("NoTracks", nodes=NODES, motions=[motion(tracks=[])]),
            level("NoChannel", nodes=NODES, motions=[motion(tracks=[{"node": 1}])]),
            level("NoKeys", nodes=NODES, motions=[motion(tracks=[track(pos=[])])]),
            level("KeysNotList", nodes=NODES, motions=[motion(tracks=[track(pos=5)])]),
            level("KeyWidth", nodes=NODES, motions=[motion(tracks=[track(pos=[[0, 1, 2]])])]),
            level("KeyTime", nodes=NODES, motions=[motion(tracks=[track(pos=[[0, 0, 0, 0], [1.5, 0, 1, 0]])])]),
            level("KeyOrder", nodes=NODES, motions=[motion(tracks=[track(pos=[[0.5, 0, 0, 0], [0.5, 0, 1, 0]])])]),
            level("KeyRot", nodes=NODES, motions=[motion(tracks=[track(pos=None, rot=[[0, 0, 0, 0, 2]])])]),
            level("KeyActive", nodes=NODES, motions=[motion(tracks=[track(pos=None, active=[[0, 0.5]])])]),
            level("KeyScale", nodes=NODES, motions=[motion(tracks=[track(pos=None, scale=[[0, 1, 0, 1]])])]),
            level("Sweep", nodes=NODES, motions=[motion(sweep=[0, 0, 0, -1, 1, 1])]),
            level("NodeIndex", nodes=NODES, motions=[motion(node=7)]),
            level("TrackIndex", nodes=NODES, motions=[motion(tracks=[track(node=9)])]),
            level("TrackOutside", nodes=NODES, motions=[motion(tracks=[track(node=0)])]),
            level("TwoMotions", nodes=NODES, motions=[motion(), motion()]),
            level("TwoTracks", nodes=RIG, motions=[motion(node=1, tracks=[track(node=2)]), motion(node=2, tracks=[track(node=2)])]),
            level("NoLight", nodes=NODES, motions=[motion(tracks=[track(pos=None, lightIntensity=[[0, 1]])])]),
            level("LightNegative", nodes=RIG, motions=[motion(node=3, tracks=[track(node=3, pos=None, lightColor=[[0, 1, -1, 0]])])]),
            level("Hidden", nodes=[FLOOR, dict(DOOR, hidden="yes")]),
            level("TooMany", nodes=NODES, motions=[motion()] * 201),
        ], version=2),
        "expected": {"error": None, "levels": ["Good"], "skipped": [
            ["NotList", "motions: must be a list."],
            ["NotObject", "motions[0]: must be an object."],
            ["NoNode", "motions[0].node: is required."],
            ["NoLength", "motions[0].length: is required."],
            ["Short", "motions[0].length: must be from 0.01 to 600."],
            ["Long", "motions[0].length: must be from 0.01 to 600."],
            ["Starts", "motions[0].starts: must be one of load or signal."],
            ["Plays", "motions[0].plays: must be one of once, thereAndBack, loop, or pingPong."],
            ["Speed", "motions[0].speed: must be from 0.05 to 20."],
            ["NoTracks", "motions[0].tracks: must have from 1 to 256 tracks."],
            ["NoChannel", "motions[0].tracks[0]: must have at least one channel: pos, rot, scale, active, lightOn, lightIntensity, or lightColor."],
            ["NoKeys", "motions[0].tracks[0].pos: must have at least one key."],
            ["KeysNotList", "motions[0].tracks[0].pos: must be a list of keys."],
            ["KeyWidth", "motions[0].tracks[0].pos[0]: must be 4 numbers."],
            ["KeyTime", "motions[0].tracks[0].pos[1]: its time must be from 0 to the motion's length, 1."],
            ["KeyOrder", "motions[0].tracks[0].pos[1]: its time must come after the key before it."],
            ["KeyRot", "motions[0].tracks[0].rot[0]: must be a time and a rotation: 4 numbers of length 1."],
            ["KeyActive", "motions[0].tracks[0].active[0]: its value must be 0 or 1."],
            ["KeyScale", "motions[0].tracks[0].scale[0]: its scale must have no 0."],
            ["Sweep", "motions[0].sweep: must be 6 numbers: the lowest x, y, and z, then the highest."],
            ["NodeIndex", "motions[0].node: must be the index of a node."],
            ["TrackIndex", "motions[0].tracks[0].node: must be the index of a node."],
            ["TrackOutside", "motions[0].tracks[0].node: must be the motion's node or a node under it."],
            ["TwoMotions", "motions[1].node: nodes[1] has a motion already, motions[0]."],
            ["TwoTracks", "motions[1].tracks[0].node: nodes[2] is moved by another track already, motions[0].tracks[0]."],
            ["NoLight", "motions[0].tracks[0].lightIntensity: nodes[1] has no light."],
            ["LightNegative", "motions[0].tracks[0].lightColor[0]: its values must be 0 or more."],
            ["Hidden", "nodes[1].hidden: must be true or false."],
            ["TooMany", "motions: a level has at most 200 motions, and this one has 201."],
        ], "warnings": []},
    },
}
