// TubeKit's test mod for the muzzle devices a gun takes (item package format 8's firearm.muzzleMounts) and the parts of
// a gun's model that hide or show while something is mounted (a node's mountCover). It reads the item package beside
// its DLL and lists it in the VendO:
//   MuzzleNarrowPistol   on the HPoint380, which has no muzzle mount: takes the narrow thread, with a thread protector
//                        that hides and a ring that shows while something is on the muzzle
//   MuzzleTwoPistol      on the G17Gen3: takes its template's narrow thread and the AK thread
//   MuzzleNonePistol     on the G17Gen3: takes no muzzle device
//   MuzzleCoverPistol    on the G17Gen3: its template's muzzle mount as it is, with a thread protector
//   MuzzleControlPistol  on the G17Gen3: nothing of format 8, the control
// Started for muzzle-control it reads nothing: the game is then as with no such mod.
// Everything it checks lives in the self-test suites (SelfTest*.cs), which the release build leaves out: in a release
// build this plugin only lists the items.
using System;
using BepInEx;
using TubeKit;

namespace TubeKitMuzzleTest
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class MuzzleTestMod : BaseUnityPlugin
    {
        internal static MuzzleTestMod I;
        internal TubeMod Mod;
        /// <summary>null in muzzle-control</summary>
        internal ItemPackage Package;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            if (SuiteAsked() != "muzzle-control")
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
