"""The pictures of TubeKit 4 Weenies, from one shot list: tools\\docs\\shots.json.

    python tools\\docs\\shots.py list [--only id,id]              each shot, its pages, and whether its picture is taken
    python tools\\docs\\shots.py placeholders                     a gray card for each shot of a written page that has no
                                                                 picture yet, so the page's links hold while it waits
    python tools\\docs\\shots.py annotate [--only id,id]          raw capture -> docs\\weenies\\img\\<id>.<png|jpg>, with
                                                                 the shot's callouts
    python tools\\docs\\shots.py unity [--unity <Unity.exe>] [--retubed C:\\RETUBED] [--scale 150] [--only id,id] [--run]
    python tools\\docs\\shots.py game --retubed C:\\RETUBED [--tubekit <TubeKit.dll>] [--only id,id] [--run]
    python tools\\docs\\shots.py launcher --retubed C:\\RETUBED [--tubekit <TubeKit.dll> | --tubekit-zip <zip>]
                                   [--railkit-zip <zip>] [--only id,id] [--run]
    python tools\\docs\\shots.py check                            the same as check_weenies.py

Raw captures go to tests\\_out\\docshots\\raw (not committed: they may show local paths). Only the annotated pictures
in docs\\weenies\\img are committed. unity, game, and launcher print what they would do, and do it with --run: they
take the pictures, copy each into the raw folder under its shot's ID, and annotate it into docs\\weenies\\img, so one
command retakes and re-annotates. They start Unity, the game, or RETUBED: run them on the PC the pictures are made on,
with the game closed.

unity: Unity's own window (not -batchmode) on the development project, unity\\DevProject, running
TubeKit.Unity.DevTests.DocShots.Run, which takes every unity shot and exits Unity. For the run it sets Unity's
Preferences > General > UI Scaling to --scale percent (default 150, 0 leaves it as it is): the EditorPrefs value
CustomEditorUIScale, which Unity reads only at its start. The value it found is put back when Unity exits, also after a
failed run, and a value an interrupted run left behind is put back at the next start of this command. TUBEKIT_RETUBED is
set to --retubed for Unity, so the TubeKit window shows that folder.

launcher: RETUBED's own window on a data folder of each shot's own in tests\\_out\\docshots\\launcher, made fresh and
brought to the shot's stage with RETUBED's gui.py (tools\\docs\\launchershots.py): nothing staged by hand, never the
RETUBED folder's own recompdata. It refuses to start while a RETUBED game runs.

game: tubekit.py test of tests\\docs\\shotmod, one start of the game per suite, with the shot mod's config
(tests\\docs\\shotmod\\config: mod items in saves on), against the TubeKit installed in RETUBED unless --tubekit names one.

A shot (one entry of "shots"):

    id         lower case words with hyphens. The picture is img/<id>.png, or .jpg for a game picture
    kind       unity, game, or launcher
    pages      the weenies pages that show it
    what       one sentence: what the picture shows (the page's alt text says it again in its own words)
    setup      kind "unity":    see unity\\DevProject\\Assets\\TubeKitTests\\Editor\\DocShots.cs, DocShotsGuns.cs, and DocShotsFeatures.cs (open, target, size,
                                view, select, fixture). size is in points, at most 800 x 840 (what fits above the taskbar at 150 percent)
               kind "game":     {"suite": "<suite of tests\\docs\\shotmod>", "picture": "<name the suite gives it>"}
               kind "launcher": {"auto": "<RETUBED.exe --auto steps>", "picture": "<the launcher's picture name>",
                                 "stage": {the data folder's state}}: see tools\\docs\\launchershots.py
    annotate   the callouts: see tools\\docs\\annotate.py. A unity shot's coordinates are in points ("units": "pt") or
               fractions ("frac"), never pixels, so they hold at any editor scale
    format     png or jpg. Default: jpg for game, png otherwise
"""
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
SHOTS = os.path.join(HERE, "shots.json")
IMG = os.path.join(ROOT, "docs", "weenies", "img")
RAW = os.path.join(ROOT, "tests", "_out", "docshots", "raw")
WORK = os.path.join(ROOT, "tests", "_out", "docshots")
DEV_PROJECT = os.path.join(ROOT, "unity", "DevProject")
SHOT_MOD = os.path.join(ROOT, "tests", "docs", "shotmod")
SHOT_CONFIG = os.path.join(SHOT_MOD, "config")
TUBEKIT_PY = os.path.join(ROOT, "tools", "tubekit.py")

sys.path.insert(0, HERE)
import annotate  # noqa: E402

UNITY_OPEN = ("tubekit-window", "properties", "picture-window", "import-h3vr", "scene", "lighting-window", "spawn-search", "animation")
# the states of the docs level a unity shot may ask for (setup.level), as DocShots.LevelFixture makes them
LEVEL_STATES = ("new", "yard", "in-profile", "dusk", "lamp-shadows", "plate", "moved-start", "broken",
                "light-sky", "light-probe", "light-bake", "light-nobake", "items", "enemies", "navigation",
                "motion", "terrain", "terrain-big", "terrain-no-collider", "terrain-tint",
                "decal", "particles", "particles-lights", "course-made", "course", "course-targets", "showcase")
UNITY_VERSION = "6000.3.3f1"
UNITY_PLACES = (r"C:\Program Files\Unity " + UNITY_VERSION + r"\Editor\Unity.exe",
                r"C:\Program Files\Unity\Hub\Editor" + "\\" + UNITY_VERSION + r"\Editor\Unity.exe")
# the largest window content a unity shot may ask for, in GUI points. 2560 x 1440 less a 48 pixel taskbar is a working
# area of 2560 x 1392 pixels. Less 16 pixels of margin on each side and about 60 pixels of window title, 1300 pixels are
# left: 866 points at 150 percent, so 840 leaves room for a taller title. 800 points wide is 1200 pixels at 150 percent,
# the widest picture. DocShots measures the real numbers at each run and fails a shot that does not fit
MAX_POINTS = (800, 840)
UNITY_TIMEOUT = 1800

# Unity's EditorPrefs on Windows: HKCU\Software\Unity Technologies\Unity Editor 5.x, each value named
# <key>_h<hash of the key>. Preferences > General > UI Scaling keeps its custom percentage in the int CustomEditorUIScale
# (UnityEditor.PreferencesProvider: "Use default desktop setting" deletes the key, a custom value sets it, and the
# editor must restart for a change). Checked against UnityEditor.CoreModule.dll of 6000.3.3f1.
PREFS_KEY = r"Software\Unity Technologies\Unity Editor 5.x"
SCALE_PREF = "CustomEditorUIScale"
SCALE_BACKUP = os.path.join(WORK, "unity_scale_backup.json")


def load(path=None):
    with open(path or SHOTS, encoding="utf-8") as f:
        return json.load(f)["shots"]


def fmt(shot):
    return shot.get("format", "jpg" if shot.get("kind") == "game" else "png")


def picture_path(shot):
    return os.path.join(IMG, shot["id"] + "." + fmt(shot))


def raw_path(shot_id):
    return os.path.join(RAW, shot_id + ".png")


def game_picture_name(suite, name):
    """the file run.Picture writes: <suite>_<name>.png (SelfTestSession.FileStem keeps letters, digits, - and _)"""
    return f"{suite}_{name}.png"


def _has_coordinates(spec):
    return bool(spec.get("crop") or spec.get("dim") or spec.get("marks"))


def setup_problems(shot):
    """[problem] of a shot's setup, by its kind"""
    s, kind, out = shot.get("setup") or {}, shot.get("kind"), []
    if kind == "unity":
        if s.get("open") not in UNITY_OPEN:
            out.append("setup.open must be one of " + ", ".join(UNITY_OPEN))
        t = s.get("target", "profile")
        if not (t == "profile" or t.startswith("item:") or t.startswith("level:") or (t.startswith("material:") and len(t) > 9)
                or (t.startswith("skin:") and len(t) > 5)):
            out.append("setup.target is profile, item:<ID>[/<child>][:<component>], material:<name>, skin:<ID>, or "
                       "level:<scene>[/<child>][:<component>]")
        # the 1.2.0 pages' setups (DocShotsFeatures.cs)
        if "itemSheet" in s and not (isinstance(s["itemSheet"], str) and s["itemSheet"]):
            out.append('setup.itemSheet is a game item\'s ID, or "none"')
        if s.get("skinPaint") and not (t.startswith("skin:") and s.get("itemSheet") not in (None, "none")):
            out.append("setup.skinPaint needs a skin: target and setup.itemSheet")
        if "gamePart" in s and (s["gamePart"] != "slide" or s.get("open") != "scene"):
            out.append('setup.gamePart is "slide", with open scene')
        if "previewRounds" in s and not (isinstance(s["previewRounds"], int) and s["previewRounds"] >= 0 and s.get("open") == "scene"):
            out.append("setup.previewRounds is a number of rounds, with open scene")
        if "topRound" in s and not (isinstance(s["topRound"], list) and 3 <= len(s["topRound"]) <= 4
                                    and all(isinstance(n, (int, float)) for n in s["topRound"]) and t.startswith("item:")):
            out.append("setup.topRound is [up, forward, degrees] or [up, forward, degrees, lean], on an item target (DocShotsFeatures.MoveTopRound)")
        if "reference" in s and not (isinstance(s["reference"], list) and len(s["reference"]) == 3 and isinstance(s["reference"][0], str)
                                     and (isinstance(s["reference"][1], (int, float)) or (isinstance(s["reference"][1], list) and len(s["reference"][1]) == 3
                                          and all(isinstance(x, (int, float)) for x in s["reference"][1])))
                                     and isinstance(s["reference"][2], bool) and t.startswith("item:")):
            out.append("setup.reference is [game item, side in meters or [x, y, z], see through], on an item target (DocShotsFeatures)")
        if "templateList" in s and not (s["templateList"] is True and s.get("open") == "properties"):
            out.append("setup.templateList is true, on a properties shot (DocShotsFeatures)")
        if "previewMagazine" in s and not (s["previewMagazine"] is True and s.get("open") == "scene" and t.startswith("item:")):
            out.append("setup.previewMagazine is true, on a scene shot of a gun (DocShotsFeatures)")
        if "pickTop" in s and not (s["pickTop"] is True and s.get("open") == "scene" and "previewRounds" in s and "topRound" in s):
            out.append("setup.pickTop is true, on a scene shot with previewRounds and topRound")
        if "seeThrough" in s and not isinstance(s["seeThrough"], bool):
            out.append("setup.seeThrough is true or false")
        if "template" in s and s["template"] is not False:
            out.append("setup.template is false (the template's drawing off for the shot), or left out")
        if "gizmos" in s and (s["gizmos"] is not False or s.get("open") != "scene"):
            out.append("setup.gizmos is false, with open scene, or left out")
        if "hideParts" in s and not (isinstance(s["hideParts"], list) and s["hideParts"] and all(isinstance(x, str) and x for x in s["hideParts"])
                                     and s.get("open") == "scene" and t.startswith("item:")):
            out.append("setup.hideParts is a list of the item's children to switch off for the shot, on a scene shot of an item")
        if "faintParts" in s and not (isinstance(s["faintParts"], list) and s["faintParts"] and all(isinstance(x, str) and x for x in s["faintParts"])
                                      and s.get("open") == "scene" and t.startswith("item:")):
            out.append("setup.faintParts is a list of the item's children drawn see-through for the shot, on a scene shot of an item")
        if "frameOn" in s and not (isinstance(s["frameOn"], str) and s["frameOn"] and s.get("open") == "scene"):
            out.append("setup.frameOn is a child of the item, with open scene")
        if "frameSize" in s and not ("frameOn" in s and isinstance(s["frameSize"], (int, float)) and s["frameSize"] > 0.01):
            out.append("setup.frameSize is meters above 0.01, with setup.frameOn")
        if "grabPoint" in s and not (isinstance(s["grabPoint"], str) and s["grabPoint"] and t.startswith("item:")):
            out.append("setup.grabPoint is a child's name, with an item target")
        if t.startswith("level:") and "level" not in s:
            out.append("setup.level names the docs level's state for a level target (DocShots.LevelFixture)")
        if "level" in s and s["level"] not in LEVEL_STATES:
            out.append("setup.level is one of " + ", ".join(LEVEL_STATES) + " (DocShots.LevelFixture)")
        if "levelFrame" in s and not (t.startswith("level:") and s.get("open") == "scene" and isinstance(s["levelFrame"], list)
                                      and len(s["levelFrame"]) == 4 and all(isinstance(n, (int, float)) for n in s["levelFrame"])):
            out.append("setup.levelFrame is [x, y, z, size], on a scene shot of a level target (DocShots.SceneOnLevel)")
        if "action" in s and (s["action"] not in ("build", "build-install", "zip") or s.get("open") != "tubekit-window"):
            out.append('setup.action is "build", "build-install", or "zip", on a tubekit-window shot (the big button\'s choice)')
        if "fixture" in s and s["fixture"] not in ("broken", "in-mod", "mount-types", "vendo", "hub"):
            out.append('setup.fixture is "broken", "in-mod", "mount-types", "vendo", or "hub" (DocShots.ItemFixture)')
        if "focus" in s and not (isinstance(s["focus"], list) and len(s["focus"]) == 1 and isinstance(s["focus"][0], (int, float)) and s["focus"][0] > 0 and s.get("open") == "scene"):
            out.append("setup.focus is [meters], above 0, with open scene")
        if "handles" in s and not isinstance(s["handles"], bool):
            out.append("setup.handles is true or false (Unity's move and turn handles shown or hidden)")
        if s.get("fixture") in ("broken", "in-mod", "vendo", "hub") and not t.startswith("item:"):
            out.append(f'setup.fixture "{s["fixture"]}" needs an item target')
        if "size" in s:
            size = s["size"]
            if not (isinstance(size, list) and len(size) == 2 and all(isinstance(n, (int, float)) and n > 0 for n in size)):
                out.append("setup.size is [width, height] in points")
            elif size[0] > MAX_POINTS[0] or size[1] > MAX_POINTS[1]:
                out.append(f"setup.size {size[0]} x {size[1]} points is larger than {MAX_POINTS[0]} x {MAX_POINTS[1]}, "
                           "what the screen holds at 150 percent and a page shows at full size")
        if "run" in s and s["run"] not in ("build-install", "make-zip", "test"):
            out.append('setup.run is "build-install", "make-zip", or "test" (the TubeKit window\'s Build and Install, its '
                       "Make Zip, or its Test in Game, before the picture)")
        if "run" in s and s.get("open") != "tubekit-window":
            out.append("setup.run needs open tubekit-window")
        groups = {"Identity", "Physics", "Grab", "Sounds", "Attachment", "VendO", "Hub and Facility"}
        if any(g not in groups for g in s.get("fold", [])):
            out.append("setup.fold names the TubeKit Item's groups: " + ", ".join(sorted(groups)))
        if "sound" in s and not (isinstance(s["sound"], str) and s["sound"].startswith("event:/")):
            out.append("setup.sound is a game sound's name, starting with event:/ (the profile gets one replacement of it for the shot)")
        if "scroll" in s and (s["scroll"] != "bottom" or s.get("open") != "properties"):
            out.append('setup.scroll is "bottom", with open properties')
        if "code" in s and (s["code"] != "own-source" or s.get("target", "profile") != "profile"):
            out.append('setup.code is "own-source", with target profile (the profile set to Own Source for the shot)')
        if "fields" in s and not isinstance(s["fields"], bool):
            out.append("setup.fields is true or false (the TubeKit window's Mod group open or folded)")
        # the gun pages' setups (DocShotsGuns.cs)
        sh = s.get("sheets")
        if sh is not None and sh != "none" and not (isinstance(sh, list) and sh and all(isinstance(x, str) and x for x in sh)):
            out.append('setup.sheets is "none" or a list of template IDs whose sheets the shot needs (DocShotsGuns.GunSetup)')
        if "set" in s and not (isinstance(s["set"], dict) and s["set"] and t.startswith("item:")
                               and all("." in k and isinstance(v, (bool, int, float, str)) for k, v in s["set"].items())):
            out.append('setup.set maps "Component.path" to a value, on an item target (DocShotsGuns.SetFields)')
        if "definitions" in s and s["definitions"] != "long9":
            out.append('setup.definitions is "long9" (DocShotsGuns.Definitions)')
        if "well" in s and not (s["well"] is True and s.get("open") == "scene"):
            out.append("setup.well is true, on a scene shot (DocShotsGuns.GunScene)")
        if "scrollBack" in s and not (s.get("scroll") == "bottom" and isinstance(s["scrollBack"], (int, float)) and s["scrollBack"] > 0):
            out.append("setup.scrollBack is a number of points above the end, with scroll bottom (DocShots.ScrollToEnd)")
        if "wellAt" in s and not (s.get("well") is True and isinstance(s["wellAt"], list) and len(s["wellAt"]) == 3
                                  and all(isinstance(x, (int, float)) and not isinstance(x, bool) for x in s["wellAt"])):
            out.append("setup.wellAt is [x, y, z] in meters, with setup.well (DocShotsGuns.GunScene)")
        if "frame" in s and not (s["frame"] in ("sheet", "parts") and s.get("open") == "scene"):
            out.append('setup.frame is "sheet" or "parts", on a scene shot (DocShotsGuns.GunScene)')
        if "tools" in s and not (s["tools"] == "hidden" and s.get("open") == "scene"):
            out.append('setup.tools is "hidden", on a scene shot (DocShotsGuns.GunScene)')
        if "zoom" in s and not (isinstance(s["zoom"], (int, float)) and 0.05 < s["zoom"] <= 4 and s.get("open") == "scene"):
            out.append("setup.zoom is a factor on the view's size from 0.05 to 4, on a scene shot (DocShotsGuns.GunScene)")
        spec = shot.get("annotate") or {}
        if _has_coordinates(spec) and spec.get("units", "px") == "px":
            out.append('annotate: a Unity picture\'s callouts are in points ("units": "pt") or fractions ("frac"), '
                       "so they hold at any editor scale")
    elif kind == "game":
        if not s.get("suite"):
            out.append("setup.suite names a suite of tests\\docs\\shotmod")
    elif kind == "launcher":
        import launchershots
        out += launchershots.setup_problems(s)
    return out


def pick(shots, only):
    if not only:
        return shots
    want = set(only.split(","))
    return [s for s in shots if s["id"] in want]


def show(cmd):
    return " ".join(f'"{c}"' if " " in c else c for c in cmd)


# ---- commands ----------------------------------------------------------------------------------------------------

def cmd_list(a):
    for s in pick(load(), a.only):
        p = picture_path(s)
        state = ("placeholder" if annotate.is_placeholder(p) else "taken") if os.path.isfile(p) else "none"
        raw = "raw" if os.path.isfile(raw_path(s["id"])) else "-"
        print(f"{s['id']:44} {s['kind']:8} {state:11} {raw:3} {', '.join(s.get('pages', []))}")
    return 0


def written_pages():
    root = os.path.dirname(IMG)
    return {f for f in os.listdir(root) if f.endswith(".md")} if os.path.isdir(root) else set()


def cmd_placeholders(a):
    pages, n = written_pages(), 0
    for s in load():
        p = picture_path(s)
        if os.path.isfile(p) or not pages.intersection(s.get("pages", [])):
            continue
        annotate.save(annotate.placeholder(s["id"]), p, "placeholder " + s["id"])
        print("placeholder:", os.path.relpath(p, ROOT))
        n += 1
    print(f"{n} placeholders")
    return 0


def annotate_one(s):
    """raw capture -> the docs' picture with its callouts. -> (ok, one line)"""
    raw = raw_path(s["id"])
    if not os.path.isfile(raw):
        return False, f"{s['id']}: no raw capture in {os.path.relpath(RAW, ROOT)}"
    side = os.path.join(RAW, s["id"] + ".json")
    sidecar = None
    if os.path.isfile(side):
        with open(side, encoding="utf-8") as f:
            sidecar = json.load(f)
    try:
        size = annotate.annotate_file(raw, s.get("annotate", {}), picture_path(s), sidecar, s["id"])
        from PIL import Image
        with Image.open(raw) as im:
            found = annotate.covers(im, s.get("annotate", {}), sidecar)
    except annotate.SpecError as e:
        return False, f"{s['id']}: {e}"
    line = f"{s['id']}: {os.path.relpath(picture_path(s), ROOT)}, {size[0]} x {size[1]}, {os.path.getsize(picture_path(s)) // 1024} KB"
    for name, what, share in found:
        line += f"\n  warning: callout {name}: its {what} lies on text or detail ({share:.0%}): move the mark, or say why in its \"covers\""
    return True, line


def cmd_annotate(a):
    bad = 0
    for s in pick(load(), a.only):
        ok, line = annotate_one(s)
        if not ok and not a.only and not os.path.isfile(raw_path(s["id"])):
            continue          # without --only, shots not taken yet are passed over
        print(line)
        bad += 0 if ok else 1
    return 1 if bad else 0


def collect(folder, names, sidecars=False):
    """copies each shot's picture (a file name, or a glob for the newest match) from folder into the raw folder ->
    the IDs copied"""
    os.makedirs(RAW, exist_ok=True)
    done = []
    for sid, name in names.items():
        found = sorted(glob.glob(os.path.join(folder, "**", name), recursive=True), key=os.path.getmtime)
        if not found:
            print(f"{sid}: not taken ({name} is not in {folder})")
            continue
        shutil.copy2(found[-1], raw_path(sid))
        side = os.path.splitext(found[-1])[0] + ".json"
        if sidecars and os.path.isfile(side):
            shutil.copy2(side, os.path.join(RAW, sid + ".json"))
        done.append(sid)
    return done


def finish(folder, names, shots, sidecars=False):
    """after a run: the pictures into the raw folder, then annotated into the docs -> [problem]"""
    problems = []
    done = collect(folder, names, sidecars)
    problems += [f"{sid}: not taken" for sid in names if sid not in done]
    by_id = {s["id"]: s for s in shots}
    for sid in done:
        ok, line = annotate_one(by_id[sid])
        print(line)
        if not ok:
            problems.append(line)
    return problems


# ---- the Unity editor --------------------------------------------------------------------------------------------

def find_unity(arg=None):
    """--unity as given, else TUBEKIT_UNITY, else the first of the usual places that exists"""
    if arg:
        return os.path.abspath(arg)
    for c in [os.environ.get("TUBEKIT_UNITY")] + list(UNITY_PLACES):
        if c and os.path.isfile(c):
            return c
    return UNITY_PLACES[0]


def pref_hash(name):
    """the hash Unity appends to an EditorPrefs value's name on Windows (djb2 with xor, 32 bits)"""
    h = 5381
    for c in name.encode("utf-8"):
        h = ((h * 33) ^ c) & 0xFFFFFFFF
    return h


def pref_value_name(name):
    return f"{name}_h{pref_hash(name)}"


class Prefs:
    """Unity's EditorPrefs in the registry (only what this needs: one DWORD). A test passes its own store"""

    def __init__(self, key=PREFS_KEY):
        import winreg
        self.w, self.key = winreg, key

    def get(self, name):
        w = self.w
        try:
            with w.OpenKey(w.HKEY_CURRENT_USER, self.key) as k:
                v, kind = w.QueryValueEx(k, pref_value_name(name))
                return int(v) if kind == w.REG_DWORD else None
        except OSError:
            return None

    def set(self, name, value):
        w = self.w
        with w.CreateKey(w.HKEY_CURRENT_USER, self.key) as k:
            if value is None:
                try:
                    w.DeleteValue(k, pref_value_name(name))
                except OSError:
                    pass
            else:
                w.SetValueEx(k, pref_value_name(name), 0, w.REG_DWORD, int(value))


def restore_scale(prefs, backup=None):
    """puts back the UI scale an interrupted run left behind -> a line, or None when there was nothing to put back"""
    backup = backup or SCALE_BACKUP
    if not os.path.isfile(backup):
        return None
    with open(backup, encoding="utf-8") as f:
        old = json.load(f).get("value")
    prefs.set(SCALE_PREF, old)
    os.remove(backup)
    return "Unity's UI scaling is back to " + ("the desktop setting" if old is None else f"{old} percent")


def set_scale(prefs, percent, backup=None):
    """records the UI scale now (in a backup file first, so an interrupted run can be undone), then sets it -> the old
    value (None: the desktop setting)"""
    backup = backup or SCALE_BACKUP
    old = prefs.get(SCALE_PREF)
    os.makedirs(os.path.dirname(backup), exist_ok=True)
    with open(backup, "w", encoding="utf-8") as f:
        json.dump({"value": old, "note": "Unity's UI scaling before tools\\docs\\shots.py unity changed it"}, f)
    prefs.set(SCALE_PREF, percent)
    return old


def unity_running():
    try:
        out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Unity.exe", "/NH"], capture_output=True, text=True).stdout
    except OSError:
        return False
    return "Unity.exe" in out


PROJECT_LINK = r"C:\RailKit"


def link_state(link=None):
    """ok when the link is a folder link to the development project, none when it is not there, else other"""
    link = link or PROJECT_LINK
    if not os.path.lexists(link):
        return "none"
    try:
        same = os.path.normcase(os.path.realpath(link)) == os.path.normcase(os.path.realpath(DEV_PROJECT))
    except OSError:
        same = False
    return "ok" if same else "other"


def make_link(link=None):
    """a folder link (junction, no administrator needed) from C:\\RailKit to the development project -> a line"""
    link = link or PROJECT_LINK
    r = subprocess.run(["cmd", "/c", "mklink", "/J", link, DEV_PROJECT], capture_output=True, text=True)
    return (r.stdout + r.stderr).strip()


# Through C:\RailKit the development project's manifest cannot name the package by its relative path
# (file:../../com.retubed.tubekit resolves against the link's own path, C:\com.retubed.tubekit, run 4). For a run through
# the link the dependency is pointed at the package's absolute path, and both Packages files come back byte for byte
# afterwards, also after a crash: their bytes are kept in a backup file first, and a run puts back what an interrupted
# one left before it starts.
MANIFEST = os.path.join(DEV_PROJECT, "Packages", "manifest.json")
PACKAGES_LOCK = os.path.join(DEV_PROJECT, "Packages", "packages-lock.json")
PACKAGE_DIR = os.path.join(ROOT, "unity", "com.retubed.tubekit")
PACKAGE_REF = '"file:../../com.retubed.tubekit"'
PACKAGE_BACKUP = os.path.join(WORK, "packages_backup.json")


def restore_packages(backup=None):
    """puts the Packages files back from the backup, byte for byte -> a line, or None when there was nothing to do"""
    import base64
    backup = backup or PACKAGE_BACKUP
    if not os.path.isfile(backup):
        return None
    with open(backup, encoding="utf-8") as f:
        files = json.load(f)["files"]
    for path, data in files.items():
        if data is None:
            if os.path.isfile(path):
                os.remove(path)
        else:
            with open(path, "wb") as f:
                f.write(base64.b64decode(data))
    os.remove(backup)
    return "the development project's Packages files are as they were"


def pin_package(backup=None, manifest=None, lock=None, package=None):
    """keeps both Packages files' bytes in the backup, then names the package by its absolute path in the manifest"""
    import base64
    backup, manifest, lock, package = backup or PACKAGE_BACKUP, manifest or MANIFEST, lock or PACKAGES_LOCK, package or PACKAGE_DIR
    files = {}
    for path in (manifest, lock):
        files[path] = None
        if os.path.isfile(path):
            with open(path, "rb") as f:
                files[path] = base64.b64encode(f.read()).decode("ascii")
    os.makedirs(os.path.dirname(backup), exist_ok=True)
    with open(backup, "w", encoding="utf-8") as f:
        json.dump({"note": "the Packages files before tools\\docs\\shots.py unity pointed the package at its absolute path", "files": files}, f)
    with open(manifest, "rb") as f:
        text = f.read().decode("utf-8")
    if PACKAGE_REF not in text:
        raise ValueError(f"{manifest} does not name the package as {PACKAGE_REF}")
    absolute = '"file:' + os.path.abspath(package).replace("\\", "/") + '"'
    with open(manifest, "wb") as f:
        f.write(text.replace(PACKAGE_REF, absolute).encode("utf-8"))


# Unity can stop on a dialog of its own before any script runs (a package that does not resolve, a compile error): the
# run is watched, and Unity is stopped with the reason from its log when DocShots says nothing in time
FIRST_LINE_SECONDS = 90
QUIET_SECONDS = 300


def log_reason(unity_log, lines=40):
    """the plain reason in the tail of Unity's log: its error lines, else its last lines"""
    try:
        with open(unity_log, encoding="utf-8", errors="replace") as f:
            tail = [ln.rstrip() for ln in f.readlines()[-lines:] if ln.strip()]
    except OSError:
        return f"Unity wrote no log at {unity_log}"
    errors = [ln for ln in tail if "error" in ln.lower() or "exception" in ln.lower() or "cannot be found" in ln.lower()]
    return " | ".join((errors or tail)[-4:]) or "Unity's log is empty"


def watch(proc, docshots, unity_log, now=None, sleep=None, first=FIRST_LINE_SECONDS, quiet=QUIET_SECONDS, total=UNITY_TIMEOUT, stop=None):
    """
    waits for the Unity it started -> (exit status, why it was stopped or None). Stops it, and only it with what it
    started, when DocShots has written nothing yet and Unity's own log has not grown for first seconds (a project that
    loads and compiles keeps writing it; one held by a dialog does not), when DocShots' log has no new line for quiet
    seconds, or when the run takes longer than total
    """
    import time
    now, sleep = now or time.monotonic, sleep or time.sleep
    stop = stop or (lambda p: subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True))
    t0, seen, changed = now(), 0, None
    log_size, log_changed = -1, t0
    while True:
        code = proc.poll()
        if code is not None:
            return code, None
        lines = 0
        if os.path.isfile(docshots):
            try:
                with open(docshots, encoding="utf-8", errors="replace") as f:
                    lines = sum(1 for _ in f)
            except OSError:
                pass
        t = now()
        size = os.path.getsize(unity_log) if os.path.isfile(unity_log) else -1
        if size != log_size:
            log_size, log_changed = size, t
        if lines != seen:
            seen, changed = lines, t
        why = None
        if seen == 0 and t - log_changed > first:
            why = (f"DocShots wrote nothing and Unity's log stood still for {first} s, so Unity stopped before the run "
                   f"began: {log_reason(unity_log)}")
        elif seen and t - changed > quiet:
            why = f"DocShots wrote nothing for {quiet // 60} minutes (Unity waits on a dialog or hangs): {log_reason(unity_log)}"
        elif t - t0 > total:
            why = f"the run took longer than {total // 60} minutes: {log_reason(unity_log)}"
        if why:
            stop(proc)
            return 1, why
        sleep(2)


def run_watched(cmd, env, docshots, unity_log):
    proc = subprocess.Popen(cmd, env=env)
    code, why = watch(proc, docshots, unity_log)
    if why:
        print("Unity was stopped: " + why)
    return code


def unity_command(unity, only, out, project=None):
    cmd = [unity, "-projectPath", project or DEV_PROJECT, "-executeMethod", "TubeKit.Unity.DevTests.DocShots.Run",
           "-docShots", SHOTS, "-docOut", out, "-logFile", os.path.join(WORK, "unity.log")]
    if only:
        cmd += ["-docOnly", only]
    return cmd


def cmd_unity(a, prefs=None, run_process=None):
    shots = [s for s in pick(load(), a.only) if s["kind"] == "unity"]
    if not shots:
        print("no unity shots")
        return 0
    unity = find_unity(a.unity)
    out = os.path.join(WORK, "unity")
    # through C:\RailKit, the Output of Build and Install shows the docs' example folder, as the pages do
    state = link_state()
    if getattr(a, "link", False) and state == "none":
        if a.run:
            print(make_link())
            state = link_state()
        else:
            print(f"would make the folder link {PROJECT_LINK} -> {DEV_PROJECT}")
    project = PROJECT_LINK if state == "ok" else DEV_PROJECT
    if state == "other":
        print(f"{PROJECT_LINK} is there but is not a link to {DEV_PROJECT}: the project opens from its own folder")
    elif state == "none" and any((s.get("setup") or {}).get("run") for s in shots):
        print(f"no {PROJECT_LINK} link: the Build and Install shot fails rather than show this PC's folders (give --link)")
    cmd = unity_command(unity, a.only, out, project)
    if project == PROJECT_LINK:
        print(f"for the run the manifest names the package by its absolute path ({PACKAGE_DIR}); both Packages files come back as they were")
    retubed = os.path.abspath(a.retubed)
    bad = [f"{s['id']}: {p}" for s in shots for p in setup_problems(s)]
    print(f"Unity: {unity}" + ("" if os.path.isfile(unity) else "  (not found: give --unity)"))
    print(f"TUBEKIT_RETUBED={retubed}" + ("" if os.path.isfile(os.path.join(retubed, "RETUBED.exe")) else "  (no RETUBED.exe there)"))
    if a.scale:
        print(f"UI Scaling: {a.scale} percent for the run (EditorPrefs {pref_value_name(SCALE_PREF)}), put back after")
    print(show(cmd))
    print(f"{len(shots)} shot(s): " + ", ".join(s["id"] for s in shots))
    print(f"log: {os.path.join(out, 'docshots.txt')}  Unity's own log: {os.path.join(WORK, 'unity.log')}")
    for p in bad:
        print("problem: " + p)
    if not a.run:
        return 1 if bad else 0
    if bad:
        print("Fix the shot list first.")
        return 2
    if not os.path.isfile(unity):
        print(f"Unity {UNITY_VERSION} is not at {unity}. Give --unity <Unity.exe>.")
        return 2
    if run_process is None and unity_running():
        print("Unity is running. Close it first: the project would be locked, and the UI scale is read only at Unity's start.")
        return 2
    if os.path.isdir(out):
        shutil.rmtree(out)
    env = dict(os.environ, TUBEKIT_RETUBED=retubed)
    prefs = prefs or Prefs()
    left = restore_scale(prefs)
    if left:
        print(left + " (an earlier run was interrupted)")
    left = restore_packages()
    if left:
        print(left + " (an earlier run was interrupted)")
    log = os.path.join(out, "docshots.txt")
    try:
        if project == PROJECT_LINK:
            pin_package()
        if a.scale:
            set_scale(prefs, a.scale)
        run_process = run_process or (lambda c, e: run_watched(c, e, log, os.path.join(WORK, "unity.log")))
        code = run_process(cmd, env)
    finally:
        if a.scale:
            print(restore_scale(prefs) or "")
        put = restore_packages()
        if put:
            print(put)
    if os.path.isfile(log):
        with open(log, encoding="utf-8") as f:
            print(f.read().rstrip())
    else:
        print(f"DocShots wrote no log: see {os.path.join(WORK, 'unity.log')}")
    problems = finish(out, {s["id"]: s["id"] + ".png" for s in shots}, shots, sidecars=True)
    for p in problems:
        print("problem: " + p)
    return code or (1 if problems else 0)


# ---- the game ----------------------------------------------------------------------------------------------------

def game_plan(shots, retubed, tubekit=None):
    """[(suite, command, out folder, {shot id: picture file})], one per suite, in name order"""
    py = os.path.join(retubed, "app", "python", "python.exe")
    plan = []
    for suite in sorted({s["setup"]["suite"] for s in shots}):
        out = os.path.join(WORK, "game", suite)
        cmd = [py, TUBEKIT_PY, "test", "--project", SHOT_MOD, "--suite", suite, "--out", out, "--retubed", retubed,
               "--config", SHOT_CONFIG]
        if tubekit:
            cmd += ["--tubekit", tubekit]
        names = {s["id"]: game_picture_name(suite, s["setup"].get("picture", s["id"]))
                 for s in shots if s["setup"]["suite"] == suite}
        plan.append((suite, cmd, out, names))
    return plan


def cmd_game(a, run_process=None):
    shots = [s for s in pick(load(), a.only) if s["kind"] == "game"]
    if not shots:
        print("no game shots")
        return 0
    if not os.path.isfile(os.path.join(SHOT_MOD, "tubekit.json")):
        print(f"{os.path.relpath(SHOT_MOD, ROOT)} is not there: the game's pictures need its suites")
        return 2
    retubed = os.path.abspath(a.retubed)
    tubekit = os.path.abspath(a.tubekit) if a.tubekit else None
    plan = game_plan(shots, retubed, tubekit)
    ready = os.path.isfile(os.path.join(retubed, "RETUBED.exe")) and os.path.isfile(plan[0][1][0])
    print(f"RETUBED: {retubed}" + ("" if ready else "  (no RETUBED.exe or app\\python\\python.exe there)"))
    print("TubeKit: " + (tubekit or "the one installed in RETUBED"))
    for suite, cmd, out, names in plan:
        print(f"\n{suite}:")
        print("  " + show(cmd))
        for sid, name in names.items():
            print(f"  {name} -> raw\\{sid}.png -> {os.path.relpath(picture_path({'id': sid, 'kind': 'game'}), ROOT)}")
    if not a.run:
        return 0
    if not ready:
        print("RETUBED is not set up there. Give --retubed.")
        return 2
    run_process = run_process or (lambda c: subprocess.run(c).returncode)
    code, problems = 0, []
    for suite, cmd, out, names in plan:
        print(f"\n{suite}: running")
        if os.path.isdir(out):
            shutil.rmtree(out)
        rc = run_process(cmd)
        if rc:
            problems.append(f"{suite}: the suite ended with exit status {rc} (see {out})")
        code = max(code, rc)
        problems += finish(out, names, shots)
    print("")
    for p in problems:
        print("problem: " + p)
    print("all game pictures taken and annotated" if not problems else f"{len(problems)} problem(s)")
    return code or (1 if problems else 0)


def cmd_launcher(a, gui_run=None, run_process=None, running=None):
    """each launcher shot: a fresh data folder of its own brought to its stage with RETUBED's gui.py, then RETUBED.exe
    --data <it> --auto <steps> --shots <folder>, its picture copied into the raw folder and annotated
    (tools\\docs\\launchershots.py)"""
    import launchershots as L
    shots = [s for s in pick(load(), a.only) if s["kind"] == "launcher"]
    if not shots:
        print("no launcher shots")
        return 0
    retubed = os.path.abspath(a.retubed)
    ready = all(os.path.isfile(p) for p in (os.path.join(retubed, "RETUBED.exe"), L.python_of(retubed), L.gui_of(retubed)))
    print(f"RETUBED: {retubed}" + ("" if ready else "  (no RETUBED.exe, app\\python\\python.exe, or gui.py there)"))
    bad = [f"{s['id']}: {p}" for s in shots for p in L.setup_problems(s["setup"])]
    if bad:
        for b in bad:
            print("problem: " + b)
        return 2
    for s in shots:
        st = s["setup"]["stage"]
        print(f"\n{s['id']}: " + ", ".join(f"{k} {v if isinstance(v, str) else ' '.join(v)}" for k, v in st.items()))
        print(f"  RETUBED.exe --data {os.path.relpath(os.path.join(L.WORK, s['id'], 'data'), ROOT)} --auto \"{s['setup']['auto']}\" "
              f"-> {s['setup']['picture']}.png -> raw\\{s['id']}.png -> {os.path.relpath(picture_path(s), ROOT)}")
    if not a.run:
        return 0
    if not ready:
        print("RETUBED is not set up there. Give --retubed.")
        return 2
    games = (running or L.game_running)()
    if games:
        print(f"A RETUBED game is running ({games[0]}): the window refuses to install mods while one runs. Close it, then run this again.")
        return 2
    try:
        files = L.inputs(shots, retubed, a.tubekit_zip, a.tubekit, a.railkit_zip, run_process)
    except L.Stop as e:
        print(str(e))
        return 2
    run_process = run_process or (lambda c, env=None: subprocess.run(c, env=env).returncode)
    code, problems = 0, []
    for s in shots:
        print(f"\n{s['id']}: staging")
        try:
            cmd, env, out = L.stage(s, retubed, files, gui_run)
        except L.Stop as e:
            problems.append(f"{s['id']}: {e}")
            code = max(code, 1)
            continue
        print("  " + show(cmd))
        rc = run_process(cmd, env=env)
        if rc:
            problems.append(f"{s['id']}: RETUBED.exe ended with exit status {rc} (see {out})")
        code = max(code, rc)
        # the window numbers its pictures as it takes them (05_mods.png): the newest of the name is the one after the steps
        problems += finish(out, {s["id"]: "*" + s["setup"]["picture"] + ".png"}, [s])
    print("")
    for p in problems:
        print("problem: " + p)
    print("all launcher pictures taken and annotated" if not problems else f"{len(problems)} problem(s)")
    return code or (1 if problems else 0)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    for name in ("list", "annotate"):
        sp = sub.add_parser(name)
        sp.add_argument("--only")
    sub.add_parser("placeholders")
    sub.add_parser("check")
    sp = sub.add_parser("unity")
    sp.add_argument("--unity", help=f"Unity.exe of {UNITY_VERSION} (default: TUBEKIT_UNITY, then " + " or ".join(UNITY_PLACES) + ")")
    sp.add_argument("--retubed", default=r"C:\RETUBED", help="TUBEKIT_RETUBED for Unity (default C:\\RETUBED)")
    sp.add_argument("--link", action="store_true", help="make the folder link C:\\RailKit to unity\\DevProject first, and open the project through it")
    sp.add_argument("--scale", type=int, default=150, choices=(0, 100, 125, 150, 175, 200),
                    help="Unity's UI Scaling for the run, in percent (default 150; 0 leaves it as it is)")
    sp.add_argument("--only")
    sp.add_argument("--run", action="store_true")
    sp = sub.add_parser("game")
    sp.add_argument("--retubed", default=r"C:\RETUBED")
    sp.add_argument("--tubekit", help="the TubeKit.dll to test with (default: the one installed in RETUBED)")
    sp.add_argument("--only")
    sp.add_argument("--run", action="store_true")
    sp = sub.add_parser("launcher")
    sp.add_argument("--retubed", default=r"C:\RETUBED")
    sp.add_argument("--tubekit", help="the TubeKit.dll whose players' zip is installed (default: build\\TubeKit.dll, packed by "
                                      "tubekit.py kit-package)")
    sp.add_argument("--tubekit-zip", help="TubeKit's players' zip to install, in place of packing one")
    sp.add_argument("--railkit-zip", help="the Rail Kit zip (default: the docs project's Make Zip output, made by the Unity shots)")
    sp.add_argument("--only")
    sp.add_argument("--run", action="store_true")
    a = ap.parse_args(argv)
    if a.cmd == "check":
        import check_weenies
        return check_weenies.main([])
    return {"list": cmd_list, "placeholders": cmd_placeholders, "annotate": cmd_annotate, "unity": cmd_unity,
            "game": cmd_game, "launcher": cmd_launcher}[a.cmd](a)


if __name__ == "__main__":
    sys.exit(main())
