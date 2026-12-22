"""Sound replacement offline: the reader of sounds.json in C# (src\\Sounds\\Backend\\SoundFile.cs, run on RETUBED's
.NET) and its Python twin (python\\tubekit_py\\soundpkg.py) on the same files give the same result, message for message;
the choice between replacements, the sound keys, and the WAV header reader (SoundsOffline.cs checks); the
tubekit.py sounds command; and the content listing's sounds page. What needs the game (the patch, the playback, the
names) is checked in the game by the test mod in tests\\sounds\\mod.

    set TUBEKIT_RETUBED=C:\\RETUBED
    python tests\\sounds\\test_sounds.py

The vectors are written here into a fresh folder at each run, sound files included, so nothing of the game is in them.
"""
import json
import math
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(HERE, "..", "tasks"))
sys.path.insert(0, os.path.join(ROOT, "python"))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import _cs  # noqa: E402
from tubekit_py import soundpkg  # noqa: E402

SOURCES = ("Sounds/Backend/SoundFile.cs", "Sounds/Backend/SoundRules.cs", "Items/Backend/PackageJson.cs")
EV = "event:/Test/Shot"
ID = "{01234567-89ab-cdef-0123-456789abcdef}"


def wav(channels=1, rate=48000, bits=16, frames=4800, fmt=1, tone=True):
    block = channels * bits // 8
    if tone and bits == 16 and fmt == 1:
        data = b"".join(struct.pack("<h", int(8000 * math.sin(2 * math.pi * 440 * i / rate))) * channels for i in range(frames))
    else:
        data = bytes(frames * block)
    return (b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE" + b"fmt " +
            struct.pack("<IHHIIHH", 16, fmt, channels, rate, rate * block, block, bits) + b"data" + struct.pack("<I", len(data)) + data)


FILES = {
    "good.wav": wav(),
    "good2.wav": wav(frames=9600),
    "stereo.wav": wav(channels=2),
    "adpcm.wav": wav(bits=4, fmt=2, frames=200),
    "text.wav": b"this is not a sound file at all, only text",
    "sfx/deep.wav": wav(rate=44100, frames=44100),
    "loop.ogg": b"OggS\x00\x02" + bytes(8) + b"\x01vorbis" + bytes(40),
}


def doc(entries, **top):
    d = {"format": "tubekit.sounds", "version": 1}
    d.update(top)
    d["replace"] = entries
    return json.dumps(d, indent=1)


VECTORS = {
    "ok_full": doc([
        {"sound": EV, "files": ["good.wav", "good2.wav", "sfx/deep.wav"], "items": ["own:MyPistol", "G17Gen3"],
         "volume": [0.8, 1.0], "pitch": [0.95, 1.05], "priority": 2, "note": "my pistol"},
        {"sound": ID, "files": "loop.ogg", "loop": True, "levels": ["Sandbox_IndoorRange"], "minDistance": 1, "maxDistance": 40},
        {"sound": EV, "mode": "mute", "surfaces": ["Metal"]},
        {"sound": EV, "mode": "layer", "files": ["good.wav"], "line": "Line_01", "loop": "auto"},
    ], producer="written by hand"),
    "messages": doc([
        {"sound": EV, "files": ["stereo.wav"], "extra": 1},
        {"sound": EV, "mode": "mute", "files": ["good.wav"], "loop": False},
        {"sound": EV, "files": ["good.wav"]},
        {"sound": EV, "files": ["good2.wav"]},
    ], unknownTop=True),
    "errors": doc([
        "not an object",
        {"files": ["good.wav"]},
        {"sound": 5},
        {"sound": "Shot", "files": ["good.wav"]},
        {"sound": EV},
        {"sound": EV, "files": ["missing.wav"]},
        {"sound": EV, "files": ["adpcm.wav", "text.wav"]},
        {"sound": EV, "files": ["..\\good.wav"]},
        {"sound": EV, "files": ["../good.wav"]},
        {"sound": EV, "files": ["C:/good.wav"]},
        {"sound": EV, "files": ["good.mp3"]},
        {"sound": EV, "files": ["good.wav"], "items": ["own:My Pistol", "extref://bad", "a b"]},
        {"sound": EV, "files": ["good.wav"], "levels": ["bad level"], "surfaces": ["Not-A-Name"], "line": ""},
        {"sound": EV, "files": ["good.wav"], "volume": [1.2, 0.8], "pitch": 8},
        {"sound": EV, "files": ["good.wav"], "volume": "loud", "pitch": [1, 2, 3]},
        {"sound": EV, "files": ["good.wav"], "minDistance": 50, "maxDistance": 10},
        {"sound": EV, "files": ["good.wav"], "minDistance": 0, "maxDistance": "far"},
        {"sound": EV, "files": ["good.wav"], "mode": "replace all", "loop": "sometimes", "priority": 1.5},
        {"sound": EV, "files": [1, 2]},
        {"sound": EV, "files": ["good.wav"], "line": 7},
    ]),
    "err_format": json.dumps({"format": "tubekit.items", "version": 1, "replace": []}),
    "err_version": json.dumps({"format": "tubekit.sounds", "version": 0, "replace": []}),
    "err_min_reader": json.dumps({"format": "tubekit.sounds", "version": 2, "minReader": 2, "replace": []}),
    "err_replace": json.dumps({"format": "tubekit.sounds", "version": 1, "replace": {}}),
    "err_not_object": json.dumps([1, 2]),
    "err_json": '{"format": "tubekit.sounds", "version": 1, "replace": [}',
    "err_duplicate_key": '{"format": "tubekit.sounds", "format": "tubekit.sounds", "version": 1, "replace": []}',
    "empty": doc([]),
}


def write_vectors(folder):
    for name, data in FILES.items():
        p = os.path.join(folder, name.replace("/", os.sep))
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "wb") as f:
            f.write(data)
    for name, text in VECTORS.items():
        with open(os.path.join(folder, name + ".sounds.json"), "w", encoding="utf-8", newline="\n") as f:
            f.write(text)


def python_line(folder, name):
    with open(os.path.join(folder, name + ".sounds.json"), encoding="utf-8") as f:
        d = soundpkg.read(f.read(), lambda rel: soundpkg.inspect_file(os.path.join(folder, rel.replace("/", os.sep))))
    return {"name": name, "error": d["error"], "messages": d["messages"], "specs": [{
        "index": s["index"], "sound": s["sound"], "valid": s["valid"], "files": s["files"], "items": s["items"],
        "levels": s["levels"], "surfaces": s["surfaces"], "line": s["line"], "mode": s["mode"], "loop": s["loop"],
        "volume": s["volume"], "pitch": s["pitch"], "minDistance": s["minDistance"], "maxDistance": s["maxDistance"],
        "priority": s["priority"],
        "specificity": sum(1 for k in ("items", "levels", "surfaces") if s[k]) + (1 if s["line"] is not None else 0),
        "seconds": [round(i["seconds"], 4) for i in s["fileInfo"]]} for s in d["specs"]]}


class PythonChecker(unittest.TestCase):
    """the Python twin alone: runs without RETUBED"""

    def setUp(self):
        self.tmp = tempfile.mkdtemp(prefix="tk_sounds_")
        self.addCleanup(shutil.rmtree, self.tmp, True)
        write_vectors(self.tmp)

    def test_full_file_reads(self):
        line = python_line(self.tmp, "ok_full")
        self.assertIsNone(line["error"])
        self.assertEqual([m for m in line["messages"] if m[0] == "error"], [])
        self.assertEqual([s["valid"] for s in line["specs"]], [True] * 4)
        first = line["specs"][0]
        self.assertEqual(first["specificity"], 1)
        self.assertEqual(first["seconds"], [0.1, 0.2, 1.0])
        self.assertEqual(line["specs"][1]["loop"], "on")
        self.assertEqual(line["specs"][1]["files"], ["loop.ogg"])
        self.assertEqual(line["specs"][3]["specificity"], 1)

    def test_errors_name_their_entry(self):
        line = python_line(self.tmp, "errors")
        self.assertIsNone(line["error"])
        self.assertTrue(all(not s["valid"] for s in line["specs"]), [s["index"] for s in line["specs"] if s["valid"]])
        texts = [t for sev, t in line["messages"] if sev == "error"]
        for want in ['replace[0]: must be an object.', 'replace[1]: "sound" is missing.', 'replace[2]: "sound" must be text.',
                     'replace[4]: "files" must name at least one sound file, unless "mode" is "mute".',
                     'replace[5]: the file "missing.wav" was not found. Put it beside sounds.json, or fix its path.',
                     'replace[6]: the file "adpcm.wav" cannot be played: its encoding is not PCM or float. Save it as 16-bit PCM.',
                     'replace[6]: the file "text.wav" cannot be played: it is not a WAV file.',
                     'replace[7]: the file "..\\good.wav" must use forward slashes (/).',
                     'replace[8]: the file "../good.wav" must stay inside the folder of sounds.json.',
                     'replace[10]: the file "good.mp3" must be a .wav or .ogg file.',
                     'replace[15]: "minDistance" must be below "maxDistance".']:
            self.assertIn(want, texts)

    def test_messages(self):
        line = python_line(self.tmp, "messages")
        self.assertIn(["warning", 'sounds.json: the field "unknownTop" is not known and is ignored.'], line["messages"])
        self.assertIn(["note", 'replace[0]: the file "stereo.wav" has 2 channels. A sound in the world is placed best from one '
                               'channel (mono).'], line["messages"])
        self.assertIn(["warning", 'replace[1]: mode "mute" plays nothing, so its files are ignored.'], line["messages"])
        self.assertIn(["warning", 'replace[3]: replace[2] replaces the same sound for the same items, levels, surfaces, and line. '
                                  'replace[3] is used.'], line["messages"])
        self.assertTrue(all(s["valid"] for s in line["specs"]))

    def test_file_errors(self):
        for name, start in [("err_format", 'sounds.json: "format" must be "tubekit.sounds".'),
                            ("err_version", 'sounds.json: "version" must be a whole number'),
                            ("err_min_reader", "sounds.json: this file needs a newer TubeKit (sound file format 2)."),
                            ("err_replace", 'sounds.json: "replace" must be a list.'),
                            ("err_not_object", "sounds.json: the file must be one JSON object."),
                            ("err_json", "sounds.json: not valid JSON"), ("err_duplicate_key", "sounds.json: not valid JSON")]:
            self.assertTrue((python_line(self.tmp, name)["error"] or "").startswith(start), name)

    def test_command(self):
        folder = os.path.join(self.tmp, "mod")
        os.makedirs(folder)
        shutil.copy2(os.path.join(self.tmp, "good.wav"), folder)
        with open(os.path.join(folder, "sounds.json"), "w", encoding="utf-8") as f:
            f.write(doc([{"sound": EV, "files": ["good.wav"]}]))
        tk = os.path.join(ROOT, "tools", "tubekit.py")
        r = subprocess.run([sys.executable, tk, "sounds", folder], capture_output=True, encoding="utf-8", errors="replace")
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        self.assertIn("1 of 1 sound replacement(s) can be used.", r.stdout)
        with open(os.path.join(folder, "sounds.json"), "w", encoding="utf-8") as f:
            f.write(doc([{"sound": EV, "files": ["gone.wav"]}]))
        r = subprocess.run([sys.executable, tk, "sounds", os.path.join(folder, "sounds.json")], capture_output=True, encoding="utf-8")
        self.assertEqual(r.returncode, 1, r.stdout + r.stderr)
        self.assertIn('error: replace[0]: the file "gone.wav" was not found.', r.stdout)

    def test_content_page(self):
        from tk import content as C
        data = {"format": 1, "kind": "tubekit-content", "complete": True, "retubed": "0.2.19", "game": "v200599",
                "tubekit": "1.0.0", "written": "now", "types": [], "problems": [],
                "kinds": {"sounds": [{"id": EV, "name": "Shot", "source": "game", "soundId": ID, "seconds": 0.4,
                                      "loops": False, "placed": True, "usedBy": ["Audio_GunShot_Test.shots"]}]}}
        out = os.path.join(self.tmp, "pages")
        C.write_pages(data, out)
        with open(os.path.join(out, "sounds.md"), encoding="utf-8") as f:
            page = f.read()
        self.assertIn("| `event:/Test/Shot` | Shot | game | 0.4 |  | yes | Audio_GunShot_Test.shots |", page)


@unittest.skipUnless(_cs.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder that has been set up once")
class SoundsTwins(unittest.TestCase):
    """C# and Python give the same result on every vector, and SoundsOffline's own checks pass"""

    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.mkdtemp(prefix="tk_sounds_cs_")
        cls.vec = os.path.join(cls.tmp, "vectors")
        os.makedirs(cls.vec)
        write_vectors(cls.vec)
        cls.dotnet, cls.dll, cls.env = _cs.compile_test(os.path.join(HERE, "SoundsOffline.cs"), SOURCES, os.path.join(cls.tmp, "bin"))

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, True)

    def test_own_checks(self):
        r = subprocess.run([self.dotnet, self.dll], capture_output=True, encoding="utf-8", errors="replace", env=self.env, timeout=120)
        print(r.stdout)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        self.assertIn(" 0 failed", r.stdout)

    def test_same_as_python(self):
        r = subprocess.run([self.dotnet, self.dll, "read", self.vec], capture_output=True, encoding="utf-8", errors="replace",
                           env=self.env, timeout=120)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        lines = [json.loads(x) for x in r.stdout.splitlines() if x.strip()]
        self.assertEqual(sorted(x["name"] for x in lines), sorted(VECTORS))
        for cs in lines:
            py = python_line(self.vec, cs["name"])
            if cs["error"] is not None or py["error"] is not None:
                # the two JSON readers word a syntax error each their own way: the start is the same
                json_cs, json_py = "not valid JSON" in (cs["error"] or ""), "not valid JSON" in (py["error"] or "")
                self.assertEqual(json_cs, json_py, cs["name"])
                if json_cs:
                    self.assertTrue(cs["error"].startswith("sounds.json: not valid JSON") and py["error"].startswith("sounds.json: not valid JSON"))
                else:
                    self.assertEqual(cs["error"], py["error"], cs["name"])
                continue
            self.assertEqual(cs["messages"], py["messages"], cs["name"])
            self.assertEqual(cs["specs"], py["specs"], cs["name"])


if __name__ == "__main__":
    unittest.main()
