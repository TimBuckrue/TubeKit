// Suite "docs-motion": the game pictures of level-moving-parts.md. Rail Kit's level Doors (items\motion, written by
// tests\docs\make_docs_motion.py) is read for this suite only. In it, the door is sent its signal and stopped half open,
// the target on its rail is stopped partway, and each is pictured by Docs.Frame (lights of its own, a clear view, focus
// blur). The parts are stopped through TubeKit's motion player, which the suite reads by reflection: a self-test only.
//   door_half_open  the doorway and the door slid halfway aside
//   rail_target     the paper target partway along its rail
// Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsMotion
    {
        internal const string Suite = "docs-motion";
        const int Door = 4, Target = 6;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static LevelPackage levels;

        internal static void Register(RailKitPlugin plugin)
        {
            plugin.Mod.SelfTest.Suite(Suite, Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            if (DocsCode.Suite() != Suite) return;
            var pack = plugin.Mod.Items.LoadPackage(plugin.Mod.Paths.InPlugin("items/motion"));
            if (!pack.Status.IsAvailable) { plugin.Mod.Log.Error("Rail Kit cannot read items\\motion: " + pack.Status.Reason); return; }
            levels = plugin.Mod.Levels.AddPackage(pack);
        }

        static readonly Type MotionType = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.LevelMotion");

        static object Player() => MotionType?.GetField("Current", Any)?.GetValue(null);

        static float TimeOf(int node) => Player() is object m ? (float)MotionType.GetMethod("TimeOf", Any).Invoke(m, new object[] { node }) : -1f;

        static void Call(string method, params object[] args)
        {
            var m = Player();
            if (m != null) MotionType.GetMethod(method, Any).Invoke(m, args);
        }

        static GameObject Named(string name) => Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g != null && g.scene.IsValid() && g.name == name);

        static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            var level = levels != null ? levels.Level("Doors") : null;
            if (!run.Check("Rail Kit's level Doors is listed", level != null && level.Status.IsAvailable, levels == null ? "items\\motion was not read" : levels.Status.ToString())) yield break;
            run.Stage("loading Doors", 320f);
            yield return run.LoadLevel(level.ContentId);
            float t0 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && level.FailReason == null && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            if (!run.Check("Doors was built", level.IsBuilt, level.FailReason ?? "")) yield break;
            yield return run.WaitGame(1f);
            if (!run.Check("its motion player stands", Player() != null)) yield break;

            run.Stage("the target partway along its rail", 60f);
            t0 = Time.realtimeSinceStartup;
            while (Math.Abs(TimeOf(Target) - 1.2f) > 0.05f && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            Call("Stop", Target);
            run.Stage("the door half open", 60f);
            Call("Send", "door open", "the docs");
            t0 = Time.realtimeSinceStartup;
            while (TimeOf(Door) < 0.3f && Time.realtimeSinceStartup - t0 < 5f) yield return null;
            Call("Stop", Door);
            yield return run.WaitGame(0.3f);
            run.Check("the door stands half open", Math.Abs(TimeOf(Door) - 0.3f) < 0.05f, "at " + TimeOf(Door).ToString("F2") + " s of 0.6");

            var doorway = new[] { Named("Wall Left"), Named("Wall Right"), Named("Lintel"), Named("Door") };
            if (run.Check("the doorway's parts stand", doorway.All(g => g != null)))
                yield return Docs.Frame(run, "door_half_open", doorway, new Vector3(-0.35f, 0f, -1f), new Docs.Look { Elevation = 8f, WidthShare = 0.7f });
            // framed on the target, so it is large and the rail runs out of the picture on both sides
            var rail = new[] { Named("Rail"), Named("Target") };
            if (run.Check("the rail and its target stand", rail.All(g => g != null)))
                yield return Docs.Frame(run, "rail_target", new[] { rail[1] }, new Vector3(0.3f, 0f, -1f),
                                        new Docs.Look { Elevation = 10f, WidthShare = 0.3f, MinShare = 0.2f, MaxShare = 0.45f });
        }
    }
}
