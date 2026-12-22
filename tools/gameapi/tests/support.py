"""Finds a RETUBED install for the tests and compiles the fixture assemblies with its Roslyn."""

import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = os.path.dirname(HERE)
FIXTURES = os.path.join(HERE, "fixtures")
if TOOL not in sys.path:
    sys.path.insert(0, TOOL)


def find_retubed():
    """GAMEAPI_RETUBED, or the install whose app\\python runs these tests."""
    env = os.environ.get("GAMEAPI_RETUBED")
    if env and os.path.isdir(env):
        return env
    exe = os.path.abspath(sys.executable)
    parts = exe.split(os.sep)
    if len(parts) >= 3 and parts[-3].lower() == "app" and parts[-2].lower() == "python":
        root = os.sep.join(parts[:-3])
        if os.path.isfile(os.path.join(root, "app", "release.json")):
            return root
    return None


def compiler(retubed):
    if not retubed:
        return None
    dotnet = os.path.join(retubed, "app", "dotnet", "dotnet.exe")
    csc = os.path.join(retubed, "app", "tools", "roslyn", "tasks", "net6.0", "bincore", "csc.dll")
    ns = os.path.join(retubed, "app", "tools", "netstandard-ref", "ref", "netstandard2.1", "netstandard.dll")
    if all(os.path.isfile(p) for p in (dotnet, csc, ns)):
        return dotnet, csc, ns
    return None


def dotnet_env(retubed):
    env = dict(os.environ)
    env["DOTNET_ROOT"] = os.path.join(retubed, "app", "dotnet")
    env["DOTNET_MULTILEVEL_LOOKUP"] = "0"
    env["DOTNET_ROLL_FORWARD"] = "Major"
    env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
    return env


def compile_cs(retubed, sources, out_dll, refs=()):
    dotnet, csc, ns = compiler(retubed)
    args = ["-nologo", "-noconfig", "-nostdlib+", "-target:library", "-langversion:latest", "-unsafe+",
            "-nowarn:CS1701,CS1702,CS0067,CS0169,CS0414,CS0649,CS0626", "-out:" + out_dll, "-r:" + ns]
    args += ["-r:" + r for r in refs]
    args += list(sources)
    p = subprocess.run([dotnet, csc] + args, capture_output=True, text=True, env=dotnet_env(retubed))
    if p.returncode != 0:
        raise RuntimeError("csc failed:\n" + p.stdout + p.stderr)


def build_fixtures(retubed, work):
    """Compiles the stub and the sample into work\\managed. Returns that folder."""
    managed = os.path.join(work, "managed")
    os.makedirs(managed, exist_ok=True)
    stub = os.path.join(managed, "UnityEngine.CoreModule.dll")
    sample = os.path.join(managed, "Acme.Sample.dll")
    compile_cs(retubed, [os.path.join(FIXTURES, "UnityStub.cs")], stub)
    compile_cs(retubed, [os.path.join(FIXTURES, "Sample.cs")], sample, refs=[stub])
    return managed
