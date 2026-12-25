using System;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>Where a wrist menu button shows. A button can name several places at once.</summary>
    /// <remarks>Join places with the or operator: <c>WristButtonPlaces.Hub | WristButtonPlaces.Facility</c>.</remarks>
    [Flags]
    public enum WristButtonPlaces
    {
        /// <summary>The Hub.</summary>
        Hub = WristMenuRules.Hub,

        /// <summary>Sandbox levels, the mods' own levels among them, and challenge ranges.</summary>
        Sandbox = WristMenuRules.Sandbox,

        /// <summary>Facility runs, free play among them.</summary>
        Facility = WristMenuRules.Facility,

        /// <summary>Every place.</summary>
        Everywhere = WristMenuRules.Everywhere,
    }

    /// <summary>A mod's button on the wrist menu's RETUBED tab. Fill it in and pass it to <see cref="ModWristMenu.AddButton"/>.</summary>
    /// <remarks>
    /// The button is a copy of one of the game's own wrist buttons, with <see cref="Name"/> written on it. The RETUBED tab lists
    /// the mods' buttons first, then the mods' settings pages, five a screen.
    /// </remarks>
    public sealed class WristButtonDefinition
    {
        /// <summary>The mod's own ID for the button, such as "ClearTargets". Letters, digits, and underscores.</summary>
        public string Id { get; set; }

        /// <summary>The text on the button, such as "Clear Targets". Keep it short: about 16 characters fit.</summary>
        public string Name { get; set; }

        /// <summary>What a press does. Required. See <see cref="WristButtonAction"/>.</summary>
        public WristButtonAction Press { get; set; }

        /// <summary>
        /// True, the default: the button shows only in sandbox levels, as a VendO button does, since a button can spawn or
        /// change things. False: it shows everywhere, the Hub and Facility runs among them. It is <see cref="ShowIn"/> as
        /// one box: setting it sets ShowIn to <see cref="WristButtonPlaces.Sandbox"/> or
        /// <see cref="WristButtonPlaces.Everywhere"/>, and it reads true only while ShowIn is Sandbox alone.
        /// </summary>
        public bool SandboxOnly
        {
            get => WristMenuRules.IsSandboxOnly((int)ShowIn);
            set => ShowIn = (WristButtonPlaces)WristMenuRules.PlacesOf(value);
        }

        /// <summary>
        /// Where the button shows, for a choice <see cref="SandboxOnly"/> does not offer, such as the Hub alone. Default
        /// sandbox levels only. Set it or SandboxOnly, not both: the one set last wins.
        /// </summary>
        public WristButtonPlaces ShowIn { get; set; } = (WristButtonPlaces)WristMenuRules.DefaultPlaces;

        /// <summary>
        /// When set, the button shows only while this returns true. It is read when the list is shown again and at
        /// <see cref="ModWristMenu.Refresh"/>. Null means always. An exception counts as false and is logged.
        /// </summary>
        public Func<bool> AvailableWhen { get; set; }

        /// <summary>The place among the mods' buttons: lower comes first. Buttons with the same order keep the order they were added in.</summary>
        public int Order { get; set; }

        internal WristButtonDefinition Copy() => new WristButtonDefinition
        {
            Id = Id, Name = Name, Press = Press, ShowIn = ShowIn, AvailableWhen = AvailableWhen, Order = Order,
        };
    }

    /// <summary>What a wrist menu button does when it is pressed. Make one with the methods below.</summary>
    public abstract class WristButtonAction
    {
        internal WristButtonAction() { }

        /// <summary>Runs the mod's code. The menu stays where it is. An exception is one line in the mod's log, and the next press works.</summary>
        /// <param name="code">The code. It gets the press.</param>
        /// <returns>The action.</returns>
        public static WristButtonAction Run(Action<WristButtonPress> code) => new RunAction(code);

        /// <summary>Shows a settings page of the mod on the wrist menu, as its entry on the RETUBED tab does.</summary>
        /// <param name="page">The page, as <see cref="ModSettings.AddPage"/> returned it.</param>
        /// <returns>The action.</returns>
        public static WristButtonAction OpenSettings(SettingsPage page) => new SettingsAction(page);

        internal abstract string Describe();

        internal sealed class RunAction : WristButtonAction
        {
            internal RunAction(Action<WristButtonPress> code) { Code = code; }
            internal Action<WristButtonPress> Code { get; }
            internal override string Describe() => "runs the mod's code";
        }

        internal sealed class SettingsAction : WristButtonAction
        {
            internal SettingsAction(SettingsPage page) { Page = page; }
            internal SettingsPage Page { get; }
            internal override string Describe() => "opens the settings page " + (Page != null ? Page.Title : "(none)");
        }
    }

    /// <summary>One press of a mod's wrist button. Given to <see cref="WristButtonAction.Run"/> and <see cref="WristButton.Pressed"/>.</summary>
    public sealed class WristButtonPress
    {
        internal WristButtonPress(WristButton button, WristButtonPlaces place, bool fromSelfTest)
        {
            Button = button;
            Place = place;
            FromSelfTest = fromSelfTest;
        }

        /// <summary>The button pressed.</summary>
        public WristButton Button { get; }

        /// <summary>Where the player is: <see cref="WristButtonPlaces.Hub"/>, <see cref="WristButtonPlaces.Sandbox"/>, or <see cref="WristButtonPlaces.Facility"/>.</summary>
        public WristButtonPlaces Place { get; }

        /// <summary>True when the self-test pressed the button.</summary>
        public bool FromSelfTest { get; }

        /// <summary>null when the press's action worked, else why it did nothing</summary>
        internal string Outcome { get; set; }
    }

    /// <summary>A button the mod added to the wrist menu's RETUBED tab.</summary>
    public sealed class WristButton
    {
        internal WristButton(ModWristMenu owner, WristButtonDefinition definition, long seq)
        {
            Owner = owner;
            Definition = definition;
            Seq = seq;
            Status = new Feature("wrist button " + (definition.Name ?? definition.Id), FeatureState.Waiting, "no wrist menu has started yet");
        }

        internal ModWristMenu Owner { get; }

        internal long Seq { get; }

        /// <summary>The mod the button belongs to.</summary>
        public TubeMod Mod => Owner.Mod;

        /// <summary>What the mod asked for, as it was when the button was added. Changes made after that are not read.</summary>
        public WristButtonDefinition Definition { get; }

        /// <summary>
        /// Available while wrist menus can show the button. Off while the mod is turned off or
        /// <see cref="WristButtonDefinition.AvailableWhen"/> says no. Unavailable with the reason when it can never show,
        /// such as a definition without a press action.
        /// </summary>
        public Feature Status { get; }

        /// <summary>How many wrist menus list the button in this place now. Read it on the main thread.</summary>
        public int ShownIn => WristButtonHub.ShownIn(this);

        /// <summary>The presses so far in this session.</summary>
        public int Presses { get; internal set; }

        /// <summary>Raised after each press, after the press's own action ran. Main thread.</summary>
        public event Action<WristButtonPress> Pressed;

        internal void RaisePressed(WristButtonPress press)
        {
            var h = Pressed;
            if (h != null) Safe.Run(Mod.Log, $"a Pressed handler of the wrist button {Definition.Name}", () => h(press));
        }

        /// <summary>The button's name and ID.</summary>
        /// <returns>The text.</returns>
        public override string ToString() => $"{Definition.Name} ({Definition.Id})";
    }
}
