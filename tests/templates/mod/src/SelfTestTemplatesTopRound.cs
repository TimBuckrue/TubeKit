// Suite "templates-topround": format 9's top round on the template's fit and the stack's lean (items\topround).
// - A game gun is never written to with any magazine but one whose top round moved: the game's G17Gen3's breech (its
//   push feed offset and the pick-up and clear points the game works out on each lock) read before a magazine goes in,
//   with the game's magazine, with TestMag33 (a package's magazine whose top round is the template's), with
//   TestTopRaised, and with the game's magazine again: the same numbers each time but with TestTopRaised.
// - The preview's rule against the game: both magazines filled from empty to full, the rule's places for the rounds, the
//   dummy rounds, and the follower against the game's own Magazine.CalcRoundPoses, as templates-preview does.
// - The feed of a magazine seated on a closed slide (FeedChecks.Feed) for G17Gen3 and TestPistol with TestTopRaised and
//   TestPistol with TestLeanStack and TestLeanWide (30 degrees, past TubeKit 1.2.0's limit of 20). TestLeanWide full draws
//   its line 30 degrees from the template's, its follower as far under its last round as the template's.
// - Each of those fired empty: 17 rounds (16 in the magazine, one chambered), every round fires and ejects its case,
//   two dry pulls, the slide held open, the magazine empty, and before each pull the magazine's top round where the
//   maker put it (TestTopRaised's Top Position, the template's top round for TestLeanStack) within 1 mm.
// This file is left out of a release build.
using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using Footlong;
using Footlong.FirearmModules;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class TopRoundSuite
    {
        internal const string Raised = "TestTopRaised", Leaned = "TestLeanStack", Wide = "TestLeanWide";
        const float WideLean = 30f;
        /// <summary>TestTopRaised's Top Position in items\topround\items.json</summary>
        static readonly Vector3 RaisedTop = new Vector3(0f, 0.026957f, -0.012437f);
        const float TopTolerance = 0.001f;
        static readonly int[] Fills = { 0, 1, 2, 3, 5, 9, -1 };

        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        static Type T(string name) => KitDll.GetType("TubeKit.Backend." + name);

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            yield return GameGunUntouched(run, place);
            yield return Preview(run, place);

            yield return FeedChecks.Feed(run, place, "G17Gen3 with " + Raised, Kit.G17, Raised, Kit.Round9);
            yield return FeedChecks.Feed(run, place, "TestPistol with " + Raised, "TestPistol", Raised, Kit.Round9);
            yield return FeedChecks.Feed(run, place, "TestPistol with " + Leaned, "TestPistol", Leaned, Kit.Round9);
            yield return FeedChecks.Feed(run, place, "TestPistol with " + Wide, "TestPistol", Wide, Kit.Round9);
            yield return WideLine(run, place);

            // the template's top round, for the leaned stack, whose top round stays where the template has it
            Vector3 templateTop = Vector3.zero;
            yield return TemplateTop(run, place, v => templateTop = v);
            yield return FireEmpty(run, place, "G17Gen3 with " + Raised, Kit.G17, Raised, RaisedTop);
            yield return FireEmpty(run, place, "TestPistol with " + Raised, "TestPistol", Raised, RaisedTop);
            yield return FireEmpty(run, place, "TestPistol with " + Leaned, "TestPistol", Leaned, templateTop);
            yield return FireEmpty(run, place, "TestPistol with " + Wide, "TestPistol", Wide, templateTop);
        }

        // ------------------------------------------------------------------------------------------------ the game gun
        static readonly FieldInfo PushField = typeof(CyclicBolt.Breech).GetField("pushFeedZOffset", BindingFlags.NonPublic | BindingFlags.Instance);

        sealed class BreechNumbers
        {
            internal bool Read;
            internal float Push, PickUp, Clear;

            internal bool Same(BreechNumbers o) => Read && o != null && o.Read && Push.Equals(o.Push) && PickUp.Equals(o.PickUp) && Clear.Equals(o.Clear);

            public override string ToString() => !Read ? "not read" : string.Format(CultureInfo.InvariantCulture,
                "push feed offset {0:R}, pick-up {1:R}, clear {2:R}", Push, PickUp, Clear);
        }

        static BreechNumbers Numbers(GameObject gun)
        {
            var n = new BreechNumbers();
            var slf = gun != null ? gun.GetComponent<SelfLoadingFirearm>() : null;
            var bolt = slf != null ? slf.GetCyclicBolt(0) : null;
            if (bolt == null || bolt.Breeches == null || bolt.Breeches.Count == 0 || PushField == null) return n;
            var b = bolt.Breeches[0];
            n.Push = (float)PushField.GetValue(b);
            n.PickUp = b.ConnectedLoadThreshold;
            n.Clear = b.ConnectedExtractCartridgeThreshold;
            n.Read = true;
            return n;
        }

        static IEnumerator GameGunUntouched(SelfTestRun run, Place place)
        {
            run.Stage("the game's G17Gen3 with magazines whose top round did not move", 300f);
            GameObject gun = null, plain = null, kept = null, raised = null;
            yield return Kit.Spawn(run, Kit.G17, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => plain = m, false);
            yield return Kit.Spawn(run, "TestMag33", place.Front(0.7f, 0.4f, -0.35f), place.Facing, m => kept = m, false);
            yield return Kit.Spawn(run, Raised, place.Front(0.7f, 0.5f, -0.35f), place.Facing, m => raised = m, false);
            if (!run.Check("the gun and the three magazines spawned", gun != null && plain != null && kept != null && raised != null))
            {
                Kit.Remove(gun, plain, kept, raised);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            run.Arms.Fill(plain, Kit.Id(Kit.Round9), -1);
            run.Arms.Fill(kept, Kit.Id(Kit.Round9), -1);
            run.Arms.Fill(raised, Kit.Id(Kit.Round9), -1);
            var before = Numbers(gun);
            run.Check("G17Gen3: its breech's numbers can be read", before.Read, before.ToString());

            BreechNumbers withPlain = null, withKept = null, withRaised = null, again = null;
            yield return Seat(run, gun, plain, n => withPlain = n);
            yield return Seat(run, gun, kept, n => withKept = n);
            yield return Seat(run, gun, raised, n => withRaised = n);
            yield return Seat(run, gun, plain, n => again = n);
            run.Log("G17Gen3: before " + before + ". The game's magazine " + withPlain + ". TestMag33 " + withKept + ". " + Raised + " " + withRaised + ". The game's magazine again " + again);
            run.Check("G17Gen3 with the game's magazine: the push feed offset is the gun's own", withPlain != null && withPlain.Read && withPlain.Push.Equals(before.Push),
                      "before " + before + ", with it " + withPlain);
            run.Check("G17Gen3 with TestMag33, whose top round is the template's: the same numbers as with the game's magazine", withKept != null && withKept.Same(withPlain),
                      "game's " + withPlain + ", TestMag33 " + withKept);
            run.Check("G17Gen3 with the game's magazine after " + Raised + ": the same numbers as before it", again != null && again.Same(withPlain),
                      "first " + withPlain + ", again " + again);
            run.Check("G17Gen3 with " + Raised + ": the slide picks the raised top round up inside its travel", withRaised != null && withRaised.Read && withRaised.PickUp > 0.02f && withRaised.PickUp < 1f,
                      withRaised?.ToString() ?? "not seated");
            Kit.Remove(gun, plain, kept, raised);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>the magazine seated in the gun, the gun's breech numbers then, and the magazine out again</summary>
        static IEnumerator Seat(SelfTestRun run, GameObject gun, GameObject mag, Action<BreechNumbers> done)
        {
            bool seated = false;
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            yield return run.WaitGame(0.2f);
            var n = seated ? Numbers(gun) : null;
            GameObject back = null;
            if (seated) yield return run.Arms.Release(gun, m => back = m);
            run.Check(mag.name + ": seats in " + gun.name + " and comes out", seated && back == mag, $"seated {seated}, out {(back != null ? back.name : "nothing")}");
            Kit.Put(mag, mag.transform.position + Vector3.up * 0.05f, mag.transform.rotation);
            yield return run.WaitGame(0.2f);
            done(n);
        }

        // ------------------------------------------------------------------------------------------------ the preview
        static IEnumerator Preview(SelfTestRun run, Place place)
        {
            var game = T("MagazineStackGame");
            var column = T("StackColumn");
            if (!run.Check("TubeKit has the stack rule's checks", game != null && column != null && game.GetMethod("Compare", Any) != null,
                           "MagazineStackGame or StackColumn is missing")) yield break;
            GameObject template = null;
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.6f, 0.3f, 0f), place.Facing, g => template = g, false);
            var tm = template != null ? template.GetComponent<Magazine>() : null;
            if (!run.Check("the template magazine spawned", tm != null)) yield break;
            foreach (var id in new[] { Raised, Leaned, Wide })
            {
                run.Stage(id + ": the preview's rule", 300f);
                GameObject go = null;
                yield return Kit.Spawn(run, id, place.Front(0.6f, -0.1f, 0f), place.Facing, g => go = g, false);
                var m = go != null ? go.GetComponent<Magazine>() : null;
                if (!run.Check(id + " spawned", m != null)) { Kit.Remove(go); continue; }
                yield return run.WaitGame(0.3f);
                foreach (int n in Fills)
                {
                    int held = run.Arms.Fill(go, Kit.Id(Kit.Round9), n);
                    yield return run.WaitGame(0.2f);
                    string count = n < 0 ? "full (" + held + ")" : held.ToString();
                    if (n > 0 && held == 0) { run.Check($"{id}: filled with {n}", false, "it took no rounds"); continue; }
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
            var args = new object[] { m, col, 0.00005f, 0.05f, false };
            string line;
            try { line = (string)game.GetMethod("Compare", Any).Invoke(null, args); }
            catch (Exception e) { run.Check(what, false, (e.InnerException ?? e).Message); return; }
            run.Check(what, (bool)args[4], line);
        }

        // ------------------------------------------------------------------------------------------------ a wide lean
        /// <summary>a full magazine's rounds and follower as the game draws them, in its frame, with the across step left out (y and z only)</summary>
        static bool Drawn(GameObject go, out Vector3 first, out Vector3 last, out Vector3? follower)
        {
            first = last = Vector3.zero;
            follower = null;
            var m = go != null ? go.GetComponent<Magazine>() : null;
            if (m == null || m.RoundCount() < 2) return false;
            var poses = m.CalcRoundPoses(m.CurrentRoundContainerIndex, out var fp, out _, out _);
            if (poses == null || poses.Length < 2) return false;
            Vector3 YZ(Vector3 v) => new Vector3(0f, v.y, v.z);
            first = YZ(poses[0].position);
            last = YZ(poses[poses.Length - 1].position);
            var f = m.FollowerTransform;
            if (f != null)
            {
                var mt = m.transform;
                var parent = f.parent != null ? f.parent : mt;
                follower = YZ(mt.InverseTransformPoint(parent.TransformPoint(fp.position)));
            }
            return true;
        }

        /// <summary>
        /// TestLeanWide full, beside the game's magazine full: its stack's line turned 30 degrees from the template's, past
        /// TubeKit 1.2.0's limit, and its follower as far under its last round as the template's is under its own
        /// </summary>
        static IEnumerator WideLine(SelfTestRun run, Place place)
        {
            run.Stage(Wide + ": the leaned line", 300f);
            GameObject plain = null, wide = null;
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.6f, 0.3f, 0f), place.Facing, g => plain = g, false);
            yield return Kit.Spawn(run, Wide, place.Front(0.6f, -0.1f, 0f), place.Facing, g => wide = g, false);
            if (!run.Check("the game's magazine and " + Wide + " spawned", plain != null && wide != null)) { Kit.Remove(plain, wide); yield break; }
            yield return run.WaitGame(0.3f);
            run.Arms.Fill(plain, Kit.Id(Kit.Round9), -1);
            run.Arms.Fill(wide, Kit.Id(Kit.Round9), -1);
            yield return run.WaitGame(0.3f);
            bool ok = Drawn(plain, out var pf, out var pl, out var pfol) & Drawn(wide, out var wf, out var wl, out var wfol);
            if (run.Check(Wide + ": both full magazines draw their rounds", ok))
            {
                float turn = Vector3.Angle(pl - pf, wl - wf);
                run.Check($"{Wide}: its stack's line is turned {WideLean:F0} degrees from the template's (within 0.5 degree)", Mathf.Abs(turn - WideLean) < 0.5f, $"{turn:F2} degrees");
                if (pfol.HasValue && wfol.HasValue)
                {
                    float gap = ((wfol.Value - wl) - (pfol.Value - pl)).magnitude * 1000f;
                    run.Check(Wide + ": the follower rides under the last round as the template's does (within 1 mm)", gap < 1f, $"{gap:F2} mm apart");
                }
                else run.Check(Wide + ": the follower is drawn", false);
            }
            Kit.Remove(plain, wide);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ firing
        /// <summary>the game's own magazine's top round, in its frame</summary>
        static IEnumerator TemplateTop(SelfTestRun run, Place place, Action<Vector3> done)
        {
            GameObject g = null;
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.6f, 0.3f, 0f), place.Facing, x => g = x, false);
            var m = g != null ? g.GetComponent<Magazine>() : null;
            var first = m != null && m.RoundContainers != null && m.RoundContainers.Length > 0 ? m.RoundContainers[0].FirstRoundPos : null;
            run.Check("the game's magazine has a top round", first != null);
            done(first != null ? first.localPosition : Vector3.zero);
            Kit.Remove(g);
            yield return run.WaitGame(0.2f);
        }

        /// <summary>the magazine's top round where the game draws it now, in the magazine's frame, or null when it is empty</summary>
        static Vector3? ShownTop(GameObject mag)
        {
            var m = mag != null ? mag.GetComponent<Magazine>() : null;
            if (m == null || m.RoundCount() <= 0) return null;
            var poses = m.CalcRoundPoses(m.CurrentRoundContainerIndex, out _, out _, out _);
            return poses != null && poses.Length > 0 ? poses[0].position : (Vector3?)null;
        }

        static IEnumerator FireEmpty(SelfTestRun run, Place place, string label, string gunId, string magId, Vector3 top)
        {
            const int count = 17, pulls = 19;
            run.Stage(label + ": fired empty", 400f);
            GameObject gun = null, mag = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, magId, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            if (!run.Check(label + ": the gun and the magazine spawned", gun != null && mag != null))
            {
                Kit.Remove(gun, mag);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            bool ready = false;
            yield return Kit.Ready(run, label, gun, mag, Kit.Round9, count, false, ok => ready = ok);
            if (!ready) { Kit.Remove(gun, mag); yield break; }

            int shots = 0, dry = 0, cases = 0, looked = 0;
            float worst = 0f;
            string worstAt = "", problem = null;
            bool heldOpen = false;
            for (int k = 1; k <= pulls; k++)
            {
                var shown = ShownTop(mag);
                if (shown.HasValue)
                {
                    looked++;
                    float d = (shown.Value - top).magnitude;
                    if (d > worst) { worst = d; worstAt = "before pull " + k; }
                }
                ShotReport r = null;
                yield return run.Arms.Fire(gun, 1, x => r = x);
                if (r == null || r.Problem != null) { problem = $"pull {k}: " + (r != null ? r.Problem : "no report"); break; }
                shots += r.ShotsFired;
                dry += r.DryPulls;
                cases += r.CasesEjected;
                heldOpen = r.BoltHeldOpen;
                if (r.DryPulls > 0 && shots < count) { problem = $"pull {k} fired nothing after {shots} shots: a jam or a missed feed"; break; }
            }
            var m2 = mag.GetComponent<Magazine>();
            int left = m2 != null ? m2.RoundCount() : -1;
            string line = $"{shots} shots, {dry} dry pulls, {cases} cases, held open {heldOpen}, {left} left in the magazine";
            run.Log(label + ": " + line + (problem != null ? ". " + problem : ""));
            run.Check(label + ": every pull until empty fires", problem == null, problem ?? line);
            run.Check(label + $": fires {count} shots and ejects {count} cases, then 2 dry pulls", shots == count && cases == count && dry == pulls - count, line);
            run.Check(label + ": the slide holds open on the empty magazine", heldOpen, line);
            run.Check(label + ": the magazine ends empty", left == 0, line);
            run.Check(label + ": before each pull the magazine's top round is where the maker put it (1 mm)", looked >= count - 1 && worst <= TopTolerance,
                      string.Format(CultureInfo.InvariantCulture, "looked {0} times, worst {1:F2} mm{2}", looked, worst * 1000f, worstAt.Length > 0 ? " (" + worstAt + ")" : ""));
            Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);
        }
    }
}
