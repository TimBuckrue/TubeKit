// The suite "levels-surface", of the level feature "surface" (found by its method AddFeatureSuites_Surface): decals.
// The package surface\ (make_surface.py) has the level "Test Decals": a floor, a wall, and two decals as TubeKit for
// Unity makes them from Decal Projectors, lit transparent quads with a decal draw order lifted 2 mm off their surface.
//   - each decal node draws with the lit transparent material in queue 2460 + 1 and writes no depth
//   - pictured from above, close, and at a grazing angle from 8 m, the floor decal is there: its middle is the disc's
//     red, the floor beside it is gray
//   - the wall decal from in front: red in the middle, the gray wall beside it
//   - at 8 m, two pictures one frame apart give the same pixels on the decal: it does not flicker
//   - after the return to the Hub nothing of the level is left
// Every color measured is in the log.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-surface
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage DecalItems;
        internal LevelPackage DecalFile;
        internal LevelHandle Decals;

        // the places make_surface.py writes
        static readonly Vector3 FloorDecalAt = new Vector3(0f, 0.002f, 2f), WallDecalAt = new Vector3(0f, 1.5f, 5.748f), HalfDecalAt = new Vector3(2.5f, 0.002f, 2f),
                                       GlossyDecalAt = new Vector3(-2.5f, 0.002f, 2f);

        void AddFeatureSuites_Surface()
        {
            DecalItems = Mod.Items.LoadPackage("surface");
            DecalFile = Mod.Levels.AddPackage(DecalItems);
            Decals = DecalFile.Level("Decals");
            Mod.SelfTest.Suite("levels-surface", Surface, new SelfTestOptions { TimeLimitSeconds = 900f });
        }

        IEnumerator Surface(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            run.Check("the decal package and its level were read with nothing left out",
                      DecalItems != null && DecalItems.Status.IsAvailable && DecalItems.FormatVersion == 9 && DecalFile != null && DecalFile.Status.IsAvailable
                      && DecalFile.Skipped.Count == 0 && Decals != null,
                      DecalFile == null ? "null" : $"items {DecalItems?.Status} format {DecalItems?.FormatVersion}; levels {DecalFile.Status}, {DecalFile.Skipped.Count} left out");
            if (Decals == null) yield break;

            run.Stage("entering the level", 320f);
            yield return run.LoadLevel(Decals.ContentId);
            yield return Until(() => Decals.IsBuilt || Decals.FailReason != null, 30f);
            yield return run.WaitGame(1f);
            run.Check("Test Decals was built", Decals.IsBuilt, Decals.FailReason ?? "");
            if (!Decals.IsBuilt) yield break;

            run.Stage("the decal nodes", 30f);
            GameObject root = null;
            foreach (var go in Probe.Named("Test Decals")) if (go.transform.parent == null && go.activeInHierarchy) root = go;
            var floorDecal = Under(root != null ? root.transform : null, "FloorDecal");
            var wallDecal = Under(root != null ? root.transform : null, "WallDecal");
            foreach (var (name, go) in new[] { ("floor", floorDecal), ("wall", wallDecal) })
            {
                var r = go != null ? go.GetComponent<MeshRenderer>() : null;
                var m = r != null ? r.sharedMaterial : null;
                run.Check($"the {name} decal is lit transparent in queue 2461 and writes no depth",
                          m != null && m.shader != null && m.shader.name == "Shader Graphs/Footlong Standard" && m.renderQueue == 2461 &&
                          m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && !m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") && m.GetFloat("_SrcBlend") == 5f && m.GetFloat("_ZWrite") == 0f,
                          m == null ? "no material" : $"{m.shader?.name}, queue {m.renderQueue}, ZWrite {m.GetFloat("_ZWrite")}");
            }

            run.Stage("pictures", 180f);
            Vector3 floorAt = new Vector3(FloorDecalAt.x, 0f, FloorDecalAt.z), beside = floorAt + new Vector3(0.75f, 0f, 0f);
            yield return DecalShot(run, "floor_from_above", floorAt + new Vector3(0f, 3f, -0.4f), floorAt, 40f, floorAt, beside, 4);
            yield return DecalShot(run, "floor_close", floorAt + new Vector3(0f, 0.5f, -0.6f), floorAt, 50f, floorAt, beside, 4);
            yield return DecalShot(run, "floor_grazing_8m", floorAt + new Vector3(0f, 0.25f, -8f), floorAt, 20f, floorAt, beside, 1);
            Vector3 wallAt = WallDecalAt + new Vector3(0f, 0f, 0.002f);
            yield return DecalShot(run, "wall", wallAt + new Vector3(0f, 0f, -2.5f), wallAt, 45f, wallAt, wallAt + new Vector3(0.8f, 0f, 0f), 4);

            // the half clear decals: their clear half is the bare floor exactly, their solid half red and lit by the level's
            // light, matte at every angle for roughness 1, shiny at a flat angle for roughness 0.1
            yield return ClearHalf(run, root);

            // two pictures a frame apart at the grazing angle: the decal's pixels must not change (no z-fighting)
            Vector3 from = floorAt + new Vector3(0f, 0.25f, -8f);
            yield return run.Picture("flicker_a", from, floorAt, 20f);
            var a = Read(run, "flicker_a");
            yield return run.Picture("flicker_b", from, floorAt, 20f);
            var b = Read(run, "flicker_b");
            if (a != null && b != null)
            {
                var px = PixelOf(a, from, floorAt, 20f, floorAt);
                int most = 0, red = 0;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -6; dx <= 6; dx++)
                    {
                        var ca = Get(a, px.x + dx, px.y + dy);
                        var cb = Get(b, px.x + dx, px.y + dy);
                        most = Mathf.Max(most, Mathf.Max(Mathf.Abs(ca.r - cb.r), Mathf.Max(Mathf.Abs(ca.g - cb.g), Mathf.Abs(ca.b - cb.b))));
                        if (ca.r > ca.g + 40 && cb.r > cb.g + 40) red++;
                    }
                run.Check("the decal at 8 m does not flicker: two frames give the same pixels on it, and both show its red",
                          most <= 12 && red >= 5, $"the largest change {most} of 255 in 65 pixels, {red} red in both");
            }
            else run.Check("the decal at 8 m does not flicker", false, "a picture could not be read");
            Destroy(a);
            Destroy(b);

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !Decals.IsCurrent, 30f);
            yield return run.WaitGame(1f);
            run.Check("after the return to the Hub nothing of the decal level is left", floorDecal == null && wallDecal == null && root == null && Probe.Named("FloorDecal").Count == 0,
                      $"root {(root == null ? "gone" : "left")}, decals {(floorDecal == null && wallDecal == null ? "gone" : "left")}");
        }

        /// <summary>one picture: the decal's middle is the disc's red, a point beside it is the gray surface</summary>
        IEnumerator DecalShot(SelfTestRun run, string name, Vector3 from, Vector3 lookAt, float fov, Vector3 decal, Vector3 surface, int r)
        {
            yield return run.Picture(name, from, lookAt, fov);
            var tex = Read(run, name);
            if (tex == null)
            {
                run.Check(name + ": the decal is drawn", false, "no picture");
                yield break;
            }
            var d = Mean(tex, PixelOf(tex, from, lookAt, fov, decal), r);
            var s = Mean(tex, PixelOf(tex, from, lookAt, fov, surface), r);
            run.Log($"{name}: decal {C3(d)}, surface beside it {C3(s)}");
            run.Check(name + ": the decal is drawn, red on its gray surface",
                      d.r > d.g + 40f && d.r > d.b + 40f && Mathf.Abs(s.r - s.g) < 25f && Mathf.Abs(s.g - s.b) < 25f,
                      $"decal {C3(d)}, surface {C3(s)}");
            Destroy(tex);
        }

        /// <summary>
        /// two decals of a clear left half and a solid red right half on the bare floor: "half" (x 2 to 3) of roughness 1 and
        /// "glossy" (x -3 to -2) of roughness 0.1. Pictured from above and at a flat angle, with the sun on and off: each
        /// clear half within 3 of the bare floor beside it (0.75 m to the left of its middle), the matte solid half red in
        /// every picture and darker without the sun, the glossy solid half red from above and shiny at the flat angle (paler
        /// than from above, and paler than the matte one there)
        /// </summary>
        IEnumerator ClearHalf(SelfTestRun run, GameObject root)
        {
            var sun = root != null ? root.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Directional) : null;
            var decals = new[] { ("half", HalfDecalAt.x), ("glossy", GlossyDecalAt.x) };
            var views = new[] { ("from_above", new Vector3(-0.25f, 2.5f, -0.4f), 40f), ("grazing", new Vector3(-0.25f, 0.3f, -6f), 20f) };
            var solids = new Dictionary<string, Color>();
            foreach (bool on in new[] { true, false })
            {
                if (sun != null) sun.enabled = on;
                yield return run.WaitGame(0.3f);
                foreach (var (decal, x) in decals)
                    foreach (var (view, offset, fov) in views)
                    {
                        string name = decal + "_" + view + (on ? "_sun" : "_no_sun");
                        var look = new Vector3(x - 0.25f, 0f, 2f);
                        Vector3 from = new Vector3(x, 0f, 2f) + offset;
                        Vector3 clear = new Vector3(x - 0.25f, 0f, 2f), solid = new Vector3(x + 0.25f, 0f, 2f), bare = new Vector3(x - 1f, 0f, 2f);
                        yield return run.Picture(name, from, look, fov);
                        var tex = Read(run, name);
                        if (tex == null) { run.Check(name + ": read", false, "no picture"); continue; }
                        int r = view == "grazing" ? 1 : 4;
                        var c = Mean(tex, PixelOf(tex, from, look, fov, clear), r);
                        var b = Mean(tex, PixelOf(tex, from, look, fov, bare), r);
                        var s = Mean(tex, PixelOf(tex, from, look, fov, solid), r);
                        Destroy(tex);
                        float d = Mathf.Max(Mathf.Abs(c.r - b.r), Mathf.Max(Mathf.Abs(c.g - b.g), Mathf.Abs(c.b - b.b)));
                        run.Log($"{name}: clear half {C3(c)}, bare floor {C3(b)}, solid half {C3(s)}, red lead {Lead(s):F0}, pale {Pale(s):F0}");
                        run.Check(name + ": the decal's clear half is the bare floor, within 3 of 255", d <= 3f, $"clear {C3(c)}, floor {C3(b)}, {d:F1} apart");
                        if (decal == "half" || view == "from_above")
                            run.Check(name + ": the solid half shows its red", Lead(s) > 40f, $"{C3(s)}, red lead {Lead(s):F0}");
                        solids[name] = s;
                    }
            }
            if (sun != null) sun.enabled = true;
            bool Have(string n, out Color c) => solids.TryGetValue(n, out c);
            string Say(string n) => solids.TryGetValue(n, out var c) ? $"{n} {C3(c)}" : n + " missing";
            run.Check("the matte solid half is lit: darker without the sun, from above and at a flat angle",
                      sun != null && views.All(v => Have("half_" + v.Item1 + "_sun", out var a) && Have("half_" + v.Item1 + "_no_sun", out var z) && a.r > z.r + 8f),
                      sun == null ? "the level has no sun" : string.Join(", ", views.Select(v => Say("half_" + v.Item1 + "_sun") + ", " + Say("half_" + v.Item1 + "_no_sun"))));
            foreach (string light in new[] { "_sun", "_no_sun" })
            {
                string above = "glossy_from_above" + light, flat = "glossy_grazing" + light, matte = "half_grazing" + light;
                run.Check("the glossy solid half shines at a flat angle" + (light == "_sun" ? " with the sun" : " without the sun")
                          + ": paler than from above and than the matte one there, by more than 15",
                          Have(above, out var ga) && Have(flat, out var gf) && Have(matte, out var mf) && Pale(gf) > Pale(ga) + 15f && Pale(gf) > Pale(mf) + 15f,
                          Say(above) + ", " + Say(flat) + ", " + Say(matte));
            }
        }

        /// <summary>how far red leads green and blue</summary>
        static float Lead(Color c) => c.r - Mathf.Max(c.g, c.b);

        /// <summary>how pale a red is: its green and blue, which a reflection raises</summary>
        static float Pale(Color c) => (c.g + c.b) * 0.5f;

        static string C3(Color c) => $"({c.r:F0}, {c.g:F0}, {c.b:F0})";

        static Texture2D Read(SelfTestRun run, string picture)
        {
            string file = Path.Combine(run.OutputFolder ?? "", run.Suite + "_" + picture + ".png");
            if (!File.Exists(file)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (tex.LoadImage(File.ReadAllBytes(file))) return tex;
            Destroy(tex);
            return null;
        }

        /// <summary>where a world point is in a picture of run.Picture (1600 x 900, the camera at from looking at lookAt), row 0 at the bottom</summary>
        static Vector2Int PixelOf(Texture2D tex, Vector3 from, Vector3 lookAt, float fov, Vector3 world)
        {
            var go = new GameObject("TubeKit decal test camera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = fov;
                cam.aspect = tex.width / (float)tex.height;
                cam.nearClipPlane = 0.05f;
                go.transform.position = from;
                go.transform.LookAt(lookAt, Vector3.up);
                var vp = cam.WorldToViewportPoint(world);
                return new Vector2Int(Mathf.RoundToInt(vp.x * (tex.width - 1)), Mathf.RoundToInt(vp.y * (tex.height - 1)));
            }
            finally { Destroy(go); }
        }

        static Color32 Get(Texture2D tex, int x, int y) => tex.GetPixel(Mathf.Clamp(x, 0, tex.width - 1), Mathf.Clamp(y, 0, tex.height - 1));

        static Color Mean(Texture2D tex, Vector2Int at, int r)
        {
            float sr = 0, sg = 0, sb = 0;
            int n = 0;
            for (int y = at.y - r; y <= at.y + r; y++)
                for (int x = at.x - r; x <= at.x + r; x++)
                {
                    var c = Get(tex, x, y);
                    sr += c.r; sg += c.g; sb += c.b; n++;
                }
            return new Color(sr / n, sg / n, sb / n);
        }
    }
}
