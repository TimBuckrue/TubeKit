// The skin suites. Each starts in the Hub.
//   skins           the package's skins on the game's items as a player gets them: a G17Gen3 draws with the first skin
//                   (Test Grid), a G22Gen3, which shares its textures, does not, a second G17Gen3 shares the first's
//                   material copies, Default on the Skins page puts the game's materials back on both, Test Paint and
//                   Test Grid again change both at once, what is no longer used is freed, a skin of two items (M24A1 and
//                   M24A2), a tint alone on a material with no base map and on Modern1911, and after a level change a new
//                   G17Gen3 draws with it again. Pictures at each step
//   skins-overlay   Test Paint's overlay on G17Gen3's base map, read back: the game's pixels where the overlay is clear,
//                   the overlay's colors where it is solid, the game's alpha everywhere, at the game texture's size, with
//                   mip maps, of the same color space
//   skins-page      the Skins page on the wrist menu only: one row per item, each row's choices, and a choice made on
//                   the row reaching the items and TubeKit's config
//   skins-mistakes  the package items\mistakes: the skin with a missing file skipped, the item that is not in the game,
//                   the material the item does not have, the material on another shader, and the map on a material with
//                   no base map each left out with its reason, and Modern1911 drawn with the skin that is right
//   skins-control   no package: TubeKit installs no patch, makes no page, binds no choice, and a G17Gen3 is the game's
//   skins-probe     what the design needed to know (SelfTestSkinsProbe.cs)
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong.Content;
using HarmonyLib;
using TubeKit;
using UnityEngine;

namespace TubeKitSkinsTest
{
    public partial class SkinsTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("skins", SkinsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("skins-overlay", SkinsSuite.Overlay, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("skins-page", SkinsSuite.PageSuite, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("skins-mistakes", SkinsSuite.Mistakes, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("skins-control", SkinsSuite.Control, new SelfTestOptions { TimeLimitSeconds = 600f });
            Mod.SelfTest.Suite("skins-probe", SkinsProbe.Run, new SelfTestOptions { TimeLimitSeconds = 2400f });
            Mod.SelfTest.Suite("muzzle-probe", MuzzleProbe.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            AddPartSuites();
        }
    }

    internal static class SkinsSuite
    {
        // ---------------------------------------------------------------------------------------------- the package
        static bool Package(SelfTestRun run, string[] skins)
        {
            var pkg = SkinsTestMod.Package;
            run.Check("TubeKit's skins work on this game build (Items.Skins)", ItemFeatures.Skins.IsAvailable, ItemFeatures.Skins.ToString());
            var got = pkg != null ? pkg.Skins.Select(s => s.Id).ToArray() : new string[0];
            return run.Check("the package was read: format 8, its skins, no item", pkg != null && pkg.Status.IsAvailable && pkg.FormatVersion == 8 && got.SequenceEqual(skins) && pkg.Items.Count == 0,
                             pkg == null ? "no package" : $"{pkg.Status}; format {pkg.FormatVersion}; skins {string.Join(", ", got)}; skipped {string.Join("; ", pkg.SkippedSkins.Select(kv => kv.Key + ": " + kv.Value))}");
        }

        static bool DrawsCopy(GameObject g, string gameName, string skin, out string detail)
        {
            var ms = Sk.Named(g, gameName);
            detail = g == null ? "nothing spawned" : Sk.Describe(ms);
            return ms.Count > 0 && ms.All(m => m.name == gameName + " (" + skin + ")" && Sk.OriginalOf(m) != null && Sk.OriginalOf(m).name == gameName);
        }

        static bool DrawsGame(GameObject g, out string detail)
        {
            var ms = Sk.Mats(g);
            detail = g == null ? "nothing spawned" : Sk.Describe(ms);
            return g != null && ms.Count > 0 && ms.All(m => Sk.OriginalOf(m) == null && !m.name.Contains(" ("));
        }

        static HashSet<int> CopyIds(GameObject g) => new HashSet<int>(Sk.Mats(g).Where(m => Sk.OriginalOf(m) != null).Select(m => m.GetInstanceID()));

        // ---------------------------------------------------------------------------------------------- skins
        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 60f);
            yield return run.WaitGame(1f);
            if (!Package(run, new[] { Sk.Grid, Sk.Paint, Sk.Receiver, Sk.Frame })) yield break;
            Sk.ResetChoices();
            yield return run.WaitGame(0.5f);
            var g17 = Sk.Item(Sk.G17);
            run.Check("G17Gen3 has both its skins, Test Grid first, and draws with it", g17 != null && Sk.SkinIds(g17).SequenceEqual(new[] { Sk.Grid, Sk.Paint }) && Sk.ChosenId(g17) == Sk.Grid,
                      g17 == null ? "no record" : $"skins {string.Join(", ", Sk.SkinIds(g17))}, chosen {Sk.ChosenId(g17) ?? "Default"}");
            run.Check("G22Gen3 has no skin", Sk.Item(Sk.G22) == null);
            if (g17 == null) yield break;

            // one G17Gen3 with the grid, a G22Gen3 beside it as the game draws it, a second G17Gen3 sharing the copies
            run.Stage("G17Gen3 with Test Grid, and G22Gen3 beside it", 180f);
            Sk.Where(out var at, out var fwd, out var right);
            GameObject a = null, b = null, g22 = null;
            yield return Sk.SpawnAt(run, Sk.G17, at - right * 0.14f, right, x => a = x);
            yield return Sk.SpawnAt(run, Sk.G22, at + right * 0.14f, right, x => g22 = x);
            run.Check("the G17Gen3's material G17Gen3 is Test Grid's copy", DrawsCopy(a, "G17Gen3", Sk.Grid, out var d), d);
            run.Check("its base map is the grid", Sk.Named(a, "G17Gen3").All(m => Sk.BaseMap(m) != null && Sk.BaseMap(m).name == Sk.GridTexture), d);
            var striker = Sk.Named(a, "FootlongStandard_Metal_Black");
            run.Check("its striker, a material with no base map, is tinted by Test Grid", striker.Count > 0 && striker.All(m => m.name.EndsWith("(" + Sk.Grid + ")") && Sk.Near(m.GetColor("_BaseColor"), Sk.Tint)),
                      Sk.Describe(striker) + " " + string.Join(", ", striker.Select(m => m.GetColor("_BaseColor").ToString())));
            run.Check("the G22Gen3 draws the game's own materials", DrawsGame(g22, out d), d);
            run.Check("the G22Gen3's material G17Gen3 has the game's base map", Sk.Named(g22, "G17Gen3").All(m => Sk.BaseMap(m) != null && Sk.BaseMap(m).name != Sk.GridTexture), d);
            yield return Sk.SpawnAt(run, Sk.G17, at - right * 0.14f + Vector3.up * 0.12f, right, x => b = x);
            run.Check("a second G17Gen3 draws with the same material copies, not new ones", CopyIds(a).Count > 0 && CopyIds(a).SetEquals(CopyIds(b)),
                      $"first [{string.Join(",", CopyIds(a))}], second [{string.Join(",", CopyIds(b))}]");
            yield return Sk.Picture(run, "g17_grid_above_g17_grid_and_g22_game", at, fwd);

            // the choice, on the Skins page as the player makes it
            var page = Sk.Page;
            var row = page?.Rows.FirstOrDefault(r => r.Label == Sk.ItemName(g17));
            run.Check("the Skins page has a row for G17Gen3", row != null, page == null ? "no page" : string.Join(", ", page.Rows.Select(r => r.Label)));
            if (row == null) yield break;
            run.Stage("Default puts the game's look back", 120f);
            bool set = false;
            yield return Choose(run, page, row, "Default", x => set = x);
            run.Check("the row is set to Default", set);
            yield return run.WaitGame(0.5f);
            run.Check("Default: the first G17Gen3 draws the game's own materials", DrawsGame(a, out d), d);
            run.Check("Default: the second G17Gen3 too", DrawsGame(b, out d), d);
            run.Check("Default is stored in TubeKit's config", Sk.Choice(g17)?.Value == "Default", Sk.Choice(g17)?.Value ?? "no entry");
            yield return Sk.Picture(run, "g17_default", at, fwd);

            run.Stage("Test Paint, then Test Grid again", 180f);
            int overlays = Sk.Counter("Overlays"), freed = Sk.Counter("Freed");
            yield return Choose(run, page, row, "Test Paint", x => set = x);
            run.Check("the row is set to Test Paint", set);
            yield return run.WaitGame(0.5f);
            run.Check("Test Paint: both G17Gen3s draw its copy", DrawsCopy(a, "G17Gen3", Sk.Paint, out d) && CopyIds(a).SetEquals(CopyIds(b)), d);
            run.Check("Test Paint: one overlay made for the one base map", Sk.Counter("Overlays") == overlays + 1, $"{overlays} -> {Sk.Counter("Overlays")}");
            run.Check("Test Paint: the striker is the game's again (Test Paint does not name it)", Sk.Named(a, "FootlongStandard_Metal_Black").All(m => Sk.OriginalOf(m) == null), Sk.Describe(Sk.Named(a, "FootlongStandard_Metal_Black")));
            yield return Sk.Picture(run, "g17_paint", at, fwd);
            yield return Choose(run, page, row, "Test Grid", x => set = x);
            run.Check("the row is set to Test Grid", set);
            yield return run.WaitGame(0.5f);
            run.Check("Test Grid again: both G17Gen3s draw its copy", DrawsCopy(a, "G17Gen3", Sk.Grid, out d) && DrawsCopy(b, "G17Gen3", Sk.Grid, out _), d);
            run.Check("what no item draws with any more was freed (Test Paint's copy and its overlay)", Sk.Counter("Freed") >= freed + 2, $"{freed} -> {Sk.Counter("Freed")}");
            Sk.Drop(a, b, g22);

            // a skin of two items, and tints
            run.Stage("a skin of two items, and a tint alone", 180f);
            Sk.Where(out at, out fwd, out right);
            GameObject m1 = null, m2 = null, f = null;
            yield return Sk.SpawnAt(run, Sk.M24A1, at + Vector3.up * 0.08f, right, x => m1 = x);
            yield return Sk.SpawnAt(run, Sk.M24A2, at - Vector3.up * 0.08f, right, x => m2 = x);
            run.Check("M24A1 draws Test Receiver on M24Receiver", DrawsCopy(m1, "M24Receiver", Sk.Receiver, out d), d);
            run.Check("M24A2 draws Test Receiver on M24Receiver", DrawsCopy(m2, "M24Receiver", Sk.Receiver, out d), d);
            var c1 = Sk.Named(m1, "M24Receiver").FirstOrDefault();
            var c2 = Sk.Named(m2, "M24Receiver").FirstOrDefault();
            // The two rifles draw with ONE material object of the game while both are loaded (measured: the same instance
            // ID on both), so they share one copy of it. Were they two objects, each would have a copy of its own.
            run.Check("one copy for each material object of the game", c1 != null && c2 != null && Sk.OriginalOf(c1) != null && Sk.OriginalOf(c2) != null
                                                                      && (c1 == c2) == (Sk.OriginalOf(c1) == Sk.OriginalOf(c2)),
                      $"{(c1 != null ? c1.GetInstanceID() : 0)} of {(Sk.OriginalOf(c1) != null ? Sk.OriginalOf(c1).GetInstanceID() : 0)}, {(c2 != null ? c2.GetInstanceID() : 0)} of {(Sk.OriginalOf(c2) != null ? Sk.OriginalOf(c2).GetInstanceID() : 0)}");
            yield return Sk.Picture(run, "m24a1_above_m24a2_receiver", at, fwd, 1.1f);
            Sk.Drop(m1, m2);
            yield return Sk.SpawnAt(run, Sk.M1911, at, right, x => f = x);
            var fm = Sk.Named(f, "Modern1911");
            run.Check("Modern1911's material is tinted by Test Frame Tint, its base map the game's", fm.Count > 0 && fm.All(m => m.name == "Modern1911 (" + Sk.Frame + ")" && Sk.Near(m.GetColor("_BaseColor"), Sk.FrameTint) && Sk.BaseMap(m) == Sk.BaseMap(Sk.OriginalOf(m))),
                      Sk.Describe(fm));
            yield return Sk.Picture(run, "modern1911_frame_tint", at, fwd);
            Sk.Drop(f);

            // a level change: what was made is freed, and a new G17Gen3 draws with the grid again
            int copiesMade = Sk.Counter("CopiesMade");
            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(Sk.IndoorRange, 360f);
            yield return run.WaitGame(1.5f);
            run.Stage("after the level change", 180f);
            run.Check("after the level change no material copy is kept", Sk.Counter("CopyCount") == 0, $"{Sk.Counter("CopyCount")} copies, {Sk.Counter("TextureCount")} textures");
            Sk.Where(out at, out fwd, out right);
            GameObject c = null;
            yield return Sk.SpawnAt(run, Sk.G17, at, right, x => c = x);
            run.Check("in the Indoor Range a new G17Gen3 draws with Test Grid", DrawsCopy(c, "G17Gen3", Sk.Grid, out d), d);
            run.Check("its copies were made again", Sk.Counter("CopiesMade") > copiesMade, $"{copiesMade} -> {Sk.Counter("CopiesMade")}");
            yield return Sk.Picture(run, "g17_grid_in_the_indoor_range", at, fwd);
            Sk.Drop(c);
            Sk.ResetChoices();
        }

        // ---------------------------------------------------------------------------------------------- skins-overlay
        public static IEnumerator Overlay(SelfTestRun run)
        {
            run.Stage("the package", 60f);
            yield return run.WaitGame(1f);
            if (!Package(run, new[] { Sk.Grid, Sk.Paint, Sk.Receiver, Sk.Frame })) yield break;
            var g17 = Sk.Item(Sk.G17);
            if (!run.Check("G17Gen3 has its skins", g17 != null)) yield break;
            Sk.Store(g17, Sk.Paint);
            yield return run.WaitGame(0.5f);
            run.Stage("Test Paint laid over the game's base map", 180f);
            Sk.Where(out var at, out var fwd, out var right);
            GameObject g = null;
            yield return Sk.SpawnAt(run, Sk.G17, at, right, x => g = x);
            var copy = Sk.Named(g, "G17Gen3").FirstOrDefault(m => Sk.OriginalOf(m) != null);
            var game = Sk.BaseMap(Sk.OriginalOf(copy));
            var made = Sk.BaseMap(copy) as Texture2D;
            if (!run.Check("the G17Gen3 draws Test Paint's copy, with a base map of its own", copy != null && game != null && made != null && made != game, Sk.Describe(Sk.Mats(g)))) yield break;
            bool srgb = GraphicsFormatSrgb(game);
            run.Check("the overlay has the game texture's size, mip maps, and color space, and is not kept readable",
                      made.width == game.width && made.height == game.height && made.mipmapCount > 1 && GraphicsFormatSrgb(made) == srgb && !made.isReadable,
                      $"game {game.width}x{game.height} {game.graphicsFormat}, made {made.width}x{made.height} {made.graphicsFormat} mips {made.mipmapCount} readable {made.isReadable}");
            int w = game.width, h = game.height;
            var under = Sk.Pixels(game, w, h, srgb);
            var over = Sk.Pixels(made, w, h, srgb);
            // a grid of points in each part of the paint, away from its edges (tests\skins\make_package.py)
            Sample(run, "where the overlay is clear, the game's colors", under, over, w, h, 0.02f, 0.38f, 0.02f, 0.98f, (u, o) => Sk.Near(u, o, 8));
            Sample(run, "where it is solid in its top half, its own color", under, over, w, h, 0.55f, 0.98f, 0.55f, 0.98f, (u, o) => Sk.Near(o, Sk.PaintTop, 8));
            Sample(run, "where it is solid in its bottom half, its own color", under, over, w, h, 0.55f, 0.98f, 0.02f, 0.45f, (u, o) => Sk.Near(o, Sk.PaintBottom, 8));
            Sample(run, "everywhere, the game's alpha", under, over, w, h, 0.02f, 0.98f, 0.02f, 0.98f, (u, o) => System.Math.Abs(u.a - o.a) <= 3);
            yield return Sk.Picture(run, "g17_paint_overlay", at, fwd, 0.45f);
            Sk.Drop(g);
            Sk.ResetChoices();
        }

        static bool GraphicsFormatSrgb(Texture t) => UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat);

        /// <summary>at least 90 % of a 16 x 16 grid of points in the part (u and v from 0 to 1) pass the rule</summary>
        static void Sample(SelfTestRun run, string what, Color32[] under, Color32[] over, int w, int h, float u0, float u1, float v0, float v1, Func<Color32, Color32, bool> rule)
        {
            int n = 0, ok = 0;
            var bad = new List<string>();
            for (int i = 0; i < 16; i++)
                for (int j = 0; j < 16; j++)
                {
                    int x = Mathf.Clamp((int)((u0 + (u1 - u0) * (i + 0.5f) / 16f) * w), 0, w - 1);
                    int y = Mathf.Clamp((int)((v0 + (v1 - v0) * (j + 0.5f) / 16f) * h), 0, h - 1);
                    var u = under[y * w + x];
                    var o = over[y * w + x];
                    n++;
                    if (rule(u, o)) ok++;
                    else if (bad.Count < 4) bad.Add($"({x},{y}) game {u} made {o}");
                }
            run.Check("the overlay: " + what, ok >= n * 0.9f, $"{ok} of {n} points; {string.Join("; ", bad)}");
        }

        /// <summary>a choice on the Skins page as the player makes it on the wrist, and the menu closed again (the pictures)</summary>
        static IEnumerator Choose(SelfTestRun run, SettingsPage page, SettingsRow row, string shown, Action<bool> done)
        {
            yield return run.OpenWristSettings(page);
            bool ok = run.SetWristSetting(row, shown);
            run.CloseWristMenu();
            yield return run.WaitGame(0.2f);
            done(ok);
        }

        // ---------------------------------------------------------------------------------------------- skins-page
        public static IEnumerator PageSuite(SelfTestRun run)
        {
            run.Stage("the Skins page", 120f);
            yield return run.WaitGame(1f);
            if (!Package(run, new[] { Sk.Grid, Sk.Paint, Sk.Receiver, Sk.Frame })) yield break;
            Sk.ResetChoices();
            var page = Sk.Page;
            if (!run.Check("TubeKit made its Skins page", page != null)) yield break;
            run.Check("the page's title is Skins", page.Title == "Skins", page.Title);
            var items = new[] { Sk.G17, Sk.M24A1, Sk.M24A2, Sk.M1911 }.Select(Sk.Item).ToList();
            var names = items.Select(Sk.ItemName).ToList();
            run.Check("one row for each of the four items that have a skin, named as the VendO names them, in name order",
                      page.Rows.Select(r => r.Label).SequenceEqual(names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)), string.Join(", ", page.Rows.Select(r => r.Label)));
            run.Check("the page is on the wrist only", page.OnWristMenu && !page.OnConfiguR, $"on the wrist {page.OnWristMenu}, on ConfiguR {page.OnConfiguR}");
            yield return run.OpenWristSettings(page);
            run.Check("it is on the wrist menu, not in a ConfiguR app", page.ShownOnWrist >= 1 && page.ShownIn == 0, $"on {page.ShownOnWrist} wrist menu(s), in {page.ShownIn} ConfiguR app(s)");
            var expect = new Dictionary<string, string> { { Sk.G17, "Test Grid" }, { Sk.M24A1, "Test Receiver" }, { Sk.M24A2, "Test Receiver" }, { Sk.M1911, "Test Frame Tint" } };
            foreach (var kv in expect)
            {
                var row = page.Rows.FirstOrDefault(r => r.Label == Sk.ItemName(Sk.Item(kv.Key)));
                run.Check(kv.Key + "'s row shows its first skin, " + kv.Value, row != null && run.WristSettingShown(row) == kv.Value, row != null ? run.WristSettingShown(row) ?? "not shown" : "no row");
            }
            var g17row = page.Rows.FirstOrDefault(r => r.Label == Sk.ItemName(Sk.Item(Sk.G17)));
            if (g17row == null) yield break;
            foreach (var (shown, stored) in new[] { ("Default", "Default"), ("Test Paint", SkinsTestMod.Mod.Guid + "/" + Sk.Paint), ("Test Grid", SkinsTestMod.Mod.Guid + "/" + Sk.Grid) })
            {
                run.Check("G17Gen3's row is set to " + shown, run.SetWristSetting(g17row, shown));
                yield return run.WaitGame(0.3f);
                var si = Sk.Item(Sk.G17);
                run.Check("it shows " + shown + ", and TubeKit's config holds " + stored, run.WristSettingShown(g17row) == shown && Sk.Choice(si)?.Value == stored,
                          $"shown {run.WristSettingShown(g17row)}, stored {Sk.Choice(si)?.Value}, chosen {Sk.ChosenId(si) ?? "Default"}");
            }
            yield return run.WaitGame(0.5f);
            yield return run.OpenWristSettings(page);
            yield return run.WristMenuPicture("skins_page_on_the_wrist");
            run.CloseWristMenu();
            Sk.ResetChoices();
        }

        // ---------------------------------------------------------------------------------------------- skins-mistakes
        public static IEnumerator Mistakes(SelfTestRun run)
        {
            run.Stage("the package's mistakes", 120f);
            yield return run.WaitGame(1f);
            var pkg = SkinsTestMod.Package;
            if (!run.Check("the package of mistakes was read", pkg != null && pkg.Status.IsAvailable, pkg?.Status.ToString() ?? "no package")) yield break;
            run.Check("the skin with a missing file is skipped with its reason, and the five others are read",
                      pkg.SkippedSkins.TryGetValue("MissingFile", out var why) && why == "materials[0].base: the file tex/none.f45t is missing."
                      && pkg.Skins.Select(s => s.Id).SequenceEqual(new[] { "NoSuchItem", "NoSuchMaterial", "OtherShader", "StillLoads", "TintOnlyNoBase" }),
                      $"skipped {string.Join("; ", pkg.SkippedSkins.Select(kv => kv.Key + ": " + kv.Value))}; read {string.Join(", ", pkg.Skins.Select(s => s.Id))}");
            PackageSkin S(string id) => pkg.Skins.First(s => s.Id == id);
            run.Check("the item that is not in the game: left out with its reason",
                      S("NoSuchItem").LeftOut.TryGetValue("NotAGameItem_TubeKitTest", out why) && why == "the game has no item NotAGameItem_TubeKitTest. Name a game item's ID, such as G17Gen3", why ?? "not left out");

            run.Stage("Modern1911: a material it does not have, then the right skin", 180f);
            Sk.Where(out var at, out var fwd, out var right);
            GameObject f = null;
            yield return Sk.SpawnAt(run, Sk.M1911, at, right, x => f = x);
            run.Check("NoSuchMaterial is left out on Modern1911, its reason naming the item's materials",
                      S("NoSuchMaterial").LeftOut.TryGetValue("Modern1911", out why) && why.StartsWith("Modern1911 has no material NotAMaterial_TubeKitTest. Its materials: ") && why.Contains("Modern1911_EmissiveSights"), why ?? "not left out");
            run.Check("Modern1911 draws with StillLoads, the next skin", DrawsCopy(f, "Modern1911", "StillLoads", out var d), d);
            var si = Sk.Item(Sk.M1911);
            Sk.Store(si, "TintOnlyNoBase");
            yield return run.WaitGame(0.5f);
            run.Check("TintOnlyNoBase, chosen, is left out: a map on a material with no base map",
                      S("TintOnlyNoBase").LeftOut.TryGetValue("Modern1911", out why) && why == "the material Modern1911_EmissiveSights of Modern1911 has no base map, so a skin can only tint it. Give it only a color", why ?? "not left out");
            run.Check("and Modern1911 is back on StillLoads", DrawsCopy(f, "Modern1911", "StillLoads", out d) && Sk.ChosenId(si) == "StillLoads", d + ", chosen " + Sk.ChosenId(si));
            Sk.Drop(f);

            run.Stage("Reflex_MicroT2: a lens on another shader", 120f);
            GameObject t2 = null;
            yield return Sk.SpawnAt(run, Sk.MicroT2, at, right, x => t2 = x);
            run.Check("OtherShader is left out: its material is on another shader",
                      S("OtherShader").LeftOut.TryGetValue(Sk.MicroT2, out why) && why.StartsWith("the material A_T2_Sight_Lens of Reflex_MicroT2 is on the shader ") && why.EndsWith("so a skin cannot change its maps"), why ?? "not left out");
            run.Check("the sight draws the game's own materials", DrawsGame(t2, out d), d);
            Sk.Drop(t2);
            Sk.ResetChoices();
        }

        // ---------------------------------------------------------------------------------------------- skins-control
        public static IEnumerator Control(SelfTestRun run)
        {
            run.Stage("no skin mod", 180f);
            yield return run.WaitGame(1f);
            run.Check("this mod read no package", SkinsTestMod.Package == null);
            run.Check("TubeKit's skins are available, with nothing to do", ItemFeatures.Skins.IsAvailable && Sk.ByDefCount == 0, ItemFeatures.Skins + ", items with a skin " + Sk.ByDefCount);
            run.Check("no Skins page", Sk.Page == null);
            System.Reflection.MethodBase setup = AccessTools.Method(typeof(Footlong.Items), "SetupSpawnedItem");
            var info = setup != null ? Harmony.GetPatchInfo(setup) : null;
            run.Check("no patch on the game's spawn", setup != null && (info == null || info.Owners.All(o => !o.Contains("Items.Skins"))), info == null ? "no patches" : string.Join(", ", info.Owners));
            var tk = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(TubeKitInfo.Guid, out var pi) ? pi.Instance as BepInEx.BaseUnityPlugin : null;
            run.Check("TubeKit's config has no skin choice", tk != null && !tk.Config.Keys.Any(k => k.Section == "Skins"), tk == null ? "TubeKit's plugin not found" : string.Join(", ", tk.Config.Keys.Where(k => k.Section == "Skins").Select(k => k.Key)));
            Sk.Where(out var at, out var fwd, out var right);
            GameObject g = null;
            yield return Sk.SpawnAt(run, Sk.G17, at, right, x => g = x);
            run.Check("a G17Gen3 draws the game's own materials", DrawsGame(g, out var d), d);
            yield return Sk.Picture(run, "g17_control", at, fwd);
            Sk.Drop(g);
        }
    }
}
