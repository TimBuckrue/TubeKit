// The suite "levels-skinned": a skinned mesh in a level is drawn in the pose the editor had it in. The level "Test Bent
// Strip" comes from the package skinned\ beside the DLL, which TubeKit for Unity's batch method
// TubeKit.Unity.DevTests.LevelFixtures.SkinnedLevel exports (unity\DevProject\Assets\TubeKitTests\Editor\LevelFixtures.cs):
// the probe's two-bone strip at (-0.5, 1.5, 3), scale 2, bent 70 degrees up at its middle (world x 0.5), orange, with a
// Mesh Collider of its own mesh, and nothing behind it but the sky. The suite checks:
//   - the strip is a plain mesh in the game (a Mesh Renderer, no Skinned Mesh Renderer) with its Mesh Collider
//   - the collider's highest vertex is the bent tip, where the editor's pose puts it (0.692, 2.494, 3)
//   - a ray at the bent half hits the strip, a ray where a straight strip would be hits nothing
//   - a picture from in front: orange on the straight half and on the bent half, the sky where a straight strip would
//     be (levels-skinned_strip), and one from the side (levels-skinned_side)
//   - leaving takes it all away
//
// Without the package folder the suite says which command makes it and stops.
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-skinned
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage SkinnedItems;
        internal LevelPackage SkinnedFile;
        internal LevelHandle Skinned;

        // the fixture's numbers (LevelFixtures.SkinnedLevel)
        static readonly Vector3 StripOrigin = new Vector3(-0.5f, 1.5f, 3f);
        const float StripScale = 2f, StripBend = 70f;
        static readonly Color FixtureSky = new Color(0.45f, 0.62f, 0.85f);

        /// <summary>a point of the strip's straight pose given in its own space (x 0 to 1), as the editor bent it, in the world</summary>
        static Vector3 StripPoint(float x, float y)
        {
            Vector2 p = new Vector2(x, y);
            if (x > 0.5f)
            {
                float a = StripBend * Mathf.Deg2Rad;
                var r = new Vector2(x - 0.5f, y);
                p = new Vector2(0.5f + r.x * Mathf.Cos(a) - r.y * Mathf.Sin(a), r.x * Mathf.Sin(a) + r.y * Mathf.Cos(a));
            }
            return StripOrigin + new Vector3(p.x, p.y, 0f) * StripScale;
        }

        void AddFeatureSuites_Skinned()
        {
            if (!Mod.SelfTest.Requested) return;
            if (Directory.Exists(Mod.Paths.InPlugin("skinned")))
            {
                SkinnedItems = Mod.Items.LoadPackage("skinned");
                SkinnedFile = Mod.Levels.AddPackage(SkinnedItems);
                Skinned = SkinnedFile.Level("BentStrip");
            }
            Mod.SelfTest.Suite("levels-skinned", SkinnedSuite, new SelfTestOptions { TimeLimitSeconds = 1200f });
        }

        /// <summary>the root of a level built from a package: TubeKit names it after the level</summary>
        static GameObject LevelRoot(LevelHandle h)
        {
            foreach (var go in Probe.Named(h.Definition.Name))
                if (go.transform.parent == null && go.activeInHierarchy) return go;
            return null;
        }

        /// <summary>enters a package level, true when it was built</summary>
        IEnumerator EnterPackage(SelfTestRun run, LevelHandle h, Action<bool> done)
        {
            yield return run.LoadLevel(h.ContentId);
            yield return Until(() => h.IsBuilt || h.FailReason != null, 60f);
            yield return run.WaitGame(1.5f);
            done(run.Check($"{h.Definition.Name} was built", h.IsBuilt && h.FailReason == null, h.FailReason ?? ""));
        }

        IEnumerator SkinnedSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the package skinned is beside the DLL", Skinned != null,
                           "make it with Unity: -executeMethod TubeKit.Unity.DevTests.LevelFixtures.SkinnedLevel (it writes tests\\levels\\mod\\skinned)"))
                yield break;
            run.Check("its levels.json was read with nothing left out", SkinnedFile.Status.IsAvailable && SkinnedFile.Skipped.Count == 0, SkinnedFile.Status.ToString());

            run.Stage("entering", 320f);
            bool built = false;
            yield return EnterPackage(run, Skinned, b => built = b);
            if (!built) { yield return run.ReturnToHub(); yield break; }
            var root = LevelRoot(Skinned);
            var strip = root != null ? Under(root.transform, "Bent Strip") : null;
            run.Check("the strip is in the level", strip != null);
            if (strip != null)
            {
                run.Check("it is a plain mesh: a Mesh Renderer, no Skinned Mesh Renderer",
                          strip.GetComponent<MeshRenderer>() != null && strip.GetComponent<MeshFilter>() != null && strip.GetComponent<SkinnedMeshRenderer>() == null);
                var mc = strip.GetComponent<MeshCollider>();
                run.Check("it has its Mesh Collider", mc != null && mc.sharedMesh != null);
                if (mc != null && mc.sharedMesh != null && mc.sharedMesh.isReadable)
                {
                    var top = Vector3.negativeInfinity;
                    foreach (var v in mc.sharedMesh.vertices)
                    {
                        var w = strip.transform.TransformPoint(v);
                        if (w.y > top.y) top = w;
                    }
                    var tip = StripPoint(1f, 0.08f);
                    run.Check("the collider's highest vertex is the bent tip, where the editor put it", Vector3.Distance(top, tip) < 0.01f,
                              $"highest vertex at {top:F3}, the editor's tip at {tip:F3}, {Vector3.Distance(top, tip):F4} m apart");
                }
            }

            run.Stage("rays and pictures", 180f);
            var eye = new Vector3(0.4f, 1.2f, -0.5f);
            var look = new Vector3(0.4f, 1.8f, 3f);
            var bent = StripPoint(0.8f, 0f);
            var straight = StripPoint(0.25f, 0f);
            // where the tip of a straight strip would be: nothing in the bent pose
            var notThere = StripOrigin + new Vector3(0.85f, 0f, 0f) * StripScale;
            run.Check("a ray at the bent half hits the strip", RayHits(eye, bent, "Bent Strip", out string a), a);
            run.Check("a ray at the straight half hits the strip", RayHits(eye, straight, "Bent Strip", out string s), s);
            run.Check("a ray where a straight strip would end hits nothing", !RayHits(eye, notThere, null, out string n), n);

            yield return run.Picture("strip", eye, look);
            var px = PicturePixels.Load(run, "strip");
            if (px != null)
            {
                px.Expect(run, "the straight half is drawn orange", straight, eye, look, 60f, IsOrange);
                px.Expect(run, "the bent half is drawn orange, up where the editor bent it", bent, eye, look, 60f, IsOrange);
                px.Expect(run, "the sky shows where a straight strip would end", notThere, eye, look, 60f, c => IsSky(c, FixtureSky));
            }
            yield return run.Picture("side", new Vector3(3.5f, 1.9f, 1.2f), new Vector3(0.3f, 1.9f, 3f), 50f);

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !Skinned.IsCurrent, 30f);
            run.Check("nothing of the level is left", Probe.Named("Bent Strip").Count == 0 && Probe.Named(Skinned.Definition.Name).Count == 0);
        }

        /// <summary>a ray from one point through another (and 2 m past it) meets a collider: of that name, or any when name is null</summary>
        static bool RayHits(Vector3 from, Vector3 through, string name, out string detail)
        {
            var dir = through - from;
            float len = dir.magnitude + 2f;
            foreach (var h in Physics.RaycastAll(from, dir.normalized, len, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && (name == null || h.collider.name == name))
                {
                    detail = $"hit {h.collider.name} at {h.point:F3}";
                    return true;
                }
            detail = $"nothing{(name != null ? " named " + name : "")} from {from:F2} through {through:F2}";
            return false;
        }

        static bool IsOrange(Color32 c) => c.r > 120 && c.r - c.b > 60 && c.r > c.g;

        static bool IsSky(Color32 c, Color sky)
        {
            Color32 w = sky;
            return Mathf.Max(Mathf.Abs(c.r - w.r), Mathf.Abs(c.g - w.g), Mathf.Abs(c.b - w.b)) <= SkyTolerance;
        }
    }

    /// <summary>the pixels of a picture a suite took, and where a point of the world falls on it</summary>
    internal sealed class PicturePixels
    {
        internal Color32[] Px;
        internal int W, H;
        internal string Name;

        internal static PicturePixels Load(SelfTestRun run, string picture)
        {
            string file = Path.Combine(run.OutputFolder ?? "", run.Suite + "_" + picture + ".png");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!File.Exists(file) || !tex.LoadImage(File.ReadAllBytes(file)))
                {
                    run.Check("the picture " + picture + " was saved", false, file);
                    return null;
                }
                return new PicturePixels { Px = tex.GetPixels32(), W = tex.width, H = tex.height, Name = picture };
            }
            finally { UnityEngine.Object.Destroy(tex); }
        }

        /// <summary>where a world point falls on a picture taken from one point toward another (Unity's camera, the picture's size), in pixels from the bottom left. False behind the camera or off the picture</summary>
        internal bool Project(Vector3 world, Vector3 from, Vector3 lookAt, float fov, out Vector2 at)
        {
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(from, Quaternion.LookRotation(lookAt - from, Vector3.up), Vector3.one).inverse;
            var proj = Matrix4x4.Perspective(fov, W / (float)H, 0.05f, 1000f);
            var clip = proj * view * new Vector4(world.x, world.y, world.z, 1f);
            at = Vector2.zero;
            if (clip.w <= 0f) return false;
            at = new Vector2((clip.x / clip.w * 0.5f + 0.5f) * W, (clip.y / clip.w * 0.5f + 0.5f) * H);
            return at.x >= 0 && at.y >= 0 && at.x < W && at.y < H;
        }

        /// <summary>the mean color of a small square around a point of the picture (from the bottom left)</summary>
        internal Color32 Mean(Vector2 at, int radius = 2)
        {
            int cx = Mathf.RoundToInt(at.x), cy = Mathf.RoundToInt(at.y);
            float r = 0, g = 0, b = 0;
            int n = 0;
            for (int y = Mathf.Max(0, cy - radius); y <= Mathf.Min(H - 1, cy + radius); y++)
                for (int x = Mathf.Max(0, cx - radius); x <= Mathf.Min(W - 1, cx + radius); x++)
                {
                    var c = Px[y * W + x];
                    r += c.r; g += c.g; b += c.b; n++;
                }
            return n == 0 ? new Color32(0, 0, 0, 255) : new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
        }

        /// <summary>a check that the picture's color at a world point passes a rule, with the color and the place in the log</summary>
        internal bool Expect(SelfTestRun run, string what, Vector3 world, Vector3 from, Vector3 lookAt, float fov, Func<Color32, bool> rule)
        {
            if (!Project(world, from, lookAt, fov, out var at)) return run.Check(what, false, $"{world:F2} is not on the picture {Name}");
            var c = Mean(at);
            return run.Check(what, rule(c), $"({c.r}, {c.g}, {c.b}) at pixel ({at.x:F0}, {at.y:F0}) from the bottom left of {Name}, the point {world:F2}");
        }
    }
}
