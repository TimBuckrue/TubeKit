using System.Collections.Generic;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// A laser on a node of an item, the game's own: its beam leaves the node's origin along the node's z axis, a dot
    /// sits where it meets the world, and the hand that holds the item by its first grab point switches it with the
    /// game's laser button (B or Y), as the game's lasers. The beam's look, its dot, its reach, what it stops on, and its
    /// switch sounds are copied from a game laser. In pockets, quick belt slots, and storage grids it does what the
    /// game's lasers do. The item needs a grab point: without one the laser is left out with a warning.
    /// </summary>
    public sealed class ItemLaser
    {
        /// <summary>The game laser copied, by its item ID. Default "Laser_Nstar".</summary>
        public string CopyFrom { get; set; } = "Laser_Nstar";

        /// <summary>The beam's and the dot's color. It may go above 1 for a brighter beam. Null means the game laser's.</summary>
        public Color? Color { get; set; }

        /// <summary>How far the beam reaches, in meters. Null means the game laser's.</summary>
        public float? Range { get; set; }

        /// <summary>Whether it is on when built. Default false.</summary>
        public bool On { get; set; }
    }

    /// <summary>
    /// A reflex or holographic sight, the game's own: the node draws the sight's lens (its mesh, in the node's x and y
    /// plane, with the node's z axis pointing from the eye to the target), the game's lens material draws the reticle
    /// on it, far ahead on the sight's line, and the game's sight settings menu sets its reticle, color, brightness, and
    /// zero. What the mod does not set is copied from a game sight. An item has at most one sight.
    /// </summary>
    public sealed class ItemReflexSight
    {
        /// <summary>The game sight copied, by its item ID. Default "Reflex_MicroT2".</summary>
        public string CopyFrom { get; set; } = "Reflex_MicroT2";

        /// <summary>Drawn as a holographic sight. Null means the game sight's.</summary>
        public bool? Holographic { get; set; }

        /// <summary>How far ahead the reticle is drawn, in meters. Null means the game sight's.</summary>
        public float? Distance { get; set; }

        /// <summary>
        /// The mod's own reticle picture: white where the reticle is, black or clear elsewhere, centered on the aim point.
        /// Null means the game sight's reticles.
        /// </summary>
        public Texture2D Reticle { get; set; }

        /// <summary>How wide the whole <see cref="Reticle"/> picture is seen, in degrees. Default 1.</summary>
        public float ReticleSize { get; set; } = 1f;

        /// <summary>The reticle colors the player picks from, the first one at the start. Null means the game sight's.</summary>
        public IList<Color> Colors { get; set; }

        /// <summary>The brightness steps the player picks from, each above 0. The sight starts at the middle one. Null means the game sight's.</summary>
        public IList<float> Brightness { get; set; }
    }

    /// <summary>
    /// A magnified scope, the game's own: the node draws the eyepiece lens (its mesh in the node's x and y plane, the
    /// node's z axis pointing from the eye to the target), the game's scope camera draws the magnified picture in it, and
    /// the game's eye relief and sight settings menu work on it as on the game's scopes. A zoom ring the hand twists
    /// changes the zoom between <see cref="MinZoom"/> and <see cref="MaxZoom"/>. What the mod does not set is copied from
    /// a game scope. An item has at most one sight.
    /// </summary>
    public sealed class ItemScope
    {
        /// <summary>The game scope copied, by its item ID. Default "Scope_VRZ_1_6x24mm", whose zoom ring is copied too.</summary>
        public string CopyFrom { get; set; } = "Scope_VRZ_1_6x24mm";

        /// <summary>The node that draws the front lens, or null for none.</summary>
        public string Objective { get; set; }

        /// <summary>The lowest zoom, above 0. Null means the game scope's zoom range.</summary>
        public float? MinZoom { get; set; }

        /// <summary>The highest zoom, at least <see cref="MinZoom"/>. Null means <see cref="MinZoom"/>, a fixed zoom.</summary>
        public float? MaxZoom { get; set; }

        /// <summary>
        /// The width of what is seen through it at the lowest zoom, in degrees, above 0 and below 90. Null means the game
        /// scope's eyepiece, so the picture fills the eyepiece as the game scope's does.
        /// </summary>
        public float? FieldOfView { get; set; }

        /// <summary>
        /// The node that turns about its z axis as the zoom changes, which the hand twists. A grab point copied from the
        /// game scope's zoom ring is put on it. Null means no ring: the zoom stays at its lowest unless the mod's code sets it.
        /// </summary>
        public string Ring { get; set; }

        /// <summary>The degrees the ring turns from the lowest zoom to the highest, not 0. Null means the game scope's.</summary>
        public float? RingTurn { get; set; }

        /// <summary>The mod's own reticle picture, as <see cref="ItemReflexSight.Reticle"/>. Null means the game scope's reticles.</summary>
        public Texture2D Reticle { get; set; }

        /// <summary>How wide the whole <see cref="Reticle"/> picture is seen at the lowest zoom, in degrees. Default 1.</summary>
        public float ReticleSize { get; set; } = 1f;
    }

    /// <summary>
    /// A mount on a node of an item, for other attachments: a rail that sits at the node's origin, runs along its z axis,
    /// and takes attachments on its +y side, as the game's rails. Its type is a game mount type or one of the mod's own
    /// (<see cref="ModItems.AddMountType"/>), so an adapter or a riser carries a mount of its own.
    /// </summary>
    public sealed class ItemMount
    {
        /// <summary>
        /// The mount type: a game mount type's full content ID, or <c>own:&lt;id&gt;</c> for one of the mod's own.
        /// Default the Picatinny rail.
        /// </summary>
        public string Type { get; set; } = MountTypes.Picatinny;

        /// <summary>Meters along the rail, centered on the node, 0 or more. An attachment snaps every 10 mm. 0 is one place.</summary>
        public float Length { get; set; }
    }
}
