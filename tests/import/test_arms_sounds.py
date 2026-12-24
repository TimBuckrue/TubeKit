"""A converted gun's own sounds (tubekit_py.arms, docs\\PORTING_H3VR.md): each sound of a made-up first-game gun's
audio set with a counterpart on its template, by the template sheet's sound sets, becomes a sound replacement kept to
that gun (and to its magazines for a magazine's sound), its clips written as WAV files beside items.json, and the
replacements in sounds.json, which TubeKit's own checker reads. The shot comes over in place of shotSoundFrom, a
choices file of an earlier run does not hold it back, and the recipe can leave the sounds out. The clips are tones made
here: nothing comes from a real gun or mod."""
import json
import math
import os
import struct
import sys
import types
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from _support import pptr  # noqa: E402
import test_arms_convert as TA  # noqa: E402

from tubekit_py import arms as A  # noqa: E402
from tubekit_py import soundpkg  # noqa: E402
from tubekit_py.unity import level as L  # noqa: E402


def tone(freq, seconds=0.05, rate=44100):
    """a 16-bit mono WAV file of a sine tone"""
    n = int(rate * seconds)
    pcm = b"".join(struct.pack("<h", int(12000 * math.sin(2 * math.pi * freq * i / rate))) for i in range(n))
    return (b"RIFF" + struct.pack("<I", 36 + len(pcm)) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 1, rate, rate * 2, 2, 16)
            + b"data" + struct.pack("<I", len(pcm)) + pcm)


def fake_wav(clip):
    """stands in for decoding a clip: a tone whose pitch comes from the clip's made-up name"""
    return tone(200 + 10 * (sum(clip.m_Name.encode()) % 50)), {"name": clip.m_Name, "channels": 1, "rate": 44100,
                                                               "seconds": 0.05}


def audio_set(b, sounds):
    """a made-up first-game audio set: field -> clip names, each a made-up AudioClip. Its pptr's path ID"""
    fields = {"m_GameObject": pptr(0), "m_Enabled": 1, "m_Name": "MadeUpAudioSet", "Loudness_Primary": 1}
    for field, names in sounds.items():
        clips = []
        for nm in names:
            pid = b._pid()
            _support.FakeObj(b.f, pid, "AudioClip", {"m_Name": nm}, types.SimpleNamespace(m_Name=nm))
            clips.append(pptr(pid))
        fields[field] = {"Clips": clips, "VolumeRange": {"x": 0.9, "y": 1.1}, "PitchRange": {"x": 1.0, "y": 1.0},
                         "ClipLengthRange": {"x": 1.0, "y": 1.0}}
    fields["TriggerReset"] = {"Clips": [], "VolumeRange": {"x": 1.0, "y": 1.0}, "PitchRange": {"x": 1.0, "y": 1.0}}
    pid = b._pid()
    _support.FakeObj(b.f, pid, "MonoBehaviour", fields)
    return pid


SOUNDS = {"Shots_Main": ["MadeUpShot1", "MadeUpShot2"], "Shots_Suppressed": ["MadeUpQuiet"],
          "BoltSlideBack": ["MadeUpBack"], "BoltSlideForward": ["MadeUpForward"], "Safety": ["MadeUpClick"],
          "MagazineIn": ["MadeUpSeat"], "BoltRelease": ["MadeUpRelease"]}


def gun_sounds():
    """the made-up sound sets of a gun template sheet, with made-up names"""
    def s(field, kind, events):
        return {"path": "", "component": "SelfLoadingFirearm", "field": field, "kind": kind, "profile": "Audio_" + kind,
                "events": events}
    return [s("audio_shot", "AudioProfileGunShot", {"shots": "event:/Example/Gun/Shot",
                                                    "shotsSuppressed": "event:/Example/Gun/ShotQuiet"}),
            s("bolts[0].boltAudio", "AudioProfileGunReceiver",
              {"boltSlideBackEmpty": "event:/Example/Gun/Back", "boltSlideBackExtracting": "event:/Example/Gun/Back",
               "boltSlideForwardEmpty": "event:/Example/Gun/Forward",
               "boltSlideForwardChambering": "event:/Example/Gun/ForwardChamber", "boltSlideRearHit": "event:/Example/Gun/Hit"}),
            s("fireControlGroup.selectorAudio", "AudioProfileGunSelector",
              {"forward": "event:/Example/Gun/SelectorUp", "back": "event:/Example/Gun/SelectorDown"}),
            s("safety._audio", "AudioProfileGunSelector", {"forward": "event:/Example/Gun/SafeOn", "back": "event:/Example/Gun/SafeOff"}),
            s("fireControlGroup.triggerAudio", "AudioProfileGunTrigger", {"pull": "event:/Example/Gun/Pull"})]


def write_sheets(folder, gun_id="G17Gen3"):
    TA.made_up_sheets(folder)
    p = os.path.join(folder, "G17Gen3.template.json")
    with open(p, encoding="utf-8") as fh:
        g = json.load(fh)
    g["sounds"] = gun_sounds()
    if gun_id != "G17Gen3":
        g["id"] = gun_id
        p = os.path.join(folder, gun_id + ".template.json")
    with open(p, "w", encoding="utf-8") as fh:
        json.dump(g, fh)
    p = os.path.join(folder, "GPistol_9mm_17rd_Magazine.template.json")
    with open(p, encoding="utf-8") as fh:
        m = json.load(fh)
    m["sounds"] = [{"path": "", "component": "Magazine", "field": "magazineAudio", "kind": "AudioProfileMagazine",
                    "profile": "Audio_Mag", "events": {"magazineSeatEmpty": "event:/Example/Mag/Seat",
                                                       "magazineSeatLoaded": "event:/Example/Mag/SeatFull",
                                                       "magazineInsertLoaded": "event:/Example/Mag/In"}}]
    with open(p, "w", encoding="utf-8") as fh:
        json.dump(m, fh)


class OwnSoundsTest(unittest.TestCase):
    def setUp(self):
        old = A.AU.clip_to_wav
        A.AU.clip_to_wav = fake_wav
        self.addCleanup(setattr, A.AU, "clip_to_wav", old)

    def build(self, gun_spec=None, sheets=True, gun_id="G17Gen3", choices=None, hammer=False, sounds=SOUNDS):
        """choices: a choices file's items, written where the recipe names it before the run"""
        gun_spec = gun_spec or {"source": "s", "prefab": "Pistol"}
        specs = [gun_spec, {"source": "s", "prefab": "Mag"}]
        cv, d = TA.converter(self, items=specs, choices="kept.choices.json" if choices else None)
        if choices:
            with open(os.path.join(d, "kept.choices.json"), "w", encoding="utf-8") as fh:
                json.dump({"format": "tubekit.choices", "version": 1, "calibers": {}, "fits": {}, "items": choices}, fh)
        if sheets:
            cv.sheets = os.path.join(d, "sheets")
            write_sheets(cv.sheets, gun_id)
        cv.arms = A.Plan(cv)
        b = _support.Prefabs()
        gun = TA.pistol(b, family=4100, hammer=hammer, audio=audio_set(b, sounds))
        mag = TA.magazine(b, family=4100)
        lv = L.Level(b.finish())
        for spec, g in ((gun_spec, gun), (specs[1], mag)):
            cv.arms.add(spec, lv, g, None)
        it, why = cv.item(lv, gun, gun_spec)
        self.assertIsNone(why)
        cv.item(lv, mag, specs[1])
        return cv, it, "\n".join(it["_notes"])

    def test_the_guns_sounds_become_replacements_kept_to_it(self):
        cv, it, notes = self.build()
        doc = cv.arms.sounds_doc()
        by = {r["sound"]: r for r in doc["replace"]}
        # the shot with both its clips, a little louder or softer as the first game had it, on this gun only
        self.assertEqual(by["event:/Example/Gun/Shot"], {"sound": "event:/Example/Gun/Shot", "files": ["sounds/MadeUpShot1.wav",
                         "sounds/MadeUpShot2.wav"], "items": ["own:Pistol"], "volume": [0.9, 1.1]})
        self.assertEqual(by["event:/Example/Gun/ShotQuiet"]["files"], ["sounds/MadeUpQuiet.wav"])
        # two template fields that play the same sound: one replacement. Chambering and not: the one forward sound
        self.assertEqual(by["event:/Example/Gun/Back"]["files"], ["sounds/MadeUpBack.wav"])
        self.assertEqual(by["event:/Example/Gun/Forward"]["files"], by["event:/Example/Gun/ForwardChamber"]["files"])
        # the safety goes to the template's safety, not to its fire selector
        self.assertIn("event:/Example/Gun/SafeOn", by)
        self.assertNotIn("event:/Example/Gun/SelectorUp", by)
        # the magazine seating, from the magazine's template sheet, on the gun and on its magazine
        self.assertEqual(by["event:/Example/Mag/SeatFull"]["items"], ["own:Pistol", "own:Mag"])
        self.assertNotIn("event:/Example/Mag/In", by)                 # only the seat
        self.assertNotIn("event:/Example/Gun/Hit", by)
        self.assertEqual(len(doc["replace"]), 9)
        # the files are written beside items.json, and TubeKit's own checker reads the file without a mistake
        for r in doc["replace"]:
            for f in r["files"]:
                with open(os.path.join(cv.out.root, f), "rb") as fh:
                    self.assertEqual(fh.read(4), b"RIFF")
        path = os.path.join(cv.out.root, "sounds.json")
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(doc, fh)
        got = soundpkg.check_file(path)
        self.assertIsNone(got["error"])
        self.assertEqual([m for m in got["messages"] if m[0] != "note"], [])
        self.assertTrue(all(s["valid"] for s in got["specs"]))
        # Hand Work says what went where, what had no counterpart, and what the template keeps
        self.assertIn("sounds: the shot: 2 clips of the first game's Shots_Main in place of the template's "
                      "event:/Example/Gun/Shot", notes)
        self.assertIn("sounds: the magazine seating: 1 clip of the first game's MagazineIn in place of the template's "
                      "event:/Example/Mag/Seat, event:/Example/Mag/SeatFull, and on its magazines", notes)
        self.assertIn("sounds: no counterpart on the template, so left out: BoltRelease", notes)
        self.assertIn("sounds: the template's own still play for the slide or bolt (boltSlideRearHit); the safety or "
                      "selector (forward, back); the trigger (pull); the magazine (magazineInsertLoaded)", notes)
        self.assertIn("sounds: the shot: your clips play in place of the template's whole shot, which also holds the "
                      "game's echo of the room", notes)
        self.assertIn("sound: its own shot from the first game, in place of the template's (sounds.json)", notes)
        self.assertNotIn("its sounds: the template's sounds play", notes)
        self.assertNotIn("shotSoundFrom", it["firearm"])
        self.assertEqual(cv.arms.choices.made["items"]["s:Pistol"]["shotSoundFrom"], "own")
        # a renamed duplicate is named by its new ID
        again = cv.arms.sounds_doc({"Pistol": "Pistol_2"})
        self.assertEqual({tuple(r["items"]) for r in again["replace"]}, {("own:Pistol_2",), ("own:Pistol_2", "own:Mag")})

    def test_the_own_shot_takes_the_place_of_another_calibers_shot(self):
        # a 9x19 gun on a .45 template: without its own shot it would sound like a 9x19 game gun
        spec = {"source": "s", "prefab": "Pistol", "template": "M1911A1"}
        cv, it, notes = self.build(spec, gun_id="M1911A1", hammer=True)
        self.assertNotIn("shotSoundFrom", it["firearm"])
        self.assertIn("event:/Example/Gun/Shot", {r["sound"] for r in cv.arms.sounds_doc()["replace"]})
        # without a shot of its own, the shot of a game gun of its caliber, as before
        cv, it, notes = self.build(spec, gun_id="M1911A1", hammer=True, sounds={"BoltSlideBack": ["MadeUpBack"]})
        self.assertEqual(it["firearm"]["shotSoundFrom"], "G17Gen3")
        self.assertNotIn("event:/Example/Gun/Shot", {r["sound"] for r in cv.arms.sounds_doc()["replace"]})

    def test_a_choices_file_of_an_earlier_run_does_not_hold_the_shot_back(self):
        # an earlier run wrote the shot it chose then into the choices file: the gun's own shot is used now
        spec = {"source": "s", "prefab": "Pistol"}
        kept = {"s:Pistol": {"template": "M1911A1", "shotSoundFrom": "G17Gen3", "mainGrip": "converted"}}
        cv, it, notes = self.build(spec, gun_id="M1911A1", hammer=True, choices=kept)
        self.assertEqual(it["firearm"]["template"], "M1911A1")       # the file is read
        self.assertNotIn("shotSoundFrom", it["firearm"])
        self.assertIn("event:/Example/Gun/Shot", {r["sound"] for r in cv.arms.sounds_doc()["replace"]})
        # a gun of the file that is no earlier run's pick is the author's
        kept["s:Pistol"]["shotSoundFrom"] = "Glock19"
        cv, it, notes = self.build(spec, gun_id="M1911A1", hammer=True, choices=kept)
        self.assertEqual(it["firearm"]["shotSoundFrom"], "Glock19")
        # the recipe's own choice is the author's: that gun's shot plays, and the gun's own shot is not used
        spec = dict(spec, template="M1911A1", shotSoundFrom="G17Gen3")
        cv, it, notes = self.build(spec, gun_id="M1911A1", hammer=True)
        self.assertEqual(it["firearm"]["shotSoundFrom"], "G17Gen3")
        sounds = {r["sound"] for r in cv.arms.sounds_doc()["replace"]}
        self.assertNotIn("event:/Example/Gun/Shot", sounds)
        self.assertIn("event:/Example/Gun/Back", sounds)
        self.assertIn("sounds: the shot: your choice of shotSoundFrom plays, so the first game's Shots_Main is not used", notes)

    def test_left_out_without_a_sheet_and_by_the_recipe(self):
        cv, it, notes = self.build(sheets=False)
        self.assertIsNone(cv.arms.sounds_doc())
        self.assertIn("dropped: its sounds: they need the template sheet of G17Gen3. Make it and convert again with "
                      "--sheets, and its own sounds come over", notes)
        self.assertIn("G17Gen3", cv.arms.wanted)
        cv, it, notes = self.build({"source": "s", "prefab": "Pistol", "sounds": False})
        self.assertIsNone(cv.arms.sounds_doc())
        self.assertIn("dropped: its sounds: left out by the recipe (\"sounds\": false), so the template's sounds play", notes)
        self.assertFalse(os.path.isdir(os.path.join(cv.out.root, "sounds")))


if __name__ == "__main__":
    unittest.main()
