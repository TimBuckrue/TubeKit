// The suite "levels-showcase": the showcase level "Training Yard" (ID Showcase), every level feature in one level, from
// the package showcase beside the DLL (made by TubeKit.Unity.DevTests.ShowcaseBatch.Make, see ShowcaseScene.cs for
// every place and number used here). Briefly, each feature alive together with the others:
//   - the load: built, no error or warning line about the level, the player at the start on the terrain
//   - light: the lightmaps are the level's and draw at the bake's reference points (a green lightmap in their place turns
//     them green), the terrain's chunks are lightmapped too, the light probes give the bake's light, the sky is the
//     exported cubemap, and the room's reflection probe was rendered
//   - the terrain carries the player and is tinted (the soil path browner and darker than the grass beside it)
//   - the items lie on the bench, the popper and the plate stand downrange, and the popper falls to a pistol shot
//   - the door opens as the player walks up and closes behind them, the lift carries the player to the roof, the rail
//     target runs, and the light switch turns the desk lamp off and on (the desk darker, then lit again)
//   - the gate button rolls the gate open with its sound and starts the enemies, which walk on the navigation
//   - the barrel fire and the chimney smoke play, the lane numbers and the sign draw, the generator hums
//   - the flag stands bent in its pose
//   - the budgets: lights in real time, particles, and triangles in the level
//   - a second visit works the same, and after each leave nothing of the level is left in the Hub
// Every check waits in the game's time (run.WaitGame), never the wall clock: the load's real time is only logged.
// Pictures: levels-showcase_*.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-showcase
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;
using UnityEngine.AI;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage ShowItems;
        internal LevelPackage ShowFile;
        internal LevelHandle Showcase;
        string showFolder;

        // ShowcaseScene.cs's numbers
        static readonly Vector3 ShowStart = new Vector3(0f, 0f, -16f);
        static readonly Vector3 ShowLiftDown = new Vector3(-2.05f, 0.225f, 10.2f);
        const float ShowLiftRise = 3.1f, ShowLiftSeconds = 6f, ShowDoorSeconds = 0.8f, ShowGateSeconds = 2.5f;
        static readonly Vector3 ShowGateButtonFace = new Vector3(-23.712f, 1.15f, 2.25f);
        static readonly Vector3 ShowSwitchFace = new Vector3(-6.2f, 1.3f, 6.283f);
        static readonly Vector3 ShowDesk = new Vector3(-12f, 0.93f, 13.05f);
        const string ShowGreydog = "SProfile_Greydog_Basic_Melee";
        static readonly (string name, string id, int count)[] ShowBench =
        {
            ("pistol", "extref://footlong.base/G17Gen3", 1),
            ("pistol magazine", "extref://footlong.base/GPistol_9mm_17rd_Magazine", 2),
            ("rifle", "extref://footlong.base/AK74", 1),
            ("rifle magazine", "extref://footlong.base/AK74Magazine_545x39_Bakelite30rd", 1),
        };
        static readonly (string id, Vector3 at)[] ShowSteel =
        {
            ("extref://footlong.base/Item/Target_PopSteelClassicNoReset", new Vector3(9.5f, 0.01f, 7f)),
            ("extref://footlong.base/Item/Target_PopSteelPlate20cm", new Vector3(12.5f, 0.01f, 8.5f)),
        };
        /// <summary>the nodes that must be gone after the leave</summary>
        static readonly string[] ShowNodes = { "Pad", "Door", "Lift", "Gate", "Gate Button", "Rail Target", "Desk Lamp", "Flag", "Barrel Fire", "Chimney Smoke", "Lane 2", "Range Sign", "Generator Hum" };

        static float ShowHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float rise = Mathf.Clamp01((r - 32f) / 18f);
            rise = rise * rise * (3f - 2f * rise);
            return rise * (3.5f + 2.5f * Mathf.Sin(x * 0.09f) * Mathf.Cos(z * 0.07f) + 1.5f * Mathf.Sin((x + z) * 0.05f));
        }

        void AddFeatureSuites_Showcase()
        {
            if (!Mod.SelfTest.Requested) return;
            showFolder = Mod.Paths.InPlugin("showcase");
            if (File.Exists(Path.Combine(showFolder, "levels.json")))
            {
                ShowItems = Mod.Items.LoadPackage("showcase");
                ShowFile = Mod.Levels.AddPackage(ShowItems);
                Showcase = ShowFile.Level("Showcase");
            }
            Mod.SelfTest.Suite("levels-showcase", ShowcaseSuite, new SelfTestOptions { TimeLimitSeconds = 2400f });
        }

        // ------------------------------------------------------------------------------------------------ helpers

        GameObject showRoot;

        GameObject ShowNode(string name) => showRoot != null ? Under(showRoot.transform, name) : null;

        /// <summary>the motion feature's index of a node of the yard, or -1</summary>
        int ShowIndex(string name)
        {
            var m = MotionNow();
            var go = ShowNode(name);
            if (m == null || go == null) return -1;
            return (int)MotionType.GetMethod("NodeOf", Any, null, new[] { typeof(GameObject) }, null).Invoke(m, new object[] { go });
        }

        float ShowClock(string name) => TimeOf(ShowIndex(name));

        static bool Yellow(Color32 c) => c.r > c.b + 50 && c.g > c.b + 30;

        static string C32(Color32 c) => $"({c.r}, {c.g}, {c.b})";

        /// <summary>enters the yard and finds its root; false when it was not built</summary>
        IEnumerator ShowEnter(SelfTestRun run, List<string> log, int visit, Action<bool> done)
        {
            int from;
            lock (log) from = log.Count;
            float t0 = Time.realtimeSinceStartup;
            yield return run.LoadLevel(Showcase.ContentId);
            yield return Until(() => Showcase.IsBuilt || Showcase.FailReason != null, 60f);
            run.Log($"visit {visit}: the load took {Time.realtimeSinceStartup - t0:F1} s of real time (logged only: this PC runs other work)");
            // the items drop and settle, the probes render
            yield return run.WaitGame(3f);
            bool built = run.Check($"visit {visit}: the Training Yard was built", Showcase.IsBuilt && Showcase.FailReason == null, Showcase.FailReason ?? "");
            showRoot = LevelRoot(Showcase);
            List<string> mine;
            lock (log) mine = log.Skip(from).Where(l => (l.StartsWith("Error", StringComparison.Ordinal) || l.StartsWith("Warning", StringComparison.Ordinal))
                                                       && (l.Contains("Training Yard") || l.Contains("Showcase"))).ToList();
            run.Check($"visit {visit}: no error or warning line about the level, so no feature failed or ran past its time", mine.Count == 0, string.Join(" | ", mine.ToArray()));
            done(built && showRoot != null);
        }

        // ------------------------------------------------------------------------------------------------ the suite

        IEnumerator ShowcaseSuite(SelfTestRun run)
        {
            var log = new List<string>();
            var listener = new LogLines(log);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            Player player = null;
            bool wasInvincible = false;
            try
            {
                run.Stage("listing", 660f);
                yield return run.WaitForHub();
                if (!run.Check("the package showcase is beside the DLL", Showcase != null,
                               "make it with Unity: -executeMethod TubeKit.Unity.DevTests.ShowcaseBatch.Make (it writes tests\\levels\\mod\\showcase)"))
                    yield break;
                run.Check("its levels.json was read with nothing left out", ShowFile.Status.IsAvailable && ShowFile.Skipped.Count == 0, ShowFile.Status.ToString());
                yield return run.WaitGame(2f);
                int hubDogs = AnyOf(ShowGreydog);
                var hubItems = ShowBench.Select(b => Placed(b.id).Count).Concat(ShowSteel.Select(s => Placed(s.id).Count)).ToArray();
                int hubProbes = SceneProbes();
                var hubMaps = LightmapsNow();

                run.Stage("the first visit", 320f);
                bool ok = false;
                yield return ShowEnter(run, log, 1, b => ok = b);
                if (!ok) { yield return run.ReturnToHub(); yield break; }
                player = Singleton<Player>.I;
                if (player != null) { wasInvincible = player.invincible; player.invincible = true; }
                run.Log("the player is invincible while the yard stands, and put back at the end");
                var feet = player != null ? player.transform.position : Vector3.positiveInfinity;
                run.Check("the player stands at the start, on the ground", new Vector2(feet.x - ShowStart.x, feet.z - ShowStart.z).magnitude < 0.5f && Mathf.Abs(feet.y - ShowStart.y) < 0.08f, $"feet at {V(feet)}");
                yield return run.Picture("start", ShowStart + new Vector3(0f, 1.7f, 0f), new Vector3(-5f, 2f, 8f), 70f);
                run.Check("the view from the start is not black", run.LastPictureBrightness > 0.05f, $"{run.LastPictureBrightness:F3}");

                run.Stage("light", 300f);
                yield return run.Guard("light", ShowLight(run));
                run.Stage("the terrain", 120f);
                yield return run.Guard("terrain", ShowTerrain(run));
                run.Stage("the items and the steel", 240f);
                yield return run.Guard("items", ShowItemsAndSteel(run));
                run.Stage("the house", 240f);
                yield return run.Guard("house", ShowHouse(run));
                run.Stage("the gate and the enemies", 240f);
                yield return run.Guard("gate", ShowGate(run));
                run.Stage("fire, smoke, decals, sound, and the flag", 180f);
                yield return run.Guard("the rest", ShowRest(run));
                run.Stage("the budgets", 60f);
                ShowBudgets(run);

                run.Stage("the first leave", 240f);
                yield return ShowLeave(run, 1, hubDogs, hubItems, hubProbes, hubMaps);

                run.Stage("the second visit", 320f);
                yield return ShowEnter(run, log, 2, b => ok = b);
                if (ok)
                {
                    player = Singleton<Player>.I;
                    if (player != null) player.invincible = true;
                    ShowCountItems(run, "the second visit");
                    run.Check("the second visit: the enemies wait for the gate again", Living(ShowGreydog).Count == 0, Living(ShowGreydog).Count + " Greydogs");
                    run.Check("the second visit: the motion player stands, the gate shut", MotionNow() != null && ShowClock("Gate") == 0f, F(ShowClock("Gate")));
                    var lm = LightmapSettings.lightmaps ?? new LightmapData[0];
                    run.Check("the second visit: the level's lightmaps are there again", lm.Count(d => d != null && d.lightmapColor != null && d.lightmapColor.name.StartsWith("TubeKit lightmap", StringComparison.Ordinal)) > 0);
                    PutPlayer(new Vector3(-20f, 0f, 3f));
                    yield return run.WaitGame(1f);
                    yield return Poke(run, ShowGateButtonFace);
                    // the gate takes its 2.5 s to roll open; the spawns start at once
                    yield return run.WaitGame(ShowGateSeconds + 0.5f);
                    for (int k = 0; k < 20 && Living(ShowGreydog).Count < 4; k++) yield return run.WaitGame(0.5f);
                    run.Check("the second visit: the button opens the gate and starts the enemies", ShowClock("Gate") > ShowGateSeconds - 0.02f && Living(ShowGreydog).Count == 4,
                              $"gate at {F(ShowClock("Gate"))}, {Living(ShowGreydog).Count} Greydogs");
                }
                run.Stage("the second leave", 240f);
                yield return ShowLeave(run, 2, hubDogs, hubItems, hubProbes, hubMaps);
            }
            finally
            {
                if (player != null) player.invincible = wasInvincible;
                BepInEx.Logging.Logger.Listeners.Remove(listener);
            }
        }

        // ------------------------------------------------------------------------------------------------ light

        IEnumerator ShowLight(SelfTestRun run)
        {
            var maps = LightmapSettings.lightmaps ?? new LightmapData[0];
            var mine = new List<int>();
            for (int i = 0; i < maps.Length; i++)
                if (maps[i] != null && maps[i].lightmapColor != null && maps[i].lightmapColor.name.StartsWith("TubeKit lightmap", StringComparison.Ordinal)) mine.Add(i);
            run.Log($"lightmaps: {maps.Length} in the scene, {mine.Count} of the level's, mode {LightmapSettings.lightmapsMode}");
            run.Check("the level's lightmaps are in the scene, Directional as baked", mine.Count > 0 && LightmapSettings.lightmapsMode == LightmapsMode.CombinedDirectional,
                      $"{mine.Count} of {maps.Length}, {LightmapSettings.lightmapsMode}");
            int still = 0, lit = 0, chunks = 0, chunksLit = 0;
            foreach (var r in showRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool chunk = r.name.StartsWith("Ground Chunk ", StringComparison.Ordinal);
                bool isStill = r.name == "Pad" || r.name.EndsWith(" Wall", StringComparison.Ordinal) || r.name == "Roof" || r.name == "Bay Floor" || r.name == "Canopy" || r.name == "Backstop";
                bool inMine = mine.Contains(r.lightmapIndex);
                if (chunk) { chunks++; if (inMine) chunksLit++; }
                else if (isStill) { still++; if (inMine) lit++; }
            }
            run.Check("the house, the pad, and the bay are drawn with the level's lightmaps", still > 0 && lit == still, $"{lit} of {still}");
            run.Check("the terrain's chunks are drawn with the level's lightmaps", chunks > 0 && chunksLit == chunks, $"{chunksLit} of {chunks}");

            // the bake's reference points: the drawn hue is the lightmap's, and a green lightmap in its place turns them green
            var points = ShowReference(showFolder);
            run.Check("the bake's reference points were read", points.Count >= 4, points.Count + " points");
            var on = new List<Color?>();
            foreach (var p in points)
            {
                string pic = "ref_" + p.name.Replace(' ', '_');
                yield return run.Picture(pic, p.eye, p.pos, 40f);
                var px = OnPicture(p.eye, p.pos, 40f, p.pos);
                on.Add(Region(run, pic, Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 5));
            }
            var green = new Texture2D(4, 4, TextureFormat.RGBAHalf, false, true) { name = "TubeKit test green lightmap" };
            var gpx = new ushort[4 * 4 * 4];
            for (int k = 0; k < 16; k++) { gpx[4 * k] = Mathf.FloatToHalf(0f); gpx[4 * k + 1] = Mathf.FloatToHalf(0.8f); gpx[4 * k + 2] = Mathf.FloatToHalf(0f); gpx[4 * k + 3] = Mathf.FloatToHalf(1f); }
            green.SetPixelData(gpx, 0);
            green.Apply(false, true);
            var real = new Dictionary<int, Texture2D>();
            foreach (int k in mine) { real[k] = maps[k].lightmapColor; maps[k].lightmapColor = green; }
            LightmapSettings.lightmaps = maps;
            var off = new List<Color?>();
            try
            {
                yield return run.WaitGame(0.2f);
                foreach (var p in points)
                {
                    string pic = "ref_green_" + p.name.Replace(' ', '_');
                    yield return run.Picture(pic, p.eye, p.pos, 40f);
                    var px = OnPicture(p.eye, p.pos, 40f, p.pos);
                    off.Add(Region(run, pic, Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 5));
                }
            }
            finally
            {
                foreach (var kv in real) maps[kv.Key].lightmapColor = kv.Value;
                LightmapSettings.lightmaps = maps;
                UnityEngine.Object.Destroy(green);
            }
            int match = 0, turned = 0;
            var misses = new List<string>();
            for (int i = 0; i < points.Count; i++)
            {
                if (i >= on.Count || i >= off.Count || !on[i].HasValue || !off[i].HasValue) continue;
                var want = Chroma(points[i].light);
                var got = Chroma(Linear(on[i].Value));
                float d = (want - got).magnitude;
                run.Log($"{points[i].name} on {points[i].obj}: lightmap {points[i].light.r:F2} {points[i].light.g:F2} {points[i].light.b:F2}, drawn {Rgb(on[i])}, with a green lightmap {Rgb(off[i])}, {d:F2} apart in hue");
                if (d <= 0.15f) match++; else misses.Add($"{points[i].name}: {d:F2}");
                if (Lead(off[i].Value, 1) > ColorLead) turned++;
            }
            run.Check("at the reference points the drawn hue is the lightmap's (within 0.15, in linear light)", points.Count > 0 && match >= points.Count - 1,
                      $"{match} of {points.Count}" + (misses.Count > 0 ? ": " + string.Join("; ", misses.ToArray()) : ""));
            run.Check("with a green lightmap in the level's place, every reference point turns green: the lightmaps are what draws", points.Count > 0 && turned == points.Count, $"{turned} of {points.Count}");

            // the light probes
            var refs = BakeProbes(showFolder);
            run.Check("the bake's light at the probe points was read", refs.Count == 3, refs.Count + " points");
            run.Log($"light probes in the scene: {(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}");
            foreach (var r in refs)
            {
                LightProbes.GetInterpolatedProbe(r.Key, null, out var sh);
                float worst = 0f, scale = 0.02f;
                for (int ch = 0; ch < 3; ch++) scale = Mathf.Max(scale, Mathf.Abs(r.Value[ch * 9]));
                for (int ch = 0; ch < 3; ch++) for (int k = 0; k < 9; k++) worst = Mathf.Max(worst, Mathf.Abs(sh[ch, k] - r.Value[ch * 9 + k]));
                run.Check($"the light probes give the bake's light at {V(r.Key)}", worst <= 0.1f * scale,
                          $"first {sh[0, 0]:F3} {sh[1, 0]:F3} {sh[2, 0]:F3}, the bake's {r.Value[0]:F3} {r.Value[9]:F3} {r.Value[18]:F3}, worst {worst:F4} of {scale:F3}");
            }

            // the sky and the reflections
            var sky = RenderSettings.skybox;
            var tex = sky != null && sky.HasProperty("_Tex") ? sky.GetTexture("_Tex") : null;
            run.Check("the sky is the exported cubemap on the game's cubemap sky shader, 512 a face", sky != null && sky.shader != null && sky.shader.name == "Skybox/Cubemap" && tex != null && tex.width == 512,
                      sky != null ? $"{sky.name} on {sky.shader?.name}, {(tex != null ? tex.width + " " + tex.graphicsFormat : "no texture")}" : "none");
            yield return run.Picture("sky", ShowStart + new Vector3(0f, 1.7f, 0f), ShowStart + new Vector3(-10f, 6f, 10f), 70f);
            CheckProbes(run, 1);
            yield return run.Picture("chrome_ball", new Vector3(-6.4f, 1.5f, 11f), new Vector3(-5f, 1.33f, 12.5f), 35f);
        }

        /// <summary>reference.json's points: their name, the object the ray hit, the eye of the ray, where it hit, and the lightmap's light there</summary>
        static List<(string name, string obj, Vector3 eye, Vector3 pos, Color light)> ShowReference(string folder)
        {
            var list = new List<(string, string, Vector3, Vector3, Color)>();
            string file = Path.Combine(folder ?? "", "reference.json");
            if (!File.Exists(file)) return list;
            foreach (var line in File.ReadAllLines(file))
            {
                int n = line.IndexOf("\"name\": \"", StringComparison.Ordinal), o = line.IndexOf("\"object\": \"", StringComparison.Ordinal);
                if (n < 0 || o < 0) continue;
                string name = line.Substring(n + 9, line.IndexOf('"', n + 9) - n - 9), obj = line.Substring(o + 11, line.IndexOf('"', o + 11) - o - 11);
                var eye = Numbers(line, "\"eye\": [");
                var pos = Numbers(line, "\"pos\": [");
                var lm = Numbers(line, "\"lightmap\": [");
                if (eye == null || pos == null || lm == null) continue;
                list.Add((name, obj, new Vector3(eye[0], eye[1], eye[2]), new Vector3(pos[0], pos[1], pos[2]), new Color(lm[0], lm[1], lm[2], 1f)));
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the terrain

        IEnumerator ShowTerrain(SelfTestRun run)
        {
            float tinted = -1f;
            int chunks = 0;
            foreach (var r in showRoot.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("Ground Chunk ", StringComparison.Ordinal))
                {
                    chunks++;
                    var m = r.sharedMaterial;
                    if (m != null && m.HasProperty("_VertexColorStrength")) tinted = m.GetFloat("_VertexColorStrength");
                }
            run.Check("the terrain's chunks draw the tint from its layers", chunks > 0 && tinted == 1f, $"{chunks} chunks, vertex color strength {tinted}");
            var p = Singleton<Player>.I;
            foreach (var (x, z) in new[] { (-15f, -20f), (30f, 30f) })
            {
                var at = new Vector3(x, ShowHeight(x, z), z);
                if (p == null) break;
                p.Teleport(at + Vector3.up * 0.3f, Vector3.forward);
                yield return run.WaitGame(1.5f);
                var feet = p.transform.position;
                run.Check($"the terrain carries the player at ({x}, {z})", Mathf.Abs(feet.y - at.y) < 0.08f && new Vector2(feet.x - x, feet.z - z).magnitude < 0.3f, $"feet at {V(feet)}, the ground at {F(at.y)}");
            }
            // from above the path south of the start: soil on the path, grass beside it
            var from = new Vector3(2.5f, 10f, -32f);
            var look = new Vector3(2.5f, 0f, -26f);
            yield return run.Picture("path", from, look, 40f);
            var px = PicturePixels.Load(run, "path");
            if (px != null && px.Project(new Vector3(0f, 0f, -26f), from, look, 40f, out var a) && px.Project(new Vector3(5f, 0f, -26f), from, look, 40f, out var b))
            {
                var soil = px.Mean(a, 6);
                var grass = px.Mean(b, 6);
                float warm(Color32 c) => c.r / Mathf.Max(1f, (float)c.g);
                run.Check("the soil path is drawn browner and darker than the grass beside it: the tint", warm(soil) > warm(grass) * 1.15f && Luma(soil) < Luma(grass),
                          $"soil {C32(soil)}, grass {C32(grass)}");
            }
            else run.Check("the path's picture was read", false);
            PutPlayer(ShowStart);
            yield return run.WaitGame(0.5f);
        }

        // ------------------------------------------------------------------------------------------------ items and steel

        void ShowCountItems(SelfTestRun run, string when)
        {
            foreach (var (name, id, count) in ShowBench)
            {
                var got = Placed(id);
                var where = got.Select(g => V(g.transform.position)).ToArray();
                bool onBench = got.All(g => { var q = g.transform.position; return q.x > 7f && q.x < 15f && q.z > -5.4f && q.z < -4.2f && q.y > 0.85f && q.y < 1.15f; });
                run.Check($"{when}: the {name} lies on the bench, {count} of it", got.Count == count && onBench, $"{got.Count} at {string.Join(", ", where)}");
            }
            foreach (var (id, at) in ShowSteel)
            {
                var got = Placed(id);
                string w = "";
                bool near = got.Count == 1 && Near(got[0], at, out w);
                run.Check($"{when}: the steel {id.Substring(id.LastIndexOf('_') + 1)} stands downrange", near, got.Count + " found " + w);
            }
        }

        IEnumerator ShowItemsAndSteel(SelfTestRun run)
        {
            ShowCountItems(run, "the first visit");
            yield return run.Picture("bench", new Vector3(11f, 1.6f, -7.2f), new Vector3(11f, 0.9f, -4.8f), 50f);
            // a steel falls to a shot
            yield return ReadyGun(run);
            // the classic popper: as a placed item, the one steel that counts hits and falls (to a hit on its front)
            var popper = Placed(ShowSteel[0].id).FirstOrDefault();
            var pop = popper != null ? popper.GetComponentInChildren<PopTarget>(true) : null;
            if (!run.Check("the classic popper has its popping part", pop != null) || testGun == null) yield break;
            var aim = pop.GetComponentInChildren<Renderer>().bounds.center;
            // the plain plates reset by themselves soon after they fall: the fall is read from the PopTarget every frame
            bool scored = pop.scored;
            int hits0 = pop.hits;
            for (int shot = 1; shot <= 4 && !scored; shot++)
            {
                var from = aim + new Vector3(0f, 0.3f, -3f);
                var dir = (aim - from).normalized;
                run.Arms.Carry(testGun, from, Quaternion.LookRotation(dir, Vector3.up));
                yield return run.WaitGame(0.25f);
                var barrel = testGun.GetComponentInChildren<Footlong.FirearmModules.Barrel>(true);
                var muzzle = barrel != null ? barrel.MuzzleTransform : null;
                if (muzzle != null)
                {
                    run.Arms.Carry(testGun, from, Quaternion.FromToRotation(muzzle.forward, (aim - muzzle.position).normalized) * testGun.transform.rotation);
                    yield return run.WaitGame(0.25f);
                }
                Physics.SyncTransforms();
                ShotReport r = null;
                yield return run.Arms.Fire(testGun, 1, x => r = x);
                // every frame over the next 1.5 s of game time, whatever the frame rate
                float until = Time.time + 1.5f;
                while (Time.time < until)
                {
                    if (pop.scored) scored = true;
                    yield return null;
                }
                run.Log($"steel shot {shot}: {r?.ToString() ?? "no report"}; hits {pop.hits}, scored {(scored ? "yes" : "no")}");
            }
            run.Check("a pistol shot on its front knocks the popper down (its PopTarget scored, watched every frame)", scored && pop.hits > hits0, $"hits {hits0} then {pop.hits}, scored {scored}");
            if (testGun != null) UnityEngine.Object.Destroy(testGun);
            if (testMag != null) UnityEngine.Object.Destroy(testMag);
        }

        // ------------------------------------------------------------------------------------------------ the house

        IEnumerator ShowHouse(SelfTestRun run)
        {
            if (!run.Check("the motion player stands", MotionNow() != null)) yield break;
            // the door
            PutPlayer(new Vector3(-7.3f, 0.15f, 4.4f));
            yield return run.WaitGame(1.5f);
            run.Check("walking up to the door opens it", ShowClock("Door") > ShowDoorSeconds - 0.02f, $"door at {F(ShowClock("Door"))} of {ShowDoorSeconds} s");
            yield return run.Picture("door_open", new Vector3(-7.3f, 1.6f, 2f), new Vector3(-7.6f, 1.3f, 10f), 55f);
            // into the room, out of the door's zone
            PutPlayer(new Vector3(-9.5f, 0.15f, 10.5f));
            yield return run.WaitGame(1.5f);
            run.Check("walking away closes the door behind the player", ShowClock("Door") == 0f, $"door at {F(ShowClock("Door"))}");
            // the lamp switch by the door
            var lamp = ShowNode("Desk Lamp");
            var eye = new Vector3(-9.5f, 1.7f, 10.5f);
            var spot = ShowDesk + new Vector3(0.3f, 0f, -0.15f);
            yield return run.Picture("desk_lamp_on", eye, ShowDesk, 40f);
            float onLight = ShowMean(run, "desk_lamp_on", eye, spot);
            yield return Poke(run, ShowSwitchFace);
            yield return run.WaitGame(0.3f);
            bool hidden = lamp != null && !lamp.activeSelf;
            yield return run.Picture("desk_lamp_off", eye, ShowDesk, 40f);
            float offLight = ShowMean(run, "desk_lamp_off", eye, spot);
            yield return run.WaitGame(0.7f);
            yield return Poke(run, ShowSwitchFace);
            yield return run.WaitGame(0.3f);
            bool back = lamp != null && lamp.activeSelf;
            run.Check("the switch, touched, turns the desk lamp off, and touched again on", hidden && back, $"off {hidden}, on again {back}");
            run.Check("with the lamp off the desk is darker: the lamp in real time lights a lightmapped room", onLight - offLight > 3f, $"the desk {onLight:F0} with the lamp, {offLight:F0} without (0 to 255)");

            // the lift
            var lift = ShowNode("Lift");
            var p = Singleton<Player>.I;
            if (!run.Check("the lift and the player stand", lift != null && p != null)) yield break;
            p.Teleport(ShowLiftDown + new Vector3(0f, 0.12f, 0f), Vector3.forward, false);
            yield return run.WaitGame(0.6f);
            run.Check("the lift waits its delay of 1 s", ShowClock("Lift") == 0f, F(ShowClock("Lift")));
            float high = p.transform.position.y;
            for (int k = 0; k < 30; k++)
            {
                yield return run.WaitGame(0.25f);
                high = Mathf.Max(high, p.transform.position.y);
            }
            float top = ShowLiftDown.y + 0.075f + ShowLiftRise;
            run.Check("the lift carries the player to the roof", ShowClock("Lift") > ShowLiftSeconds - 0.02f && Mathf.Abs(p.transform.position.y - top) < 0.15f,
                      $"lift at {F(ShowClock("Lift"))} s, feet at {F(p.transform.position.y)}, the platform's top {F(top)}, the highest {F(high)}");
            p.Teleport(new Vector3(-8f, 3.45f, 10f), Vector3.forward, false);
            yield return run.WaitGame(1.5f);
            run.Check("the player stands on the roof", Mathf.Abs(p.transform.position.y - 3.4f) < 0.08f, $"feet at {V(p.transform.position)}");
            yield return run.Picture("roof", new Vector3(-8f, 5.1f, 10f), new Vector3(8f, 0f, -6f), 60f);
            // the rail target runs (Ping Pong from the load)
            var rail = ShowNode("Rail Target");
            if (rail != null)
            {
                // the way it went over 1 s of game time, read every 0.1 s: it turns at the rail's ends (Ping Pong)
                var a = rail.transform.position;
                var last = a;
                float way = 0f, off = 0f;
                for (int k = 0; k < 10; k++)
                {
                    yield return run.WaitGame(0.1f);
                    var now = rail.transform.position;
                    way += Mathf.Abs(now.x - last.x);
                    off = Mathf.Max(off, Mathf.Abs(now.z - a.z) + Mathf.Abs(now.y - a.y));
                    last = now;
                }
                run.Check("the rail target runs along its rail, about 1.76 m a second", way > 1.2f && off < 0.01f, $"{F(way)} m in 1 s from {V(a)}, {F(off)} m off the rail");
            }
            else run.Check("the rail target is there", false);
            PutPlayer(ShowStart);
            yield return run.WaitGame(0.5f);
        }

        float ShowMean(SelfTestRun run, string picture, Vector3 eye, Vector3 at)
        {
            var px = PicturePixels.Load(run, picture);
            if (px == null || !px.Project(at, eye, ShowDesk, 40f, out var q)) return -1f;
            return Luma(px.Mean(q, 10));
        }

        // ------------------------------------------------------------------------------------------------ the gate and the enemies

        IEnumerator ShowGate(SelfTestRun run)
        {
            int gate = ShowIndex("Gate");
            run.Check("no enemy stands before the gate opens", Living(ShowGreydog).Count == 0, Living(ShowGreydog).Count + " Greydogs");
            run.Check("the gate is shut and silent", ShowClock("Gate") == 0f && !SoundOf(gate, out _, out _));
            PutPlayer(new Vector3(-20f, 0f, 3f));
            yield return run.WaitGame(1f);
            yield return Poke(run, ShowGateButtonFace);
            bool rolling = SoundOf(gate, out int starts, out uint ms);
            run.Check("pressing the button plays the gate's sound", rolling && starts == 1, $"playing {rolling}, started {starts} times, at {ms} ms");
            yield return run.WaitGame(ShowGateSeconds + 0.5f);
            var g = ShowNode("Gate");
            run.Check("and rolls the gate open", ShowClock("Gate") > ShowGateSeconds - 0.02f && g != null && g.transform.position.z < -4f,
                      $"gate at {F(ShowClock("Gate"))} s, z {(g != null ? F(g.transform.position.z) : "none")}");
            for (int k = 0; k < 20 && Living(ShowGreydog).Count < 4; k++) yield return run.WaitGame(0.5f);
            var dogs = Living(ShowGreydog);
            run.Check("and starts the enemies: four Greydogs (three wander, one patrols)", dogs.Count == 4, dogs.Count + " Greydogs");
            yield return run.Picture("enemies", new Vector3(-21f, 2.5f, -4f), new Vector3(-31f, 0.8f, 5f), 55f);
            var last = dogs.Select(Where).ToList();
            var moved = new float[dogs.Count];
            for (int k = 0; k < 15; k++)
            {
                yield return run.WaitGame(1f);
                for (int i = 0; i < dogs.Count; i++)
                {
                    if (dogs[i] == null) continue;
                    var now = Where(dogs[i]);
                    moved[i] += Flat(now, last[i]);
                    last[i] = now;
                }
            }
            int walked = moved.Count(m => m > 1f), onNav = 0, alive = 0;
            foreach (var d in dogs)
            {
                if (d == null) continue;
                alive++;
                if (NavMesh.SamplePosition(Where(d), out _, 1.5f, NavMesh.AllAreas)) onNav++;
            }
            run.Log("the Greydogs walked " + string.Join(", ", moved.Select(m => m.ToString("F1") + " m").ToArray()) + " in 15 s of game time; behaviors " + string.Join(", ", dogs.Where(d => d != null).Select(Behavior).ToArray()));
            run.Check("the enemies walk", walked >= 3, $"{walked} of {dogs.Count} walked more than 1 m");
            run.Check("on the level's navigation", alive > 0 && onNav == alive, $"{onNav} of {alive} within 1.5 m of the NavMesh");
            PutPlayer(ShowStart);
            yield return run.WaitGame(0.5f);
        }

        // ------------------------------------------------------------------------------------------------ the rest

        IEnumerator ShowRest(SelfTestRun run)
        {
            foreach (var n in new[] { "Barrel Fire", "Chimney Smoke" })
            {
                var ps = ShowNode(n)?.GetComponent<ParticleSystem>();
                run.Check($"the {n.ToLowerInvariant()} plays", ps != null && ps.isPlaying && ps.particleCount > 0, ps != null ? $"playing {ps.isPlaying}, {ps.particleCount} particles" : "none");
            }
            var smoke = ShowNode("Chimney Smoke")?.GetComponent<ParticleSystem>();
            if (smoke != null)
            {
                var a = new ParticleSystem.Particle[Mathf.Max(1, smoke.particleCount)];
                int n = smoke.GetParticles(a);
                float high = n > 0 ? a.Take(n).Max(q => q.position.y) : 0f;
                run.Check("the smoke rises above the chimney", high > smoke.transform.position.y + 1f, $"the highest of {n} at {F(high)}, the chimney's top {F(smoke.transform.position.y)}");
            }
            yield return run.Picture("fire", new Vector3(1f, 1.6f, -6.5f), new Vector3(3f, 1.1f, -3f), 45f);
            yield return run.Picture("smoke", new Vector3(2f, 3f, 0f), new Vector3(-5f, 6.5f, 12.5f), 50f);

            // the decals: the lane number 2 painted on the bay floor, the sign on the house
            int decals = new[] { "Lane 1", "Lane 2", "Lane 3", "Range Sign" }.Count(n => ShowNode(n)?.GetComponent<MeshRenderer>() != null);
            run.Check("the three lane numbers and the sign are decal meshes of the level", decals == 4, decals + " of 4");
            var lane = new Vector3(11f, 0.1f, -3.5f);
            var eye = new Vector3(11f, 2.2f, -5.2f);
            yield return run.Picture("lane", eye, lane, 30f);
            var px = PicturePixels.Load(run, "lane");
            if (px != null)
            {
                int yellow = 0, n = 0;
                for (int i = -2; i <= 2; i++)
                    for (int j = -2; j <= 2; j++)
                        if (px.Project(lane + new Vector3(i * 0.06f, 0f, j * 0.08f), eye, lane, 30f, out var q)) { n++; if (Yellow(px.Mean(q, 1))) yellow++; }
                var floor = px.Project(lane + new Vector3(0.6f, 0f, 0f), eye, lane, 30f, out var f) ? px.Mean(f, 4) : new Color32(0, 0, 0, 255);
                run.Check("the lane number draws yellow on the gray floor", yellow >= 4 && !Yellow(floor), $"{yellow} of {n} points yellow, the floor beside {C32(floor)}");
                run.Log($"the floor beside the lane number {C32(floor)}, brightness {Luma(floor):F0}: the decal is lit by the probes and the floor by its lightmap, compare in levels-showcase_lane.png");
            }
            var sign = new Vector3(-3.95f, 2.05f, 5.995f);
            var signEye = new Vector3(-3.95f, 1.9f, 3f);
            yield return run.Picture("sign", signEye, sign, 30f);
            px = PicturePixels.Load(run, "sign");
            if (px != null)
            {
                int yellow = 0, dark = 0;
                for (int i = -6; i <= 6; i++)
                    for (int j = -2; j <= 2; j++)
                        if (px.Project(sign + new Vector3(i * 0.11f, j * 0.08f, 0f), signEye, sign, 30f, out var q))
                        {
                            var c = px.Mean(q, 1);
                            if (Yellow(c)) yellow++;
                            if (Luma(c) < 45f) dark++;
                        }
                run.Check("the sign RANGE draws on the house: yellow with dark letters", yellow >= 10 && dark >= 4, $"{yellow} yellow, {dark} dark of 65 points");
            }

            // the sound
            bool hum = SoundOf(ShowIndex("Generator Hum"), out int humStarts, out uint humMs);
            run.Check("the generator hums from the load, started once, looping", hum && humStarts == 1, $"playing {hum}, started {humStarts} times, at {humMs} ms");

            // the flag
            var flag = ShowNode("Flag");
            var fr = flag != null ? flag.GetComponent<MeshRenderer>() : null;
            run.Check("the flag is a plain mesh in its pose", fr != null && flag.GetComponent<SkinnedMeshRenderer>() == null);
            if (fr != null)
            {
                var b = fr.bounds;
                // straight, it is 1.4 m along x and flat in z; the second bone swings its outer half 35 degrees back
                run.Check("the flag stands bent: its outer half swung back", b.size.z > 0.25f && b.size.x < 1.35f, $"bounds {V(b.size)}");
            }
            yield return run.Picture("flag", new Vector3(0.5f, 4.2f, 0f), new Vector3(-0.6f, 5.2f, 3.6f), 40f);
        }

        // ------------------------------------------------------------------------------------------------ budgets and the leave

        void ShowBudgets(SelfTestRun run)
        {
            int lamps = showRoot.GetComponentsInChildren<Light>(false).Count(l => l.enabled && l.type != LightType.Directional);
            var systems = showRoot.GetComponentsInChildren<ParticleSystem>(true);
            int particles = systems.Sum(s => s.main.maxParticles);
            long tris = 0;
            foreach (var mf in showRoot.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                    for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) tris += (long)mf.sharedMesh.GetIndexCount(k) / 3;
            run.Log($"in the level: {lamps} point and spot lights in real time, {systems.Length} particle systems with {particles} particles at most, {tris} triangles");
            run.Check("the level keeps to 24 lights in real time", lamps <= 24, lamps.ToString());
            run.Check("the level keeps to 64 particle systems and 10,000 particles", systems.Length <= 64 && particles <= 10000, $"{systems.Length}, {particles}");
            run.Check("the level keeps to 3,000,000 triangles", tris <= 3000000, tris.ToString());
        }

        IEnumerator ShowLeave(SelfTestRun run, int visit, int hubDogs, int[] hubItems, int hubProbes, List<string> hubMaps)
        {
            string root = showRoot != null ? showRoot.name : null;
            yield return run.ReturnToHub();
            yield return Until(() => !Showcase.IsCurrent, 30f);
            yield return run.WaitGame(2f);
            var left = LeftOf(root, ShowNodes);
            run.Check($"after visit {visit}, no node of the yard is left", left.Count == 0, string.Join(", ", left.ToArray()));
            run.Check($"after visit {visit}, no motion player stands", MotionNow() == null);
            var items = ShowBench.Select(b => Placed(b.id).Count).Concat(ShowSteel.Select(s => Placed(s.id).Count)).ToArray();
            run.Check($"after visit {visit}, no placed item is left in the Hub", items.SequenceEqual(hubItems), $"{string.Join(" ", items)}; before {string.Join(" ", hubItems)}");
            run.Check($"after visit {visit}, no Greydog of the level is left", AnyOf(ShowGreydog) == hubDogs, $"{AnyOf(ShowGreydog)}, {hubDogs} before");
            var probes = TubeKitProbes();
            run.Check($"after visit {visit}, no reflection probe of TubeKit's is left", probes.Count == 0 && SceneProbes() == hubProbes, $"{probes.Count} of TubeKit's, {SceneProbes()} in all, {hubProbes} before");
            var maps = LightmapsNow();
            run.Check($"after visit {visit}, the Hub's lightmaps are its own", string.Join("|", maps.ToArray()) == string.Join("|", hubMaps.ToArray()), string.Join(", ", maps.ToArray()));
            string gone = SoundGroup(out _, out _, out _, out int channels);
            run.Check($"after visit {visit}, nothing plays in TubeKit's sound effects group", gone == null && channels == 0, gone ?? channels + " channels");
        }
    }
}
