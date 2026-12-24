// The Vendo test mod's self-test suite "vendo", through TubeKit's Testing API (mod.SelfTest). It proves what the original mod's
// Thing Flinger and flashlight self-tests prove, for any mod:
//
//   Hub        every folder of the first game's folder mapping is a folder of this game (SpawnerMapping),
//              the items and the folder in the VendO's own list (its folder provider over ItemDb) under the right folders,
//              the folder's shown name, the fallback folder, the renamed laser folder and its name put back, AvailableWhen
//              taking an item out and back, the supplied picture squeezed to 1024 x 512
//   level      the game's Indoor Range: the drawn pictures (written, 1024 x 512, the game's gray ground), their aspect
//              against the game's own pictures in the same list, the cache check not disturbed by them, a spawn through
//              the VendO's own ItemSpawner (async) and through Items.SpawnItem (at once), the tall item in front of the
//              VendO, Clear Everything
//   back       nothing of the items left after the return to the Hub, still listed
//   off        TubeMod.Disable takes every item and the folder out and puts the folder's name back
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.vendo:vendo
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using FolderProvider = Footlong.VendOS.ItemSpawner.ItemSpawnerFolderProvider;
using IDirectory = Footlong.VendOS.ItemSpawner.IItemSpawnerDirectory;
using VendoSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;
using SpawnerItem = Footlong.VendOS.ItemSpawner.ItemSpawnerItem;

namespace TubeKitVendoTest
{
    public partial class VendoTestMod
    {
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";

        void AddSuites() => Mod.SelfTest.Suite("vendo", Suite, new SelfTestOptions { TimeLimitSeconds = 1500f });

        static IEnumerator Until(Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) yield return null;
        }

        static ItemDef Def(VendoItem i) => ExternalReference<ItemDef>.Create(i.ContentId).GetAsset();

        static ItemSpawnerDef Spawner(VendoItem i)
        {
            var d = Def(i);
            return d != null && d.TryGetProperty<ItemSpawnerDef>(out var sp) ? sp : null;
        }

        /// <summary>the VendO's own folder tree, as it builds it when its app opens</summary>
        static IEnumerator Provider(Action<FolderProvider> done)
        {
            var p = new FolderProvider();
            var init = p.Initialize();
            float t0 = Time.realtimeSinceStartup;
            while (!init.IsCompleted && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            done(init.IsCompleted ? p : null);
        }

        static List<string> PathOf(IDirectory d)
        {
            var path = new List<string>();
            for (; d != null && d.Parent != null; d = d.Parent) path.Insert(0, d.Name);   // the top has no name
            return path;
        }

        /// <summary>the item's directory in the VendO's list and the names from the top, or null</summary>
        static IDirectory Listed(FolderProvider p, VendoItem item, out List<string> path)
        {
            path = new List<string>();
            var sp = Spawner(item);
            if (p == null || sp == null) return null;
            var dir = p.GetDirectoryForItem(sp);
            if (dir == null || !dir.ChildItems.Contains(sp)) return null;
            path = PathOf(dir);
            return dir;
        }

        static string Laser()
        {
            var d = ExternalReference<ItemDef>.Create("extref://footlong.base/Laser_Nstar").GetAsset();
            return d != null && d.TryGetProperty<ItemSpawnerDef>(out var sp) && sp.Folders.Length > 0 ? sp.Folders[0].RefId.RefId : null;
        }

        static string FolderShown(string id)
        {
            var f = ExternalReference<ItemSpawnerFolder>.Create(id).GetAsset();
            if (f == null) return null;
            return string.IsNullOrEmpty(f.LocalizedName.mTerm) ? f.Name : f.LocalizedName.Title();
        }

        /// <summary>
        /// The converter's mapping from the first game's spawner categories to this game's VendO folders
        /// (python\tubekit_py\data\h3vr_spawner_folders.json, shipped beside TubeKit.dll): every folder it names is a
        /// folder of the running game. The repository holds no list of the game's folders, so only the game can tell
        /// </summary>
        static void SpawnerMapping(SelfTestRun run)
        {
            string dir = Path.GetDirectoryName(typeof(TubeMod).Assembly.Location) ?? "";
            string file = Path.Combine(Path.Combine(Path.Combine(Path.Combine(dir, "python"), "tubekit_py"), "data"), "h3vr_spawner_folders.json");
            if (!run.Check("the first game's folder mapping ships beside TubeKit", File.Exists(file), file)) return;
            var ids = new HashSet<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "\"game:([A-Za-z0-9_/]+)\""))
                ids.Add(m.Groups[1].Value);
            var missing = ids.Where(id => ExternalReference<ItemSpawnerFolder>.Create("extref://footlong.base/ItemSpawnerFolder/" + id).GetAsset() == null).ToList();
            run.Check($"every folder the first game's folder mapping names is a folder of this game ({ids.Count} folders)",
                      ids.Count > 0 && missing.Count == 0, missing.Count > 0 ? "missing: " + string.Join(", ", missing.ToArray()) : "");
        }

        IEnumerator Suite(SelfTestRun run)
        {
            // ---------------------------------------------------------------------------------------------- the Hub
            run.Stage("the VendO's list in the Hub", 660f);
            yield return run.WaitForHub();
            run.Check("TubeKit's Vendo module is available", TubeFeatures.Vendo.IsAvailable, TubeFeatures.Vendo.ToString());
            yield return Until(() => Crate.Status.IsAvailable && Block.Status.IsAvailable && Light.Status.IsAvailable && Folder.Status.IsAvailable, 30f);
            run.Check("the items and the folder are listed", Crate.Status.IsAvailable && Block.Status.IsAvailable && Light.Status.IsAvailable && Folder.Status.IsAvailable,
                      $"{Crate.Status}; {Block.Status}; {Light.Status}; {Folder.Status}");
            run.Check("their content IDs are the mod's", Crate.ContentId == "extref://tubekit.test.vendo/Item/TestCrate" && Def(Crate) != null && Def(Crate).RefId.RefId == Crate.ContentId,
                      Crate.ContentId);
            SpawnerMapping(run);
            FolderProvider prov = null;
            yield return Provider(p => prov = p);
            run.Check("the VendO's folder provider builds its tree", prov != null);
            var crateDir = Listed(prov, Crate, out var cratePath);
            run.Check($"Test Crate is in Tools and Toys > {FolderName}, which shows its name",
                      crateDir != null && cratePath.Count >= 2 && cratePath[cratePath.Count - 1] == FolderName && cratePath[cratePath.Count - 2] == "Tools and Toys",
                      string.Join(" > ", cratePath.ToArray()));
            var sp = Spawner(Crate);
            run.Check("Test Crate's entry has its name, type, and text", sp != null && sp.ItemName == "Test Crate" && sp.Type == ItemSpawnerDef.ItemType.Misc && !sp.IsHidden
                      && sp.Description.StartsWith("A 30 cm box") && Mathf.Abs(Def(Crate).MassGrams - 2000f) < 0.5f,
                      sp == null ? "no entry" : $"'{sp.ItemName}', {sp.Type}, hidden {sp.IsHidden}, {Def(Crate).MassGrams} g");
            Listed(prov, Block, out var blockPath);
            run.Check("Test Block falls back to Tools and Toys > Gadgets", blockPath.Count >= 2 && blockPath[blockPath.Count - 1] == "Gadgets" && blockPath[blockPath.Count - 2] == "Tools and Toys",
                      string.Join(" > ", blockPath.ToArray()));
            var lightDir = Listed(prov, Light, out var lightPath);
            string laser = Laser();
            run.Check("Test Light stands beside the game's rail laser, in the renamed folder", lightDir != null && Spawner(Light).Folders.Length > 0
                      && Spawner(Light).Folders[0].RefId.RefId == laser && lightPath.Count > 0 && lightPath[lightPath.Count - 1] == RenamedName && Rename.IsAvailable,
                      $"{string.Join(" > ", lightPath.ToArray())}; laser folder {laser}; {Rename}");

            // the rename goes back while its condition is false, and comes again
            RenameOn = false;
            Mod.Vendo.Refresh();
            string back = laser != null ? FolderShown(laser) : null;
            bool backOk = back != null && back != RenamedName && Rename.State == FeatureState.Off;
            RenameOn = true;
            Mod.Vendo.Refresh();
            run.Check("the laser folder has its own name again while the condition is false", backOk && FolderShown(laser) == RenamedName,
                      $"shown '{back}' while off, '{FolderShown(laser)}' after; {Rename}");

            // AvailableWhen takes the item out of the VendO, and back
            LightListed = false;
            Mod.Vendo.Refresh();
            var ld = Def(Light);
            bool outOk = Light.Status.State == FeatureState.Off && ld == null && !ItemDb.GetAllItems().Any(x => x != null && x.RefId.RefId == Light.ContentId);
            LightListed = true;
            Mod.Vendo.Refresh();
            run.Check("AvailableWhen false takes the item out, true brings it back", outOk && Light.Status.IsAvailable && ItemDb.GetAllItems().Contains(Def(Light)),
                      $"while false: listed {ld != null}; after: {Light.Status}");

            run.Check("the supplied picture drawn true to 3:1 is squeezed to the game's 1024 x 512", Crate.Icon != null && (int)Crate.Icon.rect.width == 1024 && (int)Crate.Icon.rect.height == 512
                      && Crate.IconState.StartsWith("loaded from test_picture_3x1.png"),
                      Crate.Icon == null ? Crate.IconState : $"{Crate.Icon.rect.width} x {Crate.Icon.rect.height}; {Crate.IconState}");

            // ---------------------------------------------------------------------------------------------- a level
            run.Stage("loading the Indoor Range", 300f);
            yield return run.LoadLevel(IndoorRange);
            run.Check("the Indoor Range is loaded", TubeGame.CurrentScene != null && TubeGame.CurrentScene.ContentId == IndoorRange, TubeGame.CurrentScene?.ToString());

            run.Stage("the drawn pictures", 300f);
            string cache = Mod.Paths.EnsureCacheFolder();
            string blockFile = Path.Combine(cache, "vendo_TestBlock.png"), lightFile = Path.Combine(cache, "vendo_TestLight.png");
            // kept from an earlier run means there when the mod loaded: a missing picture is drawn soon after a level loads,
            // so the file may be there by now either way
            bool hadFile = BlockPictureKept;
            run.Log($"Test Block's picture at the start: {Block.IconState} (kept from an earlier run: {hadFile}, the file is there now: {File.Exists(blockFile)})");
            if (hadFile)
                run.Check("a picture kept from an earlier run is loaded from the cache", Block.Icon != null && Block.IconState.StartsWith("loaded from vendo_TestBlock.png"), Block.IconState);
            // a converted cache of the mod's own, whose manifest even lists a picture with a wrong size: the check must skip it
            WriteFakeCache(cache);
            var cacheFolder = Mod.Tasks.Cache();
            string before = cacheFolder.Check();
            // each item shown in turn, as a player moving quickly between items: each must be asked for (queued or being
            // drawn) within a few frames of being shown, else the VendO never asked and TubeKit's own request stands in
            foreach (var item in new[] { Block, Light })
            {
                if (item.Icon != null) continue;
                Ask(run, item, prov);
                var it = item;
                yield return Until(() => Asked(it), 5f);
                if (!Asked(it))
                {
                    run.Log($"{it.Definition.Name}: shown, but no picture was asked for within 5 s ({it.IconState}), so TubeKit's own request draws it");
                    Request(it);
                }
            }
            var shownOnPage = Page();
            // done when every picture is kept, or failed: no fixed wait
            yield return Until(() => Settled(Block) && Settled(Light), 120f);
            if (shownOnPage != null)
            {
                var img = typeof(Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage).GetField("_image", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(shownOnPage) as UnityEngine.UI.Image;
                run.Check("the VendO's item page shows the drawn picture once it is ready", img != null && img.sprite != null && img.sprite == Light.Icon,
                          img == null ? "no image on the page" : $"the page shows {(img.sprite != null ? img.sprite.name : "nothing")}");
            }
            else run.Log("the VendO's item page was not opened, so the page's picture was not checked");
            foreach (var (item, file) in new[] { (Block, blockFile), (Light, lightFile) })
            {
                string detail = item.IconState;
                bool ok = false;
                if (item.Icon != null && File.Exists(file))
                {
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(t, File.ReadAllBytes(file), false))
                    {
                        var px = t.GetPixels32();
                        var corner = px[2 * t.width + 2];
                        int differs = px.Count(p => System.Math.Abs(p.r - 134) + System.Math.Abs(p.g - 134) + System.Math.Abs(p.b - 132) > 60);
                        float share = (float)differs / px.Length;
                        ok = t.width == 1024 && t.height == 512 && System.Math.Abs(corner.r - 134) < 12 && System.Math.Abs(corner.b - 132) < 12 && share > 0.02f && share < 0.8f;
                        detail += $"; {t.width} x {t.height}, corner {corner}, the item and its shadow cover {share * 100:F1} %";
                        // the item is centered: its middle must be lit, not black
                        float lit = 0f;
                        int count = 0;
                        for (int y = 236; y < 276; y++)
                            for (int x = 492; x < 532; x++)
                            {
                                var p = px[y * t.width + x];
                                lit += Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                                count++;
                            }
                        lit /= count;
                        run.Check($"{item.Definition.Name}'s picture shows the item lit, not black", lit > 40f, $"the middle's brightest channel averages {lit:F0} of 255");
                        try { File.Copy(file, Path.Combine(run.OutputFolder, Path.GetFileName(file)), true); } catch (Exception) { }
                    }
                    Destroy(t);
                }
                run.Check($"{item.Definition.Name}'s picture is drawn in the VendO's style and kept (1024 x 512, the gray ground, the item drawn)", ok, detail);
            }
            // the same shape as the game's own pictures in the same list
            var aspects = new List<string>();
            bool same = true;
            if (prov != null && crateDir?.Parent != null)
            {
                var stack = new Stack<IDirectory>();
                stack.Push(crateDir.Parent);
                while (stack.Count > 0 && aspects.Count < 8)
                {
                    var d = stack.Pop();
                    foreach (var c in d.ChildDirectories) stack.Push(c);
                    foreach (var it in d.ChildItems)
                    {
                        if (aspects.Count >= 8 || it.Sprite == null || it == Spawner(Crate) || it == Spawner(Block)) continue;
                        try
                        {
                            var h = it.Sprite.GetHandle();
                            var s = h?.Object;
                            if (s != null)
                            {
                                aspects.Add($"{it.ItemName} {s.rect.width:0}x{s.rect.height:0}");
                                same &= Mathf.Abs(s.rect.width / s.rect.height - 2f) < 0.01f;
                            }
                            h?.Release();
                        }
                        catch (Exception) { }
                    }
                }
            }
            foreach (var item in new[] { Crate, Block, Light })
                if (item.Icon == null || Mathf.Abs(item.Icon.rect.width / item.Icon.rect.height - 2f) > 0.01f) same = false;
            run.Check("the pictures have the aspect of the game's own pictures in the same list", aspects.Count > 0 && same,
                      $"ours {string.Join(", ", new[] { Crate, Block, Light }.Select(i => i.Icon == null ? "none" : $"{i.Icon.rect.width:0}x{i.Icon.rect.height:0}").ToArray())}; the game's: {string.Join(", ", aspects.ToArray())}");
            string after = cacheFolder.Check();
            var pngs = Directory.GetFiles(cache, "vendo_*.png").Select(Path.GetFileName).ToArray();
            run.Check("the drawn pictures do not disturb the mod's cache check", before == null && after == null && pngs.Length >= 2,
                      $"before {before ?? "good"}, after {after ?? "good"}; pictures in the cache folder: {string.Join(", ", pngs)}");

            // ---------------------------------------------------------------------------------------------- spawning
            run.Stage("spawning through the VendO", 180f);
            var spawner = FindObjectsByType<VendoSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);
            bool visible = false;
            try { visible = spawner != null && spawner.ShouldItemBeVisible(Spawner(Block)); } catch (Exception e) { run.Log("ShouldItemBeVisible: " + e.Message); }
            run.Check("the VendO of a sandbox level shows the items", spawner != null && visible, spawner == null ? "no VendO item spawner" : $"on {spawner.VendOS.Vendo.name}");
            if (spawner == null) yield break;
            int n0 = Block.Spawns, built0 = Built;
            GameObject spawned = null;
            Block.Spawned += g => spawned = g;
            try { _ = spawner.SpawnItem(Def(Block)); } catch (Exception e) { run.Log("ItemSpawner.SpawnItem: " + e.Message); }
            yield return Until(() => Block.Spawns > n0, 60f);
            run.Check("a spawn through the VendO's own ItemSpawner calls the spawn callback", spawned != null && Built > built0 && Block.Live.Contains(spawned),
                      $"{Block.Spawns - n0} spawned, {Built - built0} built");
            if (spawned != null)
            {
                var v = FindObjectsByType<Footlong.Vendo>(FindObjectsSortMode.None).OrderBy(x => Vector3.Distance(x.transform.position, spawned.transform.position)).FirstOrDefault();
                var vt = v != null ? v.transform : null;
                Vector3 flat(Vector3 x) { x.y = 0f; return x.sqrMagnitude > 1e-6f ? x.normalized : Vector3.forward; }
                float ahead = vt != null ? Vector3.Dot(spawned.transform.position - vt.position, vt.forward) : 0f;
                float facing = vt != null ? Vector3.Angle(flat(spawned.transform.forward), flat(vt.forward)) : 180f;
                float upright = Vector3.Angle(spawned.transform.up, Vector3.up);
                var vb = new Bounds(vt != null ? vt.position : Vector3.zero, Vector3.zero);
                bool anyC = false;
                if (v != null)
                    foreach (var c in v.GetComponentsInChildren<Collider>(false))
                        if (c != null && !c.isTrigger) { if (!anyC) { vb = c.bounds; anyC = true; } else vb.Encapsulate(c.bounds); }
                var sb = spawned.GetComponent<Collider>().bounds;
                bool clear = !anyC || sb.min.x > vb.max.x || sb.max.x < vb.min.x || sb.min.z > vb.max.z || sb.max.z < vb.min.z;
                run.Check("the tall item stands in front of the VendO, facing away from it, upright, clear of it", v != null && ahead > 0.3f && facing < 2f && upright < 2f && clear,
                          $"{ahead:F2} m in front of the VendO's origin, {facing:F1} degrees from its facing, {upright:F1} degrees from upright, clear {clear}");
                var rest = spawned.transform.position;
                // a motion trace for 2 s: where the box is, how it is turned, how fast, and where the VendO's spawn shelf is
                var shelfT = typeof(Footlong.Vendo).GetField("_spawnShelfTrans", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(v) as Transform;
                var body = spawned.GetComponent<Rigidbody>();
                for (int k = 0; k <= 20 && spawned != null; k++)
                {
                    run.Log($"trace {k * 0.1f:F1} s: at {spawned.transform.position:F3}, turned {spawned.transform.eulerAngles:F1}, speed {(body != null ? body.linearVelocity : Vector3.zero):F2}, spin {(body != null ? body.angularVelocity : Vector3.zero):F2}, " +
                            $"asleep {(body != null && body.IsSleeping())}; shelf {(shelfT != null ? shelfT.position.ToString("F3") : "unknown")}");
                    if (k < 20) yield return run.WaitGame(0.1f);
                }
                float moved = spawned != null ? Vector3.Distance(rest, spawned.transform.position) : -1f;
                run.Check("it stays where it was put (2 s)", spawned != null && moved >= 0f && moved < 0.15f, spawned != null ? $"moved {moved:F3} m, now {Vector3.Angle(spawned.transform.up, Vector3.up):F0} degrees from upright at {spawned.transform.position}; near it: {Near(spawned)}" : "gone");
                yield return run.Picture("vendo_block", spawned.transform.position - flat(spawned.transform.forward) * -2.5f + Vector3.up * 1.5f, spawned.transform.position + Vector3.up * 0.5f);
            }
            // at once: Items.SpawnItem runs the callback to its end without frames
            int c0 = Crate.Spawns;
            GameObject now = null;
            var at = spawner.VendOS.Vendo.SpawnPosition != null ? spawner.VendOS.Vendo.SpawnPosition.position : Vector3.zero;
            try { now = Items.SpawnItem(Def(Crate), at + Vector3.up * 0.2f, Quaternion.identity); } catch (Exception e) { run.Log("Items.SpawnItem: " + e.Message); }
            run.Check("Items.SpawnItem gets the item at once", now != null && Crate.Spawns == c0 + 1 && Crate.Live.Contains(now), now == null ? "no object" : now.name);
            GameObject viaRun = null;
            yield return run.Spawn(Light.ContentId, at + Vector3.up * 0.3f, g => viaRun = g);
            run.Check("the self-test's own spawn (as the VendO spawns) gets the item", viaRun != null && Light.Live.Contains(viaRun), viaRun == null ? "no object" : viaRun.name);

            // ---------------------------------------------------------------------------------------------- Clear Everything
            run.Stage("Clear Everything", 30f);
            int live = Crate.Live.Count + Block.Live.Count + Light.Live.Count;
            run.ClearEverything();
            yield return null;
            yield return null;
            run.Check("the wrist menu's Clear Everything removes the items no hand holds", live >= 3 && Crate.Live.Count + Block.Live.Count + Light.Live.Count == 0,
                      $"{live} before, {Crate.Live.Count + Block.Live.Count + Light.Live.Count} after");
            // one more to leave in the level
            try { _ = spawner.SpawnItem(Def(Crate)); } catch (Exception e) { run.Log("ItemSpawner.SpawnItem: " + e.Message); }
            yield return Until(() => Crate.Live.Count > 0, 30f);

            // ---------------------------------------------------------------------------------------------- back in the Hub
            run.Stage("returning to the Hub", 300f);
            yield return run.ReturnToHub();
            yield return run.WaitSettled();
            var left = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(t => t != null && t.name.StartsWith("VendoTest ") || t != null && t.name == "TubeKit picture model");
            run.Check("nothing of the items is left after the scene change", Crate.Live.Count + Block.Live.Count + Light.Live.Count == 0 && left == 0,
                      $"{Crate.Live.Count + Block.Live.Count + Light.Live.Count} live, {left} objects of the test in the Hub");
            run.Check("the items are still listed", Crate.Status.IsAvailable && Block.Status.IsAvailable && ItemDb.GetAllItems().Contains(Def(Crate)), $"{Crate.Status}; {Block.Status}");

            // ---------------------------------------------------------------------------------------------- the mod off
            run.Stage("the mod turned off", 60f);
            Mod.Disable("The self-test turns it off.");
            yield return Until(() => Crate.Status.State == FeatureState.Off && Folder.Status.State == FeatureState.Off && Rename.State == FeatureState.Off, 10f);
            bool none = !ItemDb.GetAllItems().Any(x => x != null && x.RefId.RefId != null && x.RefId.RefId.StartsWith("extref://tubekit.test.vendo/"));
            run.Check("a mod turned off leaves the VendO: no item, no folder, the folder's own name back",
                      none && Def(Crate) == null && ExternalReference<ItemSpawnerFolder>.Create(Folder.ContentId).GetAsset() == null && FolderShown(laser) != RenamedName,
                      $"{Crate.Status}; {Folder.Status}; {Rename}; laser folder '{FolderShown(laser)}'");
        }

        Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage lastPage;

        /// <summary>the solid colliders within 30 cm of the object's box, for a check's detail</summary>
        static string Near(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c == null) return "no collider";
            var names = new List<string>();
            foreach (var x in Physics.OverlapBox(c.bounds.center, c.bounds.extents + Vector3.one * 0.3f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (x != null && x.gameObject != go && names.Count < 8) names.Add(x.name);
            return names.Count == 0 ? "nothing" : string.Join(", ", names.ToArray());
        }

        /// <summary>the picture is asked for: being drawn, waiting its turn, or done</summary>
        static bool Asked(VendoItem i) => i.Icon != null || i.IconState.StartsWith("being drawn") || Queued(i);

        /// <summary>the picture is kept, loaded, or failed: nothing more will happen without another showing</summary>
        static bool Settled(VendoItem i) => i.IconState.StartsWith("drawn and kept") || i.IconState.StartsWith("loaded") ||
                                            i.IconState.StartsWith("drawn, not kept") || i.IconState.StartsWith("could not");

        static bool Queued(VendoItem i)
        {
            var kit = typeof(TubeMod).Assembly;
            var state = kit.GetType("TubeKit.Backend.VendoBackend")?.GetMethod("StateOf", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, new object[] { i });
            var q = kit.GetType("TubeKit.Backend.VendoIcons")?.GetField("queue", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.IEnumerable;
            if (q == null || state == null) return false;
            foreach (var x in q) if (x == state) return true;
            return false;
        }

        /// <summary>TubeKit's own request for the picture, as a showing makes it</summary>
        static void Request(VendoItem i)
        {
            var kit = typeof(TubeMod).Assembly;
            var state = kit.GetType("TubeKit.Backend.VendoBackend")?.GetMethod("StateOf", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, new object[] { i });
            kit.GetType("TubeKit.Backend.VendoIcons")?.GetMethod("Request", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, new[] { state });
        }

        /// <summary>the item page the VendO opened last for Test Light, or null</summary>
        Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage Page() => lastPage;

        /// <summary>
        /// asks the VendO to show the item, as the player does: its app opens the item's page (ItemSpawnerItem.OnClick's
        /// call, and the page's postfix queues the drawing). Else a row of the VendO's list shows it. Else TubeKit's own
        /// request draws it
        /// </summary>
        void Ask(SelfTestRun run, VendoItem item, FolderProvider prov)
        {
            var spawner = FindObjectsByType<VendoSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(x => x != null && x.VendOS != null && x.VendOS.Vendo != null);
            string why = spawner == null ? "no VendO item spawner" : null;
            if (spawner != null)
            {
                try
                {
                    var dir = prov?.GetDirectoryForItem(Spawner(item));
                    spawner.VendOS.NavigateAppState(spawner, new VendoSpawner.ArmoryAppState(dir, Spawner(item)));
                    var page = FindObjectsByType<Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.isActiveAndEnabled);
                    if (page != null) lastPage = page;
                    run.Log($"{item.Definition.Name}: the VendO opened its item page ({(page != null ? page.name : "no active page found")})");
                    if (page != null) return;
                }
                catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            }
            if (why != null) run.Log($"{item.Definition.Name}: the VendO did not open its item page ({why})");
            // a row set up by the VendO (a template row lacks its parts and throws), tried in turn
            var rows = FindObjectsByType<SpawnerItem>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => x != null).Take(40).ToArray();
            string last = null;
            foreach (var row in rows)
            {
                try
                {
                    row.SetItem(prov?.GetDirectoryForItem(Spawner(item)), Spawner(item));
                    run.Log($"{item.Definition.Name}: shown in a row of the VendO's list ({row.name})");
                    return;
                }
                catch (Exception e) { last = e.GetType().Name + ": " + e.Message; }
            }
            if (rows.Length > 0) run.Log($"{item.Definition.Name}: none of the {rows.Length} rows of the VendO's list could show it ({last})");
            Request(item);
            run.Log($"{item.Definition.Name}: the drawing was asked for through TubeKit's own request");
        }

        /// <summary>a converted cache as a converter leaves it, with a manifest that even lists a picture at a wrong size</summary>
        static void WriteFakeCache(string dir)
        {
            File.WriteAllBytes(Path.Combine(dir, "data.bin"), new byte[10]);
            File.WriteAllText(Path.Combine(dir, "manifest.json"),
                "{\"complete\": true, \"format\": 1, \"files\": {\"data.bin\": {\"size\": 10}, \"vendo_TestBlock.png\": {\"size\": 1}}}");
        }
    }
}
