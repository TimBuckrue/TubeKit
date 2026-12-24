// Turn as the Game's on TubeKit Grab Point (GameGrabTurn.cs): on made-up hand sheets, an attachment's grab point is
// turned as the game's grab point is from its attach point, carried to the item's TubeKit Attach Point, a prop's as the
// game's is in its root, in one undo step and with its place kept. A sheet written before attach is refused for an
// attachment with the line that names Read Hands, and so is a missing sheet. Made-up numbers, nothing of the game.
using System;
using System.Globalization;
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class TurnAsTheGamesTests
    {
        static string F(float f) => f.ToString("R", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "[" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + "]";
        static string Q(Quaternion q) => "[" + F(q.x) + ", " + F(q.y) + ", " + F(q.z) + ", " + F(q.w) + "]";

        /// <summary>A hand item sheet with one grab point. attach: "missing" leaves the field out, null writes null.</summary>
        static void Sheet(string folder, string id, Vector3 pos, Quaternion rot, string attach)
        {
            string text = "{\"format\": \"tubekit.handitem\", \"version\": 1, \"id\": \"" + id + "\", \"contentId\": \"extref://footlong.base/" + id
                          + "\", \"name\": \"" + id + "\", \"tubekit\": \"1.2.0\", \"retubed\": \"0.2.22\", \"game\": \"v000000\", \"unity\": \"6000.3.3f1\", "
                          + "\"written\": \"2026-12-23T00:00:00Z\", \"grabPoints\": [{\"name\": \"_Grip\", \"path\": \"_Grip\", \"pos\": " + V(pos) + ", \"rot\": " + Q(rot)
                          + (attach == "missing" ? "" : ", \"attach\": " + attach) + "}], \"problems\": []}";
            File.WriteAllText(Path.Combine(folder, id + ".handitem.json"), text);
        }

        static string Place(Vector3 pos, Quaternion rot) => "{\"pos\": " + V(pos) + ", \"rot\": " + Q(rot) + "}";

        static void WithSheets(Action<string> body)
        {
            string folder = Ctx.Disk("turn_sheets");
            Directory.CreateDirectory(folder);
            string was = HandItemSheets.FolderOverride;
            HandItemSheets.FolderOverride = folder;
            try { body(folder); }
            finally { HandItemSheets.FolderOverride = was; }
        }

        static TubeKitGrabPoint Item(string id, ItemKind kind, string copyFrom, out TubeKitItem root, out Transform attach)
        {
            var go = Items.Root(id, kind);
            root = go.GetComponent<TubeKitItem>();
            attach = null;
            if (kind == ItemKind.Attachment)
            {
                var ap = new GameObject("RailPoint");
                ap.transform.SetParent(go.transform, false);
                ap.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                ap.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                ap.AddComponent<TubeKitAttachPoint>();
                attach = ap.transform;
            }
            var g = new GameObject("Grip");
            g.transform.SetParent(go.transform, false);
            g.transform.localPosition = new Vector3(0f, -0.01f, 0.02f);
            var gp = g.AddComponent<TubeKitGrabPoint>();
            gp.copyFrom = copyFrom;
            return gp;
        }

        [TkTest]
        static void AnAttachmentTakesTheTurnFromItsAttachPoint()
        {
            WithSheets(folder =>
            {
                var fromAttach = Quaternion.Euler(340f, 0f, 180f);
                Sheet(folder, "TestVertGrip", new Vector3(0f, 0.02f, 0.05f), Quaternion.Euler(20f, 0f, 0f), Place(new Vector3(0f, -0.011f, 0.022f), fromAttach));
                var g = Item("TurnVert", ItemKind.Attachment, "TestVertGrip", out var root, out var ap);
                // the item turned in the scene: the turn is in the item's own frame
                root.transform.rotation = Quaternion.Euler(0f, 30f, 10f);
                var r = GameGrabTurn.Of(g, root);
                T.Need(r != null && r.Why == null, "the game's grab point is known: " + r?.Why);
                T.True(r.FromAttach, "carried from the attach point");
                var want = Quaternion.Euler(0f, 0f, 180f) * fromAttach;
                T.True(Quaternion.Angle(r.Rot, want) < 0.01f, "the turn is the attach point's times the game's from its attach point");
                var wantPos = new Vector3(0f, 0.01f, 0f) + Quaternion.Euler(0f, 0f, 180f) * new Vector3(0f, -0.011f, 0.022f);
                T.True((r.Pos - wantPos).magnitude < 1e-6f, "the place is carried the same way: " + r.Pos.ToString("F5"));
                T.True(GameGrabTurn.Line(r).StartsWith("The game's grab point: ") && GameGrabTurn.Line(r).EndsWith(", from the attach point."), "the line: " + GameGrabTurn.Line(r));
                T.False(GameGrabTurn.Turned(g, root, r), "not turned yet");

                var placeWas = g.transform.localPosition;
                Undo.IncrementCurrentGroup();
                GameGrabTurn.Apply(g, root, r);
                T.True(GameGrabTurn.Turned(g, root, r), "turned as the game's");
                T.True(Quaternion.Angle(GameGrabTurn.TurnOf(g, root), want) < 0.01f, "the grab point's turn in the item's frame");
                T.True((g.transform.localPosition - placeWas).magnitude < 1e-7f, "its place stays");
                Undo.PerformUndo();
                T.True(Quaternion.Angle(g.transform.localRotation, Quaternion.identity) < 0.01f, "one undo takes it back");
            });
        }

        [TkTest]
        static void APropTakesTheTurnInItsRoot()
        {
            WithSheets(folder =>
            {
                var turn = Quaternion.Euler(270f, 90f, 0f);
                Sheet(folder, "TestMugGrip", new Vector3(-0.06f, 0.05f, 0f), turn, "null");
                var g = Item("TurnMug", ItemKind.Prop, "TestMugGrip", out var root, out _);
                var r = GameGrabTurn.Of(g, root);
                T.Need(r != null && r.Why == null, "the game's grab point is known: " + r?.Why);
                T.False(r.FromAttach, "a prop's is in its root's frame");
                T.True(Quaternion.Angle(r.Rot, turn) < 0.01f, "the game's turn in its root");
                GameGrabTurn.Apply(g, root, r);
                T.True(Quaternion.Angle(g.transform.localRotation, turn) < 0.01f, "the grab point is turned so");
                T.True(GameGrabTurn.CopyText(r).Contains("-0.06, 0.05, 0"), "Copy gives the place: " + GameGrabTurn.CopyText(r));

                // an attachment that copies a prop's hold: the root's frame too
                var ga = Item("TurnFromProp", ItemKind.Attachment, "TestMugGrip", out var ra, out _);
                var rp = GameGrabTurn.Of(ga, ra);
                T.True(rp != null && rp.Why == null && !rp.FromAttach && Quaternion.Angle(rp.Rot, turn) < 0.01f, "an attachment copying a prop takes the root's turn");
            });
        }

        [TkTest]
        static void AnOlderOrMissingSheetNamesReadHands()
        {
            WithSheets(folder =>
            {
                Sheet(folder, "TestOldGrip", Vector3.zero, Quaternion.Euler(20f, 0f, 0f), "missing");
                var g = Item("TurnOld", ItemKind.Attachment, "TestOldGrip", out var root, out _);
                var r = GameGrabTurn.Of(g, root);
                T.Need(r != null, "a line");
                T.Equal(string.Format(GameGrabTurn.OlderSheet, "TestOldGrip"), r.Why, "an older sheet on an attachment");
                T.Equal("The hand sheet of TestOldGrip is older than Turn as the Game's on an attachment. Read Hands again.", r.Why, "word for word");
                T.True(r.ReadHands, "with the Read Hands button");
                GameGrabTurn.Apply(g, root, r);
                T.True(Quaternion.Angle(g.transform.localRotation, Quaternion.identity) < 0.01f, "nothing is turned");
                // the same older sheet on a prop: the root's frame, which older sheets have
                var gp = Item("TurnOldProp", ItemKind.Prop, "TestOldGrip", out var rp, out _);
                T.True(GameGrabTurn.Of(gp, rp)?.Why == null, "a prop takes an older sheet");

                var gm = Item("TurnMissing", ItemKind.Prop, "NoSuchGrip", out var rm, out _);
                var m = GameGrabTurn.Of(gm, rm);
                T.Equal("No hand sheet of NoSuchGrip yet. Read Hands reads it.", m?.Why, "no sheet");
                gm.copyFrom = "";
                T.True(GameGrabTurn.Of(gm, rm) == null, "no Copy From: nothing is said");
            });
        }
    }
}
