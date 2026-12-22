// Suite "own": a caliber and a magazine fit of the mod's own (the package items\own, with its definitions list), as the
// prototype's "both" suite proved them. Refusals both ways by caliber and by fit, the matching pairs accepted, the item
// database and the VendO's related items, 17 + 1 shots with the control's velocity and hold-open, and all of it again
// after a level reload. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class OwnSuite
    {
        static readonly string[] Ids = { "OwnRound", "OwnMag", "OwnPistol" };

        public static IEnumerator Run(SelfTestRun run)
        {
            var pkg = Kit.Plugin.Own;
            run.Stage("the package", 30f);
            var got = pkg.Items.Select(i => i.Id).ToArray();
            run.Check("the own package was read: the definitions and the three items, nothing skipped",
                      pkg.Status.IsAvailable && pkg.FormatVersion == 2 && got.SequenceEqual(Ids) && pkg.Skipped.Count == 0,
                      $"{pkg.Status}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            if (!got.SequenceEqual(Ids)) yield break;

            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            Links(run, "");
            yield return Refusals(run, place);

            ShotReport control = null, own = null;
            yield return PistolSuite.Shoot(run, place, "control: G17Gen3 (17 + 1)", Kit.G17, Kit.G17Mag, Kit.Round9, 17, true, 20, x => control = x);
            run.Check("control: G17Gen3 fires 18 shots and holds open", control != null && control.ShotsFired == 18 && control.BoltHeldOpen, control?.ToString() ?? "no report");
            yield return PistolSuite.Shoot(run, place, "OwnPistol with OwnMag and OwnRound", "OwnPistol", "OwnMag", "OwnRound", 17, true, 20, x => own = x, "OwnPistol");
            Kit.Compare(run, "OwnPistol with OwnMag and OwnRound", control, own, 1f, 18);

            run.Stage("Clear Everything and a level reload", 900f);
            run.ClearEverything();
            yield return run.WaitGame(1f);
            yield return Kit.Reload(run);
            place = Place.Now();
            Links(run, " after the reload");
            yield return Refusals(run, place, " after the reload");
            yield return PistolSuite.Shoot(run, place, "OwnPistol with OwnMag and OwnRound after the reload", "OwnPistol", "OwnMag", "OwnRound", 17, true, 20, x => own = x);
            Kit.Compare(run, "OwnPistol with OwnMag and OwnRound after the reload", control, own, 1f, 18);
        }

        static bool Has<T>(IEnumerable<T> xs, ItemDef d) where T : ItemDefProperty => d != null && xs != null && xs.Any(x => x != null && x.Item == d);

        /// <summary>the item database in both directions, and the VendO's related items</summary>
        static void Links(SelfTestRun run, string after)
        {
            var round = Kit.Def("OwnRound");
            var mag = Kit.Def("OwnMag");
            var gun = Kit.Def("OwnPistol");
            var game9 = Kit.Def(Kit.Round9);
            var gameMag = Kit.Def(Kit.G17Mag);
            if (!run.Check("own" + after + ": the three items resolve by their content IDs", round != null && mag != null && gun != null && game9 != null && gameMag != null,
                           $"round {round != null}, magazine {mag != null}, pistol {gun != null}")) return;
            try
            {
                var cal = round.GetProperty<ItemRoundDef>().ParentType;
                var fit = mag.GetProperty<ItemRoundContainerDef>().Type;
                var gameCal = game9.GetProperty<ItemRoundDef>().ParentType;
                var gameFit = gameMag.GetProperty<ItemRoundContainerDef>().Type;
                string prefix = "extref://" + Kit.Mod.ContentModule + "/";
                run.Check("own" + after + ": the round's caliber and the magazine's fit are the mod's own",
                          cal != null && fit != null && cal != gameCal && fit != gameFit && cal.RefId.RefId.StartsWith(prefix) && fit.RefId.RefId.StartsWith(prefix),
                          $"caliber {cal?.RefId.RefId}, fit {fit?.RefId.RefId}");
                run.Check("own" + after + ": the caliber lists the round, the magazine, and the pistol",
                          Has(ItemDb.GetRoundTypeRounds(cal), round) && Has(ItemDb.GetRoundTypeContainers(cal), mag) && Has(ItemDb.GetRoundTypeFirearms(cal), gun),
                          $"round {Has(ItemDb.GetRoundTypeRounds(cal), round)}, magazine {Has(ItemDb.GetRoundTypeContainers(cal), mag)}, pistol {Has(ItemDb.GetRoundTypeFirearms(cal), gun)}");
                run.Check("own" + after + ": the fit lists the magazine and the pistol",
                          Has(ItemDb.GetRoundContainerTypeContainers(fit), mag) && Has(ItemDb.GetContainerTypeFirearms(fit), gun), "");
                bool apart = !Has(ItemDb.GetRoundTypeRounds(gameCal), round) && !Has(ItemDb.GetRoundTypeContainers(gameCal), mag) && !Has(ItemDb.GetRoundTypeFirearms(gameCal), gun)
                             && !Has(ItemDb.GetRoundContainerTypeContainers(gameFit), mag) && !Has(ItemDb.GetContainerTypeFirearms(gameFit), gun);
                run.Check("own" + after + ": nothing of them is listed under 9x19 or the G-pistol fit", apart, apart ? "apart" : "listed under the game's");
                var gunRel = Footlong.VendOS.Extensions.GetAllRelatedItems(gun, gun.GetProperty<ItemSpawnerDef>());
                var magRel = Footlong.VendOS.Extensions.GetAllRelatedItems(mag, mag.GetProperty<ItemSpawnerDef>());
                run.Check("own" + after + ": OwnPistol's related items in the VendO hold OwnMag and OwnRound", gunRel.Contains(mag) && gunRel.Contains(round),
                          string.Join(", ", gunRel.Where(x => x != null).Select(x => x.RefId.RefId)));
                run.Check("own" + after + ": OwnMag's related items in the VendO hold OwnPistol", magRel.Contains(gun),
                          string.Join(", ", magRel.Where(x => x != null).Select(x => x.RefId.RefId)));
            }
            catch (Exception e) { run.Check("own" + after + ": the item database read", false, e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>refusals both ways by caliber and by fit, and the matching pairs accepted</summary>
        static IEnumerator Refusals(SelfTestRun run, Place place, string after = "")
        {
            run.Stage("refusals" + after, 300f);
            GameObject gg = null, gm = null, og = null, om = null;
            yield return Kit.Spawn(run, Kit.G17, place.Front(0.9f, -0.35f), place.Facing, g => gg = g);
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.7f, -0.35f, -0.4f), place.Facing, m => gm = m);
            yield return Kit.Spawn(run, "OwnPistol", place.Front(0.9f, 0.35f), place.Facing, g => og = g);
            yield return Kit.Spawn(run, "OwnMag", place.Front(0.7f, 0.35f, -0.4f), place.Facing, m => om = m);
            if (!run.Check("refusals" + after + ": the game's gun and magazine and the own ones spawned", gg != null && gm != null && og != null && om != null))
            {
                Kit.Remove(gg, gm, og, om);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            var arms = run.Arms;
            var r9 = new RoundData(Kit.Def(Kit.Round9));
            var ro = new RoundData(Kit.Def("OwnRound"));
            Chamber Ch(GameObject g) => g.GetComponent<FirearmBase>().GetBarrel(0).chamber;
            MagazineWell Well(GameObject g) => g.GetComponent<FirearmBase>().GetMagazineWell(0);
            Magazine M(GameObject g) => g.GetComponent<Magazine>();
            try
            {
                run.Check("caliber" + after + ": the game's 9x19 is refused by OwnMag and OwnPistol's chamber",
                          arms.Fill(om, Kit.Round9, 1) == 0 && !Ch(og).CanLoadRound(r9), $"OwnMag takes {M(om).RoundCount()}, chamber takes {Ch(og).CanLoadRound(r9)}");
                run.Check("caliber" + after + ": OwnRound is refused by the game's magazine and chamber",
                          arms.Fill(gm, Kit.Id("OwnRound"), 1) == 0 && !Ch(gg).CanLoadRound(ro), $"magazine takes {M(gm).RoundCount()}, chamber takes {Ch(gg).CanLoadRound(ro)}");
                run.Check("caliber" + after + ": OwnRound fills OwnMag and fits OwnPistol's chamber",
                          arms.Fill(om, Kit.Id("OwnRound"), -1) > 0 && Ch(og).CanLoadRound(ro), $"OwnMag holds {M(om).RoundCount()}, chamber takes {Ch(og).CanLoadRound(ro)}");
                run.Check("fit" + after + ": OwnPistol's well refuses the game's magazine and takes OwnMag",
                          !Well(og).CompatibleType(M(gm).ContainerType) && Well(og).CompatibleType(M(om).ContainerType), "");
                run.Check("fit" + after + ": the game's well refuses OwnMag", !Well(gg).CompatibleType(M(om).ContainerType), "");
            }
            catch (Exception e) { run.Check("refusals" + after + ": read", false, e.GetType().Name + ": " + e.Message); }
            bool in1 = true, in2 = true, in3 = false;
            yield return arms.Insert(og, gm, x => in1 = x);
            yield return arms.Insert(gg, om, x => in2 = x);
            run.Check("fit" + after + ": a seat is refused both ways", !in1 && !in2, $"game magazine into OwnPistol {in1}, OwnMag into the game's gun {in2}");
            yield return arms.Insert(og, om, x => in3 = x);
            run.Check("fit" + after + ": OwnMag seats and locks in OwnPistol", in3);
            Kit.Remove(gg, gm, og, om);
            yield return run.WaitGame(0.3f);
        }
    }
}
