// Suite "templates-hands": format 8's firearm.hands (items\format4). TestHandsPistol is a pistol on the G17Gen3 whose
// magazine release only the right hand works, whose slide release only the left hand works, whose slide no hand locks
// back by its button, and which names a cylinder release, which a G17 does not have (a warning in the log, not a
// refusal). The game keeps which hand may work a control on the control itself: MagazineRelease's handedness and
// BoltCatchInteraction's engage and disengage handedness. The built gun must hold the values asked, and the game's own
// G17 must keep its own, before and after the test pistol is built, and on a G17 spawned after it.
//
// Which hand: no self-test hand holds the gun here. The suite asks each control's own CheckInput, the method the game's
// interaction manager calls with the hand that holds the gun and that hand's buttons, whether a button of the left hand
// and of the right hand would work it. That is the game's own gate for each hand, but it is not a hand pressing the
// button: whether the slide then drops, and the hand's pose, are not checked here. The game's classes are named here
// only to look at what TubeKit built. This file is left out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitTemplatesTest
{
    internal static class HandsSuite
    {
        const string Gun = "TestHandsPistol";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>a private Player.Handedness field of a game component</summary>
        static Player.Handedness Hand(object o, string field)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(field, Any | BindingFlags.DeclaredOnly);
                if (f != null) return (Player.Handedness)f.GetValue(o);
            }
            return (Player.Handedness)(-1);
        }

        /// <summary>each magazine release's and bolt catch input's hands, in one line</summary>
        static string Hands(GameObject g)
        {
            var parts = new List<string>();
            foreach (var r in g.GetComponentsInChildren<MagazineRelease>(true)) parts.Add("magazine release " + Hand(r, "handedness"));
            foreach (var b in g.GetComponentsInChildren<BoltCatchInteraction>(true))
                parts.Add("slide release " + Hand(b, "disengageHandedness") + ", slide lock " + Hand(b, "engageHandedness"));
            return string.Join("; ", parts);
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 30f);
            var item = Kit.Item(Gun);
            var pkg = Kit.Plugin.Format4;
            run.Check(Gun + " is in the package, format 8, with nothing skipped", item != null && pkg != null && pkg.FormatVersion == 8 && pkg.Skipped.Count == 0,
                      pkg == null ? "no package" : $"format {pkg.FormatVersion}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
            if (item == null) yield break;

            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // the game's G17 first, so what it holds is known before the test pistol is built
            run.Stage("the game's G17 before", 120f);
            GameObject control = null, gun = null, after = null;
            yield return Kit.Spawn(run, Kit.G17, place.Front(0.9f, -0.25f), place.Facing, g => control = g);
            if (!run.Check("control: G17Gen3 spawned", control != null)) yield break;
            string before = Hands(control);
            run.Log("control: G17Gen3: " + before);
            run.Check("control: G17Gen3 has a magazine release and a bolt catch input", control.GetComponentsInChildren<MagazineRelease>(true).Length > 0
                      && control.GetComponentsInChildren<BoltCatchInteraction>(true).Length > 0, before);

            run.Stage(Gun, 120f);
            yield return Kit.Spawn(run, Gun, place.Front(0.9f, 0.05f), place.Facing, g => gun = g);
            if (run.Check(Gun + " spawned, its cylinder release a warning and not a refusal", gun != null && gun.activeInHierarchy))
            {
                run.Log(Gun + ": " + Hands(gun));
                var rels = gun.GetComponentsInChildren<MagazineRelease>(true);
                var bcs = gun.GetComponentsInChildren<BoltCatchInteraction>(true);
                // a template with a part for each hand keeps the asked hand's part, so the parts are checked together:
                // some part allows the asked hand, and none allows the other
                Player.Handedness Together<T>(T[] parts, string field) where T : UnityEngine.Object
                {
                    var h = Player.Handedness.None;
                    foreach (var x in parts) h |= Hand(x, field);
                    return h;
                }
                run.Check(Gun + ": the magazine release works with the right hand only", rels.Length > 0 && Together(rels, "handedness") == Player.Handedness.Right,
                          string.Join(", ", rels.Select(r => r.name + " " + Hand(r, "handedness"))));
                run.Check(Gun + ": the slide release works with the left hand only", bcs.Length > 0 && Together(bcs, "disengageHandedness") == Player.Handedness.Left,
                          string.Join(", ", bcs.Select(b => b.name + " " + Hand(b, "disengageHandedness"))));
                run.Check(Gun + ": no hand locks the slide back by its button", bcs.Length > 0 && Together(bcs, "engageHandedness") == Player.Handedness.None,
                          string.Join(", ", bcs.Select(b => b.name + " " + Hand(b, "engageHandedness"))));

                // the game's own gate for each hand: a button of that hand, with that hand holding the gun
                bool relRight = rels.Any(r => r.CheckInput(XRHand.Right, true, false)), relLeft = rels.Any(r => r.CheckInput(XRHand.Left, true, false));
                run.Check(Gun + ": the right hand's button works the magazine release, the left hand's does not", relRight && !relLeft, $"right {relRight}, left {relLeft}");
                bool bcLeft = bcs.Any(b => b.CheckInput(XRHand.Left, false, true)), bcRight = bcs.Any(b => b.CheckInput(XRHand.Right, false, true));
                run.Check(Gun + ": the left hand's button drops the slide, the right hand's does not", bcLeft && !bcRight, $"left {bcLeft}, right {bcRight}");
            }

            // the game's G17 keeps its own, and so does one spawned after the test pistol was built
            run.Stage("the game's G17 after", 120f);
            run.Check("control: G17Gen3 keeps its own hands after " + Gun + " was built", Hands(control) == before, Hands(control) + ", before " + before);
            yield return Kit.Spawn(run, Kit.G17, place.Front(0.9f, 0.35f), place.Facing, g => after = g);
            if (run.Check("control: a second G17Gen3 spawned after " + Gun, after != null))
                run.Check("control: the second G17Gen3 has the game's own hands", Hands(after) == before, Hands(after) + ", the first " + before);
            Kit.Remove(gun, control, after);
            yield return run.WaitGame(0.3f);
        }
    }
}
