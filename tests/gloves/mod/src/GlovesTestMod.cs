// TubeKit's test mod for glove skins. It reads one item package beside its DLL and lists it in the VendO:
//   items\   TestGridGloves on Gloves_Tactical_1 (a grid of four colors and numbers), TestStripeGloves on
//            Gloves_Utility_1 (stripes), and TestCamoGridGloves on Gloves_Camo_1 (the grid), the textures drawn by
//            tests\gloves\make_package.py
// Started for the suite gloves-control or gloves-missing it reads nothing: the game is then as with no glove mod (the
// control), or as after the mod was removed (the missing step of the pair).
// Everything it checks lives in the self-test suites (SelfTest*.cs), which the release build leaves out: in a release
// build this plugin only lists the gloves.
using System;
using BepInEx;
using TubeKit;

namespace TubeKitGlovesTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class GlovesTestMod : BaseUnityPlugin
    {
        internal static GlovesTestMod I;
        internal TubeMod Mod;
        /// <summary>null in the suites without the package</summary>
        internal ItemPackage Package;

        /// <summary>the suites that start with no glove of this mod: the control, and the pair's step with the mod gone</summary>
        internal static readonly string[] WithoutPackage = { "gloves-control", "gloves-missing" };

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            if (Array.IndexOf(WithoutPackage, SuiteAsked()) < 0)
            {
                Package = Mod.Items.LoadPackage("items");
                Mod.Vendo.AddPackage(Package);
            }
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
