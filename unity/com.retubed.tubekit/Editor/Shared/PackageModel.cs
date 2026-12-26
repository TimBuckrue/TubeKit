// COPY of src\Items\Backend\PackageModel.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// items.json, formats 1 to 8, as plain data after the checks (docs\ITEM_PACKAGE.md). Unity-free:
// the offline test compiles it on .NET. Arrays of floats stand for vectors: 3 for a position or scale, 4 for a
// quaternion (x, y, z, w) or a color (r, g, b, a), 6 for bounds.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal sealed class PkgDoc
    {
        internal int Version;
        internal int MinReader = 1;
        internal string Producer = "";
        internal string Source = "";
        internal readonly List<PkgMaterial> Materials = new List<PkgMaterial>();
        internal readonly List<PkgMesh> Meshes = new List<PkgMesh>();
        internal readonly List<PkgSound> Sounds = new List<PkgSound>();
        internal readonly List<PkgItem> Items = new List<PkgItem>();
        /// <summary>format 2, second step: calibers and magazine fits of the mod's own</summary>
        internal readonly List<PkgDefinition> Definitions = new List<PkgDefinition>();
        /// <summary>in file order: the item's ID (or items[N]) and the reason</summary>
        internal readonly List<KeyValuePair<string, string>> Skipped = new List<KeyValuePair<string, string>>();
        /// <summary>things ignored on purpose, each with its path</summary>
        internal readonly List<string> Warnings = new List<string>();
        /// <summary>null when the package was read, else the one-sentence reason it was not (starts "items.json: ")</summary>
        internal string Error;
        /// <summary>the JSON path of the error, for the tests</summary>
        internal string ErrorPath;
        /// <summary>format 8: the skins on the game's items, in file order</summary>
        internal readonly List<PkgSkin> Skins = new List<PkgSkin>();
        /// <summary>format 8: in file order, the skin's ID (or skins[N]) and the reason</summary>
        internal readonly List<KeyValuePair<string, string>> SkippedSkins = new List<KeyValuePair<string, string>>();

        internal PkgMaterial Material(string id) { foreach (var m in Materials) if (m.Id == id) return m; return null; }
        internal PkgMesh Mesh(int id) { foreach (var m in Meshes) if (m.Id == id) return m; return null; }
        internal PkgSound Sound(string id) { foreach (var s in Sounds) if (s.Id == id) return s; return null; }
        internal PkgDefinition Definition(string id) { foreach (var d in Definitions) if (d.Id == id) return d; return null; }
    }

    internal sealed class PkgMaterial
    {
        internal string Id, Base, Normal, Packed, EmissionMap;
        internal float[] Color = { 1, 1, 1, 1 };
        internal float NormalScale = 1f, Roughness = 0.6f, Metal, Cutout;
        internal float[] Emission = { 0, 0, 0, 1 };
        internal bool TwoSided;
        internal string Blend = "opaque";
        internal float[] Tiling = { 1, 1 }, Offset = { 0, 0 };
        /// <summary>format 9: a transparent material drawn lit on the game's standard shader, not as a glow</summary>
        internal bool Lit;
        /// <summary>format 9: how much the mesh's vertex colors tint the surface, 0 to 1</summary>
        internal float VertexColors;
        /// <summary>format 9: a decal's draw order, 0 to 30, or null for a material that is not a decal</summary>
        internal int? Decal;
        /// <summary>format 9: a material of a level's particle system, on the game's particle shader, or null</summary>
        internal PkgParticleLook Particle;
        /// <summary>a file it names is missing: the reason, else null</summary>
        internal string Broken;
    }

    /// <summary>format 9: a material's particle object</summary>
    internal sealed class PkgParticleLook
    {
        internal bool FlipbookBlending;
        /// <summary>[near, far] in meters, or null: no fading near the camera</summary>
        internal float[] CameraFade;
    }

    internal sealed class PkgMesh
    {
        internal int Id, V, I, Flags;
        internal string Name = "Mesh";
        internal long Off, Len;
        internal readonly List<int[]> Sub = new List<int[]>();
        internal float[] Bounds;
        internal string Broken;
    }

    internal sealed class PkgSound
    {
        internal string Id, File;
        internal string Broken;
    }

    internal sealed class PkgItem
    {
        internal int Index;
        internal string Id, ContentId, Kind, Name;
        internal float Mass = 1f, Drag, AngularDrag = 0.05f;
        /// <summary>the file gives mass. False on a template kind: the template's mass (Mass is then 1 and unused)</summary>
        internal bool HasMass;
        internal float? RecoilMass;
        internal bool Gravity = true, Kinematic;
        internal readonly List<PkgNode> Nodes = new List<PkgNode>();
        /// <summary>null: no hand can take it</summary>
        internal PkgGrab Grab;
        internal PkgAttachment Attachment;
        internal readonly Dictionary<string, string> Sounds = new Dictionary<string, string>();
        internal readonly List<PkgToggle> Toggles = new List<PkgToggle>();
        internal PkgVendo Vendo;
        /// <summary>format 5: the item in the Hub and the Facility, or null: sandbox only</summary>
        internal PkgHub Hub;
        /// <summary>format 2: set for the kind of that name, else null</summary>
        internal PkgRound Round;
        internal PkgMagazine Magazine;
        internal PkgFirearm Firearm;
        /// <summary>format 7: set for a glove, else null</summary>
        internal PkgGloves Gloves;
        /// <summary>format 10: set for a melee weapon, else null</summary>
        internal PkgMelee Melee;
        /// <summary>format 10: set for a muzzle device, else null</summary>
        internal PkgMuzzleDevice MuzzleDevice;
        /// <summary>format 3: the hand shapes of the item's grab points, in file order</summary>
        internal readonly List<PkgHandShape> HandShapes = new List<PkgHandShape>();
    }

    // ---- format 3: hand shapes. A package holds only the author's changes: the game supplies the hand.

    internal sealed class PkgHandShape
    {
        internal const string Main = "main";
        /// <summary>a grab point of the item by its name, or of a template by its object's name or path</summary>
        internal string GrabPoint;
        /// <summary>"main", or the blend ID of the alternates it shapes</summary>
        internal string Shape = Main;
        /// <summary>null: the hand is not changed (a main shape keeps the game's, an alternate follows the main shape)</summary>
        internal PkgHand Left, Right;
        internal bool IsMain => Shape == Main;
        internal PkgHand Hand(bool left) => left ? Left : Right;
    }

    internal sealed class PkgHand
    {
        internal const string Game = "game", Rest = "rest";
        /// <summary>"game": the shape the grab point has from the game; "rest": the game's rest shape</summary>
        internal string Base = Game;
        /// <summary>a joint's TubeKit name to its change, a quaternion, in TubeKit's joint order. The wrist is not here</summary>
        internal readonly List<KeyValuePair<string, float[]>> Joints = new List<KeyValuePair<string, float[]>>();
        /// <summary>the wrist's move in the grab point's frame, 3 numbers; null when it does not move</summary>
        internal float[] WristMove;
        /// <summary>the wrist's turn in the grab point's frame, a quaternion; null when it does not turn</summary>
        internal float[] WristTurn;
        internal bool HasWrist => WristMove != null || WristTurn != null;
    }

    // ---- format 2: items made from a game item as a template. A null number means "the template's value".

    internal sealed class PkgRound
    {
        internal string Template;
        /// <summary>"template", or "own:&lt;id&gt;" for a caliber of the package's definitions</summary>
        internal string Caliber = "template";
        /// <summary>node names. Null: every node not in SpentNodes</summary>
        internal List<string> LiveNodes;
        /// <summary>node names. Null: the template's spent case</summary>
        internal List<string> SpentNodes;
        internal int? Projectiles;
        internal float? Velocity, VelocityScale, PressureScale, RecoilScale, Spread, Inaccuracy;
        /// <summary>null: the template's projectile is shared</summary>
        internal PkgProjectile Projectile;
        internal bool InLoot;
    }

    /// <summary>format 7: a glove skin. A null map or value is the template's</summary>
    internal sealed class PkgGloves
    {
        /// <summary>the game glove it is made from, by its ID as the package names it</summary>
        internal string Template;
        /// <summary>the .f45t paths of the maps; Base is always given</summary>
        internal string Base, Normal, Packed;
        /// <summary>4 numbers from 0 to 1, or null: the template's tint</summary>
        internal float[] Color;
        /// <summary>null: the template's</summary>
        internal float? NormalScale;
    }

    /// <summary>format 10: a melee weapon made from a game melee item. A null value is the template's</summary>
    internal sealed class PkgMelee
    {
        internal string Template;
        /// <summary>all or none</summary>
        internal string HideTemplate;
        /// <summary>template or nodes, or null: nodes when a node has a collider</summary>
        internal string Colliders;
        internal readonly List<PkgBlade> Blades = new List<PkgBlade>();
        internal float? BluntDamage;
        /// <summary>the node the template's grab points move to together, or null</summary>
        internal string Grip;
    }

    /// <summary>format 10: a muzzle device made from a game muzzle device. A null value is the template's</summary>
    internal sealed class PkgMuzzleDevice
    {
        internal string Template;
        /// <summary>all or none</summary>
        internal string HideTemplate;
        /// <summary>template or nodes, or null: nodes when a node has a collider</summary>
        internal string Colliders;
        /// <summary>muzzle, or rail:&lt;name&gt; (the device's mount of that object name), to a node</summary>
        internal readonly Dictionary<string, string> Points = new Dictionary<string, string>(StringComparer.Ordinal);
        internal bool? Suppressed;
        internal float? FlashSuppression, SmokeSuppression, InaccuracyMOA;
    }

    /// <summary>format 10: one of the template's blades, by its index in MeleeWeapon.blades</summary>
    internal sealed class PkgBlade
    {
        internal int Index;
        /// <summary>the node whose pose is the blade's frame, or null: the template's</summary>
        internal string Node;
        internal float? Length, Width, Sharpness;
        /// <summary>the node whose colliders are the blade's (colliders nodes only), or null</summary>
        internal string Colliders;
    }

    /// <summary>format 8: a skin on the game's own items, by item ID. Every copy of each item it names draws with it</summary>
    internal sealed class PkgSkin
    {
        internal int Index;
        internal string Id, Name;
        /// <summary>the game items by ID or full content ID, as the package names them</summary>
        internal readonly List<string> Items = new List<string>();
        internal readonly List<PkgSkinMaterial> Materials = new List<PkgSkinMaterial>();
    }

    /// <summary>format 8: one of the item's materials by the game's name, and what the skin changes on it. Null is the game's</summary>
    internal sealed class PkgSkinMaterial
    {
        internal string Material;
        /// <summary>"overlay": Base is laid over the game's base map by its alpha. "replace": Base is the base map</summary>
        internal string Mode = PackageReader.Overlay;
        internal string Base, Normal, Packed;
        internal float[] Color;
        internal float? NormalScale;
        internal bool IsOverlay => Mode == PackageReader.Overlay;
    }

    internal sealed class PkgProjectile
    {
        internal float? Mass, Diameter, Length, DamageScale, DragScale;
    }

    internal sealed class PkgMagazine
    {
        internal string Template;
        /// <summary>"template", or "own:&lt;id&gt;" for a fit of the package's definitions</summary>
        internal string Fit = "template";
        internal int? Capacity, VisibleRounds;
        /// <summary>"body", "all", "none", or "list" with HideTemplateNames. Null: body when the item has nodes that draw, else none</summary>
        internal string HideTemplate;
        internal readonly List<string> HideTemplateNames = new List<string>();
        /// <summary>the node drawn as the follower, or null for the template's</summary>
        internal string Follower;
        /// <summary>null: true when Follower is null</summary>
        internal bool? Spring;
        internal PkgStack Stack;
        /// <summary>"nodes" or "template". Null: nodes when a node has a collider</summary>
        internal string Colliders;
        internal bool InLoot;
        /// <summary>
        /// the calibers it takes, each "template" (the template's), "own:&lt;id&gt;" (a caliber of the package's
        /// definitions), or a full content ID of a game caliber. Null: the template's
        /// </summary>
        internal List<string> Calibers = null;
    }

    internal sealed class PkgStack
    {
        internal float? Spacing, Straight, CurveRadius;
        /// <summary>true when the file says "curveRadius": null, a straight stack</summary>
        internal bool Straighten;
        /// <summary>3 numbers, or null</summary>
        internal float[] PerRoundPos;
        /// <summary>a quaternion, or null</summary>
        internal float[] PerRoundRot;
        /// <summary>the top round's place in the magazine's frame, or null: the template's</summary>
        internal float[] TopPos;
        /// <summary>the top round's rotation, or null: the template's</summary>
        internal float[] TopRot;
        /// <summary>format 9: the top round is used on the template's fit too, not only on a fit of the package's own</summary>
        internal bool TopAnyFit;
        /// <summary>format 9: degrees the stack's line leans toward the top round's forward, or null: the template's line</summary>
        internal float? Lean;
        /// <summary>format 4: the steps along the stack from the top round down, in meters, or null: the game's steps</summary>
        internal float[] TopSteps;
    }

    /// <summary>format 4: a rail of the gun's own, which the template does not have</summary>
    internal sealed class PkgRail
    {
        /// <summary>the mount's object name: the node's name when the file leaves it out</summary>
        internal string Name;
        /// <summary>the node it sits on: its origin is the rail's middle, +z along the rail, +y out of it</summary>
        internal string Node;
        /// <summary>meters along the rail, 0 or more. 0 is one place</summary>
        internal float Length;
        /// <summary>the mount type, a full content ID or own:&lt;id&gt;. Default the Picatinny rail</summary>
        internal string Type;
    }

    internal sealed class PkgFirearm
    {
        internal string Template;
        internal readonly List<PkgPart> Parts = new List<PkgPart>();
        /// <summary>"all", "bound", or "list" with HideTemplateNames. Default all</summary>
        internal string HideTemplate = "all";
        internal readonly List<string> HideTemplateNames = new List<string>();
        /// <summary>"nodes" or "template". Null: nodes when a node has a collider</summary>
        internal string Colliders;
        /// <summary>a point's name (muzzle, action, mainGrip, foreGrip, stock, rail:&lt;name&gt;) to a node's name</summary>
        internal readonly Dictionary<string, string> Points = new Dictionary<string, string>();
        /// <summary>format 4: rails of the gun's own</summary>
        internal readonly List<PkgRail> Rails = new List<PkgRail>();
        internal float? SlideTravel, RecoilFactor, InaccuracyMOA;
        internal string ShotSoundFrom;
        internal bool KeepTags;
        /// <summary>the calibers its chambers take, as PkgMagazine.Calibers. Null: the template's</summary>
        internal List<string> Calibers = null;
        /// <summary>
        /// the magazine fits its wells take, each "template" (the template's), "own:&lt;id&gt;" (a fit of the package's
        /// definitions), or a full content ID of a game fit. Null: the template's
        /// </summary>
        internal List<string> Fits = null;
        /// <summary>
        /// format 8: the mount types the gun's muzzle takes, each "template" (the template's), a game mount type's ID, or
        /// its full content ID. Null: the template's. Empty: none, so no muzzle device goes on
        /// </summary>
        internal List<string> MuzzleMounts = null;
        /// <summary>format 8: the length of each thread of the gun's muzzle mount, in meters. Null: the template's, or 15.75 mm</summary>
        internal float? MuzzleThreadLength;
        /// <summary>
        /// format 8: a control's name (PackageReader.HandControls) to the hand that may work it: "both", "left", "right",
        /// or "none". A control not in it keeps the template's. Null: every control the template's
        /// </summary>
        internal Dictionary<string, string> Hands = null;
    }

    /// <summary>format 8: a node of a gun drawn or not by whether something is on a mount of the gun</summary>
    internal sealed class PkgMountCover
    {
        /// <summary>"muzzle" (the gun's muzzle mount) or "rail:&lt;name&gt;" (a mount of that object name)</summary>
        internal string Mount = "muzzle";
        /// <summary>"hide": the node hides while something is on the mount. "show": it shows only then</summary>
        internal string WhileMounted = "hide";
    }

    internal sealed class PkgPart
    {
        /// <summary>the template's object name, or null when Role is set</summary>
        internal string Part;
        /// <summary>a role name, or null when Part is set</summary>
        internal string Role;
        internal string Node;
        /// <summary>true: the template's part is first moved to the node's origin (position only), so it turns about it</summary>
        internal bool Pivot;
        /// <summary>format 8: the node's own motion in place of the template part's, or null</summary>
        internal PkgMotion Motion;
    }

    /// <summary>
    /// format 8: how a bound node moves of its own (firearm.parts[].motion): a turn in degrees about the node's own axis
    /// or a move in meters along it, at each of its role's positions (PackageReader.MotionPositions), measured from the
    /// node's own pose. A position the package leaves out is 0
    /// </summary>
    internal sealed class PkgMotion
    {
        /// <summary>"rotation" or "linear"</summary>
        internal string Type;
        /// <summary>"x", "y", or "z"</summary>
        internal string Axis;
        /// <summary>one value for each of the role's positions, in PackageReader.MotionPositions order</summary>
        internal float[] At;
    }

    internal sealed class PkgDefinition
    {
        /// <summary>"caliber", "magazineFit", or (format 6) "mountType"</summary>
        internal string Kind;
        internal string Id, Name, Template, ContentId;
    }

    internal sealed class PkgNode
    {
        internal string Name, Parent, Role;
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
        internal int? Mesh;
        internal readonly List<string> Materials = new List<string>();
        internal bool CastShadows;
        internal readonly List<PkgCollider> Colliders = new List<PkgCollider>();
        /// <summary>one of Unity's built-in meshes: sphere, cube, cylinder, quad, capsule; or null</summary>
        internal string Primitive;
        internal string ShowWhen;
        internal PkgLight Light;
        /// <summary>format 6: the node's working part, at most one of the four</summary>
        internal PkgLaser Laser;
        internal PkgReflex Reflex;
        internal PkgScope Scope;
        internal PkgMount Mount;
        /// <summary>format 8: a part of a game item the node draws in place of a mesh of its own, or null</summary>
        internal PkgGamePart GamePart;
        /// <summary>format 8: on a gun's node, the mount whose state draws the node or not, or null</summary>
        internal PkgMountCover MountCover;
    }

    /// <summary>format 8: a game item's part by reference. The game supplies its meshes and materials at run time</summary>
    internal sealed class PkgGamePart
    {
        /// <summary>the game item by ID or full content ID</summary>
        internal string Item;
        /// <summary>the path of an object in the item's prefab below its root, "" for the whole item</summary>
        internal string Part = "";
        /// <summary>its plain Unity colliders come too</summary>
        internal bool Colliders;
    }

    // ---- format 6: working parts of props and attachments, each the game's own copied from a game item

    internal sealed class PkgLaser
    {
        internal string CopyFrom = "Laser_Nstar";
        /// <summary>4 numbers, 0 or more, or null: the game laser's</summary>
        internal float[] Color;
        internal float? Range;
        internal bool On;
    }

    internal sealed class PkgReflex
    {
        internal string CopyFrom = "Reflex_MicroT2";
        internal bool? Holographic;
        internal float? Distance;
        /// <summary>a .f45t path, or null: the game sight's reticles</summary>
        internal string Reticle;
        internal float ReticleSize = 1f;
        /// <summary>colors of 4 numbers from 0 to 1, or null: the game sight's</summary>
        internal List<float[]> Colors;
        /// <summary>steps above 0, or null: the game sight's</summary>
        internal List<float> Brightness;
    }

    internal sealed class PkgScope
    {
        internal string CopyFrom = "Scope_VRZ_1_6x24mm";
        internal string Objective, Ring;
        /// <summary>[lowest, highest], or null: the game scope's</summary>
        internal float[] Zoom;
        internal float? FieldOfView, RingTurn;
        internal string Reticle;
        internal float ReticleSize = 1f;
    }

    internal sealed class PkgMount
    {
        /// <summary>a full content ID or own:&lt;id&gt;. Default the Picatinny rail</summary>
        internal string Type;
        internal float Length;
    }

    internal sealed class PkgLight
    {
        internal string Type = "spot";
        internal float[] Color = { 1, 1, 1, 1 };
        internal float Intensity = 1f, Range = 10f, SpotAngle = 30f;
        internal float? InnerAngle;
        internal bool Shadows;
    }

    internal sealed class PkgToggle
    {
        internal string Name, Button = "secondary", SoundOn, SoundOff;
        internal bool On, WhileAttached = true;
        internal float MaxPress = 0.6f;
    }

    internal sealed class PkgCollider
    {
        internal string Shape, Surface;
        internal float[] Center = { 0, 0, 0 }, Size;
        internal float Radius, Height;
        internal int Axis = 1;
        internal int? Mesh;
    }

    internal sealed class PkgGrab
    {
        internal bool Distance = true, DistanceWhileKinematic, TwoHanded, Volume = true, PullToPalm = true;
        internal readonly List<PkgGrabPoint> Points = new List<PkgGrabPoint>();
    }

    internal sealed class PkgGrabPoint
    {
        internal string Name, Node, CopyFrom, CopyPoint;
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 };
        internal string Shape = "point", Hands = "both";
        internal float EdgeLength, DistanceMultiplier = 1f;
        internal bool Slide, NearOnly;
        internal int CopiesAround;
        internal float[] CopiesAxis = { 0, 1, 0 };
    }

    internal sealed class PkgAttachment
    {
        internal string Kind = "other";
        internal readonly List<string> Mounts = new List<string>();
        internal float[] RailFootprint;
        internal bool AllowDirectGrab = true;
        internal string RailSoundsFrom;
    }

    internal sealed class PkgVendo
    {
        internal string Name, Type, Description = "", Icon;
        internal readonly List<string> Folders = new List<string>();
        internal readonly List<string> Related = new List<string>();
        /// <summary>the icon file is missing: a drawn picture is used instead</summary>
        internal bool IconMissing;
    }

    /// <summary>format 5: the item in the Hub and the Facility</summary>
    internal sealed class PkgHub
    {
        /// <summary>the price in Meat, Mustard, and Metal, each 0 to 30000. Null: the template's, field by field</summary>
        internal int? Meat, Mustard, Metal;
        /// <summary>the player level from which the VendOs list the item, 1 to 30. Null: no level unlock</summary>
        internal int? UnlockLevel;
        /// <summary>the Facility levels whose VendOs can carry the item on a chip: asset names, full content IDs, or "all"</summary>
        internal readonly List<string> ChipLevels = new List<string>();
        /// <summary>the chance, above 0 and at most 1, that a VendO of one of those levels carries it</summary>
        internal float ChipChance = 0.25f;
    }
}
