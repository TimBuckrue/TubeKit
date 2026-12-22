// Format 6: GameObject > TubeKit > Rail Laser, Reflex Sight, and Scope. Each is a complete rail attachment made of
// Unity's own shapes that passes every check: an attach point, a mount sensor, a grab point that copies Laser_Nstar's
// hold, and the working part on its node, the beam or the lens with its z axis along the attach point's. The scope
// sits on a high mount, as TubeKit's attachments test needs on the game's M4A1.
//
// The lenses are Quads, which face -z: seen from the eye, with +z from the eye to the target. In the game the lens
// takes the copied sight's own lens material, so the lens material here is only for the editor.
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static partial class Starters
    {
        [MenuItem("GameObject/TubeKit/Rail Laser", false, 13)]
        static void LaserMenu(MenuCommand c) { FromMenu(StarterKind.RailLaser, c); }

        [MenuItem("GameObject/TubeKit/Reflex Sight", false, 14)]
        static void ReflexMenu(MenuCommand c) { FromMenu(StarterKind.ReflexSight, c); }

        [MenuItem("GameObject/TubeKit/Scope", false, 15)]
        static void ScopeMenu(MenuCommand c) { FromMenu(StarterKind.Scope, c); }

        [MenuItem("TubeKit/Create/Rail Laser", false, 83)]
        static void LaserMenu2() { FromMenu(StarterKind.RailLaser, null); }

        [MenuItem("TubeKit/Create/Reflex Sight", false, 84)]
        static void ReflexMenu2() { FromMenu(StarterKind.ReflexSight, null); }

        [MenuItem("TubeKit/Create/Scope", false, 85)]
        static void ScopeMenu2() { FromMenu(StarterKind.Scope, null); }

        /// <summary>
        /// The Scope starter's line of sight over the rail, in meters: a high mount. Lower, the front sight of a carbine
        /// such as the game's M4A1 stands in the middle of the picture.
        /// </summary>
        internal const float ScopeLine = 0.075f;

        /// <summary>A rail attachment with a laser, a reflex sight, or a scope: always from shapes.</summary>
        internal static bool IsPartKind(StarterKind kind) => kind == StarterKind.RailLaser || kind == StarterKind.ReflexSight || kind == StarterKind.Scope;

        /// <summary>The item has a laser, a sight, a scope, or a mount, which need TubeKit's package format 6.</summary>
        static bool HasParts(GameObject root) =>
            root != null && (root.GetComponentInChildren<TubeKitLaser>(true) != null || root.GetComponentInChildren<TubeKitReflexSight>(true) != null
                             || root.GetComponentInChildren<TubeKitScope>(true) != null || root.GetComponentInChildren<TubeKitMount>(true) != null);

        static void PartShapes(StarterKind kind, GameObject root, TubeKitItem item, string folder, string baseName)
        {
            var alongZ = Quaternion.Euler(90f, 0f, 0f);
            switch (kind)
            {
                case StarterKind.RailLaser:
                {
                    var body = Mat(folder, baseName + " Body", new Color(0.12f, 0.12f, 0.13f), 1f, 0.45f, Color.black);
                    var emitter = Mat(folder, baseName + " Emitter", new Color(1f, 0.1f, 0.1f), 0f, 0.1f, new Color(1f, 0.1f, 0.1f) * 2f);
                    Shape(root, "Body", PrimitiveType.Cube, body, new Vector3(0f, 0.011f, 0f), Quaternion.identity, new Vector3(0.025f, 0.022f, 0.05f), true);
                    Shape(root, "Emitter", PrimitiveType.Cylinder, emitter, new Vector3(0f, 0.011f, 0.0255f), alongZ, new Vector3(0.008f, 0.001f, 0.008f), false);
                    Point(root, "Laser", new Vector3(0f, 0.011f, 0.027f)).AddComponent<TubeKitLaser>();
                    Point(root, "RailPoint", Vector3.zero).AddComponent<TubeKitAttachPoint>();
                    Sensor(root, new Vector3(0f, 0.002f, 0f), new Vector3(0.02f, 0.008f, 0.04f));
                    Grip(root, new Vector3(0f, 0.011f, 0f), Parts.RailDonorPoint);
                    item.mass = 0.07f;
                    item.defaultSurface = Parts.Steel;
                    item.attachment.kind = AttachmentKind.LaserLight;
                    item.attachment.autoRailFootprint = false;
                    item.attachment.railFrom = -0.025f;
                    item.attachment.railTo = 0.025f;
                    break;
                }
                case StarterKind.ReflexSight:
                {
                    var body = Mat(folder, baseName + " Body", new Color(0.12f, 0.12f, 0.13f), 1f, 0.45f, Color.black);
                    var glass = Mat(folder, baseName + " Lens", new Color(0.55f, 0.75f, 0.8f), 0f, 0.05f, Color.black);
                    Shape(root, "Base", PrimitiveType.Cube, body, new Vector3(0f, 0.004f, 0f), Quaternion.identity, new Vector3(0.022f, 0.008f, 0.035f), true);
                    var hood = Point(root, "Hood", new Vector3(0f, 0f, 0.008f));
                    Shape(hood, "Left", PrimitiveType.Cube, body, new Vector3(-0.0115f, 0.0185f, 0f), Quaternion.identity, new Vector3(0.003f, 0.021f, 0.01f), false);
                    Shape(hood, "Right", PrimitiveType.Cube, body, new Vector3(0.0115f, 0.0185f, 0f), Quaternion.identity, new Vector3(0.003f, 0.021f, 0.01f), false);
                    Shape(hood, "Top", PrimitiveType.Cube, body, new Vector3(0f, 0.0295f, 0f), Quaternion.identity, new Vector3(0.026f, 0.003f, 0.01f), false);
                    var lens = Shape(root, "Lens", PrimitiveType.Quad, glass, new Vector3(0f, 0.018f, 0.008f), Quaternion.identity, new Vector3(0.02f, 0.02f, 1f), false);
                    lens.AddComponent<TubeKitReflexSight>();
                    Point(root, "RailPoint", Vector3.zero).AddComponent<TubeKitAttachPoint>();
                    Sensor(root, new Vector3(0f, 0.002f, 0f), new Vector3(0.02f, 0.008f, 0.03f));
                    Grip(root, new Vector3(0f, 0.008f, 0f), Parts.RailDonorPoint);
                    item.mass = 0.1f;
                    item.defaultSurface = Parts.Steel;
                    item.attachment.kind = AttachmentKind.Optic;
                    item.attachment.autoRailFootprint = false;
                    item.attachment.railFrom = -0.02f;
                    item.attachment.railTo = 0.02f;
                    break;
                }
                default:
                {
                    var body = Mat(folder, baseName + " Body", new Color(0.1f, 0.1f, 0.11f), 0.8f, 0.4f, Color.black);
                    var glass = Mat(folder, baseName + " Lens", new Color(0.4f, 0.55f, 0.65f), 0f, 0.05f, Color.black);
                    // a high mount: the base holds the tube's line ScopeLine over the rail, clear of a carbine's front sight
                    float y = ScopeLine;
                    Shape(root, "Base", PrimitiveType.Cube, body, new Vector3(0f, (y - 0.015f) / 2f, 0f), Quaternion.identity, new Vector3(0.022f, y - 0.015f, 0.05f), true);
                    Shape(root, "Tube", PrimitiveType.Cylinder, body, new Vector3(0f, y, 0f), alongZ, new Vector3(0.03f, 0.075f, 0.03f), true);
                    var eyepiece = Shape(root, "Eyepiece", PrimitiveType.Quad, glass, new Vector3(0f, y, -0.0755f), Quaternion.identity, new Vector3(0.026f, 0.026f, 1f), false);
                    var objective = Shape(root, "Objective", PrimitiveType.Quad, glass, new Vector3(0f, y, 0.0755f), Quaternion.identity, new Vector3(0.026f, 0.026f, 1f), false);
                    // the ring turns about its own z: an empty node along the tube, the band a child turned to lie along it
                    var ring = Point(root, "Ring", new Vector3(0f, y, -0.05f));
                    Shape(ring, "Band", PrimitiveType.Cylinder, body, Vector3.zero, alongZ, new Vector3(0.034f, 0.008f, 0.034f), false);
                    var scope = eyepiece.AddComponent<TubeKitScope>();
                    scope.objective = objective;
                    scope.ring = ring;
                    scope.zoom = new OptionalRange(1f, 6f);
                    Point(root, "RailPoint", Vector3.zero).AddComponent<TubeKitAttachPoint>();
                    Sensor(root, new Vector3(0f, 0.002f, 0f), new Vector3(0.02f, 0.008f, 0.05f));
                    Grip(root, new Vector3(0f, y, 0f), Parts.RailDonorPoint);
                    item.mass = 0.4f;
                    item.defaultSurface = Parts.Steel;
                    item.attachment.kind = AttachmentKind.Optic;
                    item.attachment.autoRailFootprint = false;
                    item.attachment.railFrom = -0.025f;
                    item.attachment.railTo = 0.025f;
                    break;
                }
            }
        }
    }
}
