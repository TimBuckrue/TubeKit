"""What the Import tests share: the path to tubekit_py, made-up Unity objects for the layers above the file reader,
and where RETUBED and H3VR are, from environment variables (nothing local is written into the repository):

    TUBEKIT_RETUBED   a RETUBED folder set up once (app\\dotnet, app\\tools\\roslyn, recompdata\\game): the .NET test
    TUBEKIT_H3VR      1 to run the tests that read the first game when it is installed, or its folder
    TUBEKIT_F45       the original mod's repository folder, for the comparison with its extractor
    TUBEKIT_H3VR_MOD  a first-game mod (folder or zip) the tester supplies, for the tests that read a real mod

A test whose part is missing is skipped, and says what to set.
"""
import glob
import json
import os
import shutil
import subprocess
import sys
import tempfile
import types

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
PY = os.path.join(ROOT, "python")
if PY not in sys.path:
    sys.path.insert(0, PY)
sys.dont_write_bytecode = True


def tmpdir(test, prefix="tk_import_"):
    d = tempfile.mkdtemp(prefix=prefix)
    test.addCleanup(shutil.rmtree, d, True)
    return d


def retubed():
    d = os.environ.get("TUBEKIT_RETUBED")
    return d if d and os.path.isdir(os.path.join(d, "app")) else None


def h3vr_install():
    """the first game's folder when TUBEKIT_H3VR asks for the tests that read it, else None"""
    v = os.environ.get("TUBEKIT_H3VR")
    if not v:
        return None
    from tubekit_py import h3vr
    inst, _ = h3vr.find_h3vr(None if v == "1" else v, log=lambda *_: None)
    return inst


# ----------------------------------------------------------------------------- made-up Unity objects
def pptr(pid, fid=0):
    return {"m_FileID": fid, "m_PathID": pid}


class FakeFile:
    def __init__(self, name, externals=()):
        self.name = name
        self.objects = {}
        self.externals = [types.SimpleNamespace(path=p) for p in externals]


class FakeObj:
    def __init__(self, f, pid, type_name, tree=None, read=None, raw=b"", has_tree=True):
        self.assets_file, self.path_id = f, pid
        self.type = types.SimpleNamespace(name=type_name)
        self._tree, self._read, self._raw = tree or {}, read, raw
        self.serialized_type = types.SimpleNamespace(node=True if has_tree else None)
        f.objects[pid] = self

    def read_typetree(self):
        return self._tree

    def read(self):
        return self._read

    def get_raw_data(self):
        return self._raw


class Prefabs:
    """builds a made-up bundle file: game objects with transforms, components, and scripts"""

    def __init__(self, name="cab-test"):
        self.f = FakeFile(name)
        self.next = 1000
        self.container = []
        self.scripts = {}

    def _pid(self):
        self.next += 1
        return self.next

    def go(self, name, parent=None, pos=(0, 0, 0), rot=(0, 0, 0, 1), scale=(1, 1, 1), active=True, asset=None):
        g, t = self._pid(), self._pid()
        FakeObj(self.f, g, "GameObject", {"m_Name": name, "m_IsActive": 1 if active else 0, "m_Component": [{"component": pptr(t)}]})
        ptr = self.f.objects[parent].read_typetree()["m_Component"][0]["component"]["m_PathID"] if parent else 0
        FakeObj(self.f, t, "Transform", {"m_GameObject": pptr(g), "m_Father": pptr(ptr), "m_Children": [],
                                         "m_LocalPosition": dict(zip("xyz", pos)), "m_LocalRotation": dict(zip("xyzw", rot)),
                                         "m_LocalScale": dict(zip("xyz", scale))})
        if parent:
            self.f.objects[ptr].read_typetree()["m_Children"].append(pptr(t))
        if asset:
            self.container.append((asset, {"asset": pptr(g)}))
        return g

    def comp(self, g, type_name, tree=None, read=None, raw=b""):
        c = self._pid()
        t = dict(tree or {})
        t.setdefault("m_GameObject", pptr(g))
        FakeObj(self.f, c, type_name, t, read, raw)
        self.f.objects[g].read_typetree()["m_Component"].append({"component": pptr(c)})
        return c

    def script(self, g, cls, fields, assembly="Assembly-CSharp.dll", namespace="FistVR"):
        if cls not in self.scripts:
            sid = self._pid()
            FakeObj(self.f, sid, "MonoScript", {}, types.SimpleNamespace(m_ClassName=cls, m_Namespace=namespace, m_AssemblyName=assembly))
            self.scripts[cls] = sid
        t = {"m_Enabled": 1, "m_Script": pptr(self.scripts[cls]), "m_Name": ""}
        t.update(fields)
        return self.comp(g, "MonoBehaviour", t)

    def finish(self):
        FakeObj(self.f, self._pid(), "AssetBundle", {"m_Container": self.container})
        return {self.f.name: self.f}


def compile_cs(main, sources, out_dir):
    """a test's .cs and some of src\\*.cs compiled with TUBEKIT_RETUBED's compiler against its .NET:
    (dotnet.exe, the DLL, environment). Raises AssertionError with the compiler's output."""
    sys.path.insert(0, os.path.join(ROOT, "tools"))
    from build import find_csc, is_managed
    r = retubed()
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    shared = sorted(glob.glob(os.path.join(r, "app", "dotnet", "shared", "Microsoft.NETCore.App", "*")))[-1]
    refs = [f for f in glob.glob(os.path.join(shared, "*.dll")) if is_managed(f)]
    os.makedirs(out_dir, exist_ok=True)
    name = os.path.splitext(os.path.basename(main))[0]
    out = os.path.join(out_dir, name + ".dll")
    src = [main] + [os.path.join(ROOT, "src", n) for n in sources]
    rsp = os.path.join(out_dir, name + ".rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join(["-nologo", "-noconfig", "-nostdlib+", "-target:exe", "-langversion:latest", "-nullable:disable",
                           "-warn:4", f'-out:"{out}"'] + [f'-r:"{x}"' for x in refs] + [f'"{x}"' for x in src]) + "\n")
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_ROLL_FORWARD="Major", DOTNET_NOLOGO="1")
    c = subprocess.run([dotnet, find_csc(os.path.join(r, "app", "tools", "roslyn")), "-noconfig", "@" + rsp],
                       capture_output=True, encoding="utf-8", errors="replace", env=env)
    assert c.returncode == 0 and ": warning " not in c.stdout, c.stdout + c.stderr
    with open(os.path.join(out_dir, name + ".runtimeconfig.json"), "w") as f:
        json.dump({"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App",
                                                                      "version": os.path.basename(shared)}}}, f)
    return dotnet, out, env
