// Suite "templates-preview": TubeKit for Unity's Preview Rounds draws a magazine's rounds by TubeKit's stack rule
// (MagazineStack, which the Unity package has a copy of), and the preview is only worth what that rule is worth against
// the game. For every magazine of the test mod (the template's stack, more rounds, top steps, a fit and a top round of
// its own, a curved stack of its own with a step and a turn per round, and a tight curve that turns each round about its
// axis), filled from empty to full: the rule's places for the rounds, the dummy rounds, and the follower must be the
// game's own Magazine.CalcRoundPoses, both from the built magazine's numbers and from the template magazine's numbers
// with the package's changes (what the preview does with the template sheet). TubeKit's internals are reached by
// reflection, as the other test mods do. This file is left out of a release build.
using System;
using System.Collections;
using System.Reflection;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class PreviewSuite
    {
        /// <summary>each magazine and the round it is filled with</summary>
        static readonly (string mag, string round)[] Mags =
        {
            ("TestStepsControl", Kit.Round9), ("TestMag33", Kit.Round9), ("TestStepsMag", Kit.Round9), ("OwnMag", "OwnRound"),
            ("TestWellMag", Kit.Round9), ("TestPreviewCurved", Kit.Round9), ("TestPreviewDrum", Kit.Round9),
        };
        static readonly int[] Fills = { 0, 1, 2, 3, 5, 9, -1 };
        const float Meters = 0.00005f, Degrees = 0.05f;

        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        static Type T(string name) => KitDll.GetType("TubeKit.Backend." + name);

        public static IEnumerator Run(SelfTestRun run)
        {
            var game = T("MagazineStackGame");
            var column = T("StackColumn");
            if (!run.Check("TubeKit has the stack rule's checks", game != null && column != null && game.GetMethod("Compare", Any) != null,
                           "MagazineStackGame or StackColumn is missing")) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // the template itself, woken, for its numbers
            GameObject template = null;
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.6f, 0.3f, 0f), place.Facing, g => template = g, false);
            var tm = template != null ? template.GetComponent<Magazine>() : null;
            if (!run.Check("the template magazine spawned", tm != null)) yield break;

            foreach (var (id, round) in Mags)
            {
                run.Stage(id, 300f);
                GameObject go = null;
                yield return Kit.Spawn(run, id, place.Front(0.6f, -0.1f, 0f), place.Facing, g => go = g, false);
                var m = go != null ? go.GetComponent<Magazine>() : null;
                if (!run.Check(id + " spawned", m != null)) { Kit.Remove(go); continue; }
                yield return run.WaitGame(0.3f);
                foreach (int n in Fills)
                {
                    int held = run.Arms.Fill(go, Kit.Id(round), n);
                    yield return run.WaitGame(0.2f);
                    string count = n < 0 ? "full (" + held + ")" : held.ToString();
                    if (n > 0 && held == 0) { run.Check($"{id}: filled with {n}", false, "it took no rounds"); continue; }

                    // from the built magazine's own numbers, with its top steps
                    object live = null, fromTemplate = null;
                    try
                    {
                        live = game.GetMethod("ColumnOf", Any).Invoke(null, new object[] { m, m.CurrentRoundContainerIndex, true });
                        if (live != null) column.GetField("TopSteps", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(live, game.GetMethod("StepsOf", Any).Invoke(null, new object[] { m }));
                        fromTemplate = game.GetMethod("FromTemplate", Any).Invoke(null, new object[] { tm, m, m.CurrentRoundContainerIndex });
                    }
                    catch (Exception e) { run.Check($"{id} with {count} rounds: the rule's numbers", false, (e.InnerException ?? e).Message); continue; }
                    Compare(run, game, m, live, $"{id} with {count} rounds: the rule on the magazine's own numbers places every round, dummy round, and follower as the game does (0.05 mm, 0.05 degree)");
                    Compare(run, game, m, fromTemplate, $"{id} with {count} rounds: the rule on the template's numbers and the package's changes places them as the game does (0.05 mm, 0.05 degree)");
                }
                Kit.Remove(go);
                yield return run.WaitGame(0.2f);
            }
            Kit.Remove(template);
        }

        static void Compare(SelfTestRun run, Type game, Magazine m, object col, string what)
        {
            if (col == null) { run.Check(what, false, "no numbers were read"); return; }
            var args = new object[] { m, col, Meters, Degrees, false };
            string line;
            try { line = (string)game.GetMethod("Compare", Any).Invoke(null, args); }
            catch (Exception e) { run.Check(what, false, (e.InnerException ?? e).Message); return; }
            run.Check(what, (bool)args[4], line);
        }
    }
}
