// TubeKit's in-game test of the wrist menu module: two small mods in one DLL. The first has settings pages (one with a
// row of every kind, a row locked in Facility runs, and a row that throws; five more to make the RETUBED list page; one kept
// off the wrist) and wrist buttons (shown everywhere, sandbox only, one that throws, one that opens a page). The second
// has one page of its own, so the list holds two mods' pages, and is turned off at the end.
//
// Suites (tubekit.json lists them; test-kit stages the neighbor test mod of ..\neighbor with them):
//   wristmenu                the RETUBED tab, its pages, its buttons, the lock, the opt-out, paging, a throwing row
//   wrist-world              which wrist page the running RETUBED has (TubeKit's own tab, or RETUBED's with TubeKit as
//                            its client), one tab only, the list's order, and every row kind, a row that hides, a dimmed
//                            row, the lock, and the buttons, worked through the tab that is there
//   wrist-neighbors-<v>      TubeKit's tab beside another mod's tab and Game page button, for each variant v of the
//                            neighbor (first, last, late, long, absent), in the Hub, the Indoor Range, and the Hub again
//
// Run one: python tools\tubekit.py test --project tests\wristmenu\mod --suite wristmenu
using BepInEx;
using BepInEx.Configuration;
using TubeKit;
using UnityEngine;

namespace TubeKitWristTest
{
    public enum TestMode { First, Second, Third }

    [BepInPlugin(Guid, "TubeKit Wrist Menu Test", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public sealed partial class WristTestMod : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.wristmenu";
        public const string MainTitle = "Wrist Test";
        public const string HiddenTitle = "Wrist Hidden";
        public const string NoteText = "A note on the wrist.";
        internal static readonly string[] Qualities = { "Low", "Medium", "High" };
        internal static string Percent(float v) => Mathf.RoundToInt(v * 100f) + " %";

        internal static WristTestMod I;
        internal TubeMod Mod;
        internal SettingsPage Main, Hidden, World;
        public const string WorldTitle = "World Test", ExtraText = "Shown while Show Extra is on";
        internal ConfigEntry<bool> ShowExtra, Dim;
        internal SettingsRow ShowExtraRow, ExtraRow, DimRow;
        internal readonly SettingsPage[] More = new SettingsPage[5];
        internal ConfigEntry<bool> Flag, RunLock, Broken;
        internal ConfigEntry<string> Quality;
        internal ConfigEntry<float> Volume;
        internal ConfigEntry<int> Count;
        internal SettingsRow FlagRow, QualityRow, VolumeRow, CountRow, ButtonRow, NoteRow, LockRow, BrokenRow;
        internal WristButton RunButton, SandboxButton, ThrowButton, PageButton;
        internal int RowPresses, RunPresses, ThrowPresses, FlagChanged, FlagEntryChanged;
        internal WristButtonPress LastRun;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Flag = Config.Bind("Wrist", "Flag", false, "A toggle.");
            Quality = Config.Bind("Wrist", "Quality", "Medium", new ConfigDescription("A choice of three.", new AcceptableValueList<string>(Qualities)));
            Volume = Config.Bind("Wrist", "Volume", 1f, new ConfigDescription("A float slider.", new AcceptableValueRange<float>(0f, 2f)));
            Count = Config.Bind("Wrist", "Count", 5, new ConfigDescription("An int slider.", new AcceptableValueRange<int>(0, 10)));
            RunLock = Config.Bind("Wrist", "RunLock", false, "A toggle locked in Facility runs.");
            Broken = Config.Bind("Wrist", "Broken", false, "A row whose code throws.");
            Config.SettingChanged += (s, a) => { if (a.ChangedSetting == Flag) FlagEntryChanged++; };

            // in both places (the "A page in ConfiguR too" case): the suite compares the VendO's rows with the wrist's
            Main = Mod.Settings.AddPage(MainTitle, new SettingsPageOptions { OnConfiguR = true });
            FlagRow = Main.Toggle(Flag, "Flag");
            FlagRow.Changed += _ => FlagChanged++;
            QualityRow = Main.Choice(Quality, "Quality");
            VolumeRow = Main.Slider(Volume, "Volume", new SliderOptions { Step = 0.25f, Format = Percent });
            CountRow = Main.Slider(Count, "Count");
            ButtonRow = Main.Button("Press Me", () => RowPresses++);
            NoteRow = Main.Label(NoteText);
            LockRow = Main.Toggle(RunLock, "Run Lock");
            LockRow.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;
            // a row whose code throws everywhere it can: its format, its EnabledWhen, and a Changed handler
            BrokenRow = Main.Slider(Count, "Broken", new SliderOptions { Format = v => throw new System.InvalidOperationException("a format that throws") });
            BrokenRow.EnabledWhen = () => throw new System.InvalidOperationException("an EnabledWhen that throws");
            FlagRow.Changed += _ => throw new System.InvalidOperationException("a Changed handler that throws");
            for (int i = 0; i < More.Length; i++)
            {
                More[i] = Mod.Settings.AddPage("Wrist Page " + (i + 2));
                More[i].Label("Page " + (i + 2) + " of the wrist test.");
            }
            // the wrist-world suite's page: a row that hides, a row dimmed by EnabledWhen (no reason shown)
            ShowExtra = Config.Bind("World", "ShowExtra", false, "Shows the extra line.");
            Dim = Config.Bind("World", "Dim", false, "A toggle dimmed by its EnabledWhen.");
            World = Mod.Settings.AddPage(WorldTitle, new SettingsPageOptions { Order = 2 });
            ShowExtraRow = World.Toggle(ShowExtra, "Show Extra");
            ExtraRow = World.Label(ExtraText);
            ExtraRow.ShownWhen = () => ShowExtra.Value;
            DimRow = World.Toggle(Dim, "Dimmed Row");
            DimRow.EnabledWhen = () => false;
            Hidden = Mod.Settings.AddPage(HiddenTitle, new SettingsPageOptions { OnWristMenu = false });
            Hidden.Toggle(Broken, "Not on the wrist");

            RunButton = Mod.WristMenu.AddButton(new WristButtonDefinition
            {
                Id = "Run", Name = "TK Run", SandboxOnly = false,
                Press = WristButtonAction.Run(p => { RunPresses++; LastRun = p; }),
            });
            ThrowButton = Mod.WristMenu.AddButton(new WristButtonDefinition
            {
                Id = "Throw", Name = "TK Throw", Order = 1, SandboxOnly = false,
                Press = WristButtonAction.Run(p => { if (++ThrowPresses == 1) throw new System.InvalidOperationException("the first press throws"); }),
            });
            PageButton = Mod.WristMenu.AddButton(new WristButtonDefinition
            {
                Id = "Page", Name = "TK Page", Order = 2, SandboxOnly = false, Press = WristButtonAction.OpenSettings(Main),
            });
            SandboxButton = Mod.WristMenu.AddButton(new WristButtonDefinition { Id = "Sandbox", Name = "TK Sandbox", Order = 3, Press = WristButtonAction.Run(_ => { }) });

            Mod.SelfTest.Suite("wristmenu", run => WristSuite.Run(run, this), new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("wrist-world", run => WorldSuite.Run(run, this), new SelfTestOptions { TimeLimitSeconds = 1200f });
            foreach (var v in new[] { "first", "last", "late", "long", "absent" })
            {
                string variant = v;
                Mod.SelfTest.Suite("wrist-neighbors-" + variant, run => NeighborSuite.Run(run, this, variant), new SelfTestOptions { TimeLimitSeconds = 1200f });
            }
        }

        internal void PutBack()
        {
            foreach (var e in new ConfigEntryBase[] { Flag, Quality, Volume, Count, RunLock, Broken, ShowExtra, Dim }) e.BoxedValue = e.DefaultValue;
        }
    }

    [BepInPlugin(Guid, "TubeKit Wrist Menu Test Two", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public sealed class WristTestModTwo : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.wristmenu2";
        public const string Title = "Wrist Two";
        internal static WristTestModTwo I;
        internal TubeMod Mod;
        internal SettingsPage Page;
        internal ConfigEntry<bool> Toggle;
        internal SettingsRow ToggleRow;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Toggle = Config.Bind("Wrist", "Toggle", false, "The second mod's toggle.");
            // after every page of the first mod, whichever mod loads first
            Page = Mod.Settings.AddPage(Title, new SettingsPageOptions { Order = 1 });
            ToggleRow = Page.Toggle(Toggle, "Second Toggle");
        }
    }
}
