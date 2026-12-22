"""Building and installing a mod with RETUBED's own compiler: no .NET SDK needed.

build: writes obj\\ModInfo.cs and obj\\AssemblyInfo.cs from tubekit.json (so the version has one source), and compiles
every .cs file under src against the game's Managed folder (its own mscorlib: -nostdlib), BepInEx, HarmonyX, and
TubeKit.dll. C# 9, deterministic, warnings shown. The developer build goes to build\\<assembly>.dll. --release defines
RELEASE, leaves out SelfTest*.cs, marks the DLL "Release", and goes to build\\release.

install: copies the DLL, the bundles, and the item package into <RETUBED>\\recompdata\\mods\\BepInEx\\plugins\\<assembly>,
with the game closed.
"""
import glob
import os
import shutil
import struct
import subprocess

from .common import ToolError, cs_string, write_text
from .project import Project
from . import retubed as rt


def is_managed(path):
    """a PE file with a CLI (.NET) header"""
    try:
        with open(path, "rb") as f:
            d = f.read(4096)
        if d[:2] != b"MZ":
            return False
        pe = struct.unpack_from("<I", d, 0x3C)[0]
        if d[pe:pe + 4] != b"PE\0\0":
            return False
        opt = pe + 24
        magic = struct.unpack_from("<H", d, opt)[0]
        dd = opt + (96 if magic == 0x10B else 112)
        r, size = struct.unpack_from("<II", d, dd + 14 * 8)
        return r != 0 and size != 0
    except (OSError, struct.error):
        return False


def find_csc(root):
    for pat in ("csc.dll", "*/csc.dll", "*/*/csc.dll", "*/*/*/csc.dll", "*/*/*/*/csc.dll"):
        hits = sorted(glob.glob(os.path.join(root, pat)))
        if hits:
            return hits[0]
    raise ToolError(f"{root}: no csc.dll in it. Update RETUBED.", 2)


def references(r, tubekit):
    managed = r.managed()
    refs = [f for f in sorted(glob.glob(os.path.join(managed, "*.dll"))) if is_managed(f)]
    core = os.path.join(r.bepinex, "core")
    refs += [os.path.join(core, "BepInEx.dll"), os.path.join(core, "0Harmony.dll")]
    if tubekit:
        refs.append(tubekit)
    return refs


def compile_dll(r, refs, srcs, out, defines=(), extra=()):
    """runs RETUBED's csc -> (ok, errors, warnings, text)"""
    os.makedirs(os.path.dirname(out), exist_ok=True)
    rsp = os.path.splitext(out)[0] + ".rsp"
    lines = ["-nologo", "-nostdlib+", "-noconfig", "-target:library", "-optimize+", "-deterministic",
             "-langversion:9.0", "-nowarn:CS1701,CS1702", "-warn:4", f'-out:"{out}"'] + \
        [f"-define:{d}" for d in defines] + list(extra) + [f'-r:"{x}"' for x in refs] + [f'"{s}"' for s in srcs]
    write_text(rsp, "\n".join(lines) + "\n")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", DOTNET_ROOT=os.path.dirname(r.dotnet),
               DOTNET_MULTILEVEL_LOOKUP="0", DOTNET_ROLL_FORWARD="Major")
    p = subprocess.run([r.dotnet, find_csc(r.roslyn), "-noconfig", "@" + rsp], capture_output=True, encoding="utf-8",
                       errors="replace", env=env)
    text = p.stdout + p.stderr
    errs = [ln for ln in text.splitlines() if ": error " in ln]
    warns = [ln for ln in text.splitlines() if ": warning " in ln]
    try:
        os.remove(rsp)
    except OSError:
        pass
    return p.returncode == 0 and not errs and os.path.isfile(out), errs, warns, text


def generate(project):
    """obj\\ModInfo.cs and obj\\AssemblyInfo.cs from tubekit.json -> their paths"""
    obj = project.path("obj")
    head = "// Made by TubeKit's build from tubekit.json at every build. Do not edit it: change tubekit.json.\n"
    info = head + f"""
/// <summary>The mod's identity, from tubekit.json.</summary>
internal static class ModInfo
{{
    /// <summary>The plugin GUID.</summary>
    public const string Guid = {cs_string(project.guid)};
    /// <summary>The mod's name.</summary>
    public const string Name = {cs_string(project.name)};
    /// <summary>The mod's version.</summary>
    public const string Version = {cs_string(project.version)};
    /// <summary>The author.</summary>
    public const string Author = {cs_string(project.author)};
    /// <summary>The oldest TubeKit the mod works with.</summary>
    public const string TubeKit = {cs_string(project.tubekit)};
#if RELEASE
    /// <summary>True in the players' build.</summary>
    public const bool Release = true;
#else
    /// <summary>True in the players' build.</summary>
    public const bool Release = false;
#endif
}}
"""
    ver = project.version or "0.0.0"
    asm = head + f"""using System.Reflection;

[assembly: AssemblyTitle({cs_string(project.name)})]
[assembly: AssemblyDescription({cs_string(project.description)})]
[assembly: AssemblyCompany({cs_string(project.author)})]
[assembly: AssemblyProduct({cs_string(project.name)})]
[assembly: AssemblyVersion({cs_string(ver + ".0")})]
[assembly: AssemblyFileVersion({cs_string(ver + ".0")})]
[assembly: AssemblyInformationalVersion({cs_string(ver)})]
#if RELEASE
[assembly: AssemblyConfiguration("Release")]
#else
[assembly: AssemblyConfiguration("Development")]
#endif
"""
    a, b = os.path.join(obj, "ModInfo.cs"), os.path.join(obj, "AssemblyInfo.cs")
    for p, text in ((a, info), (b, asm)):
        old = None
        if os.path.isfile(p):
            with open(p, encoding="utf-8") as f:
                old = f.read()
        if old != text:
            write_text(p, text)
    return [a, b]


def build(project, r, release=False, tubekit=None, out_dir=None, say=print):
    """compiles the mod -> the DLL's path. Raises ToolError with the compiler's errors"""
    project.check()
    r.check_build_tools()
    tk_dll = rt.tubekit_dll(r, tubekit)
    srcs = project.sources(release)
    if not srcs:
        raise ToolError(f"No .cs files in {project.src}.")
    if not project.loose:
        srcs = generate(project) + srcs
    out = os.path.join(os.path.abspath(out_dir), project.assembly + ".dll") if out_dir else project.dll(release)
    ok, errs, warns, text = compile_dll(r, references(r, tk_dll), srcs, out, defines=["RELEASE"] if release else [])
    for ln in warns:
        say(_short(ln, project.root))
    if not ok:
        msg = "\n".join(_short(e, project.root) for e in errs[:60]) or text.strip()
        raise ToolError(f"{msg}\n{project.assembly}: the build failed ({len(errs)} errors, {len(warns)} warnings).")
    say(f"{project.assembly}: built {'the release' if release else 'the developer build'} {out} "
        f"({len(errs)} errors, {len(warns)} warnings, against TubeKit at {tk_dll})")
    return out


def _short(line, root):
    return line.replace(root + os.sep, "")


def plugin_folder(project, r):
    return os.path.join(r.plugins, project.assembly)


def other_copies(project, r, dest):
    """plugin folders other than dest that hold a DLL of the same name: BepInEx would load both"""
    out = []
    for p in glob.glob(os.path.join(r.plugins, "**", project.assembly + ".dll"), recursive=True):
        d = os.path.dirname(p)
        if os.path.normcase(os.path.abspath(d)) != os.path.normcase(os.path.abspath(dest)):
            out.append(d)
    return sorted(set(out))


def install(project, r, dll, say=print):
    """copies the built mod into RETUBED's plugins -> the folder"""
    if not os.path.isfile(os.path.join(r.bepinex, "core", "BepInEx.dll")):
        raise ToolError(f"BepInEx is not in {r.root}. Turn mods on in RETUBED's Mods page, then try again.", 2)
    r.refuse_while_running("install")
    dest = plugin_folder(project, r)
    others = other_copies(project, r, dest)
    if others:
        raise ToolError("Another copy of this mod is installed (" + ", ".join(others) + "). BepInEx would load both. "
                        "Uninstall it on the Mods page, then install again.", 2)
    if not r.installed_tubekit():
        say(f"TubeKit is not installed in {r.root}. Install it on the Mods page, or the mod will not load.")
    payload(project, dll, dest)
    say(f"{project.assembly}: installed in {dest}. Start the game from RETUBED to try it.")
    return dest


def payload(project, dll, dest):
    """what ships beside the mod's DLL, copied into dest: the DLL, the bundles, the item package (a loose mod: its
    other files). Never anything of build\\release or obj"""
    os.makedirs(dest, exist_ok=True)
    shutil.copy2(dll, os.path.join(dest, os.path.basename(dll)))
    for b in project.bundles:
        src = project.path(b)
        if not os.path.isfile(src):
            raise ToolError(f'tubekit.json "bundles": {b} was not found.')
        shutil.copy2(src, os.path.join(dest, os.path.basename(src)))
    if project.items:
        src = project.path(project.items)
        if not os.path.isdir(src):
            raise ToolError(f'tubekit.json "items": the folder {project.items} was not found.')
        target = os.path.join(dest, os.path.basename(src.rstrip("\\/")))
        if os.path.isdir(target):
            shutil.rmtree(target)
        shutil.copytree(src, target)
    if project.loose:
        for f in project.loose_files():
            rel = os.path.relpath(f, project.root)
            os.makedirs(os.path.dirname(os.path.join(dest, rel)), exist_ok=True)
            shutil.copy2(f, os.path.join(dest, rel))
    return dest
