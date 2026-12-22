// The probe's suites, one per question, run one at a time. Each starts in the Hub (TubeKit's default) and writes
// <suite>_results.json beside the self-test's own results, plus the files named below. The files describe the lead's
// own game: they stay in the output folder and are never committed.
//   rig      the drawn hands: bones, renderers, meshes and what of them code can read, glove items, colliders
//   shapes   every grab point of five items and every hand shape they use, with all numbers
//   picture  the right and left hands put on a spawned G17's grips by code, pictured, then the other glove look
//   build    a hand shape made in code, given to the spawned G17's main grip, pictured, then undone
// Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using XRHand = Footlong.Input.XRHand;

namespace TubeKitHandProbe
{
    public partial class HandProbe
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("rig", RigSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("shapes", ShapesSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("picture", PictureSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("build", BuildSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
        }
    }

    /// <summary>the player's hands as the game holds them</summary>
    internal static class Hands
    {
        public static readonly XRHand[] Both = { XRHand.Left, XRHand.Right };

        public static Player Player => Singleton<Player>.I;

        public static InteractionHand Interaction(XRHand h)
        {
            var p = Player;
            return p != null ? p.GetInteractionHand(h) : null;
        }

        public static HandAnimator Animator(XRHand h)
        {
            var ih = Interaction(h);
            return ih != null ? ih.animator : null;
        }

        /// <summary>the head camera, found as TubeKit's picture finds it: its culling mask is the picture's</summary>
        public static Camera HeadCamera()
        {
            var p = Player;
            if (p != null && p.Head != null)
            {
                var c = p.Head.GetComponent<Camera>();
                if (c == null) c = p.Head.GetComponentInChildren<Camera>();
                if (c != null) return c;
            }
            return Camera.main;
        }

        public static string BoneName(int i) => i >= 0 && i < 26 ? ((HandPose.BoneIndex)i).ToString() : "(none)";

        public static int Parent(int i) => HandPose.BoneParentIndices.GetParentIndex(i);

        /// <summary>the game's mirror rule, as HandAnimator.MimicPlayerHand applies it to bone locals</summary>
        public static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
        public static Quaternion Mirror(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);

        public static float Angle(Quaternion a, Quaternion b)
        {
            float d = Mathf.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w);
            float na = Mathf.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z + a.w * a.w), nb = Mathf.Sqrt(b.x * b.x + b.y * b.y + b.z * b.z + b.w * b.w);
            if (na < 1e-6f || nb < 1e-6f) return float.NaN;
            d /= na * nb;
            return 2f * Mathf.Acos(Mathf.Clamp01(d)) * Mathf.Rad2Deg;
        }

        public static Vector3[] RestPositions(XRHand h) => h == XRHand.Left ? HandPose.defaultPositionsLeft : HandPose.defaultPositionsRight;
        public static Quaternion[] RestRotations(XRHand h) => h == XRHand.Left ? HandPose.defaultRotationsLeft : HandPose.defaultRotationsRight;

        /// <summary>the glove switcher that dresses the player's own two hand animators, or null; all of them in the second value</summary>
        public static GloveSwitcher Switcher(out List<GloveSwitcher> all)
        {
            all = UnityEngine.Object.FindObjectsByType<GloveSwitcher>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
            var l = Animator(XRHand.Left);
            var r = Animator(XRHand.Right);
            foreach (var s in all)
            {
                var sl = R.Get(s, "handAnimLeft") as HandAnimator;
                var sr = R.Get(s, "handAnimRight") as HandAnimator;
                if (sl == l && sr == r && l != null) return s;
            }
            foreach (var s in all)
                if (R.Get(s, "handAnimRight") as HandAnimator == r && r != null) return s;
            return null;
        }

        /// <summary>a hand shape's numbers with the bone names</summary>
        public static J Pose(HandPose p)
        {
            if (p == null) return null;
            var j = new J { ["hand"] = p.hand.ToString(), ["valid"] = HandPose.Valid(p) };
            var bones = j.Arr("bones");
            int n = Mathf.Min(p.bonePositions?.Length ?? 0, p.boneRotations?.Length ?? 0);
            for (int i = 0; i < n; i++)
                bones.Add(new J
                {
                    ["i"] = i, ["bone"] = BoneName(i), ["pos"] = Json.V(p.bonePositions[i]), ["rot"] = Json.Q(p.boneRotations[i]),
                    ["euler"] = Json.V(p.boneRotations[i].eulerAngles),
                });
            return j;
        }

        /// <summary>the drawn bones' local rotations, for a check of motion between frames</summary>
        public static Quaternion[] LocalRotations(Transform[] bones)
        {
            var q = new Quaternion[bones?.Length ?? 0];
            for (int i = 0; i < q.Length; i++) q[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            return q;
        }

        public static Vector3[] LocalPositions(Transform[] bones)
        {
            var v = new Vector3[bones?.Length ?? 0];
            for (int i = 0; i < v.Length; i++) v[i] = bones[i] != null ? bones[i].localPosition : Vector3.zero;
            return v;
        }
    }

    /// <summary>game items by name, as the template prototype finds them</summary>
    internal static class Items
    {
        public const string Base = "extref://footlong.base/";

        public static string Full(string id) => id.StartsWith("extref://") ? id : Base + id;

        public static ItemDef Find(string id)
        {
            ItemDef found = null;
            try
            {
                var dict = typeof(ContentLoadManager).GetField("ReferencableAssetsByExtRef", R.All)?.GetValue(null) as Dictionary<string, ReferencableAsset>;
                if (dict != null && dict.TryGetValue(Full(id), out var a)) found = a as ItemDef;
            }
            catch (Exception) { }
            if (found != null) return found;
            try
            {
                foreach (var d in ContentLoadManager.GetAssetsOfType<ItemDef>())
                    if (d != null && (d.RefId.RefId == Full(id) || d.name == id)) return d;
            }
            catch (Exception) { }
            return null;
        }

        public static string Id(ItemDef d) => d == null ? null : d.RefId.RefId;

        public static string ShownName(ItemDef d)
        {
            try
            {
                if (d != null && d.TryGetProperty<ItemSpawnerDef>(out var sp) && sp != null && R.Get(sp, "_itemName") is string n && n.Length > 0) return n;
            }
            catch (Exception) { }
            return d != null ? d.name : null;
        }
    }

    /// <summary>where a suite works: in front of the player</summary>
    internal sealed class Place
    {
        public Vector3 Head, Fwd, Right;
        public Vector3 Front(float along, float side = 0f, float up = -0.25f) => Head + Fwd * along + Right * side + Vector3.up * up;
        public Quaternion Facing => Quaternion.LookRotation(Fwd, Vector3.up);

        public static Place Now()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var p = new Place();
            p.Head = head != null ? head.position : Vector3.up * 1.6f;
            p.Fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (p.Fwd.sqrMagnitude < 0.5f) p.Fwd = Vector3.forward;
            p.Right = Vector3.Cross(Vector3.up, p.Fwd).normalized;
            return p;
        }
    }
}
