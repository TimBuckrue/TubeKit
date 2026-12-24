using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit
{
    /// <summary>The kind of item, as the VendO sorts and filters them.</summary>
    public enum VendoItemType
    {
        /// <summary>A gun.</summary>
        Firearm,

        /// <summary>A magazine, clip, or other round container.</summary>
        Magazine,

        /// <summary>A round of ammunition.</summary>
        Round,

        /// <summary>An attachment for a gun.</summary>
        Attachment,

        /// <summary>A grenade or other explosive.</summary>
        Explosive,

        /// <summary>A melee weapon.</summary>
        Melee,

        /// <summary>A tool.</summary>
        Tool,

        /// <summary>Anything else.</summary>
        Misc,
    }

    /// <summary>Where a spawned item is put.</summary>
    public enum VendoPlacement
    {
        /// <summary>Where the VendO asked, as the spawn routine leaves it.</summary>
        AsAsked,

        /// <summary>
        /// On the ground in front of the VendO that spawned it, facing away from it, clear of its body. For large items
        /// that would stand inside the VendO. Elsewhere, upright where asked.
        /// </summary>
        InFrontOfVendo,
    }

    /// <summary>What the wrist menu's Clear Everything does with the mod's spawned items.</summary>
    public enum ClearRule
    {
        /// <summary>Removes every one no hand holds, directly or on a held gun, as for the game's items.</summary>
        RemoveUnlessHeld,

        /// <summary>Leaves them.</summary>
        Keep,
    }

    /// <summary>
    /// A VendO folder to list an item in: one of the game's folders, the folder a game item is in, or a folder of the mod.
    /// </summary>
    public sealed class VendoFolderRef
    {
        VendoFolderRef(string kind, string id, VendoFolderRef[] choices)
        {
            Kind = kind;
            Id = id;
            Choices = choices;
        }

        internal string Kind { get; }
        internal string Id { get; }
        internal VendoFolderRef[] Choices { get; }

        /// <summary>
        /// A folder of the game, by its ID, such as "ToolsAndToys" or "Props/Target". A full content ID
        /// (<c>extref://footlong.base/ItemSpawnerFolder/...</c>) works too, and so does a path of the names the VendO shows,
        /// such as "Tools and Toys/Gadgets". A game folder is never made: one that does not exist is skipped.
        /// </summary>
        /// <param name="id">The folder's ID.</param>
        /// <returns>The folder reference.</returns>
        public static VendoFolderRef Game(string id) => new VendoFolderRef("game", id, null);

        /// <summary>Every folder a game item is listed in, such as "Laser_Nstar", so a new item stands beside it.</summary>
        /// <param name="itemId">The game item's ID, or its full content ID.</param>
        /// <returns>The folder reference.</returns>
        public static VendoFolderRef OfGameItem(string itemId) => new VendoFolderRef("item", itemId, null);

        /// <summary>A folder the mod added with <see cref="ModVendo.AddFolder"/>, by its ID.</summary>
        /// <param name="id">The mod folder's ID.</param>
        /// <returns>The folder reference.</returns>
        public static VendoFolderRef Own(string id) => new VendoFolderRef("own", id, null);

        /// <summary>The first of these that exists in this game build, checked after every content initialization.</summary>
        /// <param name="choices">The folders, best first.</param>
        /// <returns>The folder reference.</returns>
        public static VendoFolderRef FirstOf(params VendoFolderRef[] choices) => new VendoFolderRef("first", null, choices);

        /// <summary>
        /// A path of the names the VendO shows, from its top, such as "Tools and Toys/My Mod". Each name is looked up
        /// among the folders at its place, in any case. A name that is not there is made as a folder of the mod, so the
        /// path always exists. Folders made this way stay while an item of the mod uses them. Use it for content ported
        /// from the first game, whose spawner entries name their own paths.
        /// </summary>
        /// <param name="path">The names, with "/" between them.</param>
        /// <returns>The folder reference.</returns>
        public static VendoFolderRef Path(string path) => new VendoFolderRef("path", path, null);

        /// <summary>
        /// A folder reference written as text, the form item packages and converters use: "game:&lt;id&gt;",
        /// "item:&lt;game item id&gt;", "own:&lt;mod folder id&gt;", or "path:&lt;names&gt;". Several with "|" between them
        /// mean the first that exists, as <see cref="FirstOf"/>. Text with no prefix is a game folder ID when it has no
        /// space, else a path. Use it to read folders from the mod's own data or config.
        /// </summary>
        /// <param name="text">The text, such as "item:Laser_Nstar|game:Attachments".</param>
        /// <returns>The reference, or null for empty text.</returns>
        public static VendoFolderRef Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) return null;
            text = text.Trim();
            if (text.IndexOf('|') >= 0)
            {
                var list = new List<VendoFolderRef>();
                foreach (var part in text.Split('|'))
                {
                    var r = Parse(part);
                    if (r != null) list.Add(r);
                }
                return list.Count == 0 ? null : list.Count == 1 ? list[0] : FirstOf(list.ToArray());
            }
            int colon = text.IndexOf(':');
            if (colon > 0 && !text.StartsWith("extref://", StringComparison.Ordinal))
            {
                string kind = text.Substring(0, colon).Trim().ToLowerInvariant(), id = text.Substring(colon + 1).Trim();
                switch (kind)
                {
                    case "game": return Game(id);
                    case "item": return OfGameItem(id);
                    case "own": return Own(id);
                    case "path": return Path(id);
                }
            }
            return text.IndexOf(' ') >= 0 ? Path(text) : Game(text);
        }

        /// <summary>The folder as written, for a log line.</summary>
        public override string ToString()
        {
            if (Kind == "first") return "the first of " + string.Join(", ", Array.ConvertAll(Choices ?? new VendoFolderRef[0], c => c.ToString()));
            if (Kind == "path") return "the path " + Id;
            return Kind == "game" ? "game folder " + Id : Kind == "item" ? "the folders of " + Id : "mod folder " + Id;
        }
    }

    /// <summary>A new VendO folder. Fill it in and pass it to <see cref="ModVendo.AddFolder"/>.</summary>
    public sealed class VendoFolderDefinition
    {
        /// <summary>The mod's own ID for the folder, such as "RailKit". Letters, digits, and underscores.</summary>
        public string Id { get; set; }

        /// <summary>The name the VendO shows.</summary>
        public string Name { get; set; }

        /// <summary>The folder it sits in. Use <see cref="VendoFolderRef.FirstOf"/> to have a fallback.</summary>
        public VendoFolderRef Parent { get; set; }

        /// <summary>A full content ID to use instead of the one made from the mod's content module. Keep it between releases.</summary>
        public string ContentId { get; set; }
    }

    /// <summary>A folder the mod added.</summary>
    public sealed class VendoFolder
    {
        internal VendoFolder(VendoFolderDefinition definition, string contentId, Feature status)
        {
            Definition = definition;
            ContentId = contentId;
            Status = status;
        }

        /// <summary>What the mod asked for.</summary>
        public VendoFolderDefinition Definition { get; }

        /// <summary>The folder's content ID.</summary>
        public string ContentId { get; }

        /// <summary>Available while the VendO lists the folder.</summary>
        public Feature Status { get; }
    }

    /// <summary>A new VendO item. Fill it in and pass it to <see cref="ModVendo.Add"/>.</summary>
    public sealed class VendoItemDefinition
    {
        /// <summary>The mod's own ID for the item, such as "ThingFlinger". Letters, digits, and underscores.</summary>
        public string Id { get; set; }

        /// <summary>The name the VendO shows.</summary>
        public string Name { get; set; }

        /// <summary>The text on the item's page in the VendO.</summary>
        public string Description { get; set; } = "";

        /// <summary>The kind of item. Default <see cref="VendoItemType.Misc"/>.</summary>
        public VendoItemType Type { get; set; } = VendoItemType.Misc;

        /// <summary>The mass the VendO and the game's recoil read, in kilograms. Default 1.</summary>
        public float MassKg { get; set; } = 1f;

        /// <summary>The item's size in its own space. Null means a 30 cm cube on its origin.</summary>
        public Bounds? Bounds { get; set; }

        /// <summary>The folders the item is listed in. Empty means the game's Tools and Toys folder.</summary>
        public IList<VendoFolderRef> Folders { get; set; } = new List<VendoFolderRef>();

        /// <summary>The picture. Null means the VendO's own blank picture.</summary>
        public VendoIcon Icon { get; set; }

        /// <summary>
        /// Makes the item when the VendO spawns it. The routine builds the object and calls
        /// <see cref="VendoSpawnRequest.Done"/>, or <see cref="VendoSpawnRequest.Fail"/>. When
        /// <see cref="VendoSpawnRequest.MustFinishNow"/> is true the game asked without waiting: the routine is run to its
        /// end at once and must not wait for frames. Required.
        /// </summary>
        public Func<VendoSpawnRequest, IEnumerator> Spawn { get; set; }

        /// <summary>Where the spawned item is put. Default <see cref="VendoPlacement.AsAsked"/>.</summary>
        public VendoPlacement Placement { get; set; } = VendoPlacement.AsAsked;

        /// <summary>What Clear Everything does with it. Default <see cref="ClearRule.RemoveUnlessHeld"/>.</summary>
        public ClearRule ClearEverything { get; set; } = ClearRule.RemoveUnlessHeld;

        /// <summary>
        /// When set, the item is listed only while this returns true. It is read after every content initialization and
        /// at <see cref="ModVendo.Refresh"/>. Null means always.
        /// </summary>
        public Func<bool> AvailableWhen { get; set; }

        /// <summary>A full content ID to use instead of the one made from the mod's content module. Keep it between releases.</summary>
        public string ContentId { get; set; }

        /// <summary>
        /// The items the VendO shows as related to this one, such as a gun's magazines and rounds: game items by ID
        /// ("Laser_Nstar") or full content ID, and the mod's own items by full content ID. An ID that does not exist in
        /// this game build is left out. Read again at every content initialization. Empty means none.
        /// </summary>
        public IList<string> RelatedItems { get; set; } = new List<string>();

        /// <summary>
        /// The item in the Hub and the Facility: its price, its unlock level, and its chip. Null: sandbox only, as every
        /// item without it. Every kind is sold. An item TubeKit builds (a prop or an attachment) needs a
        /// <see cref="HubOptions.Price"/>, else its Hub is ignored with one log line. An item package's hub block sets it.
        /// </summary>
        public HubOptions Hub { get; set; }

        /// <summary>a package item of a template kind: its definition is TubeKit's template definition</summary>
        internal PackageItem Template { get; set; }

        /// <summary>a package item TubeKit builds (a prop or an attachment): what its spawn builds, read by the level-up panel</summary>
        internal PackageItem Built { get; set; }

        internal VendoItemDefinition Copy() => new VendoItemDefinition
        {
            Template = Template,
            Built = Built,
            Hub = Hub?.Copy(),
            Id = Id, Name = Name, Description = Description, Type = Type, MassKg = MassKg, Bounds = Bounds,
            Folders = Folders != null ? new List<VendoFolderRef>(Folders) : new List<VendoFolderRef>(), Icon = Icon, Spawn = Spawn,
            Placement = Placement, ClearEverything = ClearEverything, AvailableWhen = AvailableWhen, ContentId = ContentId,
            RelatedItems = RelatedItems != null ? new List<string>(RelatedItems) : new List<string>(),
        };
    }

    /// <summary>The VendO asks for one item. Given to <see cref="VendoItemDefinition.Spawn"/>.</summary>
    public sealed class VendoSpawnRequest
    {
        internal VendoSpawnRequest(VendoItem item, Vector3 position, Quaternion rotation, bool mustFinishNow)
        {
            Item = item;
            Position = position;
            Rotation = rotation;
            MustFinishNow = mustFinishNow;
        }

        /// <summary>The item asked for.</summary>
        public VendoItem Item { get; }

        /// <summary>Where the game wants it.</summary>
        public Vector3 Position { get; }

        /// <summary>How the game wants it turned.</summary>
        public Quaternion Rotation { get; }

        /// <summary>True when the game waits for no frame: finish without yielding a wait.</summary>
        public bool MustFinishNow { get; }

        /// <summary>True after <see cref="Done"/> or <see cref="Fail"/>.</summary>
        public bool Finished { get; private set; }

        /// <summary>The object made, after <see cref="Done"/>.</summary>
        public GameObject Result { get; private set; }

        /// <summary>The reason given to <see cref="Fail"/>.</summary>
        public string FailReason { get; private set; }

        /// <summary>Hands the made object to the VendO. Call once.</summary>
        /// <param name="made">The object, placed where it should be.</param>
        public void Done(GameObject made)
        {
            if (Finished) return;
            Finished = true;
            Result = made;
        }

        /// <summary>Tells the VendO the item could not be made. One line goes to the mod's log.</summary>
        /// <param name="reason">Why, in one sentence.</param>
        public void Fail(string reason)
        {
            if (Finished) return;
            Finished = true;
            FailReason = reason ?? "";
        }
    }

    /// <summary>An item the mod added to the VendO.</summary>
    public sealed class VendoItem
    {
        readonly List<GameObject> live = new List<GameObject>();

        internal VendoItem(ModVendo owner, VendoItemDefinition definition, string contentId, Feature status)
        {
            Owner = owner;
            Definition = definition;
            ContentId = contentId;
            Status = status;
        }

        internal ModVendo Owner { get; }

        /// <summary>What the mod asked for.</summary>
        public VendoItemDefinition Definition { get; }

        /// <summary>The item's content ID, such as <c>extref://yourname.mymod/Item/ThingFlinger</c>.</summary>
        public string ContentId { get; }

        /// <summary>
        /// Available while the VendO lists the item. Waiting before the content system is up. Unavailable with the reason
        /// when it cannot be listed, Off while <see cref="VendoItemDefinition.AvailableWhen"/> is false.
        /// </summary>
        public Feature Status { get; }

        /// <summary>The spawned objects that still exist, the ones Clear Everything takes.</summary>
        public IReadOnlyList<GameObject> Live
        {
            get
            {
                live.RemoveAll(g => g == null);
                return live.ToArray();
            }
        }

        /// <summary>The picture once it is ready, else null.</summary>
        public Sprite Icon { get; internal set; }

        /// <summary>Where the picture stands, for a log line: "loaded from ...", "being drawn", or why not.</summary>
        public string IconState { get; internal set; } = "not made yet";

        /// <summary>How many times it was spawned in this session.</summary>
        public int Spawns { get; internal set; }

        /// <summary>Raised on the main thread after each spawn, with the object.</summary>
        public event Action<GameObject> Spawned;

        internal void RaiseSpawned(GameObject go) => Spawned?.Invoke(go);

        /// <summary>
        /// Counts an object made another way (by the mod's own code) as one of this item's, so Clear Everything takes it.
        /// </summary>
        /// <param name="made">The object.</param>
        public void Track(GameObject made)
        {
            if (made != null && !live.Contains(made)) live.Add(made);
        }
    }

    /// <summary>The way an item gets its VendO picture.</summary>
    /// <remarks>
    /// The VendO shows every picture at 3:1, from a 1024 x 512 texture: the game draws its items 1.5 times narrower than
    /// they are, and the VendO stretches them back. A picture TubeKit draws follows that rule. A picture file that is
    /// true to 3:1 (such as 1536 x 512) is squeezed when <c>trueAspect</c> is set.
    /// </remarks>
    public abstract class VendoIcon
    {
        internal VendoIcon() { }

        /// <summary>A PNG or JPG file, such as one shipped beside the DLL.</summary>
        /// <param name="path">The file's full path.</param>
        /// <param name="trueAspect">True when the picture is drawn true to 3:1 and must be squeezed to the game's 2:1.</param>
        /// <returns>The picture, read when the item is listed.</returns>
        public static VendoIcon FromFile(string path, bool trueAspect = false) => new FileIcon(path, trueAspect);

        /// <summary>A sprite the mod made or loaded from a bundle, used as it is.</summary>
        /// <param name="sprite">The sprite, 1024 x 512 in the game's squeezed form.</param>
        /// <returns>The picture.</returns>
        public static VendoIcon FromSprite(Sprite sprite) => new SpriteIcon(sprite);

        /// <summary>
        /// A picture TubeKit draws once from the item itself, in the game's style (a gray ground, a soft shadow), and keeps
        /// in the cache. It is drawn a few seconds after the Hub or a sandbox level loads, or when the VendO first shows the
        /// item if that comes first, and loaded from the cache after.
        /// </summary>
        /// <param name="buildModel">
        /// Makes the model to draw: an inert copy of the item (<see cref="ModItems.MakeInert"/>). The routine calls
        /// <see cref="IconModelRequest.Done"/>. TubeKit moves it far from the level, lights it, draws it, and destroys it.
        /// </param>
        /// <param name="options">The view and framing. Null means the game's three-quarter view.</param>
        /// <returns>The picture, drawn ahead of time or when the VendO first shows the item.</returns>
        public static VendoIcon Drawn(Func<IconModelRequest, IEnumerator> buildModel, DrawnIconOptions options = null) => new DrawnIcon(buildModel, options ?? new DrawnIconOptions());

        /// <summary>As <see cref="Drawn(Func{IconModelRequest, IEnumerator}, DrawnIconOptions)"/>, for a model made at once.</summary>
        /// <param name="buildModel">Makes the inert model.</param>
        /// <param name="options">The view and framing. Null means the game's three-quarter view.</param>
        /// <returns>The picture, drawn ahead of time or when the VendO first shows the item.</returns>
        public static VendoIcon Drawn(Func<GameObject> buildModel, DrawnIconOptions options = null)
            => Drawn(r => Once(r, buildModel), options);

        static IEnumerator Once(IconModelRequest r, Func<GameObject> build)
        {
            r.Done(build());
            yield break;
        }

        internal sealed class FileIcon : VendoIcon
        {
            internal FileIcon(string path, bool trueAspect) { Path = path; TrueAspect = trueAspect; }
            internal string Path { get; }
            internal bool TrueAspect { get; }
        }

        internal sealed class SpriteIcon : VendoIcon
        {
            internal SpriteIcon(Sprite sprite) { Sprite = sprite; }
            internal Sprite Sprite { get; }
        }

        internal sealed class DrawnIcon : VendoIcon
        {
            internal DrawnIcon(Func<IconModelRequest, IEnumerator> build, DrawnIconOptions options, string stamp = null)
            {
                Build = build;
                Options = options;
                Stamp = stamp;
            }
            internal Func<IconModelRequest, IEnumerator> Build { get; }
            internal DrawnIconOptions Options { get; }
            /// <summary>a package item's: what draws it now (VendoMath.Stamp). A kept picture of another stamp is drawn again</summary>
            internal string Stamp { get; }
        }
    }

    /// <summary>The camera of a drawn picture.</summary>
    public enum IconView
    {
        /// <summary>From the front left and a little above, as the game's large items. Yaw 145, pitch 12.</summary>
        ThreeQuarter,

        /// <summary>A straight side view from the item's left (-X), as the game's attachments. Yaw 90, pitch 0.</summary>
        Side,

        /// <summary><see cref="DrawnIconOptions.Yaw"/> and <see cref="DrawnIconOptions.Pitch"/> as set.</summary>
        Custom,
    }

    /// <summary>How a drawn picture is framed and lit. All are optional.</summary>
    public sealed class DrawnIconOptions
    {
        /// <summary>The camera. Default <see cref="IconView.ThreeQuarter"/>.</summary>
        public IconView View { get; set; } = IconView.ThreeQuarter;

        /// <summary>The camera's turn about the item's up axis, in degrees, for <see cref="IconView.Custom"/>.</summary>
        public float Yaw { get; set; } = 145f;

        /// <summary>The camera's tilt down toward the item, in degrees, for <see cref="IconView.Custom"/>.</summary>
        public float Pitch { get; set; } = 12f;

        /// <summary>The share of the picture's height the item fills. Default 0.83, as the game's items.</summary>
        public float Fill { get; set; } = 0.83f;

        /// <summary>The most of the picture's width the item may fill. Default 0.92.</summary>
        public float FillWidth { get; set; } = 0.92f;

        /// <summary>Where the key light comes from, in the item's space. Default from above and the front left.</summary>
        public Vector3 KeyLight { get; set; } = new Vector3(-0.35f, 0.85f, -0.4f);

        /// <summary>
        /// Gives the item a gray studio reflection, so metal does not draw black. Default true. Set false for an item
        /// with no metal, to match the game's flat look.
        /// </summary>
        public bool StudioReflection { get; set; } = true;

        /// <summary>
        /// The file the picture is kept in. A plain name is in the mod's cache folder. A full path is used as it is. Null
        /// means <c>vendo_&lt;item id&gt;.png</c>. Change the name to have every player's picture drawn again.
        /// </summary>
        public string CacheFile { get; set; }
    }

    /// <summary>TubeKit asks for a model to draw. Given to the routine of <see cref="VendoIcon.Drawn(Func{IconModelRequest, IEnumerator}, DrawnIconOptions)"/>.</summary>
    public sealed class IconModelRequest
    {
        internal IconModelRequest(VendoItem item) { Item = item; }

        /// <summary>The item whose picture is drawn.</summary>
        public VendoItem Item { get; }

        /// <summary>True after <see cref="Done"/> or <see cref="Fail"/>.</summary>
        public bool Finished { get; private set; }

        /// <summary>The model, after <see cref="Done"/>.</summary>
        public GameObject Model { get; private set; }

        /// <summary>The reason given to <see cref="Fail"/>.</summary>
        public string FailReason { get; private set; }

        /// <summary>Hands over the model. TubeKit destroys it after drawing.</summary>
        /// <param name="model">An inert copy of the item.</param>
        public void Done(GameObject model)
        {
            if (Finished) return;
            Finished = true;
            Model = model;
        }

        /// <summary>No model can be made. The VendO keeps its blank picture, and the next showing tries again.</summary>
        /// <param name="reason">Why, in one sentence.</param>
        public void Fail(string reason)
        {
            if (Finished) return;
            Finished = true;
            FailReason = reason ?? "";
        }
    }
}
