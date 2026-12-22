"""The self-test's check that a mod was not built against a newer TubeKit than the one loaded
(src\\Testing\\Backend\\SelfTestApiCheck.cs), on RETUBED's .NET: a made-up "TubeKit" library in two versions, a mod
built against the newer one, and the check run with each version beside the mod.

    set TUBEKIT_RETUBED=<a RETUBED folder set up once>
    python tests\\testing\\test_apicheck.py
"""
import os
import shutil
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _dotnet  # noqa: E402

OLD = "namespace TubeKit { public static class Api { public static int Old() => 1; } }\n"
NEW = ("namespace TubeKit { public static class Api { public static int Old() => 1; public static int Added() => 2; }\n"
       "  public sealed class AddedType { public int X; } }\n")
MOD = ("public static class TheMod { public static int Use() => TubeKit.Api.Old() + TubeKit.Api.Added() + "
       "new TubeKit.AddedType().X + System.Collections.Generic.List<int>.Equals(1, 1).GetHashCode(); }\n")
DRIVER = """using System;
using System.Reflection;
static class ApiCheckDriver
{
    static int Main(string[] args)
    {
        var asm = Assembly.LoadFrom(args[0]);
        var missing = TubeKit.Backend.SelfTestApiCheck.Missing(asm, "TubeKit");
        Console.WriteLine(missing.Count);
        foreach (var m in missing) Console.WriteLine(m);
        return 0;
    }
}
"""


@unittest.skipUnless(_dotnet.retubed(), "set TUBEKIT_RETUBED to a RETUBED folder (its .NET runs the check)")
class ApiCheckTest(unittest.TestCase):
    def test_newer_build_is_named(self):
        tmp = tempfile.mkdtemp(prefix="tk_apicheck_")
        self.addCleanup(shutil.rmtree, tmp, True)

        def src(name, text):
            p = os.path.join(tmp, name)
            with open(p, "w", encoding="utf-8") as f:
                f.write(text)
            return p
        new_lib = _dotnet.csc([src("new.cs", NEW)], os.path.join(tmp, "new", "TubeKit.dll"), self)
        _dotnet.csc([src("old.cs", OLD)], os.path.join(tmp, "old", "TubeKit.dll"), self)
        mod = _dotnet.csc([src("mod.cs", MOD)], os.path.join(tmp, "build", "TheMod.dll"), self, extra_refs=[new_lib])
        drv = _dotnet.csc([src("drv.cs", DRIVER), os.path.join(_dotnet.ROOT, "src", "Testing", "Backend", "SelfTestApiCheck.cs")],
                          os.path.join(tmp, "drv", "ApiCheckDriver.dll"), self, target="exe")
        for which in ("old", "new"):
            d = os.path.join(tmp, "run_" + which)
            os.makedirs(d)
            shutil.copy2(mod, d)
            shutil.copy2(os.path.join(tmp, which, "TubeKit.dll"), d)
            out = _dotnet.execute(drv, [os.path.join(d, "TheMod.dll")], self).splitlines()
            if which == "new":
                self.assertEqual(out, ["0"])
            else:
                self.assertEqual(out[0], "2", out)
                text = "\n".join(out[1:])
                self.assertIn("Added", text)
                self.assertIn("AddedType", text)


if __name__ == "__main__":
    unittest.main()
