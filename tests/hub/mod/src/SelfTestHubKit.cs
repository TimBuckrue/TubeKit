// What every suite of the Hub test mod shares: the suites' list, TubeKit's own parts reached by reflection (as a start
// of the game would reach them), the VendO made to behave as the Hub's or a Facility run's, the player's level and
// resources, and pictures whose pixels a check counts. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;
using ItemSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitHubTest
{
    public partial class HubTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("hub", HubSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("hub-chips", ChipsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("hub-leak", LeakSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("hub-facility", FacilitySuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("hub-upload", UploadSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("hub-upload-restart", UploadSuite.Restart, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("hub-built", BuiltSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("hub-built-restart", BuiltSuite.Restart, new SelfTestOptions { TimeLimitSeconds = 900f });
            // a desktop run's hands restore what they held, as a headset's do (SelfTestDesktopHands.cs)
            DesktopHands.InstallFor(ModInfo.Guid, "hub-built", "hub-built-restart", "hub-facility");
        }
    }

    internal static class Hub
    {
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const string Base = "extref://footlong.base/";
        internal const string Chip = "Module_CHIP";
        internal const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;

        internal static TubeMod Mod => HubTestMod.I.Mod;

        // ------------------------------------------------------------------------------------------------ TubeKit's parts
        internal static Type T(string n) => KitDll.GetType("TubeKit.Backend." + n);
        internal static object Call(string type, string method, params object[] args) =>
            T(type).GetMethods(Any).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);
        internal static object Static(string type, string name)
        {
            var t = T(type);
            var f = t?.GetField(name, Any);
            if (f != null) return f.GetValue(null);
            return t?.GetProperty(name, Any)?.GetValue(null);
        }
        internal static void SetStatic(string type, string name, object v)
        {
            var t = T(type);
            var f = t.GetField(name, Any);
            if (f != null) { f.SetValue(null, v); return; }
            t.GetProperty(name, Any).SetValue(null, v);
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

        /// <summary>the switch the suites need, as test-kit starts without it: TubeKit's vault part on, and the listing again</summary>
        internal static void SwitchOn(SelfTestRun run)
        {
            Call("SaveSwitch", "TurnOnForTests");
            Call("VendoBackend", "Refresh");
            run.Check("mod items in saves are on for this run, so the Hub parts take effect", (bool)Static("HubBackend", "Selling"),
                      "Vendo.Hub " + (Static("HubBackend", "Status") as Feature)?.State);
        }

        // ------------------------------------------------------------------------------------------------ items
        internal static string Id(string id)
        {
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            var it = HubTestMod.I.Package?.Item(id) ?? HubTestMod.I.Gloves?.Item(id);
            return it != null ? it.ContentId : Base + id;
        }

        internal static ItemDef Def(string id)
        {
            try { return ExternalReference<ItemDef>.Create(Id(id)).GetAsset(); }
            catch (Exception) { return null; }
        }

        internal static ItemSpawnerDef Spawner(ItemDef d) => d != null && d.TryGetProperty<ItemSpawnerDef>(out var s) ? s : null;

        internal static int[] Price(ItemDef d) =>
            d != null && d.TryGetProperty<ItemVendableDef>(out var v) && v != null ? new[] { v.Meat, v.Mustard, v.Metal } : null;

        internal static string Three(int[] a) => a == null ? "none" : string.Join(", ", a);

        // ------------------------------------------------------------------------------------------------ the VendO
        internal static ItemSpawner RangeSpawner() =>
            UnityEngine.Object.FindObjectsByType<ItemSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null && s.isActiveAndEnabled)
            ?? UnityEngine.Object.FindObjectsByType<ItemSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);

        /// <summary>
        /// the VendO's mode as the game sets it at its start from the scene: sandbox, or charging as the Hub's VendO
        /// (hub), or charging as a Facility run's (neither). Returns the old one to put back
        /// </summary>
        internal static (bool sandbox, bool hub) Mode(VendOSApp v, bool sandbox, bool hub)
        {
            var old = (v.InSandboxMode, v.InHubMode);
            Set(v, "InSandboxMode", sandbox);
            Set(v, "InHubMode", hub);
            return old;
        }

        /// <summary>the profile's experience for a player level (ExperienceManager: level L starts at 125 L (L - 1))</summary>
        internal static void SetLevel(int level)
        {
            var data = SaveManager.CurrentProfile.GetOrCreateComponent<ExperienceManager.ExperienceSaveData>("footlong.base", "Experience");
            data.Experience = level > 1 ? 125 * level * (level - 1) : 0;
        }

        /// <summary>the item spawner reads the rewards of the player's level again, as at a change of experience</summary>
        internal static void Rewards(ItemSpawner s)
        {
            Set(s, "_lastExperience", -1);
            Set(s, "_lastLevel", -1);
            Invoke(s, "UpdateLevelUpRewards", false);
        }

        /// <summary>the player's own resources (the Hub's VendO charges them), set to these</summary>
        internal static void Wallet(int meat, int mustard, int metal)
        {
            EconomyManager.SubtractCurrency(EconomyManager.GetCurrencies());
            EconomyManager.AddCurrency(new Currencies { Meat = meat, Mustard = mustard, Metal = metal });
        }

        internal static int[] Wallet()
        {
            var c = EconomyManager.GetCurrencies();
            return new[] { c.Meat, c.Mustard, c.Metal };
        }

        /// <summary>a game item or a mod item spawned through the VendO's own item spawner, as the player's press does</summary>
        internal static IEnumerator SpawnFromVendo(SelfTestRun run, ItemSpawner spawner, string id, Action<GameObject> done, float seconds = 60f)
        {
            var def = Def(id);
            if (spawner == null || def == null) { run.Log("VendO spawn of " + id + ": " + (spawner == null ? "no VendO" : "the item does not resolve")); done(null); yield break; }
            string cid = def.RefId.RefId;
            var before = new HashSet<GameObject>(OfItem(cid));
            try { _ = spawner.SpawnItem(def); }
            catch (Exception e) { run.Log("VendO spawn of " + id + ": " + e.GetType().Name + ": " + e.Message); }
            GameObject made = null;
            float t0 = Time.realtimeSinceStartup;
            while (made == null && Time.realtimeSinceStartup - t0 < seconds)
            {
                made = OfItem(cid).FirstOrDefault(g => !before.Contains(g));
                if (made == null) yield return null;
            }
            done(made);
        }

        internal static List<GameObject> OfItem(string contentId)
        {
            var list = new List<GameObject>();
            foreach (var s in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                try { if (s != null && s.ItemDef.RefId == contentId) list.Add(s.gameObject); }
                catch (Exception) { }
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ chips
        internal static List<CHIP> SocketChips(Footlong.Vendo v)
        {
            var list = new List<CHIP>();
            if (F(v, "_chipSockets") is CHIPSocket[] sockets)
                foreach (var s in sockets) if (s != null && s.CurrentChip != null) list.Add(s.CurrentChip);
            return list;
        }

        internal static List<string> Items(CHIP c) => c == null ? new List<string>() : c.StoredItems.Where(d => d != null).Select(d => d.RefId.RefId).ToList();

        internal static bool IsMod(string id) => id != null && id.StartsWith("extref://", StringComparison.Ordinal) && !id.StartsWith(Base, StringComparison.Ordinal);

        internal static string Tail(string id) => id == null ? "null" : id.Substring(id.LastIndexOf('/') + 1);

        // ------------------------------------------------------------------------------------------------ the safe folder
        /// <summary>null when the game's data folder is the runner's private one, else why not</summary>
        internal static string SafeFolder(SelfTestRun run)
        {
            try
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                string unity = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/');
                var args = Environment.GetCommandLineArgs();
                int i = Array.FindIndex(args, a => string.Equals(a, RecompPaths.UserDataArg, StringComparison.OrdinalIgnoreCase));
                string arg = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]).TrimEnd('\\', '/') : null;
                if (!RecompPaths.Redirected) return "the game's data folder is not redirected";
                if (arg == null) return "the game was not started with " + RecompPaths.UserDataArg;
                if (!string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase) || !string.Equals(pdp, arg, StringComparison.OrdinalIgnoreCase))
                    return $"the data folder {pdp} is not the runner's {want}";
                if (string.Equals(pdp, unity, StringComparison.OrdinalIgnoreCase)) return "the data folder is the player's own";
                return null;
            }
            catch (Exception e) { return "the data folder cannot be read (" + e.GetType().Name + ": " + e.Message + ")"; }
        }

        /// <summary>a game file of the profile, decompressed, or null</summary>
        internal static string ProfileFile(string name)
        {
            try
            {
                string file = SaveManager.CurrentProfile.GetFilePath("footlong.base", name) + ".json.gz";
                if (!File.Exists(file)) return null;
                using (var fs = File.OpenRead(file))
                using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
                using (var sr = new StreamReader(gz)) return sr.ReadToEnd();
            }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------------------------------------ pictures
        /// <summary>
        /// whether a 3D object is drawn: pictures from up to six sides of it (its own axes, each side kept only when the
        /// line to the object is clear of other colliders), each twice, its renderers on and off, with the head camera's
        /// layers and post-processing. done gets the most pixels that differ inside its bounds on one side, the pixels
        /// counted there, and a detail that names every side tried and what the renderers are. A check that something is
        /// drawn, where a component check passes while nothing is. The pictures of the best side are kept
        /// </summary>
        /// <param name="roomCulling">
        /// True: the camera culls the Facility's rooms for itself, as the game's head camera does (a PROcclusionCamera on
        /// it: PROcclusionWorld.Cull finds the camera's own room and hides what that room cannot see). False: it takes the
        /// renderers as the head camera's culling of this frame left them, so a room the player is not in is drawn as
        /// hidden
        /// </param>
        /// <param name="only">null: every side; else only that side ("+z" and so on)</param>
        /// <param name="clear">
        /// objects whose colliders do not count as hiding a side: the player's body and the gun an item is on, for an item
        /// the player holds (every side of it is inside the player's own colliders, which draw nothing)
        /// </param>
        internal static IEnumerator Drawn(SelfTestRun run, string name, GameObject target, Action<int, int, string> done, bool roomCulling = false, string only = null,
                                          GameObject[] clear = null)
        {
            if (target == null) { done(-1, 0, "no object"); yield break; }
            var all = target.GetComponentsInChildren<Renderer>(true);
            var rs = all.Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
            string what = $"{all.Length} renderer(s), {rs.Count} on: " + string.Join(", ", all.Select(r => r.name + (r.enabled && r.gameObject.activeInHierarchy ? "" : " (off)")
                                                                                    + " " + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "no material")
                                                                                    + (r.isVisible ? " visible" : " not visible")));
            if (rs.Count == 0) { done(-1, 0, what); yield break; }
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var own = new HashSet<Collider>(target.GetComponentsInChildren<Collider>(true));
            foreach (var c in clear ?? new GameObject[0])
                if (c != null) own.UnionWith(c.GetComponentsInChildren<Collider>(true));
            float dist = Mathf.Clamp(b.extents.magnitude * 6f, 0.25f, 0.8f);
            var t = target.transform;
            var sides = new[] { ("+x", t.right), ("-x", -t.right), ("+y", t.up), ("-y", -t.up), ("+z", t.forward), ("-z", -t.forward) };
            var tried = new List<string>();
            int best = -1, bestTotal = 0;
            string bestSide = null;
            foreach (var (side, dir) in sides)
            {
                if (only != null && side != only) continue;
                var from = b.center + dir * dist;
                // the line from the camera to the object: the first collider it meets that is not the object's
                var hits = Physics.RaycastAll(from, (b.center - from).normalized, dist, ~0, QueryTriggerInteraction.Ignore)
                    .OrderBy(h => h.distance).Where(h => !own.Contains(h.collider)).ToList();
                if (hits.Count > 0 && hits[0].distance < dist - b.extents.magnitude)
                {
                    tried.Add(side + " hidden by " + hits[0].collider.name);
                    continue;
                }
                Color32[] on = null, off = null;
                Matrix4x4 vp = default;
                yield return Shot(run, name + "_" + side.Replace("+", "p").Replace("-", "m") + "_on", from, b.center, 35f, (px, m) => { on = px; vp = m; }, roomCulling);
                foreach (var r in rs) r.enabled = false;
                bool seen = rs.Any(r => r.isVisible);
                yield return Shot(run, name + "_" + side.Replace("+", "p").Replace("-", "m") + "_off", from, b.center, 35f, (px, m) => off = px, roomCulling);
                foreach (var r in rs) if (r != null) r.enabled = true;
                if (on == null || off == null) { tried.Add(side + " no picture"); continue; }
                int n = Differ(on, off, vp, b, out int total, out double mean);
                tried.Add($"{side} {n} of {total}, brightness {mean:F0}, {(seen ? "visible" : "not visible")} to the camera");
                if (n > best) { best = n; bestTotal = total; bestSide = side; }
            }
            string detail = (roomCulling ? "room culling of its own" : "the head camera's room culling") + $", best side {bestSide ?? "none"}; " + string.Join("; ", tried) + "; " + what;
            run.Log($"picture {name}: {detail}");
            done(best, bestTotal, detail);
        }

        /// <summary>the pixels inside the bounds that differ between two pictures, and the mean brightness of the first</summary>
        static int Differ(Color32[] on, Color32[] off, Matrix4x4 vp, Bounds b, out int total, out double mean)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var clip = vp * new Vector4(c.x, c.y, c.z, 1f);
                if (clip.w <= 1e-5f) continue;
                float sx = (clip.x / clip.w * 0.5f + 0.5f) * W, sy = (clip.y / clip.w * 0.5f + 0.5f) * H;
                x0 = Mathf.Min(x0, sx); y0 = Mathf.Min(y0, sy); x1 = Mathf.Max(x1, sx); y1 = Mathf.Max(y1, sy);
            }
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(x0), 0, W), ix1 = Mathf.Clamp(Mathf.CeilToInt(x1), 0, W);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt(y0), 0, H), iy1 = Mathf.Clamp(Mathf.CeilToInt(y1), 0, H);
            int n = 0;
            total = 0;
            double sum = 0;
            foreach (var q in on) sum += 0.2126 * q.r + 0.7152 * q.g + 0.0722 * q.b;
            mean = on.Length > 0 ? sum / on.Length : 0;
            for (int y = iy0; y < iy1; y++)
                for (int x = ix0; x < ix1; x++)
                {
                    total++;
                    var p = on[y * W + x];
                    var q = off[y * W + x];
                    if (System.Math.Abs(p.r - q.r) + System.Math.Abs(p.g - q.g) + System.Math.Abs(p.b - q.b) > 24) n++;
                }
            return n;
        }

        const int W = 960, H = 540;

        /// <summary>the head camera, and the step that gives a camera its post-processing, as TubeKit's own pictures do</summary>
        static Camera Head()
        {
            try { return T("SelfTestGame")?.GetMethod("HeadCamera", Any)?.Invoke(null, null) as Camera; } catch (Exception) { return null; }
        }

        static IEnumerator Shot(SelfTestRun run, string name, Vector3 from, Vector3 look, float fov, Action<Color32[], Matrix4x4> done, bool roomCulling = false)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            var go = new GameObject("TubeKit hub test camera");
            var cam = go.AddComponent<Camera>();
            var head = Head();
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = head != null ? head.cullingMask : ~0;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 100f;
            cam.fieldOfView = fov;
            cam.allowHDR = true;
            try { T("SelfTestGame")?.GetMethod("CopyPipelineData", Any)?.Invoke(null, new object[] { cam, head }); }
            catch (Exception e) { run.Log("picture " + name + ": no post-processing data (" + (e.InnerException ?? e).Message + ")"); }
            go.transform.position = from;
            go.transform.LookAt(look, Mathf.Abs(Vector3.Dot((look - from).normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up);
            // the game's own culling of the Facility's rooms, for this camera's own room (outside the Facility it finds no
            // room and culls nothing)
            if (roomCulling) go.AddComponent<Footlong.PROcclusion.PROcclusionCamera>();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            var prev = RenderTexture.active;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                tex.Apply(false);
                Directory.CreateDirectory(run.OutputFolder);
                File.WriteAllBytes(Path.Combine(run.OutputFolder, run.Suite + "_" + name + ".png"), tex.EncodeToPNG());
                done(tex.GetPixels32(), cam.projectionMatrix * cam.worldToCameraMatrix);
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

        // ------------------------------------------------------------------------------------------------ an item's page
        /// <summary>
        /// the item's page in the VendO's item spawner, as the player opens it: the item spawner made the VendO's current
        /// app first (its Opened makes the folder tree GoToItem reads, which a spawner never opened lacks), then GoToItem.
        /// done gets the page, or null and why
        /// </summary>
        internal static IEnumerator OpenItemPage(SelfTestRun run, ItemSpawner s, ItemDef def, Action<Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage, string> done)
        {
            var notes = new List<string>();
            try { s.VendOS.NavigateAppState(s, null); }
            catch (Exception e) { notes.Add("opening the item spawner: " + e.GetType().Name + ": " + e.Message); }
            float t0 = Time.realtimeSinceStartup;
            while ((F(s, "_currentDirectoryProvider") == null || s.Loading) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            notes.Add($"item spawner open: tree {(F(s, "_currentDirectoryProvider") != null ? "made" : "not made")}, loading {s.Loading}, current app {s.VendOS.CurrentApp?.name ?? "none"}");
            try { s.GoToItem(def); }
            catch (Exception e)
            {
                notes.Add("GoToItem: " + e.GetType().Name + ": " + e.Message);
                try { s.VendOS.NavigateAppState(s, new ItemSpawner.ArmoryAppState(null, Spawner(def))); notes.Add("opened by its state with no folder"); }
                catch (Exception e2) { notes.Add("by its state: " + e2.GetType().Name + ": " + e2.Message); }
            }
            for (int i = 0; i < 10; i++) yield return null;
            var pages = UnityEngine.Object.FindObjectsByType<Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var page = pages.FirstOrDefault(p => p != null && p.isActiveAndEnabled && p.Item == def);
            if (page == null)
                notes.Add($"{pages.Length} item page(s): " + string.Join(", ", pages.Select(p => (p.isActiveAndEnabled ? "on " : "off ") + (p.Item != null ? Tail(p.Item.RefId.RefId) : "no item"))));
            done(page, string.Join("; ", notes));
        }

        /// <summary>a picture of a part of a VendO's screen, straight on, the part filling the frame: run.PixelsIn counts on it</summary>
        internal static IEnumerator ScreenPicture(SelfTestRun run, string name, RectTransform part)
        {
            if (part == null) { run.Log("no screen part for the picture " + name); yield break; }
            yield return null;
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            var center = (c[0] + c[2]) * 0.5f;
            float h = Vector3.Distance(c[0], c[1]), w = Vector3.Distance(c[1], c[2]);
            const float fov = 30f;
            float d = Mathf.Max(h, w * 9f / 16f) * 0.58f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var normal = Vector3.Cross(c[1] - c[0], c[3] - c[0]).normalized;
            if (Vector3.Dot(normal, part.forward) < 0f) normal = -normal;
            yield return run.Picture(name, center - normal * d, center, fov);
        }
    }
}
