// The pair's steps after "gloves", each in a new start of the game on the save folder of the step before
// (tests\saves\run_pair.py), and the control:
//   gloves-restart  the mod as before: the right slot holds TestGridGloves again at the Hub's Player.Start (from
//                   TubeKit's record), both hands drawn with the grid, the game's Cosmetics file on disk names no mod item
//   gloves-missing  the mod without its package (as after the glove's mod was removed): the hands are bare, no line of
//                   the log speaks of a glove that cannot be restored, and TubeKit's record keeps the glove for when
//                   the mod is back
//   gloves-control  the mod without its package on a fresh profile, which wears the game's own default gloves (the
//                   Shooting Gloves of GiveDefaultCosmetics): no hand wears a mod's glove at the start. The game's own
//                   Gloves_Tactical_1 worn in the right slot dresses both hands with its own material, its tint map mode
//                   still on, the game's Cosmetics data holds it, TubeKit writes no record, and its picture shows the
//                   game's gloves as they are
// This file is left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitGlovesTest
{
    internal static class RestartSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub after the restart", 120f);
            yield return run.WaitGame(2f);
            run.Check("the right slot holds TestGridGloves after the restart", Gl.InSlot(XRHand.Right) == Kit.Def(Kit.Grid), Gl.Name(Gl.InSlot(XRHand.Right)));
            run.Check("the left slot is empty", Gl.InSlot(XRHand.Left) == null, Gl.Name(Gl.InSlot(XRHand.Left)));
            foreach (var h in Gl.Both)
                run.Check("after the restart the " + Gl.Side(h) + " hand wears the grid", Gl.HandDraws(Gl.Animator(h), h, Kit.GridTexture, out var d), d);
            Gl.Switchers(out _, out var mirrors);
            GlovesSuite.Mirrors(run, mirrors, Kit.GridTexture, Kit.GridTexture, "after the restart");
            GlovesSuite.Saves(run, Kit.Id(Kit.Grid), null, "after the restart");
            string text = Gl.CosmeticsFile(out var path, out var why);
            run.Check("the game's Cosmetics file on disk names no mod item", text != null && !text.Contains(Kit.ModModule), text == null ? why : path + ": " + Short(text));
            var place = Place.Now();
            var at = place.Table(0.6f, 0f, 0.15f);
            var flat = Gl.Flat(Kit.Def(Kit.Grid), at, place.Facing, out var h1, out var fw);
            if (flat != null)
            {
                Gl.Center(flat, at);
                var b = Gl.DrawnBounds(flat);
                float dist = Mathf.Clamp(b.extents.magnitude * 2.6f, 0.25f, 1.2f);
                Kit.Seen seen = null;
                yield return Kit.LitPicture(run, "flat_after_restart", Kit.Above(b.center, place.Fwd, dist), b.center, 35f, new[] { flat }, x => seen = x);
                run.Check("after the restart the grid's four colors are drawn on the hands", seen != null && seen.AllFour(0.02f), seen != null ? seen.ToString() : "not pictured");
            }
            else run.Check("the mod's gloves laid out flat after the restart", false, fw);
            Gl.Drop(flat, h1);
        }

        internal static string Short(string s) => s.Length > 600 ? s.Substring(0, 600) + "..." : s;
    }

    internal static class MissingSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub without the glove's package", 120f);
            yield return run.WaitGame(2f);
            run.Check("this start reads no package of the mod", Kit.Plugin.Package == null);
            run.Check("TestGridGloves is not in the game's content", Kit.Def(Kit.Grid) == null);
            Gl.Switchers(out var sw, out _);
            foreach (var h in Gl.Both)
                run.Check("the " + Gl.Side(h) + " hand is bare", Gl.Bare(Gl.Animator(h), sw, out var d), d);
            run.Check("both glove slots are empty", Gl.InSlot(XRHand.Left) == null && Gl.InSlot(XRHand.Right) == null,
                      Gl.Name(Gl.InSlot(XRHand.Left)) + ", " + Gl.Name(Gl.InSlot(XRHand.Right)));
            var lines = Gl.LogLines(0, "restore wearable", "Object state was null", "TestGridGloves", "worn mod glove", "glove slot", "gloves-on");
            var bad = lines.Where(l => l.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            run.Check("no warning or error in the log speaks of a glove", bad.Count == 0, bad.Count == 0 ? lines.Count + " lines name a glove, none a warning" : string.Join(" | ", bad.Take(5)));
            string rec = Gl.Record(out var path);
            run.Check("TubeKit's record keeps TestGridGloves for when its mod is back", rec != null && rec.Contains("/Item/" + Kit.Grid), rec ?? "no record at " + path);
            GlovesSuite.Saves(run, Kit.Id(Kit.Grid), null, "with the mod gone");
        }
    }

    internal static class ControlSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the game's own gloves", 120f);
            yield return run.WaitGame(1f);
            run.Check("this start reads no package of the mod", Kit.Plugin.Package == null);
            run.Check("Items.Gloves is on, with no glove of a mod", ItemFeatures.Gloves.IsAvailable, ItemFeatures.Gloves.ToString());
            Gl.Switchers(out var sw, out var mirrors);
            // a new save wears the game's own cosmetics (GiveDefaultCosmetics: the Shooting Gloves): the hands are the game's
            foreach (var h in Gl.Both)
                run.Check("at the start the " + Gl.Side(h) + " hand wears the game's own gloves or none, no mod's", GameOwn(Gl.Animator(h), h, sw, out var d), d);
            run.Check("at the start no glove slot holds a mod's item", !Gl.Name(Gl.InSlot(XRHand.Left)).StartsWith(Kit.ModModule) && !Gl.Name(Gl.InSlot(XRHand.Right)).StartsWith(Kit.ModModule),
                      Gl.Name(Gl.InSlot(XRHand.Left)) + ", " + Gl.Name(Gl.InSlot(XRHand.Right)));
            var place = Place.Now();
            GameObject g = null;
            yield return Kit.Spawn(run, Kit.GridTemplate, place.Table(0.6f), x => g = x);
            run.Check("the game's " + Kit.GridTemplate + " is spawned", g != null);
            if (g == null) yield break;
            Gl.Wear(g, XRHand.Right);
            yield return run.WaitGame(0.5f);
            string tex = null;
            foreach (var h in Gl.Both)
            {
                var gl = Gl.Animator(h)?.WearingGloves;
                var mats = Gl.Materials(gl, h);
                bool own = gl != null && mats.Count > 0 && mats.All(m => m.shader != null && m.shader.name == Gl.Shader && m.name.IndexOf("(Test", StringComparison.Ordinal) < 0);
                run.Check("the game's glove dresses the " + Gl.Side(h) + " hand with its own material", own, (gl != null ? gl.name : "no gloves") + ": " + Gl.Describe(mats));
                // TubeKit leaves the game's colorway material as it is: its tint map mode is still on
                run.Check("the game's " + Kit.GridTemplate + " keeps its tint map mode on the " + Gl.Side(h) + " hand", mats.Count > 0 && mats.All(m => m.IsKeywordEnabled("_USERGBTINTMAP")),
                          string.Join("; ", mats.Select(m => m.name + " [" + string.Join(" ", m.shaderKeywords ?? new string[0]) + "]")));
                tex = tex ?? mats.Select(Gl.BaseMap).FirstOrDefault();
            }
            run.Check("the game's glove draws its own base map, not a test texture", tex != Kit.GridTexture && tex != Kit.StripeTexture, tex ?? "none");
            if (tex != null) GlovesSuite.Mirrors(run, mirrors, tex, tex, "the game's glove");
            var entries = Gl.CosmeticsEntries(out var why);
            run.Check("the game's Cosmetics data holds the game's glove, as the game saves it", why == null && entries.Any(e => e.StartsWith("Gloves") && e.Contains(Kit.GridTemplate)), why ?? string.Join("; ", entries));
            string rec = Gl.Record(out var path);
            run.Check("TubeKit wrote no record of gloves", rec == null, rec ?? "none at " + path);
            var at = place.Table(0.6f, 0f, 0.15f);
            var flat = Gl.Flat(Kit.Def(Kit.GridTemplate), at, place.Facing, out var h1, out var fw);
            if (flat != null)
            {
                Gl.Center(flat, at);
                var b = Gl.DrawnBounds(flat);
                float dist = Mathf.Clamp(b.extents.magnitude * 2.6f, 0.25f, 1.2f);
                Kit.Seen seen = null;
                yield return Kit.LitPicture(run, "flat_game_glove", Kit.Above(b.center, place.Fwd, dist), b.center, 35f, new[] { flat }, x => seen = x);
                run.Check("the game's glove draws no test grid", seen != null && !seen.AllFour(0.02f), seen != null ? seen.ToString() : "not pictured");
            }
            else run.Check("the game's gloves laid out flat", false, fw);
            Gl.Drop(flat, h1);
            Gl.TakeOff(XRHand.Right);
            yield return run.WaitGame(0.5f);
            run.Check("taken off: the right glove slot is empty", Gl.InSlot(XRHand.Right) == null, Gl.Name(Gl.InSlot(XRHand.Right)));
            foreach (var h in Gl.Both)
                run.Check("taken off: the " + Gl.Side(h) + " hand wears the game's own gloves or none, no mod's", GameOwn(Gl.Animator(h), h, sw, out var d), d);
        }

        /// <summary>the hand wears the bare hand, or a game glove's own material: none of a mod's skin</summary>
        static bool GameOwn(HandAnimator a, XRHand h, GloveSwitcher sw, out string detail)
        {
            if (Gl.Bare(a, sw, out detail)) { detail = "bare: " + detail; return true; }
            var gl = a != null ? a.WearingGloves : null;
            var mats = Gl.Materials(gl, h);
            detail = (gl != null ? gl.name : "no gloves") + ": " + Gl.Describe(mats);
            return gl != null && gl.name.IndexOf("(Test", StringComparison.Ordinal) < 0 && mats.Count > 0 && mats.All(m => m.name.IndexOf("(Test", StringComparison.Ordinal) < 0);
        }
    }
}
