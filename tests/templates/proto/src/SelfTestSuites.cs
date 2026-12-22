// The prototype's suites, one per question, run one at a time:
//   dump      facts about the real templates and the item database (dump_*.json, never committed)
//   gun       G17Gen3: the game's own against copies A (no change), B (new look), C (parts moved), D (drawn travel), E (mass, one box)
//   round     a new 9x19 load: the template's values, then a heavier, slower projectile
//   magazine  GPistol_9mm_17rd_Magazine copied unchanged, and with 33 rounds
//   rifle     M4A1 and its copy, semi and automatic
//   caliber   a caliber of the mod's own (SelfTestOwn.cs); fit: a magazine fit of its own; both: the two together
//   saves     what the game's save writes and loads back with mod items (SelfTestSaves.cs)
// Every suite loads the Indoor Range first and writes <suite>_results.json beside the self-test's own results.
// Developer build only.
using System;
using System.Collections;
using System.Linq;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
{
    public partial class TemplateProto
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("dump", DumpSuite.Run, new SelfTestOptions { TimeLimitSeconds = 2700f });
            Mod.SelfTest.Suite("gun", GunSuite.Run, new SelfTestOptions { TimeLimitSeconds = 3000f });
            Mod.SelfTest.Suite("round", RoundSuite.Run, new SelfTestOptions { TimeLimitSeconds = 2400f });
            Mod.SelfTest.Suite("magazine", MagazineSuite.Run, new SelfTestOptions { TimeLimitSeconds = 2400f });
            Mod.SelfTest.Suite("rifle", RifleSuite.Run, new SelfTestOptions { TimeLimitSeconds = 2400f });
            Mod.SelfTest.Suite("caliber", OwnSuite.Caliber, new SelfTestOptions { TimeLimitSeconds = 3000f });
            Mod.SelfTest.Suite("fit", OwnSuite.Fit, new SelfTestOptions { TimeLimitSeconds = 3000f });
            Mod.SelfTest.Suite("both", OwnSuite.Both, new SelfTestOptions { TimeLimitSeconds = 3000f });
            Mod.SelfTest.Suite("saves", SavesSuite.Run, new SelfTestOptions { TimeLimitSeconds = 2400f });
        }
    }

    internal static class Suites
    {
        const string IndoorRangeGuid = "9970b863e61673f4cb1a96a8180fdb72";
        public static string LevelId;

        public static IEnumerator LoadRange(SelfTestRun run, Report rep, Action<Place> done)
        {
            run.Stage("loading the Indoor Range", 420f);
            SceneDef indoor = null;
            try { indoor = ContentLoadManager.GetAssetsOfType<SceneDef>().FirstOrDefault(d => d != null && d.Guid == IndoorRangeGuid); }
            catch (Exception e) { run.Log("finding the Indoor Range: " + e.Message); }
            run.Check("the game's Indoor Range found", indoor != null, indoor != null ? indoor.RefId.RefId : "no SceneDef with guid " + IndoorRangeGuid);
            if (indoor != null)
            {
                LevelId = indoor.RefId.RefId;
                rep.Root["level"] = LevelId;
                yield return run.LoadLevel(LevelId, 360f);
                yield return Wait.Game(1f);
            }
            var p = Place.Now();
            rep.Root["place"] = new J { ["head"] = Json.V(p.Head), ["forward"] = Json.V(p.Fwd) };
            rep.Save();
            done(p);
        }

        /// <summary>the same level again: in place when the game reloads it, else by way of the Hub</summary>
        public static IEnumerator Reload(SelfTestRun run, J j)
        {
            if (LevelId == null) { j["skipped"] = "no level"; yield break; }
            var marker = new GameObject("TemplateProto scene marker");
            yield return run.LoadLevel(LevelId, 360f);
            yield return Wait.Game(1f);
            j["reloadedInPlace"] = marker == null;
            if (marker != null)
            {
                UnityEngine.Object.Destroy(marker);
                yield return run.ReturnToHub(180f);
                yield return run.LoadLevel(LevelId, 360f);
                yield return Wait.Game(1f);
                j["byWayOfTheHub"] = true;
            }
        }

        /// <summary>a game item, or one failed check naming it</summary>
        public static ItemDef Need(SelfTestRun run, string id)
        {
            var d = Defs.Item(id);
            run.Check("the game's " + id + " is in the content tables", d != null, Defs.Full(id));
            return d;
        }

        public static void Remove(GameObject go)
        {
            if (go != null) UnityEngine.Object.Destroy(go);
        }
    }
}
