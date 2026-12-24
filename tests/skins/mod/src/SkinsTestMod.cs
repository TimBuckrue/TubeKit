// TubeKit's test mod for skins on the game's own items. It reads the item package beside its DLL, whose skins put
// themselves on the game's items (tests\skins\make_package.py draws them):
//   items\            GridReplace and PaintOverlay on G17Gen3, ReceiverPaint on M24A1 and M24A2, FrameTint on Modern1911
//   items\mistakes\   a skin of each kind of mistake, and StillLoads, which is right (suite skins-mistakes only)
//   items\parts\      props with game parts, listed in the VendO (suite parts only)
// Started for skins-control, parts-control, or skins-probe it reads nothing: the game is then as with no such mod.
// Everything it checks lives in the self-test suites (SelfTest*.cs), which the release build leaves out: in a release
// build this plugin only reads the package.
using System;
using BepInEx;
using TubeKit;

namespace TubeKitSkinsTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class SkinsTestMod : BaseUnityPlugin
    {
        internal static TubeMod Mod;
        /// <summary>null in the suites without it</summary>
        internal static ItemPackage Package;

        /// <summary>the suites that start with no skin of this mod</summary>
        internal static readonly string[] WithoutPackage = { "skins-control", "skins-probe", "parts-control" };

        void Awake()
        {
            Mod = TubeMod.Register(this);
            string suite = SuiteAsked();
            if (suite == "parts")
            {
                Package = Mod.Items.LoadPackage("items/parts");
                Mod.Vendo.AddPackage(Package);
            }
            else if (Array.IndexOf(WithoutPackage, suite) < 0)
                Package = Mod.Items.LoadPackage(suite == "skins-mistakes" ? "items/mistakes" : "items");
            AddSuites();
        }

        /// <summary>the suite of this mod the game was started for (-tubekit-selftest guid:suite), or null</summary>
        internal static string SuiteAsked()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tubekit-selftest");
            if (i < 0 || i + 1 >= args.Length || !args[i + 1].StartsWith(ModInfo.Guid + ":", StringComparison.Ordinal)) return null;
            return args[i + 1].Substring(ModInfo.Guid.Length + 1);
        }

        partial void AddSuites();
    }
}
