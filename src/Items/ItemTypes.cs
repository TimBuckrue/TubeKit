using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit
{
    /// <summary>How an item is built.</summary>
    public enum ItemMode
    {
        /// <summary>A working item in the current scene: physics, grabbing, attaching. It goes with the scene.</summary>
        Live,

        /// <summary>
        /// A copy that only draws: the nodes and renderers, no physics, no colliders, no behaviour, nothing a hand or a rail
        /// reacts to, so nothing in it runs. For VendO pictures and for tools that look at an item. It goes with the scene.
        /// </summary>
        Inert,
    }

    /// <summary>The shape of a collider.</summary>
    public enum ColliderShape
    {
        /// <summary>A box: <see cref="ItemCollider.Center"/> and <see cref="ItemCollider.Size"/>.</summary>
        Box,

        /// <summary>A sphere: <see cref="ItemCollider.Center"/> and <see cref="ItemCollider.Radius"/>.</summary>
        Sphere,

        /// <summary>A capsule: center, radius, <see cref="ItemCollider.Height"/>, and <see cref="ItemCollider.Axis"/>.</summary>
        Capsule,

        /// <summary>A convex mesh: <see cref="ItemCollider.Mesh"/>. Needs a readable mesh.</summary>
        ConvexMesh,
    }

    /// <summary>One drawn part of an item.</summary>
    public sealed class ItemVisual
    {
        /// <summary>The part's name in the hierarchy.</summary>
        public string Name { get; set; } = "Model";

        /// <summary>The mesh the part draws, such as one from <see cref="ModItems.PrimitiveMesh"/>.</summary>
        public Mesh Mesh { get; set; }

        /// <summary>One material per submesh. See <see cref="ModItems.GameMaterial(MaterialDescription)"/> for materials that draw as the game's.</summary>
        public Material[] Materials { get; set; } = new Material[0];

        /// <summary>The part's place in the item's space.</summary>
        public Vector3 Position { get; set; }

        /// <summary>The part's turn in the item's space.</summary>
        public Quaternion Rotation { get; set; } = Quaternion.identity;

        /// <summary>The part's scale.</summary>
        public Vector3 Scale { get; set; } = Vector3.one;

        /// <summary>Whether the part casts shadows. Default false, as the game's small items.</summary>
        public bool CastShadows { get; set; }
    }

    /// <summary>
    /// One named node of an item's tree: a child of another node or of the item's root, at a local transform, with an
    /// optional mesh, colliders, and role. Node names are kept from the source model, so later kinds can bind parts by
    /// name.
    /// </summary>
    public sealed class ItemNode
    {
        /// <summary>format 8: a part of a game item drawn under the node, from an item package's gamePart, or null</summary>
        internal Backend.GamePartRef GamePart;

        /// <summary>The node's name, unique in the item. Required.</summary>
        public string Name { get; set; } = "Node";

        /// <summary>The name of the node it hangs on. Null means the item's root. The parent comes earlier in the list or later: order does not matter, loops are refused.</summary>
        public string Parent { get; set; }

        /// <summary>The place in the parent's space.</summary>
        public Vector3 Position { get; set; }

        /// <summary>The turn in the parent's space.</summary>
        public Quaternion Rotation { get; set; } = Quaternion.identity;

        /// <summary>The scale. No component may be 0.</summary>
        public Vector3 Scale { get; set; } = Vector3.one;

        /// <summary>The mesh it draws, or null for a node that only places things.</summary>
        public Mesh Mesh { get; set; }

        /// <summary>One material per submesh of <see cref="Mesh"/>.</summary>
        public Material[] Materials { get; set; } = new Material[0];

        /// <summary>Whether its mesh casts shadows. Default false, as the game's small items.</summary>
        public bool CastShadows { get; set; }

        /// <summary>Colliders in the node's space.</summary>
        public IList<ItemCollider> Colliders { get; set; } = new List<ItemCollider>();

        /// <summary>
        /// The point the node stands for, one of <see cref="ItemRoles"/>, or null. At most one node of an item has each
        /// role.
        /// </summary>
        public string Role { get; set; }

        /// <summary>A light on the node, shining along its z axis, or null. Live items only: an inert copy has no light.</summary>
        public ItemLight Light { get; set; }

        /// <summary>
        /// The name of one of the item's <see cref="ItemSpec.Toggles"/>: the node, with everything under it and its light, is
        /// shown only while that toggle is on, as a light's lens glow and beam. Null means always shown.
        /// </summary>
        public string ShowWhen { get; set; }

        /// <summary>A laser on the node, shining along its z axis, or null. Live items only. See <see cref="ItemLaser"/>.</summary>
        public ItemLaser Laser { get; set; }

        /// <summary>A reflex or holographic sight whose lens the node draws, or null. Live items only. See <see cref="ItemReflexSight"/>.</summary>
        public ItemReflexSight ReflexSight { get; set; }

        /// <summary>A magnified scope whose eyepiece the node draws, or null. Live items only. See <see cref="ItemScope"/>.</summary>
        public ItemScope Scope { get; set; }

        /// <summary>A mount for other attachments on the node, or null. Live items only. See <see cref="ItemMount"/>.</summary>
        public ItemMount Mount { get; set; }
    }

    /// <summary>A light on a node of an item: the game's own lights (Unity's, in the game's pipeline).</summary>
    public sealed class ItemLight
    {
        /// <summary><see cref="LightType.Spot"/> (the default) or <see cref="LightType.Point"/>.</summary>
        public LightType Type { get; set; } = LightType.Spot;

        /// <summary>The color. It may go above 1 for a strong light.</summary>
        public Color Color { get; set; } = Color.white;

        /// <summary>The brightness. Default 1.</summary>
        public float Intensity { get; set; } = 1f;

        /// <summary>How far it reaches, in meters. Default 10.</summary>
        public float Range { get; set; } = 10f;

        /// <summary>A spot's full cone angle in degrees. Default 30.</summary>
        public float SpotAngle { get; set; } = 30f;

        /// <summary>A spot's inner angle, where it starts to fade, in degrees. Null means 0.6 of <see cref="SpotAngle"/>.</summary>
        public float? InnerSpotAngle { get; set; }

        /// <summary>Casts shadows. Default false: the game's pipeline draws no shadows of small lights.</summary>
        public bool Shadows { get; set; }
    }

    /// <summary>
    /// A switch of the item that a hand holding it flips with a button, as a flashlight's: a press shorter than
    /// <see cref="MaxPressSeconds"/> flips it when the button is let go. It counts the hand that holds the item by its own
    /// grab, mounted or not, never a hand holding only the gun it is on. Nodes with <see cref="ItemNode.ShowWhen"/> follow it.
    /// </summary>
    public sealed class ItemToggle
    {
        /// <summary>The toggle's name, unique in the item, such as "Light".</summary>
        public string Name { get; set; } = "Light";

        /// <summary>The button. Default <see cref="ItemButton.Secondary"/> (B or Y), as the game's lasers.</summary>
        public ItemButton Button { get; set; } = ItemButton.Secondary;

        /// <summary>Whether it starts on. Default false.</summary>
        public bool On { get; set; }

        /// <summary>It can be flipped while the item is mounted. Default true.</summary>
        public bool WhileAttached { get; set; } = true;

        /// <summary>A press held longer than this, in seconds, does not flip it. Default 0.6, as the first game's lights.</summary>
        public float MaxPressSeconds { get; set; } = 0.6f;

        /// <summary>Played when it turns on, or null.</summary>
        public AudioClip SoundOn { get; set; }

        /// <summary>Played when it turns off, or null.</summary>
        public AudioClip SoundOff { get; set; }
    }

    /// <summary>The roles a node of an item can have: the points the game's systems use.</summary>
    public static class ItemRoles
    {
        /// <summary>The point that sits on a rail or other mount: y out of the mount, z along it. For an attachment, it replaces <see cref="AttachmentSpec.Point"/>.</summary>
        public const string AttachPoint = "attachPoint";

        /// <summary>The box colliders of this node are the trigger that finds a mount. For an attachment, it replaces <see cref="AttachmentSpec.MountTrigger"/>.</summary>
        public const string MountTrigger = "mountTrigger";

        /// <summary>Where shots and muzzle effects leave. Kept on the item for later kinds. TubeKit uses it for nothing.</summary>
        public const string Muzzle = "muzzle";

        /// <summary>Where a magazine sits. Kept on the item for later kinds. TubeKit uses it for nothing.</summary>
        public const string MagazinePoint = "magazine";

        /// <summary>Where cases leave. Kept on the item for later kinds. TubeKit uses it for nothing.</summary>
        public const string EjectionPoint = "ejection";
    }

    /// <summary>The sound names an item plays by itself, as keys of <see cref="ItemSpec.Sounds"/>.</summary>
    public static class ItemSounds
    {
        /// <summary>Played when the item snaps onto a mount.</summary>
        public const string Attach = "attach";

        /// <summary>Played when the item comes off a mount.</summary>
        public const string Detach = "detach";

        /// <summary>Played when the item hits something faster than 1 m/s, louder up to 6 m/s.</summary>
        public const string Impact = "impact";
    }

    /// <summary>One collider of an item, in the space of the item or of the node it is on.</summary>
    public sealed class ItemCollider
    {
        /// <summary>The collider's shape. Default <see cref="ColliderShape.Box"/>.</summary>
        public ColliderShape Shape { get; set; } = ColliderShape.Box;

        /// <summary>The collider's center, in the space of its node or the item.</summary>
        public Vector3 Center { get; set; }

        /// <summary>A box's size.</summary>
        public Vector3 Size { get; set; } = new Vector3(0.1f, 0.1f, 0.1f);

        /// <summary>A sphere's or capsule's radius.</summary>
        public float Radius { get; set; } = 0.05f;

        /// <summary>A capsule's height.</summary>
        public float Height { get; set; } = 0.2f;

        /// <summary>A capsule's axis: 0 x, 1 y, 2 z.</summary>
        public int Axis { get; set; } = 1;

        /// <summary>A convex mesh's mesh, readable.</summary>
        public Mesh Mesh { get; set; }

        /// <summary>
        /// The game surface bullets meet, by its ID, such as "ArmorSteel500_9_5mm" or "WoodSpruce_48mm". Null means the
        /// game's default. The surface sets the hit sound, the decal, and how far a bullet goes through.
        /// </summary>
        public string Surface { get; set; }
    }

    /// <summary>Which hand may use a grab point.</summary>
    public enum HandSide
    {
        /// <summary>Either hand.</summary>
        Both,

        /// <summary>The left hand only.</summary>
        Left,

        /// <summary>The right hand only.</summary>
        Right,
    }

    /// <summary>The shape of a grab point.</summary>
    public enum GrabShape
    {
        /// <summary>The hand holds it at one point.</summary>
        Point,

        /// <summary>The hand holds it anywhere along a line on the grab point's z axis, <see cref="GrabPointSpec.EdgeLength"/> long.</summary>
        Edge,
    }

    /// <summary>
    /// A place to hold the item. Its hold is copied from a grab point of a game item, so the hand closes on it as it does
    /// on that item.
    /// </summary>
    public sealed class GrabPointSpec
    {
        /// <summary>The grab point's name in the hierarchy.</summary>
        public string Name { get; set; } = "Grip";

        /// <summary>The name of the <see cref="ItemNode"/> it hangs on. Null means the item's root.</summary>
        public string Node { get; set; }

        /// <summary>Where it is, in the space of its node (the item's space when <see cref="Node"/> is null).</summary>
        public Vector3 Position { get; set; }

        /// <summary>How it is turned, in the space of its node.</summary>
        public Quaternion Rotation { get; set; } = Quaternion.identity;

        /// <summary>The game item whose grab point is copied, by its ID, such as "Laser_Nstar" or "LootItem_JuiceGlass". Required.</summary>
        public string CopyFrom { get; set; }

        /// <summary>The name of the grab point of that item, such as "_MainGrip". Null means its first one.</summary>
        public string CopyGrabPoint { get; set; }

        /// <summary>The shape. Default <see cref="GrabShape.Point"/>.</summary>
        public GrabShape Shape { get; set; } = GrabShape.Point;

        /// <summary>An edge's length in meters.</summary>
        public float EdgeLength { get; set; }

        /// <summary>For an edge: the hand may slide along it and is held where it took it.</summary>
        public bool Slide { get; set; }

        /// <summary>Which hand may use it.</summary>
        public HandSide Hands { get; set; } = HandSide.Both;

        /// <summary>
        /// Weighs the grab point against the item's others when a hand closes: below 1 wins from further away. Default 1.
        /// </summary>
        public float DistanceMultiplier { get; set; } = 1f;

        /// <summary>Not offered to a distance grab.</summary>
        public bool NearOnly { get; set; }

        /// <summary>More copies turned about <see cref="CopiesAxis"/> through the item's origin, evenly spaced. 0 means none.</summary>
        public int CopiesAround { get; set; }

        /// <summary>The axis of the copies, in the item's space. Default up.</summary>
        public Vector3 CopiesAxis { get; set; } = Vector3.up;

        /// <summary>the copied grab point keeps its shape (a scope's zoom ring): Shape, EdgeLength, and Slide are not applied</summary>
        internal bool KeepShape { get; set; }
    }

    /// <summary>The kind of attachment, as the game's rules for attachments see it.</summary>
    public enum AttachmentKind
    {
        /// <summary>A laser or light. Its grab points are off for a direct grab while mounted, unless allowed.</summary>
        LaserLight,

        /// <summary>A sight.</summary>
        Optic,

        /// <summary>A foregrip.</summary>
        Grip,

        /// <summary>A muzzle device.</summary>
        Muzzle,

        /// <summary>Anything else.</summary>
        Other,
    }

    /// <summary>Makes the item an attachment that fits the game's rails or other mounts.</summary>
    public sealed class AttachmentSpec
    {
        /// <summary>The kind. Default <see cref="AttachmentKind.Other"/>.</summary>
        public AttachmentKind Kind { get; set; } = AttachmentKind.Other;

        /// <summary>
        /// The mounts it fits, by the game's mount type ID, or <c>own:&lt;id&gt;</c> for a mount type of the mod's own
        /// (<see cref="ModItems.AddMountType"/>). Default the Picatinny rail, <c>extref://footlong.base/1913Rail</c>. A mount
        /// type that is not in the game's content, or not one of the mod's, is left out with one warning.
        /// </summary>
        public IList<string> Mounts { get; set; } = new List<string> { MountTypes.Picatinny };

        /// <summary>
        /// The point that sits on the rail, in the item's space, its y axis out of the rail and z along it. Default the
        /// origin. A node with the role <see cref="ItemRoles.AttachPoint"/> replaces it.
        /// </summary>
        public Vector3 Point { get; set; }

        /// <summary>The turn of that point. Default none, for an item that sits above its origin.</summary>
        public Quaternion PointRotation { get; set; } = Quaternion.identity;

        /// <summary>The footprint along the rail (z of the attach point), as (from, to) in meters. Null means the item's drawn length, through 0.</summary>
        public Vector2? RailFootprint { get; set; }

        /// <summary>
        /// The trigger that finds a mount, a box in the item's space. A node with the role
        /// <see cref="ItemRoles.MountTrigger"/> replaces it. Null and no such node means one around the colliders' bottom.
        /// </summary>
        public Bounds? MountTrigger { get; set; }

        /// <summary>Its grab points stay usable while mounted, as a light's. Default true.</summary>
        public bool AllowDirectGrab { get; set; } = true;

        /// <summary>
        /// A game item whose rail sounds the item uses, such as "Laser_Nstar". Null means silent while sliding on a rail.
        /// </summary>
        public string RailSoundsFrom { get; set; }
    }

    /// <summary>The game's mount type IDs.</summary>
    public static class MountTypes
    {
        /// <summary>The Picatinny (1913) rail.</summary>
        public const string Picatinny = "extref://footlong.base/1913Rail";
    }

    /// <summary>Makes the item grabbable.</summary>
    public sealed class GrabSpec
    {
        /// <summary>A distance grab can take it. Default true.</summary>
        public bool DistanceGrab { get; set; } = true;

        /// <summary>A distance grab can take it while it is kinematic (fixed in place).</summary>
        public bool DistanceGrabWhileKinematic { get; set; }

        /// <summary>Two hands may hold it at once.</summary>
        public bool TwoHanded { get; set; }

        /// <summary>
        /// Adds a trigger around the colliders on the layer hands look for. Needed when the colliders are on a layer the
        /// hands do not see. Default true.
        /// </summary>
        public bool GrabVolume { get; set; } = true;

        /// <summary>
        /// A distance grab with no grab point brings the item into the palm, instead of holding it where it was. Default
        /// true.
        /// </summary>
        public bool PullToPalm { get; set; } = true;

        /// <summary>Places to hold it. Empty means the hand holds it wherever it took it.</summary>
        public IList<GrabPointSpec> GrabPoints { get; set; } = new List<GrabPointSpec>();
    }

    /// <summary>An item to build: its parts, physics, grabbing, and attaching. Pass it to <see cref="ModItems.Build(ItemSpec, Vector3, Quaternion, ItemMode)"/>.</summary>
    public sealed class ItemSpec
    {
        /// <summary>The item's name in the hierarchy.</summary>
        public string Name { get; set; } = "Item";

        /// <summary>
        /// The item's tree of named nodes: parts with meshes, colliders, and points with roles. An item package's items
        /// are described this way. For a simple item, <see cref="Visuals"/> and <see cref="Colliders"/> are enough.
        /// </summary>
        public IList<ItemNode> Nodes { get; set; } = new List<ItemNode>();

        /// <summary>Drawn parts directly under the item's root, a short form of <see cref="Nodes"/>.</summary>
        public IList<ItemVisual> Visuals { get; set; } = new List<ItemVisual>();

        /// <summary>
        /// A model to copy instead of, or besides, <see cref="Visuals"/>, such as a prefab from the mod's bundle. Its
        /// renderers and colliders are kept. Null means none.
        /// </summary>
        public GameObject Model { get; set; }

        /// <summary>Colliders on the item's root, in the item's space. Colliders of nodes are in <see cref="ItemNode.Colliders"/>.</summary>
        public IList<ItemCollider> Colliders { get; set; } = new List<ItemCollider>();

        /// <summary>The mass in kilograms. Default 1.</summary>
        public float MassKg { get; set; } = 1f;

        /// <summary>The mass a gun feels when the item is mounted on it, in kilograms. Null means <see cref="MassKg"/>.</summary>
        public float? RecoilMassKg { get; set; }

        /// <summary>Linear drag. Default 0.</summary>
        public float Drag { get; set; }

        /// <summary>Angular drag. Default 0.05.</summary>
        public float AngularDrag { get; set; } = 0.05f;

        /// <summary>Falls under gravity. Default true.</summary>
        public bool UseGravity { get; set; } = true;

        /// <summary>Fixed in place until a hand takes it. Default false.</summary>
        public bool Kinematic { get; set; }

        /// <summary>Grabbing. Null means it cannot be grabbed.</summary>
        public GrabSpec Grab { get; set; } = new GrabSpec();

        /// <summary>an item package's hand shapes (format 3), or null: the game's hands</summary>
        internal List<Backend.PkgHandShape> HandShapes { get; set; }

        /// <summary>Attaching. Null means it is not an attachment.</summary>
        public AttachmentSpec Attachment { get; set; }

        /// <summary>
        /// Named clips. The item plays <see cref="ItemSounds.Attach"/>, <see cref="ItemSounds.Detach"/>, and
        /// <see cref="ItemSounds.Impact"/> by itself, through Unity's audio, outside the game's mixer. Other names are the
        /// mod's own, to play with <see cref="ModItems.PlayAt"/>.
        /// </summary>
        public IDictionary<string, AudioClip> Sounds { get; set; } = new Dictionary<string, AudioClip>();

        /// <summary>How the item's own sounds play. Null means the defaults.</summary>
        public SoundOptions SoundOptions { get; set; }

        /// <summary>The item's switches, flipped by a button while held. See <see cref="ItemToggle"/>.</summary>
        public IList<ItemToggle> Toggles { get; set; } = new List<ItemToggle>();

        /// <summary>Runs after the item is built, before it is switched on (for an inert copy too). Add the mod's own components here.</summary>
        public Action<BuiltItem> OnBuilt { get; set; }
    }

    /// <summary>The buttons a held item can read.</summary>
    public enum ItemButton
    {
        /// <summary>The upper face button (B or Y).</summary>
        Secondary,

        /// <summary>The lower face button (A or X).</summary>
        Primary,

        /// <summary>The trigger.</summary>
        Trigger,
    }

    /// <summary>An item TubeKit built. Its <see cref="Root"/> is a normal GameObject.</summary>
    public sealed class BuiltItem
    {
        internal BuiltItem(GameObject root, ItemMode mode, ItemSpec spec)
        {
            Root = root;
            Mode = mode;
            Spec = spec;
        }

        /// <summary>The item's object.</summary>
        public GameObject Root { get; }

        /// <summary>Live or inert.</summary>
        public ItemMode Mode { get; }

        /// <summary>What it was built from.</summary>
        public ItemSpec Spec { get; }

        /// <summary>
        /// The item's rigidbody now, or null. The game takes it away while the item is mounted and makes it again after:
        /// never keep it.
        /// </summary>
        public Rigidbody Body => Root != null ? Root.GetComponent<Rigidbody>() : null;

        internal Backend.ItemState State { get; set; }

        bool Alive => Root != null && State != null;

        /// <summary>True while a hand holds it, directly or on a held gun. False for an inert copy.</summary>
        public bool IsHeld => Alive && State.IsHeld;

        /// <summary>
        /// The hand that holds it by its own grab: one of its own grab points, or, with none, the item itself. Null when no
        /// hand does, or when a hand holds only the gun it is mounted on.
        /// </summary>
        public HandSide? HeldBy => Alive ? State.HeldBy : null;

        /// <summary>True while it is mounted on a gun or other mount.</summary>
        public bool IsAttached => Alive && State.IsAttached;

        /// <summary>True while the hand in <see cref="HeldBy"/> presses the button. False when no hand holds it.</summary>
        /// <param name="button">The button.</param>
        /// <returns>True while the button is held down.</returns>
        public bool IsPressed(ItemButton button) => Alive && State.Button(button, false);

        /// <summary>True in the frame the hand in <see cref="HeldBy"/> released the button. Read it in <c>Update</c>.</summary>
        /// <param name="button">The button.</param>
        /// <returns>True in the frame the button came up.</returns>
        public bool WasReleased(ItemButton button) => Alive && State.Button(button, true);

        /// <summary>The transform of the node with this name, or null.</summary>
        /// <param name="name">The node's name, as in <see cref="ItemNode.Name"/>, or a visual's name.</param>
        /// <returns>The node's transform, or null.</returns>
        public Transform Node(string name) => Alive ? State.Node(name) : null;

        /// <summary>The transform of the node with this role, one of <see cref="ItemRoles"/>, or null.</summary>
        /// <param name="role">The role.</param>
        /// <returns>The node's transform, or null when no node has that role.</returns>
        public Transform Point(string role) => Alive ? State.Point(role) : null;

        /// <summary>Whether the toggle of this name is on. False for an unknown name.</summary>
        /// <param name="toggle">The toggle's name, as in <see cref="ItemToggle.Name"/>.</param>
        /// <returns>True while the toggle is on.</returns>
        public bool IsOn(string toggle) => Alive && State.IsOn(toggle);

        /// <summary>
        /// Turns a toggle on or off from code, with its nodes, lights, and sound, and raises <see cref="Toggled"/> when it
        /// changed. Returns false for an unknown name.
        /// </summary>
        /// <param name="toggle">The toggle's name.</param>
        /// <param name="on">On or off.</param>
        /// <returns>True when the toggle exists, changed or not.</returns>
        public bool SetToggle(string toggle, bool on) => Alive && State.SetToggle(toggle, on, true);

        /// <summary>Raised on the main thread when a toggle changed, by a hand or by <see cref="SetToggle"/>, with its name and state.</summary>
        public event Action<BuiltItem, string, bool> Toggled;

        internal void RaiseToggled(string toggle, bool on) => Toggled?.Invoke(this, toggle, on);

        /// <summary>Raised on the main thread when the item snapped onto a mount, with the mount's object.</summary>
        public event Action<BuiltItem, GameObject> Attached;

        /// <summary>Raised on the main thread when the item came off a mount.</summary>
        public event Action<BuiltItem> Detached;

        internal void RaiseAttached(GameObject mount) => Attached?.Invoke(this, mount);
        internal void RaiseDetached() => Detached?.Invoke(this);

        /// <summary>True while a laser of the item (<see cref="ItemNode.Laser"/>) is on. False when it has none.</summary>
        public bool IsLaserOn => Alive && Backend.AttachmentParts.LaserOn(State);

        /// <summary>
        /// Turns every laser of the item on or off from code, as the player's button does, without its sound. Returns false
        /// when the item has no laser.
        /// </summary>
        /// <param name="on">On or off.</param>
        /// <returns>True when the item has a laser.</returns>
        public bool SetLaser(bool on) => Alive && Backend.AttachmentParts.SetLaser(State, on);

        /// <summary>The scope's zoom now (<see cref="ItemNode.Scope"/>), or null when the item has no scope.</summary>
        public float? Zoom => Alive ? Backend.AttachmentParts.Zoom(State) : null;

        /// <summary>
        /// Sets the scope's zoom from code, kept within its range, and turns its ring to match. Returns false when the item
        /// has no scope.
        /// </summary>
        /// <param name="zoom">The magnification.</param>
        /// <returns>True when the item has a scope.</returns>
        public bool SetZoom(float zoom) => Alive && Backend.AttachmentParts.SetZoom(State, zoom);

        /// <summary>Takes it off any mount, lets go of it from any hand, and destroys it. Safe to call twice.</summary>
        public void Destroy()
        {
            if (Root == null) return;
            if (State != null) State.Destroy(Root);
            else UnityEngine.Object.Destroy(Root);
        }
    }

    /// <summary>
    /// A game item's prefab, loaded through the game's content system to copy from (grab points, sounds, sizes). It is
    /// never spawned. Released when the scene goes.
    /// </summary>
    public sealed class GameItemTemplate
    {
        internal GameItemTemplate(string itemId, Feature status)
        {
            ItemId = itemId;
            Status = status;
        }

        /// <summary>The game item's ID.</summary>
        public string ItemId { get; }

        /// <summary>Waiting while it loads, available when loaded, unavailable with the reason.</summary>
        public Feature Status { get; }

        internal Backend.TemplateEntry Entry { get; set; }

        /// <summary>The prefab, once loaded, until its scene goes. Read only. Never change it: the game's own items share it.</summary>
        public GameObject Prefab => Entry != null && !Entry.Released ? Entry.Prefab : null;

        /// <summary>Waits until the prefab is loaded or failed, at most <paramref name="seconds"/> real seconds.</summary>
        /// <param name="seconds">The longest wait.</param>
        public IEnumerator Wait(float seconds = 30f)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Status.State == FeatureState.Waiting && Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }
    }

    /// <summary>How a sound plays. All are optional.</summary>
    public sealed class SoundOptions
    {
        /// <summary>Volume, 0 to 1. Default 1.</summary>
        public float Volume { get; set; } = 1f;

        /// <summary>Pitch. Default 1.</summary>
        public float Pitch { get; set; } = 1f;

        /// <summary>Full volume up to this distance, in meters. Default 1.</summary>
        public float MinDistance { get; set; } = 1f;

        /// <summary>Silent beyond this distance, in meters. Default 50.</summary>
        public float MaxDistance { get; set; } = 50f;

        /// <summary>Starts late by the distance to the player over the speed of sound, as far sounds do.</summary>
        public bool SpeedOfSoundDelay { get; set; }
    }
}
