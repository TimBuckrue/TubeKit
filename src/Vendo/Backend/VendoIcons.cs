// The VendO pictures of the mods' items: loaded from a file or given as a sprite at listing, or drawn once from the item
// in the game's style and kept in the mod's cache folder. From the original mod's VendoFlinger (AfterSetItem, AfterPageSetItem,
// Show, LoadIcon, SetIcon, MakeIcon, FreeLayer) and VendoLights (StudioCube, the side view, the icon queue).
//
// Game side (v200596):
//   Footlong.VendOS.ItemSpawner.ItemSpawnerItem.SetItem(IItemSpawnerDirectory, ItemSpawnerDef), private Image _itemIcon
//   Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage.SetItemInternal(ItemDef), private Image _image
//   Footlong.VendOS.ItemSpawner.ItemRelatedItem.SetItem(ItemDef), private Image _icon (a related item's tile on a page)
// The game reads the item's empty sprite reference as "none" and shows its blank picture. The postfixes then set the
// sprite, or queue the image until the picture is drawn. A queued image takes the picture only if it still shows what it
// showed when queued (the list and the page reuse their rows and tiles for other items).
//
// Ahead of time: a few seconds after the Hub or a sandbox level loads, every listed item whose picture is not there yet
// is drawn in turn, one at a time with a pause between, so the first showing in the VendO finds it ready. An item the
// VendO asks for goes before them. Each drawing spreads its work over frames: the template's prefab loads over frames,
// and the resampling, the framing, the ground and shadow, and the PNG run on a worker. The pictures drawn ahead are the
// ones a valid kept picture would have loaded at the listing anyway, so nothing more is kept than at a start that finds
// every picture kept. Every step's time goes to the log at debug level ("vendo picture timing:").
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Footlong.Content;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using SpawnerItem = Footlong.VendOS.ItemSpawner.ItemSpawnerItem;
using SpawnerItemPage = Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage;
using RelatedTile = Footlong.VendOS.ItemSpawner.ItemRelatedItem;

namespace TubeKit.Backend
{
    internal static class VendoIcons
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static FieldInfo listIcon, pageImage, tileIcon;
        static readonly List<(Image image, Sprite was, VendoItem item)> waiting = new List<(Image, Sprite, VendoItem)>();
        // which mod item each list row's, item page's, and related tile's image shows now (null: one of the game's items).
        // The game reuses them for other items, so a picture drawn late goes only where its item still shows
        static readonly Dictionary<Image, VendoItem> showing = new Dictionary<Image, VendoItem>();
        static readonly Queue<VendoBackend.ItemState> queue = new Queue<VendoBackend.ItemState>();
        // the pictures drawn ahead of time, after queue, and the items tried that way this session
        static readonly Queue<VendoBackend.ItemState> ahead = new Queue<VendoBackend.ItemState>();
        static readonly HashSet<VendoBackend.ItemState> triedAhead = new HashSet<VendoBackend.ItemState>();
        static int sceneTurn;
        static bool busy;
        internal static int Drawn, DrawnAhead;
        internal static string LastFraming = "";
        /// <summary>seconds after the Hub or a sandbox level loads before the pictures are drawn ahead of time</summary>
        internal const float AheadDelay = 3f;
        /// <summary>seconds between two pictures drawn ahead of time</summary>
        internal const float AheadGap = 0.1f;
        /// <summary>true while a picture is drawn or waits its turn (the self-tests wait for it)</summary>
        internal static bool Pending => busy || queue.Count > 0 || ahead.Count > 0;
        /// <summary>each item's last drawing, its steps and their times, by content ID (the self-tests log it)</summary>
        internal static readonly Dictionary<string, string> Timings = new Dictionary<string, string>();

        // ------------------------------------------------------------------------------------------------ patches
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(HarmonyLib.Harmony h)
        {
            listIcon = typeof(SpawnerItem).GetField("_itemIcon", Any);
            pageImage = typeof(SpawnerItemPage).GetField("_image", Any);
            if (listIcon == null) throw new MissingFieldException("ItemSpawnerItem", "_itemIcon");
            if (pageImage == null) throw new MissingFieldException("ItemItemSpawnerPage", "_image");
            tileIcon = typeof(RelatedTile).GetField("_icon", Any);
            if (tileIcon == null) throw new MissingFieldException("ItemRelatedItem", "_icon");
            var setItem = HarmonyLib.AccessTools.Method(typeof(SpawnerItem), "SetItem");
            var page = HarmonyLib.AccessTools.Method(typeof(SpawnerItemPage), "SetItemInternal", new[] { typeof(ItemDef) });
            var tile = HarmonyLib.AccessTools.Method(typeof(RelatedTile), "SetItem", new[] { typeof(ItemDef) });
            if (setItem == null) throw new MissingMethodException("ItemSpawnerItem", "SetItem");
            if (page == null) throw new MissingMethodException("ItemItemSpawnerPage", "SetItemInternal");
            if (tile == null) throw new MissingMethodException("ItemRelatedItem", "SetItem");
            h.Patch(setItem, postfix: new HarmonyLib.HarmonyMethod(typeof(VendoIcons), nameof(AfterSetItem)));
            h.Patch(page, postfix: new HarmonyLib.HarmonyMethod(typeof(VendoIcons), nameof(AfterPageSetItem)));
            h.Patch(tile, postfix: new HarmonyLib.HarmonyMethod(typeof(VendoIcons), nameof(AfterTileSetItem)));
        }

        static void AfterSetItem(SpawnerItem __instance, ItemSpawnerDef itemSpawnerDef)
        {
            try
            {
                var img = listIcon.GetValue(__instance) as Image;
                if (img == null) return;
                if (itemSpawnerDef == null || !VendoBackend.BySpawner.TryGetValue(itemSpawnerDef, out var s)) { Forget(img); return; }
                Show(s, img, "list");
            }
            catch (Exception e) { KitLog.WarningOnce("vendo-icon-list", "TubeKit could not show a mod item's picture in the VendO's list: " + e.Message); }
        }

        static void AfterPageSetItem(SpawnerItemPage __instance, ItemDef thisItem)
        {
            try
            {
                var img = pageImage.GetValue(__instance) as Image;
                if (img == null) return;
                if (thisItem == null || !VendoBackend.ByDef.TryGetValue(thisItem, out var s)) { Forget(img); return; }
                Show(s, img, "item page");
            }
            catch (Exception e) { KitLog.WarningOnce("vendo-icon-page", "TubeKit could not show a mod item's picture on the VendO's item page: " + e.Message); }
        }

        /// <summary>a related item's tile on an item page (a gun's magazines, a magazine's guns)</summary>
        static void AfterTileSetItem(RelatedTile __instance, ItemDef relatedItem)
        {
            try
            {
                var img = tileIcon.GetValue(__instance) as Image;
                if (img == null) return;
                if (relatedItem == null || !VendoBackend.ByDef.TryGetValue(relatedItem, out var s)) { Forget(img); return; }
                Show(s, img, "related tile");
            }
            catch (Exception e) { KitLog.WarningOnce("vendo-icon-tile", "TubeKit could not show a mod item's picture in a related item's tile: " + e.Message); }
        }

        /// <summary>the image now shows one of the game's items: no mod picture may land on it</summary>
        static void Forget(Image img)
        {
            if (showing.Count == 0) return;
            showing.Remove(img);
        }

        static void Show(VendoBackend.ItemState s, Image img, string where)
        {
            showing[img] = s.Item;
            if (showing.Count > 256)
            {
                var dead = new List<Image>();
                foreach (var k in showing.Keys) if (k == null) dead.Add(k);
                foreach (var k in dead) showing.Remove(k);
            }
            if (s.Item.Icon != null) { img.sprite = s.Item.Icon; return; }
            if (!(s.Item.Definition.Icon is VendoIcon.DrawnIcon)) return;
            waiting.Add((img, img.sprite, s.Item));
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Request(s);
            double ms = Ms(t0);
            // the drawing's first step can run inside the VendO's own call: only a cost worth seeing is logged
            if (ms >= 1.0) KitLog.Detail($"vendo picture timing: {s.Item.Definition.Id}: asked for by the VendO's {where}, {ms:F1} ms inside the VendO's call");
        }

        /// <summary>milliseconds since a Stopwatch timestamp</summary>
        static double Ms(long since) => (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        /// <summary>the item's picture is drawn (once, in turn with every mod's) when it is not there yet</summary>
        internal static void Request(VendoBackend.ItemState s)
        {
            if (s.Item.Icon != null || queue.Contains(s)) return;
            if (!(s.Item.Definition.Icon is VendoIcon.DrawnIcon)) return;
            queue.Enqueue(s);
            if (!busy) Host.Run(Loop());
        }

        // ------------------------------------------------------------------------------------------------ ahead of time
        /// <summary>from VendoBoot: the pictures are drawn ahead of time in the Hub and in sandbox levels</summary>
        internal static void HookAhead()
        {
            Lifecycle.SceneLoaded += info =>
            {
                int turn = ++sceneTurn;
                if (info != null && (info.IsHub || info.IsSandbox)) Host.Run(AheadLater(turn));
            };
            Lifecycle.SceneLeaving += _ =>
            {
                // what waits is dropped and tried again in the next level: nothing is drawn while the scene changes
                sceneTurn++;
                foreach (var s in ahead) triedAhead.Remove(s);
                ahead.Clear();
            };
        }

        static IEnumerator AheadLater(int turn)
        {
            float until = Time.realtimeSinceStartup + AheadDelay;
            while (Time.realtimeSinceStartup < until) yield return null;
            if (turn != sceneTurn) yield break;
            int n = 0;
            foreach (var s in VendoBackend.AllStates())
            {
                if (triedAhead.Contains(s) || queue.Contains(s) || !ReadyToDraw(s)) continue;
                triedAhead.Add(s);
                ahead.Enqueue(s);
                n++;
            }
            if (n == 0) yield break;
            KitLog.Detail($"vendo: {n} VendO picture(s) are drawn ahead of time");
            if (!busy) Host.Run(Loop());
        }

        /// <summary>a listed item whose picture is drawn and not there yet, and whose model can be made now</summary>
        static bool ReadyToDraw(VendoBackend.ItemState s)
        {
            if (s == null || s.Item == null || !s.InTables || !s.Item.Status.IsAvailable || s.Item.Icon != null) return false;
            if (!(s.Item.Definition.Icon is VendoIcon.DrawnIcon)) return false;
            var tpl = s.Item.Definition.Template;
            // a template item whose definition or skin is not ready yet waits for the next level, or for the VendO
            return tpl == null || TemplateDefs.Problem(TemplateDefs.Of(tpl)) == null;
        }

        static IEnumerator Loop()
        {
            busy = true;
            while (queue.Count > 0 || ahead.Count > 0)
            {
                bool early = queue.Count == 0;
                var s = early ? ahead.Dequeue() : queue.Dequeue();
                if (s.Item.Icon != null) continue;
                if (early && !ReadyToDraw(s)) continue;
                yield return Safe.Wrap(s.Mod.Log, "drawing the picture of " + s.Item.Definition.Name, Draw(s, early));
                if (!early) continue;
                if (s.Item.Icon != null) DrawnAhead++;
                // a pause between pictures drawn ahead, cut short when the VendO asks for one
                float until = Time.realtimeSinceStartup + AheadGap;
                while (queue.Count == 0 && Time.realtimeSinceStartup < until) yield return null;
            }
            busy = false;
        }

        // ------------------------------------------------------------------------------------------------ loading
        /// <summary>at the item's first listing: the picture as given, from its file, or the drawn one kept in the cache</summary>
        internal static void Load(VendoBackend.ItemState s)
        {
            var item = s.Item;
            switch (item.Definition.Icon)
            {
                case null:
                    item.IconState = "none (the VendO's blank picture)";
                    return;
                case VendoIcon.SpriteIcon sp:
                    item.Icon = sp.Sprite;
                    item.IconState = sp.Sprite != null ? "given as a sprite" : "none (the sprite given was null)";
                    return;
                case VendoIcon.FileIcon f:
                {
                    string path = string.IsNullOrEmpty(f.Path) ? "" : Path.IsPathRooted(f.Path) ? f.Path : s.Mod.Paths.InPlugin(f.Path);
                    item.Icon = FromFile(path, f.TrueAspect, item.Definition.Name, out string why);
                    item.IconState = item.Icon != null ? "loaded from " + Path.GetFileName(path) + (f.TrueAspect ? " (squeezed from 3:1)" : "") : why;
                    if (item.Icon == null) s.Mod.Log.Warning($"The VendO picture of {item.Definition.Name} is not shown: {why}.");
                    return;
                }
                case VendoIcon.DrawnIcon d:
                {
                    string path = CachePath(s, d);
                    if (!File.Exists(path)) { item.IconState = "not drawn yet (it is drawn when the Hub or a sandbox level loads, or when the VendO first shows the item)"; return; }
                    if (d.Stamp != null && KeptStamp(path) != d.Stamp)
                    {
                        item.IconState = "not drawn yet (the kept picture shows an earlier version of the item, so it is drawn again when the Hub or a sandbox level loads, or when the VendO first shows the item)";
                        return;
                    }
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    item.Icon = FromFile(path, false, item.Definition.Name, out string why, VendoMath.IconW, VendoMath.IconH);
                    item.IconState = item.Icon != null ? "loaded from " + Path.GetFileName(path) : "the kept picture could not be read, so it is drawn again (" + why + ")";
                    KitLog.Detail($"vendo picture timing: {item.Definition.Id}: the kept picture read at the listing in {Ms(t0):F1} ms");
                    return;
                }
            }
        }

        internal static string CachePath(VendoBackend.ItemState s, VendoIcon.DrawnIcon d)
        {
            var path = VendoMath.IconFilePath(s.Mod.Paths.CacheFolder, s.Item.Definition.Id, d.Options.CacheFile);
            if (!VendoMath.IsSkippedByCacheCheck(s.Mod.Paths.CacheFolder, path))
                s.Mod.Log.WarningOnce("vendo-cachefile:" + path, $"The VendO picture file {Path.GetFileName(path)} is in the mod's cache folder but not named vendo_*.png. A cache check may take it for converted data.");
            return path;
        }

        /// <summary>the stamp a kept picture carries, or null</summary>
        internal static string KeptStamp(string path)
        {
            try { return VendoMath.StampOf(File.ReadAllBytes(path)); }
            catch (Exception) { return null; }
        }

        /// <summary>a sprite from a PNG or JPG file. With squeeze, a picture drawn true to 3:1 is made 1.5 times narrower</summary>
        internal static Sprite FromFile(string path, bool squeeze, string name, out string why, int needW = 0, int needH = 0)
        {
            why = null;
            Texture2D tex = null;
            try
            {
                if (!File.Exists(path)) { why = "the file " + path + " does not exist"; return null; }
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "TubeKit picture " + name };
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false)) { why = "the file " + Path.GetFileName(path) + " is not a picture Unity can read"; Destroy(tex); return null; }
                if (needW > 0 && (tex.width != needW || tex.height != needH)) { why = $"it is {tex.width} x {tex.height}, not {needW} x {needH}"; Destroy(tex); return null; }
                if (squeeze)
                {
                    VendoMath.SqueezedSize(tex.width, tex.height, out int sw, out int sh);
                    var px = ToBytes(tex.GetPixels32());
                    var outp = VendoMath.Resample(px, tex.width, tex.height, sw, sh);
                    var t2 = new Texture2D(sw, sh, TextureFormat.RGBA32, true) { name = tex.name };
                    t2.SetPixels32(ToColors(outp));
                    Destroy(tex);
                    tex = t2;
                }
                tex.Apply(true, true);
                return MakeSprite(tex, name);
            }
            catch (Exception e)
            {
                why = "the file could not be read (" + e.Message + ")";
                Destroy(tex);
                return null;
            }
        }

        static Sprite MakeSprite(Texture2D tex, string name)
        {
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = "TubeKit " + name;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        static void SetIcon(VendoItem item, Sprite s)
        {
            item.Icon = s;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var (image, was, it) = waiting[i];
                if (it != item) continue;
                // only where the item still shows: the image was not given to another item (ours or the game's) meanwhile
                if (image != null && image.sprite == was && showing.TryGetValue(image, out var now) && now == item) image.sprite = s;
                waiting.RemoveAt(i);
            }
        }

        static void Destroy(UnityEngine.Object o)
        {
            if (o != null) UnityEngine.Object.Destroy(o);
        }

        internal static byte[] ToBytes(Color32[] px)
        {
            var b = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { b[i * 4] = px[i].r; b[i * 4 + 1] = px[i].g; b[i * 4 + 2] = px[i].b; b[i * 4 + 3] = px[i].a; }
            return b;
        }

        internal static Color32[] ToColors(byte[] b)
        {
            var px = new Color32[b.Length / 4];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]);
            return px;
        }

        // ------------------------------------------------------------------------------------------------ drawing
        // The picture's studio. The game ignores light-probe values a mod gives a renderer (LightProbeUsage.CustomProvided):
        // the original mod's pictures, drawn that way, show their items black but for emissive parts. So the studio is
        // self-sufficient: a key and a fill light that exist only for the picture, the studio's ambient and reflection set
        // in RenderSettings, the level's own lights switched off, and the camera rendered by hand inside that one call.
        // Everything is put back before the call returns, so no frame the player sees has the studio's settings.
        internal const int Supersample = 2;
        internal const float KeyIntensity = 1.15f, FillIntensity = 0.45f;
        internal static readonly Color KeyColor = new Color(1f, 0.97f, 0.92f), FillColor = new Color(0.85f, 0.9f, 1f);
        internal static string LastLighting = "";

        /// <summary>one drawing's steps and their times: a debug line each, and a summary for Timings</summary>
        sealed class StepTimes
        {
            readonly string id, contentId;
            readonly List<string> steps = new List<string>();
            long at = System.Diagnostics.Stopwatch.GetTimestamp();
            internal double Longest;

            internal StepTimes(string id, string contentId, string why)
            {
                this.id = id;
                this.contentId = contentId;
                steps.Add(why);
            }

            /// <summary>from now on the next step is timed</summary>
            internal void Start() => at = System.Diagnostics.Stopwatch.GetTimestamp();

            /// <summary>a step done in this frame (its time counts toward the longest), or on a worker over frames</summary>
            internal void Step(string what, bool mainThread = true)
            {
                double ms = Ms(at);
                if (mainThread && ms > Longest) Longest = ms;
                steps.Add($"{what} {ms:F1} ms");
                KitLog.Detail($"vendo picture timing: {id}: {what} {ms:F1} ms{(mainThread ? "" : " (on a worker, the frames go on)")}");
                at = System.Diagnostics.Stopwatch.GetTimestamp();
            }

            internal void Note(string what)
            {
                steps.Add(what);
                KitLog.Detail($"vendo picture timing: {id}: {what}");
            }

            internal void End()
            {
                steps.Add($"longest main-thread step {Longest:F1} ms");
                KitLog.Detail($"vendo picture timing: {id}: longest main-thread step {Longest:F1} ms");
                if (!string.IsNullOrEmpty(contentId)) Timings[contentId] = string.Join(", ", steps.ToArray());
            }
        }

        /// <summary>the worker's part of the first shot: the picture averaged down and the drawn outline in it</summary>
        sealed class Fit
        {
            internal bool Found;
            internal int X0, Y0, W, H;
        }

        /// <summary>the worker's part of the second shot: the composed picture and its PNG (null when the worker could not encode it)</summary>
        sealed class Composed
        {
            internal byte[] Pixels, Png;
            internal string How, PngWhy;
        }

        /// <summary>
        /// The item drawn as the VendO draws its items: the mod's model 6 km below the level on a layer no one named, lit
        /// by the picture's own studio (key and fill lights, ambient, and a gray studio reflection when asked), an
        /// orthographic camera at 3:1 into 1024 x 512 (drawn at twice the size and averaged down) with no post-processing,
        /// refit to the drawn outline, then put on the VendO's gray ground with a soft shadow. Kept as a PNG in the mod's
        /// cache. The renders and their read-backs run on the main thread, one a frame. The averaging, the outline, the
        /// ground and shadow, and the PNG run on a worker, the same code on the same pixels as before.
        /// </summary>
        static IEnumerator Draw(VendoBackend.ItemState s, bool early)
        {
            var item = s.Item;
            var d = (VendoIcon.DrawnIcon)item.Definition.Icon;
            var o = d.Options ?? new DrawnIconOptions();
            string name = item.Definition.Name;
            item.IconState = "being drawn";
            var times = new StepTimes(item.Definition.Id, item.ContentId, early ? "drawn ahead of time" : "asked for by the VendO");

            // the model, from the mod. The routine's first step runs inside Host.Run
            var req = new IconModelRequest(item);
            bool ended = false;
            IEnumerator build = null;
            Safe.Run(s.Mod.Log, "the picture model of " + name, () => build = d.Build(req));
            if (build != null)
                Host.Run(EndedThen(Safe.Wrap(s.Mod.Log, "the picture model of " + name, build, e => req.Fail(e.GetType().Name + ": " + e.Message)), () => ended = true));
            else ended = true;
            times.Step("model routine's first step");
            float t0 = Time.realtimeSinceStartup;
            int frames = 0;
            while (!req.Finished && !ended && Time.realtimeSinceStartup - t0 < VendoSpawning.TimeLimit) { frames++; yield return null; }
            var model = req.Model;
            if (frames > 0) times.Note($"model ready after {frames} more frame(s), {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
            if (model == null)
            {
                string why = req.FailReason ?? (req.Finished ? "the model was null" : ended ? "the model routine ended without calling Done or Fail" : "the model was not made in time");
                item.IconState = "could not be drawn (" + why + "), so it is tried again the next time the VendO shows the item";
                s.Mod.Log.Warning($"The VendO picture of {name} could not be drawn: {why}.");
                times.End();
                yield break;
            }

            GameObject camGo = null;
            RenderTexture rt = null;
            Cubemap studio = null;
            Camera cam = null;
            Light key = null, fill = null;
            int layer = 31;
            times.Start();
            try
            {
                Prepare(model, o, out var bounds, out layer);
                camGo = new GameObject("TubeKit picture camera") { layer = layer };
                var keyDir = model.transform.rotation * (o.KeyLight.sqrMagnitude > 1e-6f ? o.KeyLight.normalized : Vector3.up);
                studio = StudioCube(keyDir, o.StudioReflection);
                var pgo = new GameObject("TubeKit picture reflection") { layer = layer };
                pgo.transform.SetParent(camGo.transform, false);
                pgo.transform.position = bounds.center;
                var probe = pgo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = studio;
                probe.size = Vector3.one * Mathf.Max(4f, bounds.extents.magnitude * 4f);
                probe.importance = 1000;
                probe.blendDistance = 0f;
                probe.intensity = o.StudioReflection ? 1f : 0.35f;
                // the key from where DrawnIconOptions.KeyLight says, the fill from the other side and lower
                var fillDir = new Vector3(-keyDir.x, Mathf.Max(0.15f, keyDir.y * 0.35f), -keyDir.z).normalized;
                key = StudioLight(camGo.transform, "TubeKit picture key light", keyDir, KeyColor, KeyIntensity, layer);
                fill = StudioLight(camGo.transform, "TubeKit picture fill light", fillDir, FillColor, FillIntensity, layer);
                cam = camGo.AddComponent<Camera>();
                Angles(o, out float yaw, out float pitch);
                var view = model.transform.rotation * Quaternion.Euler(pitch, yaw, 0f);
                float radius = Mathf.Max(0.01f, bounds.extents.magnitude);
                camGo.transform.rotation = view;
                camGo.transform.position = bounds.center - view * Vector3.forward * (radius + 1f);
                float hx = 0f, hy = 0f;
                for (int i = 0; i < 8; i++)
                {
                    var c = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var lp = camGo.transform.InverseTransformPoint(c);
                    hx = Mathf.Max(hx, Mathf.Abs(lp.x));
                    hy = Mathf.Max(hy, Mathf.Abs(lp.y));
                }
                rt = new RenderTexture(VendoMath.IconW * Supersample, VendoMath.IconH * Supersample, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "TubeKit picture" };
                rt.Create();
                cam.enabled = false;                     // rendered by hand, inside the studio (Shoot)
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.orthographic = true;
                cam.aspect = VendoMath.ShownAspect;
                cam.orthographicSize = VendoMath.FirstFit(hx, hy, VendoMath.ShownAspect);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 2f * radius + 2f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = 1 << layer;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.targetTexture = rt;
                cam.aspect = VendoMath.ShownAspect;      // again after the target: kept as set, not the texture's 2:1
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.antialiasing = AntialiasingMode.None;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
            }
            catch (Exception e)
            {
                item.IconState = "could not be drawn (" + e.Message + "), so it is tried again the next time the VendO shows the item";
                s.Mod.Log.Warning($"The VendO picture of {name} could not be drawn: {e.Message}");
                Cleanup(camGo, model, rt, studio);
                times.End();
                yield break;
            }
            times.Step("studio set up");
            yield return null;

            // the first shot: rendered and read back here, averaged down and outlined on a worker, the camera refit here
            string framing = "first fit";
            int rw = rt.width, rh = rt.height;
            Task<Fit> fitting = null;
            times.Start();
            try
            {
                var raw = Shoot(cam, rt, layer, key, fill, studio, o.StudioReflection);
                fitting = Task.Run(() =>
                {
                    var px = VendoMath.Resample(raw, rw, rh, VendoMath.IconW, VendoMath.IconH);
                    var f = new Fit();
                    f.Found = VendoMath.Outline(px, VendoMath.IconW, VendoMath.IconH, out f.X0, out f.Y0, out f.W, out f.H);
                    return f;
                });
            }
            catch (Exception e) { framing = "refit skipped (" + e.Message + ")"; }
            times.Step("first shot (render and read back)");
            if (fitting != null)
            {
                while (!fitting.IsCompleted) yield return null;
                times.Step("first shot averaged down and outlined", false);
                try
                {
                    if (fitting.IsFaulted) throw fitting.Exception.GetBaseException();
                    var f = fitting.Result;
                    if (f.Found)
                    {
                        VendoMath.Refit(f.X0, f.Y0, f.W, f.H, VendoMath.IconW, VendoMath.IconH, cam.orthographicSize, cam.aspect, o.Fill, o.FillWidth,
                                        out float right, out float upw, out float size);
                        camGo.transform.position += camGo.transform.right * right + camGo.transform.up * upw;
                        cam.orthographicSize = size;
                        framing = $"outline {f.W} x {f.H} px at first, refit to {o.Fill:P0} of the height";
                    }
                    else framing = "no outline found, the first fit kept";
                }
                catch (Exception e) { framing = "refit skipped (" + e.Message + ")"; }
            }
            LastFraming = framing;
            yield return null;

            // the second shot: rendered and read back here, then the studio goes. The ground, the shadow, and the PNG on a worker
            Task<Composed> composing = null;
            string failed = null;
            times.Start();
            try
            {
                var raw = Shoot(cam, rt, layer, key, fill, studio, o.StudioReflection);
                composing = Task.Run(() =>
                {
                    var c = new Composed();
                    var px = VendoMath.Resample(raw, rw, rh, VendoMath.IconW, VendoMath.IconH);
                    c.Pixels = VendoMath.Compose(px, VendoMath.IconW, VendoMath.IconH, out c.How);
                    try { c.Png = EncodePng(c.Pixels); }
                    catch (Exception e) { c.PngWhy = e.GetType().Name + ": " + e.Message; }
                    return c;
                });
            }
            catch (Exception e) { failed = e.Message; }
            finally { Cleanup(camGo, model, rt, studio); }
            times.Step("second shot (render and read back)");
            Composed done = null;
            if (composing != null)
            {
                while (!composing.IsCompleted) yield return null;
                times.Step("ground, shadow, and PNG", false);
                if (composing.IsFaulted) failed = composing.Exception.GetBaseException().Message;
                else done = composing.Result;
            }
            Texture2D tex = null;
            byte[] png = null;
            string path = null, how = "";
            times.Start();
            try
            {
                if (failed != null) throw new InvalidOperationException(failed);
                how = done.How;
                // the PNG of the same pixels here when the worker could not make it
                png = done.Png ?? EncodePngHere(done.Pixels);
                if (done.Png == null) times.Note("the PNG was made on the main thread (" + done.PngWhy + ")");
                if (d.Stamp != null) png = VendoMath.WithStamp(png, d.Stamp) ?? png;
                tex = new Texture2D(VendoMath.IconW, VendoMath.IconH, TextureFormat.RGBA32, true) { name = "TubeKit picture " + name };
                tex.SetPixelData(done.Pixels, 0);
                tex.Apply(true, true);
                path = CachePath(s, d);
                SetIcon(item, MakeSprite(tex, name));
                Drawn++;
                item.IconState = "drawn (" + how + ", " + framing + ")";
            }
            catch (Exception e)
            {
                png = null;
                item.IconState = "could not be drawn (" + e.Message + "), so it is tried again the next time the VendO shows the item";
                s.Mod.Log.Warning($"The VendO picture of {name} could not be drawn: {e.Message}");
                Destroy(tex);
            }
            times.Step("picture made and shown");
            times.End();
            if (png == null) yield break;
            s.Mod.Log.Debug($"The VendO picture of {name}: {LastLighting}.");
            // written on a worker, so the frame does not wait for the disk
            var write = Task.Run(() =>
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, png);
            });
            while (!write.IsCompleted) yield return null;
            if (write.IsFaulted)
            {
                var e = write.Exception?.GetBaseException();
                item.IconState = "drawn, not kept (" + e?.Message + ")";
                s.Mod.Log.Warning($"The VendO picture of {name} was drawn but not kept: {e?.Message}");
            }
            else
            {
                item.IconState = "drawn and kept as " + Path.GetFileName(path) + " (" + how + ", " + framing + ")";
                s.Mod.Log.Info($"The VendO picture of {name} was drawn and kept as {Path.GetFileName(path)}.");
            }
        }

        /// <summary>
        /// a PNG of 1024 x 512 RGBA pixels (rows from the bottom up, as a texture holds them). Unity's array encoder may run
        /// on a worker. The same pixels give the same picture as Texture2D.EncodeToPNG
        /// </summary>
        static byte[] EncodePng(byte[] rgba) =>
            ImageConversion.EncodeArrayToPNG(rgba, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, (uint)VendoMath.IconW, (uint)VendoMath.IconH);

        /// <summary>the same PNG on the main thread: the array encoder, else a texture's own, as the drawing made it before</summary>
        static byte[] EncodePngHere(byte[] rgba)
        {
            try { return EncodePng(rgba); }
            catch (Exception)
            {
                var t = new Texture2D(VendoMath.IconW, VendoMath.IconH, TextureFormat.RGBA32, false);
                try
                {
                    t.SetPixelData(rgba, 0);
                    t.Apply(false);
                    return t.EncodeToPNG();
                }
                finally { Destroy(t); }
            }
        }

        /// <summary>a directional light of the studio, switched off until Shoot, lighting the picture's layer only</summary>
        static Light StudioLight(Transform parent, string name, Vector3 from, Color color, float intensity, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(-from, Mathf.Abs(from.y) > 0.99f ? Vector3.forward : Vector3.up);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << layer;
            l.renderingLayerMask = -1;
            l.enabled = false;
            return l;
        }

        /// <summary>
        /// renders the camera once inside the studio and returns the picture as rendered, at the texture's size (Draw
        /// averages it down to 1024 x 512 on a worker). The level's lights that reach the layer, the sun, the ambient light,
        /// the reflection, and fog are set for this call and put back before it returns
        /// </summary>
        static byte[] Shoot(Camera cam, RenderTexture rt, int layer, Light key, Light fill, Cubemap studio, bool reflective)
        {
            var off = new List<Light>();
            var ambient = RenderSettings.ambientProbe;
            var ambientMode = RenderSettings.ambientMode;
            var ambientIntensity = RenderSettings.ambientIntensity;
            var sun = RenderSettings.sun;
            var reflMode = RenderSettings.defaultReflectionMode;
            var reflTex = RenderSettings.customReflectionTexture;
            var reflIntensity = RenderSettings.reflectionIntensity;
            bool fog = RenderSettings.fog;
            try
            {
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l != null && l != key && l != fill && l.enabled && (l.cullingMask & (1 << layer)) != 0) { l.enabled = false; off.Add(l); }
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(new Color(0.36f, 0.36f, 0.37f));
                sh.AddDirectionalLight(Vector3.up, new Color(0.22f, 0.22f, 0.23f), 1f);
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = sh;
                RenderSettings.ambientIntensity = 1f;
                key.enabled = true;
                fill.enabled = true;
                RenderSettings.sun = key;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = studio;
                RenderSettings.reflectionIntensity = reflective ? 1f : 0.35f;
                RenderSettings.fog = false;
                string how = RenderOnce(cam, rt);
                LastLighting = $"studio lights on, {off.Count} light(s) of the level off for the picture, rendered by {how}";
                return Read(rt);
            }
            finally
            {
                key.enabled = false;
                fill.enabled = false;
                foreach (var l in off) if (l != null) l.enabled = true;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientProbe = ambient;
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.sun = sun;
                RenderSettings.defaultReflectionMode = reflMode;
                RenderSettings.customReflectionTexture = reflTex;
                RenderSettings.reflectionIntensity = reflIntensity;
                RenderSettings.fog = fog;
            }
        }

        /// <summary>the camera into its texture, now: the pipeline's single-camera request, else Camera.Render</summary>
        static string RenderOnce(Camera cam, RenderTexture rt)
        {
            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req))
            {
                RenderPipeline.SubmitRenderRequest(cam, req);
                return "a single-camera request";
            }
            cam.targetTexture = rt;
            cam.Render();
            return "Camera.Render";
        }

        static IEnumerator EndedThen(IEnumerator inner, Action ended)
        {
            yield return inner;
            ended();
        }

        static void Angles(DrawnIconOptions o, out float yaw, out float pitch)
        {
            switch (o.View)
            {
                case IconView.Side: yaw = 90f; pitch = 0f; break;
                case IconView.Custom: yaw = o.Yaw; pitch = o.Pitch; break;
                default: yaw = 145f; pitch = 12f; break;
            }
        }

        /// <summary>the model far below the level, switched on, still, on its own layer, set to take the studio's light</summary>
        static void Prepare(GameObject model, DrawnIconOptions o, out Bounds bounds, out int layer)
        {
            model.name = "TubeKit picture model";
            model.transform.SetParent(null, true);
            model.transform.position = new Vector3(0f, -6000f, 0f);
            foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; }
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            model.SetActive(true);
            layer = FreeLayer();
            foreach (var tr in model.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = layer;
            bounds = new Bounds();
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                // the studio's ambient light (RenderSettings.ambientProbe) and its reflection probe, not the level's
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                r.renderingLayerMask |= 1u;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            foreach (var cv in model.GetComponentsInChildren<Canvas>(true))
            {
                if (cv.renderMode != RenderMode.WorldSpace || !(cv.transform is RectTransform rtf)) continue;
                var wc = new Vector3[4];
                rtf.GetWorldCorners(wc);
                foreach (var w in wc) { if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; } else bounds.Encapsulate(w); }
            }
            if (!any) throw new InvalidOperationException("the model has nothing to draw");
        }

        static byte[] Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            Texture2D t = null;
            try
            {
                RenderTexture.active = rt;
                t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                // the texture's own bytes (RGBA, rows from the bottom up, as GetPixels32 and ToBytes give them), copied
                // at once instead of a managed loop over 2 million pixels. Never uploaded back: only read here
                return t.GetPixelData<byte>(0).ToArray();
            }
            finally
            {
                RenderTexture.active = prev;
                Destroy(t);
            }
        }

        static void Cleanup(GameObject camGo, GameObject model, RenderTexture rt, Cubemap studio)
        {
            if (camGo != null)
            {
                var c = camGo.GetComponent<Camera>();
                if (c != null) c.targetTexture = null;
                UnityEngine.Object.Destroy(camGo);
            }
            Destroy(model);
            if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            Destroy(studio);
        }

        /// <summary>a layer no one named (the model and its camera only), the highest first</summary>
        static int FreeLayer()
        {
            for (int l = 31; l >= 8; l--) if (string.IsNullOrEmpty(LayerMask.LayerToName(l))) return l;
            return 31;
        }

        /// <summary>the picture's reflection: 32 px faces, gray 0.25 below to 0.85 above, a soft highlight toward the key light</summary>
        static Cubemap StudioCube(Vector3 key, bool highlight)
        {
            const int N = 32;
            var cube = new Cubemap(N, TextureFormat.RGBA32, false) { name = "TubeKit picture studio" };
            var px = new Color[N * N];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                        Vector3 dir;
                        switch (f)
                        {
                            case 0: dir = new Vector3(1f, -v, -u); break;
                            case 1: dir = new Vector3(-1f, -v, u); break;
                            case 2: dir = new Vector3(u, 1f, v); break;
                            case 3: dir = new Vector3(u, -1f, -v); break;
                            case 4: dir = new Vector3(u, -v, 1f); break;
                            default: dir = new Vector3(-u, -v, -1f); break;
                        }
                        dir.Normalize();
                        float g = 0.25f + 0.6f * Mathf.Clamp01(0.5f + 0.5f * dir.y) + (highlight ? 0.35f * Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, key)), 8f) : 0f);
                        px[y * N + x] = new Color(g, g, g * 0.98f, 1f);
                    }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(false, false);
            return cube;
        }
    }
}
