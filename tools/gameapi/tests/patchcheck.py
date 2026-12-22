"""Checks generated patch targets by compiling and resolving them.

It writes one patch class per target. Then it compiles them against the install's 0Harmony.dll, when
mods were turned on, which proves they compile against the real HarmonyX. Then it compiles them with
fixtures/HarmonyShim.cs, runs them on the shipped .NET runtime, and resolves each target by the same
rules HarmonyX uses. HarmonyX itself cannot start on that runtime.
"""

import json
import os
import shutil
import subprocess

import support

FRAMEWORK = ("System", "mscorlib", "netstandard", "Mono.", "Microsoft.")

HARNESS = r"""
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

static class PatchCheckMain
{
    static int Main(string[] args)
    {
        // In the game every assembly is loaded before a mod patches anything. Do the same, so
        // AccessTools.TypeByName sees them all.
        foreach (var f in System.IO.Directory.GetFiles(AppContext.BaseDirectory, "*.dll"))
        {
            try { System.Reflection.Assembly.LoadFrom(f); } catch (Exception) { }
        }
        foreach (var t in typeof(PatchCheckMain).Assembly.GetTypes().Where(x => x.Name.StartsWith("P_")).OrderBy(x => x.Name))
        {
            string id = (string)t.GetField("Id").GetValue(null);
            try
            {
                MethodBase m;
                var tm = t.GetMethod("TargetMethod", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (tm != null) m = (MethodBase)tm.Invoke(null, null);
                else m = HarmonyLib.Resolver.Of(t);
                if (m == null) { Console.WriteLine(t.Name + "\t" + id + "|NULL"); continue; }
                var ps = string.Join(";", m.GetParameters().Select(p => p.ParameterType.FullName));
                Console.WriteLine(t.Name + "\t" + id + "\t" + m.DeclaringType.FullName + "\t" + m.Name + "\t" + ps);
            }
            catch (Exception e)
            {
                Console.WriteLine(t.Name + "\t" + id + "|ERROR " + (e.InnerException ?? e).GetType().Name + " " + (e.InnerException ?? e).Message.Replace("\n", " "));
            }
        }
        return 0;
    }
}
"""


def harmony_dir(retubed):
    d = os.path.join(retubed, "recompdata", "mods", "BepInEx", "core")
    return d if os.path.isfile(os.path.join(d, "0Harmony.dll")) else None


def runtime_dir(retubed):
    base = os.path.join(retubed, "app", "dotnet", "shared", "Microsoft.NETCore.App")
    if not os.path.isdir(base):
        return None
    vers = sorted(os.listdir(base), key=lambda v: [int(x) if x.isdigit() else 0 for x in v.split(".")])
    return os.path.join(base, vers[-1]) if vers else None


def accessor_name(acc, member):
    """get_X, set_X, add_X, remove_X. Explicit implementations keep the interface prefix."""
    prefix, dot, last = member.rpartition(".")
    return (prefix + dot if dot else "") + acc + "_" + last


def targets(index_dir):
    """Yields (member_id, accessor, expected_method_name, patch_text, record) for every target."""
    with open(os.path.join(index_dir, "api.jsonl"), encoding="utf-8") as f:
        for line in f:
            rec = json.loads(line)
            p = rec.get("patch")
            if not p:
                continue
            items = p.items() if isinstance(p, dict) else [("", p)]
            for acc, text in items:
                for part in text.split(" | "):
                    if part.startswith("MoveNext: "):
                        part = part[len("MoveNext: "):]
                        expect = "MoveNext"
                    elif acc:
                        expect = accessor_name(acc, rec["name"])
                    else:
                        expect = rec["name"]
                    yield rec["id"], acc, expect, part, rec


def param_count(member_id):
    """Parameters in an XML documentation ID, counting only top-level commas."""
    if "(" not in member_id:
        return 0
    inner = member_id[member_id.index("(") + 1:member_id.rindex(")")]
    depth, n = 0, 1
    for ch in inner:
        if ch in "{[":
            depth += 1
        elif ch in "}]":
            depth -= 1
        elif ch == "," and depth == 0:
            n += 1
    return n


def check(expected, results):
    """Returns a list of problems. Each target must resolve to the member it was made for."""
    problems = []
    for name, (key, expect, rec) in sorted(expected.items()):
        r = results.get(name)
        if not r or len(r) < 4 or r[1].startswith(("ERROR", "NULL")):
            problems.append("%s: %s" % (key, r[1] if r and len(r) > 1 else "no result"))
            continue
        _id, declaring, method, params = r[0], r[1], r[2], r[3] if len(r) > 3 else ""
        if method != expect:
            problems.append("%s: resolved %s, expected %s" % (key, method, expect))
        want_type = rec.get("body") if expect == "MoveNext" else rec["type"]
        if want_type and declaring != want_type:
            problems.append("%s: resolved in %s, expected %s" % (key, declaring, want_type))
        if expect != "MoveNext" and rec["k"] in ("method", "ctor"):
            got = len(params.split(";")) if params else 0
            want = param_count(rec["id"].split("~")[0])
            if got != want:
                problems.append("%s: %d parameters, expected %d" % (key, got, want))
    return problems


def write_source(index_dir, path):
    lines = ["using System;", "using System.Linq;", "using System.Reflection;", "using HarmonyLib;", ""]
    expected = {}
    n = 0
    for mid, acc, expect, text, rec in targets(index_dir):
        if text.startswith("cannot patch") or "/*" in text:
            continue
        n += 1
        name = "P_%04d" % n
        key = mid + ("#" + acc if acc else "") + ("#movenext" if expect == "MoveNext" else "")
        expected[name] = (key, expect, rec)
        if text.startswith("["):
            lines.append(text)
            lines.append("public class %s { public const string Id = %s; }" % (name, json.dumps(key)))
        elif text.startswith("TargetMethod: "):
            expr = text[len("TargetMethod: "):]
            lines.append("public class %s { public const string Id = %s; public static MethodBase TargetMethod() => %s; }"
                         % (name, json.dumps(key), expr))
        else:
            raise AssertionError("unknown patch form: " + text)
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return expected


def run(retubed, index_dir, managed_dir, work):
    """Returns (expected, results, compiled_against_harmony).

    results maps a patch class name to the fields the harness printed.
    """
    rdir = runtime_dir(retubed)
    if not rdir or not support.compiler(retubed):
        return None
    hdir = harmony_dir(retubed)
    os.makedirs(work, exist_ok=True)
    src = os.path.join(work, "Patches.cs")
    expected = write_source(index_dir, src)
    main = os.path.join(work, "Main.cs")
    with open(main, "w", encoding="utf-8") as f:
        f.write(HARNESS)
    dotnet, csc, _ns = support.compiler(retubed)
    env = support.dotnet_env(retubed)
    runtime_refs = [os.path.join(rdir, f) for f in os.listdir(rdir)
                    if f.endswith(".dll") and f.startswith(("System", "netstandard", "mscorlib"))
                    and "Native" not in f]
    # The game folder's own class library (Mono's mscorlib and System) stays out: the shipped
    # .NET runtime provides those when the check runs.
    game_dlls = [f for f in os.listdir(managed_dir) if f.endswith(".dll") and not f.startswith(FRAMEWORK)]
    game_refs = [os.path.join(managed_dir, f) for f in game_dlls]

    def csc_run(args, what):
        rsp = os.path.join(work, "csc.rsp")
        with open(rsp, "w", encoding="utf-8") as f:
            for a in ["-nologo", "-nostdlib+", "-langversion:latest", "-nowarn:CS1701,CS1702"] + args:
                if ":" in a and a.startswith("-"):
                    opt, _, val = a.partition(":")
                    f.write('%s:"%s"\n' % (opt, val) if os.sep in val or " " in val else a + "\n")
                else:
                    f.write('"%s"\n' % a)
        p = subprocess.run([dotnet, csc, "-noconfig", "@" + rsp], capture_output=True, text=True, env=env)
        if p.returncode != 0:
            raise AssertionError("generated patch targets do not compile %s:\n%s" % (what, p.stdout[-6000:]))

    if hdir:
        csc_run(["-target:library", "-out:" + os.path.join(work, "PatchesReal.dll")]
                + ["-r:" + r for r in runtime_refs + game_refs + [os.path.join(hdir, "0Harmony.dll")]]
                + [src], "against 0Harmony.dll")
    exe = os.path.join(work, "PatchCheck.dll")
    shim = os.path.join(support.FIXTURES, "HarmonyShim.cs")
    csc_run(["-target:exe", "-out:" + exe] + ["-r:" + r for r in runtime_refs + game_refs] + [src, main, shim],
            "against the shim")
    for f in game_dlls:
        shutil.copy(os.path.join(managed_dir, f), work)
    ver = os.path.basename(rdir)
    with open(os.path.join(work, "PatchCheck.runtimeconfig.json"), "w") as f:
        json.dump({"runtimeOptions": {"tfm": "net%s.0" % ver.split(".")[0],
                                      "framework": {"name": "Microsoft.NETCore.App", "version": ver}}}, f)
    p = subprocess.run([dotnet, exe], capture_output=True, text=True, env=env)
    if p.returncode != 0:
        raise AssertionError("patch check failed to run:\n" + p.stdout[-3000:] + p.stderr[-3000:])
    results = {}
    for line in p.stdout.splitlines():
        parts = line.split("\t")
        if len(parts) >= 3:
            results[parts[0]] = parts[1:]
    return expected, results, bool(hdir)