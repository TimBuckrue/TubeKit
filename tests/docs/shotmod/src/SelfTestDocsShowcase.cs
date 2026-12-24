// Suites "docs-showcase" and "docs-showcase-course": the game pictures of level-showcase.md, of the showcase level
// Training Yard and its course Training Yard Bay (items\showcase and items\showcase_course, written by Unity with
// -executeMethod TubeKit.Unity.DevTests.ShowcaseBatch.Make -tkPackage tests\docs\shotmod\items). Rail Kit adds the
// package of the suite's run only. The pictures of objects are framed by Docs.Frame: a clear view of the subject and
// focus blur. The pictures of places (door, fire, enemies) are one frame each, as the enemies page's own picture is.
// The level's own baked light lights every picture.
//   yard     the range house from the gate's side of the yard, under the sky, its baked light on its walls
//   door     the house front with its door slid open (its signal door open sent), one frame in the level's own light
//   enemies  the Greydogs beyond the open gate (its signal gate sent), one frame from inside the yard beside the gate
//   fire     the barrel fire, one frame (its flames move, so no lens), the house behind
// docs-showcase-course:
//   course   the course's start in Dynamic Shooting: the bench and the stop button sharp, the targets downrange
// Left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Challenge;
using Footlong.Challenge.ChallengeSelection;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsShowcase
    {
        internal const string Suite = "docs-showcase", CourseSuite = "docs-showcase-course";
        const string Scene = "extref://footlong.base/Scene/ChallengesRangeLarge";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static LevelPackage levels;

        internal static void Register(RailKitPlugin plugin)
        {
            var mod = plugin.Mod;
            mod.SelfTest.Suite(Suite, Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            mod.SelfTest.Suite(CourseSuite, RunCourse, new SelfTestOptions { TimeLimitSeconds = 1200f });
            string suite = DocsCode.Suite();
            string folder = suite == Suite ? "showcase" : suite == CourseSuite ? "showcase_course" : null;
            if (folder == null) return;
            var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/" + folder));
            if (!pack.Status.IsAvailable) { mod.Log.Error("Rail Kit cannot read items\\" + folder + ": " + pack.Status.Reason); return; }
            levels = mod.Levels.AddPackage(pack);
        }

        static readonly Type MotionType = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.LevelMotion");

        static void Send(string signal)
        {
            var m = MotionType?.GetField("Current", Any)?.GetValue(null);
            if (m != null) MotionType.GetMethod("Send", Any).Invoke(m, new object[] { signal, "the docs pictures" });
        }

        static GameObject Under(GameObject root, string name)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t.gameObject;
            return null;
        }

        /// <summary>a scenic picture: the level's own light, a wider share of the frame allowed, the far blur gentle</summary>
        static Docs.Look Scenic(float elevation, float share, float fov) => new Docs.Look
        {
            Elevation = elevation, WidthShare = share, MinShare = share - 0.2f, MaxShare = Mathf.Min(0.95f, share + 0.25f), Fov = fov,
            Lights = false, MinBrightness = 35f, FarBlur = 0.025f,
        };

        static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            var level = levels != null ? levels.Level("Showcase") : null;
            if (!run.Check("the Training Yard is listed", level != null && level.Status.IsAvailable,
                           levels == null ? "items\\showcase was not read: make it with ShowcaseBatch.Make -tkPackage tests\\docs\\shotmod\\items" : levels.Status.ToString())) yield break;
            run.Stage("inside the Training Yard", 360f);
            yield return run.LoadLevel(level.ContentId, 300f);
            float t0 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && level.FailReason == null && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            if (!run.Check("the Training Yard is built", level.IsBuilt, level.FailReason ?? "")) yield break;
            var player = Singleton<Player>.I;
            bool was = player != null && player.invincible;
            if (player != null) player.invincible = true;
            try
            {
                // the items settle and the reflection probe renders
                yield return run.WaitGame(4f);
                GameObject root = null;
                foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                    if (go != null && go.scene.IsValid() && go.transform.parent == null && go.name == level.Definition.Name && go.activeInHierarchy) root = go;
                if (!run.Check("the level's root is there", root != null)) yield break;

                var house = Under(root, "Range House");
                if (house != null) yield return Docs.Frame(run, "yard", new[] { house }, new Vector3(-1f, 0f, -0.35f), Scenic(6f, 0.5f, 55f));

                Send("door open");
                yield return run.WaitGame(1.5f);
                // the whole house front in the level's own light: the door slid aside beside its doorway, the lamp over it.
                // A picture of a place, one frame, no lens
                yield return run.Picture("door", new Vector3(-8f, 1.7f, -3f), new Vector3(-8f, 1.5f, 6f), 50f);
                Docs.Bright(run, "door");

                // the fire in one frame, no lens: its flames move, and the lens's many frames smear them. The game's clock
                // cannot hold them still for it: the game sets its time scale back to 1 by itself the next frame (measured
                // 2026-12-23: set to 0 for 20 frames, the highest read was 1, the fire's clock ran on from 0.324 to 0.375 s
                // and its particles moved, on scaled time), so nothing a level or a picture sets stops a level's particles
                yield return run.Picture("fire", new Vector3(1f, 1.6f, -6.5f), new Vector3(3f, 1.1f, -3f), 45f);
                Docs.Bright(run, "fire");

                if (player != null) player.Teleport(new Vector3(-8f, 3.45f, 10f), Vector3.forward, false);
                Send("gate");
                yield return run.WaitGame(9f);
                var ai = Singleton<AIManager>.I;
                var dogs = ai != null ? ai.sosigs.Where(s => s != null && !s.Dead).ToList() : new List<Sosig>();
                run.Check("the Greydogs came out", dogs.Count >= 3, dogs.Count + " living");
                // from inside the yard beside the gate: the open gate, both posts, the lamp, the red button, the path leading
                // out, and the Greydogs beyond. One frame, as the enemies page's own picture is
                if (dogs.Count > 0)
                {
                    yield return run.Picture("enemies", new Vector3(-21f, 2.5f, -4f), new Vector3(-31f, 0.8f, 5f), 55f);
                    Docs.Bright(run, "enemies");
                }
            }
            finally { if (player != null) player.invincible = was; }
            yield return run.ReturnToHub();
        }

        static object Field(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static string Term(object localized) => Convert.ToString(Field(localized, "mTerm"));

        static IEnumerator RunCourse(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("Rail Kit read the course", levels != null && levels.Status.IsAvailable,
                           levels == null ? "items\\showcase_course was not read: make it with ShowcaseBatch.Make -tkPackage tests\\docs\\shotmod\\items" : levels.Status.ToString())) yield break;
            run.Stage("Dynamic Shooting", 480f);
            yield return run.LoadLevel(Scene, 420f);
            yield return run.WaitGame(3f);
            var h = UnityEngine.Object.FindAnyObjectByType<ChallengeHoloPanel>(FindObjectsInactive.Include);
            var packs = Field(Field(h, "_challengePackPanel"), "_challengePacks") as ChallengePackSO;
            var pack = packs != null ? packs.ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/TubeKit Showcase", StringComparison.Ordinal)) : default;
            var def = pack.Challenges != null ? pack.Challenges.FirstOrDefault() : null;
            if (!run.Check("the picker lists TubeKit Showcase", def != null, "")) yield break;
            h.SelectPack(pack);
            yield return run.WaitGame(1.5f);
            h.ChallengeSelectionPanel.UpdateChallenge(def, 1);
            yield return run.WaitGame(2f);
            h.ChallengeSelectionPanel.StartChallenge();
            // the stage stands high above the hall: wait for its bench
            GameObject bench = null;
            float t0 = Time.realtimeSinceStartup;
            while (bench == null && Time.realtimeSinceStartup - t0 < 90f)
            {
                foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t != null && t.name == "Bench Top" && t.position.y > 140f) bench = t.gameObject;
                yield return null;
            }
            if (!run.Check("the course's stage stands", bench != null, "")) yield break;
            yield return run.WaitGame(3f);
            var look = Scenic(14f, 0.75f, 60f);
            look.MinShare = 0.4f;
            yield return Docs.Frame(run, "course", new[] { bench }, new Vector3(0f, 0f, -1f), look);
            var m = UnityEngine.Object.FindAnyObjectByType<Challenge_Manager>(FindObjectsInactive.Include);
            if (m != null) { m.AbandonChallenge(m.currentID); yield return run.WaitGame(2.5f); }
            yield return run.ReturnToHub();
        }
    }
}
