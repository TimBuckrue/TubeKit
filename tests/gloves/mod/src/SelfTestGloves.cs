// Suite "gloves": the mod's gloves as a player gets them, in the Hub where the self-test starts, and then in the Indoor
// Range. Each glove is put into a glove slot and taken out as the wrist menu does it (its slot's Insert, then
// Player.SaveCosmetics), and what the game draws is read from the hands it dresses: each hand's bound Gloves and the
// materials of their skinned meshes.
//   the package    Items.Gloves on, format 7, both gloves read, their kind and template
//   the VendO      each glove listed in the game's Gloves folder, spawned from the VendO, its save component off
//   right slot     TestGridGloves dresses both hands with the grid, the Hub mirror's hands too, the wrist menu's proxy
//   a level        the Indoor Range: after its Player.Start both gloves are worn again, each hand as before
//   pictures       there, the right hand (stripes) and the left hand (grid) on a G17Gen3 held still 1.2 m above the
//                  floor, each glove of a colorway template laid out flat alone (the grid's four colors counted on it),
//                  and the pair beside the template's, seen from above with the floor behind, every picture lit by
//                  lights of its own and the unworn glove pickups moved out of view
//   saves          the game's Cosmetics data names no mod item and keeps no empty entry, TubeKit's record names the glove
//   left only      the right slot emptied, the glove in the left slot: both hands dressed again
//   two gloves     TestGridGloves left, TestStripeGloves right: each hand its own, the mirror's the other way round
//   off            both slots emptied: both hands bare, TubeKit's record empty
//   for the pair   TestGridGloves worn in the right slot again, left on for gloves-restart (tests\saves\run_pair.py)
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitGlovesTest
{
    internal static class GlovesSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            var pkg = Kit.Plugin.Package;
            run.Stage("the package", 30f);
            run.Check("TubeKit's gloves work on this game build (Items.Gloves)", ItemFeatures.Gloves.IsAvailable, ItemFeatures.Gloves.ToString());
            var got = pkg != null ? pkg.Items.Select(i => i.Id).ToArray() : new string[0];
            run.Check("the package was read: format 7, the three gloves, nothing skipped",
                      pkg != null && pkg.Status.IsAvailable && pkg.FormatVersion == 7 && got.SequenceEqual(new[] { Kit.Grid, Kit.Stripes, Kit.Camo }) && pkg.Skipped.Count == 0,
                      pkg == null ? "no package" : $"{pkg.Status}; format {pkg.FormatVersion}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            foreach (var (id, tpl) in new[] { (Kit.Grid, Kit.GridTemplate), (Kit.Stripes, Kit.StripeTemplate), (Kit.Camo, Kit.CamoTemplate) })
            {
                var it = Kit.Item(id);
                run.Check(id + ": a glove on " + tpl, it != null && it.Kind == ItemKind.Gloves && it.TemplateId == tpl && it.Gloves != null && it.Gloves.Template == tpl,
                          it == null ? "not in the package" : $"{it.Kind}, template {it.TemplateId}");
            }
            yield return run.WaitGame(1f);

            // the VendO: listed in the game's Gloves folder, spawned from it, its save component off
            run.Stage("the VendO", 120f);
            var place = Place.Now();
            var spawned = new Dictionary<string, GameObject>();
            foreach (var id in new[] { Kit.Grid, Kit.Stripes })
            {
                var def = Kit.Def(id);
                ItemSpawnerDef sp = null;
                bool listed = false;
                string folders = "";
                try
                {
                    listed = def != null && ItemDb.GetAllItems().Contains(def);
                    if (def != null && def.TryGetProperty(out sp) && sp != null && R.Get(sp, "_folders") is ExternalReference<ItemSpawnerFolder>[] fs)
                        folders = string.Join(", ", fs.Select(f => f.RefId));
                }
                catch (Exception e) { run.Log(id + ": reading the item database: " + e.Message); }
                run.Check(id + ": listed in the VendO's Gloves folder", listed && sp != null && !sp.IsHidden && folders.Split(new[] { ", " }, StringSplitOptions.None).Contains(Kit.GloveFolder),
                          def == null ? "the content ID does not resolve" : $"in the item database {listed}, hidden {(sp != null && sp.IsHidden)}, folders {folders}");
                GameObject g = null;
                yield return Kit.Spawn(run, id, place.Front(0.6f, id == Kit.Grid ? -0.2f : 0.2f), x => g = x);
                var w = g != null ? g.GetComponent<Wearable>() : null;
                var sor = g != null ? g.GetComponent<SerializableObjectRoot>() : null;
                run.Check(id + ": spawned, a wearable of the glove slot that names the mod's item", w != null && w.Def != null && w.Def.slot == ItemWearableDef.Slot.Gloves && w.Def.Item == def,
                          g == null ? "nothing came" : $"{g.name}: Wearable {(w != null)}, its item {(w != null && w.Def != null ? Gl.Name(w.Def.Item) : "none")}");
                run.Check(id + ": its save component is off (the game's saves never hold it)", sor != null && !sor.enabled, sor == null ? "no save component" : "enabled " + sor.enabled);
                spawned[id] = g;
            }

            Gl.Switchers(out var sw, out var mirrors);
            run.Check("the player's glove switcher is found", sw != null && Gl.Default(sw) != null, sw != null ? "default gloves " + (Gl.Default(sw)?.name ?? "none") : "none");
            run.Log("mirrored glove switchers (the Hub mirror's): " + mirrors.Count);

            // the right slot: both hands, the mirror, the wrist menu
            run.Stage("TestGridGloves in the right slot", 120f);
            string how = Gl.Wear(spawned[Kit.Grid], XRHand.Right);
            run.Log("worn by " + how);
            yield return run.WaitGame(0.5f);
            run.Check("the right glove slot holds TestGridGloves", Gl.InSlot(XRHand.Right) == Kit.Def(Kit.Grid), Gl.Name(Gl.InSlot(XRHand.Right)));
            foreach (var h in Gl.Both)
                run.Check("one glove in the right slot dresses the " + Gl.Side(h) + " hand with the grid", Gl.HandDraws(Gl.Animator(h), h, Kit.GridTexture, out var d), d);
            Mirrors(run, mirrors, Kit.GridTexture, Kit.GridTexture, "TestGridGloves in the right slot");
            yield return WristProxy(run, Kit.GridTexture, Kit.GridTexture);

            // saves
            run.Stage("the game's Cosmetics data and TubeKit's record", 60f);
            Saves(run, Kit.Id(Kit.Grid), null, "TestGridGloves in the right slot");

            // the left slot alone
            run.Stage("TestGridGloves in the left slot only", 120f);
            Gl.TakeOff(XRHand.Right);
            yield return run.WaitGame(0.5f);
            foreach (var h in Gl.Both)
                run.Check("both slots empty: the " + Gl.Side(h) + " hand is bare", Gl.Bare(Gl.Animator(h), sw, out var d), d);
            GameObject again = null;
            yield return Kit.Spawn(run, Kit.Grid, place.Front(0.6f, -0.2f), x => again = x);
            Gl.Wear(again, XRHand.Left);
            yield return run.WaitGame(0.5f);
            foreach (var h in Gl.Both)
                run.Check("one glove in the left slot dresses the " + Gl.Side(h) + " hand with the grid", Gl.HandDraws(Gl.Animator(h), h, Kit.GridTexture, out var d), d);
            Saves(run, null, Kit.Id(Kit.Grid), "TestGridGloves in the left slot");

            // two different gloves
            run.Stage("two different gloves", 120f);
            Gl.Wear(spawned[Kit.Stripes], XRHand.Right);
            yield return run.WaitGame(0.5f);
            run.Check("the left hand wears the left slot's grid", Gl.HandDraws(Gl.Animator(XRHand.Left), XRHand.Left, Kit.GridTexture, out var dl), dl);
            run.Check("the right hand wears the right slot's stripes", Gl.HandDraws(Gl.Animator(XRHand.Right), XRHand.Right, Kit.StripeTexture, out var dr), dr);
            Mirrors(run, mirrors, Kit.StripeTexture, Kit.GridTexture, "two different gloves");
            Saves(run, Kit.Id(Kit.Stripes), Kit.Id(Kit.Grid), "two different gloves");

            // a level: Player.Start empties the slots and restores the game's own, then TubeKit's
            yield return Kit.LoadRange(run, p => place = p);
            run.Stage("after the level's Player.Start", 120f);
            yield return run.WaitGame(1f);
            run.Check("the left slot holds TestGridGloves again", Gl.InSlot(XRHand.Left) == Kit.Def(Kit.Grid), Gl.Name(Gl.InSlot(XRHand.Left)));
            run.Check("the right slot holds TestStripeGloves again", Gl.InSlot(XRHand.Right) == Kit.Def(Kit.Stripes), Gl.Name(Gl.InSlot(XRHand.Right)));
            run.Check("the left hand wears the grid after the level change", Gl.HandDraws(Gl.Animator(XRHand.Left), XRHand.Left, Kit.GridTexture, out dl), dl);
            run.Check("the right hand wears the stripes after the level change", Gl.HandDraws(Gl.Animator(XRHand.Right), XRHand.Right, Kit.StripeTexture, out dr), dr);
            Saves(run, Kit.Id(Kit.Stripes), Kit.Id(Kit.Grid), "after the level change");

            // pictures, in the Indoor Range: the left hand in the grid, the right in the stripes
            yield return Pictures(run, Place.Now());

            // off: both bare
            run.Stage("both gloves off", 60f);
            Gl.TakeOff(XRHand.Left);
            Gl.TakeOff(XRHand.Right);
            yield return run.WaitGame(0.5f);
            Gl.Switchers(out sw, out mirrors);
            foreach (var h in Gl.Both)
                run.Check("taken off: the " + Gl.Side(h) + " hand is bare", Gl.Bare(Gl.Animator(h), sw, out var d), d);
            string rec = Gl.Record(out var path);
            run.Check("taken off: TubeKit's record names no glove", rec == null || !rec.Contains(Kit.ModModule), rec ?? "no record at " + path);

            // Not tested here: a mod glove put into a slot that holds another glove, in a level. The wrist menu's slot
            // (WearableMenuSlot.Insert) takes the worn glove out first only while its own Occupied is set, which the open
            // menu keeps up to date. Pressed from a test with the menu closed in a level, the old glove stays, a game
            // glove's as a mod's: the docs' picture suite met that, and puts its glove on in the Hub
            // for the pair: worn in the right slot, kept on through the restart
            run.Stage("TestGridGloves worn for the restart", 60f);
            GameObject last = null;
            yield return Kit.Spawn(run, Kit.Grid, place.Front(0.6f), x => last = x);
            Gl.Wear(last, XRHand.Right);
            yield return run.WaitGame(0.5f);
            run.Check("TestGridGloves is worn in the right slot for gloves-restart", Gl.InSlot(XRHand.Right) == Kit.Def(Kit.Grid), Gl.Name(Gl.InSlot(XRHand.Right)));
            // put on in a level, not in the Hub: the docs' picture suite once put a glove on in the Indoor Range and its
            // hands stayed in the game's own gloves
            foreach (var h in Gl.Both)
                run.Check("put on in the level: the " + Gl.Side(h) + " hand wears the grid", Gl.HandDraws(Gl.Animator(h), h, Kit.GridTexture, out var dw), dw);
            Saves(run, Kit.Id(Kit.Grid), null, "worn for the restart");
        }

        /// <summary>the Hub mirror's hands: a mirrored switcher dresses its left hand from the right slot and its right from the left</summary>
        internal static void Mirrors(SelfTestRun run, List<GloveSwitcher> mirrors, string mirrorLeft, string mirrorRight, string when)
        {
            if (mirrors.Count == 0) { run.Check(when + ": the Hub mirror's hands are found", false, "no mirrored glove switcher in this scene"); return; }
            foreach (var m in mirrors)
            {
                run.Check(when + ": the mirror's left hand wears " + mirrorLeft, Gl.HandDraws(Gl.SwitcherAnimator(m, XRHand.Left), XRHand.Left, mirrorLeft, out var d1), m.name + ": " + d1);
                run.Check(when + ": the mirror's right hand wears " + mirrorRight, Gl.HandDraws(Gl.SwitcherAnimator(m, XRHand.Right), XRHand.Right, mirrorRight, out var d2), m.name + ": " + d2);
            }
        }

        /// <summary>
        /// the wrist menu's proxy gloves (WristMenuGloveSwitcher): open the menu and read each proxy's materials. Whether
        /// a proxy is drawn, and where, goes to the log, and a picture is taken of the proxy itself when it is drawn: the
        /// menu's own picture (WristMenuPicture) shows the Kit page, where no glove is
        /// </summary>
        internal static IEnumerator WristProxy(SelfTestRun run, string left, string right)
        {
            run.Stage("the wrist menu's proxy gloves", 60f);
            yield return run.OpenWristMenu();
            yield return run.WaitGame(0.5f);
            var wm = UnityEngine.Object.FindObjectsByType<WristMenuGloveSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            run.Check("the wrist menu's glove switcher is found", wm.Length > 0, wm.Length + " found");
            foreach (var s in wm)
                foreach (var (field, tex) in new[] { ("currentGloveL", left), ("currentGloveR", right) })
                {
                    var go = R.Get(s, field) as GameObject;
                    var mr = go != null ? go.GetComponent<MeshRenderer>() : null;
                    var mats = mr != null ? mr.sharedMaterials.Where(m => m != null).ToList() : new List<Material>();
                    string side = field.EndsWith("L") ? "left" : "right";
                    run.Check("the wrist menu's " + side + " proxy glove draws " + tex, Gl.Draws(mats, tex),
                              go == null ? field + " is empty" : go.name + ": " + Gl.Describe(mats));
                    bool drawn = go != null && go.activeInHierarchy && mr != null && mr.enabled;
                    run.Log($"the wrist menu's {side} proxy glove: {(go == null ? "none" : (drawn ? "drawn" : "not drawn") + " at " + go.transform.position + ", parent " + (go.transform.parent != null ? go.transform.parent.name : "none"))}");
                    if (drawn && mr.bounds.size.sqrMagnitude > 0f)
                    {
                        var c = mr.bounds.center;
                        var head = Gl.Player != null && Gl.Player.Head != null ? Gl.Player.Head.position : c - Vector3.forward;
                        // the proxy is a few centimeters across: close enough that it fills a good share of the frame (from 15 cm it was
                        // 1,171 pixels of 1.4 million), and never inside the picture camera's near plane (5 cm)
                        float d = Mathf.Clamp(mr.bounds.extents.magnitude * 2.2f, 0.07f, 0.8f);
                        yield return Kit.LitPicture(run, "wrist_menu_proxy_" + side, c + (head - c).normalized * d, c, 35f, new[] { go }, _ => { });
                    }
                }
            run.CloseWristMenu();
            yield return run.WaitGame(0.3f);
        }

        /// <summary>
        /// the right and the left hand on a G17Gen3's main grip, and the pair laid out flat beside the template's, framed
        /// close: what a person judges the skin by
        /// </summary>
        static IEnumerator Pictures(SelfTestRun run, Place place)
        {
            run.Stage("pictures of the hands", 180f);
            Kit.Tidy();
            GameObject gun = null;
            var gunAt = place.Table(0.45f);
            yield return run.Spawn(Kit.Base + Kit.G17, gunAt, g => gun = g);
            if (gun != null)
            {
                gun.transform.SetPositionAndRotation(gunAt, place.Facing);
                run.Arms.Steady(gun);
                // lights of the pictures' own on both sides of the gun, where the hand pictures' cameras stand
                var lights = Kit.Studio(gunAt + place.Right * 0.45f + Vector3.up * 0.15f - place.Fwd * 0.1f, gunAt, 0.8f);
                lights.AddRange(Kit.Studio(gunAt - place.Right * 0.45f + Vector3.up * 0.15f - place.Fwd * 0.1f, gunAt, 0.8f));
                foreach (var (side, hand, id, tex) in new[] { (HandSide.Right, XRHand.Right, Kit.Stripes, Kit.StripeTexture), (HandSide.Left, XRHand.Left, Kit.Grid, Kit.GridTexture) })
                {
                    string s = side.ToString().ToLowerInvariant();
                    bool shown = false;
                    Kit.Tidy(new[] { gun });
                    yield return run.Hands.Show(gun, null, side, ok => shown = ok);
                    run.Check("the " + s + " hand is shown on the G17Gen3's grip, 1.2 m above the floor", shown, "the gun at " + gunAt);
                    run.Check("the " + s + " hand on the grip wears " + id, Gl.HandDraws(Gl.Animator(hand), hand, tex, out var d), d);
                    if (shown)
                    {
                        bool pic = false;
                        yield return run.Hands.Picture("hand_" + s, side, ok => pic = ok);
                        run.Check("picture of the " + s + " hand wearing " + id, pic && run.LastPictureBrightness >= 40f, "brightness " + run.LastPictureBrightness.ToString("F1"));
                    }
                }
                run.Hands.Clear();
                Kit.Unlight(lights);
                UnityEngine.Object.Destroy(gun);
            }
            else run.Check("a G17Gen3 for the hand pictures", false, "the spawn gave nothing");

            // each glove alone, flat and lit: a colorway template (Gloves_Tactical_1, Gloves_Camo_1) draws the grid too
            foreach (var (id, tpl) in new[] { (Kit.Grid, Kit.GridTemplate), (Kit.Camo, Kit.CamoTemplate) })
                yield return FlatAlone(run, place, id, tpl);

            // flat: the mod's pair on the right of the picture, the template's on the left, the same light
            var at = place.Table(0.6f, 0f, 0.15f);
            var mine = Gl.Flat(Kit.Def(Kit.Grid), at + place.Right * 0.13f, place.Facing, out var h1, out var why1);
            var theirs = Gl.Flat(Kit.Def(Kit.GridTemplate), at - place.Right * 0.13f, place.Facing, out var h2, out var why2);
            run.Check("the mod's gloves and the template's are laid out flat", mine != null && theirs != null, (why1 ?? "mine ok") + ", " + (why2 ?? "theirs ok"));
            if (mine != null && theirs != null)
            {
                Gl.Center(mine, at + place.Right * 0.13f);
                Gl.Center(theirs, at - place.Right * 0.13f);
                var b = Gl.DrawnBounds(mine);
                b.Encapsulate(Gl.DrawnBounds(theirs));
                float dist = Mathf.Clamp(b.extents.magnitude * 2.4f, 0.3f, 1.2f);
                var both = new[] { mine, theirs };
                yield return Kit.LitPicture(run, "flat_beside_template", Kit.Above(b.center, place.Fwd, dist), b.center, 35f, both, _ => { });
                yield return Kit.LitPicture(run, "flat_from_above", b.center + Vector3.up * dist - place.Fwd * 0.05f, b.center, 40f, both, _ => { });
            }
            Gl.Drop(mine, h1);
            Gl.Drop(theirs, h2);
        }

        /// <summary>a mod glove's worn pair laid out flat alone, lit, pictured, and the grid's four colors counted on it</summary>
        static IEnumerator FlatAlone(SelfTestRun run, Place place, string id, string template)
        {
            var at = place.Table(0.6f, 0f, 0.15f);
            var flat = Gl.Flat(Kit.Def(id), at, place.Facing, out var h, out var why);
            if (!run.Check(id + ": its gloves are laid out flat", flat != null, why ?? "")) yield break;
            Gl.Center(flat, at);
            var b = Gl.DrawnBounds(flat);
            float dist = Mathf.Clamp(b.extents.magnitude * 2.6f, 0.25f, 1.2f);
            Kit.Seen seen = null;
            yield return Kit.LitPicture(run, "flat_" + id, Kit.Above(b.center, place.Fwd, dist), b.center, 35f, new[] { flat }, x => seen = x);
            run.Check($"{id} on {template}: the grid's four colors are drawn on the hands (each 2 % of them or more)", seen != null && seen.AllFour(0.02f), seen != null ? seen.ToString() : "not pictured");
            Gl.Drop(flat, h);
        }

        /// <summary>
        /// the game's Cosmetics data names no item of this mod and has no empty glove entry, and TubeKit's record names the
        /// gloves of each side (null: none)
        /// </summary>
        internal static void Saves(SelfTestRun run, string right, string left, string when)
        {
            var entries = Gl.CosmeticsEntries(out var why);
            run.Check(when + ": the game's Cosmetics data is read", why == null, why ?? string.Join("; ", entries));
            run.Check(when + ": the game's Cosmetics data names no mod item", why == null && !entries.Any(e => e.Contains(Kit.ModModule)), string.Join("; ", entries));
            run.Check(when + ": the game's Cosmetics data has no empty glove entry", why == null && !entries.Any(e => e.StartsWith("Gloves") && e.EndsWith("State null")), string.Join("; ", entries));
            string rec = Gl.Record(out var path) ?? "";
            bool ok = (right == null ? !rec.Contains("\"right\": \"") : rec.Contains("\"right\": \"" + right + "\""))
                      && (left == null ? !rec.Contains("\"left\": \"") : rec.Contains("\"left\": \"" + left + "\""));
            run.Check(when + ": TubeKit's record names " + (left ?? "nothing") + " left and " + (right ?? "nothing") + " right", ok, path + ": " + rec.Replace("\n", " "));
        }
    }
}
