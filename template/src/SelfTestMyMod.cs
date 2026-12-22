// The mod's desktop self-test. Files named SelfTest*.cs are left out of the players' build (build --release), so
// nothing here ships. Run it with test.cmd, or:
//   C:\RETUBED\app\python\python.exe <TubeKit>\tools\tubekit.py test --suite main
using System.Collections;
using TubeKit;

namespace MyMod
{
    internal static class SelfTests
    {
        internal static void Add(TubeMod mod)
        {
            mod.SelfTest.Suite("main", Main, new SelfTestOptions { TimeLimitSeconds = 300 });
        }

        static IEnumerator Main(SelfTestRun run)
        {
            run.Stage("settings", 30);
            run.Check("the settings page is there", run.Mod.Settings.Pages.Count == 1,
                      run.Mod.Settings.Pages.Count + " page(s)");

            bool before = MyModPlugin.Enabled.Value;
            MyModPlugin.Enabled.Value = !before;
            yield return null;
            run.Check("the toggle's setting changes", MyModPlugin.Enabled.Value != before,
                      $"{before} became {MyModPlugin.Enabled.Value}");
            MyModPlugin.Enabled.Value = before;
        }
    }
}
