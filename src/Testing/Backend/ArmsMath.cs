// The Unity-free part of SelfTestArms: the argument checks, the hooks' table, what the hooks record during one call,
// and the report made from it. Plain .NET, so tests\testing\test_arms.py runs it without the game.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace TubeKit.Backend
{
    internal static class ArmsMath
    {
        internal const int MaxShots = 1000;
        internal const float MaxHold = 60f;

        /// <summary>the mean, 0 for an empty list</summary>
        internal static float Mean(IList<float> values)
        {
            if (values == null || values.Count == 0) return 0f;
            double sum = 0;
            foreach (var v in values) sum += v;
            return (float)(sum / values.Count);
        }

        /// <summary>rounds a minute from the times of the shots in seconds: 60 over the mean gap. 0 for fewer than two shots</summary>
        internal static float RoundsPerMinute(IList<float> times)
        {
            if (times == null || times.Count < 2) return 0f;
            double span = times[times.Count - 1] - times[0];
            if (!(span > 0)) return 0f;
            return (float)(60.0 * (times.Count - 1) / span);
        }

        /// <summary>
        /// each shot's bolt peak: the largest bolt position among the samples from its shot's time up to the next shot's
        /// (the last one: to the end). A shot with no sample in its span gets none, so the list may be shorter
        /// </summary>
        internal static List<float> ShotPeaks(IList<float> fireTimes, IList<float> sampleTimes, IList<float> samplePos)
        {
            var peaks = new List<float>();
            if (fireTimes == null || sampleTimes == null || samplePos == null) return peaks;
            int n = Math.Min(sampleTimes.Count, samplePos.Count);
            for (int i = 0; i < fireTimes.Count; i++)
            {
                float from = fireTimes[i];
                float to = i + 1 < fireTimes.Count ? fireTimes[i + 1] : float.PositiveInfinity;
                float best = -1f;
                bool any = false;
                for (int k = 0; k < n; k++)
                {
                    float t = sampleTimes[k];
                    if (t < from || t >= to || samplePos[k] < 0f) continue;
                    if (!any || samplePos[k] > best) best = samplePos[k];
                    any = true;
                }
                if (any) peaks.Add(best);
            }
            return peaks;
        }

        /// <summary>whether two values are within a fraction of the first: |b - a| &lt;= fraction * |a|. False when a is 0</summary>
        internal static bool Within(float a, float b, float fraction) =>
            a != 0f && !float.IsNaN(a) && !float.IsNaN(b) && Math.Abs(b - a) <= fraction * Math.Abs(a);

        // ---------------------------------------------------------------------------------------------- argument checks
        /// <summary>null when fine, else a sentence</summary>
        internal static string ShotsArg(int shots) =>
            shots < 1 || shots > MaxShots ? $"shots must be from 1 to {MaxShots}, not {shots}." : null;

        internal static string HoldArg(float seconds) =>
            float.IsNaN(seconds) || seconds <= 0f || seconds > MaxHold
                ? $"the hold must be more than 0 and at most {MaxHold.ToString("F0", CultureInfo.InvariantCulture)} seconds, not {seconds.ToString(CultureInfo.InvariantCulture)}."
                : null;

        internal static string LimitArg(float seconds) =>
            float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f
                ? $"the time limit must be a number of seconds above 0, not {seconds.ToString(CultureInfo.InvariantCulture)}."
                : null;

        internal static string CountArg(int count) =>
            count < -1 ? $"count must be -1 (full) or 0 or more, not {count}." : null;

        internal static string RoundIdArg(string id) =>
            string.IsNullOrWhiteSpace(id) ? "no round ID was given." : null;

        /// <summary>the sentences that are not empty, each ending in a period, joined by spaces. Null when none</summary>
        internal static string Join(IEnumerable<string> parts)
        {
            var list = new List<string>();
            if (parts != null)
                foreach (var p in parts)
                {
                    if (string.IsNullOrWhiteSpace(p)) continue;
                    string s = p.Trim();
                    list.Add(s.EndsWith(".", StringComparison.Ordinal) ? s : s + ".");
                }
            return list.Count == 0 ? null : string.Join(" ", list);
        }

        /// <summary>the report of one Fire or FireAutomatic call, made from what the hooks recorded</summary>
        internal static ShotReport Report(int asked, ArmsCapture c, int roundsLeft, bool heldOpen, float moved, bool automatic, IEnumerable<string> problems)
        {
            var r = new ShotReport { ShotsAsked = asked, RoundsLeft = roundsLeft, BoltHeldOpen = heldOpen, MovedMeters = moved };
            var all = new List<string>();
            if (problems != null) all.AddRange(problems);
            if (c != null)
            {
                c.EndFire(false);
                r.ShotsFired = c.ShotTimes.Count;
                r.DryPulls = c.DryPulls;
                r.Velocities.AddRange(c.Speeds);
                r.CasesEjected = c.Cases;
                r.Peaks.AddRange(ShotPeaks(c.ShotTimes, c.SampleTimes, c.SamplePos));
                if (automatic) r.RoundsPerMinute = RoundsPerMinute(c.ShotTimes);
                if (c.FireErrors.Count > 0)
                    all.Add($"The game's own firing threw {c.FireErrors.Count} time(s), first {c.FireErrors[0]}");
            }
            r.Problem = Join(all);
            return r;
        }
    }

    /// <summary>what the hooks record during one Fire or FireAutomatic call, for one gun</summary>
    internal sealed class ArmsCapture
    {
        internal object Gun { get; set; }
        /// <summary>each time the game fired the gun's chamber, a projectile or not</summary>
        internal readonly List<float> FireTimes = new List<float>();
        /// <summary>each firing after which a projectile left the gun: the shots</summary>
        internal readonly List<float> ShotTimes = new List<float>();
        /// <summary>firings with no projectile (a hammer on an empty or spent chamber)</summary>
        internal int DryFires;
        /// <summary>pulls after which no projectile left. Set by the caller, which knows the pulls</summary>
        internal int DryPulls;
        bool pending;
        int speedsAtFire;
        float fireTime;

        /// <summary>the game starts firing the chamber</summary>
        internal void BeginFire(float time)
        {
            EndFire(false);
            FireTimes.Add(time);
            pending = true;
            speedsAtFire = Speeds.Count;
            fireTime = time;
        }

        /// <summary>
        /// the firing ended: a shot when a projectile left during it, else a dry firing. countAll counts it as a shot
        /// anyway, for a game build whose projectiles cannot be seen
        /// </summary>
        internal void EndFire(bool countAll)
        {
            if (!pending) return;
            pending = false;
            if (countAll || Speeds.Count > speedsAtFire) ShotTimes.Add(fireTime);
            else DryFires++;
        }
        internal readonly List<float> Speeds = new List<float>();
        internal readonly List<string> FireErrors = new List<string>();
        internal readonly List<float> SampleTimes = new List<float>();
        internal readonly List<float> SamplePos = new List<float>();
        internal int Cases;
        /// <summary>the farthest the gun was from where it started, at a sample, in meters</summary>
        internal float MaxDrift;

        internal void Drift(float meters)
        {
            if (meters > MaxDrift) MaxDrift = meters;
        }

        internal void Sample(float time, float pos)
        {
            if (pos < 0f || SampleTimes.Count >= 200000) return;
            SampleTimes.Add(time);
            SamplePos.Add(pos);
        }
    }

    /// <summary>the hooks of SelfTestArms by feature name: applied, or why not. Nothing is applied before the first use</summary>
    internal sealed class ArmsHookTable
    {
        readonly Dictionary<string, string> reasons = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>records a hook: reason null when it went in</summary>
        internal void Set(string name, string reason)
        {
            if (string.IsNullOrEmpty(name)) return;
            lock (reasons) reasons[name] = reason;
        }

        internal bool Known(string name)
        {
            lock (reasons) return name != null && reasons.ContainsKey(name);
        }

        internal bool Ok(string name)
        {
            lock (reasons) return name != null && reasons.TryGetValue(name, out var r) && r == null;
        }

        /// <summary>null when every hook named went in, else one sentence for each that did not</summary>
        internal string Problem(params string[] names)
        {
            var list = new List<string>();
            if (names != null)
                foreach (var n in names)
                {
                    string r;
                    bool known;
                    lock (reasons) known = reasons.TryGetValue(n, out r);
                    if (!known) list.Add($"The hook {n} was not applied");
                    else if (r != null) list.Add($"The hook {n} is not available on this game build ({r.TrimEnd('.')})");
                }
            return ArmsMath.Join(list);
        }
    }

    /// <summary>reference equality, for the game's objects as dictionary keys</summary>
    internal sealed class RefComparer : IEqualityComparer<object>
    {
        internal static readonly RefComparer Instance = new RefComparer();
        public new bool Equals(object a, object b) => ReferenceEquals(a, b);
        public int GetHashCode(object o) => o == null ? 0 : RuntimeHelpers.GetHashCode(o);
    }
}
