using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>What an item of an item package is. More kinds come in later format versions.</summary>
    public enum ItemKind
    {
        /// <summary>An object to pick up, throw, and shoot: parts, colliders, grab points, and sounds.</summary>
        Prop,

        /// <summary>A prop that also fits the game's rails or other mounts.</summary>
        Attachment,

        /// <summary>
        /// A gun made from a game gun of the same action, its template: the package's model bound to the template's parts,
        /// which keep their action, fire control, recoil, and sounds. The template must be a self-loading gun. Needs
        /// <see cref="ItemFeatures.Firearms"/>.
        /// </summary>
        FirearmFromTemplate,

        /// <summary>
        /// A round made from a game round, its template: a new load of the template's caliber, or of a caliber of the
        /// package's own, drawn with the package's model. Needs <see cref="ItemFeatures.Rounds"/>.
        /// </summary>
        Round,

        /// <summary>
        /// A magazine made from a game magazine, its template: the template's fit (or one of the package's own), another
        /// look, capacity, and stack. Needs <see cref="ItemFeatures.Magazines"/>.
        /// </summary>
        Magazine,

        /// <summary>
        /// A glove skin made from a game glove, its template: the game's hand mesh drawn with the package's own maps on
        /// both hands, worn from the wrist menu's glove slots. Item package format 7. Needs <see cref="ItemFeatures.Gloves"/>.
        /// </summary>
        Gloves,

        /// <summary>
        /// A melee weapon made from a game melee item, its template: a knife, a club, a tool, or brass knuckles that keeps
        /// the template's swing, cut, stab, throw, and sounds, drawn with the package's model, its blades where the package
        /// puts them. Item package format 10. Needs <see cref="ItemFeatures.Melee"/>.
        /// </summary>
        Melee,

        /// <summary>
        /// A muzzle device made from a game muzzle device, its template: a flash hider, a brake, a suppressor, or a rail
        /// adapter that threads on and suppresses as the template does, drawn with the package's model, its muzzle and
        /// rails where the package puts them, with rails of its own. Item package format 10. Needs
        /// <see cref="ItemFeatures.MuzzleDevices"/>.
        /// </summary>
        MuzzleDevice,
    }

    /// <summary>How a material blends with what is behind it.</summary>
    public enum MaterialBlend
    {
        /// <summary>A solid surface on the game's standard shader. The default.</summary>
        Opaque,

        /// <summary>An unlit glow that lets the view through by its alpha, such as a lens or a light cone.</summary>
        Transparent,

        /// <summary>An unlit glow that adds its light to what is behind it, such as a lit bulb.</summary>
        Additive,

        /// <summary>
        /// A see-through surface lit like a solid one, such as glass, a visor, or a sticker: the base map's alpha times the
        /// color's alpha is how much of it shows. Item package format 9.
        /// </summary>
        LitTransparent,
    }

    /// <summary>
    /// A material as data: textures and values in the first game's terms or the game's, which TubeKit turns into a
    /// material on the game's own standard shader. The converter writes the same record into an item package, so a
    /// converter and a mod make the same material from it.
    /// </summary>
    public sealed class MaterialDescription
    {
        /// <summary>The material's name.</summary>
        public string Name { get; set; } = "Material";

        /// <summary>The color map, or null for white.</summary>
        public Texture2D BaseMap { get; set; }

        /// <summary>The tint. Default white.</summary>
        public Color Color { get; set; } = Color.white;

        /// <summary>The normal map in the game's layout (y in RGB, x in alpha), or null for flat.</summary>
        public Texture2D NormalMap { get; set; }

        /// <summary>The strength of the normal map. Default 1.</summary>
        public float NormalScale { get; set; } = 1f;

        /// <summary>The packed map: occlusion in red, roughness in green, metal in blue. Null means <see cref="Roughness"/> and <see cref="Metal"/>.</summary>
        public Texture2D PackedMap { get; set; }

        /// <summary>Roughness when there is no packed map, 0 to 1. Default 0.6.</summary>
        public float Roughness { get; set; } = 0.6f;

        /// <summary>Metal when there is no packed map, 0 to 1. Default 0.</summary>
        public float Metal { get; set; }

        /// <summary>The emission map, or null.</summary>
        public Texture2D EmissionMap { get; set; }

        /// <summary>The emission color. Black means none.</summary>
        public Color Emission { get; set; } = Color.black;

        /// <summary>Pixels with alpha below this are cut out. 0 means opaque. Leaves and grass use about 0.5.</summary>
        public float Cutout { get; set; }

        /// <summary>Drawn from both sides, as leaves.</summary>
        public bool TwoSided { get; set; }

        /// <summary>
        /// Opaque (the default), an unlit glow (<see cref="MaterialBlend.Transparent"/> or <see cref="MaterialBlend.Additive"/>),
        /// or <see cref="MaterialBlend.LitTransparent"/>. A glow uses <see cref="Color"/> and <see cref="BaseMap"/> only. A lit
        /// transparent material uses every map but the emission, and ignores <see cref="Cutout"/>.
        /// </summary>
        public MaterialBlend Blend { get; set; } = MaterialBlend.Opaque;

        /// <summary>
        /// How much the mesh's vertex colors tint the surface, from 0 (not at all, the default) to 1. Used by opaque,
        /// cut-out, and lit transparent materials. Item package format 9.
        /// </summary>
        public float VertexColors { get; set; }

        /// <summary>format 9: a decal's draw order, 0 to 30, or null for a material that is not a decal (transparent blends only)</summary>
        internal int? DecalOrder { get; set; }

        /// <summary>format 9: a material of a level's particle system, on the game's particle shader, or null</summary>
        internal Backend.PkgParticleLook Particle { get; set; }

        /// <summary>How often the textures repeat across the surface. Default (1, 1).</summary>
        public Vector2 Tiling { get; set; } = Vector2.one;

        /// <summary>How far the textures are shifted, in texture widths. Default (0, 0).</summary>
        public Vector2 Offset { get; set; }
    }

    /// <summary>One item of an item package, as read from its file.</summary>
    public sealed class PackageItem
    {
        internal PackageItem(string id, ItemKind kind, string name) { Id = id; Kind = kind; Name = name; }

        /// <summary>The item's ID in the package.</summary>
        public string Id { get; }

        /// <summary>
        /// The item's content ID, which never changes between releases: the package's <c>contentId</c>, else
        /// <c>extref://&lt;ContentModule&gt;/Item/&lt;Id&gt;</c>. The VendO lists the item under it.
        /// </summary>
        public string ContentId { get; internal set; }

        /// <summary>What it is.</summary>
        public ItemKind Kind { get; }

        /// <summary>Its name, for the VendO.</summary>
        public string Name { get; }

        /// <summary>The VendO part of its description: type, folders, text, and picture. Null when it is not for the VendO.</summary>
        public VendoItemDefinition Vendo { get; internal set; }

        /// <summary>
        /// The game item this item is made from, as the package names it (such as "G17Gen3"), for a round, a magazine, a
        /// gun made from a template, or a glove. Null for a prop or an attachment.
        /// </summary>
        public string TemplateId { get; internal set; }

        /// <summary>What the package says of a round, as it was read. Null for an item of another kind.</summary>
        public PackageRound Round => Data != null && Data.Round != null ? round ?? (round = new PackageRound(Data.Round)) : null;

        /// <summary>What the package says of a magazine, as it was read. Null for an item of another kind.</summary>
        public PackageMagazine Magazine => Data != null && Data.Magazine != null ? magazine ?? (magazine = new PackageMagazine(Data.Magazine)) : null;

        /// <summary>What the package says of a gun made from a template, as it was read. Null for an item of another kind.</summary>
        public PackageFirearm Firearm => Data != null && Data.Firearm != null ? firearm ?? (firearm = new PackageFirearm(Data.Firearm)) : null;

        /// <summary>What the package says of a glove, as it was read. Null for an item of another kind.</summary>
        public PackageGloves Gloves => Data != null && Data.Gloves != null ? gloves ?? (gloves = new PackageGloves(Data.Gloves)) : null;

        /// <summary>What the package says of a melee weapon, as it was read. Null for an item of another kind.</summary>
        public PackageMelee Melee => Data != null && Data.Melee != null ? melee ?? (melee = new PackageMelee(Data.Melee)) : null;

        /// <summary>What the package says of a muzzle device, as it was read. Null for an item of another kind.</summary>
        public PackageMuzzleDevice MuzzleDevice => Data != null && Data.MuzzleDevice != null ? device ?? (device = new PackageMuzzleDevice(Data.MuzzleDevice)) : null;

        PackageRound round;
        PackageMagazine magazine;
        PackageFirearm firearm;
        PackageGloves gloves;
        PackageMelee melee;
        PackageMuzzleDevice device;

        internal PackageState Package;
        internal PkgItem Data;
        /// <summary>why the last Spec() returned null</summary>
        internal string Why;

        /// <summary>
        /// The item as an <see cref="ItemSpec"/>, with its meshes, materials, and sounds made from the package's files.
        /// Made on the first call in each scene, on the main thread, and kept until the scene goes: later calls in the
        /// same scene return the same spec. Null with one warning when a file is missing or damaged, or when the game's
        /// standard shader is not loaded. Change the spec before building to add the mod's own behavior in
        /// <see cref="ItemSpec.OnBuilt"/>. For a round, a magazine, or a gun, the spec holds the package's model only: build
        /// those with <see cref="ModItems.Build(PackageItem, Vector3, Quaternion)"/>.
        /// </summary>
        /// <returns>The spec, or null.</returns>
        public ItemSpec Spec()
        {
            if (Package == null || Data == null) return null;
            return Safe.Run(Package.Mod.Log, "making the spec of item " + Id, () => Packages.Spec(this), null);
        }

        /// <summary>
        /// The hand shapes the package gives the item's grab points, as they were read (docs\ITEM_PACKAGE.md, "Hand
        /// shapes"), for an item of any kind. Empty when the package gives none: the game's hands hold it. A shape whose
        /// grab point the item does not have was dropped with a warning when the package was read.
        /// </summary>
        public IReadOnlyList<PackageHandShape> HandShapes
        {
            get
            {
                if (handShapes == null)
                {
                    var list = new List<PackageHandShape>();
                    if (Data != null) foreach (var s in Data.HandShapes) list.Add(new PackageHandShape(s));
                    handShapes = list.ToArray();
                }
                return handShapes;
            }
        }

        PackageHandShape[] handShapes;
    }

    /// <summary>
    /// A round's values as its package gives them (docs\ITEM_PACKAGE.md, "A round"). A value the package leaves out is
    /// null: the template's holds. Read only.
    /// </summary>
    public sealed class PackageRound
    {
        internal PackageRound(PkgRound r)
        {
            Caliber = string.IsNullOrEmpty(r.Caliber) ? "template" : r.Caliber;
            Velocity = r.Velocity;
            VelocityScale = r.VelocityScale;
            Projectiles = r.Projectiles;
        }

        /// <summary>The caliber as written: <c>template</c> (also when left out), or <c>own:&lt;id&gt;</c> for one of the package's definitions.</summary>
        public string Caliber { get; }

        /// <summary>The base muzzle velocity in meters a second, or null.</summary>
        public float? Velocity { get; }

        /// <summary>The factor on the template's velocity, or null.</summary>
        public float? VelocityScale { get; }

        /// <summary>Projectiles per shot, 0 for a blank, or null.</summary>
        public int? Projectiles { get; }
    }

    /// <summary>
    /// A magazine's values as its package gives them (docs\ITEM_PACKAGE.md, "A magazine"). A value the package leaves out
    /// is null or empty: the template's holds. Read only.
    /// </summary>
    public sealed class PackageMagazine
    {
        internal PackageMagazine(PkgMagazine m)
        {
            Fit = string.IsNullOrEmpty(m.Fit) ? "template" : m.Fit;
            Capacity = m.Capacity;
            Calibers = m.Calibers != null ? m.Calibers.ToArray() : new string[0];
        }

        /// <summary>The magazine fit as written: <c>template</c> (also when left out), or <c>own:&lt;id&gt;</c> for one of the package's definitions.</summary>
        public string Fit { get; }

        /// <summary>The rounds it holds, or null.</summary>
        public int? Capacity { get; }

        /// <summary>The calibers it takes as written (<c>template</c>, <c>own:&lt;id&gt;</c>, or a game caliber's ID). Empty: the template's.</summary>
        public IReadOnlyList<string> Calibers { get; }
    }

    /// <summary>
    /// A gun's values as its package gives them (docs\ITEM_PACKAGE.md, "A gun on a template"). A list the package leaves
    /// out is empty: the template's holds. Read only.
    /// </summary>
    public sealed class PackageFirearm
    {
        internal PackageFirearm(PkgFirearm f)
        {
            Calibers = f.Calibers != null ? f.Calibers.ToArray() : new string[0];
            Fits = f.Fits != null ? f.Fits.ToArray() : new string[0];
        }

        /// <summary>The calibers its chamber takes as written (<c>template</c>, <c>own:&lt;id&gt;</c>, or a game caliber's ID). Empty: the template's.</summary>
        public IReadOnlyList<string> Calibers { get; }

        /// <summary>The magazine fits its well takes as written (<c>template</c>, <c>own:&lt;id&gt;</c>, or a game fit's ID). Empty: the template's.</summary>
        public IReadOnlyList<string> Fits { get; }
    }

    /// <summary>
    /// A glove's skin as its package gives it (docs\ITEM_PACKAGE.md, "Gloves"). A map or value the package leaves out is
    /// null: the template's holds. Read only.
    /// </summary>
    public sealed class PackageGloves
    {
        internal PackageGloves(PkgGloves g)
        {
            Template = g.Template;
            BaseMap = g.Base;
            NormalMap = g.Normal;
            PackedMap = g.Packed;
            Color = g.Color != null ? new Color(g.Color[0], g.Color[1], g.Color[2], g.Color[3]) : (Color?)null;
            NormalScale = g.NormalScale;
        }

        /// <summary>The game glove it is made from, as the package names it, such as "Gloves_Tactical_1".</summary>
        public string Template { get; }

        /// <summary>The color map's path in the package. Never null.</summary>
        public string BaseMap { get; }

        /// <summary>The normal map's path in the package, or null.</summary>
        public string NormalMap { get; }

        /// <summary>The packed map's path in the package (occlusion, roughness, metal), or null.</summary>
        public string PackedMap { get; }

        /// <summary>The tint, or null.</summary>
        public Color? Color { get; }

        /// <summary>The normal map's strength, or null.</summary>
        public float? NormalScale { get; }
    }

    /// <summary>
    /// A melee weapon as its package gives it (docs\ITEM_PACKAGE.md, "A melee weapon"). A value the package leaves out is
    /// null: the template's holds. Read only.
    /// </summary>
    public sealed class PackageMelee
    {
        internal PackageMelee(PkgMelee m)
        {
            Template = m.Template;
            BluntDamage = m.BluntDamage;
            Blades = m.Blades.ConvertAll(b => b.Index).AsReadOnly();
        }

        /// <summary>The game melee item it is made from, as the package names it, such as "KitchenKnife".</summary>
        public string Template { get; }

        /// <summary>The blunt damage multiplier, or null.</summary>
        public float? BluntDamage { get; }

        /// <summary>The indexes of the template's blades the package changes, in its order.</summary>
        public IList<int> Blades { get; }
    }

    /// <summary>
    /// A muzzle device as its package gives it (docs\ITEM_PACKAGE.md, "A muzzle device"). A value the package leaves out
    /// is null: the template's holds. Read only.
    /// </summary>
    public sealed class PackageMuzzleDevice
    {
        internal PackageMuzzleDevice(PkgMuzzleDevice m)
        {
            Template = m.Template;
            Suppressed = m.Suppressed;
            FlashSuppression = m.FlashSuppression;
            SmokeSuppression = m.SmokeSuppression;
            InaccuracyMOA = m.InaccuracyMOA;
        }

        /// <summary>The game muzzle device it is made from, as the package names it, such as "MuzzleDevice_A2FlashHider".</summary>
        public string Template { get; }

        /// <summary>Whether it is a suppressor, or null.</summary>
        public bool? Suppressed { get; }

        /// <summary>How much of the flash it takes away, from 0 to 1, or null.</summary>
        public float? FlashSuppression { get; }

        /// <summary>How much of the smoke it takes away, from 0 to 1, or null.</summary>
        public float? SmokeSuppression { get; }

        /// <summary>The inaccuracy it adds, in MOA, or null.</summary>
        public float? InaccuracyMOA { get; }
    }

    /// <summary>
    /// A skin on the game's own items as its package gives it (docs\ITEM_PACKAGE.md, "Skins"). Every copy of each item it
    /// names draws with it, unless the player chose another on the Skins page of the wrist menu.
    /// </summary>
    public sealed class PackageSkin
    {
        readonly Dictionary<string, string> leftOut = new Dictionary<string, string>();

        internal PackageSkin(string id, string name, IList<string> items, IList<string> materials)
        {
            Id = id;
            Name = name;
            Items = new List<string>(items).ToArray();
            Materials = new List<string>(materials).ToArray();
        }

        /// <summary>The skin's ID in the package.</summary>
        public string Id { get; }

        /// <summary>The name the player sees on the Skins page.</summary>
        public string Name { get; }

        /// <summary>The game items it is for, as the package names them.</summary>
        public IReadOnlyList<string> Items { get; }

        /// <summary>The game's names of the materials it changes, in the package's order.</summary>
        public IReadOnlyList<string> Materials { get; }

        /// <summary>
        /// The items it is left out on, each with the reason, such as an item this game does not have or a material the
        /// item does not have. The key is the item as the package names it. An item is checked when the game's content
        /// is up, and against its materials when its first copy spawns.
        /// </summary>
        public IReadOnlyDictionary<string, string> LeftOut
        {
            get { lock (leftOut) return new Dictionary<string, string>(leftOut); }
        }

        internal void SetLeftOut(string item, string why)
        {
            lock (leftOut) leftOut[item] = why;
        }
    }

    /// <summary>
    /// A folder of items described as data: <c>items.json</c> in TubeKit's item package format, and the meshes,
    /// textures, and sounds it names, in TubeKit's converted formats. A converter writes it, and a mod lists and builds
    /// its items with a few lines. See docs\ITEM_PACKAGE.md.
    /// </summary>
    public sealed class ItemPackage
    {
        internal ItemPackage(string folder, Feature status)
        {
            Folder = folder;
            Status = status;
        }

        /// <summary>The package's folder.</summary>
        public string Folder { get; }

        /// <summary>Available when <c>items.json</c> was read and is of a format this TubeKit reads. Otherwise the reason.</summary>
        public Feature Status { get; }

        internal PackageState State;
        internal readonly List<PackageItem> ItemList = new List<PackageItem>();
        internal readonly Dictionary<string, string> SkippedMap = new Dictionary<string, string>();
        internal readonly List<PackageSkin> SkinList = new List<PackageSkin>();
        internal readonly Dictionary<string, string> SkippedSkinMap = new Dictionary<string, string>();

        /// <summary>The skins on the game's items it gives (format 8), in the file's order. Empty when the package was not read.</summary>
        public IReadOnlyList<PackageSkin> Skins => SkinList.ToArray();

        /// <summary>
        /// The skins it leaves out, each with the reason, such as a missing texture. The key is the skin's ID, or
        /// <c>skins[N]</c> when it has no usable ID.
        /// </summary>
        public IReadOnlyDictionary<string, string> SkippedSkins => new Dictionary<string, string>(SkippedSkinMap);

        /// <summary>The format version of the file, or 0 when it was not read.</summary>
        public int FormatVersion { get; internal set; }

        /// <summary>The items this TubeKit can build, in the file's order. Empty when the package was not read.</summary>
        public IReadOnlyList<PackageItem> Items => ItemList.ToArray();

        /// <summary>
        /// The items it cannot build, each with the reason, such as a kind of a newer format or a mistake in the item. The
        /// key is the item's ID, or <c>items[N]</c> when it has no usable ID.
        /// </summary>
        public IReadOnlyDictionary<string, string> Skipped => new Dictionary<string, string>(SkippedMap);

        /// <summary>The item with this ID, or null.</summary>
        /// <param name="id">The item's ID in the package.</param>
        /// <returns>The item, or null when the package has none of that ID or skipped it.</returns>
        public PackageItem Item(string id)
        {
            foreach (var i in Items) if (i.Id == id) return i;
            return null;
        }
    }
}
