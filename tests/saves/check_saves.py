"""Reads a game data folder (a test run's userdata) and checks the rules of mod items in saves. Nothing here runs the game.

    python tests\\saves\\check_saves.py <userdata folder> [--allow MODULE ...] [--json]

1. The game's files (every .json.gz under SaveData and Vault) name no content ID of a mod: every "extref://" text must be
   of the game's own module footlong.base (Quest mods compile into it), or of a module given with --allow.
2. TubeKit's companion files (every .tubekit.json.gz under TubeKit\\Saves) are well formed: format 1, a known kind,
   the game file they belong to at the matching path, one to eight versions, each with a stamp "sha256:" and 64 hex
   digits (the SHA-256 of the game file's decompressed bytes), a time, the mods it names, and the full form. A companion
   whose newest stamp does not match its game file now is stale: allowed, and said. One whose game file is gone is said
   too. A vault entry that is all mod items has no game file and no stamp. A profile file's companion (kind component,
   the player's save and the inventory) names its component's type, gives each version the component's data version,
   and may have a version whose full form is null: the game's file was complete when it was written.
3. Chips and uploads (stage 5): no chip's saved items (a "StoredItems" list, in any saved object of any game file) and no
   profile's uploaded items (SaveData\\Profile<N>\\footlong.base\\VendOS.json.gz, "UploadedItems") name a mod's content ID,
   each said apart. TubeKit's own record of a profile's uploads (TubeKit\\Saves\\SaveData\\Profile<N>\\tubekit\\
   Uploads.json.gz) is well formed: format 1, kind uploads, a list of content IDs of modules other than the game's, none
   twice. A record whose profile has no VendOS file is said (the next start begins it anew).
5. Custom campaigns: no game file names a campaign, loadout, or game mode of TubeKit's (the general rule 1 covers it,
   and the panel's picks, SaveData\Profile<N>\footlong.base\FacilityPrefs.json.gz, and a run in progress,
   FacilityRunInProgress.json.gz, are said apart). TubeKit's own record of a profile's campaigns (TubeKit\Saves\
   SaveData\Profile<N>\tubekit\Campaigns.json.gz) is well formed: format 1, kind campaigns, the picks as content IDs
   of modules other than the game's, and per campaign whole numbers of runs, deaths, finishes, deepest stage, and best
   score, with no more deaths or finishes than runs.
TubeKit\\Backups is copies of earlier saves and is not read.

Exit code 0 when every rule holds, 1 when one does not, 2 for a wrong command line.
"""
import argparse
import gzip
import hashlib
import json
import os
import re
import sys

GAME_MODULE = "footlong.base"
KINDS = ("component", "vault-object", "vault-loadout", "vault-scene")
MAX_VERSIONS = 8
STAMP = re.compile(r"^sha256:[0-9a-f]{64}$")
COMPANION_SUFFIX = ".tubekit.json.gz"


def module_of(ref):
    """the content module of an "extref://module/path" text"""
    rest = ref[len("extref://"):]
    return rest.split("/", 1)[0]


def walk_strings(node, path="$"):
    """(path, text) of every string in a JSON value"""
    if isinstance(node, str):
        yield path, node
    elif isinstance(node, dict):
        for k, v in node.items():
            yield from walk_strings(v, path + "." + str(k))
    elif isinstance(node, list):
        for i, v in enumerate(node):
            yield from walk_strings(v, "%s[%d]" % (path, i))


def read_gz(path):
    with open(path, "rb") as f:
        return gzip.decompress(f.read())


def stamp_of(raw):
    return "sha256:" + hashlib.sha256(raw).hexdigest()


def rel(root, path):
    return os.path.relpath(path, root).replace(os.sep, "/")


def game_files(root):
    for top in ("SaveData", "Vault"):
        base = os.path.join(root, top)
        for dp, _, fns in os.walk(base):
            for fn in sorted(fns):
                if fn.lower().endswith(".json.gz"):
                    yield os.path.join(dp, fn)


RECORD = re.compile(r"^TubeKit/Saves/SaveData/Profile\d+/tubekit/Uploads\.json\.gz$")
CAMPAIGN_RECORD = re.compile(r"^TubeKit/Saves/SaveData/Profile\d+/tubekit/Campaigns\.json\.gz$")
PANEL = re.compile(r"^SaveData/Profile\d+/footlong\.base/(FacilityPrefs|FacilityRunInProgress)\.json\.gz$")
VENDOS = re.compile(r"^SaveData/Profile\d+/footlong\.base/VendOS\.json\.gz$")


def companions(root):
    base = os.path.join(root, "TubeKit", "Saves")
    for dp, _, fns in os.walk(base):
        for fn in sorted(fns):
            p = os.path.join(dp, fn)
            if fn.lower().endswith(".json.gz") and not RECORD.match(rel(root, p)) and not CAMPAIGN_RECORD.match(rel(root, p)):
                yield p


def records(root):
    """TubeKit's records of uploads, one per profile"""
    base = os.path.join(root, "TubeKit", "Saves", "SaveData")
    for dp, _, fns in os.walk(base):
        for fn in sorted(fns):
            p = os.path.join(dp, fn)
            if RECORD.match(rel(root, p)):
                yield p


def campaign_records(root):
    """TubeKit's records of custom campaigns, one per profile"""
    base = os.path.join(root, "TubeKit", "Saves", "SaveData")
    for dp, _, fns in os.walk(base):
        for fn in sorted(fns):
            p = os.path.join(dp, fn)
            if CAMPAIGN_RECORD.match(rel(root, p)):
                yield p


def check_panel(root, path, allow, problems):
    """custom campaigns: the panel's picks and a run in progress name no mod, said apart from the general rule"""
    r = rel(root, path)
    if not PANEL.match(r):
        return
    try:
        doc = json.loads(read_gz(path).decode("utf-8-sig"))
    except Exception:  # noqa: BLE001 - the general rule says it cannot be read
        return
    for where, text in walk_strings(doc):
        if text.startswith("extref://") and module_of(text) != GAME_MODULE and module_of(text) not in allow:
            problems.append("%s: names a custom campaign's %s at %s" % (r, text, where))


def check_campaign_record(root, path, problems, notes):
    r = rel(root, path)
    try:
        doc = json.loads(read_gz(path).decode("utf-8-sig"))
    except Exception as e:  # noqa: BLE001
        problems.append("%s: cannot be read (%s: %s)" % (r, type(e).__name__, e))
        return
    bad = []
    if not isinstance(doc, dict) or doc.get("format") != 1 or doc.get("kind") != "campaigns":
        problems.append("%s: not TubeKit's record of campaigns (format 1, kind campaigns)" % r)
        return
    choice = doc.get("choice", {})
    if not isinstance(choice, dict):
        bad.append("choice must be an object")
        choice = {}
    for k in ("campaign", "loadout", "freePlayCampaign", "freePlayLoadout"):
        v = choice.get(k)
        if v is not None and (not isinstance(v, str) or not v.startswith("extref://")):
            bad.append("choice.%s %r is not a content ID" % (k, v))
    stage = choice.get("freePlayStage")
    if stage is not None and (not isinstance(stage, int) or isinstance(stage, bool) or stage < 0):
        bad.append("choice.freePlayStage %r is not a stage number" % (stage,))
    camps = doc.get("campaigns", {})
    if not isinstance(camps, dict):
        bad.append("campaigns must be an object")
        camps = {}
    for cid, t in camps.items():
        if not cid.startswith("extref://") or module_of(cid) == GAME_MODULE:
            bad.append("campaigns: %s is not a custom campaign's content ID" % cid)
        if not isinstance(t, dict):
            bad.append("campaigns[%s] is not an object" % cid)
            continue
        nums = {k: t.get(k) for k in ("runs", "deaths", "finishes", "deepestStage", "bestScore")}
        if not all(isinstance(v, int) and not isinstance(v, bool) and v >= 0 for v in nums.values()):
            bad.append("campaigns[%s]: runs, deaths, finishes, deepestStage, and bestScore must be whole numbers from 0" % cid)
        elif nums["deaths"] > nums["runs"] or nums["finishes"] > nums["runs"]:
            bad.append("campaigns[%s]: more deaths or finishes than runs" % cid)
    for b in bad:
        problems.append("%s: %s" % (r, b))
    if not bad:
        notes.append("%s: picks %s, %d campaign(s) with a record" % (r, ", ".join(sorted(k for k in choice)) or "none", len(camps)))


def walk_chips(node, path="$"):
    """(path, list) of every chip's saved items in a JSON value: a "StoredItems" list, in a JObject state or nested"""
    if isinstance(node, dict):
        for k, v in node.items():
            if k == "StoredItems" and isinstance(v, list):
                yield path + "." + k, v
            yield from walk_chips(v, path + "." + str(k))
    elif isinstance(node, list):
        for i, v in enumerate(node):
            yield from walk_chips(v, "%s[%d]" % (path, i))


def check_chips_and_uploads(root, path, allow, problems, counts):
    """stage 5: a chip's items and a profile's uploads name no mod, each said apart from the general rule"""
    r = rel(root, path)
    try:
        doc = json.loads(read_gz(path).decode("utf-8-sig"))
    except Exception:  # noqa: BLE001 - the general rule says it cannot be read
        return
    for where, items in walk_chips(doc):
        counts["chips"] += 1
        for x in items:
            if isinstance(x, str) and x.startswith("extref://") and module_of(x) != GAME_MODULE and module_of(x) not in allow:
                problems.append("%s: a chip's saved items name the mod's %s at %s" % (r, x, where))
    if VENDOS.match(r):
        counts["uploads"] += 1
        data = doc.get("Data") if isinstance(doc, dict) else None
        up = data.get("UploadedItems") if isinstance(data, dict) else None
        for x in up if isinstance(up, list) else []:
            if isinstance(x, str) and x.startswith("extref://") and module_of(x) != GAME_MODULE and module_of(x) not in allow:
                problems.append("%s: the uploaded items name the mod's %s" % (r, x))


def check_record(root, path, problems, notes):
    r = rel(root, path)
    try:
        doc = json.loads(read_gz(path).decode("utf-8-sig"))
    except Exception as e:  # noqa: BLE001
        problems.append("%s: cannot be read (%s: %s)" % (r, type(e).__name__, e))
        return
    bad = []
    if not isinstance(doc, dict) or doc.get("format") != 1 or doc.get("kind") != "uploads":
        bad.append("not TubeKit's record of uploads (format 1, kind uploads)")
    items = doc.get("items") if isinstance(doc, dict) else None
    if not isinstance(items, list):
        bad.append("items must be a list")
        items = []
    for i, x in enumerate(items):
        if not isinstance(x, str) or not x.startswith("extref://"):
            bad.append("items[%d] %r is not a content ID" % (i, x))
        elif module_of(x) == GAME_MODULE:
            bad.append("items[%d] %s is the game's: the game's own file keeps it" % (i, x))
    if len([x for x in items if isinstance(x, str)]) != len(set(x for x in items if isinstance(x, str))):
        bad.append("an item is named twice")
    for b in bad:
        problems.append("%s: %s" % (r, b))
    if bad:
        return
    profile = r.split("/")[3]
    game = "SaveData/%s/footlong.base/VendOS.json.gz" % profile
    if not os.path.isfile(os.path.join(root, *game.split("/"))):
        notes.append("%s: %s is gone, so the next start begins the record anew" % (r, game))
    else:
        notes.append("%s: keeps %d uploaded mod item(s) out of %s" % (r, len(items), game))


def check_game_file(root, path, allow, problems):
    r = rel(root, path)
    try:
        doc = json.loads(read_gz(path).decode("utf-8-sig"))
    except Exception as e:  # noqa: BLE001 - any read failure is the finding
        problems.append("%s: cannot be read (%s: %s)" % (r, type(e).__name__, e))
        return 0
    n = 0
    for where, text in walk_strings(doc):
        if text.startswith("extref://"):
            n += 1
            mod = module_of(text)
            if mod != GAME_MODULE and mod not in allow:
                problems.append("%s: names %s at %s" % (r, text, where))
    return n


MAX_STEM = 32


def stem_of(game_rel):
    """the companion's file name without its suffix (SaveCompanions.Stem): the game file's name when it is at most 32
    characters, else its first 20, "~", and the first 12 hex digits of the SHA-256 of the game file's relative path"""
    file = game_rel.rsplit("/", 1)[-1]
    stem = file[:-len(".json.gz")]
    if len(stem) <= MAX_STEM:
        return stem
    return stem[:20] + "~" + hashlib.sha256(game_rel.encode("utf-8")).hexdigest()[:12]


def expected_companion(game_rel):
    """the companion's path inside TubeKit/Saves for a game file's relative path"""
    if not game_rel.lower().endswith(".json.gz"):
        return None
    folder = game_rel.rsplit("/", 1)[0]
    return "TubeKit/Saves/" + folder + "/" + stem_of(game_rel) + COMPANION_SUFFIX


def check_companion(root, path, problems, notes):
    r = rel(root, path)
    if not r.endswith(COMPANION_SUFFIX):
        problems.append("%s: not named *%s" % (r, COMPANION_SUFFIX))
        return
    try:
        doc = json.loads(read_gz(path).decode("utf-8-sig"))
    except Exception as e:  # noqa: BLE001
        problems.append("%s: cannot be read (%s: %s)" % (r, type(e).__name__, e))
        return
    if not isinstance(doc, dict):
        problems.append("%s: not a JSON object" % r)
        return
    bad = []
    if doc.get("format") != 1:
        bad.append("format is %r, not 1" % doc.get("format"))
    kind = doc.get("kind")
    if kind not in KINDS:
        bad.append("kind %r is not one of %s" % (kind, ", ".join(KINDS)))
    game = doc.get("game")
    all_mod = game is None
    if all_mod:
        if kind != "vault-object":
            bad.append("only a vault entry that is all mod items has no game file")
        entry = doc.get("name")
        if not isinstance(entry, str) or not entry:
            bad.append("a vault entry that is all mod items names itself (name)")
        elif expected_companion("Vault/Objects/" + entry + ".json.gz") != r:
            bad.append("a vault entry that is all mod items named %s belongs at %s" % (entry, expected_companion("Vault/Objects/" + entry + ".json.gz")))
    elif not isinstance(game, str) or "\\" in game or game.startswith("/") or ".." in game.split("/") \
            or not (game.startswith("SaveData/") or game.startswith("Vault/")):
        bad.append("game %r is not a path under SaveData/ or Vault/" % (game,))
    elif expected_companion(game) != r:
        bad.append("its game file %s would have the companion %s" % (game, expected_companion(game)))
    if kind == "component":
        if not isinstance(game, str) or not game.startswith("SaveData/"):
            bad.append("a component's game file is under SaveData/")
        if not isinstance(doc.get("type"), str) or not doc.get("type"):
            bad.append("a component's companion names its type")
    versions = doc.get("versions")
    if not isinstance(versions, list) or not 1 <= len(versions) <= MAX_VERSIONS:
        bad.append("versions must be a list of 1 to %d" % MAX_VERSIONS)
        versions = versions if isinstance(versions, list) else []
    for i, v in enumerate(versions):
        at = "versions[%d]" % i
        if not isinstance(v, dict):
            bad.append(at + " is not an object")
            continue
        s = v.get("stamp")
        if all_mod:
            if s is not None:
                bad.append(at + ".stamp must be null for an entry with no game file")
        elif not isinstance(s, str) or not STAMP.match(s):
            bad.append("%s.stamp %r is not sha256: and 64 hex digits" % (at, s))
        if not isinstance(v.get("written"), str) or not v.get("written"):
            bad.append(at + ".written is missing")
        mods = v.get("mods")
        if not isinstance(mods, list) or not all(isinstance(m, dict) and isinstance(m.get("key"), str) and m.get("key")
                                                   and isinstance(m.get("name"), str) for m in mods):
            bad.append(at + ".mods must be a list of {key, name}")
        full = v.get("full")
        if kind == "component":
            if not isinstance(v.get("dataVersion"), int) or isinstance(v.get("dataVersion"), bool):
                bad.append(at + ".dataVersion is not a number")
            if full is not None and not isinstance(full, dict):
                bad.append(at + ".full is not the component's data or null")
        elif not isinstance(full, (dict, list)):
            bad.append(at + ".full is not the saved object")
    for b in bad:
        problems.append("%s: %s" % (r, b))
    if bad or all_mod:
        if all_mod and not bad:
            notes.append("%s: a vault entry that is all mod items" % r)
        return
    gp = os.path.join(root, *game.split("/"))
    if not os.path.isfile(gp):
        notes.append("%s: its game file %s is gone (an orphan)" % (r, game))
        return
    try:
        now = stamp_of(read_gz(gp))
    except Exception as e:  # noqa: BLE001
        notes.append("%s: its game file cannot be read (%s)" % (r, e))
        return
    stamps = [v.get("stamp") for v in versions if isinstance(v, dict)]
    match = next((v for v in versions if isinstance(v, dict) and v.get("stamp") == now), None)
    if match is not None and match.get("full") is None:
        notes.append("%s: says %s is complete as the game wrote it (no mod item)" % (r, game))
    elif stamps and stamps[0] == now:
        notes.append("%s: applies (its newest version matches %s)" % (r, game))
    elif now in stamps:
        notes.append("%s: an older version matches %s (a restored backup)" % (r, game))
    else:
        notes.append("%s: stale, no version matches %s now" % (r, game))


def check(root, allow=()):
    """-> (problems, notes, counts)"""
    problems, notes = [], []
    root = os.path.abspath(root)
    files = ids = comps = recs = crecs = 0
    stage5 = {"chips": 0, "uploads": 0}
    for p in game_files(root):
        files += 1
        ids += check_game_file(root, p, set(allow), problems)
        check_chips_and_uploads(root, p, set(allow), problems, stage5)
        check_panel(root, p, set(allow), problems)
    for p in companions(root):
        comps += 1
        check_companion(root, p, problems, notes)
    for p in records(root):
        recs += 1
        check_record(root, p, problems, notes)
    for p in campaign_records(root):
        crecs += 1
        check_campaign_record(root, p, problems, notes)
    return problems, notes, {"game_files": files, "content_ids": ids, "companions": comps, "chips": stage5["chips"],
                             "upload_files": stage5["uploads"], "upload_records": recs, "campaign_records": crecs}


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("userdata", help="the game's data folder, such as a test run's <out>\\userdata")
    ap.add_argument("--allow", action="append", default=[], help="a content module the game's files may name")
    ap.add_argument("--json", action="store_true", help="the result as JSON")
    a = ap.parse_args(argv)
    if not os.path.isdir(a.userdata):
        print("no such folder: " + a.userdata, file=sys.stderr)
        return 2
    problems, notes, counts = check(a.userdata, a.allow)
    if a.json:
        print(json.dumps({"ok": not problems, "problems": problems, "notes": notes, "counts": counts}, indent=2))
    else:
        print("%d game file(s), %d content ID(s), %d companion(s), %d chip(s), %d uploads file(s), %d record(s) of uploads, %d record(s) of campaigns"
              % (counts["game_files"], counts["content_ids"], counts["companions"], counts["chips"], counts["upload_files"], counts["upload_records"],
                 counts["campaign_records"]))
        for n in notes:
            print("  " + n)
        for p in problems:
            print("PROBLEM " + p)
        print("PASS" if not problems else "FAIL: %d problem(s)" % len(problems))
    return 0 if not problems else 1


if __name__ == "__main__":
    sys.exit(main())
