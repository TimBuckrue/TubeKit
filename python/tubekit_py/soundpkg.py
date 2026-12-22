"""The reference checker of TubeKit's sound replacement file, sounds.json format 1 (docs\\SOUNDS.md).

It follows src\\Sounds\\Backend\\SoundFile.cs rule by rule and writes the same messages, so a creator can check a file
offline exactly as TubeKit will read it. tests\\sounds\\test_sounds.py runs both on the same vectors and fails when they
differ. Change a rule in both places, or neither.

    python -m tubekit_py.soundpkg <sounds.json, or its folder> [--json]
        prints every message, exit 0 when no replacement has an error

What this checker cannot see: whether the game has a sound of that name (TubeKit checks it in the game, and the sound
names switch writes the names), and whether the items, levels, and surfaces named exist.

Pure Python 3.8 or newer, standard library only.
"""
import argparse
import json
import os
import re
import struct
import sys

from .itempkg import _JsonMistake, _parse, _is_whole

FILE_NAME = "sounds.json"
FORMAT_NAME = "tubekit.sounds"
READER_VERSION = 1
TOP_KEYS = ["format", "version", "minReader", "producer", "note", "replace"]
ENTRY_KEYS = ["sound", "files", "items", "levels", "surfaces", "line", "mode", "volume", "pitch", "loop",
              "minDistance", "maxDistance", "priority", "note"]
MIN_VOLUME, MAX_VOLUME, MIN_PITCH, MAX_PITCH, MAX_DISTANCE = 0.0, 4.0, 0.25, 4.0, 10000.0
BIG_FILE = 20 * 1024 * 1024
HEAD_BYTES = 64 * 1024
REPLACE, LAYER, MUTE = "replace", "layer", "mute"
LOOP_AUTO, LOOP_ON, LOOP_OFF = "auto", "on", "off"

GUID = re.compile(r"^\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}$")
ID_CHARS = re.compile(r"^[A-Za-z0-9_]+$")
NAME_CHARS = re.compile(r"^[A-Za-z0-9_][A-Za-z0-9_.\-/]*$")
CONTENT_ID = re.compile(r"^extref://[A-Za-z0-9_.\-]+(/[A-Za-z0-9_.\-]+)+$")

ERROR, WARNING, NOTE = "error", "warning", "note"


def _f32(x):
    """the number as C# keeps it after (float)"""
    return struct.unpack("<f", struct.pack("<f", float(x)))[0]


def is_sound_name(s):
    return isinstance(s, str) and ((s.startswith("event:/") and len(s) > 7 and "\n" not in s) or bool(GUID.match(s)))


def extension_problem(f):
    if not f:
        return "is empty."
    if f[-4:].lower() not in (".wav", ".ogg"):
        return "must be a .wav or .ogg file."
    return None


def path_problem(f):
    if not f:
        return "is empty."
    if "\\" in f:
        return "must use forward slashes (/)."
    if f.startswith("/") or ":" in f:
        return "must be a path from the folder of " + FILE_NAME + ", not a full path."
    for part in f.split("/"):
        if part == ".." or part == "":
            return "must stay inside the folder of " + FILE_NAME + "."
    return extension_problem(f)


def item_problem(it):
    if not it:
        return "is empty."
    if it.startswith("own:"):
        return None if ID_CHARS.match(it[4:]) else "must name the mod's own item as own:<id>, with letters, digits, and underscores."
    if it.startswith("extref://"):
        return None if CONTENT_ID.match(it) else "is not a content ID."
    return None if NAME_CHARS.match(it) else \
        "must be a game item's ID, such as G17Gen3, own:<id> for the mod's own item, or a content ID."


# ---------------------------------------------------------------------------------------------- sound files
def inspect(name, head, length):
    """a sound file's first bytes -> {"kind", "channels", "rate", "seconds", "bytes", "problem"}"""
    info = {"kind": None, "channels": 0, "rate": 0, "seconds": -1.0, "bytes": length, "problem": None}
    ext = name[-4:].lower() if name else ""
    if head is None or len(head) < 12:
        info["problem"] = "it is too short to be a sound file"
        return info
    magic = head[:4]
    if ext == ".ogg":
        info["kind"] = "ogg"
        if magic != b"OggS":
            info["problem"] = "it is not an OGG file"
        elif head.find(b"vorbis") < 0:
            info["problem"] = "it is an OGG file, but not OGG Vorbis"
        return info
    info["kind"] = "wav"
    if magic != b"RIFF" or head[8:12] != b"WAVE":
        info["problem"] = "it is not a WAV file"
        return info
    p, fmt, bits, block, data = 12, -1, 0, 0, -1
    while p + 8 <= len(head):
        cid = head[p:p + 4]
        ln = struct.unpack_from("<I", head, p + 4)[0]
        body = p + 8
        if cid == b"fmt ":
            if ln < 16 or body + 16 > len(head):
                info["problem"] = "its format part is too short"
                return info
            fmt, info["channels"], info["rate"] = struct.unpack_from("<HHi", head, body)
            block, bits = struct.unpack_from("<HH", head, body + 12)
            if fmt == 0xFFFE and ln >= 26 and body + 26 <= len(head):
                fmt = struct.unpack_from("<H", head, body + 24)[0]
        elif cid == b"data":
            data = min(ln, max(0, length - body))
            break
        p = body + ln + (ln & 1)
    ch, rate = info["channels"], info["rate"]
    if fmt < 0:
        info["problem"] = "it has no format part"
    elif fmt not in (1, 3):
        info["problem"] = "its encoding is not PCM or float. Save it as 16-bit PCM"
    elif ch < 1 or ch > 8:
        info["problem"] = "it has %d channels. Use 1 or 2" % ch
    elif rate < 8000 or rate > 192000:
        info["problem"] = "its sample rate is %d. Use 44100 or 48000" % rate
    elif bits not in (8, 16, 24, 32):
        info["problem"] = "its sample size is %d bits. Use 16" % bits
    elif data < 0:
        info["problem"] = "it has no sound data in its first part. Save it again as a plain WAV file"
    else:
        if block <= 0:
            block = ch * bits // 8
        if data < block:
            info["problem"] = "it holds no sound"
        else:
            info["seconds"] = (data // block) / float(rate)
    return info


def inspect_file(path):
    """None when the file does not exist"""
    if not os.path.isfile(path):
        return None
    try:
        with open(path, "rb") as f:
            head = f.read(HEAD_BYTES)
        return inspect(os.path.basename(path), head, os.path.getsize(path))
    except OSError as e:
        return {"kind": None, "channels": 0, "rate": 0, "seconds": -1.0, "bytes": 0, "problem": "it cannot be read (%s)" % e}


# ---------------------------------------------------------------------------------------------- reading
def _new_spec(index):
    return {"index": index, "sound": None, "files": [], "clips": 0, "items": [], "levels": [], "surfaces": [], "line": None,
            "mode": REPLACE, "volume": [1.0, 1.0], "pitch": [1.0, 1.0], "loop": LOOP_AUTO, "minDistance": None,
            "maxDistance": None, "priority": 0, "valid": True, "fileInfo": []}


def label(s):
    return "replace[%d]" % s["index"] if s["index"] >= 0 else "the replacement of " + (s["sound"] or "(no sound)")


def read(text, inspect_rel):
    """-> {"error", "messages": [[severity, text]], "specs": [spec]}. inspect_rel(path as written) -> info or None"""
    doc = {"error": None, "messages": [], "specs": []}
    try:
        root = _parse(text)
    except (_JsonMistake, ValueError) as e:
        doc["error"] = FILE_NAME + ": not valid JSON: " + str(e) + "."
        return doc
    if not isinstance(root, dict):
        doc["error"] = FILE_NAME + ": the file must be one JSON object."
        return doc
    if root.get("format") != FORMAT_NAME:
        doc["error"] = FILE_NAME + ': "format" must be "' + FORMAT_NAME + '".'
        return doc
    v = root.get("version")
    if not _is_whole(v) or v < 1:
        doc["error"] = FILE_NAME + ': "version" must be a whole number, 1 or more.'
        return doc
    mr = root.get("minReader")
    if mr is not None:
        if not _is_whole(mr) or mr < 1:
            doc["error"] = FILE_NAME + ': "minReader" must be a whole number, 1 or more.'
            return doc
        if mr > READER_VERSION:
            doc["error"] = FILE_NAME + ": this file needs a newer TubeKit (sound file format %d)." % int(mr)
            return doc
    lst = root.get("replace")
    if not isinstance(lst, list):
        doc["error"] = FILE_NAME + ': "replace" must be a list.'
        return doc
    msgs = doc["messages"]
    for k in root:
        if k not in TOP_KEYS:
            msgs.append([WARNING, FILE_NAME + ': the field "%s" is not known and is ignored.' % k])
    if not lst:
        msgs.append([WARNING, FILE_NAME + ': "replace" is empty, so the file changes no sound.'])
    for i, e in enumerate(lst):
        s = _new_spec(i)
        doc["specs"].append(s)
        _read_entry(e, s, msgs)
        if s["valid"]:
            check(s, inspect_rel, msgs)
    _duplicates(doc)
    return doc


def _err(s, msgs, t):
    msgs.append([ERROR, label(s) + ": " + t])
    s["valid"] = False


def _texts(e, key, into, s, msgs):
    v = e.get(key)
    if v is None:
        return True
    if isinstance(v, str):
        into.append(v.strip())
        return True
    if not isinstance(v, list) or any(not isinstance(x, str) for x in v):
        msgs.append([ERROR, label(s) + ': "%s" must be a list of texts.' % key])
        return False
    into.extend(x.strip() for x in v)
    return True


def _range(e, key, s, msgs):
    v = e.get(key)
    if v is None:
        return True
    if not isinstance(v, bool) and isinstance(v, (int, float)):
        s[key] = [_f32(v), _f32(v)]
        return True
    if isinstance(v, list) and len(v) == 2 and all(isinstance(x, (int, float)) and not isinstance(x, bool) for x in v):
        s[key] = [_f32(v[0]), _f32(v[1])]
        return True
    msgs.append([ERROR, label(s) + ': "%s" must be a number, or a list of two numbers [lowest, highest].' % key])
    return False


def _number(e, key, s, msgs):
    v = e.get(key)
    if v is None:
        return None
    if isinstance(v, bool) or not isinstance(v, (int, float)):
        msgs.append([ERROR, label(s) + ': "%s" must be a number.' % key])
        s["valid"] = False
        return None
    return _f32(v)


def _read_entry(e, s, msgs):
    if not isinstance(e, dict):
        _err(s, msgs, "must be an object.")
        return
    for k in e:
        if k not in ENTRY_KEYS:
            msgs.append([WARNING, label(s) + ': the field "%s" is not known and is ignored.' % k])
    snd = e.get("sound")
    if snd is None:
        _err(s, msgs, '"sound" is missing.')
        return
    if not isinstance(snd, str):
        _err(s, msgs, '"sound" must be text.')
        return
    s["sound"] = snd.strip()
    for key in ("files", "items", "levels", "surfaces"):
        if not _texts(e, key, s[key], s, msgs):
            s["valid"] = False
    line = e.get("line")
    if line is not None:
        if not isinstance(line, str):
            _err(s, msgs, '"line" must be text.')
        else:
            s["line"] = line
    mode = e.get("mode")
    if mode is not None:
        if mode not in (REPLACE, LAYER, MUTE):
            _err(s, msgs, '"mode" must be "replace", "layer", or "mute".')
        else:
            s["mode"] = mode
    for key in ("volume", "pitch"):
        if not _range(e, key, s, msgs):
            s["valid"] = False
    loop = e.get("loop")
    if loop is not None:
        if isinstance(loop, bool):
            s["loop"] = LOOP_ON if loop else LOOP_OFF
        elif loop == "auto":
            s["loop"] = LOOP_AUTO
        else:
            _err(s, msgs, '"loop" must be true, false, or "auto".')
    s["minDistance"] = _number(e, "minDistance", s, msgs)
    s["maxDistance"] = _number(e, "maxDistance", s, msgs)
    pri = e.get("priority")
    if pri is not None:
        if not _is_whole(pri) or abs(pri) > 1000000:
            _err(s, msgs, '"priority" must be a whole number.')
        else:
            s["priority"] = int(pri)


def check(s, inspect_rel, msgs):
    """the rules every replacement keeps (SoundFile.Check)"""
    def err(t):
        _err(s, msgs, t)

    def warn(t):
        msgs.append([WARNING, label(s) + ": " + t])

    def note(t):
        msgs.append([NOTE, label(s) + ": " + t])

    if not s["sound"]:
        err('"sound" is missing.')
    elif not is_sound_name(s["sound"]):
        err('"sound" must be a sound\'s name as the game names it, starting with event:/, or its ID in braces, such as '
            '{01234567-89ab-cdef-0123-456789abcdef}.')
    if s["mode"] == MUTE:
        if s["files"] or s["clips"]:
            warn('mode "mute" plays nothing, so its files are ignored.')
    elif not s["files"] and not s["clips"]:
        err('"files" must name at least one sound file, unless "mode" is "mute".')
    if s["mode"] != MUTE:
        for f in s["files"]:
            why = path_problem(f) if s["index"] >= 0 else extension_problem(f)
            if why is not None:
                err('the file "%s" %s' % (f, why))
                continue
            if inspect_rel is None:
                continue
            info = inspect_rel(f)
            if info is None:
                err('the file "%s" was not found. Put it beside %s, or fix its path.' % (f, FILE_NAME))
                continue
            s["fileInfo"].append(info)
            if info["problem"] is not None:
                err('the file "%s" cannot be played: %s.' % (f, info["problem"]))
                continue
            if info["bytes"] > BIG_FILE:
                warn('the file "%s" is %d MB. It is streamed from the disk as it plays. Use an OGG file to make it smaller.'
                     % (f, info["bytes"] // (1024 * 1024)))
            if info["channels"] > 1:
                note('the file "%s" has %d channels. A sound in the world is placed best from one channel (mono).'
                     % (f, info["channels"]))
    for it in s["items"]:
        why = item_problem(it)
        if why is not None:
            err('the item "%s" %s' % (it, why))
    for lv in s["levels"]:
        if not lv or not (CONTENT_ID.match(lv) or NAME_CHARS.match(lv)):
            err('the level "%s" must be a level\'s ID, such as Sandbox_IndoorRange, or a content ID.' % lv)
    for su in s["surfaces"]:
        if not su or not ID_CHARS.match(su):
            err('the surface "%s" must be a surface sound\'s name, such as Metal.' % su)
    if s["line"] is not None and s["line"] == "":
        err('"line" must not be empty. Leave it out to replace every line.')
    vmin, vmax = s["volume"]
    if vmin < MIN_VOLUME or vmax > MAX_VOLUME or vmin > vmax:
        err('"volume" must be from 0 to 4, and a range\'s lowest must not be above its highest.')
    pmin, pmax = s["pitch"]
    if pmin < MIN_PITCH or pmax > MAX_PITCH or pmin > pmax:
        err('"pitch" must be from 0.25 to 4, and a range\'s lowest must not be above its highest.')
    mn, mx = s["minDistance"], s["maxDistance"]
    if mn is not None and (mn <= 0 or mn > MAX_DISTANCE):
        err('"minDistance" must be above 0 and at most 10000 meters.')
    if mx is not None and (mx <= 0 or mx > MAX_DISTANCE):
        err('"maxDistance" must be above 0 and at most 10000 meters.')
    if mn is not None and mx is not None and mn >= mx:
        err('"minDistance" must be below "maxDistance".')
    if s["mode"] == MUTE and s["loop"] != LOOP_AUTO:
        warn('mode "mute" plays nothing, so "loop" is ignored.')


def scope_key(s):
    def part(lst):
        return ",".join(sorted(x.lower() for x in lst))
    return "\n".join([s["sound"].lower(), part(s["items"]), part(s["levels"]), part(s["surfaces"]),
                      s["line"] if s["line"] is not None else "\u0001", str(s["priority"])])


def _duplicates(doc):
    seen = {}
    for s in doc["specs"]:
        if not s["valid"]:
            continue
        k = scope_key(s)
        if k in seen:
            doc["messages"].append([WARNING, "%s: %s replaces the same sound for the same items, levels, surfaces, and line. "
                                             "%s is used." % (label(s), label(seen[k]), label(s))])
        seen[k] = s


# ---------------------------------------------------------------------------------------------- command line
def _file_of(path):
    return os.path.join(path, FILE_NAME) if os.path.isdir(path) else path


def check_file(path):
    with open(path, encoding="utf-8") as f:
        text = f.read()
    folder = os.path.dirname(os.path.abspath(path))
    return read(text, lambda rel: inspect_file(os.path.join(folder, rel.replace("/", os.sep))))


def cmd_check(a):
    path = _file_of(a.path)
    try:
        doc = check_file(path)
    except OSError as e:
        print("Cannot read %s: %s" % (path, e))
        return 2
    good = [s for s in doc["specs"] if s["valid"]]
    if a.json:
        print(json.dumps({"error": doc["error"], "messages": doc["messages"],
                          "replacements": [{"index": s["index"], "sound": s["sound"], "valid": s["valid"]}
                                           for s in doc["specs"]]}, indent=1))
    else:
        if doc["error"] is not None:
            print(doc["error"])
        for sev, t in doc["messages"]:
            print("%s: %s" % (sev, t))
        if doc["error"] is None:
            print("%d of %d sound replacement(s) can be used. Whether the game has each sound is checked in the game."
                  % (len(good), len(doc["specs"])))
    return 0 if doc["error"] is None and len(good) == len(doc["specs"]) else 1


def main(argv=None):
    ap = argparse.ArgumentParser(prog="python -m tubekit_py.soundpkg", description="check a sounds.json file")
    ap.add_argument("path", help="sounds.json, or the folder it is in")
    ap.add_argument("--json", action="store_true")
    return cmd_check(ap.parse_args(sys.argv[1:] if argv is None else argv))


if __name__ == "__main__":
    sys.exit(main())
