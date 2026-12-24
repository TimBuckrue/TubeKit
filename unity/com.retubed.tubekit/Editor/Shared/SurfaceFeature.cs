// COPY of src\Levels\Features\Surface\SurfaceFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "surface": decals, and later terrain. This is its part shared by every reader (LevelFeature.cs).
// TubeKit for Unity's part is Editor\Levels\Features\SurfaceFeature.Editor.cs, the Python validator's is
// python\tubekit_py\levelfeatures\surface.py.
//
// A decal has no field of its own in levels.json: it is an ordinary mesh node whose material is lit transparent with a
// decal draw order (item package format 9's lit and decal), lifted a few millimeters off the surface it lies on. TubeKit
// for Unity makes such a node from a URP Decal Projector, its mesh clipped from the level's meshes inside the projector's
// box. So the game builds a decal as it builds any mesh, the feature has no game part, and a level with decals keeps
// minReader 1: an older TubeKit draws the decal as an unlit glow, in the order of other transparent surfaces.

namespace TubeKit.Backend
{
    internal sealed partial class SurfaceFeature : LevelFeature
    {
        internal override string Name => "surface";
        internal override int Order => 500;

        /// <summary>the most decals one level may have, each made from a Decal Projector</summary>
        internal const int MaxDecals = 512;
        /// <summary>the most triangles one decal may have</summary>
        internal const int MaxDecalTriangles = 20000;

        internal override void Budget(LvlLevel l, LevelBudget b)
        {
            long tris = 0;
            foreach (var n in l.Nodes)
            {
                var d = n.Parts.Get<DecalPart>();
                if (d != null) tris += d.Triangles;
            }
            if (tris > 0) b.Add(LevelBudget.Kind.Triangles, tris, "decals");
        }
    }

    /// <summary>a node made from a Decal Projector, as TubeKit for Unity made it (it is not read from levels.json)</summary>
    internal sealed class DecalPart
    {
        internal int Triangles { get; set; }
    }
}
