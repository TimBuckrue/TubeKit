"""Whose content a converted folder holds, and whether it may be shipped.

Every recipe marks each source "own": true (the mod author made it, or has permission to share it) or false (anything
else: the first game's own files, another person's mod). The first game's files are never "own". A folder converted
from any source that is not the author's own may not be shipped: it is converted on each player's PC at first start.

The converter writes the marker file tubekit.origin.json into every folder it writes:

    {
      "format": "tubekit.origin", "version": 1, "producer": "tubekit_py 1.2.0",
      "shippable": false,
      "sources": [ { "id": "game", "kind": "h3vr", "own": false, "what": "H3VR, StreamingAssets/<bundle>" } ],
      "reason": "One sentence for the person who packages the mod."
    }

TubeKit's packager refuses a zip that holds a folder whose marker says "shippable": false (and a marker it cannot
read). The marker names no local path."""
import json
import os

MARKER = "tubekit.origin.json"
FORMAT = "tubekit.origin"
VERSION = 1

NOT_OWN_REASON = ("It holds content converted from {what}, which is not the mod author's own. Convert it on each "
                  "player's PC at first start. Never put it in a mod's zip or a repository.")
OWN_REASON = "Every source is marked as the mod author's own work, so the author may ship it."


def record(sources):
    """the marker for a list of sources: each a dict with id, kind, own, and what (no local path)"""
    srcs = [dict(id=s["id"], kind=s.get("kind", "bundle"), own=bool(s.get("own")) and s.get("kind") != "h3vr",
                 what=s.get("what", s["id"])) for s in sources]
    shippable = bool(srcs) and all(s["own"] for s in srcs)
    from . import PRODUCER
    if shippable:
        reason = OWN_REASON
    else:
        whats = [s["what"] for s in srcs if not s["own"]] or ["an unmarked source"]
        reason = NOT_OWN_REASON.format(what=", ".join(whats))
    return {"format": FORMAT, "version": VERSION, "producer": PRODUCER, "shippable": shippable, "sources": srcs,
            "reason": reason}


def write(out, sources):
    """writes the marker through an OutputFolder; returns it"""
    rec = record(sources)
    out.write_json(MARKER, rec)
    return rec


def read(folder):
    """the marker of a folder, or None when it has none. Raises ValueError when it cannot be read."""
    p = os.path.join(folder, MARKER)
    if not os.path.isfile(p):
        return None
    try:
        with open(p, encoding="utf-8") as f:
            rec = json.load(f)
    except (OSError, ValueError) as e:
        raise ValueError(f"{MARKER} cannot be read ({e})")
    if not isinstance(rec, dict) or rec.get("format") != FORMAT:
        raise ValueError(f"{MARKER} is not a TubeKit origin marker")
    return rec


def may_ship(folder):
    """(True or False, the reason). A folder without a marker may be shipped as far as this marker goes. A marker
    that cannot be read, or one of a newer version, may not."""
    try:
        rec = read(folder)
    except ValueError as e:
        return False, str(e)
    if rec is None:
        return True, "It has no origin marker."
    if rec.get("version", 0) > VERSION:
        return False, f"Its origin marker is version {rec.get('version')}, newer than this tool reads."
    return bool(rec.get("shippable") is True), rec.get("reason", "")


def check(folder):
    """problems of a marker: it says shippable while a source is not the author's own, or it cannot be read"""
    try:
        rec = read(folder)
    except ValueError as e:
        return [str(e)]
    if rec is None:
        return []
    srcs = rec.get("sources") or []
    if rec.get("shippable") and (not srcs or not all(s.get("own") is True and s.get("kind") != "h3vr" for s in srcs)):
        return [f"{MARKER} says the folder may be shipped, but a source is not the author's own"]
    return []
