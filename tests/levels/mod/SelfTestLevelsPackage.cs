// The suite "levels-package": a level made in the Unity editor, as TubeKit for Unity exports it (package\levels.json,
// written by make_package.py: cubes, a cylinder, a sphere, a sun, and a lamp), loaded with mod.Levels.AddPackage. It
// checks what a player would notice:
//   - the level is in the Hub's sandbox panel with its name, "Sandbox Scene", and its picture
//   - the player stands at the level's start on its floor, and still stands there a second later
//   - the VendO stands at the level's VendO place, facing the start, and opens: a press of the test's VendO button
//     comes from that VendO and its screen shows an app
//   - a shot at the concrete wall and a shot at the steel wall each leave an impact effect on the wall, and the two
//     effects differ: the walls hit as their surfaces (Concrete_Solid and MildSteel_10mm)
//   - the sun, the ambient light, the sky, and the fog are as the level sets them, with pictures: levels-package_view,
//     levels-package_sky, levels-package_concrete_hit, levels-package_steel_hit
//   - leaving returns to the Hub with its own lighting and sky, the level's objects and materials are gone
//   - five more visits in a row (in, a picture, out) leave no error in Unity's log
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-package
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string GunId = "extref://footlong.base/M4A1";

        // the level's values, as make_package.py writes them
        static readonly Color YardSky = new Color(0.45f, 0.62f, 0.85f), YardAmbient = new Color(0.55f, 0.55f, 0.6f), YardFog = new Color(0.75f, 0.8f, 0.85f);
        const float YardFogDensity = 0.004f;
        static readonly Vector3 YardVendo = new Vector3(-4f, 0f, 3f);
        static readonly Vector3 YardStartForward = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward;
        static readonly Vector3 ConcreteWall = new Vector3(-3f, 2f, 12f), SteelWall = new Vector3(3f, 2f, 12f);

        internal ItemPackage YardItems;
        internal LevelPackage YardFile;
        internal LevelHandle Yard;
        internal VendoButton YardButton;
        internal Transform YardButtonVendo;
        internal int YardBuilt, YardUnloaded;

        /// <summary>the package beside the DLL, its level, and a VendO button the suite presses</summary>
        void AddPackageLevel()
        {
            YardItems = Mod.Items.LoadPackage("package");
            YardFile = Mod.Levels.AddPackage(YardItems);
            Yard = YardFile.Level("ShapeYard");
            if (Yard != null)
            {
                Yard.Built += h => YardBuilt++;
                Yard.Unloaded += h => YardUnloaded++;
            }
            YardButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "LevelTest",
                Name = "LEVEL TEST",
                Press = VendoButtonAction.Run(p => YardButtonVendo = p.Vendo),
            });
            // the name is written out here, not through the constant: test-kit finds suites by the pattern Suite("name"),
            // and this suite, the only one that plays a level made in the editor, must run with every kit test run
            Mod.SelfTest.Suite("levels-package", PackageLevel, new SelfTestOptions { TimeLimitSeconds = 1800f });
        }

        /// <summary>
        /// the most a drawn sky pixel may differ from the color the level asks for, per channel of 0 to 255. The game draws
        /// with post-processing: in the docs' pictures (seventh trial) a light blue sky (115, 158, 217) was drawn as
        /// (114, 158, 214), 3 apart, and an orange one (230, 140, 80) as (222, 140, 71), 9 apart; Unity's default camera
        /// background (49, 77, 121), drawn in its place before the fix, came out (35, 67, 121), 14 apart. 24 is more than
        /// twice the largest seen on a level's sky, room for a GPU that grades a little differently, and still fails a sky
        /// that is not the level's: the default color is 80 to 96 from this test's sky in each channel
        /// </summary>
        internal const int SkyTolerance = 24;

        /// <summary>a pixel of the picture just taken, at a place given as fractions from its top left, against the sky the level asks for (sRGB, as written)</summary>
        internal static void CheckSkyPixel(SelfTestRun run, string picture, float fx, float fy, Color asked)
        {
            string file = System.IO.Path.Combine(run.OutputFolder ?? "", run.Suite + "_" + picture + ".png");
            Texture2D tex = null;
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!System.IO.File.Exists(file) || !tex.LoadImage(System.IO.File.ReadAllBytes(file)))
                {
                    run.Check("the drawn sky is the level's color", false, "no picture " + file);
                    return;
                }
                Color32 got = tex.GetPixel(Mathf.RoundToInt(fx * (tex.width - 1)), Mathf.RoundToInt((1f - fy) * (tex.height - 1)));
                Color32 want = asked;
                int d = Mathf.Max(Mathf.Abs(got.r - want.r), Mathf.Abs(got.g - want.g), Mathf.Abs(got.b - want.b));
                run.Check("the drawn sky is the level's color", d <= SkyTolerance,
                          $"drawn ({got.r}, {got.g}, {got.b}), asked ({want.r}, {want.g}, {want.b}), {d} apart, at most {SkyTolerance}");
            }
            catch (Exception e) { run.Check("the drawn sky is the level's color", false, e.GetType().Name + ": " + e.Message); }
            finally { if (tex != null) UnityEngine.Object.Destroy(tex); }
        }

        static bool Near(Color a, Color b, float within = 0.01f) =>
            Mathf.Abs(a.r - b.r) <= within && Mathf.Abs(a.g - b.g) <= within && Mathf.Abs(a.b - b.b) <= within;

        static GameObject Under(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
            return null;
        }

        /// <summary>the level's root in the scene: TubeKit names it after the level</summary>
        GameObject YardRoot()
        {
            foreach (var go in Probe.Named(Yard.Definition.Name))
                if (go.transform.parent == null && go.activeInHierarchy) return go;
            return null;
        }

        IEnumerator PackageLevel(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            run.Check("the item package with the level was read", YardItems != null && YardItems.Status.IsAvailable, YardItems != null ? YardItems.Status.ToString() : "null");
            run.Check("its levels.json was read with nothing left out", YardFile != null && YardFile.Status.IsAvailable && YardFile.Skipped.Count == 0 && YardFile.Levels.Count == 1,
                      YardFile == null ? "null" : $"{YardFile.Status}, {YardFile.Levels.Count} levels, {YardFile.Skipped.Count} left out");
            if (Yard == null) yield break;
            run.Check("the level is listed", Yard.Status.IsAvailable, Yard.Status.ToString());
            var item = Probe.GridItem(Yard.ContentId);
            var texts = Probe.Texts(item);
            run.Check("the level is in the Hub's sandbox panel", item != null, Yard.ContentId);
            run.Check("its grid item shows its name", texts.Contains("Test Shape Yard"), Join(texts));
            run.Check("its grid item shows Sandbox Scene", texts.Contains("Sandbox Scene"), Join(texts));
            run.Check("its grid item shows its picture", HasPicture(item, s => s.texture != null && s.texture.width == 512 && s.texture.height == 256));

            HubHeadAboveFeet = HeadAboveFeet();
            var hubLighting = LightingSnapshot.Take();
            var hubCamera = Camera.main;
            var hubClear = hubCamera != null ? hubCamera.clearFlags : CameraClearFlags.Skybox;

            // ---------------------------------------------------------------------------------------- one visit, looked at
            run.Stage("entering the level", 320f);
            int built = YardBuilt, unloaded = YardUnloaded;
            yield return run.LoadLevel(Yard.ContentId);
            yield return Until(() => Yard.IsBuilt || Yard.FailReason != null, 30f);
            yield return run.WaitGame(2f);
            run.Check("the level was built", Yard.IsBuilt && YardBuilt == built + 1 && Yard.FailReason == null, $"built {Yard.IsBuilt}, fail {Yard.FailReason}");
            if (!Yard.IsBuilt)
            {
                if (!(TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub)) yield return run.ReturnToHub();
                yield break;
            }
            var root = YardRoot();
            run.Check("the level's objects are in the scene", root != null && Under(root.transform, "Concrete Wall") != null && Under(root.transform, "Steel Wall") != null);

            run.Stage("the player and the VendO", 120f);
            bool onFloor = FeetOnFloor("Floor", out var feetY, out var where);
            yield return run.WaitGame(1f);
            FeetOnFloor("Floor", out var feetLater, out _);
            var feet = Head() != null ? Head().root.position : Vector3.positiveInfinity;
            run.Check("the player stands on the level's floor", onFloor, where);
            run.Check("the player stands at the level's start", new Vector2(feet.x, feet.z).magnitude < 0.3f, $"feet at {feet}, the start at (0, 0, 0)");
            run.Check("the player still stands on it a second later", !float.IsNaN(feetLater) && Mathf.Abs(feetLater - feetY) < 0.02f, $"{feetY:F3}, then {feetLater:F3}");
            // the start faces 30 degrees to the right of +z (make_package.py): the player's body faces that way
            var body = Footlong.Singleton<Footlong.Player>.I;
            var facing = body != null ? Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized : Vector3.zero;
            run.Check("the player faces the way the level's start faces", Vector3.Dot(facing, YardStartForward) > 0.99f, $"forward {facing}, the start's {YardStartForward}");
            var floor = root != null ? Under(root.transform, "Floor") : null;
            run.Check("the floor is on the layer the player walks on", floor != null && floor.layer == EnvironmentLayer, floor != null ? "layer " + floor.layer : "no floor");

            var vendo = VendoOf();
            run.Check("the VendO stands at the level's VendO place", vendo != null && Vector3.Distance(vendo.position, YardVendo) < 0.05f,
                      vendo != null ? $"at {vendo.position}" : "no VendO");
            if (vendo != null)
            {
                var toStart = Vector3.ProjectOnPlane(-vendo.position, Vector3.up).normalized;
                run.Check("the VendO faces the start", Vector3.Dot(Vector3.ProjectOnPlane(vendo.forward, Vector3.up).normalized, toStart) > 0.99f, $"forward {vendo.forward}");
            }
            YardButtonVendo = null;
            yield return run.PressVendoButton(YardButton);
            run.Check("the VendO opens: the press came from the moved VendO", YardButtonVendo != null && vendo != null && YardButtonVendo == vendo,
                      YardButtonVendo != null ? "pressed on " + YardButtonVendo.name + " at " + YardButtonVendo.position : "no press");
            run.Check("the VendO's screen shows an app", run.VendoCurrentApp() != null, run.VendoCurrentApp() ?? "none");

            run.Stage("the light and the sky", 120f);
            var cam = HeadCamera != null ? HeadCamera : Camera.main;
            run.Check("the sun is the level's", RenderSettings.sun != null && RenderSettings.sun.name == "Sun" && RenderSettings.sun.type == LightType.Directional && RenderSettings.sun.isActiveAndEnabled,
                      RenderSettings.sun != null ? RenderSettings.sun.name : "none");
            run.Check("the ambient light is the level's", RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Flat && Near(RenderSettings.ambientLight, YardAmbient),
                      $"{RenderSettings.ambientMode} {RenderSettings.ambientLight}");
            run.Check("the sky is the level's color", cam != null && cam.clearFlags == CameraClearFlags.SolidColor && Near(cam.backgroundColor, YardSky),
                      cam != null ? $"{cam.clearFlags} {cam.backgroundColor}" : "no camera");
            run.Check("the fog is the level's", RenderSettings.fog && Mathf.Abs(RenderSettings.fogDensity - YardFogDensity) < 0.0005f && Near(RenderSettings.fogColor, YardFog, 0.02f),
                      $"fog {RenderSettings.fog}, density {RenderSettings.fogDensity}, color {RenderSettings.fogColor}");
            var eye = new Vector3(0f, 1.7f, 0f);
            yield return run.Picture("view", eye, new Vector3(0f, 1.5f, 12f));
            run.Check("the level is not black", run.LastPictureBrightness > 20f, $"brightness {run.LastPictureBrightness:F1}");
            yield return run.Picture("sky", eye, eye + new Vector3(0f, 10f, 3f));
            run.Check("the sky is light, not black", run.LastPictureBrightness > 60f, $"brightness {run.LastPictureBrightness:F1}");
            CheckSkyPixel(run, "sky", 0.5f, 0.5f, YardSky);

            run.Stage("a shot at each wall", 300f);
            var effects = new Dictionary<string, string>();
            foreach (var wall in new[] { ("concrete", "Concrete Wall", ConcreteWall, "Concrete_Solid"), ("steel", "Steel Wall", SteelWall, "MildSteel_10mm") })
            {
                var wallGo = root != null ? Under(root.transform, wall.Item2) : null;
                var surface = wallGo != null ? wallGo.GetComponent<Footlong.SurfaceMaterial>() : null;
                run.Check($"the {wall.Item1} wall hits as {wall.Item4}", surface != null && surface.Def != null && surface.Def.name == wall.Item4,
                          surface != null && surface.Def != null ? surface.Def.name : "no surface");
                string effect = null;
                yield return run.Guard("the shot at the " + wall.Item1 + " wall", ShootAt(run, wall.Item1, wall.Item3, e => effect = e));
                run.Check($"a shot at the {wall.Item1} wall leaves an impact effect on it", effect != null, effect ?? "none near the wall");
                if (effect != null) effects[wall.Item1] = effect;
            }
            if (effects.Count == 2)
                run.Check("the two walls' impact effects differ, as their surfaces do", effects["concrete"] != effects["steel"],
                          $"concrete {effects["concrete"]}, steel {effects["steel"]}");

            run.Stage("leaving", 180f);
            var made = new List<UnityEngine.Object>();
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) made.AddRange(r.sharedMaterials);
            }
            yield return run.ReturnToHub();
            yield return Until(() => YardUnloaded > unloaded, 30f);
            run.Check("leaving unloaded the level once", YardUnloaded == unloaded + 1 && !Yard.IsCurrent && !Yard.IsBuilt);
            run.Check("the player is back in the Hub", TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub);
            run.Check("the level's materials are destroyed", made.Count > 0 && made.All(m => m == null), $"{made.Count(m => m != null)} of {made.Count} still there");
            run.Check("nothing of the level is left", Probe.Named("Concrete Wall").Count == 0 && Probe.Named("Steel Wall").Count == 0 && Probe.Named(Yard.Definition.Name).Count == 0);
            string diff;
            run.Check("the Hub has its own lighting", hubLighting.SameValues(LightingSnapshot.Take(), out diff), diff);
            var back = Camera.main;
            run.Check("the Hub has its own sky", back != null && back.clearFlags == hubClear, back != null ? back.clearFlags.ToString() : "no camera");

            // ---------------------------------------------------------------------------------------- five more visits
            var errors = new List<string>();
            Application.LogCallback catcher = (text, stack, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                string first = (text ?? "").Split('\n')[0];
                if (IsGameMirrorLeak(first)) { lock (errors) mirrorLeaks++; return; }
                lock (errors) errors.Add(type + ": " + first);
            };
            Application.logMessageReceivedThreaded += catcher;
            int visits = 0;
            try
            {
                for (int i = 1; i <= 5; i++)
                {
                    run.Stage($"visit {i} of 5", 300f);
                    int u = YardUnloaded, failed = run.Failed;
                    yield return run.LoadLevel(Yard.ContentId);
                    yield return Until(() => Yard.IsBuilt || Yard.FailReason != null, 30f);
                    if (!Yard.IsBuilt || run.Failed > failed)
                    {
                        run.Check($"visit {i}: the level was built", false, Yard.FailReason ?? "not built");
                        break;
                    }
                    yield return run.Picture("visit" + i, eye, new Vector3(0f, 1.5f, 12f));
                    yield return run.ReturnToHub();
                    yield return Until(() => YardUnloaded > u, 30f);
                    if (YardUnloaded == u || run.Failed > failed)
                    {
                        run.Check($"visit {i}: back in the Hub with the level taken down", false, $"unloaded {YardUnloaded - u}");
                        break;
                    }
                    visits++;
                }
            }
            finally { Application.logMessageReceivedThreaded -= catcher; }
            run.Check("five visits in a row came and went", visits == 5, visits + " of 5");
            List<string> seen;
            lock (errors) seen = new List<string>(errors);
            run.Check("the five visits left no error in the log", seen.Count == 0,
                      (seen.Count == 0 ? "none" : seen.Count + ": " + string.Join(" | ", seen.Take(3).ToArray()))
                      + (mirrorLeaks > 0 ? $" (the game's own leak line of its player mirror body, {mirrorLeaks} times, not counted)" : ""));
        }

        int mirrorLeaks;

        /// <summary>
        /// The game's own line "[Content] Detected leaked object handle! Created in StorageChanged at
        /// ...PlayerMirrorBody.cs:408", and only it. The game writes it about its player mirror body when the player goes
        /// from scene to scene, with no level of a mod: the run of 2026-12-21 has it in the player logs of suites that
        /// visit no package level (templates.templates, templates.own, templates.templates-save,
        /// templates.templates-vendo, campaigns.campaigns, hub.hub-leak, testing.testing, and levels.levels before this
        /// suite existed). Every other error, any that names TubeKit or the level among them, still fails the check.
        /// </summary>
        static bool IsGameMirrorLeak(string line) =>
            line.StartsWith("[Content] Detected leaked object handle! Created in StorageChanged at ", StringComparison.Ordinal)
            && line.EndsWith("PlayerMirrorBody.cs:408", StringComparison.Ordinal)
            && line.IndexOf("TubeKit", StringComparison.OrdinalIgnoreCase) < 0;

        static Transform VendoOf()
        {
            var f = GameObject.Find("Functional Items");
            var t = f != null ? f.transform.Find("VendoMK1") : null;
            if (t != null) return t;
            var v = UnityEngine.Object.FindAnyObjectByType<Footlong.Vendo>();
            return v != null ? v.transform : null;
        }

        /// <summary>
        /// A game M4A1, loaded and held still 6 m in front of a wall, fires two shots at it. done gets the name of the
        /// impact effect that played within 1.5 m of the wall's middle, or null
        /// </summary>
        IEnumerator ShootAt(SelfTestRun run, string label, Vector3 wall, Action<string> done)
        {
            var at = new Vector3(wall.x, 1.5f, wall.z - 6f);
            var facing = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            GameObject gun = null, mag = null;
            string magId = run.Arms.MagazineFor(GunId);
            string roundId = magId != null ? run.Arms.RoundFor(GunId) : null;
            yield return run.Spawn(GunId, at, g => gun = g, 60f);
            if (magId != null) yield return run.Spawn(magId, at + Vector3.right * 0.4f, m => mag = m, 60f);
            if (!run.Check($"{label}: a gun and a magazine spawned", gun != null && mag != null && roundId != null, $"gun {gun}, magazine {magId}, round {roundId}"))
            {
                if (gun != null) Destroy(gun);
                if (mag != null) Destroy(mag);
                yield break;
            }
            Put(gun, at, facing);
            run.Arms.Steady(gun);
            yield return run.WaitGame(0.3f);
            bool seated = false, chambered = false, semi = false;
            run.Arms.Fill(mag, roundId, 5);
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => chambered = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            if (!run.Check($"{label}: the gun is ready", seated && chambered && semi, $"seated {seated}, chambered {chambered}, semi {semi}"))
            {
                Destroy(gun);
                yield break;
            }
            var hit = new Vector3(wall.x, at.y, wall.z - 0.25f);
            var before = new HashSet<Footlong.ProjectileImpactEffect>(Effects(hit));
            ShotReport report = null;
            yield return run.Arms.Fire(gun, 2, r => report = r);
            string found = null;
            float until = Time.realtimeSinceStartup + 1f;
            while (found == null && Time.realtimeSinceStartup < until)
            {
                foreach (var e in Effects(hit))
                    if (!before.Contains(e)) { found = e.name.Replace("(Clone)", "").Trim(); break; }
                if (found == null) yield return null;
            }
            run.Log($"{label}: {report}");
            yield return run.Picture(label + "_hit", at + new Vector3(0.8f, 0.4f, 3f), hit);
            Destroy(gun);
            if (mag != null) Destroy(mag);
            yield return run.WaitGame(0.3f);
            done(found);
        }

        static IEnumerable<Footlong.ProjectileImpactEffect> Effects(Vector3 near)
        {
            foreach (var e in UnityEngine.Object.FindObjectsByType<Footlong.ProjectileImpactEffect>(FindObjectsSortMode.None))
                if (e != null && e.isActiveAndEnabled && Vector3.Distance(e.transform.position, near) < 1.5f) yield return e;
        }

        static void Put(GameObject g, Vector3 position, Quaternion rotation)
        {
            var rb = g.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = position; rb.rotation = rotation; }
            g.transform.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
        }
    }
}
