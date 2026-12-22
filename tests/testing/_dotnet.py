"""Compiles a small driver with some of TubeKit's Unity-free sources on RETUBED's .NET and runs it (TUBEKIT_RETUBED)."""
import glob
import json
import os
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools"))

from tk.modbuild import find_csc, is_managed  # noqa: E402


def retubed():
    d = os.environ.get("TUBEKIT_RETUBED")
    return d if d and os.path.isfile(os.path.join(d, "app", "dotnet", "dotnet.exe")) else None


def _tools():
    r = retubed()
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    shared = sorted(glob.glob(os.path.join(r, "app", "dotnet", "shared", "Microsoft.NETCore.App", "*")))[-1]
    refs = [f for f in glob.glob(os.path.join(shared, "*.dll")) if is_managed(f)]
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0",
               DOTNET_ROLL_FORWARD="Major", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    return r, dotnet, shared, refs, env


def csc(sources, out, testcase, target="library", extra_refs=()):
    """compiles C# files into out (a library by default) against RETUBED's .NET"""
    r, dotnet, shared, refs, env = _tools()
    os.makedirs(os.path.dirname(out), exist_ok=True)
    rsp = out + ".rsp"
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join(["-nologo", "-noconfig", "-nostdlib+", f"-target:{target}", "-langversion:9.0",
                           f'-out:"{out}"'] + [f'-r:"{x}"' for x in list(refs) + list(extra_refs)] +
                          [f'"{s}"' for s in sources]) + "\n")
    c = subprocess.run([dotnet, find_csc(os.path.join(r, "app", "tools", "roslyn")), "-noconfig", "@" + rsp],
                       capture_output=True, encoding="utf-8", errors="replace", env=env)
    testcase.assertEqual(c.returncode, 0, c.stdout + c.stderr)
    if target == "exe":
        with open(os.path.splitext(out)[0] + ".runtimeconfig.json", "w") as f:
            json.dump({"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App",
                                                                          "version": os.path.basename(shared)}}}, f)
    return out


def execute(exe, args, testcase):
    r, dotnet, shared, refs, env = _tools()
    p = subprocess.run([dotnet, exe] + list(args), capture_output=True, encoding="utf-8", env=env)
    testcase.assertEqual(p.returncode, 0, p.stdout + p.stderr)
    return p.stdout


def run(driver, sources, args, testcase):
    """compiles driver.cs with the sources (relative to TubeKit's folder), runs it with args -> its output"""
    r = retubed()
    dotnet = os.path.join(r, "app", "dotnet", "dotnet.exe")
    shared = sorted(glob.glob(os.path.join(r, "app", "dotnet", "shared", "Microsoft.NETCore.App", "*")))[-1]
    refs = [f for f in glob.glob(os.path.join(shared, "*.dll")) if is_managed(f)]
    tmp = tempfile.mkdtemp(prefix="tk_dotnet_")
    testcase.addCleanup(shutil.rmtree, tmp, True)
    name = os.path.splitext(os.path.basename(driver))[0]
    exe = os.path.join(tmp, name + ".dll")
    srcs = [driver] + [os.path.join(ROOT, *s.split("/")) for s in sources]
    rsp = os.path.join(tmp, "d.rsp")
    with open(rsp, "w", encoding="utf-8") as f:
        f.write("\n".join(["-nologo", "-noconfig", "-nostdlib+", "-target:exe", "-langversion:9.0", "-warnaserror+",
                           f'-out:"{exe}"'] + [f'-r:"{x}"' for x in refs] + [f'"{s}"' for s in srcs]) + "\n")
    env = dict(os.environ, DOTNET_ROOT=os.path.dirname(dotnet), DOTNET_MULTILEVEL_LOOKUP="0",
               DOTNET_ROLL_FORWARD="Major", DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    c = subprocess.run([dotnet, find_csc(os.path.join(r, "app", "tools", "roslyn")), "-noconfig", "@" + rsp],
                       capture_output=True, encoding="utf-8", errors="replace", env=env)
    testcase.assertEqual(c.returncode, 0, c.stdout + c.stderr)
    with open(os.path.join(tmp, name + ".runtimeconfig.json"), "w") as f:
        json.dump({"runtimeOptions": {"tfm": "net10.0", "framework": {"name": "Microsoft.NETCore.App",
                                                                      "version": os.path.basename(shared)}}}, f)
    p = subprocess.run([dotnet, exe] + list(args), capture_output=True, encoding="utf-8", env=env)
    testcase.assertEqual(p.returncode, 0, p.stdout + p.stderr)
    return p.stdout
