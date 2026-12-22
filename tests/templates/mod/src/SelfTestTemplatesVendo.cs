// Suite "templates-vendo": the VendO's pictures of template items. An item page shows its related items as tiles (a
// gun's magazines, a magazine's guns): the tile of a mod item must show that item's own picture, not the VendO's blank
// one, both ways (OwnPistol and OwnMag of items\own). A package item's kept picture must follow the item: a picture
// kept from an earlier version (planted here without the item's stamp) is not taken at the next start but drawn again,
// and kept with the stamp, and a current one is loaded as it is. And the model the picture is drawn from draws nothing
// the spawned item does not (TestWellMag of items\well hides the whole template, its spring among it). TubeKit's own
// parts are reached by reflection, as a start of the game would reach them. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using Page = Footlong.VendOS.ItemSpawner.ItemItemSpawnerPage;
using Tile = Footlong.VendOS.ItemSpawner.ItemRelatedItem;
using VendoSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;

namespace TubeKitTemplatesTest
{
    internal static class VendoSuite
    {
        const BindingFlags Inner = BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags InnerStatic = BindingFlags.NonPublic | BindingFlags.Static;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            yield return Tiles(run, "OwnPistol", "OwnMag");
            yield return Tiles(run, "OwnMag", "OwnPistol");
            yield return Kept(run, "TestWellMag");
            yield return SameAsSpawned(run, place, "TestWellMag");
        }

        static VendoItem Listed(string id) => Kit.Mod.Vendo.Items.FirstOrDefault(v => v.ContentId == Kit.Id(id));

        static object StateOf(VendoItem v) =>
            KitDll.GetType("TubeKit.Backend.VendoBackend")?.GetMethod("StateOf", InnerStatic)?.Invoke(null, new object[] { v });

        static MethodInfo Icons(string name) => KitDll.GetType("TubeKit.Backend.VendoIcons")?.GetMethod(name, InnerStatic);

        static IEnumerator Until(Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>the picture is kept, loaded, or failed: nothing more happens without another showing</summary>
        static bool Settled(VendoItem v) => v.IconState.StartsWith("drawn and kept") || v.IconState.StartsWith("loaded") ||
                                            v.IconState.StartsWith("drawn, not kept") || v.IconState.StartsWith("could not");

        // ------------------------------------------------------------------------------------------------ related tiles
        /// <summary>the item's page in the VendO, opened as the player's press opens it, and the related item's tile on it</summary>
        static IEnumerator Tiles(SelfTestRun run, string id, string relatedId)
        {
            run.Stage(id + ": its related items in the VendO", 180f);
            var def = Kit.Def(id);
            var rel = Kit.Def(relatedId);
            var relItem = Listed(relatedId);
            var spawner = UnityEngine.Object.FindObjectsByType<VendoSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.VendOS != null && s.VendOS.Vendo != null);
            if (!run.Check(id + ": the VendO, the item, and its related item are there", spawner != null && def != null && rel != null && relItem != null,
                           $"VendO {spawner != null}, {id} {def != null}, {relatedId} {rel != null}, listed {relItem != null}")) yield break;
            string why = null;
            try { spawner.GoToItem(def); }
            catch (Exception e)
            {
                why = e.GetType().Name + ": " + e.Message;
                try
                {
                    def.TryGetProperty<ItemSpawnerDef>(out var sp);
                    spawner.VendOS.NavigateAppState(spawner, new VendoSpawner.ArmoryAppState(null, sp));
                    why = null;
                }
                catch (Exception e2) { why += "; " + e2.GetType().Name + ": " + e2.Message; }
            }
            yield return null;
            yield return null;
            var page = UnityEngine.Object.FindObjectsByType<Page>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(p => p != null && p.isActiveAndEnabled && p.Item == def);
            if (!run.Check(id + ": the VendO opens its item page", page != null, why ?? "no active item page shows it")) yield break;

            var itemField = typeof(Tile).GetField("_item", Inner);
            var iconField = typeof(Tile).GetField("_icon", Inner);
            var tiles = page.GetComponentsInChildren<Tile>(false);
            var tile = tiles.FirstOrDefault(t => itemField?.GetValue(t) as ItemDef == rel);
            if (!run.Check(id + ": its page has a tile for " + relatedId, tile != null,
                           $"{tiles.Length} tiles: {string.Join(", ", tiles.Select(t => t.GetItemName()).ToArray())}")) yield break;
            // the tile asks for the picture when it is not drawn yet. Done when it is kept, loaded, or failed
            yield return Until(() => relItem.Icon != null || relItem.IconState.StartsWith("could not"), 120f);
            yield return null;
            var img = iconField?.GetValue(tile) as UnityEngine.UI.Image;
            var shown = img != null ? img.sprite : null;
            run.Check(id + ": the tile of " + relatedId + " shows " + relatedId + "'s own picture, not the VendO's blank one",
                      relItem.Icon != null && shown == relItem.Icon,
                      $"the tile shows {(shown != null ? shown.name : "nothing")}; {relatedId}'s picture {(relItem.Icon != null ? relItem.Icon.name : "none")} ({relItem.IconState})");
        }

        // ------------------------------------------------------------------------------------------------ kept pictures
        /// <summary>
        /// a picture kept from an earlier version of the item is drawn again at the next start, and a current one loaded.
        /// The next start is played by TubeKit's own loading of a listed item's picture (VendoIcons.Load)
        /// </summary>
        static IEnumerator Kept(SelfTestRun run, string id)
        {
            run.Stage(id + ": its kept picture follows the item", 300f);
            var v = Listed(id);
            var state = v != null ? StateOf(v) : null;
            var load = Icons("Load");
            var request = Icons("Request");
            var cachePath = Icons("CachePath");
            var keptStamp = Icons("KeptStamp");
            var icon = v?.Definition.Icon;
            var stamp = icon?.GetType().GetProperty("Stamp", Inner)?.GetValue(icon) as string;
            var setIcon = typeof(VendoItem).GetProperty("Icon")?.GetSetMethod(true);
            if (!run.Check(id + ": TubeKit's picture parts are there, and the drawn picture has a stamp",
                           state != null && load != null && request != null && cachePath != null && keptStamp != null && setIcon != null && !string.IsNullOrEmpty(stamp),
                           $"listed {v != null}, state {state != null}, stamp '{stamp}'")) yield break;
            string path = (string)cachePath.Invoke(null, new[] { state, icon });

            // the picture as it is now: drawn and kept, or loaded
            if (v.Icon == null) request.Invoke(null, new[] { state });
            yield return Until(() => Settled(v), 180f);
            run.Check(id + ": its picture is kept with the item's stamp", File.Exists(path) && (string)keptStamp.Invoke(null, new object[] { path }) == stamp,
                      $"{v.IconState}; the file's stamp '{keptStamp.Invoke(null, new object[] { path })}', the item's '{stamp}'");

            // a picture of an earlier version: the right size, no stamp
            var old = new Texture2D(1024, 512, TextureFormat.RGBA32, false);
            var px = new Color32[1024 * 512];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(200, 40, 200, 255);
            old.SetPixels32(px);
            old.Apply(false);
            var planted = old.EncodeToPNG();
            UnityEngine.Object.Destroy(old);
            File.WriteAllBytes(path, planted);
            setIcon.Invoke(v, new object[] { null });
            load.Invoke(null, new[] { state });
            run.Check(id + ": a kept picture of an earlier version of the item is not taken at the next start", v.Icon == null && v.IconState.StartsWith("not drawn yet"), v.IconState);

            request.Invoke(null, new[] { state });
            yield return Until(() => Settled(v), 180f);
            byte[] now = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
            run.Check(id + ": it is drawn again and kept with the item's stamp",
                      v.Icon != null && v.IconState.StartsWith("drawn and kept") && !now.SequenceEqual(planted) && (string)keptStamp.Invoke(null, new object[] { path }) == stamp,
                      v.IconState);

            setIcon.Invoke(v, new object[] { null });
            load.Invoke(null, new[] { state });
            run.Check(id + ": a kept picture of the item as it is now is loaded, not drawn again", v.Icon != null && v.IconState.StartsWith("loaded from"), v.IconState);
        }

        // ------------------------------------------------------------------------------------------------ the drawn model
        /// <summary>
        /// the model the picture is drawn from (the drawn icon's own model routine) against the item as it spawns: every
        /// renderer that draws in the model draws in the spawned item too
        /// </summary>
        static IEnumerator SameAsSpawned(SelfTestRun run, Place place, string id)
        {
            run.Stage(id + ": its picture's model against the spawned item", 120f);
            var v = Listed(id);
            var icon = v?.Definition.Icon;
            var build = icon?.GetType().GetProperty("Build", Inner)?.GetValue(icon) as Func<IconModelRequest, IEnumerator>;
            IconModelRequest req = null;
            try { req = (IconModelRequest)Activator.CreateInstance(typeof(IconModelRequest), Inner, null, new object[] { v }, null); }
            catch (Exception e) { run.Log(id + ": the model request could not be made: " + e.Message); }
            if (!run.Check(id + ": the drawn picture's model routine is there", build != null && req != null)) yield break;
            yield return build(req);
            yield return Until(() => req.Finished, 30f);
            var model = req.Model;
            if (!run.Check(id + ": the picture's model is made", model != null, req.FailReason ?? (req.Finished ? "the model was null" : "not made in 30 s"))) yield break;
            model.SetActive(true);
            var drawnInModel = Drawing(model);
            UnityEngine.Object.Destroy(model);

            GameObject made = null;
            yield return Kit.Spawn(run, id, place.Front(0.7f, 0.2f, -0.3f), place.Facing, g => made = g);
            if (!run.Check(id + ": spawned", made != null)) yield break;
            yield return run.WaitGame(0.3f);
            var drawnLive = Drawing(made);
            Kit.Remove(made);
            var extra = drawnInModel.Where(n => !drawnLive.Contains(n)).ToList();
            run.Check(id + ": its picture draws nothing the spawned item does not draw", drawnInModel.Count > 0 && extra.Count == 0,
                      $"the picture draws {string.Join(", ", drawnInModel.ToArray())}; the spawned item {string.Join(", ", drawnLive.ToArray())}");
            yield return run.WaitGame(0.3f);
        }

        /// <summary>the renderers that draw, by their path below the root</summary>
        static List<string> Drawing(GameObject root)
        {
            var list = new List<string>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                var parts = new List<string>();
                for (var t = r.transform; t != null && t != root.transform; t = t.parent) parts.Insert(0, t.name);
                list.Add(string.Join("/", parts.ToArray()));
            }
            list.Sort(StringComparer.Ordinal);
            return list;
        }
    }
}
