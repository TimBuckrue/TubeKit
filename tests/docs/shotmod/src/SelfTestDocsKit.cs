// What every docs suite shares: the suites' list, the game's VendO reached as the test mods reach it, and pictures made
// for a reader: the subject framed level (no roll), lit, clear of anything in front of it, and checked to be drawn.
// Copied from the Hub and wrist test mods (tests\hub\mod\src\SelfTestHubKit.cs), not TubeKit API. Left out of a
// release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using TubeKit;
using UnityEngine;
using ItemSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitDocsShots
{
    public partial class RailKitPlugin
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("docs-start", DocsStart.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-items", DocsItems.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            DocsItems.LoadParts(this);
            Mod.SelfTest.Suite("docs-hub", DocsHub.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-settings", DocsSettings.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("docs-wrist", DocsWrist.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("docs-vendo", DocsVendo.RunItem, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-vendo-folders", DocsVendo.RunFolders, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels", DocsLevels.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels-unity", DocsLevelsUnity.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels-dusk", DocsLevelsUnity.RunDusk, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels-light", DocsLevelsLight.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("docs-levels-terrain", DocsTerrain.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels-terrain-tint", DocsTerrain.RunTint, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels-decals", DocsStuff.RunDecals, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-levels-particles", DocsStuff.RunParticles, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("docs-campaigns", DocsCampaigns.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            // the gun pages work guns by hand: at a headset's pace, as TubeKit's own gun suites run (SelfTestOptions.FrameRate)
            Mod.SelfTest.Suite("docs-guns", DocsGuns.Run, new SelfTestOptions { TimeLimitSeconds = 1800f, FrameRate = 90 });
            // Rail Kit's level made in Unity, for the level suites only (SelfTestDocsLevelsUnity.cs)
            DocsLevelsUnity.Register(Mod);
            // the guide's baked hall and sky yard, read for docs-levels-light only (SelfTestDocsLevelsLight.cs)
            DocsLevelsLight.Register(Mod);
            // the spawn pages' level Range, for docs-spawns only (SelfTestDocsSpawns.cs)
            Mod.SelfTest.Suite("docs-spawns", DocsSpawns.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            DocsSpawns.Register(Mod);
            // Rail Kit's level with the docs terrain, for docs-levels-terrain and docs-levels-terrain-tint only (SelfTestDocsTerrain.cs)
            DocsTerrain.Register(Mod);
            // Rail Kit's level with decals or a campfire, for their suites only (SelfTestDocsStuff.cs)
            DocsStuff.Register(Mod);
            // Rail Kit's gloves, read for docs-gloves only (SelfTestDocsGloves.cs)
            DocsGloves.Register(this);
            // Rail Kit's skin and its prop with a game part, each read for its own suite only (SelfTestDocsSkins.cs)
            DocsSkins.Register(this);
            // Rail Kit's threaded pistol, read for docs-muzzle only (SelfTestDocsMuzzle.cs)
            DocsMuzzle.Register(this);
            DocsMelee.Register(this);
            DocsMuzzleDevice.Register(this);
            // Rail Kit's level of moving parts, read for docs-motion only (SelfTestDocsMotion.cs)
            DocsMotion.Register(this);
            // Rail Kit's course, for docs-course only (SelfTestDocsCourse.cs)
            Mod.SelfTest.Suite("docs-course", DocsCourse.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            DocsCourse.Register(Mod);
            // the showcase level and its course, read for docs-showcase and docs-showcase-course only (SelfTestDocsShowcase.cs)
            DocsShowcase.Register(this);
        }
    }

    internal static class Docs
    {
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const string Base = "extref://footlong.base/";
        internal const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        /// <summary>the darkest mean brightness (of 255) a picture may have</summary>
        internal const float MinBrightness = 25f;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;

        internal static TubeMod Mod => RailKitPlugin.I.Mod;

        // ------------------------------------------------------------------------------------------------ reflection
        internal static Type T(string n) => KitDll.GetType("TubeKit.Backend." + n);

        internal static object Static(string type, string name)
        {
            var t = T(type);
            var f = t?.GetField(name, Any);
            if (f != null) return f.GetValue(null);
            return t?.GetProperty(name, Any)?.GetValue(null);
        }

        internal static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(name, Any);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            }
            return null;
        }

        internal static void Set(object o, string name, object v)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any);
                if (f != null) { f.SetValue(o, v); return; }
                var p = t.GetProperty(name, Any);
                if (p != null && p.GetSetMethod(true) != null) { p.GetSetMethod(true).Invoke(o, new[] { v }); return; }
            }
            throw new MissingMemberException(o?.GetType().Name, name);
        }

        internal static object Invoke(object o, string name, params object[] args)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethods(Any).FirstOrDefault(x => x.Name == name && !x.IsGenericMethodDefinition && x.GetParameters().Length == args.Length);
                if (m != null) return m.Invoke(o, args);
            }
            throw new MissingMethodException(o?.GetType().Name, name);
        }

        // ------------------------------------------------------------------------------------------------ items
        internal static string Id(string id)
        {
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            var it = RailKitPlugin.I.Package?.Item(id);
            return it != null ? it.ContentId : Base + id;
        }

        internal static ItemDef Def(string id)
        {
            try { return ExternalReference<ItemDef>.Create(Id(id)).GetAsset(); }
            catch (Exception) { return null; }
        }

        internal static ItemSpawnerDef Spawner(ItemDef d) => d != null && d.TryGetProperty<ItemSpawnerDef>(out var s) ? s : null;

        internal static string Tail(string id) => id == null ? "null" : id.Substring(id.LastIndexOf('/') + 1);

        /// <summary>the objects of an item in the scene, by its content ID</summary>
        internal static List<GameObject> OfItem(string contentId)
        {
            var list = new List<GameObject>();
            foreach (var s in UnityEngine.Object.FindObjectsByType<Footlong.Serialization.SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                try { if (s != null && s.ItemDef.RefId == contentId) list.Add(s.gameObject); }
                catch (Exception) { }
            }
            return list;
        }

        /// <summary>the BuiltItem TubeKit made for a spawned object of this mod, or null</summary>
        internal static BuiltItem Built(GameObject go) => go == null ? null : Mod.Items.Live.FirstOrDefault(b => b != null && b.Root == go);

        /// <summary>the player's head, flattened forward, and a point in front of the player at a height above the floor under the head</summary>
        internal static void Player(out Vector3 head, out Vector3 forward)
        {
            var h = Singleton<Footlong.Player>.I != null ? Singleton<Footlong.Player>.I.Head : null;
            head = h != null ? h.position : Vector3.up * 1.6f;
            forward = h != null ? Vector3.ProjectOnPlane(h.forward, Vector3.up).normalized : Vector3.forward;
            if (forward.sqrMagnitude < 0.5f) forward = Vector3.forward;
        }

        // ------------------------------------------------------------------------------------------------ the VendO
        internal static ItemSpawner RangeSpawner() =>
            UnityEngine.Object.FindObjectsByType<ItemSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null && s.isActiveAndEnabled)
            ?? UnityEngine.Object.FindObjectsByType<ItemSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);

        /// <summary>the VendO's mode as the game sets it at its start: sandbox, or charging as the Hub's VendO. Returns the old one</summary>
        internal static (bool sandbox, bool hub) Mode(VendOSApp v, bool sandbox, bool hub)
        {
            var old = (v.InSandboxMode, v.InHubMode);
            Set(v, "InSandboxMode", sandbox);
            Set(v, "InHubMode", hub);
            return old;
        }

        /// <summary>
        /// the item's page in the VendO's item spawner, as the player opens it: the item spawner made the VendO's current
        /// app first, then GoToItem. done gets the page, or null and why
        /// </summary>
        internal static IEnumerator OpenItemPage(ItemSpawner s, ItemDef def, Action<Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage, string> done)
        {
            var notes = new List<string>();
            try { s.VendOS.NavigateAppState(s, null); }
            catch (Exception e) { notes.Add("opening the item spawner: " + e.GetType().Name + ": " + e.Message); }
            float t0 = Time.realtimeSinceStartup;
            while ((F(s, "_currentDirectoryProvider") == null || s.Loading) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            try { s.GoToItem(def); }
            catch (Exception e) { notes.Add("GoToItem: " + e.GetType().Name + ": " + e.Message); }
            for (int i = 0; i < 15; i++) yield return null;
            var page = UnityEngine.Object.FindObjectsByType<Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p != null && p.isActiveAndEnabled && p.Item == def);
            if (page == null) notes.Add("no item page of it is shown");
            done(page, string.Join("; ", notes));
        }

        /// <summary>the text a TMP field of an object shows, or null</summary>
        internal static string Text(object o, string field)
        {
            var t = F(o, field) as TMPro.TMP_Text;
            return t != null && t.isActiveAndEnabled ? t.text : null;
        }

        /// <summary>
        /// what a VendO's screen offers now, for the log and the pages' steps: every button shown, with its label and where
        /// it is on the screen (fractions from the screen's top left), and the current app
        /// </summary>
        internal static void Describe(SelfTestRun run, VendOSApp v, string when)
        {
            var screen = v.GetComponent<RectTransform>();
            var lines = new List<string>();
            var sc = new Vector3[4];
            screen.GetWorldCorners(sc);       // bottom left, top left, top right, bottom right
            foreach (var b in v.GetComponentsInChildren<UnityEngine.UI.Button>(false))
            {
                if (b == null || !b.isActiveAndEnabled) continue;
                var label = string.Join(" ", b.GetComponentsInChildren<TMPro.TMP_Text>(false).Where(t => t.isActiveAndEnabled && t.text.Trim().Length > 0)
                                              .Select(t => t.text.Trim().Replace("\n", " ")));
                var c = new Vector3[4];
                (b.transform as RectTransform)?.GetWorldCorners(c);
                var mid = (c[0] + c[2]) * 0.5f;
                float fx = Vector3.Dot(mid - sc[1], (sc[2] - sc[1]).normalized) / Vector3.Distance(sc[1], sc[2]);
                float fy = Vector3.Dot(mid - sc[1], (sc[0] - sc[1]).normalized) / Vector3.Distance(sc[1], sc[0]);
                if (fx < -0.02f || fx > 1.02f || fy < -0.02f || fy > 1.02f) continue;      // scrolled out of the screen
                lines.Add($"  [{(label.Length > 0 ? label : b.name)}] at {fx:F2} across, {fy:F2} down" + (b.interactable ? "" : " (dimmed)"));
            }
            run.Log($"the VendO's screen {when}: app {(v.CurrentApp != null ? v.CurrentApp.AppName : "none")}, {lines.Count} buttons shown:\n" + string.Join("\n", lines));
        }

        /// <summary>a picture of what the VendO's screen shows when a check failed, named failed_&lt;what&gt;</summary>
        internal static IEnumerator FailedPicture(SelfTestRun run, VendOSApp v, string what)
        {
            if (v == null) yield break;
            Describe(run, v, "when it failed (" + what + ")");
            yield return ScreenPicture(run, "failed_" + what, v.GetComponent<RectTransform>());
        }

        /// <summary>a picture of a whole VendO screen, straight on, the screen filling the frame</summary>
        internal static IEnumerator VendoPicture(SelfTestRun run, string name, VendOSApp v) => ScreenPicture(run, name, v.GetComponent<RectTransform>());

        /// <summary>a picture of a part of a screen, straight on, the part filling the frame: run.PixelsIn counts on it</summary>
        internal static IEnumerator ScreenPicture(SelfTestRun run, string name, RectTransform part)
        {
            if (part == null) { run.Check("picture " + name + ": the screen is there", false, "no screen part to picture"); yield break; }
            yield return null;
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            var center = (c[0] + c[2]) * 0.5f;
            float h = Vector3.Distance(c[0], c[1]), w = Vector3.Distance(c[1], c[2]);
            const float fov = 30f;
            float d = Mathf.Max(h, w * 9f / 16f) * 0.55f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var normal = Vector3.Cross(c[1] - c[0], c[3] - c[0]).normalized;
            if (Vector3.Dot(normal, part.forward) < 0f) normal = -normal;
            yield return run.Picture(name, center - normal * d, center, fov);
            Bright(run, name);
        }

        internal static void Bright(SelfTestRun run, string name)
        {
            run.Check($"picture {name}: taken, and light enough to see", run.LastPictureBrightness >= MinBrightness,
                      run.LastPictureBrightness < 0 ? "the picture failed (see the log)" : $"mean brightness {run.LastPictureBrightness:F0} of 255, at least {MinBrightness:F0} wanted");
        }

        // ------------------------------------------------------------------------------------------------ objects
        internal static Bounds? BoundsOf(params GameObject[] gos)
        {
            Bounds? b = null;
            foreach (var go in gos)
            {
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r is ParticleSystemRenderer) continue;
                    if (b == null) b = r.bounds;
                    else { var x = b.Value; x.Encapsulate(r.bounds); b = x; }
                }
            }
            return b;
        }

        /// <summary>the floor under a point (the first surface straight down), or null</summary>
        internal static float? FloorUnder(Vector3 p)
        {
            return Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : (float?)null;
        }

        /// <summary>what makes a picture good enough for a reader: how much of the frame's width the subject spans, and how light it is</summary>
        internal sealed class Look
        {
            internal float Elevation = 0f;          // degrees above level, no roll
            internal float WidthShare = 0.66f;      // the share of the frame's width the subject spans
            internal float MinShare = 0.45f, MaxShare = 0.85f;
            internal float Fov = 30f;
            internal bool Lights = true;            // key and fill lights of the picture's own, tuned to the subject
            internal float MinBrightness = 55f;     // the subject's mean brightness on the check render, at least
            internal GameObject[] Apart;            // parts of the subject that must each show with pixels of their own
            internal bool Lens = true;              // taken through a lens with an open aperture (LensPicture)
            internal float Sharp = 3f / 900f;       // the widest blur anywhere on the subject, as a share of the frame's height
            internal float FarBlur = 0.06f;         // the blur of what is far behind the subject, as a share of the frame's height
            internal float MaxAperture = 0.08f;     // the aperture's diameter in meters, at most
            internal int Samples = 160;             // the renders one lens picture is the mean of
        }

        /// <summary>
        /// a picture of objects for a reader. The camera looks at them from <paramref name="side"/> (flattened), raised by
        /// the look's elevation, with no roll, at the distance where they span the look's share of the frame's width
        /// (as seen from there). When something stands between, it turns about them in steps of 20 degrees until the view
        /// is clear. With lights on, a key light and a fill light of the picture's own light the subject from the
        /// camera's side, made stronger or weaker until the subject's mean brightness is readable. Checks that the
        /// subject is drawn, spans a sensible share of the frame, and is neither too dark nor washed out, on a check
        /// render, so a picture a reader cannot use fails its run
        /// </summary>
        internal static IEnumerator Frame(SelfTestRun run, string name, GameObject[] subject, Vector3 side, Look look)
        {
            var bb = BoundsOf(subject);
            if (bb == null) { run.Check($"picture {name}: its subject is there", false, "nothing to picture"); yield break; }
            var b = bb.Value;
            var target = b.center;
            var own = new HashSet<Collider>(subject.Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<Collider>(true)));
            side = Vector3.ProjectOnPlane(side, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.forward;
            side.Normalize();
            Vector3 from = Vector3.zero;
            var tried = new List<string>();
            // the middle of the bounds, then the middle of each part, the largest first (at most 32)
            var points = new List<Vector3> { target };
            points.AddRange(subject.Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<Renderer>(false))
                .Where(r => r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer) && r.bounds.size.sqrMagnitude > 0f)
                .OrderByDescending(r => r.bounds.size.sqrMagnitude).Take(32).Select(r => r.bounds.center));
            foreach (float yaw in new[] { 0f, 20f, -20f, 40f, -40f })
            {
                var flat = Quaternion.AngleAxis(yaw, Vector3.up) * side;
                var dir = (flat * Mathf.Cos(look.Elevation * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(look.Elevation * Mathf.Deg2Rad)).normalized;
                float dist = DistanceFor(b, target, dir, look);
                var at = target + dir * dist;
                var inside = Physics.OverlapSphere(at, 0.04f, ~0, QueryTriggerInteraction.Ignore).FirstOrDefault(c => !own.Contains(c));
                if (inside != null) { tried.Add($"{yaw:F0} degrees: the camera would stand inside {inside.name}"); continue; }
                // the middle and the middle of each of the subject's parts must be in view, not only the middle of their
                // bounds: a subject whose bounds reached past a VendO passed with the rifle behind it (docs-items, trial 1)
                string hider = null;
                int hidden = 0;
                foreach (var p in points)
                {
                    float d = Vector3.Distance(at, p);
                    var hit = Physics.RaycastAll(at, (p - at).normalized, d, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !own.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                    if (hit.collider == null || hit.distance >= d - 0.03f) continue;
                    hidden++;
                    if (hider == null) hider = hit.collider.name;
                }
                if (hidden > points.Count / 4 || (points.Count > 0 && IsHidden(at, points[0], own)))
                { tried.Add($"{yaw:F0} degrees: {hidden} of {points.Count} points of it hidden, by {hider}"); continue; }
                from = at;
                tried.Add($"{yaw:F0} degrees: clear, {dist:F2} m");
                break;
            }
            if (!run.Check($"picture {name}: a clear view of its subject", from != Vector3.zero, string.Join("; ", tried))) yield break;

            var lights = new List<Light>();
            if (look.Lights) lights = Studio(b, from, target);
            Shape shape = null;
            float gain = 1f;
            for (int round = 0; round < 6; round++)
            {
                yield return Measure(subject, from, target, look.Fov, s => shape = s);
                if (shape == null || !look.Lights || shape.Pixels < 200) break;
                if (shape.Brightness < 85f) gain = 1.7f;
                else if (shape.Brightness > 185f) gain = 0.6f;
                else break;
                foreach (var l in lights) l.intensity *= gain;
            }
            if (shape == null) shape = new Shape();
            run.Check($"picture {name}: its subject is drawn", shape.Pixels > 200, $"{shape.Pixels} of 57600 pixels change with its renderers off");
            run.Check($"picture {name}: the subject spans {look.MinShare:P0} to {look.MaxShare:P0} of the frame's width", shape.WidthShare >= look.MinShare && shape.WidthShare <= look.MaxShare,
                      $"{shape.WidthShare:P0} of the width, {shape.HeightShare:P0} of the height");
            run.Check($"picture {name}: the subject is light enough to read and not washed out", shape.Brightness >= look.MinBrightness && shape.Brightness <= 215f,
                      $"its mean brightness {shape.Brightness:F0} of 255 ({look.MinBrightness:F0} to 215 wanted)" + (lights.Count > 0 ? $", picture lights at {lights[0].intensity:F2} and {lights[1].intensity:F2}" : ""));
            if (look.Apart != null)
                foreach (var part in look.Apart.Where(g => g != null))
                {
                    Shape mine = null;
                    yield return Measure(new[] { part }, from, target, look.Fov, s => mine = s);
                    int px = mine != null ? mine.Pixels : 0;
                    run.Check($"picture {name}: {part.name} shows with pixels of its own", px > 150, $"{px} of 57600 pixels change with its renderers alone off");
                }
            yield return run.Picture(name, from, target, look.Fov);
            Bright(run, name);
            if (look.Lens && run.LastPictureBrightness >= 0f) yield return LensPicture(run, name, subject, from, target, look);
            foreach (var l in lights) if (l != null) UnityEngine.Object.Destroy(l.gameObject);
        }

        // ------------------------------------------------------------------------------------------------ the lens
        /// <summary>
        /// the picture run.Picture just took, taken again through a lens with an open aperture and written over its file.
        /// The subject is sharp and everything else is out of focus by its distance from the subject, as a camera draws
        /// it: the further behind or in front, the wider its blur. No blur filter is used. The picture is the mean of
        /// many renders (Look.Samples), each from another point of the aperture's disk, with the frame held still on the
        /// plane of focus by shifting the view frustum, so the renders agree only where the subject is. The focus
        /// distance is the one at which the subject's nearest and furthest points blur the same. The aperture is as wide
        /// as the subject allows (Look.Sharp), and no wider than gives a far background the blur of Look.FarBlur.
        /// The renders are added in linear light, so a bright spot behind the subject spreads into a disk
        /// </summary>
        static IEnumerator LensPicture(SelfTestRun run, string name, GameObject[] subject, Vector3 from, Vector3 target, Look look)
        {
            const int w = 1600, h = 900;
            string file = null;
            try
            {
                string stem = T("SelfTestSession")?.GetMethod("FileStem", Any)?.Invoke(null, new object[] { run.Suite + "_" + name }) as string;
                if (stem != null) file = Path.Combine(run.OutputFolder ?? "", stem + ".png");
            }
            catch (Exception) { }
            if (file == null || !File.Exists(file)) { run.Check($"picture {name}: taken through the lens", false, "the plain picture's file was not found"); yield break; }

            var fwd = (target - from).normalized;
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (right.sqrMagnitude < 0.5f) right = Vector3.right;
            var up = Vector3.Cross(fwd, right).normalized;
            float dn = float.MaxValue, df = 0f;
            foreach (var r in subject.Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is LineRenderer || r.bounds.size.sqrMagnitude <= 0f) continue;
                // the renderer's own box, turned as it is: its box along the world's axes is far deeper for a long part
                // held at an angle to them (a rifle 0.9 m long measured 0.6 m deep from its side)
                // A skinned mesh's own box is in its root bone's space and is set by hand in the game (a glove's read
                // 7 m deep): its box in the world is what it draws in
                bool skinned = r is SkinnedMeshRenderer;
                var lb = skinned ? r.bounds : r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var c = skinned ? corner : r.transform.TransformPoint(corner);
                    float d = Vector3.Dot(c - from, fwd);
                    dn = Mathf.Min(dn, d);
                    df = Mathf.Max(df, d);
                }
            }
            if (df <= 0f) dn = df = Vector3.Distance(from, target);
            dn = Mathf.Max(dn, 0.1f);
            df = Mathf.Max(df, dn);
            float focus = 2f * dn * df / (dn + df);
            float tv = Mathf.Tan(look.Fov * 0.5f * Mathf.Deg2Rad);
            float frame = 2f * focus * tv;                         // the frame's height on the plane of focus, in meters
            float spread = Mathf.Max((focus - dn) / dn, 1e-4f);    // the blur of the subject's ends, per meter of aperture and of frame
            float aperture = Mathf.Min(look.Sharp * frame / spread, Mathf.Min(look.FarBlur * frame, look.MaxAperture));
            int n = Mathf.Max(8, look.Samples);

            Camera head = null;
            try { head = T("SelfTestGame")?.GetMethod("HeadCamera", Any)?.Invoke(null, null) as Camera; } catch (Exception) { }
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "TubeKit docs lens " + name, antiAliasing = 2 };
            rt.Create();
            var go = new GameObject("TubeKit docs lens camera");
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            int taken = 0;
            string failed = null;
            try
            {
                // the camera of run.Picture: the head camera's layers, sky, and post-processing
                var cam = go.AddComponent<Camera>();
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.targetTexture = rt;
                cam.clearFlags = CameraClearFlags.Skybox;
                if (head != null)
                {
                    cam.backgroundColor = head.backgroundColor;
                    if (head.clearFlags == CameraClearFlags.SolidColor) cam.clearFlags = CameraClearFlags.SolidColor;
                }
                cam.cullingMask = head != null ? head.cullingMask : ~0;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = head != null ? Mathf.Max(head.farClipPlane, 100f) : 1000f;
                cam.fieldOfView = look.Fov;
                cam.allowHDR = true;
                try { T("SelfTestGame")?.GetMethod("CopyPipelineData", Any)?.Invoke(null, new object[] { cam, head }); } catch (Exception) { }
                go.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);

                float near = cam.nearClipPlane, far = cam.farClipPlane, k = near / focus;
                float hh = focus * tv, hw = hh * w / h;
                var toLinear = new float[256];
                for (int i = 0; i < 256; i++) { float c = i / 255f; toLinear[i] = c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f); }
                var sum = new float[w * h * 3];
                // -1 is a frame for the camera to settle, not kept. The rest are spread evenly over the aperture's disk
                for (int i = -1; i < n; i++)
                {
                    float rr = i < 0 ? 0f : aperture * 0.5f * Mathf.Sqrt((i + 0.5f) / n), th = i * 2.39996323f;
                    float ox = rr * Mathf.Cos(th), oy = rr * Mathf.Sin(th);
                    go.transform.position = from + right * ox + up * oy;
                    cam.projectionMatrix = Matrix4x4.Frustum((-hw - ox) * k, (hw - ox) * k, (-hh - oy) * k, (hh - oy) * k, near, far);
                    yield return new WaitForEndOfFrame();
                    if (i < 0) continue;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                    RenderTexture.active = prev;
                    var px = tex.GetRawTextureData<Color32>();
                    if (px.Length != w * h) { failed = $"a render of {px.Length} pixels, {w * h} wanted"; break; }
                    for (int p = 0, j = 0; p < px.Length; p++)
                    {
                        var c = px[p];
                        sum[j++] += toLinear[c.r];
                        sum[j++] += toLinear[c.g];
                        sum[j++] += toLinear[c.b];
                    }
                    taken++;
                }
                if (failed == null && taken > 0)
                {
                    var outPx = new Color32[w * h];
                    float inv = 1f / taken;
                    for (int p = 0, j = 0; p < outPx.Length; p++)
                    {
                        outPx[p] = new Color32(ToSrgb(sum[j++] * inv), ToSrgb(sum[j++] * inv), ToSrgb(sum[j++] * inv), 255);
                    }
                    tex.SetPixels32(outPx);
                    tex.Apply(false);
                    File.WriteAllBytes(file, tex.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = prev;
                var cam = go.GetComponent<Camera>();
                if (cam != null) cam.targetTexture = null;
                UnityEngine.Object.Destroy(go);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
            }
            run.Check($"picture {name}: taken through the lens", failed == null && taken == n,
                      failed ?? $"{taken} of {n} renders, aperture {aperture * 1000f:F0} mm, focus at {focus:F2} m (the subject from {dn:F2} to {df:F2} m), the frame {frame:F2} m high there");
        }

        static byte ToSrgb(float v)
        {
            v = v <= 0.0031308f ? v * 12.92f : 1.055f * Mathf.Pow(v, 1f / 2.4f) - 0.055f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
        }

        /// <summary>whether something not of the subject stands between the camera and a point</summary>
        static bool IsHidden(Vector3 at, Vector3 p, HashSet<Collider> own)
        {
            float d = Vector3.Distance(at, p);
            var hit = Physics.RaycastAll(at, (p - at).normalized, d, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !own.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
            return hit.collider != null && hit.distance < d - 0.03f;
        }

        /// <summary>the distance at which the bounds, seen along dir, span the look's share of the width (and at most 85 % of the height)</summary>
        static float DistanceFor(Bounds b, Vector3 target, Vector3 dir, Look look)
        {
            var fwd = -dir;
            var right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (right.sqrMagnitude < 0.5f) right = Vector3.right;
            var up = Vector3.Cross(fwd, right).normalized;
            float w = 0, h = 0, depth = 0;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)) - target;
                w = Mathf.Max(w, Mathf.Abs(Vector3.Dot(c, right)));
                h = Mathf.Max(h, Mathf.Abs(Vector3.Dot(c, up)));
                depth = Mathf.Max(depth, Mathf.Abs(Vector3.Dot(c, fwd)));
            }
            float tv = Mathf.Tan(look.Fov * 0.5f * Mathf.Deg2Rad), th = tv * 16f / 9f;
            float d = Mathf.Max(w / (th * look.WidthShare), h / (tv * 0.85f));
            return Mathf.Max(0.2f, d + depth);
        }

        /// <summary>a key light above and to the left of the camera and a fill light to its right, both aimed at the subject</summary>
        static List<Light> Studio(Bounds b, Vector3 camera, Vector3 target)
        {
            var toCam = (camera - target).normalized;
            var right = Vector3.Cross(Vector3.up, -toCam).normalized;
            float d = Vector3.Distance(camera, target);
            Light Make(string n, Vector3 at, float intensity)
            {
                var go = new GameObject("TubeKit docs " + n + " light");
                go.transform.position = at;
                go.transform.LookAt(target);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 60f;
                l.range = d * 4f + 2f;
                l.intensity = intensity;
                l.color = new Color(1f, 0.97f, 0.92f);
                l.shadows = LightShadows.None;
                return l;
            }
            return new List<Light>
            {
                Make("key", target + toCam * d - right * d * 0.6f + Vector3.up * d * 0.7f, 2.5f),
                Make("fill", target + toCam * d + right * d * 0.8f + Vector3.up * d * 0.1f, 1.0f),
            };
        }

        /// <summary>the subject as a check render sees it</summary>
        internal sealed class Shape
        {
            internal int Pixels;
            internal float WidthShare, HeightShare, Brightness;
        }

        /// <summary>a 320 x 180 check render with the subject's renderers on and off: the pixels that change are the subject's</summary>
        static IEnumerator Measure(GameObject[] subject, Vector3 from, Vector3 look, float fov, Action<Shape> done)
        {
            const int w = 320, h = 180;
            Color32[] on = null, off = null;
            yield return Render(from, look, fov, px => on = px);
            var rs = subject.Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<Renderer>(false)).Where(x => x.enabled).ToList();
            foreach (var x in rs) x.enabled = false;
            yield return Render(from, look, fov, px => off = px);
            foreach (var x in rs) if (x != null) x.enabled = true;
            if (on == null || off == null) { done(null); yield break; }
            var s = new Shape();
            int x0 = w, x1 = -1, y0 = h, y1 = -1;
            double sum = 0;
            for (int i = 0; i < on.Length; i++)
            {
                if (System.Math.Abs(on[i].r - off[i].r) + System.Math.Abs(on[i].g - off[i].g) + System.Math.Abs(on[i].b - off[i].b) <= 24) continue;
                s.Pixels++;
                int x = i % w, y = i / w;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
                sum += 0.2126 * on[i].r + 0.7152 * on[i].g + 0.0722 * on[i].b;
            }
            if (s.Pixels > 0)
            {
                s.WidthShare = (x1 - x0 + 1) / (float)w;
                s.HeightShare = (y1 - y0 + 1) / (float)h;
                s.Brightness = (float)(sum / s.Pixels);
            }
            done(s);
        }

        static IEnumerator Render(Vector3 from, Vector3 look, float fov, Action<Color32[]> done)
        {
            const int w = 320, h = 180;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            var go = new GameObject("TubeKit docs check camera");
            var cam = go.AddComponent<Camera>();
            Camera head = null;
            try { head = T("SelfTestGame")?.GetMethod("HeadCamera", Any)?.Invoke(null, null) as Camera; } catch (Exception) { }
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = head != null ? head.cullingMask : ~0;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 200f;
            cam.fieldOfView = fov;
            try { T("SelfTestGame")?.GetMethod("CopyPipelineData", Any)?.Invoke(null, new object[] { cam, head }); } catch (Exception) { }
            go.transform.position = from;
            go.transform.LookAt(look, Vector3.up);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            var prev = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                done(tex.GetPixels32());
            }
            finally
            {
                RenderTexture.active = prev;
                UnityEngine.Object.Destroy(tex);
                UnityEngine.Object.Destroy(go);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        /// <summary>an item put at a pose, its body with it, as TubeKit's gun suites put one (tests\templates, Kit.Put)</summary>
        internal static void Put(GameObject g, Vector3 pos, Quaternion rot)
        {
            if (g == null) return;
            var rb = g.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = pos; rb.rotation = rot; }
            g.transform.SetPositionAndRotation(pos, rot);
            Physics.SyncTransforms();
        }

        /// <summary>
        /// a picture of screen parts in the world, straight on, their union filling the frame with a margin: the wrist
        /// menu's tabs and page, without what floats around it
        /// </summary>
        internal static IEnumerator PictureOfParts(SelfTestRun run, string name, IList<RectTransform> parts, float margin = 0.12f)
        {
            parts = parts.Where(p => p != null).ToList();
            if (parts.Count == 0) { run.Check("picture " + name + ": the screen parts are there", false, "none"); yield break; }
            yield return null;
            var basis = parts[0];
            var normal = basis.forward.normalized;
            var right = basis.right.normalized;
            var up = basis.up.normalized;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            var origin = basis.position;
            var c = new Vector3[4];
            foreach (var p in parts)
            {
                p.GetWorldCorners(c);
                foreach (var w in c)
                {
                    float x = Vector3.Dot(w - origin, right), y = Vector3.Dot(w - origin, up);
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
            }
            var center = origin + right * (x0 + x1) * 0.5f + up * (y0 + y1) * 0.5f;
            float wd = (x1 - x0) * (1f + 2f * margin), ht = (y1 - y0) * (1f + 2f * margin);
            const float fov = 30f;
            float d = Mathf.Max(ht, wd * 9f / 16f) * 0.5f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            yield return run.Picture(name, center - normal * d, center, fov);
            Bright(run, name);
        }

        /// <summary>null when the game's data folder is the runner's private one, else why not (the Hub suite changes the profile)</summary>
        internal static string SafeFolder(SelfTestRun run)
        {
            try
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                if (!RecompPaths.Redirected) return "the game's data folder is not redirected";
                if (!string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase)) return $"the data folder {pdp} is not the runner's {want}";
                return null;
            }
            catch (Exception e) { return "the data folder cannot be read (" + e.GetType().Name + ": " + e.Message + ")"; }
        }
    }
}
