// Suite "hand-sheet-turn": what TubeKit for Unity's Turn as the Game's reads and does, against the game. The hand sheet's
// reader (TubeKit's HandSheetRead.Item, run on the game's own vertical foregrip and coffee mug) must hold the turns the
// suite hand-grips measured: the foregrip's grip (340, 0, 180) from its attach point, the mug's grip (270, 90, 0) in its
// root's frame. Then the Grips of TestForegrip and TestMug, which tests\handgrips\turn_grips.py turned by the same rule
// (HandGrabTurn), must be turned as HandGrabTurn.InOwnFrame gives on those readings, within 0.1 degree. The hands on them
// are checked by hand-grips. TubeKit's internals are reached by reflection, as the other test mods do. This file is left
// out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitHandGripsTest
{
    internal static class HandSheetTurnSuite
    {
        const string Vert = "Foregrip_KVertForegrip", Mug = "LootItem_CoffeeMug";
        const float WithinDeg = 0.5f, SameDeg = 0.1f;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        static Type T(string name) => KitDll.GetType("TubeKit.Backend." + name);

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 60f);
            yield return run.WaitGame(1f);
            var place = Place.Now();
            var fileType = T("HandItemFile");
            var read = T("HandSheetRead")?.GetMethod("Item", Any);
            var turn = T("HandGrabTurn")?.GetMethod("InOwnFrame", Any);
            if (!run.Check("TubeKit has the hand sheet's reader and the rule of Turn as the Game's", fileType != null && read != null && turn != null)) yield break;

            GameObject vert = null, mug = null, testVert = null, testMug = null;
            yield return HandGripsSuite.Spawn(run, Vert, place, 0.95f, 0.5f, g => vert = g);
            yield return HandGripsSuite.Spawn(run, Mug, place, 0.95f, -0.4f, g => mug = g);
            yield return HandGripsSuite.Spawn(run, "TestForegrip", place, 0.45f, 0.5f, g => testVert = g, false);
            yield return HandGripsSuite.Spawn(run, "TestMug", place, 0.45f, -0.4f, g => testMug = g);
            if (!run.Check("the game's foregrip and coffee mug, and the test foregrip and mug spawned", vert != null && mug != null && testVert != null && testMug != null))
            {
                HandGripsSuite.Remove(vert, mug, testVert, testMug);
                yield break;
            }

            // the hand sheet's reading of each game item: its first grab point, as an empty Copy Point takes it
            object vertGrab = First(run, fileType, read, vert, Vert), mugGrab = First(run, fileType, read, mug, Mug);
            float[] vertAttach = Field(vertGrab, "Attach", "Rot"), vertAttachPos = Field(vertGrab, "Attach", "Pos");
            float[] mugRot = Field(mugGrab, null, "Rot"), mugPos = Field(mugGrab, null, "Pos");
            run.Check(Vert + ": the hand sheet has its grip's place from its attach point", vertAttach != null, vertGrab == null ? "not read" : "no attach");
            if (vertAttach != null)
            {
                float d = Quaternion.Angle(Q(vertAttach), Quaternion.Euler(340f, 0f, 180f));
                run.Check($"{Vert}: the hand sheet turns its grip (340, 0, 180) from its attach point, as hand-grips measured (within {WithinDeg} degree)", d < WithinDeg,
                          $"{Q(vertAttach).eulerAngles}, {d:F3} degrees off");
            }
            run.Check(Mug + ": the hand sheet has no attach point on a prop", mugGrab != null && Field(mugGrab, "Attach", "Rot") == null, mugGrab == null ? "not read" : "an attach point");
            if (mugRot != null)
            {
                float d = Quaternion.Angle(Q(mugRot), Quaternion.Euler(270f, 90f, 0f));
                run.Check($"{Mug}: the hand sheet turns its grip (270, 90, 0) in its root, as hand-grips measured (within {WithinDeg} degree)", d < WithinDeg,
                          $"{Q(mugRot).eulerAngles}, {d:F3} degrees off");
            }

            // the test items' Grips, against the rule on those readings
            if (vertAttach != null)
            {
                var att = testVert.GetComponentInChildren<Attachment>(true);
                var ap = att != null && att.AttachPoints != null && att.AttachPoints.Length > 0 ? att.AttachPoints[0].Point : null;
                var apPos = ap != null ? ap.localPosition : Vector3.zero;
                var apRot = ap != null ? ap.localRotation : Quaternion.identity;
                Same(run, turn, testVert, "TestForegrip", vertAttachPos, vertAttach, new[] { apPos.x, apPos.y, apPos.z }, new[] { apRot.x, apRot.y, apRot.z, apRot.w });
            }
            if (mugRot != null) Same(run, turn, testMug, "TestMug", mugPos, mugRot, null, null);
            HandGripsSuite.Remove(vert, mug, testVert, testMug);
            yield return run.WaitGame(0.3f);
        }

        static object First(SelfTestRun run, Type fileType, MethodInfo read, GameObject item, string what)
        {
            try
            {
                var ctor = fileType.GetConstructors(Any).FirstOrDefault(c => c.GetParameters().Length == 4);
                var f = ctor.Invoke(new object[] { "test", "test", "test", "test" });
                read.Invoke(null, new[] { f, item });
                var list = (IList)fileType.GetField("GrabPoints", Any).GetValue(f);
                var problems = (List<string>)fileType.GetField("Problems", Any).GetValue(f);
                if (problems.Count > 0) run.Log(what + ": the hand sheet's problems: " + string.Join("; ", problems));
                return list.Count > 0 ? list[0] : null;
            }
            catch (Exception e)
            {
                run.Check(what + ": the hand sheet's reader reads it", false, (e.InnerException ?? e).Message);
                return null;
            }
        }

        /// <summary>a grab point's numbers: its own Pos or Rot, or those of its Attach place</summary>
        static float[] Field(object grab, string place, string field)
        {
            if (grab == null) return null;
            object o = grab;
            if (place != null) o = grab.GetType().GetField(place, Any)?.GetValue(grab);
            return o?.GetType().GetField(field, Any)?.GetValue(o) as float[];
        }

        static Quaternion Q(float[] q) => new Quaternion(q[0], q[1], q[2], q[3]);

        static void Same(SelfTestRun run, MethodInfo turn, GameObject item, string what, float[] gamePos, float[] gameRot, float[] apPos, float[] apRot)
        {
            var gp = item.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g != null && g.name == "Grip");
            if (!run.Check(what + ": has its Grip", gp != null)) return;
            var args = new object[] { gamePos, gameRot, apPos, apRot, null, null };
            turn.Invoke(null, args);
            var want = Q((float[])args[5]);
            var have = Quaternion.Inverse(item.transform.rotation) * gp.transform.rotation;
            float d = Quaternion.Angle(want, have);
            run.Check($"{what}: its Grip is turned as Turn as the Game's turns it from the game's (within {SameDeg} degree)", d < SameDeg,
                      $"Grip {have.eulerAngles}, the rule {want.eulerAngles}, {d:F3} degrees apart");
        }
    }
}
