// The root of an item prefab. Everything under it is the item: each child GameObject is a node of the item package
// (docs\ITEM_PACKAGE.md), with its mesh, materials, colliders, light, and role. These components hold data only. The
// exporter (Editor\Export) reads them and writes the package, and the game never sees them.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    public enum ItemKind
    {
        [Tooltip("An object to pick up, carry, and throw.")]
        Prop = 0,
        [Tooltip("An object that goes on a mount, such as a Picatinny rail.")]
        Attachment = 1,
    }

    public enum VendoType { Auto = 0, Firearm, Magazine, Round, Attachment, Explosive, Melee, Tool, Misc }

    public enum AttachmentKind { Other = 0, LaserLight, Optic, Grip, Muzzle }

    [Serializable]
    public sealed class AttachmentSettings
    {
        [Tooltip("What the attachment is. The game sorts attachments by it.")]
        public AttachmentKind kind = AttachmentKind.Other;

        [Tooltip("The mount types it fits: content IDs, or own:<ID> for the profile's Mount Types. Empty means the Picatinny rail.")]
        public List<string> mounts = new List<string>();

        [Tooltip("On: the length it takes on the rail is its drawn length. Off: set it below.")]
        public bool autoRailFootprint = true;

        [Tooltip("Where it starts on the rail, in meters along the attach point's z axis.")]
        public float railFrom = -0.02f;

        [Tooltip("Where it ends on the rail, in meters along the attach point's z axis.")]
        public float railTo = 0.02f;

        [Tooltip("Its grab points stay usable while it is mounted.")]
        public bool allowDirectGrab = true;

        [Tooltip("A game item whose rail clicks it uses, such as Laser_Nstar. Empty for none.")]
        public string railSoundsFrom = "";
    }

    [Serializable]
    public sealed class VendoSettings
    {
        [Tooltip("Off: the VendO does not list the item. The mod's own code can still build it.")]
        public bool listed = true;

        [Tooltip("The name the VendO shows. Empty means the item's name.")]
        public string name = "";

        [Tooltip("Auto: Attachment for an attachment, else Misc.")]
        public VendoType type = VendoType.Auto;

        [Tooltip("Where the VendO lists it. Tried in order, and the first folder that exists is used. Each is game:<folder ID>, item:<game item ID>, own:<mod folder ID>, or path:<names>. Empty means Tools and Toys.")]
        public List<string> folders = new List<string>();

        [Tooltip("Items the VendO shows beside this one: item IDs of this mod, or full content IDs.")]
        public List<string> related = new List<string>();

        [TextArea(2, 5)]
        public string description = "";

        [Tooltip("A 1024 x 512 PNG in the VendO's form, drawn 1.5 times narrower than true. Empty: TubeKit draws the picture from the item in the game.")]
        public Texture2D icon;
    }

    /// <summary>The campaign's Facility levels, for a chip in their VendOs.</summary>
    [Flags]
    public enum ChipLevel
    {
        [InspectorName("Upper Reach")] UpperReach = 1,
        [InspectorName("Infected Reach")] InfectedReach = 2,
        Offices = 4,
        Warehouses = 8,
        Habs = 16,
        Stilts = 32,
    }

    [Serializable]
    public sealed class HubSettings
    {
        [Tooltip("On: the item is sold in the Hub and the Facility. It needs the VendO part, a price for a prop or an attachment, and TubeKit's [Saves] ModItemsInVault on in the player's game.")]
        public bool inHubAndFacility;

        [Tooltip("The Meat it costs, 0 to 30000. Off: the template's, or 0 for a prop or an attachment.")]
        public OptionalInt meat = OptionalInt.Unset(0);

        [Tooltip("The Mustard it costs, 0 to 30000. Off: the template's, or 0 for a prop or an attachment.")]
        public OptionalInt mustard = OptionalInt.Unset(0);

        [Tooltip("The Metal it costs, 0 to 30000. Off: the template's, or 0 for a prop or an attachment.")]
        public OptionalInt metal = OptionalInt.Unset(0);

        [Tooltip("On: the player level below unlocks it in every VendO that charges.")]
        public bool unlockByLevel = true;

        [Tooltip("1 to 30. 1 is from the start.")]
        [Range(1, 30)] public int unlockLevel = 2;

        [Tooltip("The Facility levels whose VendOs can carry it on a chip. None: no chip.")]
        public ChipLevel chipLevels;

        [Tooltip("The chance that one VendO of those levels carries it.")]
        [Range(0.01f, 1f)] public float chipChance = 0.25f;
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Item")]
    public sealed class TubeKitItem : MonoBehaviour
    {
        [Tooltip("Letters, digits, and underscores. Unique in the mod. Keep it between releases: saves and other mods name the item by it.")]
        public string id = "";

        [Tooltip("The item's name in the game.")]
        public string displayName = "";

        public ItemKind kind = ItemKind.Prop;

        [Tooltip("Only to keep the content ID of an earlier release. Empty: extref://<the mod's content module>/Item/<id>.")]
        public string contentId = "";

        [Tooltip("Kilograms.")]
        [Min(0.0001f)] public float mass = 1f;

        [Tooltip("On: a gun feels the mass below when the item is mounted, not its real mass.")]
        public bool overrideRecoilMass;

        [Min(0.0001f)] public float recoilMass = 1f;

        [Min(0f)] public float drag;

        [Min(0f)] public float angularDrag = 0.05f;

        public bool gravity = true;

        [Tooltip("On: physics does not move it.")]
        public bool kinematic;

        [Tooltip("Off: no hand can take the item.")]
        public bool grabbable = true;

        [Tooltip("A distance grab can take it.")]
        public bool distanceGrab = true;

        public bool distanceGrabWhileKinematic;

        public bool twoHanded;

        [Tooltip("A trigger box around the item lets hands hover it.")]
        public bool hoverVolume = true;

        [Tooltip("A distance grab with no grab point brings the nearest point into the palm.")]
        public bool pullToPalm = true;

        [Tooltip("The surface of every collider that has no TubeKit Surface of its own, such as MildSteel_10mm. Empty: the game's default.")]
        public string defaultSurface = "";

        [Tooltip("Played when the item goes on a mount.")]
        public AudioClip attachSound;

        [Tooltip("Played when the item comes off a mount.")]
        public AudioClip detachSound;

        [Tooltip("Played when the item hits something, in place of the game's. Empty: the item sounds as its template, or as the game item its grab point copies.")]
        public AudioClip impactSound;

        public AttachmentSettings attachment = new AttachmentSettings();

        public VendoSettings vendo = new VendoSettings();

        [Tooltip("The item in the Hub and the Facility: its price, unlock level, and chip.")]
        public HubSettings hub = new HubSettings();

        // Set by the importer for items that came from a converted package. See TubeKitImportRecord.
        [HideInInspector] public TubeKitImportRecord importedFrom;
    }
}
