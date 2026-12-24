// Turn as the Game's on TubeKit Grab Point: a grab point that copies a game item's hold (Copy From) copies the hold in
// the grab point's own frame, not where the game item puts its grab point. From the game item's hand sheet, this says
// where the game's grab point sits, in the mod item's frame, and turns the grab point as the game's with one button.
//
// The place comes from HandGrabTurn (Editor\Shared, the run time's copy), on the hand sheet's numbers: on an attachment
// of the mod, the game's grab point from its attach point carried to the mod's TubeKit Attach Point (the hand sheet's
// attach), else the game's grab point in its root's frame. Only the turn is set: the game's place belongs to the game's
// model, so the line gives it with Copy, and the author places the grip on their own model.
using System;
using System.Globalization;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class GameGrabTurn
    {
        internal const string Label = "Turn as the Game's";
        internal const string Tip = "Turns this grab point as the game item's grab point it copies is turned, so the hand reaches the grip from the same side. Its place stays yours.";
        internal const string OlderSheet = "The hand sheet of {0} is older than Turn as the Game's on an attachment. Read Hands again.";

        /// <summary>What the game's grab point gives this one, or null with why.</summary>
        internal sealed class Result
        {
            internal string Why;
            internal string GameItem;
            /// <summary>Where the game's grab point sits in the mod item's root frame.</summary>
            internal Vector3 Pos;
            internal Quaternion Rot;
            /// <summary>True when the place is carried from the attach point.</summary>
            internal bool FromAttach;
            /// <summary>True when Read Hands gives what is missing.</summary>
            internal bool ReadHands;
        }

        /// <summary>The game's grab point carried into the mod item's frame. Null when the grab point copies nothing.</summary>
        internal static Result Of(TubeKitGrabPoint g, TubeKitItem root)
        {
            string from = (g.copyFrom ?? "").Trim();
            if (from.Length == 0 || root == null) return null;
            var r = new Result { GameItem = TemplateSheets.IdOf(from) };
            var sheet = Ui.Try(() => HandItemSheets.Get(from), null);
            if (sheet == null) { r.Why = "No hand sheet of " + r.GameItem + " yet. Read Hands reads it."; r.ReadHands = true; return r; }
            var gp = HandShapeModel.CopiedPoint(sheet, (g.copyPoint ?? "").Trim());
            if (gp == null) { r.Why = r.GameItem + " has no grab point " + (g.copyPoint ?? "").Trim() + "."; return r; }
            var ap = AttachPointOf(root);
            float[] pos, rot;
            if (ap != null && !gp.AttachKnown) { r.Why = string.Format(CultureInfo.InvariantCulture, OlderSheet, r.GameItem); r.ReadHands = true; return r; }
            if (ap != null && gp.Attach != null)
            {
                var apPos = root.transform.InverseTransformPoint(ap.position);
                var apRot = Quaternion.Inverse(root.transform.rotation) * ap.rotation;
                HandGrabTurn.InOwnFrame(gp.Attach.Pos, gp.Attach.Rot, new[] { apPos.x, apPos.y, apPos.z }, new[] { apRot.x, apRot.y, apRot.z, apRot.w }, out pos, out rot);
                r.FromAttach = true;
            }
            else HandGrabTurn.InOwnFrame(gp.Pos, gp.Rot, null, null, out pos, out rot);
            r.Pos = new Vector3(pos[0], pos[1], pos[2]);
            r.Rot = new Quaternion(rot[0], rot[1], rot[2], rot[3]);
            return r;
        }

        /// <summary>The item's attach point, or null for an item that is not an attachment.</summary>
        static Transform AttachPointOf(TubeKitItem root)
        {
            if (root.kind != ItemKind.Attachment) return null;
            var ap = root.GetComponentInChildren<TubeKitAttachPoint>(true);
            return ap != null ? ap.transform : root.transform;
        }

        /// <summary>The grab point's turn in the item root's frame.</summary>
        internal static Quaternion TurnOf(TubeKitGrabPoint g, TubeKitItem root) => Quaternion.Inverse(root.transform.rotation) * g.transform.rotation;

        /// <summary>True when the grab point is turned as the game's, within a tenth of a degree.</summary>
        internal static bool Turned(TubeKitGrabPoint g, TubeKitItem root, Result r) => r != null && r.Why == null && Quaternion.Angle(TurnOf(g, root), r.Rot) < 0.1f;

        /// <summary>The grab point turned as the game's, in one undo step. Its place stays.</summary>
        internal static void Apply(TubeKitGrabPoint g, TubeKitItem root, Result r)
        {
            if (r == null || r.Why != null) return;
            Undo.RecordObject(g.transform, Label);
            g.transform.rotation = TopRoundHandle.Tidy(root.transform.rotation * r.Rot);
            PrefabUtility.RecordPrefabInstancePropertyModifications(g.transform);
            EditorUtility.SetDirty(g.transform);
        }

        static string Vec(Vector3 v) =>
            v.x.ToString("0.####", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.####", CultureInfo.InvariantCulture) + ", " + v.z.ToString("0.####", CultureInfo.InvariantCulture);

        /// <summary>The line about the game's grab point.</summary>
        internal static string Line(Result r) =>
            "The game's grab point: " + Vec(r.Pos) + ", turned " + Vec(OptionalDrawer.Angles(r.Rot)) + (r.FromAttach ? ", from the attach point." : ".");

        /// <summary>The text Copy puts on the clipboard: the place and the turn in degrees.</summary>
        internal static string CopyText(Result r) => Vec(r.Pos) + "  " + Vec(OptionalDrawer.Angles(r.Rot));

        /// <summary>On TubeKit Grab Point's inspector, with Copy From set: the game's grab point, Copy, and the button.</summary>
        internal static void Gui(TubeKitGrabPoint g, TubeKitItem root)
        {
            var r = Ui.Try(() => Of(g, root), null);
            if (r == null) return;
            if (r.Why != null)
            {
                PartGui.Help(r.Why);
                if (r.ReadHands)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        string id = r.GameItem;
                        HandRun.Button(() => new System.Collections.Generic.List<string> { id }, GUILayout.Width(110f));
                    }
                return;
            }
            PartGui.Help(Line(r));
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Copy", "Copies the game's grab point's place and turn."), GUILayout.Width(60f)))
                    EditorGUIUtility.systemCopyBuffer = CopyText(r);
                using (new EditorGUI.DisabledScope(Turned(g, root, r)))
                    if (GUILayout.Button(new GUIContent(Label, Tip), GUILayout.Width(150f))) Apply(g, root, r);
            }
        }
    }
}
