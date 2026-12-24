"""The spawn kind "item": a game item by its full content ID, or an item of items.json beside the level by its ID.

It follows src\\Levels\\Features\\Spawns\\ItemSpawnKind.cs rule by rule, with the same messages.
"""
import re

from ...itempkg import Mistake, _req_text
from . import is_content_id

WORD = "item"
LABEL = "Item"
ORDER = 100

ID_CHARS = re.compile(r"^[A-Za-z0-9_]+$")
ID_RULE = "must be a full content ID that starts with extref://, or the ID of an item in items.json."


def read(r, v, p, s):
    iid = _req_text(v, "id", p + ".id")
    if iid.startswith("extref://"):
        if not is_content_id(iid):
            raise Mistake(p + ".id", ID_RULE)
        s["parts"][WORD] = {"id": iid, "own": False, "contentId": None}
        return True
    if not ID_CHARS.match(iid):
        raise Mistake(p + ".id", ID_RULE)
    own = None
    if r.items is not None:
        for it in r.items.get("itemData", []):
            if it["id"] == iid:
                own = it
                break
    if own is None:
        r.warn(p + ".id", "items.json has no item " + iid + ", so the spawn is left out.")
        return False
    s["parts"][WORD] = {"id": iid, "own": True, "contentId": own.get("contentId")}
    return True


def digest(s):
    i = s["parts"].get(WORD)
    if i is None:
        return "-"
    return ("own " if i["own"] else "game ") + i["id"] + (" " + i["contentId"] if i["contentId"] is not None else "")
