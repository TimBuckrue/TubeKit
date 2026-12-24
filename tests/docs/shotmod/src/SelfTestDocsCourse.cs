// Suite "docs-course": the game pictures of the course page (level-course.md), on Rail Kit's course Rail Kit Short Course
// (items\course, tests\docs\make_docs_course.py). Rail Kit adds the package for this suite's run only.
//   picker   the course picker in Dynamic Shooting from the start room, the course selected: its picture, its medals,
//            and its description
//   card     the score card after a run: two shots on each paper target and the plate down
// Left out of a release build.
using System.Collections;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Challenge;
using Footlong.Challenge.ChallengeSelection;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsCourse
    {
        internal const string Suite = "docs-course";
        const string Scene = "extref://footlong.base/Scene/ChallengesRangeLarge";
        internal static LevelPackage Levels;

        internal static void Register(TubeMod mod)
        {
            if (DocsCode.Suite() != Suite) return;
            var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/course"));
            if (!pack.Status.IsAvailable) { mod.Log.Error("Rail Kit cannot read the level package course: " + pack.Status.Reason); return; }
            Levels = mod.Levels.AddPackage(pack);
        }

        static object Field(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Docs.Any | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static string Term(object localized) => System.Convert.ToString(Field(localized, "mTerm"));

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("Rail Kit read the course", Levels != null && Levels.Status.IsAvailable, Levels == null ? "no level package: is items\\course staged?" : Levels.Status.ToString())) yield break;
            run.Stage("Dynamic Shooting", 480f);
            yield return run.LoadLevel(Scene, 420f);
            yield return run.WaitGame(3f);
            var h = Object.FindAnyObjectByType<ChallengeHoloPanel>(FindObjectsInactive.Include);
            var m = Object.FindAnyObjectByType<Challenge_Manager>(FindObjectsInactive.Include);
            var packs = Field(Field(h, "_challengePackPanel"), "_challengePacks") as ChallengePackSO;
            var pack = packs != null ? packs.ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/Rail Kit Courses", System.StringComparison.Ordinal)) : default;
            var def = pack.Challenges != null ? pack.Challenges.FirstOrDefault() : null;
            if (!run.Check("the picker lists Rail Kit Courses", def != null, "")) yield break;
            h.SelectPack(pack);
            yield return run.WaitGame(1.5f);
            h.ChallengeSelectionPanel.UpdateChallenge(def, 1);
            yield return run.WaitGame(2f);
            var player = Singleton<Player>.I;
            var head = player.Head.position;
            // from part of the way to the panel, so its texts read
            yield return run.Picture("picker", Vector3.Lerp(h.transform.position, head, 0.5f), h.transform.position, 55f);
            Docs.Bright(run, "picker");

            run.Stage("a run", 400f);
            h.ChallengeSelectionPanel.StartChallenge();
            PracticalShootingChallenge course = null;
            float t0 = Time.realtimeSinceStartup;
            while (course == null && Time.realtimeSinceStartup - t0 < 60f)
            {
                course = Object.FindObjectsByType<PracticalShootingChallenge>(FindObjectsSortMode.None).FirstOrDefault(c => c.challengeDefinition == def && c.gosToEnable.All(g => g.activeInHierarchy));
                yield return null;
            }
            if (!run.Check("the course is set up", course != null, "")) yield break;
            yield return run.WaitGame(1.5f);
            course.GetComponentInChildren<PracticalChallengeHandPanel>(true).OnSuccessfulDrop.Invoke();
            yield return run.WaitGame(1f);
            GameObject gun = null, mag = null;
            head = player.Head.position;
            yield return run.Spawn("G17Gen3", head + Vector3.up * 0.5f, g => gun = g, 60f);
            yield return run.Spawn(run.Arms.MagazineFor("G17Gen3"), head + Vector3.up * 0.7f, g => mag = g, 60f);
            if (!run.Check("a gun", gun != null && mag != null, "")) yield break;
            run.Arms.Fill(mag, run.Arms.RoundFor("G17Gen3"), -1);
            run.Arms.Carry(gun, head + Vector3.up * 0.5f, Quaternion.identity);
            yield return run.Arms.Insert(gun, mag);
            yield return run.Arms.Chamber(gun);
            var pop = course.GetComponentInChildren<PopTarget>();
            if (pop != null)
                for (int k = 0; k < 4 && !pop.scored; k++)
                {
                    var c = pop.GetComponentInChildren<Renderer>().bounds.center;
                    yield return Shoot(run, gun, c, c + (head - c).normalized * 3f);
                    yield return run.WaitGame(1.5f);
                }
            yield return run.WaitGame(1f);
            foreach (var t in course.GetComponentsInChildren<ComplexTarget>())
                for (int k = 0; k < 2; k++) yield return Shoot(run, gun, t.transform.TransformPoint(new Vector3(0f, 0.09f, 0f)), head);
            course.EndChallenge();
            yield return run.WaitGame(2f);
            var card = m.scoreCard;
            // from part of the way to the card, so its numbers read
            yield return run.Picture("card", Vector3.Lerp(card.transform.position, player.Head.position, 0.75f), card.transform.position, 55f);
            Docs.Bright(run, "card");
            card.DismissCard();
            yield return run.WaitGame(3f);
            Object.Destroy(gun);
            Object.Destroy(mag);
            yield return run.ReturnToHub();
        }

        static IEnumerator Shoot(SelfTestRun run, GameObject gun, Vector3 aim, Vector3 from)
        {
            var dir = (aim - from).normalized;
            var spot = from + dir * 0.5f;
            run.Arms.Carry(gun, spot, Quaternion.LookRotation(dir, Vector3.up));
            yield return run.WaitGame(0.25f);
            var barrel = gun.GetComponentInChildren<Footlong.FirearmModules.Barrel>(true);
            if (barrel != null && barrel.MuzzleTransform != null)
            {
                var mz = barrel.MuzzleTransform;
                run.Arms.Carry(gun, spot, Quaternion.FromToRotation(mz.forward, (aim - mz.position).normalized) * gun.transform.rotation);
                yield return run.WaitGame(0.25f);
            }
            yield return run.Arms.Fire(gun, 1, null);
            yield return run.WaitGame(0.3f);
        }
    }
}
