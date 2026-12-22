// COPY of src\Items\Backend\Hands\HandJoints.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// TubeKit's own names of the hand's 26 joints, in the game's joint order (HandPose.BoneIndex), with each joint's parent
// and finger, and the game's mirror rule. Plain .NET, no game or Unity type: the hand sheet, the package format, the
// run time of hand shapes, the readers, and TubeKit for Unity all name joints from here (docs\HAND_SHEET.md lists them).
//
// A joint's index is the game's bone index, so Names[i] is the joint the game's HandPose holds at i. The thumb has four
// joints and each finger five, tips included: thumb1 is the game's ThumbMetacarpal, thumb4 its ThumbTip, index1 the
// IndexMetacarpal, index5 the IndexTip. The palm and the wrist come first, as in the game.
namespace TubeKit.Backend
{
    internal static class HandJoints
    {
        internal const int Count = 26;
        internal const int Palm = 0, Wrist = 1;

        /// <summary>TubeKit's joint names, by the game's bone index</summary>
        internal static readonly string[] Names =
        {
            "palm", "wrist",
            "thumb1", "thumb2", "thumb3", "thumb4",
            "index1", "index2", "index3", "index4", "index5",
            "middle1", "middle2", "middle3", "middle4", "middle5",
            "ring1", "ring2", "ring3", "ring4", "ring5",
            "little1", "little2", "little3", "little4", "little5",
        };

        /// <summary>the game's names of the same joints (HandPose.BoneIndex), by index</summary>
        internal static readonly string[] GameNames =
        {
            "Palm", "Wrist",
            "ThumbMetacarpal", "ThumbProximal", "ThumbDistal", "ThumbTip",
            "IndexMetacarpal", "IndexProximal", "IndexIntermediate", "IndexDistal", "IndexTip",
            "MiddleMetacarpal", "MiddleProximal", "MiddleIntermediate", "MiddleDistal", "MiddleTip",
            "RingMetacarpal", "RingProximal", "RingIntermediate", "RingDistal", "RingTip",
            "LittleMetacarpal", "LittleProximal", "LittleIntermediate", "LittleDistal", "LittleTip",
        };

        /// <summary>each joint's parent index, -1 for the wrist (its place is in the grab point's frame), as
        /// HandPose.BoneParentIndices gives them: the palm and every finger's first joint hang from the wrist</summary>
        internal static readonly int[] Parents =
        {
            1, -1,
            1, 2, 3, 4,
            1, 6, 7, 8, 9,
            1, 11, 12, 13, 14,
            1, 16, 17, 18, 19,
            1, 21, 22, 23, 24,
        };

        /// <summary>the fingers, as a blend's mask names its parts. The palm and the wrist are "palm"</summary>
        internal static readonly string[] FingerNames = { "palm", "thumb", "index", "middle", "ring", "little" };

        /// <summary>each joint's finger, an index into FingerNames</summary>
        internal static readonly int[] Fingers =
        {
            0, 0,
            1, 1, 1, 1,
            2, 2, 2, 2, 2,
            3, 3, 3, 3, 3,
            4, 4, 4, 4, 4,
            5, 5, 5, 5, 5,
        };

        /// <summary>
        /// the game's mirror rule, as it mirrors one hand onto the other: a joint's place relative to its parent, of the
        /// same index, with the position's components multiplied by MirrorPosition and the rotation's [x, y, z, w] by
        /// MirrorRotation (x negated, then y and z negated)
        /// </summary>
        internal static readonly float[] MirrorPosition = { -1f, 1f, 1f };
        internal static readonly float[] MirrorRotation = { 1f, -1f, -1f, 1f };

        /// <summary>a joint's index by TubeKit's name or the game's name, or -1</summary>
        internal static int IndexOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < Count; i++)
                if (Names[i] == name || GameNames[i] == name) return i;
            return -1;
        }

        internal static string NameOf(int index) => index >= 0 && index < Count ? Names[index] : null;

        internal static string FingerOf(int index) => index >= 0 && index < Count ? FingerNames[Fingers[index]] : null;
    }
}
