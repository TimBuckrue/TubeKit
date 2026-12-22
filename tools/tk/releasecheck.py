"""release-check: would players be offered the mod's latest GitHub release? Asked the way RETUBED's Mods page asks.

One request to GitHub (api.github.com, the repository's latest release), only when the author runs this. The rules are
RETUBED's own (its recomp/release/modupdate.py, loaded from the RETUBED folder in tubekit.json, or TUBEKIT_RECOMP):
the tag is v<three numbers>, the release is neither a draft nor a prerelease, exactly one asset is
<namespace>-<package name>-<version>.zip, and GitHub has a SHA-256 checksum for it. When dist holds the zip of that
version, its checksum is compared with GitHub's, and its manifest's "github" with tubekit.json's.
"""
import hashlib
import json
import os
import zipfile

from .common import ToolError
from .package import zip_name

WHY = {
    "no_file": "The release has no asset named {zip}. Attach the zip `tubekit.py package` made, under that name.",
    "two_files": "The release has more than one asset named like {zip}. Keep one.",
    "no_checksum": "GitHub has no SHA-256 checksum for {zip}. Upload it again: GitHub computes one for every upload.",
    "too_large": "{zip} is larger than 1 GB. The Mods page does not install it.",
    "bad_address": "{zip} is not stored with the release. Attach the file to the release itself.",
}


def _sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def release_check(project, r, net=None, say=print):
    """-> 0 when players with an older version are offered the latest release, else 1"""
    project.check()
    repo = project.github
    if not repo:
        raise ToolError('tubekit.json has no "github". Add "github": "owner/repo" and package again: players are then '
                        "offered your releases there.")
    mu = r.modupdate()
    if mu is None:
        raise ToolError(f"{r.root} has no mod update code (modupdate.py). Update RETUBED, or set TUBEKIT_RECOMP to a "
                        "RETUBED source tree.")
    say(f"Asking GitHub for the latest release of {repo} (one request).")
    try:
        resp, release = mu.look(net or mu.NET, repo, None)
    except (OSError, ValueError, mu.Blocked) as e:
        raise ToolError(f"GitHub could not be asked: {e}")
    if resp.status == 404:
        say(f"github.com/{repo} has no published release, or the repository is private. Drafts and prereleases do not "
            "count. Players are offered nothing.")
        return 1
    if resp.status in (301, 302, 307, 308):
        say(f"github.com/{repo} moved. Players who have the mod see that it moved and are offered nothing. Set "
            '"github" to the new owner/repo and release again.')
        return 1
    if resp.status in (403, 429):
        raise ToolError("GitHub's limit of requests for this address is used up. Try again in an hour.")
    if resp.status != 200 or release is None:
        raise ToolError(f"GitHub answered {resp.status}.")
    tag = release.get("tag_name")
    want = (project.namespace, project.package_name)
    offer = mu.evaluate(release, {"repo": repo, "version": "0.0.0", "want": want})
    if offer is None:
        if release.get("draft") or release.get("prerelease"):
            say(f"The latest release, {tag}, is a draft or a prerelease. Players are offered nothing.")
        else:
            say(f'The latest release\'s tag, {tag!r}, is not v<three numbers> such as v{project.version}. Players '
                "are offered nothing.")
        return 1
    zipn = f"{want[0]}-{want[1]}-{offer['version']}.zip"
    if offer["problem"]:
        say(WHY.get(offer["problem"], offer["problem"]).format(zip=zipn) + " Players are offered nothing.")
        return 1
    say(f"Players with an older version are offered {offer['version']}: {offer['asset']}, {offer['size']:,} bytes, "
        f"SHA-256 {offer['sha256']}.")
    if offer["version"] != project.version:
        say(f"tubekit.json is at {project.version}. Package and release it when it is ready.")
    local = os.path.join(project.path("dist"), zip_name(project))
    if offer["version"] == project.version and os.path.isfile(local):
        if _sha(local) != offer["sha256"]:
            say(f"The zip on GitHub is not {local}. Upload that one, or package again if you changed the mod.")
            return 1
        try:
            with zipfile.ZipFile(local) as z:
                man = json.loads(z.read("manifest.json").decode("utf-8"))
        except (OSError, KeyError, ValueError, zipfile.BadZipFile):
            man = {}
        if man.get("github") != repo:
            say(f'Its manifest names {man.get("github")!r}, not {repo}. Players\' Mods page refuses the update. '
                "Package again.")
            return 1
        say(f"It is the zip in {local}.")
    return 0
