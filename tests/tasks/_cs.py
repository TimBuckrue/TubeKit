"""Compiles an offline C# test with some of TubeKit's Unity-free sources, on RETUBED's compiler and .NET (no SDK).

Needs TUBEKIT_RETUBED, a RETUBED folder that has been set up once (app\\dotnet, app\\tools\\roslyn, app\\python,
recompdata\\game). Used by tests\\tasks\\test_tasks.py and tests\\bundles\\test_bundles.py.
"""
import glob
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build  # noqa: E402


def retubed():
    d = os.environ.get("TUBEKIT_RETUBED")
    return d if d and os.path.isdir(os.path.join(d, "app")) else None


def python():
    r = retubed()
    p = os.path.join(r, "app", "python", "python.exe") if r else None
    return p if p and os.path.isfile(p) else None


def compile_test(main, sources, out_dir):
    """main (a test's .cs) and TubeKit sources (paths relative to src) -> (dotnet.exe, the DLL, environment).
    Raises AssertionError with the compiler's output."""
    r = retubed()
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    managed = glob.glob(os.path.join(r, "recompdata", "game", "*_Data", "Managed"))
    assert managed, "no recompdata\\game\\*_Data\\Managed in TUBEKIT_RETUBED"
    shared = sorted(glob.glob(os.path.join(r, "app", "dotnet", "shared", "Microsoft.NETCore.App", "*")))[-1]
    refs = [f for f in glob.glob(os.path.join(shared, "*.dll")) if build.is_managed(f)]
    nj = os.path.join(managed[0], "Newtonsoft.Json.dll")
    os.makedirs(out_dir, exist_ok=True)
    shutil.copy2(nj, out_dir)
    name = os.path.splitext(os.path.basename(main))[0]
    out = os.path.join(out_dir, name + ".dll")
    src = [main] + [os.path.join(ROOT, "src", n) for n in sources]
    rsp = os.path.join(out_dir, name + ".rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join(["-nologo", "-noconfig", "-nostdlib+", "-target:exe", "-langversion:latest", "-nullable:disable",
                           "-unsafe-", "-warn:4", "-nowarn:CS8632,CS1591", f'-out:"{out}"', f'-r:"{nj}"'] +
                          [f'-r:"{x}"' for x in refs] + [f'"{x}"' for x in src]) + "\n")
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_ROLL_FORWARD="Major", DOTNET_NOLOGO="1")
    c = subprocess.run([dotnet, build.find_csc(os.path.join(r, "app", "tools", "roslyn")), "-noconfig", "@" + rsp],
                       capture_output=True, encoding="utf-8", errors="replace", env=env)
    assert c.returncode == 0, c.stdout + c.stderr
    with open(os.path.join(out_dir, name + ".runtimeconfig.json"), "w") as f:
        json.dump({"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App",
                                                                      "version": os.path.basename(shared)}}}, f)
    return dotnet, out, env
