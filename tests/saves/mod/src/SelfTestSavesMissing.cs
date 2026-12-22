// Suite "saves-missing": the restart of a save made by templates-player (tests\templates\mod) with TubeKit but without
// the mod whose items it holds (stage 4 of mod items in saves). Started with --saves of that
// run's data folder and --config tests\templates\mod\config (the switch on from the start), this mod and TubeKit only:
//   the Hub's own start loaded the player with the mod's items left out and everything else as saved (the G17 in the
//   left hand without its mod magazine, the game magazine the mod pistol held in the right, the belt's game magazine
//   without its mod rounds), and the items left out are named in the log
//   the next write of the profile is preceded by a backup that holds the game's files and TubeKit's
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitSavesTest
{
    internal static class MissingSuite
    {
        const string Templates = "extref://tubekit.test.templates/";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static readonly Assembly Kit = typeof(TubeMod).Assembly;

        static Type T(string n) => Kit.GetType("TubeKit.Backend." + n);
        static object Field(string type, string name) => T(type)?.GetField(name, Any)?.GetValue(null);
        static int Count(string type, string name) => Field(type, name) is int n ? n : -1;

        static string Id(GameObject g)
        {
            try { return g != null ? g.GetComponent<SerializableObjectRoot>()?.ItemDef.RefId : null; } catch (Exception) { return null; }
        }

        static string Short(string id) => id == null ? "(no item)" : id.Substring(id.LastIndexOf('/') + 1);

        static GameObject MainOf(Component c)
        {
            if (c == null) return null;
            var go = c.gameObject;
            if (go.GetComponent<SerializableObjectRoot>() != null) return go;
            var comp = go.GetComponent<CompoundRigidbody>();
            if (comp != null && comp.childBodies != null)
            {
                var bodies = comp.childBodies.Where(b => b != null).Select(b => b.gameObject).ToList();
                return bodies.FirstOrDefault(b => b.GetComponent<FirearmBase>() != null) ?? bodies.FirstOrDefault(b => b.GetComponent<SerializableObjectRoot>() != null) ?? go;
            }
            var root = go.GetComponent<Interactable>()?.Root;
            return root != null && root.gameObject != go ? MainOf(root) : go;
        }

        static string What(GameObject g)
        {
            if (g == null) return "nothing";
            string id = Short(Id(g));
            var mag = g.GetComponent<Magazine>();
            if (mag != null)
            {
                var rs = mag.GetLoadedRounds() ?? new RoundData[0];
                return id + " (" + (rs.Length == 0 ? "no rounds" : string.Join(", ", rs.GroupBy(r => r?.def != null ? Short(r.def.RefId.RefId) : "a null round").OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + " x" + x.Count()))) + ")";
            }
            var gun = g.GetComponent<FirearmBase>();
            if (gun != null)
            {
                MagazineWell w = null;
                try { w = gun.GetMagazineWell(0); } catch (Exception) { }
                return id + " with " + (w != null && w.CurrentMagazine != null ? What(w.CurrentMagazine.gameObject) : "no magazine");
            }
            return id;
        }

        static List<string> Possessions()
        {
            var lines = new List<string>();
            var p = Singleton<Player>.I;
            if (p == null) return lines;
            foreach (var (name, hand) in new[] { ("left hand", p.LeftInteractionHand), ("right hand", p.RightInteractionHand) })
                if (hand != null && hand.HoldingInteractable != null) lines.Add(name + ": " + What(MainOf(hand.HoldingInteractable)));
            try
            {
                foreach (var q in p.pockets.AllPockets())
                    if (q != null && !q.virtualPocket && q.Occupied) lines.Add("pocket " + q.tag + ": " + What(MainOf(q.GetMainStored())));
            }
            catch (Exception) { }
            foreach (var slot in p.wearableSlots.NonCosmeticSlots())
            {
                if (slot == null || !slot.Occupied) continue;
                var worn = slot.Storage.GetObjectToSerialize();
                if (worn == null) continue;
                foreach (var q in worn.GetComponentsInChildren<Pocket>(true))
                    if (q != null && !q.virtualPocket && q.Occupied) lines.Add($"worn {slot.slot} {q.name}: " + What(MainOf(q.GetMainStored())));
            }
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = SavesSuite.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one", why == null, why ?? RecompPaths.PersistentDataPath);
            if (why != null) yield break;
            bool on = T("SaveSwitch")?.GetProperty("VaultOn", Any)?.GetValue(null) is bool b && b;
            bool profiles = Field("SaveProfiles", "Status") is Feature f && f.IsAvailable;
            if (!run.Check("the switch was on from the start, and the player's part is on", on && profiles, $"switch {on}, player's part {profiles}")) yield break;
            string expected = Path.Combine(RecompPaths.PersistentDataPath, "TubeKitTests", "player_expected.json");
            if (!run.Check("the save folder is from templates-player", File.Exists(expected), expected)) yield break;
            bool absent = !TubeMod.All.Any(m => m != null && m.ContentModule == "tubekit.test.templates");
            if (!run.Check("the templates test mod is not installed", absent)) yield break;
            yield return run.WaitGame(2f);

            run.Stage("the Hub's own start without the mod", 120f);
            var have = Possessions();
            run.Log("saves-missing: the player has " + string.Join(" | ", have));
            var unknown = Field("SaveGuards", "LastUnknown") as List<string> ?? new List<string>();
            // by design: everything else loads, the missing mod's items are left out (the G17's mod magazine),
            // and a mod round whose mod is missing comes as its base round (the belt's game magazine of the mod's rounds
            // holds ten base rounds), from TubeKit's record of each mod round's base, kept while the mod ran
            const string BaseMag = "GPistol_9mm_17rd_Magazine (Round_9x19mm_FMJ_115gr x10)";
            run.Check("without the mod: the player's start put the game's items back as saved, the mod rounds as base rounds",
                      have.Any(l => l == "left hand: G17Gen3 with no magazine") && have.Any(l => l == "right hand: " + BaseMag) &&
                      have.Any(l => l.StartsWith("worn ") && l.EndsWith(": " + BaseMag)),
                      string.Join(" | ", have) + $" (desktop hands made ready {DesktopHands.Prepared} time(s))");
            run.Check("without the mod: no item or round of the mod and no empty round, and the items left out are named",
                      !have.Any(l => l.Contains("Test") || l.Contains("a null round")) && Count("SaveGuards", "Guarded") >= 1 && unknown.Any(x => x.StartsWith(Templates, StringComparison.Ordinal)) &&
                      Count("SaveGuards", "RoundsReplaced") >= 10,
                      $"guarded {Count("SaveGuards", "Guarded")}, last left out {string.Join(", ", unknown.Take(6))}, base rounds {Count("SaveGuards", "RoundsReplaced")}");

            run.Stage("the next write", 60f);
            string error = null;
            try
            {
                typeof(HubPlayerStateSaver).GetMethod("SaveHubPlayerState", Any).Invoke(null, null);
                SaveManager.CurrentProfile.Save(true);
            }
            catch (Exception e) { error = (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message; }
            var made = Field("SaveBackups", "Made") as List<string> ?? new List<string>();
            string rel = Path.Combine("TubeKit", "Saves", "SaveData", "Profile" + SaveManager.CurrentProfileIndex, "footlong.base", "PlayerHubState.tubekit.json.gz");
            string with = made.FirstOrDefault(m => File.Exists(Path.Combine(m, rel)));
            run.Check("the next write is preceded by a backup that holds the game's files and TubeKit's", error == null && with != null,
                      error ?? with ?? (made.Count == 0 ? "no backup made" : "no " + rel + " in " + string.Join(", ", made)));
        }
    }
}
