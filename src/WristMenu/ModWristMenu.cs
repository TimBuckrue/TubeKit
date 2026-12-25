using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>
    /// A mod's buttons on the wrist menu's RETUBED tab. Reach it as <c>mod.WristMenu</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// TubeKit adds one tab, RETUBED, to the game's wrist menu. It lists the mods' buttons, then every mod's settings pages,
    /// five a screen with Previous and Next. A page's entry shows its rows with the wrist's own fields, and a change is
    /// saved and raises the entry's <c>SettingChanged</c> as on the VendO. A mod's settings pages are there with no work of
    /// its own. <see cref="SettingsPageOptions.OnWristMenu"/> keeps a page off the wrist, and
    /// <see cref="SettingsRow.AllowedIn"/> locks a row in Facility runs. The tab hides while its list is empty.
    /// </para>
    /// <para>
    /// The wrist menu closes when the wrist turns away. To change a slider, the player pins the menu first with the menu
    /// hand's Primary button.
    /// </para>
    /// <para>
    /// When this game build's wrist menu is not as TubeKit knows it (<see cref="TubeFeatures.WristMenu"/> is
    /// unavailable), no tab is added, every call still returns a button, and the settings stay on the VendO and the Mods
    /// page.
    /// </para>
    /// </remarks>
    public sealed class ModWristMenu
    {
        readonly TubeMod mod;

        internal ModWristMenu(TubeMod mod)
        {
            this.mod = mod;
            mod.Status.Changed += _ => WristButtonHub.ModChanged();
        }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>
        /// Adds a button to the wrist menu's RETUBED tab. By default it shows only in sandbox levels. With
        /// <see cref="WristButtonDefinition.SandboxOnly"/> false it shows everywhere. Adding one with an ID already used by
        /// this mod returns that button. Its <see cref="WristButton.Status"/> says when it shows, or why not. Nothing about
        /// it is saved. When the mod is turned off with <see cref="TubeMod.Disable"/>, its buttons leave the menu.
        /// </summary>
        /// <param name="definition">The button. <see cref="WristButtonDefinition.Id"/>, <see cref="WristButtonDefinition.Name"/>, and <see cref="WristButtonDefinition.Press"/> are required.</param>
        /// <returns>The button. Never null.</returns>
        /// <example>
        /// <code>
        /// mod.WristMenu.AddButton(new WristButtonDefinition
        /// {
        ///     Id = "ClearTargets",
        ///     Name = "Clear Targets",
        ///     Press = WristButtonAction.Run(press => mod.Log.Info("pressed in the " + press.Place)),
        /// });
        /// </code>
        /// </example>
        public WristButton AddButton(WristButtonDefinition definition) => WristButtonHub.Add(this, definition ?? new WristButtonDefinition());

        /// <summary>The buttons added so far.</summary>
        public IReadOnlyList<WristButton> Buttons => WristButtonHub.Of(this);

        /// <summary>
        /// Reads every <see cref="WristButtonDefinition.AvailableWhen"/> again and shows or hides the buttons to match, at
        /// the next frame. Call it after the mod's state changed.
        /// </summary>
        public void Refresh() => WristButtonHub.ModChanged();
    }
}
