// The switch between stage 1 and stage 2 of mod items in saves, read once at start from TubeKit's own config file
// (BepInEx\config\retubed.tubekit.cfg):
//
//     [Saves]
//     ModItemsInVault = false
//
// Off (the default): only stage 1 is installed (the restore guards and the backup copy, SaveGuards.cs, SaveBackups.cs),
// and the game's saves never name a mod item: no full pass, no JSON wrapper, no file of TubeKit's in
// <data folder>\TubeKit\Saves, no line on the vault's pages. They are what the game's pass writes, apart from stage 5a:
// a mod item on a game chip or in the uploads is left out instead of written as its template's. On: the vault part (SaveJson, SaveForms, SaveCompanions,
// VaultLines) and the player's part (SaveProfiles: the hands, the worn pockets and quick belt, the player's own pockets,
// and the InVentO's pages, across a level change and a restart) are installed at start as well. TubeKit's own test
// suites that prove the vault part turn it on for their run with TurnOnForTests, after they checked that it was off.
// The player's part is read when the Hub starts, so its suites start with the switch on in their own config instead.
// The Hub and the Facility (HubBackend.cs) sell mod items only while the vault part is installed, and TubeKit's record of
// uploaded mod items (HubSaves.cs, stage 5) is kept only then. Stage 5a's guards of chips and uploads are installed always.
using System;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;

namespace TubeKit.Backend
{
    internal static class SaveSwitch
    {
        internal const string Section = "Saves", Key = "ModItemsInVault";
        static ConfigEntry<bool> entry;
        /// <summary>the vault part is installed</summary>
        internal static bool VaultBooted { get; private set; }

        /// <summary>from TubeKitPlugin.Awake, before the modules start</summary>
        internal static void Bind(ConfigFile config)
        {
            try
            {
                entry = config.Bind(Section, Key, false,
                    "Keep TubeKit mods' items in the vault, in the hands, pockets, and quick belt, and in the InVentO, in TubeKit's own files beside the game's saves, and let mods sell their items in the Hub and the Facility. Off: TubeKit keeps no mod item, the game's saves never name one, and mod items are sandbox only. Read at start.");
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not read its Saves setting, so the vault part is off: " + e.Message); }
        }

        internal static bool VaultOn => entry != null && entry.Value;

        /// <summary>the config entry, for TubeKit's page in ConfiguR (SavesPage), or null when it could not be read</summary>
        internal static ConfigEntry<bool> Entry => entry;

        /// <summary>from ItemsBoot at start: the vault part when the switch is on, one log line either way</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void BootAtStart()
        {
            if (VaultOn)
            {
                KitLog.Info("items: mod items in the vault and with the player are on (" + Section + "." + Key + ")");
                BootVault();
            }
            else KitLog.Info("items: mod items in the vault are off (" + Section + "." + Key + " = false): the game's saves never name a mod item");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BootVault()
        {
            if (VaultBooted) return;
            VaultBooted = true;
            SaveJson.Boot();
            SaveForms.Boot();
            SaveCompanions.Boot();
            VaultLines.Boot();
            SaveProfiles.Boot();
        }

        /// <summary>tests only: the vault part on for this run, when the switch left it off</summary>
        internal static void TurnOnForTests()
        {
            KitLog.Info("items: a test turned mod items in the vault on for this run");
            BootVault();
        }
    }
}
