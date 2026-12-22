// What every suite of the gloves test mod shares: the suites' list, the player's glove slots worn and emptied the way
// the wrist menu does it, what each drawn hand wears, the game's Cosmetics data and file, TubeKit's record, pictures
// of a pair of worn gloves laid out flat, and the pattern's colors counted in a picture. The game's classes are named
// here only to look at what TubeKit made and to do what a player's hand does. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;
using VendoSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitGlovesTest
{
    public partial class GlovesTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("gloves-probe", ProbeSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("gloves", GlovesSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("gloves-control", ControlSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("gloves-restart", RestartSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("gloves-missing", MissingSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
        }
    }

    /// <summary>where a suite works: in front of the player</summary>
    internal sealed class Place
    {
        /// <summary>the height above the floor an item is put at, as TubeKit's hand suites put theirs</summary>
        public const float Height = 1.2f;
        /// <summary>Base: under the head, 1.2 m above the floor (on the desktop the head is at the floor)</summary>
        public Vector3 Head, Base, Fwd, Right;
        public Vector3 Front(float along, float side = 0f, float up = -0.25f) => Head + Fwd * along + Right * side + Vector3.up * up;
        public Quaternion Facing => Quaternion.LookRotation(Fwd, Vector3.up);
        /// <summary>a point in front, 1.2 m above the floor under the player, clear of the floor's colliders</summary>
        public Vector3 Table(float along, float side = 0f, float up = 0f) => Base + Fwd * along + Right * side + Vector3.up * up;

        public static Place Now()
        {
            var player = Singleton<Player>.I;
            var head = player != null ? player.Head : null;
            var p = new Place { Head = head != null ? head.position : Vector3.up * 1.6f };
            p.Base = p.Head + Vector3.up * Height;
            // the floor: the highest hit of a ray down from 2 m above the head, not the player's own (tests\hands' Place)
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(p.Head + Vector3.up * 2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && (player == null || !h.collider.transform.IsChildOf(player.transform)) && h.distance < best)
                {
                    best = h.distance;
                    p.Base = h.point + Vector3.up * Height;
                }
            p.Fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (p.Fwd.sqrMagnitude < 0.5f) p.Fwd = Vector3.forward;
            p.Right = Vector3.Cross(Vector3.up, p.Fwd).normalized;
            return p;
        }
    }

    /// <summary>private members of the game's objects, read for a check</summary>
    internal static class R
    {
        public const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static object Get(object o, string field)
        {
            if (o == null) return null;
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(field, All);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(field, All);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            }
            return null;
        }
    }

    internal static class Kit
    {
        internal const string Base = "extref://footlong.base/";
        internal const string Grid = "TestGridGloves", Stripes = "TestStripeGloves", Camo = "TestCamoGridGloves";
        internal const string GridTemplate = "Gloves_Tactical_1", StripeTemplate = "Gloves_Utility_1", CamoTemplate = "Gloves_Camo_1";
        /// <summary>the textures' names as TubeKit names them: the file's name</summary>
        internal const string GridTexture = "grid", StripeTexture = "stripes";
        internal const string GloveFolder = "extref://footlong.base/ItemSpawnerFolder/Wearables/Gloves";
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const string G17 = "G17Gen3";
        /// <summary>the content module of this mod's items: no line of the game's files may hold it</summary>
        internal static string ModModule => "extref://" + Mod.ContentModule + "/";

        internal static GlovesTestMod Plugin => GlovesTestMod.I;
        internal static TubeMod Mod => GlovesTestMod.I.Mod;

        internal static PackageItem Item(string id) => Plugin.Package?.Item(id);

        internal static string Id(string id)
        {
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            var it = Item(id);
            if (it != null) return it.ContentId;
            // the mod's own gloves keep their content IDs when the package is not read (the control, the missing step)
            return id == Grid || id == Stripes || id == Camo ? ModModule + "Item/" + id : Base + "Item/" + id;
        }

        internal static ItemDef Def(string id)
        {
            try { return ExternalReference<ItemDef>.Create(Id(id)).GetAsset(); }
            catch (Exception) { return null; }
        }

        internal static IEnumerator LoadRange(SelfTestRun run, Action<Place> done)
        {
            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            done(Place.Now());
        }

        /// <summary>the object a spawn made of an item, by its save component's item (on or off)</summary>
        internal static List<GameObject> OfItem(string contentId)
        {
            var list = new List<GameObject>();
            foreach (var s in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                try { if (s != null && s.ItemDef.RefId == contentId) list.Add(s.gameObject); }
                catch (Exception) { }
            }
            return list;
        }

        /// <summary>a spawn through the VendO's own item spawner when the level has one, else the game's own spawn</summary>
        internal static IEnumerator Spawn(SelfTestRun run, string id, Vector3 at, Action<GameObject> done)
        {
            string cid = Id(id);
            var spawner = UnityEngine.Object.FindObjectsByType<VendoSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);
            var def = Def(cid);
            GameObject made = null;
            if (spawner != null && def != null)
            {
                var before = new HashSet<GameObject>(OfItem(cid));
                try { _ = spawner.SpawnItem(def); }
                catch (Exception e) { run.Log("VendO spawn of " + cid + ": " + e.GetType().Name + ": " + e.Message); }
                float t0 = Time.realtimeSinceStartup;
                while (made == null && Time.realtimeSinceStartup - t0 < 60f)
                {
                    made = OfItem(cid).FirstOrDefault(g => !before.Contains(g));
                    if (made == null) yield return null;
                }
                run.Log(id + ": " + (made != null ? "spawned through the VendO's item spawner" : "the VendO's item spawner gave nothing"));
            }
            if (made == null)
            {
                yield return run.Spawn(cid, at, g => made = g, 60f);
                run.Log(id + ": " + (made != null ? "spawned by the game's own spawn" : "the game's spawn gave nothing"));
            }
            done(made);
        }

        /// <summary>
        /// what a lit picture shows of its subject: the subject's pixels (those that differ from the same picture without
        /// it), their mean brightness of 255, and how many of them are near each of the grid's four colors, red, green,
        /// blue, and yellow, by hue (light or dark, as the hand's shading makes them)
        /// </summary>
        internal sealed class Seen
        {
            public int Subject;
            public float Brightness;
            public readonly int[] Colors = new int[4];
            public static readonly string[] Names = { "red", "green", "blue", "yellow" };

            public float Share(int k) => Subject > 0 ? Colors[k] / (float)Subject : 0f;

            public override string ToString() =>
                $"{Subject} px of the subject, brightness {Brightness:F0}, " + string.Join(", ", Enumerable.Range(0, 4).Select(k => Names[k] + " " + (Share(k) * 100f).ToString("F1") + "%"));

            /// <summary>the grid shows: at least 3 of its colors each hold 2 % of the subject and 1.5 % more than in the picture as it was</summary>
            public bool GridOver(Seen before, out int colors)
            {
                colors = 0;
                for (int k = 0; k < 4; k++)
                    if (Share(k) >= 0.02f && Share(k) - (before != null ? before.Share(k) : 0f) >= 0.015f) colors++;
                return colors >= 3;
            }

            /// <summary>every one of the grid's four colors holds at least this share of the subject</summary>
            public bool AllFour(float share) => Subject > 0 && Enumerable.Range(0, 4).All(k => Share(k) >= share);
        }

        /// <summary>a key light above and to the left of the camera and a fill light to its right, aimed at the point (Docs.Studio's)</summary>
        internal static List<Light> Studio(Vector3 camera, Vector3 target, float scale = 1f)
        {
            var toCam = (camera - target).normalized;
            var right = Vector3.Cross(Vector3.up, -toCam).normalized;
            float d = Mathf.Max(0.3f, Vector3.Distance(camera, target));
            Light Make(string n, Vector3 at, float intensity)
            {
                var go = new GameObject("TubeKit gloves test " + n + " light");
                go.transform.position = at;
                go.transform.LookAt(target);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 60f;
                l.range = d * 4f + 2f;
                l.intensity = intensity * scale;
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

        internal static void Unlight(List<Light> lights)
        {
            if (lights == null) return;
            foreach (var l in lights) if (l != null) UnityEngine.Object.Destroy(l.gameObject);
        }

        /// <summary>
        /// a picture of the subject lit by a key and a fill light of its own, brighter again (up to twice) until the subject's
        /// mean brightness is at least 90 of 255, and what it shows. A second picture without the subject finds its pixels,
        /// and is deleted
        /// </summary>
        internal static IEnumerator LitPicture(SelfTestRun run, string name, Vector3 from, Vector3 at, float fov, IList<GameObject> subject, Action<Seen> done)
        {
            Tidy(subject);
            var lights = Studio(from, at);
            Seen seen = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Show(subject, false);
                yield return run.Picture(name + "_empty", from, at, fov);
                var empty = Pixels(run, name + "_empty", out _);
                Show(subject, true);
                yield return run.Picture(name, from, at, fov);
                var px = Pixels(run, name, out _);
                seen = Measure(px, empty);
                if (seen == null || seen.Subject == 0 || seen.Brightness >= 90f || attempt == 2) break;
                float k = Mathf.Clamp(120f / Mathf.Max(seen.Brightness, 5f), 1.5f, 4f);
                foreach (var l in lights) if (l != null) l.intensity *= k;
            }
            Unlight(lights);
            try { File.Delete(Path.Combine(run.OutputFolder, run.Suite + "_" + name + "_empty.png")); } catch (Exception) { }
            run.Check("picture " + name + " shows its subject lit", seen != null && seen.Subject > 2000 && seen.Brightness >= 40f, seen != null ? seen.ToString() : "the picture could not be read");
            run.Log("picture " + name + ": " + (seen != null ? seen.ToString() : "not read"));
            done(seen);
        }

        /// <summary>
        /// the glove pickups lying about (spawned and not worn: a worn one is switched off) and any other wearable in view,
        /// held still 60 m above the player, out of every picture. The subject's own objects stay
        /// </summary>
        internal static void Tidy(IList<GameObject> keep = null)
        {
            var p = Singleton<Player>.I;
            var away = (p != null && p.Head != null ? p.Head.position : Vector3.zero) + Vector3.up * 60f;
            int n = 0;
            foreach (var w in UnityEngine.Object.FindObjectsByType<Wearable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (w == null || (keep != null && keep.Any(k => k != null && (w.transform == k.transform || w.transform.IsChildOf(k.transform))))) continue;
                if (p != null && w.transform.IsChildOf(p.transform)) continue;
                var rb = w.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = true; rb.position = away + Vector3.right * n * 0.5f; }
                w.transform.position = away + Vector3.right * n * 0.5f;
                n++;
            }
            if (n > 0) Physics.SyncTransforms();
        }

        /// <summary>a camera point looking down at a subject from in front at an elevation, so the floor is the background</summary>
        internal static Vector3 Above(Vector3 center, Vector3 fwd, float dist, float degrees = 50f) =>
            center - fwd * dist * Mathf.Cos(degrees * Mathf.Deg2Rad) + Vector3.up * dist * Mathf.Sin(degrees * Mathf.Deg2Rad);

        static void Show(IList<GameObject> subject, bool on)
        {
            foreach (var g in subject)
                if (g != null) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        }

        /// <summary>a picture's pixels, or null</summary>
        static Color32[] Pixels(SelfTestRun run, string name, out string why)
        {
            why = null;
            try
            {
                string path = Path.Combine(run.OutputFolder, run.Suite + "_" + name + ".png");
                if (!File.Exists(path)) { why = "no file"; return null; }
                var tex = new Texture2D(2, 2);
                if (!tex.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(tex); why = "not a PNG"; return null; }
                var px = tex.GetPixels32();
                UnityEngine.Object.Destroy(tex);
                return px;
            }
            catch (Exception e) { why = e.Message; return null; }
        }

        /// <summary>the subject's pixels (differing from the empty picture by more than 24) by hue: red, green, blue, yellow</summary>
        static Seen Measure(Color32[] px, Color32[] empty)
        {
            if (px == null || empty == null || px.Length != empty.Length) return null;
            var s = new Seen();
            double sum = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var a = px[i];
                var b = empty[i];
                if (System.Math.Abs(a.r - b.r) + System.Math.Abs(a.g - b.g) + System.Math.Abs(a.b - b.b) <= 24) continue;
                s.Subject++;
                sum += 0.2126 * a.r + 0.7152 * a.g + 0.0722 * a.b;
                Color.RGBToHSV(a, out float h, out float sat, out float v);
                if (sat < 0.35f || v < 0.12f) continue;
                float deg = h * 360f;
                if (deg < 20f || deg >= 340f) s.Colors[0]++;
                else if (deg >= 85f && deg < 170f) s.Colors[1]++;
                else if (deg >= 190f && deg < 260f) s.Colors[2]++;
                else if (deg >= 40f && deg < 75f) s.Colors[3]++;
            }
            s.Brightness = s.Subject > 0 ? (float)(sum / s.Subject) : 0f;
            return s;
        }
    }

    /// <summary>the player's glove slots and drawn hands, as the game holds them</summary>
    internal static class Gl
    {
        public static readonly XRHand[] Both = { XRHand.Left, XRHand.Right };
        public const string Shader = "Shader Graphs/Footlong Standard";

        public static Player Player => Singleton<Player>.I;

        public static string Side(XRHand h) => h == XRHand.Left ? "left" : "right";

        public static WearableSlot Slot(XRHand h)
        {
            var p = Player;
            if (p == null || p.wearableSlots == null) return null;
            return h == XRHand.Left ? p.wearableSlots.gloveLeft : p.wearableSlots.gloveRight;
        }

        /// <summary>the item a glove slot holds, or null</summary>
        public static ItemDef InSlot(XRHand h)
        {
            var s = Slot(h);
            if (s == null || !s.Occupied) return null;
            var w = s.Storage.storable != null ? s.Storage.storable.wearable : null;
            return w != null && w.Def != null ? w.Def.Item : null;
        }

        public static string Name(ItemDef d) => d == null ? "nothing" : d.RefId.RefId;

        /// <summary>the wrist menu's slot of a glove hand, or null when the wrist menu has none in the scene</summary>
        public static WearableMenuSlot MenuSlot(XRHand h)
        {
            foreach (var s in UnityEngine.Object.FindObjectsByType<WearableMenuSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s != null && s.slot == ItemWearableDef.Slot.Gloves && s.gloveHand == h) return s;
            return null;
        }

        /// <summary>
        /// a spawned glove into a hand's slot as the wrist menu puts it there: its slot's Insert (else the player's slot's
        /// Store), then Player.SaveCosmetics, which the wrist menu calls after it. Gives how it was done
        /// </summary>
        public static string Wear(GameObject glove, XRHand h)
        {
            var w = glove != null ? glove.GetComponent<Wearable>() : null;
            if (w == null || w.storable == null) return "the object has no Wearable";
            var ms = MenuSlot(h);
            string how;
            if (ms != null) { ms.Insert(w.storable); how = "the wrist menu's slot"; }
            else { Slot(h).Store(w.storable, false); how = "the player's slot (the wrist menu has no slot in this scene)"; }
            Player.SaveCosmetics();
            return how;
        }

        /// <summary>a hand's slot emptied as the wrist menu's hand takes the glove out, then SaveCosmetics; the glove is destroyed</summary>
        public static void TakeOff(XRHand h)
        {
            var s = Slot(h);
            if (s == null || !s.Occupied) return;
            s.SetHarnessed(null);
            var w = s.RemoveFromSlot(null);
            Player.SaveCosmetics();
            if (w != null) UnityEngine.Object.Destroy(w.gameObject);
        }

        public static HandAnimator Animator(XRHand h)
        {
            var p = Player;
            var ih = p != null ? p.GetInteractionHand(h) : null;
            return ih != null ? ih.animator : null;
        }

        /// <summary>the player's own glove switcher and the mirrored ones (the Hub mirror's)</summary>
        public static void Switchers(out GloveSwitcher player, out List<GloveSwitcher> mirrored)
        {
            player = null;
            mirrored = new List<GloveSwitcher>();
            var l = Animator(XRHand.Left);
            var r = Animator(XRHand.Right);
            foreach (var s in UnityEngine.Object.FindObjectsByType<GloveSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (s == null) continue;
                if (R.Get(s, "mirrored") is bool m && m) mirrored.Add(s);
                else if (R.Get(s, "handAnimLeft") as HandAnimator == l && R.Get(s, "handAnimRight") as HandAnimator == r && l != null) player = s;
            }
        }

        public static Gloves Default(GloveSwitcher s) => R.Get(s, "defaultGloves") as Gloves;

        public static HandAnimator SwitcherAnimator(GloveSwitcher s, XRHand h) => R.Get(s, h == XRHand.Left ? "handAnimLeft" : "handAnimRight") as HandAnimator;

        /// <summary>the materials of the skinned meshes under a Gloves object's root of one hand</summary>
        public static List<Material> Materials(Gloves g, XRHand h)
        {
            var list = new List<Material>();
            var root = g != null ? g.GetRoot(h) : null;
            if (root == null) return list;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var m in smr.sharedMaterials) if (m != null) list.Add(m);
            return list;
        }

        public static string BaseMap(Material m) => m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : null;

        public static string Describe(List<Material> mats) =>
            mats.Count == 0 ? "no material" : string.Join(", ", mats.Select(m => m.name + " (" + (m.shader != null ? m.shader.name : "no shader") + ", base map " + (BaseMap(m) ?? "none") + ")"));

        /// <summary>true when every material of the list is on the game's standard shader and draws the texture</summary>
        public static bool Draws(List<Material> mats, string texture) =>
            mats.Count > 0 && mats.All(m => m.shader != null && m.shader.name == Shader && BaseMap(m) == texture);

        /// <summary>the hand's drawn gloves and their materials, for a check</summary>
        public static bool HandDraws(HandAnimator a, XRHand h, string texture, out string detail)
        {
            var g = a != null ? a.WearingGloves : null;
            var mats = Materials(g, h);
            detail = (g != null ? g.name : "no gloves") + ": " + Describe(mats);
            return g != null && Draws(mats, texture);
        }

        /// <summary>true when the hand wears the switcher's default gloves (the bare hand)</summary>
        public static bool Bare(HandAnimator a, GloveSwitcher s, out string detail)
        {
            var g = a != null ? a.WearingGloves : null;
            var d = s != null ? Default(s) : null;
            detail = (g != null ? g.name : "no gloves") + (d != null ? ", default " + d.name : ", no default found");
            return g != null && d != null && g == d;
        }

        // ------------------------------------------------------------------------------------------------ the game's data
        /// <summary>the game's Cosmetics data in memory, its entries' slots, hands, states, and the items they name</summary>
        public static List<string> CosmeticsEntries(out string why)
        {
            why = null;
            var list = new List<string>();
            try
            {
                var type = typeof(Player).GetNestedType("PlayerCosmeticsSaveData", R.All);
                var loc = (NamespacedName)typeof(Player).GetField("_cosmeticsSaveLocation", R.All).GetValue(null);
                var m = typeof(ISaveDataScope).GetMethod("GetOrCreateComponent", new[] { typeof(string), typeof(string) }).MakeGenericMethod(type);
                var data = m.Invoke(SaveManager.CurrentProfile, new object[] { loc.Namespace, loc.Name });
                var entries = (List<SavedPlayerState.SavedWearableSlot>)type.GetProperty("EquippedCosmetics").GetValue(data);
                foreach (var e in entries)
                {
                    var items = new List<string>();
                    if (e.State != null && e.State.Objects != null)
                        foreach (var o in e.State.Objects) items.Add(o.ItemDef.RefId ?? "(empty)");
                    list.Add(e.Slot + " " + e.GloveHand + ": " + (e.State == null ? "State null" : string.Join(" ", items)));
                }
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            return list;
        }

        /// <summary>the game's Cosmetics file of the profile as text, or null (why says why)</summary>
        public static string CosmeticsFile(out string path, out string why)
        {
            why = null;
            path = null;
            try
            {
                string p = SaveManager.CurrentProfile.GetFilePath("footlong.base", "Cosmetics");
                foreach (var c in new[] { p + ".json.gz", p + ".json", p })
                {
                    if (!File.Exists(c)) continue;
                    path = c;
                    var bytes = File.ReadAllBytes(c);
                    if (bytes.Length > 2 && bytes[0] == 0x1f && bytes[1] == 0x8b)
                        using (var gz = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
                        using (var sr = new StreamReader(gz, Encoding.UTF8)) return sr.ReadToEnd();
                    return Encoding.UTF8.GetString(bytes);
                }
                why = "the profile has no Cosmetics file (" + p + ")";
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            return null;
        }

        /// <summary>TubeKit's record of the worn mod gloves of the current profile, as text, or null when there is none</summary>
        public static string Record(out string path)
        {
            path = null;
            try
            {
                string game = SaveManager.CurrentProfile.GetFilePath("footlong.base", "Cosmetics");
                string root = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string saves = Path.Combine(root, "SaveData") + Path.DirectorySeparatorChar;
                string full = Path.GetFullPath(game);
                if (!full.StartsWith(saves, StringComparison.OrdinalIgnoreCase)) return null;
                string profile = full.Substring(saves.Length).Split('\\', '/')[0];
                path = Path.Combine(root, "TubeKit", "Saves", "SaveData", profile, "tubekit", "Gloves.json");
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>the lines of BepInEx's log since a mark (its length when the suite began) that hold any of the words</summary>
        public static List<string> LogLines(long from, params string[] words)
        {
            var list = new List<string>();
            try
            {
                string path = Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log");
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (from > 0 && from <= fs.Length) fs.Seek(from, SeekOrigin.Begin);
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                        for (string line; (line = sr.ReadLine()) != null;)
                            if (words.Any(w => line.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) list.Add(line);
                }
            }
            catch (Exception e) { list.Add("(the log could not be read: " + e.Message + ")"); }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ flat gloves
        /// <summary>
        /// a pair of gloves laid out flat for a picture: a copy of a glove item's worn prefab, as the game loads it, both
        /// hands shown, nothing of it running. Null with the reason. The prefab's handle is held until Drop, or a prefab
        /// nothing else holds is unloaded under the copy before its picture
        /// </summary>
        public static GameObject Flat(ItemDef glove, Vector3 at, Quaternion facing, out ObjectHandle<GameObject> handle, out string why)
        {
            why = null;
            handle = null;
            ObjectHandle<GameObject> h = null;
            try
            {
                var wd = glove.GetProperty<ItemWearableDef>();
                h = wd.gloveWornPrefab.GetHandle();
                if (h == null || h.Object == null) { why = "its worn gloves did not load"; return null; }
                var go = UnityEngine.Object.Instantiate(h.Object);
                go.name = h.Object.name + " (picture)";
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) UnityEngine.Object.DestroyImmediate(mb);
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
                go.transform.SetPositionAndRotation(at, facing);
                handle = h;
                h = null;
                return go;
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; return null; }
            finally { try { h?.Release(); } catch (Exception) { } }
        }

        /// <summary>a flat copy destroyed and its prefab's handle released</summary>
        public static void Drop(GameObject go, ObjectHandle<GameObject> handle)
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            try { handle?.Release(); } catch (Exception) { }
        }

        /// <summary>the drawn bounds of an object's renderers</summary>
        public static Bounds DrawnBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>the drawn gloves centered on a point: their bounds' middle moved there</summary>
        public static void Center(GameObject go, Vector3 at)
        {
            var b = DrawnBounds(go);
            go.transform.position += at - b.center;
        }
    }
}
