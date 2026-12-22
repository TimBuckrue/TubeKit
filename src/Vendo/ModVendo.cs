using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>
    /// A mod's items and folders in the VendO, the game's item spawner, and its buttons on the VendO's main page. Reach it
    /// as <c>mod.Vendo</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Add items at any time. TubeKit lists them when the game's content system is up, again after every time it
    /// initializes, and at the next frame when it is already up. The VendO lists them in sandbox levels. In the Hub it
    /// shows only unlocked items, which these never are.
    /// </para>
    /// <para>
    /// An item has no prefab in the game's content. When the VendO spawns it, TubeKit runs the mod's
    /// <see cref="VendoItemDefinition.Spawn"/> routine instead. The made object is not one of the game's saved items:
    /// vault saves and the RecyclR skip it, and a vault scene saved with one loads without it, with or without the mod.
    /// </para>
    /// <para>
    /// When the mod is turned off with <see cref="TubeMod.Disable"/>, its items and folders leave the VendO and its
    /// renamed folders get their names back.
    /// </para>
    /// </remarks>
    public sealed class ModVendo
    {
        readonly TubeMod mod;
        readonly List<VendoItem> items = new List<VendoItem>();
        readonly List<VendoFolder> folders = new List<VendoFolder>();
        readonly List<VendoBackend.Rename> renames = new List<VendoBackend.Rename>();

        internal ModVendo(TubeMod mod)
        {
            this.mod = mod;
            mod.Status.Changed += _ => VendoBackend.RequestApply();
            mod.Status.Changed += _ => VendoHome.RequestRefresh();
        }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>The items added so far.</summary>
        public IReadOnlyList<VendoItem> Items
        {
            get { lock (items) return items.ToArray(); }
        }

        /// <summary>The folders added so far.</summary>
        public IReadOnlyList<VendoFolder> Folders
        {
            get { lock (folders) return folders.ToArray(); }
        }

        internal VendoBackend.Rename[] Renames
        {
            get { lock (renames) return renames.ToArray(); }
        }

        /// <summary>
        /// Adds an item to the VendO. Adding one with an ID already used by this mod returns that item. Its
        /// <see cref="VendoItem.Status"/> says when it is listed, or why not.
        /// </summary>
        /// <param name="definition">The item. <see cref="VendoItemDefinition.Id"/>, <see cref="VendoItemDefinition.Name"/>, and <see cref="VendoItemDefinition.Spawn"/> are required.</param>
        /// <returns>The item. Never null.</returns>
        public VendoItem Add(VendoItemDefinition definition)
        {
            definition = definition ?? new VendoItemDefinition();
            VendoItem item;
            lock (items)
            {
                foreach (var i in items)
                    if (i.Definition.Id == definition.Id) return i;
                string contentId = string.IsNullOrEmpty(definition.ContentId) ? mod.ContentId("Item", definition.Id ?? "") : definition.ContentId;
                item = new VendoItem(this, definition, contentId,
                    new Feature("Vendo item " + (definition.Name ?? definition.Id), FeatureState.Waiting, "the game's content system is not up yet"));
                items.Add(item);
            }
            VendoBackend.Added(item);
            return item;
        }

        /// <summary>
        /// Adds every item of an item package that has a VendO part, with its name, type, folders, text, and picture
        /// from the package. A prop or an attachment spawns by building its <see cref="PackageItem.Spec"/>. A round, a
        /// magazine, or a gun made from a game template is listed under its own type and spawns as the game's own items
        /// do. A gun's related items are its calibers' rounds and its fits' magazines, the package's own among them. An
        /// item that needs more (the
        /// mod's own behavior) can be added with <see cref="Add"/> instead, from <see cref="PackageItem.Vendo"/>.
        /// Items the package's reader skipped (a kind of a newer format) are not listed, with one line each in the mod's
        /// log. An item with no picture gets one drawn from the item itself.
        /// </summary>
        /// <param name="package">The package, from <see cref="ModItems.LoadPackage"/>.</param>
        /// <returns>The items added, in the package's order.</returns>
        public IReadOnlyList<VendoItem> AddPackage(ItemPackage package) => VendoBackend.AddPackage(mod, package);

        /// <summary>Adds a folder to the VendO. Adding one with an ID already used by this mod returns that folder.</summary>
        /// <param name="definition">The folder. <see cref="VendoFolderDefinition.Id"/>, <see cref="VendoFolderDefinition.Name"/>, and <see cref="VendoFolderDefinition.Parent"/> are required.</param>
        /// <returns>The folder. Never null.</returns>
        public VendoFolder AddFolder(VendoFolderDefinition definition)
        {
            definition = definition ?? new VendoFolderDefinition();
            VendoFolder folder;
            lock (folders)
            {
                foreach (var f in folders)
                    if (f.Definition.Id == definition.Id) return f;
                string contentId = string.IsNullOrEmpty(definition.ContentId) ? mod.ContentId("ItemSpawnerFolder", definition.Id ?? "") : definition.ContentId;
                folder = new VendoFolder(definition, contentId,
                    new Feature("Vendo folder " + (definition.Name ?? definition.Id), FeatureState.Waiting, "the game's content system is not up yet"));
                folders.Add(folder);
            }
            VendoBackend.Added(mod, folder);
            return folder;
        }

        /// <summary>
        /// Shows a folder of the game under another name, in this session only, such as "Lasers and Lights" for the
        /// folder of the game's lasers. Nothing saved changes: the folder keeps its ID. The name goes back when the mod is
        /// turned off with <see cref="TubeMod.Disable"/>, or when <paramref name="whileTrue"/> turns false at a content
        /// initialization or <see cref="Refresh"/>. When two mods rename one folder, the first keeps it and the second
        /// gets an unavailable feature. Asking again for the same folder and name returns the same feature.
        /// </summary>
        /// <param name="folder">The folder, usually <see cref="VendoFolderRef.OfGameItem"/>. For a game item in several folders, the first is renamed.</param>
        /// <param name="shownName">The name to show.</param>
        /// <param name="whileTrue">The name shows while this returns true. Null means always.</param>
        /// <returns>The feature: available while the new name shows.</returns>
        public Feature RenameFolder(VendoFolderRef folder, string shownName, System.Func<bool> whileTrue = null)
        {
            VendoBackend.Rename r;
            lock (renames)
            {
                string key = (folder != null ? folder.ToString() : "") + "\n" + shownName;
                foreach (var x in renames)
                    if (x.Key == key) return x.Status;
                r = new VendoBackend.Rename(mod, folder, shownName, whileTrue, key);
                renames.Add(r);
            }
            VendoBackend.RequestApply();
            return r.Status;
        }

        /// <summary>
        /// Adds a button to the main page of the VendO, after the game's own buttons. By default it shows only in sandbox
        /// levels. With <see cref="VendoButtonDefinition.SandboxOnly"/> false it shows on every VendO. It never shows on
        /// the Hub's onboarding VendO. Adding one with an ID already used by this mod returns that button. Its
        /// <see cref="VendoButton.Status"/> says when it shows, or why not. Nothing about it is saved. When the mod is
        /// turned off with <see cref="TubeMod.Disable"/>, its buttons leave the VendO.
        /// </summary>
        /// <param name="definition">The button. <see cref="VendoButtonDefinition.Id"/>, <see cref="VendoButtonDefinition.Name"/>, and <see cref="VendoButtonDefinition.Press"/> are required.</param>
        /// <returns>The button. Never null.</returns>
        /// <example>
        /// <code>
        /// mod.Vendo.AddButton(new VendoButtonDefinition
        /// {
        ///     Id = "Targets",
        ///     Name = "TARGETS",
        ///     Press = VendoButtonAction.Run(press => mod.Log.Info("pressed at " + press.SpawnPosition)),
        /// });
        /// </code>
        /// </example>
        public VendoButton AddButton(VendoButtonDefinition definition) => VendoHome.Add(this, definition ?? new VendoButtonDefinition());

        /// <summary>The buttons added so far.</summary>
        public IReadOnlyList<VendoButton> Buttons => VendoHome.Of(this);

        /// <summary>
        /// Reads every <see cref="VendoItemDefinition.AvailableWhen"/>, <see cref="VendoButtonDefinition.AvailableWhen"/>,
        /// and rename condition again, and lists or takes out items and shows or hides buttons to match. Call it after the
        /// mod's state changed, for example when its converted content became ready. On the main thread the items change
        /// at once, elsewhere at the next frame. The buttons change at the next frame.
        /// </summary>
        public void Refresh()
        {
            VendoBackend.Refresh();
            VendoHome.RequestRefresh();
        }
    }
}
