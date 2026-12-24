// The hand tool's clipboard of one pose: the drawn hand of one shape (the main shape or a state at 1), for one hand,
// each joint against its parent and the wrist in its grab point's frame. Copy Pose fills it and Paste Pose reads it, on
// any shape of any hand shapes: the pasted hand sits on the target grip as the copied hand sat on its own, whichever
// way each grab point is turned. Kept for the Unity session (SessionState), so it survives selecting another object.
using System;
using System.Globalization;
using System.Text;
using UnityEditor;

namespace TubeKit.Unity.Editor
{
    internal static class PoseClipboard
    {
        const string Key = "TubeKit.Hands.PoseClipboard";

        internal sealed class Entry
        {
            internal HandPose Pose;
            internal bool Left;
            /// <summary>The shape it was copied from: "main" or a blend ID.</summary>
            internal string Shape = "";
        }

        /// <summary>Puts a pose on the clipboard.</summary>
        internal static void Set(HandPose pose, bool left, string shape)
        {
            if (pose == null) return;
            var b = new StringBuilder();
            b.Append(left ? "L" : "R").Append('|').Append(shape ?? "").Append('|');
            for (int i = 0; i < HandPose.Count; i++)
            {
                var p = pose.Pos[i];
                var q = pose.Rot[i];
                foreach (double v in new[] { p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W })
                    b.Append(v.ToString("R", CultureInfo.InvariantCulture)).Append(' ');
            }
            SessionState.SetString(Key, b.ToString());
        }

        /// <summary>The pose on the clipboard, or null.</summary>
        internal static Entry Get()
        {
            string s = SessionState.GetString(Key, "");
            if (string.IsNullOrEmpty(s)) return null;
            var parts = s.Split('|');
            if (parts.Length != 3) return null;
            var nums = parts[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (nums.Length != HandPose.Count * 7) return null;
            var pose = new HandPose();
            for (int i = 0; i < HandPose.Count; i++)
            {
                double N(int k) => double.Parse(nums[i * 7 + k], CultureInfo.InvariantCulture);
                pose.Pos[i] = new V3(N(0), N(1), N(2));
                pose.Rot[i] = new Q4(N(3), N(4), N(5), N(6)).Normalized;
            }
            return new Entry { Pose = pose, Left = parts[0] == "L", Shape = parts[1] };
        }

        /// <summary>Empties the clipboard.</summary>
        internal static void Clear() => SessionState.EraseString(Key);

        /// <summary>The menu's words for what Paste Pose pastes: "Paste Pose (TRIGGER_PRESS, right)".</summary>
        internal static string PasteLabel(Entry e) =>
            e == null ? "Paste Pose" : "Paste Pose (" + (e.Shape == HandShape.Main ? "Main" : e.Shape) + ", " + HandData.Side(e.Left) + ")";
    }
}
