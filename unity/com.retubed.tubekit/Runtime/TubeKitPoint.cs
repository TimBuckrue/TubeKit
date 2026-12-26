// A named point of the item. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// The point's meaning. On a gun (TubeKit Firearm on the root), Muzzle, Action, Main Grip, Fore Grip, Stock, Rail, and Well
    /// move the template's point of that meaning to this node, and Well Entry sets the well's path. Magazine and Ejection, and Muzzle on any other item, are
    /// kept in the package for later kinds and used for nothing.
    /// </summary>
    public enum PointRole
    {
        [Tooltip("On a gun: the muzzle and its mount, +z along the bore.")]
        Muzzle = 0,
        [Tooltip("Kept for later kinds. Used for nothing.")]
        Magazine = 1,
        [Tooltip("Kept for later kinds. Used for nothing.")]
        Ejection = 2,
        [Tooltip("A gun's chamber. The slide or bolt, the barrel, and the magazine well move with it.")]
        Action = 3,
        [Tooltip("A gun's main grab point, or a melee weapon's grip: its grab points move together to this node.")]
        MainGrip = 4,
        [Tooltip("A gun's fore grab point. Hold 1 moves the template's fore grip, Hold 2 and on add holds of its kind.")]
        ForeGrip = 5,
        [Tooltip("A gun's stock point.")]
        Stock = 6,
        [Tooltip("A gun's rail: the template's attachment mount of the name below, or with Own Rail a rail of the gun's own.")]
        Rail = 7,
        [Tooltip("A gun's magazine well: where the magazine's root sits when it is in, turned as this node.")]
        Well = 8,
        [Tooltip("Where the magazine's root is as it starts into the well: it slides from here to the Well point, so the line between them is the well's path and its length.")]
        WellEntry = 9,
    }

    /// <summary>
    /// A named point: its GameObject's position and axes are the point. A gun's point moves the template's point of that
    /// meaning here. A node may hold several, one per meaning.
    /// </summary>
    [AddComponentMenu("TubeKit/TubeKit Point")]
    public sealed class TubeKitPoint : MonoBehaviour
    {
        [Tooltip("What the point is. Action, Main Grip, Fore Grip, Stock, Rail, Well, and Well Entry are a gun's.")]
        public PointRole role = PointRole.Muzzle;

        [Tooltip("For Rail: the template's attachment mount, by its object name. With Own Rail: the new rail's name, empty for the GameObject's name.")]
        public string railName = "";

        [Tooltip("For Rail: on, a rail of the gun's own here, which the template does not have: its middle at this point, along z, attachments on its +y side. Off: the template's mount of Rail Name moves here.")]
        public bool ownRail;

        [Tooltip("For Own Rail: meters along z, centered on the point. 0 is one place.")]
        [Min(0f)] public float railLength = 0.04f;

        [Tooltip("For Own Rail: the mount type, a full content ID, or own:<ID> for one of the profile's Mount Types. Empty: the Picatinny rail.")]
        public string mountType = "";

        [Tooltip("For Fore Grip: 1 is the template's fore grip. 2 to 9 are extra holds of its kind, each the support hand can take.")]
        [Range(1, 9)] public int hold = 1;
    }
}
