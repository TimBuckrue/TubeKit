"""The shared material rule set on the converter's side: each case of tests\\import\\vectors\\materials.json is a
made-up first-game material, and the record item_material writes for it must match. When the Items module's vectors
(tests\\items\\vectors\\materials.json) are present, every record this file expects must also be one their rules
accept."""
import json
import os
import sys
import types
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _support  # noqa: E402
from _support import FakeFile, FakeObj, pptr  # noqa: E402

from tubekit_py.cache import TextureStore  # noqa: E402
from tubekit_py.materials import item_material  # noqa: E402
from tubekit_py.unity.level import Level  # noqa: E402

VECTORS = os.path.join(_support.HERE, "vectors", "materials.json")


def build(case, pictures):
    f = FakeFile("cab-materials")
    pid = [100]

    def nxt():
        pid[0] += 1
        return pid[0]

    sh = nxt()
    FakeObj(f, sh, "Shader", {}, types.SimpleNamespace(m_ParsedForm=types.SimpleNamespace(m_Name=case["shader"])))
    envs = []
    for prop, t in case["tex"].items():
        name, scale, off = (t, [1, 1], [0, 0]) if isinstance(t, str) else t
        tid = nxt()
        rgba = bytes(pictures[name]) * 16
        FakeObj(f, tid, "Texture2D", {}, types.SimpleNamespace(m_Name=name, m_TextureFormat=4, m_Width=4, m_Height=4,
                                                                 m_MipCount=1, m_StreamData=None, image_data=rgba))
        envs.append((prop, {"m_Texture": pptr(tid), "m_Scale": {"x": scale[0], "y": scale[1]},
                            "m_Offset": {"x": off[0], "y": off[1]}}))
    cols = [(k, dict(zip("rgba", v))) for k, v in case["colors"].items()]
    mid = nxt()
    FakeObj(f, mid, "Material", {"m_Name": case["name"], "m_Shader": pptr(sh), "m_ShaderKeywords": case.get("keywords", ""),
                                 "stringTagMap": [], "m_CustomRenderQueue": -1,
                                 "m_SavedProperties": {"m_TexEnvs": envs, "m_Floats": list(case["floats"].items()),
                                                       "m_Colors": cols}})
    return Level({f.name: f}, f.name), f.objects[mid]


class MaterialVectorsTest(unittest.TestCase):
    def test_cases(self):
        with open(VECTORS, encoding="utf-8") as fh:
            v = json.load(fh)
        for case in v["cases"]:
            with self.subTest(case["name"]):
                lv, mat = build(case, v["textures"])
                store = TextureStore()
                rec, notes = item_material(lv, mat, store)
                self.assertIsNotNone(rec, notes)
                for k, want in case["expect"].items():
                    got = rec.get(k)
                    if k in ("base", "normal", "packed", "emissionMap"):
                        e = store.get(got) if isinstance(got, int) else None
                        got = [e["name"], e["convert"]] if e else None
                    if isinstance(want, list) and want and all(isinstance(x, (int, float)) for x in want):
                        self.assertEqual(len(got), len(want), k)
                        for a, b in zip(got, want):
                            self.assertAlmostEqual(a, b, places=4, msg=k)
                    else:
                        self.assertEqual(got, want, k)

    def test_records_pass_the_package_rules(self):
        """every record the converter writes is one the package reader accepts (written through the writer)"""
        from tubekit_py import items as I
        with open(VECTORS, encoding="utf-8") as fh:
            v = json.load(fh)
        d = _support.tmpdir(self)
        w = I.PackageWriter(d)
        for case in v["cases"]:
            lv, mat = build(case, v["textures"])
            rec, _ = item_material(lv, mat, w.textures)
            w.add_material(rec)
        w.add_item({"id": "Empty", "kind": "prop", "name": "Empty", "nodes": [{"name": "Root"}]})
        w.write()
        self.assertEqual(I.check_folder(d), [])


if __name__ == "__main__":
    unittest.main()
