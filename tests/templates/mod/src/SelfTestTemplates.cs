// Suite "templates": the package of the three new kinds is read with nothing skipped, the Items module's features for
// them are available, and each item is listed in the VendO with its type, spawns through the VendO's own item spawner,
// is built by mod.Items.Build, and has its picture taken at rest. Clear Everything then removes what was made, the mod
// magazine among it. Every check names the item's ID. This file is left out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class ItemsSuite
    {
        static readonly string[] Ids = { "TestRound9Hot", "TestMag33", "TestPistol", "TestRifle" };

        static readonly Dictionary<string, (ItemKind kind, string template, ItemSpawnerDef.ItemType type)> Want =
            new Dictionary<string, (ItemKind, string, ItemSpawnerDef.ItemType)>
            {
                ["TestRound9Hot"] = (ItemKind.Round, "Round_9x19mm_FMJ_115gr", ItemSpawnerDef.ItemType.Round),
                ["TestMag33"] = (ItemKind.Magazine, "GPistol_9mm_17rd_Magazine", ItemSpawnerDef.ItemType.RoundContainer),
                ["TestPistol"] = (ItemKind.FirearmFromTemplate, "G17Gen3", ItemSpawnerDef.ItemType.Firearm),
                ["TestRifle"] = (ItemKind.FirearmFromTemplate, "M4A1", ItemSpawnerDef.ItemType.Firearm),
            };

        public static IEnumerator Run(SelfTestRun run)
        {
            var pkg = Kit.Plugin.Package;
            run.Stage("the package", 30f);
            run.Check("TubeKit's items work on this game build", TubeFeatures.Items.IsAvailable, TubeFeatures.Items.ToString());
            foreach (var name in new[] { "Items.Rounds", "Items.Magazines", "Items.Firearms" })
            {
                var f = Kit.Feature(name);
                run.Check("the feature " + name + " is available", f != null && f.IsAvailable, f != null ? f.ToString() : "this TubeKit has no such feature");
            }
            var got = pkg.Items.Select(i => i.Id).ToArray();
            run.Check("the package was read: format 2, the four items, nothing skipped",
                      pkg.Status.IsAvailable && pkg.FormatVersion == 2 && got.SequenceEqual(Ids) && pkg.Skipped.Count == 0,
                      $"{pkg.Status}; format {pkg.FormatVersion}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            foreach (var id in Ids)
            {
                var it = pkg.Item(id);
                var w = Want[id];
                run.Check(id + ": its kind and template", it != null && it.Kind == w.kind && Template(it) == w.template,
                          it == null ? "not in the package" : $"{it.Kind}, template {Template(it)}");
            }

            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            var made = new List<GameObject>();
            GameObject modMag = null;
            for (int n = 0; n < Ids.Length; n++)
            {
                string id = Ids[n];
                var it = pkg.Item(id);
                if (it == null) continue;
                run.Stage(id, 120f);
                var w = Want[id];

                // listed in the VendO with its type
                var def = Kit.Def(it.ContentId);
                ItemSpawnerDef sp = null;
                bool listed = false;
                try
                {
                    listed = def != null && ItemDb.GetAllItems().Contains(def);
                    if (def != null) def.TryGetProperty(out sp);
                }
                catch (System.Exception e) { run.Log(id + ": reading the item database: " + e.Message); }
                run.Check(id + ": listed in the VendO as a " + w.type, listed && sp != null && sp.Type == w.type && !sp.IsHidden,
                          def == null ? "the content ID does not resolve" : $"in the item database {listed}, type {(sp != null ? sp.Type.ToString() : "none")}, hidden {(sp != null && sp.IsHidden)}");

                // spawned through the VendO's own item spawner
                GameObject fromVendo = null;
                yield return Kit.SpawnFromVendo(run, it.ContentId, g => fromVendo = g);
                run.Check(id + ": spawned through the VendO's own item spawner", fromVendo != null && fromVendo.activeInHierarchy, fromVendo != null ? fromVendo.name : "nothing came");
                if (fromVendo != null) made.Add(fromVendo);

                // built by the mod's code, held still, and drawn at rest
                var at = place.Front(0.8f, -0.45f + 0.3f * n, -0.2f);
                GameObject built = null;
                try { built = Build(it, at, place.Facing); }
                catch (System.Exception e) { run.Log(id + ": mod.Items.Build threw " + e.GetType().Name + ": " + e.Message); }
                run.Check(id + ": built by mod.Items.Build", built != null && built.activeInHierarchy, built != null ? built.name : "null (the reason is in the log)");
                if (built != null)
                {
                    made.Add(built);
                    run.Arms.Steady(built);
                    if (w.kind == ItemKind.Magazine) modMag = built;
                    yield return run.WaitGame(0.5f);
                    yield return Kit.Picture(run, id + "_rest", built);
                }
                else if (fromVendo != null)
                {
                    if (w.kind == ItemKind.Magazine) modMag = fromVendo;
                    yield return run.WaitGame(0.5f);
                    yield return Kit.Picture(run, id + "_rest", fromVendo);
                }
            }

            run.Stage("Clear Everything", 30f);
            run.ClearEverything();
            yield return run.WaitGame(1f);
            run.Check("TestMag33: Clear Everything removes the mod magazine", modMag == null, modMag != null ? modMag.name + " is still there" : "removed");
            int left = made.Count(g => g != null);
            run.Check("Clear Everything removes every item made", left == 0, left + " left of " + made.Count);
        }

        static string Template(PackageItem it) => it.TemplateId;

        static GameObject Build(PackageItem it, Vector3 pos, Quaternion rot) => Kit.Mod.Items.Build(it, pos, rot)?.Root;
    }
}
