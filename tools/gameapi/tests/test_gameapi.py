"""Tests for gameapi. Run from the gameapi folder with a RETUBED install's Python:

    C:\\RETUBED\\app\\python\\python.exe -m unittest discover -s tests -v

The fixture tests compile tests\\fixtures\\*.cs with that install's Roslyn. They are skipped when no
install is found. Set GAMEAPI_RETUBED to use another install.
"""

import contextlib
import io
import json
import os
import shutil
import tempfile
import time
import unittest

import support  # noqa: F401  (puts the tool folder on sys.path)
import patchcheck
import gameapi
from gameapi_core import build as B
from gameapi_core import query as Q
from gameapi_core import original as ORIG
from gameapi_core.output import NOTICE

RETUBED = support.find_retubed()
CG_ID = "M:Acme.Sample.Widget.CG_Spin_g__Helper_5_0(System.Int32,Acme.Sample.Widget.CG__c__DisplayClass5_0@)"
HAS_COMPILER = bool(support.compiler(RETUBED))


def run_cli(*argv):
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        rc = gameapi.main(list(argv))
    return rc, out.getvalue()


def read_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def load(index):
    recs = {}
    with open(os.path.join(index, "api.jsonl"), encoding="utf-8") as f:
        for line in f:
            r = json.loads(line)
            if r["k"] != "about":
                recs[r["id"]] = r
    return recs


@unittest.skipUnless(HAS_COMPILER, "no RETUBED install with Roslyn found (set GAMEAPI_RETUBED)")
class FixtureTests(unittest.TestCase):
    """Indexes a made-up assembly that covers each member kind and the awkward cases."""

    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="gameapi_test_")
        cls.managed = support.build_fixtures(RETUBED, cls.work)
        cls.index = os.path.join(cls.work, "index")
        rc, cls.build_out = run_cli("build", "--managed", cls.managed, "--root", "Acme", "--out", cls.index)
        assert rc == 0, cls.build_out
        cls.r = load(cls.index)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def rec(self, rid):
        self.assertIn(rid, self.r, "missing " + rid)
        return self.r[rid]

    def decl(self, rid):
        return self.rec(rid)["decl"]

    def flags(self, rid):
        return self.rec(rid).get("flags", [])

    # ---- types ----

    def test_type_kinds_and_declarations(self):
        self.assertEqual(self.decl("T:Acme.Sample.Abilities"), "public enum Abilities : byte")
        self.assertEqual(self.rec("T:Acme.Sample.Abilities")["attrs"], ["Flags"])
        self.assertIn("flags", self.flags("T:Acme.Sample.Abilities"))
        self.assertEqual(self.decl("T:Acme.Sample.Mode"), "public enum Mode")
        self.assertEqual(self.decl("T:Acme.Sample.IGreeter"), "public interface IGreeter")
        self.assertEqual(self.rec("T:Acme.Sample.IGreeter")["kind"], "interface")
        self.assertEqual(self.decl("T:Acme.Sample.Filter`1"),
                         "public delegate bool Filter<in T>(T item, ref int score);")
        self.assertEqual(self.rec("T:Acme.Sample.Filter`1")["kind"], "delegate")
        self.assertEqual(self.decl("T:Acme.Sample.Point"), "public readonly struct Point")
        self.assertEqual(self.rec("T:Acme.Sample.Point")["kind"], "struct")
        self.assertEqual(self.decl("T:Acme.Sample.Extensions"), "public static class Extensions")
        self.assertEqual(self.decl("T:Acme.Sample.Widget"),
                         "public abstract class Widget : MonoBehaviour, IGreeter, IDisposable")
        self.assertEqual(self.decl("T:Acme.Sample.Settings"), "public sealed class Settings : ScriptableObject")
        self.assertEqual(self.rec("T:Acme.Sample.Payload")["attrs"], ["Serializable"])

    def test_enum_values(self):
        self.assertEqual(self.decl("F:Acme.Sample.Mode.Run"), "Run = 5")
        self.assertEqual(self.decl("F:Acme.Sample.Mode.Walk"), "Walk = 6")
        self.assertEqual(self.decl("F:Acme.Sample.Abilities.All"), "All = 7")
        self.assertEqual(self.rec("T:Acme.Sample.Abilities")["underlying"], "byte")

    def test_unity_facts(self):
        self.assertEqual(self.rec("T:Acme.Sample.Widget")["unity"], "MonoBehaviour")
        self.assertEqual(self.rec("T:Acme.Sample.Spinner")["unity"], "MonoBehaviour")
        self.assertEqual(self.rec("T:Acme.Sample.Spinner")["bases"][:2],
                         ["Acme.Sample.Widget", "UnityEngine.MonoBehaviour"])
        self.assertEqual(self.rec("T:Acme.Sample.Settings")["unity"], "ScriptableObject")
        self.assertNotIn("unity", self.rec("T:Acme.Sample.Payload"))
        self.assertIn("unity-message", self.flags("M:Acme.Sample.Widget.Awake"))
        self.assertIn("unity-message", self.flags("M:Acme.Sample.Widget.Update"))
        self.assertIn("unity-message", self.flags("M:Acme.Sample.Settings.OnEnable"))
        self.assertNotIn("unity-message", self.flags("M:Acme.Sample.Widget.Ping"))

    def test_generics_and_nesting(self):
        box = self.rec("T:Acme.Sample.Box`1")
        self.assertEqual(box["decl"], "public class Box<T> where T : struct")
        self.assertEqual(box["nested"], ["Acme.Sample.Box`1+Lid`1"])
        lid = self.rec("T:Acme.Sample.Box`1.Lid`1")
        self.assertEqual(lid["name"], "Box<T>.Lid<U>")
        self.assertEqual(lid["parent"], "Acme.Sample.Box`1")
        self.assertEqual(self.decl("F:Acme.Sample.Box`1.Lid`1.Cover"), "public U Cover;")
        self.assertEqual(self.decl("F:Acme.Sample.Box`1.Lid`1.Owner"), "public T Owner;")
        self.assertEqual(self.decl("F:Acme.Sample.Box`1.Empty"), "public static Box<T> Empty;")
        self.assertIn("generic-type", self.flags("M:Acme.Sample.Box`1.Get(System.Int32)"))
        self.assertEqual(self.rec("T:Acme.Sample.Widget.Inner.Deeper")["parent"], "Acme.Sample.Widget+Inner")
        secret = self.rec("T:Acme.Sample.Widget.Secret")
        self.assertEqual(secret["decl"], "private struct Secret")
        self.assertEqual(secret["used_by"], ["Acme.Sample.Widget"])
        self.assertIn("Acme.Sample.Widget", self.rec("T:Acme.Sample.Mode")["used_by"])

    # ---- fields ----

    def test_fields_and_serialization(self):
        def ser(rid):
            return "serialized" in self.flags(rid)
        self.assertTrue(ser("F:Acme.Sample.Payload.amount"))
        self.assertFalse(ser("F:Acme.Sample.Payload.skipped"))
        self.assertEqual(self.rec("F:Acme.Sample.Payload.skipped")["notes"], ["NonSerialized"])
        self.assertFalse(ser("F:Acme.Sample.Payload.hidden"))
        self.assertEqual(self.decl("F:Acme.Sample.Payload.hidden"), "private int hidden;")
        self.assertTrue(ser("F:Acme.Sample.Payload.label"))
        self.assertFalse(ser("F:Acme.Sample.Payload.Shared"))
        self.assertFalse(ser("F:Acme.Sample.Payload.Fixed"))
        self.assertEqual(self.decl("F:Acme.Sample.Payload.Fixed"), "public readonly int Fixed;")
        self.assertEqual(self.decl("F:Acme.Sample.Payload.Tag"), 'public const string Tag = "pay\\"load";')
        self.assertEqual(self.decl("F:Acme.Sample.Payload.Ratio"), "public const float Ratio = 0.1f;")
        self.assertEqual(self.decl("F:Acme.Sample.Flagged.flag"), "public volatile int flag;")
        self.assertTrue(ser("F:Acme.Sample.Widget.speed"))
        self.assertEqual(self.decl("F:Acme.Sample.Widget.mode"), "private Mode mode;")
        self.assertTrue(ser("F:Acme.Sample.Widget.mode"))
        self.assertEqual(self.rec("F:Acme.Sample.Widget.color")["notes"],
                         ["SerializeField", 'FormerlySerializedAs("oldColor")'])
        self.assertEqual(self.rec("F:Acme.Sample.Widget.tucked")["notes"], ["HideInInspector"])
        self.assertEqual(self.decl("F:Acme.Sample.Widget.secret"), "private static int secret;")

    # ---- properties and events ----

    def test_properties(self):
        self.assertEqual(self.decl("P:Acme.Sample.Widget.Counter"),
                         "protected internal int Counter { get; private set; }")
        self.assertIn("auto", self.flags("P:Acme.Sample.Widget.Counter"))
        self.assertEqual(self.decl("P:Acme.Sample.Widget.Instance"),
                         "public static Widget Instance { get; private set; }")
        self.assertIn("singleton", self.flags("P:Acme.Sample.Widget.Instance"))
        self.assertIn("singleton", self.flags("F:Acme.Sample.Registry.Current"))
        self.assertEqual(self.decl("P:Acme.Sample.Widget.Level"), "public int Level { get; init; }")
        self.assertIn("init", self.flags("P:Acme.Sample.Widget.Level"))
        self.assertEqual(self.decl("P:Acme.Sample.Widget.Item(System.Int32)"), "public int this[int index] { get; }")
        self.assertEqual(self.decl("P:Acme.Sample.Widget.Item(System.String,System.Int32)"),
                         "public string this[string key, int fallback = 3] { get; set; }")
        self.assertEqual(self.decl("P:Acme.Sample.IGreeter.Count"), "int Count { get; }")
        self.assertEqual(self.decl("M:Acme.Sample.IGreeter.Greet(System.String)"), "string Greet(string name);")

    def test_events(self):
        self.assertEqual(self.decl("E:Acme.Sample.Widget.Changed"), "public event Action<int> Changed;")
        self.assertIn("field-like", self.flags("E:Acme.Sample.Widget.Changed"))
        self.assertEqual(self.decl("E:Acme.Sample.Widget.Custom"), "public event EventHandler Custom;")
        self.assertNotIn("field-like", self.flags("E:Acme.Sample.Widget.Custom"))
        # The backing field of a field-like event is folded into the event.
        self.assertNotIn("F:Acme.Sample.Widget.Changed", self.r)

    # ---- methods ----

    def test_parameters(self):
        self.assertEqual(
            self.decl("M:Acme.Sample.Widget.Parse(System.String,System.Int32@,System.Single@,UnityEngine.Vector3@,System.Int32[])"),
            "public static int Parse(string text, out int value, ref float scale, in Vector3 point, params int[] rest);")
        self.assertEqual(self.decl("M:Acme.Sample.Extensions.Twice(System.Int32)"),
                         "public static int Twice(this int value);")
        self.assertIn("extension", self.flags("M:Acme.Sample.Extensions.Twice(System.Int32)"))
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Raw(System.Byte*)"), "public void Raw(byte* data);")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Pair"), "public (int, string) Pair();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Grid"), "public int[,] Grid();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.TakeSecret(Acme.Sample.Widget.Secret)"),
                         "private void TakeSecret(Widget.Secret s);")

    def test_default_values(self):
        rid = ("M:Acme.Sample.Widget.LoadAsync(System.Int32,Acme.Sample.Mode,Acme.Sample.Abilities,System.Double,"
               "System.String,System.Char,System.Int64,System.Nullable{System.Int32})")
        self.assertEqual(self.decl(rid),
                         "public async Task<int> LoadAsync(int id, Mode mode = Mode.Run, "
                         "Abilities abilities = Abilities.Jump | Abilities.Fly, double scale = 1.5, "
                         "string name = null, char letter = 'x', long big = -5L, int? maybe = null);")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Find``1(System.Collections.Generic.List{``0},``0)"),
                         "public T Find<T>(List<T> items, T fallback = default) where T : class, new();")

    def test_modifiers(self):
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Update"), "protected virtual void Update();")
        self.assertEqual(self.decl("M:Acme.Sample.Spinner.Update"), "protected sealed override void Update();")
        self.assertEqual(self.decl("M:Acme.Sample.Spinner.Spin(System.Single)"), "public override void Spin(float amount);")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Spin(System.Single)"), "public abstract void Spin(float amount);")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Ping"), "internal void Ping();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Pong"), "private protected void Pong();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.Awake"), "private void Awake();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.#ctor"), "protected Widget();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.#cctor"), "static Widget();")
        self.assertEqual(self.decl("M:Acme.Sample.Point.#ctor(System.Int32)"), "public Point(int x);")
        self.assertEqual(self.decl("M:Acme.Sample.Finalizable.Finalize"), "~Finalizable();")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.NativeCall"), "public extern void NativeCall();")
        self.assertIn("extern", self.flags("M:Acme.Sample.Widget.NativeCall"))
        self.assertTrue(self.rec("M:Acme.Sample.Widget.NativeCall")["patch"].startswith("cannot patch"))
        self.assertTrue(self.rec("M:Acme.Sample.Widget.Spin(System.Single)")["patch"].startswith("cannot patch"))

    def test_operators_and_explicit_implementations(self):
        self.assertEqual(self.decl("M:Acme.Sample.Widget.op_Addition(Acme.Sample.Widget,Acme.Sample.Widget)"),
                         "public static Widget operator +(Widget a, Widget b);")
        self.assertEqual(self.decl("M:Acme.Sample.Point.op_UnaryNegation(Acme.Sample.Point)"),
                         "public static Point operator -(Point p);")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.op_Implicit(Acme.Sample.Widget)~System.Boolean"),
                         "public static implicit operator bool(Widget w);")
        self.assertEqual(self.decl("M:Acme.Sample.Widget.op_Explicit(Acme.Sample.Widget)~System.Int32"),
                         "public static explicit operator int(Widget w);")
        self.assertIn("conversion", self.flags("M:Acme.Sample.Widget.op_Implicit(Acme.Sample.Widget)~System.Boolean"))
        rid = "M:Acme.Sample.Widget.System#IDisposable#Dispose"
        self.assertEqual(self.decl(rid), "void System.IDisposable.Dispose();")
        self.assertIn("explicit-impl", self.flags(rid))
        self.assertEqual(self.rec(rid)["name"], "System.IDisposable.Dispose")

    def test_async_and_iterator(self):
        rid = ("M:Acme.Sample.Widget.LoadAsync(System.Int32,Acme.Sample.Mode,Acme.Sample.Abilities,System.Double,"
               "System.String,System.Char,System.Int64,System.Nullable{System.Int32})")
        self.assertIn("async", self.flags(rid))
        self.assertTrue(self.rec(rid)["body"].startswith("Acme.Sample.Widget+<LoadAsync>d__"))
        self.assertIn("| MoveNext: TargetMethod:", self.rec(rid)["patch"])
        blink = self.rec("M:Acme.Sample.Widget.Blink(System.Int32)")
        self.assertIn("iterator", blink["flags"])
        self.assertTrue(blink["body"].startswith("Acme.Sample.Widget+<Blink>d__"))
        self.assertIn("AccessTools.EnumeratorMoveNext(", blink["patch"])
        self.assertIn("iterator", self.flags("M:Acme.Sample.Registry.Ids"))

    def test_compiler_generated_noise_is_folded(self):
        for rid, r in self.r.items():
            self.assertNotIn("<", r.get("type", ""), rid)
            self.assertNotIn("k__BackingField", r["name"], rid)
        self.assertIn("M:Acme.Sample.Widget.UseLambda", self.r)
        man = read_json(os.path.join(self.index, "manifest.json"))
        self.assertGreaterEqual(man["counts"]["generated_types_folded"], 3)

    # ---- RETUBED's own ----

    def test_retubed_labels_by_naming_rules(self):
        shim = self.rec("T:Acme.Sample.PortCompat.CompatShim")
        self.assertEqual(shim["retubed"], {"kind": "added", "by": "name"})
        self.assertIn("retubed", shim["flags"])
        self.assertTrue(self.rec("M:Acme.Sample.PortCompat.CompatShim.Helper")["retubed"]["inherited"])
        self.assertEqual(self.rec("M:Acme.Sample.Widget.PortExtra")["retubed"], {"kind": "added", "by": "name"})
        self.assertIn("retubed", self.flags("M:Acme.Sample.Widget.PortExtra"))
        self.assertNotIn("retubed", self.rec("M:Acme.Sample.Widget.Ping"))
        self.assertNotIn("retubed", self.rec("T:Acme.Sample.Widget"))
        cg = self.rec(CG_ID)
        self.assertEqual(cg["retubed"], {"kind": "renamed", "what": "local function", "outer": "Spin"})
        self.assertIn("retubed-name", cg["flags"])
        # Neither the method nor its closure struct is named: both are matched by shape, so the target
        # works with the converter's names and with the compiler's <Spin>g__Helper|5_0 and <>c__DisplayClass5_0.
        self.assertEqual(cg["patch"],
                         'TargetMethod: AccessTools.FirstMethod(typeof(Acme.Sample.Widget), m => '
                         'm.Name.Contains("Spin") && m.Name.Contains("g__Helper") && m.GetParameters().Length == 2 && '
                         'm.GetParameters()[0].ParameterType == typeof(int) && m.GetParameters()[1].ParameterType.IsByRef && '
                         'm.GetParameters()[1].ParameterType.GetElementType().Name.Contains("c__DisplayClass") && '
                         'm.GetParameters()[1].ParameterType.GetElementType().DeclaringType == typeof(Acme.Sample.Widget))')
        for tok in ("g__Helper", "Spin"):
            self.assertIn(tok, "<Spin>g__Helper|5_0")
        self.assertIn("c__DisplayClass", "<>c__DisplayClass5_0")
        # The closure struct is folded with the other compiler-generated types.
        self.assertNotIn("T:Acme.Sample.Widget.CG__c__DisplayClass5_0", self.r)

    def test_no_patch_target_names_a_converter_name(self):
        for rid, r in self.r.items():
            p = r.get("patch")
            texts = list(p.values()) if isinstance(p, dict) else [p] if p else []
            for text in texts:
                self.assertNotIn("CG_", text, rid)
                self.assertNotIn('TypeByName("<', text, rid)
        man = read_json(os.path.join(self.index, "manifest.json"))
        self.assertEqual(man["retubed_labels"]["source"], "RETUBED's naming rules")
        self.assertEqual(man["retubed_labels"]["types_added"], 1)
        self.assertEqual(man["retubed_labels"]["members_added"], 1)
        self.assertEqual(man["retubed_labels"]["converter_names"], 1)

    def test_retubed_labels_shown_everywhere(self):
        with open(os.path.join(self.index, "ns", "Acme.Sample.PortCompat.md"), encoding="utf-8") as fh:
            self.assertIn("**RETUBED: added by RETUBED (its naming rules).** An official PC release", fh.read())
        with open(os.path.join(self.index, "ns", "Acme.Sample.md"), encoding="utf-8") as fh:
            md = fh.read()
        self.assertIn("public void PortExtra();  // RETUBED: added by RETUBED (its naming rules)", md)
        self.assertIn("// RETUBED name for the original local function inside Spin, find it by shape", md)
        with open(os.path.join(self.index, "lists", "retubed.md"), encoding="utf-8") as fh:
            lst = fh.read()
        self.assertIn("## Types RETUBED added (1)", lst)
        self.assertIn("## Members RETUBED added to the game's types (1)", lst)
        self.assertIn("## Names from RETUBED's converter (1)", lst)
        with open(os.path.join(self.index, "lists", "patching.md"), encoding="utf-8") as fh:
            self.assertIn("## Names from RETUBED's converter (1)", fh.read())
        with open(os.path.join(self.index, "llm.md"), encoding="utf-8") as fh:
            self.assertIn("## RETUBED's own", fh.read())
        rc, out = run_cli("find", "PortExtra", "--index", self.index)
        self.assertIn("// RETUBED: added by RETUBED", out)
        rc, out = run_cli("find", "Helper", "--kind", "method", "--index", self.index)
        self.assertIn("Acme.Sample.PortCompat.CompatShim  (Acme.Sample)  [RETUBED: added by RETUBED", out)
        rc, out = run_cli("show", "CompatShim", "--index", self.index)
        self.assertIn("// RETUBED: added by RETUBED (its naming rules). An official PC release", out)

    def test_retubed_labels_from_original_names(self):
        # Pretend the original game had every type and member of the fixture except a few.
        types = {}
        for r in self.r.values():
            if r["k"] == "type":
                types.setdefault((r["asm"], r["type"]), {})
        for r in self.r.values():
            if r["k"] != "type":
                group = {"ctor": "method", "value": "field"}.get(r["k"], r["k"])
                types.setdefault((r["asm"], r["type"]), {}).setdefault(group, set()).add(r["name"])
        del types[("Acme.Sample", "Acme.Sample.Payload")]
        del types[("Acme.Sample", "Acme.Sample.PortCompat.CompatShim")]
        types[("Acme.Sample", "Acme.Sample.Widget")]["method"] -= {"Ping", "PortExtra"}
        orig = ORIG.OriginalGame.from_names(["Acme.Sample"], types, ["<Spin>g__Helper|5_0", "<>c__DisplayClass5_0"],
                                            source="test names")
        out = os.path.join(self.work, "index_original")
        man = B.build(self.managed, out, B.choose(B.classify(self.managed, ("Acme",))), original=orig)
        r = load(out)
        self.assertEqual(r["T:Acme.Sample.Payload"]["retubed"], {"kind": "added", "by": "original", "named": False})
        self.assertEqual(r["T:Acme.Sample.PortCompat.CompatShim"]["retubed"]["named"], True)
        self.assertEqual(r["M:Acme.Sample.Widget.Ping"]["retubed"], {"kind": "added", "by": "original", "named": False})
        self.assertEqual(r["M:Acme.Sample.Widget.PortExtra"]["retubed"]["named"], True)
        self.assertEqual(r[CG_ID]["retubed"]["original"], "<Spin>g__Helper|5_0")
        # With --generated the converter-named closure struct shows, labeled with its original name.
        out2 = os.path.join(self.work, "index_original_generated")
        B.build(self.managed, out2, B.choose(B.classify(self.managed, ("Acme",))), original=orig,
                include_generated=True)
        r2 = load(out2)
        self.assertEqual(r2["T:Acme.Sample.Widget.CG__c__DisplayClass5_0"]["retubed"],
                         {"kind": "renamed", "what": "closure class",
                          "original": "Acme.Sample.Widget+<>c__DisplayClass5_0"})
        self.assertTrue(r2["F:Acme.Sample.Widget.CG__c__DisplayClass5_0.captured"]["retubed"]["inherited"])
        rc, text2 = run_cli("show", "Acme.Sample.Widget.CG__c__DisplayClass5_0", "--index", out2)
        self.assertIn("An official PC release keeps the compiler's name.", text2)
        with open(os.path.join(out2, "lists", "retubed.md"), encoding="utf-8") as fh:
            self.assertIn("## Compiler-generated types under RETUBED names (1)", fh.read())
        self.assertNotIn("retubed", r["M:Acme.Sample.Widget.Awake"])
        lab = man["retubed_labels"]
        self.assertEqual((lab["types_added"], lab["members_added"], lab["converter_names"]), (2, 2, 1))
        self.assertIn("test names", lab["source"])
        rc, text = run_cli("show", "Acme.Sample.Payload", "--index", out)
        self.assertIn("// RETUBED: not in the original game, from RETUBED's repairs or its rebuild.", text)
        with open(os.path.join(out, "lists", "retubed.md"), encoding="utf-8") as fh:
            self.assertIn("originally `<Spin>g__Helper|5_0`", fh.read())

    # ---- patch targets ----

    def test_patch_target_strings(self):
        self.assertEqual(self.rec("M:Acme.Sample.Widget.Awake")["patch"],
                         '[HarmonyPatch(typeof(Acme.Sample.Widget), "Awake", new Type[0])]')
        self.assertEqual(
            self.rec("M:Acme.Sample.Widget.Parse(System.String,System.Int32@,System.Single@,UnityEngine.Vector3@,System.Int32[])")["patch"],
            '[HarmonyPatch(typeof(Acme.Sample.Widget), "Parse", new Type[] { typeof(string), typeof(int), '
            'typeof(float), typeof(UnityEngine.Vector3), typeof(int[]) }, new ArgumentType[] { ArgumentType.Normal, '
            'ArgumentType.Out, ArgumentType.Ref, ArgumentType.Ref, ArgumentType.Normal })]')
        self.assertEqual(self.rec("M:Acme.Sample.Widget.Raw(System.Byte*)")["patch"],
                         '[HarmonyPatch(typeof(Acme.Sample.Widget), "Raw", new Type[] { typeof(byte) }, '
                         'new ArgumentType[] { ArgumentType.Pointer })]')
        self.assertEqual(self.rec("P:Acme.Sample.Widget.Counter")["patch"]["get"],
                         '[HarmonyPatch(typeof(Acme.Sample.Widget), "Counter", MethodType.Getter)]')
        self.assertEqual(self.rec("M:Acme.Sample.Widget.#cctor")["patch"],
                         "[HarmonyPatch(typeof(Acme.Sample.Widget), MethodType.StaticConstructor)]")
        self.assertEqual(self.rec("M:Acme.Sample.Widget.TakeSecret(Acme.Sample.Widget.Secret)")["patch"],
                         'TargetMethod: AccessTools.Method(typeof(Acme.Sample.Widget), "TakeSecret", '
                         'new Type[] { AccessTools.TypeByName("Acme.Sample.Widget+Secret") })')
        self.assertIn("generic method", self.rec("M:Acme.Sample.Widget.Find``1(System.Collections.Generic.List{``0},``0)")["patch"])
        self.assertIn("generic type", self.rec("M:Acme.Sample.Box`1.Get(System.Int32)")["patch"])

    def test_patch_targets_compile_and_resolve(self):
        res = patchcheck.run(RETUBED, self.index, self.managed, os.path.join(self.work, "patchcheck"))
        if res is None:
            self.skipTest("no .NET runtime in the install")
        expected, results, _real = res
        self.assertGreater(len(expected), 40)
        self.assertEqual(patchcheck.check(expected, results), [])

    # ---- output files, find, show ----

    def test_output_files_carry_the_notice(self):
        files = ["index.md", "llm.md", "ns/Acme.Sample.md", "lists/monobehaviours.md", "lists/scriptableobjects.md",
                 "lists/enums.md", "lists/singletons.md", "lists/patching.md", "lists/retubed.md"]
        for f in files:
            with open(os.path.join(self.index, f), encoding="utf-8") as fh:
                head = fh.read(600)
            self.assertIn(NOTICE, head, f)
        with open(os.path.join(self.index, "api.jsonl"), encoding="utf-8") as fh:
            about = json.loads(fh.readline())
        self.assertEqual(about["k"], "about")
        self.assertEqual(about["notice"], NOTICE)
        man = read_json(os.path.join(self.index, "manifest.json"))
        self.assertEqual(man["notice"], NOTICE)
        self.assertEqual([a["name"] for a in man["assemblies"]], ["Acme.Sample"])

    def test_markdown_page(self):
        with open(os.path.join(self.index, "ns", "Acme.Sample.md"), encoding="utf-8") as fh:
            md = fh.read()
        self.assertIn("```csharp", md)
        self.assertIn("public abstract class Widget : MonoBehaviour, IGreeter, IDisposable", md)
        self.assertIn("private int color;  // serialized, SerializeField", md)
        self.assertIn("Unity messages: Awake, Update", md)
        with open(os.path.join(self.index, "lists", "monobehaviours.md"), encoding="utf-8") as fh:
            self.assertIn("Spinner", fh.read())
        with open(os.path.join(self.index, "lists", "patching.md"), encoding="utf-8") as fh:
            p = fh.read()
        self.assertIn("## Async methods (1)", p)
        self.assertIn("## Extern methods (1)", p)

    def test_find(self):
        hits = Q.find(self.index, "Parse")
        self.assertEqual(hits[0]["name"], "Parse")
        hits = Q.find(self.index, "Vector3", in_decl=True, kind="method")
        self.assertEqual([h["name"] for h in hits], ["Parse"])
        hits = Q.find(self.index, "Update", kind="method", type_filter="Spinner")
        self.assertEqual([h["type"] for h in hits], ["Acme.Sample.Spinner"])
        hits = Q.find(self.index, "^Acme\\.Sample\\.Widget\\.P", regex=True, kind="method")
        self.assertEqual(sorted(h["name"] for h in hits), ["Pair", "Parse", "Ping", "Pong", "PortExtra"])
        rc, out = run_cli("find", "Awake", "--kind", "method", "--patch", "--index", self.index)
        self.assertEqual(rc, 0)
        self.assertIn("private void Awake();", out)
        self.assertIn("patch: [HarmonyPatch(typeof(Acme.Sample.Widget)", out)
        rc, out = run_cli("find", "Awake", "--json", "--index", self.index)
        self.assertEqual(json.loads(out.splitlines()[0])["id"], "M:Acme.Sample.Widget.Awake")

    def test_show(self):
        rc, out = run_cli("show", "Acme.Sample.Widget", "--index", self.index)
        self.assertEqual(rc, 0)
        self.assertIn("public abstract class Widget : MonoBehaviour, IGreeter, IDisposable", out)
        self.assertIn("    public static int Parse(", out)
        rc, out = run_cli("show", "Widget.Inner.Deeper", "--index", self.index)
        self.assertIn("public int depth;", out)
        rc, out = run_cli("show", "Deeper", "--index", self.index)
        self.assertIn("public int depth;", out)
        rc, out = run_cli("show", "Lid", "--index", self.index)
        self.assertIn("public U Cover;", out)
        rc, out = run_cli("show", "NoSuchType", "--index", self.index)
        self.assertEqual(rc, 1)

    # ---- diff ----

    def test_diff(self):
        with open(os.path.join(support.FIXTURES, "Sample.cs"), encoding="utf-8") as fh:
            src = fh.read()
        changed = (src.replace("internal void Ping() { }", "internal void Ping(int times) { }")
                   .replace("private protected void Pong() { }", "")
                   .replace("public int[,] Grid() => null;",
                            "public int[,] Grid() => null;\n        public void Added() { }\n        public void PortLater() { }")
                   .replace("protected virtual void Update() { }", "protected void Update() { }")
                   .replace("protected sealed override void Update() { }", "")
                   .replace("Finalizable", "Renamed"))
        work2 = os.path.join(self.work, "v2")
        managed2 = os.path.join(work2, "managed")
        os.makedirs(managed2)
        shutil.copy(os.path.join(self.managed, "UnityEngine.CoreModule.dll"), managed2)
        src2 = os.path.join(work2, "Sample.cs")
        with open(src2, "w", encoding="utf-8") as fh:
            fh.write(changed)
        support.compile_cs(RETUBED, [src2], os.path.join(managed2, "Acme.Sample.dll"),
                           refs=[os.path.join(managed2, "UnityEngine.CoreModule.dll")])
        index2 = os.path.join(work2, "index")
        rc, out = run_cli("build", "--managed", managed2, "--root", "Acme", "--out", index2)
        self.assertEqual(rc, 0, out)
        d = Q.diff(self.index, index2)
        c = d["counts"]
        self.assertEqual(c["types_added"], 1)
        self.assertEqual(c["types_removed"], 1)
        self.assertEqual(c["signature_changed"], 1)
        self.assertGreaterEqual(c["members_removed"], 2)
        self.assertEqual(c["members_added"], 2)
        self.assertGreaterEqual(c["changed"], 1)
        text = Q.format_diff(d)
        self.assertIn("- internal void Ping();", text)
        self.assertIn("+ internal void Ping(int times);", text)
        self.assertIn("+ public void Added();", text)
        self.assertIn("+ public void PortLater();  // RETUBED", text)
        self.assertNotIn("+ public void Added();  // RETUBED", text)
        self.assertEqual(Q.retubed_changes(d), 1)
        self.assertIn("- private protected void Pong();", text)
        self.assertIn("- protected virtual void Update();", text)
        self.assertIn("`Acme.Sample.Renamed`", text)
        rc, out = run_cli("diff", self.index, self.index)
        self.assertIn("No changes.", out)

    # ---- scope and safety ----

    def test_scope(self):
        entries = B.classify(self.managed, ("Acme",))
        by = {e["name"]: e for e in entries}
        self.assertTrue(by["Acme.Sample"]["game"])
        self.assertFalse(by["UnityEngine.CoreModule"]["game"])
        self.assertEqual(by["UnityEngine.CoreModule"]["category"], "Unity")
        self.assertEqual([e["name"] for e in B.choose(entries)], ["Acme.Sample"])
        self.assertEqual(B.choose(entries, remove=["Acme.Sample"]), [])
        self.assertEqual(len(B.choose(entries, add=["UnityEngine.CoreModule.dll"])), 2)
        self.assertEqual(len(B.choose(entries, all_=True)), 2)
        with self.assertRaises(B.BuildError):
            B.choose(entries, add=["NotThere"])
        # By default the game's own root is used, and a made-up assembly is not part of it.
        self.assertFalse(any(e["game"] for e in B.classify(self.managed)))

    def test_refuses_output_inside_the_game_folder(self):
        rc, _out = run_cli("build", "--managed", self.managed, "--root", "Acme",
                           "--out", os.path.join(self.managed, "index"))
        self.assertEqual(rc, 1)
        self.assertFalse(os.path.exists(os.path.join(self.managed, "index")))

    def test_refuses_a_folder_that_is_not_an_index(self):
        other = os.path.join(self.work, "not_an_index")
        os.makedirs(other)
        with open(os.path.join(other, "keep.txt"), "w") as fh:
            fh.write("x")
        rc, _out = run_cli("build", "--managed", self.managed, "--root", "Acme", "--out", other)
        self.assertEqual(rc, 1)
        self.assertTrue(os.path.isfile(os.path.join(other, "keep.txt")))


class StaticTests(unittest.TestCase):
    def test_no_network_code(self):
        core = os.path.join(support.TOOL, "gameapi_core")
        files = [os.path.join(core, f) for f in os.listdir(core) if f.endswith(".py")]
        files.append(os.path.join(support.TOOL, "gameapi.py"))
        for path in files:
            with open(path, encoding="utf-8") as fh:
                text = fh.read()
            for word in ("import socket", "import urllib", "from urllib", "http.client", "import http",
                         "import requests", "ftplib", "smtplib", "urlopen"):
                self.assertNotIn(word, text, "%s mentions %s" % (path, word))

    def test_converter_names(self):
        self.assertEqual(ORIG.converter_name("<Update>g__Local|50_0"), "CG_Update_g__Local_50_0")
        self.assertEqual(ORIG.converter_name("<>4__this"), "CG__4__this")
        self.assertEqual(ORIG.converter_name("<Load>d__4"), "CG_Load_d__4")
        self.assertEqual(ORIG.converter_name("<<Outer>g__Local|0>d"), "CG_CG_Outer_g__Local_0_d")
        self.assertEqual(ORIG.converter_name("<Hidden>"), "CG_Hidden")
        self.assertEqual(ORIG.shape_tokens("CG__c__DisplayClass9_0"), ["c__DisplayClass"])
        self.assertEqual(ORIG.shape_tokens("CG__c__DisplayClass9_0", "<>c__DisplayClass9_0"), ["c__DisplayClass"])
        self.assertEqual(ORIG.shape_tokens("CG_Load_d__4", "<Load>d__4"), ["Load", "d__"])
        self.assertTrue(ORIG.is_generated_type_name("A.B+CG__c__DisplayClass9_0"))
        self.assertTrue(ORIG.is_generated_type_name("A.B+<>c"))
        self.assertFalse(ORIG.is_generated_type_name("A.B+Inner"))
        self.assertEqual(ORIG.shape_tokens("CG_Update_g__Local_50_0"), ["Update", "g__Local"])
        self.assertEqual(ORIG.describe_converter_name("CG_Update_g__Local_50_0")[:2], ("local function", "Update"))
        self.assertTrue(ORIG.rule_type("Any", "Some.PortCompat.Thing"))
        self.assertTrue(ORIG.rule_type("Any", "__Rewind+Unset`1"))
        self.assertFalse(ORIG.rule_type("Any", "Some.Portal"))
        self.assertTrue(ORIG.rule_member("PortAddRow"))
        self.assertTrue(ORIG.rule_member("__PortOnCreate"))
        self.assertTrue(ORIG.rule_member("portOwnThing"))
        self.assertFalse(ORIG.rule_member("Portal"))
        self.assertFalse(ORIG.rule_member("portal"))
        self.assertFalse(ORIG.rule_member("Report"))

    def test_original_rejects_other_files(self):
        with self.assertRaises(ORIG.OriginalError):
            ORIG.OriginalGame()._parse(b"not metadata" * 10)

    def test_param_count(self):
        self.assertEqual(patchcheck.param_count("M:A.B.C"), 0)
        self.assertEqual(patchcheck.param_count("M:A.B.C(System.Int32)"), 1)
        self.assertEqual(patchcheck.param_count(
            "M:A.B.C(System.Collections.Generic.Dictionary{System.Int32,System.String},System.Int32[0:,0:])"), 2)


MANAGED = os.path.join(RETUBED, B.MANAGED_REL) if RETUBED else None
HAS_GAME = bool(MANAGED) and os.path.isfile(os.path.join(MANAGED or "", "Footlong.dll"))


@unittest.skipUnless(HAS_GAME, "no RETUBED install with game files found (set GAMEAPI_RETUBED)")
class ReferenceInstallTests(unittest.TestCase):
    """Sanity checks against a real install. Nothing is written into the install."""

    @classmethod
    def setUpClass(cls):
        cls.work = tempfile.mkdtemp(prefix="gameapi_ref_")
        cls.index = os.path.join(cls.work, "index")
        t = time.time()
        cls.rc, cls.out = run_cli("build", "--retubed", RETUBED, "--out", cls.index)
        cls.seconds = time.time() - t

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.work, ignore_errors=True)

    def test_build(self):
        self.assertEqual(self.rc, 0, self.out)
        man = read_json(os.path.join(self.index, "manifest.json"))
        names = [a["name"] for a in man["assemblies"]]
        self.assertIn("Footlong", names)
        self.assertIn("Assembly-CSharp", names)
        self.assertFalse(any(n.startswith(("UnityEngine", "System", "PortTest")) for n in names))
        self.assertGreater(man["counts"]["types"], 2000)
        self.assertGreater(man["counts"]["members"], 10000)
        self.assertNotEqual(man["retubed_version"], "unknown")
        self.assertNotEqual(man["game_build"], "unknown")
        self.assertTrue(os.path.getsize(os.path.join(self.index, "api.jsonl")) > 1_000_000)
        self.assertTrue(os.path.isfile(os.path.join(self.index, "index.md")))
        self.assertLess(self.seconds, 120)

    def test_find_and_show(self):
        hits = Q.find(self.index, "Awake", kind="method")
        self.assertGreater(len(hits), 50)
        t, members, _c = Q.load_type(self.index, hits[0]["type"])
        self.assertIsNotNone(t)
        self.assertTrue(members)

    def test_mono_behaviours_listed(self):
        with open(os.path.join(self.index, "lists", "monobehaviours.md"), encoding="utf-8") as fh:
            rows = [l for l in fh if l.startswith("| [")]
        self.assertGreater(len(rows), 100)

    def test_retubed_labels(self):
        man = read_json(os.path.join(self.index, "manifest.json"))
        lab = man["retubed_labels"]
        if not ORIG.find_original(RETUBED):
            self.skipTest("the install has no original game APK")
        self.assertIsNone(lab["problem"])
        self.assertIn("the original game's own metadata", lab["source"])
        self.assertGreater(lab["types_added"], 100)
        self.assertGreater(lab["members_added"], 10)
        self.assertGreater(lab["converter_names"], 0)
        recs = load(self.index)
        renamed = [r for r in recs.values() if r.get("retubed", {}).get("kind") == "renamed"]
        self.assertTrue(all(r["retubed"].get("original") for r in renamed))
        self.assertTrue(os.path.isfile(os.path.join(self.index, "lists", "retubed.md")))

    def test_every_patch_target_compiles_and_resolves(self):
        res = patchcheck.run(RETUBED, self.index, MANAGED, os.path.join(self.work, "patchcheck"))
        if res is None:
            self.skipTest("no .NET runtime or Roslyn in the install")
        expected, results, _real = res
        self.assertGreater(len(expected), 5000)
        self.assertEqual(patchcheck.check(expected, results)[:20], [])


if __name__ == "__main__":
    unittest.main()
