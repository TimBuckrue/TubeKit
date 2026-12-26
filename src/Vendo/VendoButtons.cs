using System;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>Where a VendO main page button shows. A button can name several places at once.</summary>
    /// <remarks>Join places with the or operator: <c>VendoButtonPlaces.Hub | VendoButtonPlaces.Facility</c>.</remarks>
    [Flags]
    public enum VendoButtonPlaces
    {
        /// <summary>The Hub's VendO.</summary>
        Hub = VendoHomeRules.Hub,

        /// <summary>The VendOs of sandbox levels, the mods' own levels among them, and of challenge ranges.</summary>
        Sandbox = VendoHomeRules.Sandbox,

        /// <summary>The VendOs of Facility runs, free play among them. The game's items cost resources there.</summary>
        Facility = VendoHomeRules.Facility,

        /// <summary>Every VendO with a main page: the Hub's, sandbox levels', and Facility runs'. Never the Hub's onboarding VendO.</summary>
        Everywhere = VendoHomeRules.Everywhere,
    }

    /// <summary>A new button on the VendO's main page. Fill it in and pass it to <see cref="ModVendo.AddButton"/>.</summary>
    /// <remarks>
    /// The button sits after the game's own buttons and looks like them: a colored button with a picture. The game's
    /// pictures are 1024 x 256 with the app's name drawn in them on a clear background, and a mod's picture works best the
    /// same way. Without a picture, TubeKit writes <see cref="Name"/> on the button. When the page holds more buttons than
    /// it shows, the game scrolls it.
    /// </remarks>
    public sealed class VendoButtonDefinition
    {
        /// <summary>The mod's own ID for the button, such as "Targets". Letters, digits, and underscores.</summary>
        public string Id { get; set; }

        /// <summary>
        /// The button's name, such as "TARGETS". TubeKit writes it on the button when there is no picture, and the log and
        /// the self-test use it.
        /// </summary>
        public string Name { get; set; }

        /// <summary>The button's color. Default a gray blue, near the game's own buttons.</summary>
        public Color Color { get; set; } = new Color(0.25f, 0.33f, 0.42f, 1f);

        /// <summary>
        /// The picture on the button: 1024 x 256 with the name drawn in it, on a clear background, as the game's own
        /// buttons have it. Null means <see cref="PictureFile"/>, else the name written by TubeKit.
        /// </summary>
        public Sprite Picture { get; set; }

        /// <summary>A PNG or JPG file for the picture, such as <c>mod.Paths.InPlugin("targets_button.png")</c>. Loaded once.</summary>
        public string PictureFile { get; set; }

        /// <summary>What a press does. Required. See <see cref="VendoButtonAction"/>.</summary>
        public VendoButtonAction Press { get; set; }

        /// <summary>
        /// True, the default: the button shows only on the VendOs of sandbox levels. False: it shows on every VendO, the
        /// Hub's and Facility runs' among them. It is <see cref="ShowIn"/> as one box: setting it sets ShowIn to
        /// <see cref="VendoButtonPlaces.Sandbox"/> or <see cref="VendoButtonPlaces.Everywhere"/>, and it reads true only
        /// while ShowIn is Sandbox alone.
        /// </summary>
        public bool SandboxOnly
        {
            get => VendoHomeRules.IsSandboxOnly((int)ShowIn);
            set => ShowIn = (VendoButtonPlaces)VendoHomeRules.PlacesOf(value);
        }

        /// <summary>
        /// Where the button shows, for a choice <see cref="SandboxOnly"/> does not offer, such as the Hub alone. Default
        /// sandbox levels only. Set it or SandboxOnly, not both: the one set last wins.
        /// </summary>
        public VendoButtonPlaces ShowIn { get; set; } = (VendoButtonPlaces)VendoHomeRules.DefaultPlaces;

        /// <summary>
        /// When set, the button shows only while this returns true. It is read when a VendO starts and at
        /// <see cref="ModVendo.Refresh"/>. Null means always.
        /// </summary>
        public Func<bool> AvailableWhen { get; set; }

        /// <summary>The place among the mods' buttons: lower comes first. Buttons with the same order keep the order they were added in.</summary>
        public int Order { get; set; }

        internal VendoButtonDefinition Copy() => new VendoButtonDefinition
        {
            Id = Id, Name = Name, Color = Color, Picture = Picture, PictureFile = PictureFile, Press = Press, ShowIn = ShowIn,
            AvailableWhen = AvailableWhen, Order = Order,
        };
    }

    /// <summary>What a VendO main page button does when it is pressed. Make one with the methods below.</summary>
    public abstract class VendoButtonAction
    {
        internal VendoButtonAction() { }

        /// <summary>Runs the mod's code. The VendO stays on its main page. An exception is one line in the mod's log.</summary>
        /// <param name="code">The code. It gets the press, with the VendO it came from.</param>
        /// <returns>The action.</returns>
        public static VendoButtonAction Run(Action<VendoButtonPress> code) => new RunAction(code);

        /// <summary>Opens a settings page in the ConfiguR app of the VendO that was pressed.</summary>
        /// <param name="page">The page, as <see cref="ModSettings.AddPage"/> returned it.</param>
        /// <returns>The action.</returns>
        public static VendoButtonAction OpenSettings(SettingsPage page) => new SettingsAction(page);

        /// <summary>Opens the item spawner at a folder, such as the mod's own folder.</summary>
        /// <param name="folder">The folder, such as <c>VendoFolderRef.Own("Targets")</c>.</param>
        /// <returns>The action.</returns>
        public static VendoButtonAction OpenFolder(VendoFolderRef folder) => new FolderAction(folder);

        /// <summary>Opens the item spawner on one of the mod's items, at its page.</summary>
        /// <param name="item">The item, as <see cref="ModVendo.Add"/> returned it.</param>
        /// <returns>The action.</returns>
        public static VendoButtonAction OpenItem(VendoItem item) => new ItemAction(item);

        /// <summary>what it does, for the log</summary>
        internal abstract string Describe();

        internal sealed class RunAction : VendoButtonAction
        {
            internal RunAction(Action<VendoButtonPress> code) { Code = code; }
            internal Action<VendoButtonPress> Code { get; }
            internal override string Describe() => "runs the mod's code";
        }

        internal sealed class SettingsAction : VendoButtonAction
        {
            internal SettingsAction(SettingsPage page)
            {
                Page = page;
                // the page must be in ConfiguR for the button to open it, whatever its OnConfiguR says
                page?.OpenedByVendo();
            }
            internal SettingsPage Page { get; }
            internal override string Describe() => "opens the settings page " + (Page != null ? Page.Title : "(none)");
        }

        internal sealed class FolderAction : VendoButtonAction
        {
            internal FolderAction(VendoFolderRef folder) { Folder = folder; }
            internal VendoFolderRef Folder { get; }
            internal override string Describe() => "opens the folder " + (Folder != null ? Folder.ToString() : "(none)");
        }

        internal sealed class ItemAction : VendoButtonAction
        {
            internal ItemAction(VendoItem item) { Item = item; }
            internal VendoItem Item { get; }
            internal override string Describe() => "opens the item " + (Item != null ? Item.Definition.Name ?? Item.ContentId : "(none)");
        }

        internal sealed class HomeAction : VendoButtonAction
        {
            internal override string Describe() => "goes to the main page";
        }
    }

    /// <summary>One press of a mod's VendO button. Given to <see cref="VendoButtonAction.Run"/> and <see cref="VendoButton.Pressed"/>.</summary>
    public sealed class VendoButtonPress
    {
        internal VendoButtonPress(VendoButton button, Transform vendo, Vector3 position, Quaternion rotation, VendoButtonPlaces place,
                                  bool fromSelfTest, object screen)
        {
            Button = button;
            Vendo = vendo;
            SpawnPosition = position;
            SpawnRotation = rotation;
            Place = place;
            FromSelfTest = fromSelfTest;
            Screen = screen;
        }

        internal object Screen { get; }

        /// <summary>null while the press's action runs or after it worked, else why it did nothing</summary>
        internal string Outcome { get; set; }

        /// <summary>true when the press's action ended, worked or not</summary>
        internal bool Finished { get; set; }

        /// <summary>The button pressed.</summary>
        public VendoButton Button { get; }

        /// <summary>The VendO pressed: the machine's root object.</summary>
        public Transform Vendo { get; }

        /// <summary>Where that VendO puts what it spawns, on its shelf.</summary>
        public Vector3 SpawnPosition { get; }

        /// <summary>How that VendO turns what it spawns.</summary>
        public Quaternion SpawnRotation { get; }

        /// <summary>Which kind of VendO: <see cref="VendoButtonPlaces.Hub"/>, <see cref="VendoButtonPlaces.Sandbox"/>, or <see cref="VendoButtonPlaces.Facility"/>.</summary>
        public VendoButtonPlaces Place { get; }

        /// <summary>True when the self-test pressed the button.</summary>
        public bool FromSelfTest { get; }

        /// <summary>Opens a settings page in this VendO's ConfiguR app.</summary>
        /// <param name="page">The page.</param>
        public void OpenSettings(SettingsPage page) => VendoHome.Act(this, VendoButtonAction.OpenSettings(page));

        /// <summary>Opens this VendO's item spawner at a folder.</summary>
        /// <param name="folder">The folder.</param>
        public void OpenFolder(VendoFolderRef folder) => VendoHome.Act(this, VendoButtonAction.OpenFolder(folder));

        /// <summary>Opens this VendO's item spawner on one of the mod's items.</summary>
        /// <param name="item">The item.</param>
        public void OpenItem(VendoItem item) => VendoHome.Act(this, VendoButtonAction.OpenItem(item));

        /// <summary>Goes back to this VendO's main page.</summary>
        public void GoHome() => VendoHome.Act(this, new VendoButtonAction.HomeAction());
    }

    /// <summary>A button the mod added to the VendO's main page.</summary>
    public sealed class VendoButton
    {
        internal VendoButton(ModVendo owner, VendoButtonDefinition definition, long seq)
        {
            Owner = owner;
            Definition = definition;
            Seq = seq;
            Status = new Feature("Vendo button " + (definition.Name ?? definition.Id), FeatureState.Waiting, "no VendO has started yet");
        }

        internal ModVendo Owner { get; }

        internal long Seq { get; }

        /// <summary>The mod the button belongs to.</summary>
        public TubeMod Mod => Owner.Mod;

        /// <summary>What the mod asked for, as it was when the button was added. Changes made after that are not read.</summary>
        public VendoButtonDefinition Definition { get; }

        /// <summary>
        /// Available while VendOs can show the button. Off while the mod is turned off or <see cref="VendoButtonDefinition.AvailableWhen"/>
        /// says no. Unavailable with the reason when it can never show, such as a definition without a press action.
        /// </summary>
        public Feature Status { get; }

        /// <summary>How many VendOs show the button now. Read it on the main thread.</summary>
        public int ShownIn => VendoHome.ShownIn(this);

        /// <summary>The presses so far in this session.</summary>
        public int Presses { get; internal set; }

        /// <summary>Raised after each press, after the press's own action started. Main thread.</summary>
        public event Action<VendoButtonPress> Pressed;

        internal void RaisePressed(VendoButtonPress press)
        {
            var h = Pressed;
            if (h != null) Safe.Run(Mod.Log, $"a Pressed handler of the VendO button {Definition.Name}", () => h(press));
        }

        /// <summary>The button's name and ID.</summary>
        /// <returns>The text.</returns>
        public override string ToString() => $"{Definition.Name} ({Definition.Id})";
    }
}
