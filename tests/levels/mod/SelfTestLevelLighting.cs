// The suite "levels-lighting", of the level feature "lighting" (found by its method AddFeatureSuites_Lighting). Its
// package is written by the suite itself when the mod wakes, into the mod's cache (levels_test_lighting), so it needs no
// shared fixture: three levels of format 2 made of Unity's shapes, as TubeKit for Unity writes them.
//
// Reflections:
//   - "TubeKit Test Mirror Room": a room with a red wall at +x, a green one at -x, a blue one behind the camera, and a
//     chrome sphere in the middle with one reflection probe in it, box projected. A picture of the sphere: its right
//     side is red, its left green, its middle blue, and it is not black. The same picture with every probe of the level
//     switched off is much darker: the light on the sphere is the probes'.
//   - "TubeKit Test Two Probes": a long room, red at the -x end, green at the +x end, a chrome sphere in each half with
//     a box-projected probe of its own: the sphere in the red half is clearly redder than the one in the green half.
//   - "TubeKit Test No Probes": the mirror room with no reflection probe of its own. The environment probe alone gives
//     the sphere the room's colors, and the sphere is darker with it off.
//   - The yard (a package level of format 1) and the floor (a level built in code) each get the environment probe,
//     rendered.
// The sky (needs the folder lighting_gate beside this DLL, made in Unity by LightingGate.Make, see LightingGate.cs):
//   - The BC6H gate: Unity's BC6H encoding of a test sky, loaded as a level's sky is, drawn on the game's own cubemap
//     sky shader, against the same sky made in the game in half floats. Five pictures each (+X, -X, +Z, -Z, up): the
//     two must match, and each face must show its own color.
//   - "TubeKit Test Gate Sky", a level TubeKit for Unity exported with Sky on Skybox: each direction of the sky shows
//     the face it should, with its brighter side where it should be, the head camera clears to the sky, and the
//     ambient light is the one Unity computed.
// Lightmaps (needs the folder lighting_bake beside this DLL, made in Unity by LightingBakeBatch.Make, a real bake):
//   - "TubeKit Test Bake": its lightmaps come after the base scene's, its walls are lightmapped, and the picture of the
//     back wall shows at each reference point the hue the lightmap has there (red near the red lamp, blue near the blue
//     one). With a flat green lightmap in their place every point turns green: the lightmap draws there. The gate's
//     BC6H lightmap draws as the same in half floats.
//   - "TubeKit Test Bake Directional": directional mode with its direction maps, not blown out, the same hues.
//   - Light probes: the bake's probes are the level's (the light at a probe by each lamp is the bake's own), each gray
//     ball is lit and drawn in the hue the probes give where it stands, and a ball moved to the other's place takes
//     the hue of its new place: a moving thing is lit by the level's probes where it stands.
//   - After each leave, the Hub's own lightmaps and mode are as before, and none of the level's is left.
//   - After each leave: the game's quality setting for realtime reflection probes is as before the level, and no probe
//     of TubeKit's is left in the Hub.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-lighting
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal const string EnvironmentProbeName = "TubeKit environment probe", LevelProbeName = "TubeKit reflection probe";
        internal ItemPackage LightingItems;
        internal LevelPackage LightingFile;
        internal LevelHandle Mirror, TwoProbes, NoProbes, GateSky, Bake, BakeDir;
        internal string BakeFolder;
        internal string GateFolder;

        /// <summary>a probe must give the sphere at least this much more brightness (0 to 255) than no probe at all</summary>
        internal const float ProbeGain = 12f;
        /// <summary>a color the sphere reflects leads the other two channels by at least this much (0 to 255)</summary>
        internal const float ColorLead = 12f;

        void AddFeatureSuites_Lighting()
        {
            if (!Mod.SelfTest.Requested) return;
            string folder = null;
            try { folder = WriteLightingPackage(); }
            catch (Exception e) { Mod.Log.Error("self-test mod: the lighting package could not be written: " + e.Message); }
            if (folder != null)
            {
                LightingItems = Mod.Items.LoadPackage(folder);
                LightingFile = Mod.Levels.AddPackage(LightingItems);
                Mirror = LightingFile.Level("TestMirror");
                TwoProbes = LightingFile.Level("TestTwoProbes");
                NoProbes = LightingFile.Level("TestNoProbes");
            }
            GateFolder = Path.Combine(Path.GetDirectoryName(typeof(LevelsTestMod).Assembly.Location) ?? "", "lighting_gate");
            if (Directory.Exists(Path.Combine(GateFolder, "sky_package")))
            {
                var gate = Mod.Levels.AddPackage(Mod.Items.LoadPackage(Path.Combine(GateFolder, "sky_package")));
                GateSky = gate.Level("GateSky");
            }
            BakeFolder = Path.Combine(Path.GetDirectoryName(typeof(LevelsTestMod).Assembly.Location) ?? "", "lighting_bake");
            foreach (var (sub, id) in new[] { ("flat", "BakeFlat"), ("directional", "BakeDirectional") })
            {
                string f = Path.Combine(BakeFolder, sub);
                if (!File.Exists(Path.Combine(f, "levels.json"))) continue;
                var h = Mod.Levels.AddPackage(Mod.Items.LoadPackage(f)).Level(id);
                if (sub == "flat") Bake = h;
                else BakeDir = h;
            }
            Mod.SelfTest.Suite("levels-lighting", Lighting, new SelfTestOptions { TimeLimitSeconds = 2400f });
        }

        // ------------------------------------------------------------------------------------------------ the package

        static string N(float f) => f.ToString("0.####", CultureInfo.InvariantCulture);
        static string V(params float[] a) { var s = new string[a.Length]; for (int i = 0; i < a.Length; i++) s[i] = N(a[i]); return "[" + string.Join(", ", s) + "]"; }

        static string Box(string name, string mat, Vector3 pos, Vector3 scale) =>
            "{\"name\": \"" + name + "\", \"primitive\": \"cube\", \"materials\": [\"" + mat + "\"], \"pos\": " + V(pos.x, pos.y, pos.z)
            + ", \"scale\": " + V(scale.x, scale.y, scale.z) + ", \"colliders\": [{\"shape\": \"box\", \"size\": [1, 1, 1]}]}";

        static string Ball(string name, Vector3 pos, float size) =>
            "{\"name\": \"" + name + "\", \"primitive\": \"sphere\", \"materials\": [\"Chrome\"], \"pos\": " + V(pos.x, pos.y, pos.z)
            + ", \"scale\": " + V(size, size, size) + ", \"colliders\": [{\"shape\": \"sphere\", \"radius\": 0.5}]}";

        static string Lamp(Vector3 pos) => "{\"name\": \"Lamp\", \"pos\": " + V(pos.x, pos.y, pos.z) + ", \"light\": {\"type\": \"point\", \"intensity\": 2.5, \"range\": 14}}";

        /// <summary>the mirror room: 8 m wide, 10 m deep, 4 m high, red at +x, green at -x, gray at +z, blue at -z</summary>
        static List<string> MirrorRoomNodes()
        {
            return new List<string>
            {
                Box("Floor", "Gray", new Vector3(0f, -0.5f, 0f), new Vector3(9f, 1f, 11f)),
                Box("Ceiling", "Gray", new Vector3(0f, 4.5f, 0f), new Vector3(9f, 1f, 11f)),
                Box("Red Wall", "Red", new Vector3(4.25f, 2f, 0f), new Vector3(0.5f, 5f, 11f)),
                Box("Green Wall", "Green", new Vector3(-4.25f, 2f, 0f), new Vector3(0.5f, 5f, 11f)),
                Box("Back Wall", "Gray", new Vector3(0f, 2f, 5.25f), new Vector3(9f, 5f, 0.5f)),
                Box("Blue Wall", "Blue", new Vector3(0f, 2f, -5.25f), new Vector3(9f, 5f, 0.5f)),
                Ball("Chrome Ball", MirrorBall, 1.5f),
                Lamp(new Vector3(0f, 3.6f, -1f)),
            };
        }

        internal static readonly Vector3 MirrorBall = new Vector3(0f, 1.5f, 1f), LeftBall = new Vector3(-5f, 1.5f, 0f), RightBall = new Vector3(5f, 1.5f, 0f);

        static string Level(string id, string name, string spawn, string lighting, List<string> nodes) =>
            "{\"id\": \"" + id + "\", \"name\": \"" + name + "\", \"description\": \"TubeKit's lighting test.\", \"spawn\": {\"pos\": " + spawn + "},"
            + " \"vendo\": {\"pos\": [-3, 0, -4.4]}, \"ambient\": {\"color\": [0.35, 0.35, 0.35], \"intensity\": 1}, \"sky\": {\"color\": [0.2, 0.2, 0.2]},"
            + " \"surface\": \"Concrete_Solid\"" + (lighting != null ? ", \"lighting\": " + lighting : "") + ", \"nodes\": [\n    " + string.Join(",\n    ", nodes.ToArray()) + "]}";

        string WriteLightingPackage()
        {
            string folder = Path.Combine(Mod.Paths.EnsureCacheFolder(), "levels_test_lighting");
            Directory.CreateDirectory(folder);
            // the walls glow a little in their color, so their color does not hang on the lamp alone
            string items = "{\"format\": \"tubekit.items\", \"version\": 1, \"producer\": \"TubeKit's lighting test\", \"items\": [], \"materials\": [\n"
                           + "  {\"id\": \"Gray\", \"color\": [0.6, 0.6, 0.6], \"roughness\": 0.9},\n"
                           + "  {\"id\": \"Red\", \"color\": [0.9, 0.08, 0.06], \"roughness\": 0.9, \"emission\": [0.5, 0.03, 0.02]},\n"
                           + "  {\"id\": \"Green\", \"color\": [0.08, 0.85, 0.1], \"roughness\": 0.9, \"emission\": [0.03, 0.45, 0.04]},\n"
                           + "  {\"id\": \"Blue\", \"color\": [0.08, 0.15, 0.95], \"roughness\": 0.9, \"emission\": [0.03, 0.06, 0.5]},\n"
                           + "  {\"id\": \"Chrome\", \"color\": [1, 1, 1], \"roughness\": 0.04, \"metal\": 1}\n]}\n";

            var two = new List<string>
            {
                Box("Floor", "Gray", new Vector3(0f, -0.5f, 0f), new Vector3(21f, 1f, 9f)),
                Box("Ceiling", "Gray", new Vector3(0f, 4.5f, 0f), new Vector3(21f, 1f, 9f)),
                Box("Red End", "Red", new Vector3(-10.25f, 2f, 0f), new Vector3(0.5f, 5f, 9f)),
                Box("Red Side North", "Red", new Vector3(-5f, 2f, 4.25f), new Vector3(10f, 5f, 0.5f)),
                Box("Red Side South", "Red", new Vector3(-5f, 2f, -4.25f), new Vector3(10f, 5f, 0.5f)),
                Box("Green End", "Green", new Vector3(10.25f, 2f, 0f), new Vector3(0.5f, 5f, 9f)),
                Box("Green Side North", "Green", new Vector3(5f, 2f, 4.25f), new Vector3(10f, 5f, 0.5f)),
                Box("Green Side South", "Green", new Vector3(5f, 2f, -4.25f), new Vector3(10f, 5f, 0.5f)),
                Ball("Left Ball", LeftBall, 1.5f),
                Ball("Right Ball", RightBall, 1.5f),
                Lamp(new Vector3(-5f, 3.6f, -1f)),
                Lamp(new Vector3(5f, 3.6f, -1f)),
            };
            string mirrorProbe = "{\"reflections\": [{\"pos\": " + V(MirrorBall.x, MirrorBall.y, MirrorBall.z) + ", \"size\": [8, 4, 10], \"center\": [0, 0.5, -1], \"boxProjection\": true}]}";
            string twoProbes = "{\"reflections\": [{\"pos\": " + V(LeftBall.x, LeftBall.y, LeftBall.z) + ", \"size\": [10, 4, 8], \"center\": [0, 0.5, 0], \"boxProjection\": true, \"resolution\": 256},"
                               + " {\"pos\": " + V(RightBall.x, RightBall.y, RightBall.z) + ", \"size\": [10, 4, 8], \"center\": [0, 0.5, 0], \"boxProjection\": true, \"resolution\": 256}]}";
            string levels = "{\"format\": \"tubekit.levels\", \"version\": 2, \"producer\": \"TubeKit's lighting test\", \"levels\": [\n  "
                            + Level("TestMirror", "TubeKit Test Mirror Room", "[0, 0, -3]", mirrorProbe, MirrorRoomNodes()) + ",\n  "
                            + Level("TestTwoProbes", "TubeKit Test Two Probes", "[0, 0, -3]", twoProbes, two) + ",\n  "
                            + Level("TestNoProbes", "TubeKit Test No Probes", "[0, 0, -3]", null, MirrorRoomNodes()) + "\n]}\n";
            File.WriteAllText(Path.Combine(folder, "items.json"), items, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(folder, "levels.json"), levels, new UTF8Encoding(false));
            return folder;
        }

        // ------------------------------------------------------------------------------------------------ helpers

        static List<ReflectionProbe> TubeKitProbes()
        {
            var list = new List<ReflectionProbe>();
            foreach (var p in Resources.FindObjectsOfTypeAll<ReflectionProbe>())
                if (p != null && p.gameObject.scene.IsValid() && (p.name == EnvironmentProbeName || p.name.StartsWith(LevelProbeName, StringComparison.Ordinal))) list.Add(p);
            return list;
        }

        static int SceneProbes()
        {
            int n = 0;
            foreach (var p in Resources.FindObjectsOfTypeAll<ReflectionProbe>())
                if (p != null && p.gameObject.scene.IsValid()) n++;
            return n;
        }

        static string Describe(ReflectionProbe p) =>
            $"{p.name}: {(p.enabled ? "on" : "off")}, {p.mode}, {p.resolution}, at {p.transform.position}, size {p.size}, box {p.boxProjection}, importance {p.importance}, texture {(p.texture != null ? p.texture.width + "px" : "none")}";

        /// <summary>the mean color of a square of the picture just taken, in pixels from its top left, as 0 to 255</summary>
        static Color? Region(SelfTestRun run, string picture, int cx, int cy, int half)
        {
            string file = Path.Combine(run.OutputFolder ?? "", run.Suite + "_" + picture + ".png");
            Texture2D tex = null;
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!File.Exists(file) || !tex.LoadImage(File.ReadAllBytes(file))) return null;
                double r = 0, g = 0, b = 0;
                int n = 0;
                for (int y = cy - half; y <= cy + half; y++)
                    for (int x = cx - half; x <= cx + half; x++)
                    {
                        if (x < 0 || y < 0 || x >= tex.width || y >= tex.height) continue;
                        Color32 c = tex.GetPixel(x, tex.height - 1 - y);
                        r += c.r; g += c.g; b += c.b; n++;
                    }
                return n == 0 ? (Color?)null : new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
            }
            catch (Exception) { return null; }
            finally { if (tex != null) UnityEngine.Object.Destroy(tex); }
        }

        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        static string Rgb(Color? c) => c.HasValue ? $"({c.Value.r:F0}, {c.Value.g:F0}, {c.Value.b:F0})" : "none";

        /// <summary>how far one channel (0 red, 1 green, 2 blue) leads the other two</summary>
        static float Lead(Color c, int ch)
        {
            float v = c[ch], o1 = c[(ch + 1) % 3], o2 = c[(ch + 2) % 3];
            return v - Mathf.Max(o1, o2);
        }

        /// <summary>the picture's pixel radius of a ball of radius r seen from d meters with the vertical field of view fov (1600 x 900)</summary>
        static float BallPixels(float r, float d, float fov) => Mathf.Tan(Mathf.Asin(r / d)) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 450f;

        IEnumerator EnterLevel(SelfTestRun run, LevelHandle level)
        {
            yield return run.LoadLevel(level.ContentId);
            yield return Until(() => level.IsBuilt || level.FailReason != null, 30f);
            yield return run.WaitGame(1f);
            run.Check($"{level.Definition.Name} was built", level.IsBuilt, level.FailReason ?? "");
        }

        IEnumerator LeaveLevel(SelfTestRun run, LevelHandle level, bool flagBefore, int hubProbes)
        {
            yield return run.ReturnToHub();
            yield return Until(() => !level.IsCurrent, 30f);
            yield return run.WaitGame(1f);
            run.Check($"after {level.Definition.Name}, the game's setting for realtime reflection probes is as before", QualitySettings.realtimeReflectionProbes == flagBefore,
                      $"{QualitySettings.realtimeReflectionProbes}, {flagBefore} before");
            var left = TubeKitProbes();
            run.Check($"after {level.Definition.Name}, no reflection probe of TubeKit's is left in the Hub", left.Count == 0, left.Count == 0 ? "none" : string.Join("; ", left.ConvertAll(Describe).ToArray()));
            int now = SceneProbes();
            run.Check($"after {level.Definition.Name}, the Hub has as many reflection probes as before", now == hubProbes, $"{now}, {hubProbes} before");
        }

        /// <summary>the level's probes as TubeKit made them: the environment probe and the level's own, each rendered</summary>
        void CheckProbes(SelfTestRun run, int own)
        {
            var probes = TubeKitProbes();
            foreach (var p in probes) run.Log("probe " + Describe(p));
            var env = probes.Find(p => p.name == EnvironmentProbeName);
            run.Check("the level has the environment probe", env != null && env.enabled && env.isActiveAndEnabled, env != null ? Describe(env) : "none");
            run.Check("the environment probe was rendered", env != null && env.texture != null, env != null ? Describe(env) : "none");
            int mine = probes.FindAll(p => p.name.StartsWith(LevelProbeName, StringComparison.Ordinal) && p.enabled && p.texture != null).Count;
            run.Check($"the level's own {own} reflection probe(s) were rendered", mine == own, mine + " rendered");
            run.Check("the game's setting for realtime reflection probes is on in the level", QualitySettings.realtimeReflectionProbes);
        }

        /// <summary>switches every probe of TubeKit's on or off, for a picture without them</summary>
        static void ProbesOn(bool on)
        {
            foreach (var p in TubeKitProbes()) p.enabled = on;
        }

        // ------------------------------------------------------------------------------------------------ the suite

        IEnumerator Lighting(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            yield return run.WaitGame(2f);
            bool flag = QualitySettings.realtimeReflectionProbes;
            int hubProbes = SceneProbes();
            run.Log($"in the Hub: realtime reflection probes {flag}, {hubProbes} reflection probes");
            run.Check("the lighting package was read with nothing left out", LightingFile != null && LightingFile.Status.IsAvailable && LightingFile.Skipped.Count == 0 && LightingFile.Levels.Count == 3,
                      LightingFile == null ? "not written" : $"{LightingFile.Status}, {LightingFile.Levels.Count} levels, {LightingFile.Skipped.Count} left out");
            if (Mirror == null || TwoProbes == null || NoProbes == null) yield break;

            // ---------------------------------------------------------------------------------------- the mirror room
            run.Stage("the mirror room", 360f);
            yield return EnterLevel(run, Mirror);
            if (Mirror.IsBuilt)
            {
                CheckProbes(run, 1);
                yield return MirrorPictures(run, "mirror", true);
            }
            yield return LeaveLevel(run, Mirror, flag, hubProbes);

            // ---------------------------------------------------------------------------------------- two probes
            run.Stage("two probes, box projected", 360f);
            yield return EnterLevel(run, TwoProbes);
            if (TwoProbes.IsBuilt)
            {
                CheckProbes(run, 2);
                const float d = 2.5f, fov = 40f;
                int rad = Mathf.RoundToInt(BallPixels(0.75f, d, fov));
                yield return run.Picture("two_left", LeftBall + new Vector3(0f, 0f, -d), LeftBall, fov);
                var left = Region(run, "two_left", 800, 450, rad / 2);
                yield return run.Picture("two_right", RightBall + new Vector3(0f, 0f, -d), RightBall, fov);
                var right = Region(run, "two_right", 800, 450, rad / 2);
                run.Log($"two probes: the left ball {Rgb(left)}, the right ball {Rgb(right)}");
                if (left.HasValue && right.HasValue)
                {
                    float lr = left.Value.r - left.Value.g, rr = right.Value.r - right.Value.g;
                    run.Check("the ball in the red half reflects red, the one in the green half green: each takes its own probe", lr > rr + 2f * ColorLead && lr > 0f && rr < 0f,
                              $"red minus green: left {lr:F0}, right {rr:F0}");
                }
                else run.Check("the two pictures were read", false);
            }
            yield return LeaveLevel(run, TwoProbes, flag, hubProbes);

            // ---------------------------------------------------------------------------------------- no probes
            run.Stage("no probe of the level's own", 360f);
            yield return EnterLevel(run, NoProbes);
            if (NoProbes.IsBuilt)
            {
                CheckProbes(run, 0);
                yield return MirrorPictures(run, "none", false);
            }
            yield return LeaveLevel(run, NoProbes, flag, hubProbes);

            // ---------------------------------------------------------------------------------------- the sky
            run.Stage("the BC6H gate", 360f);
            yield return Gate(run);
            if (Floor.IsCurrent) yield return LeaveLevel(run, Floor, flag, hubProbes);
            run.Stage("a sky exported by TubeKit for Unity", 360f);
            if (GateSky == null) run.Check("the gate's sky level is beside the DLL (lighting_gate\\sky_package)", false, GateFolder);
            else
            {
                yield return EnterLevel(run, GateSky);
                if (GateSky.IsBuilt) yield return ExportedSky(run);
                yield return LeaveLevel(run, GateSky, flag, hubProbes);
            }

            // ---------------------------------------------------------------------------------------- lightmaps
            run.Stage("a real bake, non-directional", 420f);
            var hubMaps = LightmapsNow();
            if (Bake == null) run.Check("the bake's level is beside the DLL (lighting_bake\\flat)", false, BakeFolder);
            else
            {
                yield return EnterLevel(run, Bake);
                if (Bake.IsBuilt) yield return Baked(run, "bake", Path.Combine(BakeFolder, "flat"), false, hubMaps.Count);
                yield return LeaveLevel(run, Bake, flag, hubProbes);
                CheckHubLightmaps(run, hubMaps, Bake);
            }
            run.Stage("a real bake, directional", 420f);
            if (BakeDir == null) run.Check("the bake's level is beside the DLL (lighting_bake\\directional)", false, BakeFolder);
            else
            {
                yield return EnterLevel(run, BakeDir);
                if (BakeDir.IsBuilt) yield return Baked(run, "bakedir", Path.Combine(BakeFolder, "directional"), true, hubMaps.Count);
                yield return LeaveLevel(run, BakeDir, flag, hubProbes);
                CheckHubLightmaps(run, hubMaps, BakeDir);
            }

            // ---------------------------------------------------------------------------------------- older levels
            if (Yard != null)
            {
                run.Stage("the yard, a level of format 1", 360f);
                yield return EnterLevel(run, Yard);
                if (Yard.IsBuilt) CheckProbes(run, 0);
                yield return LeaveLevel(run, Yard, flag, hubProbes);
            }
            run.Stage("the floor, a level built in code", 360f);
            yield return EnterLevel(run, Floor);
            if (Floor.IsBuilt) CheckProbes(run, 0);
            yield return LeaveLevel(run, Floor, flag, hubProbes);
        }

        /// <summary>
        /// The chrome ball of the mirror room from 3 m in front, with the probes on and off. With its own probe the ball's
        /// sides take the side walls' colors and its middle the blue wall behind the camera. With the environment probe
        /// alone the colors are there, seen from the start, so only the sides are checked.
        /// </summary>
        IEnumerator MirrorPictures(SelfTestRun run, string name, bool own)
        {
            const float d = 3f, fov = 40f;
            var from = MirrorBall + new Vector3(0f, 0f, -d);
            int rad = Mathf.RoundToInt(BallPixels(0.75f, d, fov));
            // the side walls show near the rim (at 0.6 to 0.97 of the radius with the environment probe alone, wider with box projection)
            int off = Mathf.RoundToInt(rad * 0.85f), half = Mathf.Max(4, rad / 16);
            yield return run.Picture(name + "_on", from, MirrorBall, fov);
            var right = Region(run, name + "_on", 800 + off, 450, half);
            var left = Region(run, name + "_on", 800 - off, 450, half);
            var mid = Region(run, name + "_on", 800, 450, half);
            var all = Region(run, name + "_on", 800, 450, rad / 2);
            ProbesOn(false);
            yield return run.WaitGame(0.2f);
            yield return run.Picture(name + "_off", from, MirrorBall, fov);
            var allOff = Region(run, name + "_off", 800, 450, rad / 2);
            ProbesOn(true);
            run.Log($"{name}: the ball's right {Rgb(right)}, left {Rgb(left)}, middle {Rgb(mid)}, whole {Rgb(all)}; with the probes off {Rgb(allOff)}");
            if (!(right.HasValue && left.HasValue && mid.HasValue && all.HasValue && allOff.HasValue))
            {
                run.Check("the pictures of the ball were read", false);
                yield break;
            }
            run.Check("the chrome ball is not black", Lum(all.Value) > 25f, $"brightness {Lum(all.Value):F0} of 255");
            run.Check("the ball is brighter with the probes than without: its light is their reflection", Lum(all.Value) > Lum(allOff.Value) + ProbeGain,
                      $"{Lum(all.Value):F0} with, {Lum(allOff.Value):F0} without");
            run.Check("the ball's right side reflects the red wall", Lead(right.Value, 0) > ColorLead, $"{Rgb(right)}, red leads by {Lead(right.Value, 0):F0}");
            run.Check("the ball's left side reflects the green wall", Lead(left.Value, 1) > ColorLead, $"{Rgb(left)}, green leads by {Lead(left.Value, 1):F0}");
            if (own) run.Check("the ball's middle reflects the blue wall behind the camera", Lead(mid.Value, 2) > ColorLead, $"{Rgb(mid)}, blue leads by {Lead(mid.Value, 2):F0}");
        }

        // ------------------------------------------------------------------------------------------------ the sky

        /// <summary>the gate's pattern, as LightingGate.cs in Unity makes it: 64 x 64 a face</summary>
        internal static class GatePattern
        {
            internal const int Size = 64;
            internal static readonly Color[] FaceColors =
            {
                new Color(2f, 0.2f, 0.2f), new Color(0.2f, 2f, 2f), new Color(0.2f, 0.2f, 2f),
                new Color(2f, 2f, 0.2f), new Color(0.2f, 2f, 0.2f), new Color(2f, 0.2f, 2f),
            };

            internal static ushort[] Face(int f)
            {
                var a = new ushort[Size * Size * 4];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float m = 0.25f + 1.75f * x / (Size - 1);
                        var c = x < Size / 4 && y < Size / 4 ? new Color(4f, 4f, 4f) : FaceColors[f] * m;
                        int o = (y * Size + x) * 4;
                        a[o] = Mathf.FloatToHalf(c.r); a[o + 1] = Mathf.FloatToHalf(c.g); a[o + 2] = Mathf.FloatToHalf(c.b); a[o + 3] = Mathf.FloatToHalf(1f);
                    }
                return a;
            }
        }

        /// <summary>the directions the sky pictures look: each face's middle, from 1.7 m above the floor</summary>
        static readonly (string name, Vector3 dir, int face)[] SkyViews =
        {
            ("px", Vector3.right, 0), ("nx", Vector3.left, 1), ("pz", Vector3.forward, 4), ("nz", Vector3.back, 5), ("up", Vector3.up + Vector3.forward * 0.01f, 2),
        };

        /// <summary>the mean color of the picture's upper part, 0 to 255: sky only, above the floor's far edge</summary>
        static Color? Whole(SelfTestRun run, string picture) => Region(run, picture, 800, 200, 170);

        /// <summary>which way the +X face's brightness rises in the gate's half float sky (made in the game, the truth): +1 toward -Z, -1 toward +Z, 0 unknown</summary>
        internal int GateRises;

        /// <summary>the +X face's two sides, 0 to 255: toward +Z, then toward -Z</summary>
        IEnumerator Sides(SelfTestRun run, string prefix, Action<float, float> done)
        {
            var eye = new Vector3(0f, 1.7f, 0f);
            yield return run.Picture(prefix + "_px_towardpz", eye, eye + (Vector3.right + Vector3.forward * 0.6f) * 10f, 30f);
            var a = Whole(run, prefix + "_px_towardpz");
            yield return run.Picture(prefix + "_px_towardnz", eye, eye + (Vector3.right + Vector3.back * 0.6f) * 10f, 30f);
            var b = Whole(run, prefix + "_px_towardnz");
            done(a.HasValue ? Lum(a.Value) : -1f, b.HasValue ? Lum(b.Value) : -1f);
        }

        static int Dominant(Color c) => c.r >= c.g && c.r >= c.b ? 0 : c.g >= c.b ? 1 : 2;

        /// <summary>
        /// which channels the face's color leads with: red, green, blue, or two of them, measured above the lowest channel
        /// (the game's tonemapping pales a bright color toward white, so a channel counts by how far it stands out)
        /// </summary>
        static string Channels(Color c)
        {
            float low = Mathf.Min(c.r, c.g, c.b), top = Mathf.Max(c.r, c.g, c.b) - low;
            if (top <= 1e-4f) return "";
            return (c.r - low > top * 0.5f ? "r" : "") + (c.g - low > top * 0.5f ? "g" : "") + (c.b - low > top * 0.5f ? "b" : "");
        }

        IEnumerator SkyPictures(SelfTestRun run, string prefix, Vector3 eye, Dictionary<string, Color> into)
        {
            foreach (var v in SkyViews)
            {
                yield return run.Picture(prefix + "_" + v.name, eye, eye + v.dir * 10f, 60f);
                var c = Whole(run, prefix + "_" + v.name);
                if (c.HasValue) into[v.name] = c.Value;
            }
        }

        /// <summary>
        /// The BC6H gate, in the floor level (open sky): the gate's BC6H cubemap and the same pattern in half floats made
        /// here, each on the game's cubemap sky shader, pictured the same way. They must match, and each face must show
        /// its own color. A gray or black sky fails both
        /// </summary>
        IEnumerator Gate(SelfTestRun run)
        {
            string file = Path.Combine(GateFolder ?? "", "sky_bc6h.f45c");
            if (!File.Exists(file))
            {
                run.Check("the gate's BC6H sky is beside the DLL (lighting_gate\\sky_bc6h.f45c)", false, file);
                yield break;
            }
            yield return EnterLevel(run, Floor);
            if (!Floor.IsBuilt) yield break;
            var hold = Mod.Bundles.HoldGameShader("Skybox/Cubemap");
            run.Check("the game's cubemap sky shader is there", hold.Shader != null, hold.Source);
            if (hold.Shader == null) yield break;
            var bc6h = Mod.Import.Cubemap(File.ReadAllBytes(file), "TubeKit gate BC6H");
            run.Check("the BC6H cubemap loads", bc6h != null, bc6h != null ? bc6h.graphicsFormat.ToString() : "null");
            var half = new Cubemap(GatePattern.Size, TextureFormat.RGBAHalf, false) { name = "TubeKit gate half" };
            for (int f = 0; f < 6; f++) half.SetPixelData(GatePattern.Face(f), 0, (CubemapFace)f);
            half.Apply(false, true);
            var mat = new Material(hold.Shader) { name = "TubeKit gate sky" };
            var head = HeadCamera != null ? HeadCamera : Camera.main;
            var sky0 = RenderSettings.skybox;
            var clear0 = head != null ? head.clearFlags : CameraClearFlags.SolidColor;
            var a = new Dictionary<string, Color>();
            var b = new Dictionary<string, Color>();
            try
            {
                RenderSettings.skybox = mat;
                if (head != null) head.clearFlags = CameraClearFlags.Skybox;
                var eye = new Vector3(0f, 1.7f, 0f);
                mat.SetTexture("_Tex", half);
                yield return SkyPictures(run, "gate_half", eye, a);
                float towardPz = -1f, towardNz = -1f;
                yield return Sides(run, "gate_half", (x, y) => { towardPz = x; towardNz = y; });
                GateRises = towardPz < 0f || towardNz < 0f || Mathf.Abs(towardPz - towardNz) < 10f ? 0 : towardNz > towardPz ? 1 : -1;
                run.Log($"the gate's half float sky: the +X face is {towardPz:F0} toward +Z and {towardNz:F0} toward -Z");
                if (bc6h != null)
                {
                    mat.SetTexture("_Tex", bc6h);
                    yield return SkyPictures(run, "gate_bc6h", eye, b);
                }
            }
            finally
            {
                RenderSettings.skybox = sky0;
                if (head != null) head.clearFlags = clear0;
                UnityEngine.Object.Destroy(mat);
                UnityEngine.Object.Destroy(half);
                if (bc6h != null) UnityEngine.Object.Destroy(bc6h);
                hold.Release();
            }
            foreach (var v in SkyViews)
            {
                if (!a.TryGetValue(v.name, out var ca)) { run.Check("the half float sky picture " + v.name + " was read", false); continue; }
                string want = Channels(GatePattern.FaceColors[v.face]);
                run.Check($"the half float sky toward {v.name} shows its face's color ({want})", Channels(ca) == want, Rgb(ca));
                if (!b.TryGetValue(v.name, out var cb)) { run.Check("the BC6H sky picture " + v.name + " was read", false); continue; }
                float d = Mathf.Max(Mathf.Abs(ca.r - cb.r), Mathf.Abs(ca.g - cb.g), Mathf.Abs(ca.b - cb.b));
                run.Check($"THE BC6H GATE: the BC6H sky toward {v.name} draws as the half float one", d <= 6f && Channels(cb) == want, $"BC6H {Rgb(cb)}, half {Rgb(ca)}, {d:F1} apart, at most 6");
            }
        }

        /// <summary>
        /// The sky TubeKit for Unity exported: the camera clears to it, each direction shows its face's color, the +X
        /// face is brighter toward its right side (its -Z side) as the pattern is, and the ambient light is the level's
        /// </summary>
        IEnumerator ExportedSky(SelfTestRun run)
        {
            var head = HeadCamera != null ? HeadCamera : Camera.main;
            run.Check("the head camera clears to the sky", head != null && head.clearFlags == CameraClearFlags.Skybox, head != null ? head.clearFlags.ToString() : "no camera");
            var sky = RenderSettings.skybox;
            run.Check("the level's sky is on the game's cubemap sky shader", sky != null && sky.shader != null && sky.shader.name == "Skybox/Cubemap",
                      sky != null ? sky.name + " on " + (sky.shader != null ? sky.shader.name : "none") : "none");
            var tex = sky != null && sky.HasProperty("_Tex") ? sky.GetTexture("_Tex") : null;
            run.Check("its cubemap is BC6H, 512 a face", tex != null && tex.width == 512 && tex.graphicsFormat == UnityEngine.Experimental.Rendering.GraphicsFormat.RGB_BC6H_UFloat,
                      tex != null ? tex.width + " " + tex.graphicsFormat : "none");
            var got = new Dictionary<string, Color>();
            yield return SkyPictures(run, "sky", new Vector3(0f, 1.7f, 0f), got);
            foreach (var v in SkyViews)
            {
                string want = Channels(GatePattern.FaceColors[v.face]);
                run.Check($"the sky toward {v.name} shows its face's color ({want})", got.TryGetValue(v.name, out var c) && Channels(c) == want, got.ContainsKey(v.name) ? Rgb(got[v.name]) : "no picture");
            }
            // the pattern grows brighter across each face: the same way as the gate's half float sky made in the game, so
            // the exported faces are neither mirrored nor upside down
            float pz = -1f, nz = -1f;
            yield return Sides(run, "sky", (x, y) => { pz = x; nz = y; });
            int rises = pz < 0f || nz < 0f || Mathf.Abs(pz - nz) < 10f ? 0 : nz > pz ? 1 : -1;
            run.Check("the +X face grows brighter the same way as the gate's sky made in the game: it is not mirrored", GateRises != 0 && rises == GateRises,
                      $"toward +Z {pz:F0}, toward -Z {nz:F0}; the gate's way {GateRises}");
            var amb = RenderSettings.ambientProbe;
            // the gate's sky is bright (about 1 in linear light) and differs by direction (blue above, yellow below):
            // TubeKit's flat gray has a far smaller first coefficient and no directional ones
            float dc = (amb[0, 0] + amb[1, 0] + amb[2, 0]) / 3f;
            float dir = 0f;
            for (int ch = 0; ch < 3; ch++) for (int k = 1; k < 4; k++) dir += Mathf.Abs(amb[ch, k]);
            run.Check("the ambient light is the one Unity computed from the sky, not TubeKit's flat gray", dc > 0.5f && dir > 0.05f,
                      $"first {amb[0, 0]:F3} {amb[1, 0]:F3} {amb[2, 0]:F3}, directional {dir:F3}");
        }

        // ------------------------------------------------------------------------------------------------ lightmaps

        /// <summary>the scene's lightmaps now: each color map's name, then the mode</summary>
        static List<string> LightmapsNow()
        {
            var l = new List<string>();
            foreach (var d in LightmapSettings.lightmaps ?? new LightmapData[0])
                l.Add(d != null && d.lightmapColor != null ? d.lightmapColor.name : "none");
            l.Add("mode " + LightmapSettings.lightmapsMode);
            return l;
        }

        void CheckHubLightmaps(SelfTestRun run, List<string> before, LevelHandle level)
        {
            var now = LightmapsNow();
            run.Check($"after {level.Definition.Name}, the Hub's lightmaps and their mode are as before", string.Join("|", now.ToArray()) == string.Join("|", before.ToArray()),
                      $"{string.Join(", ", now.ToArray())}; before {string.Join(", ", before.ToArray())}");
            run.Check($"after {level.Definition.Name}, no lightmap of the level is left", !now.Exists(n => n.StartsWith("TubeKit lightmap", StringComparison.Ordinal)));
        }

        /// <summary>a reference point of the bake: where it is, and the lightmap's own light there (linear)</summary>
        sealed class BakePoint
        {
            internal string Object;
            internal Vector3 Pos;
            internal Color Light;
        }

        /// <summary>reference.json's points, read with the plain parsing it needs (its own fixed layout)</summary>
        static List<BakePoint> BakePoints(string folder)
        {
            var list = new List<BakePoint>();
            string file = Path.Combine(folder, "reference.json");
            if (!File.Exists(file)) return list;
            foreach (var line in File.ReadAllLines(file))
            {
                int o = line.IndexOf("\"object\": \"", StringComparison.Ordinal);
                if (o < 0) continue;
                var p = new BakePoint { Object = line.Substring(o + 11, line.IndexOf('"', o + 11) - o - 11) };
                var pos = Numbers(line, "\"pos\": [");
                var lm = Numbers(line, "\"lightmap\": [");
                if (pos == null || lm == null) continue;
                p.Pos = new Vector3(pos[0], pos[1], pos[2]);
                p.Light = new Color(lm[0], lm[1], lm[2], 1f);
                list.Add(p);
            }
            return list;
        }

        internal static float[] Numbers(string line, string key)
        {
            int o = line.IndexOf(key, StringComparison.Ordinal);
            if (o < 0) return null;
            o += key.Length;
            int e = line.IndexOf(']', o);
            var parts = line.Substring(o, e - o).Split(',');
            var a = new float[parts.Length];
            for (int i = 0; i < a.Length; i++) a[i] = float.Parse(parts[i].Trim(), CultureInfo.InvariantCulture);
            return a;
        }

        /// <summary>where a world point lands on a picture taken by run.Picture from a point toward another (1600 x 900), in pixels from the top left</summary>
        static Vector2 OnPicture(Vector3 from, Vector3 lookAt, float fov, Vector3 p)
        {
            var f = (lookAt - from).normalized;
            var right = Vector3.Cross(Vector3.up, f).normalized;
            var up = Vector3.Cross(f, right);
            var d = p - from;
            float z = Vector3.Dot(d, f), t = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float nx = Vector3.Dot(d, right) / z / (t * 1600f / 900f), ny = Vector3.Dot(d, up) / z / t;
            return new Vector2((nx + 1f) * 0.5f * 1600f, (1f - ny) * 0.5f * 900f);
        }

        /// <summary>a picture's color (sRGB, 0 to 255) in linear light, 0 to 1, as a lightmap's values are</summary>
        static Color Linear(Color c) => new Color(Mathf.GammaToLinearSpace(c.r / 255f), Mathf.GammaToLinearSpace(c.g / 255f), Mathf.GammaToLinearSpace(c.b / 255f), 1f);

        static Vector3 Chroma(Color c)
        {
            float s = c.r + c.g + c.b;
            return s <= 1e-5f ? Vector3.zero : new Vector3(c.r / s, c.g / s, c.b / s);
        }

        /// <summary>
        /// A baked level as it stands: its lightmaps after the scene's own, its walls lightmapped, and at each reference
        /// point the picture's hue near the lightmap's own. The same picture with the lightmaps switched off loses the hues.
        /// In the non-directional one, the gate's BC6H lightmap draws as the same pattern in half floats
        /// </summary>
        IEnumerator Baked(SelfTestRun run, string name, string folder, bool directional, int sceneMaps)
        {
            var maps = LightmapSettings.lightmaps ?? new LightmapData[0];
            int mine = 0;
            for (int i = sceneMaps; i < maps.Length; i++) if (maps[i] != null && maps[i].lightmapColor != null && maps[i].lightmapColor.name.StartsWith("TubeKit lightmap", StringComparison.Ordinal)) mine++;
            run.Log($"lightmaps: {maps.Length} in the scene, {mine} of the level's, mode {LightmapSettings.lightmapsMode}");
            run.Check("the level's lightmaps come after the scene's own", mine > 0 && maps.Length >= mine, $"{mine} of {maps.Length}");
            run.Check("the lightmaps' mode is the bake's", LightmapSettings.lightmapsMode == (directional ? LightmapsMode.CombinedDirectional : LightmapsMode.NonDirectional), LightmapSettings.lightmapsMode.ToString());
            if (mine > 0)
            {
                var c = maps[maps.Length - 1].lightmapColor;
                run.Check("a color map is BC6H, linear", c.format == TextureFormat.BC6H, c.format + " " + c.width + "x" + c.height);
                if (directional) run.Check("each lightmap has its direction map", maps[maps.Length - 1].lightmapDir != null);
            }
            var walls = new List<Renderer>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name.EndsWith("Wall", StringComparison.Ordinal) || r.name == "Floor") walls.Add(r);
            int lit = walls.FindAll(r => r.lightmapIndex >= sceneMaps && r.lightmapIndex < maps.Length).Count;
            run.Check("the floor and the three walls are lightmapped in the level's lightmaps", lit >= 4, $"{lit} of {walls.Count}");

            var points = BakePoints(folder);
            run.Check("the bake's reference points were read", points.Count >= 5, points.Count + " points");
            var from = new Vector3(0f, 1.6f, -4f);
            var at = new Vector3(0f, 1.8f, 6f);
            const float fov = 75f;
            yield return run.Picture(name + "_on", from, at, fov);
            float brightness = run.LastPictureBrightness;
            var on = new List<Color?>();
            foreach (var p in points)
            {
                var px = OnPicture(from, at, fov, p.Pos);
                on.Add(Region(run, name + "_on", Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 4));
            }
            // the same view with the level's lightmaps swapped for a flat green one: the bake has no green, and the light
            // probes (which carry the same bake, so a wall without its lightmap stays lit in its colors) and the ambient
            // light have none either, so a point turns green only when its lightmap is what draws there
            var green = new Texture2D(4, 4, TextureFormat.RGBAHalf, false, true) { name = "TubeKit test green lightmap" };
            var gpx = new ushort[4 * 4 * 4];
            for (int k = 0; k < 16; k++) { gpx[4 * k] = Mathf.FloatToHalf(0f); gpx[4 * k + 1] = Mathf.FloatToHalf(0.8f); gpx[4 * k + 2] = Mathf.FloatToHalf(0f); gpx[4 * k + 3] = Mathf.FloatToHalf(1f); }
            green.SetPixelData(gpx, 0);
            green.Apply(false, true);
            var real = new Texture2D[maps.Length];
            for (int k = sceneMaps; k < maps.Length; k++) { real[k] = maps[k].lightmapColor; maps[k].lightmapColor = green; }
            LightmapSettings.lightmaps = maps;
            yield return run.WaitGame(0.2f);
            yield return run.Picture(name + "_green", from, at, fov);
            var off = new List<Color?>();
            foreach (var p in points)
            {
                var px = OnPicture(from, at, fov, p.Pos);
                off.Add(Region(run, name + "_green", Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 4));
            }
            for (int k = sceneMaps; k < maps.Length; k++) maps[k].lightmapColor = real[k];
            LightmapSettings.lightmaps = maps;
            UnityEngine.Object.Destroy(green);

            int match = 0, turned = 0;
            var misses = new List<string>();
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (!on[i].HasValue || !off[i].HasValue) continue;
                var want = Chroma(p.Light);
                // the picture is sRGB, the lightmap linear: the hue is compared in linear light
                var got = Chroma(Linear(on[i].Value));
                float d = (want - got).magnitude;
                run.Log($"point {i} on {p.Object} at {p.Pos}: lightmap {p.Light.r:F2} {p.Light.g:F2} {p.Light.b:F2} (hue {want.x:F2} {want.y:F2} {want.z:F2}), drawn {Rgb(on[i])} (hue in linear light {got.x:F2} {got.y:F2} {got.z:F2}), with a green lightmap {Rgb(off[i])}, {d:F2} apart");
                if (d <= 0.15f) match++;
                else misses.Add($"point {i} on {p.Object}: lightmap hue {want.x:F2} {want.y:F2} {want.z:F2}, drawn {Rgb(on[i])} (hue {got.x:F2} {got.y:F2} {got.z:F2}), {d:F2} apart");
                if (Lead(off[i].Value, 1) > ColorLead) turned++;
            }
            run.Check("at the reference points the drawn hue is the lightmap's (within 0.15, in linear light)", points.Count > 0 && match >= points.Count - 1,
                      $"{match} of {points.Count}" + (misses.Count > 0 ? ": " + string.Join("; ", misses.ToArray()) : ""));
            run.Check("with a green lightmap in the level's lightmaps' place, every reference point turns green: the lightmap is what draws there", points.Count > 0 && turned == points.Count,
                      $"{turned} of {points.Count} green-led");
            if (directional) run.Check("the directional level is not blown out to white", brightness < 200f && brightness > 5f, $"brightness {brightness:F0}");
            yield return ProbesOf(run, name, folder);
            if (!directional) yield return LightmapGate(run, maps.Length - 1);
        }

        /// <summary>the bake's light at the two gray balls, from reference.json</summary>
        static List<KeyValuePair<Vector3, float[]>> BakeProbes(string folder)
        {
            var list = new List<KeyValuePair<Vector3, float[]>>();
            string file = Path.Combine(folder, "reference.json");
            if (!File.Exists(file)) return list;
            foreach (var line in File.ReadAllLines(file))
            {
                var sh = Numbers(line, "\"sh\": [");
                var pos = Numbers(line, "\"pos\": [");
                if (sh == null || pos == null || sh.Length != 27) continue;
                list.Add(new KeyValuePair<Vector3, float[]>(new Vector3(pos[0], pos[1], pos[2]), sh));
            }
            return list;
        }

        /// <summary>
        /// the level's light probes: the scene's probes give the bake's light at the balls, the balls are drawn in it, and
        /// a ball moved to the other's place takes the other's light
        /// </summary>
        IEnumerator ProbesOf(SelfTestRun run, string name, string folder)
        {
            var refs = BakeProbes(folder);
            run.Check("the bake's light at the two balls was read", refs.Count == 2, refs.Count + " points");
            if (refs.Count != 2) yield break;
            run.Log($"light probes in the scene: {(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}");
            foreach (var r in refs)
            {
                LightProbes.GetInterpolatedProbe(r.Key, null, out var sh);
                float worst = 0f, scale = 0.02f;
                for (int ch = 0; ch < 3; ch++) scale = Mathf.Max(scale, Mathf.Abs(r.Value[ch * 9]));
                for (int ch = 0; ch < 3; ch++)
                    for (int k = 0; k < 9; k++) worst = Mathf.Max(worst, Mathf.Abs(sh[ch, k] - r.Value[ch * 9 + k]));
                run.Check($"the light probes give the bake's light at {r.Key}", worst <= 0.1f * scale,
                          $"first coefficients {sh[0, 0]:F3} {sh[1, 0]:F3} {sh[2, 0]:F3}, the bake's {r.Value[0]:F3} {r.Value[9]:F3} {r.Value[18]:F3}, worst {worst:F4} of {scale:F3}");
            }
            GameObject redBall = null, blueBall = null;
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name == "Red Ball") redBall = r.gameObject;
                if (r.name == "Blue Ball") blueBall = r.gameObject;
            }
            run.Check("the two balls are there, not lightmapped", redBall != null && blueBall != null && redBall.GetComponent<Renderer>().lightmapIndex < 0);
            if (redBall == null || blueBall == null) yield break;
            var red = redBall.transform.position;
            var blue = blueBall.transform.position;
            var eye = new Vector3(0f, 1.6f, -4f);
            var look = new Vector3(0f, 1.2f, 2f);
            // the light the level's probes give each ball where it stands, seen from the camera: its hue is what the
            // picture must show (the balls are gray), whatever the bake
            var wantRed = Chroma(ProbeLight(red, eye, redBall.GetComponent<Renderer>()));
            var wantBlue = Chroma(ProbeLight(blue, eye, blueBall.GetComponent<Renderer>()));
            yield return run.Picture(name + "_balls", eye, look, 60f);
            var r0 = BallColor(run, name + "_balls", eye, look, red);
            var b0 = BallColor(run, name + "_balls", eye, look, blue);
            // the red ball goes to the blue one's place, and the blue one far below
            redBall.transform.position = blue;
            blueBall.transform.position = blue + Vector3.down * 50f;
            yield return run.WaitGame(0.3f);
            yield return run.Picture(name + "_ball_moved", eye, look, 60f);
            var r1 = BallColor(run, name + "_ball_moved", eye, look, blue);
            redBall.transform.position = red;
            blueBall.transform.position = blue;
            run.Log($"balls: red {Rgb(r0)}, blue {Rgb(b0)}, the red ball at the blue one's place {Rgb(r1)}");
            if (!r0.HasValue || !b0.HasValue || !r1.HasValue) { run.Check("the balls' pictures were read", false); yield break; }
            float dr = (Chroma(Linear(r0.Value)) - wantRed).magnitude, db = (Chroma(Linear(b0.Value)) - wantBlue).magnitude;
            // lit: the brightest channel, as a saturated red or blue has little luminance
            run.Check("each ball is lit, not black", Top(r0.Value) > 20f && Top(b0.Value) > 20f, $"{Rgb(r0)}, {Rgb(b0)}, the brightest channel at least 20 of 255");
            // and as bright as the probes say: a white ball that is not metal shows its albedo times the probes' light
            // toward the camera (the game's tonemapping bends this a little, so a factor of 0.6 to 1.6 is allowed)
            float er = Top(Mul(ProbeLight(red, eye, redBall.GetComponent<Renderer>()), BallAlbedo)), eb = Top(Mul(ProbeLight(blue, eye, blueBall.GetComponent<Renderer>()), BallAlbedo));
            float gr = Top(Linear(r0.Value)), gb = Top(Linear(b0.Value));
            run.Check("each ball is as bright as its light probes say (0.6 to 1.6 times, in linear light): the probes are not dimmed",
                      er > 0f && eb > 0f && gr / er >= 0.6f && gr / er <= 1.6f && gb / eb >= 0.6f && gb / eb <= 1.6f,
                      $"by the red lamp {gr:F3} drawn, {er:F3} from the probes ({gr / Mathf.Max(er, 1e-6f):F2} times); by the blue lamp {gb:F3}, {eb:F3} ({gb / Mathf.Max(eb, 1e-6f):F2} times)");
            run.Check("each ball shows the hue its light probes give where it stands (within 0.15, in linear light)", dr <= 0.15f && db <= 0.15f,
                      $"by the red lamp {Rgb(r0)}, {dr:F2} from the probes' {Hue(wantRed)}; by the blue lamp {Rgb(b0)}, {db:F2} from {Hue(wantBlue)}");
            float dNew = (Chroma(Linear(r1.Value)) - wantBlue).magnitude, dOld = (Chroma(Linear(r1.Value)) - wantRed).magnitude;
            bool apart = (wantRed - wantBlue).magnitude > 0.1f;
            run.Check("a ball moved to the other place takes the light of its new place: the level's probes light it where it stands",
                      dNew <= 0.15f && (!apart || dNew < dOld), $"{Rgb(r1)}, {dNew:F2} from the new place's {Hue(wantBlue)}, {dOld:F2} from the old place's {Hue(wantRed)}");
        }

        /// <summary>the light of the scene's probes at a place, on the side that faces the eye, in linear light</summary>
        static Color ProbeLight(Vector3 at, Vector3 eye, Renderer r)
        {
            LightProbes.GetInterpolatedProbe(at, r, out var sh);
            var res = new Color[1];
            sh.Evaluate(new[] { (eye - at).normalized }, res);
            return new Color(Mathf.Max(0f, res[0].r), Mathf.Max(0f, res[0].g), Mathf.Max(0f, res[0].b), 1f);
        }

        /// <summary>the balls' albedo in linear light: white 0.85, metal 0, as LightingBakeBatch makes them</summary>
        static readonly float BallAlbedo = Mathf.GammaToLinearSpace(0.85f);

        static float Top(Color c) => Mathf.Max(c.r, c.g, c.b);
        static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        static string Hue(Vector3 h) => $"({h.x:F2}, {h.y:F2}, {h.z:F2})";

        static Color? BallColor(SelfTestRun run, string pic, Vector3 from, Vector3 look, Vector3 at)
        {
            var px = OnPicture(from, look, 60f, at);
            return Region(run, pic, Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 12);
        }

        /// <summary>the gate's lightmap: Unity's BC6H against the same pattern in half floats made here, in the level's last lightmap's place</summary>
        IEnumerator LightmapGate(SelfTestRun run, int slot)
        {
            string file = Path.Combine(GateFolder ?? "", "lightmap_bc6h.f45t");
            if (!File.Exists(file)) { run.Check("the gate's BC6H lightmap is beside the DLL (lighting_gate\\lightmap_bc6h.f45t)", false, file); yield break; }
            var bc6h = Mod.Import.Texture(File.ReadAllBytes(file), "TubeKit gate lightmap");
            run.Check("the gate's BC6H lightmap loads", bc6h != null && bc6h.format == TextureFormat.BC6H, bc6h != null ? bc6h.format.ToString() : "null");
            if (bc6h == null) yield break;
            int n = GatePattern.Size;
            var half = new Texture2D(n, n, TextureFormat.RGBAHalf, false, true) { name = "TubeKit gate lightmap half" };
            var a = new ushort[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int o = (y * n + x) * 4;
                    a[o] = Mathf.FloatToHalf(3f * x / (n - 1)); a[o + 1] = Mathf.FloatToHalf(3f * y / (n - 1)); a[o + 2] = Mathf.FloatToHalf(0.5f); a[o + 3] = Mathf.FloatToHalf(1f);
                }
            half.SetPixelData(a, 0);
            half.Apply(false, true);
            bc6h.wrapMode = half.wrapMode = TextureWrapMode.Clamp;
            var maps = LightmapSettings.lightmaps;
            var keep = maps[slot].lightmapColor;
            var from = new Vector3(0f, 1.6f, -4f);
            var at = new Vector3(0f, 1.8f, 6f);
            Color? ca = null, cb = null;
            try
            {
                maps[slot].lightmapColor = half;
                LightmapSettings.lightmaps = maps;
                yield return run.WaitGame(0.2f);
                yield return run.Picture("gate_lightmap_half", from, at, 75f);
                ca = Region(run, "gate_lightmap_half", 800, 450, 420);
                maps[slot].lightmapColor = bc6h;
                LightmapSettings.lightmaps = maps;
                yield return run.WaitGame(0.2f);
                yield return run.Picture("gate_lightmap_bc6h", from, at, 75f);
                cb = Region(run, "gate_lightmap_bc6h", 800, 450, 420);
            }
            finally
            {
                maps[slot].lightmapColor = keep;
                LightmapSettings.lightmaps = maps;
                UnityEngine.Object.Destroy(half);
                UnityEngine.Object.Destroy(bc6h);
            }
            if (!ca.HasValue || !cb.HasValue) { run.Check("the gate's lightmap pictures were read", false); yield break; }
            float d = Mathf.Max(Mathf.Abs(ca.Value.r - cb.Value.r), Mathf.Abs(ca.Value.g - cb.Value.g), Mathf.Abs(ca.Value.b - cb.Value.b));
            run.Check("THE BC6H GATE: a BC6H lightmap draws as the same in half floats", d <= 6f && Lum(ca.Value) > 10f, $"BC6H {Rgb(cb)}, half {Rgb(ca)}, {d:F1} apart, at most 6");
        }
    }
}
