"""Updates from GitHub, TubeKit's side: tubekit.json's "github", the manifest packaging writes, the check that the zip's
name, its manifest, and its plugin say one version, and release-check (GitHub is a fake here: no test touches the
network). release-check uses RETUBED's own rules (recomp/release/modupdate.py): TUBEKIT_RECOMP, or the RETUBED source
beside TubeKit.

    python tests\\tools\\test_updates.py
"""
import hashlib
import io
import json
import os
import sys
import unittest
import zipfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _env  # noqa: E402

from tk import package  # noqa: E402
from tk.common import ToolError  # noqa: E402
from tk.project import Project, valid_github  # noqa: E402
from tk.releasecheck import release_check  # noqa: E402
from tk.retubed import Retubed  # noqa: E402

RECOMP = _env.use_recomp()


def project(tmp, **kw):
    data = {"guid": "tester.good", "name": "Good Mod", "version": "1.2.0", "author": "tester", "description": "Good.",
            "tubekit": "0.4.0", "package": {"name": "Good_Mod", "files": []}}
    data.update(kw)
    os.makedirs(tmp, exist_ok=True)
    with open(os.path.join(tmp, "tubekit.json"), "w", encoding="utf-8") as f:
        json.dump(data, f)
    return Project.load(tmp)


class Field(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_upd_")
        self.addCleanup(cleanup)

    def test_the_field_is_owner_slash_repo(self):
        for good in ("yourname/MyMod", "a/b", "Some-One/Rail-Kit", "a/b.c_d-e"):
            self.assertTrue(valid_github(good), good)
        for bad in ("", "a", "a/b/c", "https://github.com/a/b", "a/b.git", "a/..", "-a/b", "a--b/c", "a b/c", None, 3):
            self.assertFalse(valid_github(bad), bad)

    def test_tubekit_json_says_what_is_wrong(self):
        p = project(os.path.join(self.tmp, "a"), github="https://github.com/yourname/MyMod")
        self.assertTrue(any('"github" must be the repository as owner/repo' in x for x in p.problems()))
        for ok in (None, "", "  ", "yourname/MyMod"):
            kw = {} if ok is None else {"github": ok}
            p = project(os.path.join(self.tmp, "b" + str(len(str(ok)))), **kw)
            self.assertEqual(p.problems(), [], ok)
        self.assertIsNone(project(os.path.join(self.tmp, "c"), github="  ").github)
        self.assertTrue(project(os.path.join(self.tmp, "d"), github=5).problems())

    def test_the_manifest_carries_it_only_when_given(self):
        p = project(os.path.join(self.tmp, "e"), github="yourname/MyMod", retubedVersion="0.2.17")
        man = json.loads(package.manifest(p))
        self.assertEqual((man["github"], man["retubed"]), ("yourname/MyMod", "0.2.17"))
        p = project(os.path.join(self.tmp, "f"))
        self.assertNotIn("github", json.loads(package.manifest(p)))
        self.assertNotIn("retubed", json.loads(package.manifest(p)))

    def test_the_oldest_retubed_is_three_numbers(self):
        for ok in (None, "", "0.2.17", "1.0.0"):
            kw = {} if ok is None else {"retubedVersion": ok}
            self.assertEqual(project(os.path.join(self.tmp, "r" + str(ok)), **kw).problems(), [], ok)
        for bad in ("0.2", "v0.2.17", "latest", 17):
            p = project(os.path.join(self.tmp, "x" + str(bad)), retubedVersion=bad)
            self.assertTrue(any('"retubedVersion"' in x for x in p.problems()), bad)
        # "retubed" in tubekit.json stays the RETUBED folder
        p = project(os.path.join(self.tmp, "y"), retubed="C:\\RETUBED", retubedVersion="0.2.17")
        self.assertEqual((p.retubed, p.retubed_version), ("C:\\RETUBED", "0.2.17"))

    def test_the_zip_name_manifest_and_plugin_say_one_version(self):
        p = project(os.path.join(self.tmp, "g"), github="yourname/MyMod")
        path = os.path.join(self.tmp, "dist", package.zip_name(p))
        package.write_zip(path, p, [])
        self.assertEqual(package.check_zip(path, p, "1.2.0"), [])
        self.assertEqual(len(package.check_zip(path, p, "1.1.0")), 1)
        other = os.path.join(self.tmp, "dist", "tester-Good_Mod-1.1.0.zip")
        os.replace(path, other)
        self.assertEqual(len(package.check_zip(other, p, "1.2.0")), 1)
        q = project(os.path.join(self.tmp, "h"), github="someone/Else")
        self.assertEqual(len(package.check_zip(other, q, "1.2.0")), 2)
        q = project(os.path.join(self.tmp, "i"), github="yourname/MyMod", retubedVersion="0.2.17")
        self.assertEqual(len(package.check_zip(other, q, "1.2.0")), 2)       # the name's version, and no "retubed"


class Resp:
    def __init__(self, status, body=b"", headers=None):
        self.status, self.fp, self.headers = status, io.BytesIO(body), headers or {}

    def header(self, name):
        return self.headers.get(name)

    def read(self, n=-1):
        return self.fp.read(n)

    def close(self):
        pass


class FakeNet:
    def __init__(self, status, release=None):
        self.status, self.release, self.calls = status, release, []

    def open(self, url, headers, timeout=20):
        self.calls.append((url, headers))
        return Resp(self.status, json.dumps(self.release).encode() if self.release is not None else b"")


@unittest.skipUnless(RECOMP and os.path.isfile(os.path.join(RECOMP, "release", "modupdate.py")),
                     "set TUBEKIT_RECOMP to RETUBED's source (the folder with release\\modupdate.py)")
class ReleaseCheck(unittest.TestCase):
    def setUp(self):
        self.tmp, cleanup = _env.temp("tk_relchk_")
        self.addCleanup(cleanup)
        self.r = Retubed(os.path.join(self.tmp, "no RETUBED here"))
        self.p = project(os.path.join(self.tmp, "mod"), github="yourname/MyMod")
        self.said = []
        self.zip = os.path.join(self.p.root, "dist", package.zip_name(self.p))
        package.write_zip(self.zip, self.p, [])
        with open(self.zip, "rb") as f:
            self.blob = f.read()

    def release(self, tag="v1.2.0", name=None, digest=None, **kw):
        name = name or package.zip_name(self.p)
        a = {"name": name, "size": len(self.blob),
             "digest": digest if digest is not None else "sha256:" + hashlib.sha256(self.blob).hexdigest(),
             "browser_download_url": f"https://github.com/yourname/MyMod/releases/download/{tag}/{name}"}
        return dict({"tag_name": tag, "draft": False, "prerelease": False, "body": "", "assets": [a]}, **kw)

    def run_check(self, net):
        return release_check(self.p, self.r, net=net, say=self.said.append)

    def test_a_good_release_is_offered_and_is_the_zip_in_dist(self):
        net = FakeNet(200, self.release())
        self.assertEqual(self.run_check(net), 0, self.said)
        self.assertEqual(len(net.calls), 1)
        self.assertEqual(net.calls[0][0], "https://api.github.com/repos/yourname/MyMod/releases/latest")
        self.assertTrue(any(s.startswith("Players with an older version are offered 1.2.0") for s in self.said))
        self.assertTrue(self.said[-1].startswith("It is the zip in "))

    def test_what_stops_an_offer(self):
        for net, words in ((FakeNet(404), "has no published release"),
                           (FakeNet(301), "moved"),
                           (FakeNet(200, self.release(tag="v1.2.0-beta")), "is not v<three numbers>"),
                           (FakeNet(200, self.release(prerelease=True)), "draft or a prerelease"),
                           (FakeNet(200, self.release(name="tester-Good_Mod-1.2.0 (2).zip")), "has no asset named"),
                           (FakeNet(200, self.release(digest="")), "no SHA-256 checksum")):
            self.said.clear()
            self.assertEqual(self.run_check(net), 1, words)
            self.assertTrue(any(words in s for s in self.said), (words, self.said))

    def test_another_zip_on_github_than_in_dist(self):
        net = FakeNet(200, self.release(digest="sha256:" + "0" * 64))
        self.assertEqual(self.run_check(net), 1)
        self.assertIn("The zip on GitHub is not", self.said[-1])

    def test_a_rate_limit_and_no_field(self):
        with self.assertRaises(ToolError):
            self.run_check(FakeNet(403))
        p = project(os.path.join(self.tmp, "nofield"))
        with self.assertRaises(ToolError):
            release_check(p, self.r, net=FakeNet(200, self.release()), say=self.said.append)


if __name__ == "__main__":
    unittest.main()
