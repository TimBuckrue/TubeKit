// The game pictures of TubeKit 4 Weenies (docs\weenies): two small mods in one DLL, the two example mods the pages build.
//
//   Rail Kit by yourname (yourname.railkit, from tubekit.json)   the Unity pages' example: the item package in items\,
//       Set Up Project's Box, Rail Cover, and Rail Light, the first mod's Crate, and the Pistol, Magazine, Round, Rifle,
//       Shotgun, BoltRifle, BreakShotgun, BlockRifle, and Revolver of the gun pages, with the shapes, sizes, and colors TubeKit for Unity's starters give them, written
//       by hand from Unity's built-in shapes (the docs never copy game assets). The Magazine is sold in the Hub.
//   My Mod by yourname (yourname.mymod)                          the code pages' example, the template's plugin: a
//       settings page "My Mod" with the toggle "Enabled" and the slider "Speed", the wrist button "Say Hello", and for
//       the suites that picture them the code pages' VendO item, folder, buttons, rail lamp, and level (DocsMyModCode.cs).
//
// The suites (SelfTestDocs*.cs, one per page group) drive the game to each state a page shows and take its picture
// under the shot's name. tools\docs\shots.py game runs them and copies the pictures. Each suite also checks what it
// pictures, so a broken feature fails its run instead of landing in the docs.
//
// Run one: python tools\tubekit.py test --project tests\docs\shotmod --suite docs-start --config tests\docs\shotmod\config
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

namespace TubeKitDocsShots
{
    [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
    [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
    public partial class RailKitPlugin : BaseUnityPlugin
    {
        internal static RailKitPlugin I;
        internal TubeMod Mod;
        internal ItemPackage Package;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Package = Mod.Items.LoadPackage("items");
            if (!Package.Status.IsAvailable)
                Mod.Log.Error("Rail Kit cannot read its items: " + Package.Status.Reason);
            else
                Mod.Vendo.AddPackage(Package);
            AddSuites();
        }

        partial void AddSuites();
    }

    [BepInPlugin(Guid, "My Mod", "1.0.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public class MyModPlugin : BaseUnityPlugin
    {
        public const string Guid = "yourname.mymod";
        internal static MyModPlugin I;
        internal TubeMod Mod;
        internal ConfigEntry<bool> Enabled;
        internal ConfigEntry<float> Speed;
        internal SettingsPage Page;
        internal SettingsRow EnabledRow, SpeedRow;
        internal WristButton Hello;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
            Speed = Config.Bind("General", "Speed", 1f, new ConfigDescription("How fast the feature runs.", new AcceptableValueRange<float>(0.5f, 2f)));
            // on the wrist as the code pages make it, and in ConfiguR too for the pictures of code-settings-page.md, which
            // adds OnConfiguR = true
            Page = Mod.Settings.AddPage("My Mod", new SettingsPageOptions { OnConfiguR = DocsCode.Suite() == "docs-settings" });
            EnabledRow = Page.Toggle(Enabled, "Enabled");
            SpeedRow = Page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => UnityEngine.Mathf.RoundToInt(v * 100f) + " %" });
            Hello = Mod.WristMenu.AddButton(new WristButtonDefinition
            {
                Id = "Hello",
                Name = "Say Hello",
                SandboxOnly = false,
                Press = WristButtonAction.Run(p => Mod.Log.Info("Hello from My Mod.")),
            });
            // the code pages' VendO items, folder, buttons, and level, for the suite that pictures them (DocsMyModCode.cs)
            DocsCode.Add(Mod, DocsCode.Suite());
        }
    }
}
