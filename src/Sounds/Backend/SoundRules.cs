// Which replacement a sound gets as it plays: the sound's key, what it plays on (its item, the level, the surface it
// hit, the voice line), and the choice between the replacements that fit. Unity-free and game-free: the offline test
// (tests\sounds\) runs it on .NET.
//
// The choice: a replacement fits when every scope it names fits (items, levels, surfaces, line). Of those that fit, the
// one with the most kinds of scope wins, then the higher priority, then the one registered last. Two that tie on kinds
// and priority from different mods make one warning per session that names both.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TubeKit.Backend
{
    /// <summary>
    /// A sound's identity in the game's sound system: its 16-byte ID as four whole numbers, laid out as the sound
    /// system's own GUID struct holds them (the Windows GUID layout of System.Guid.ToByteArray).
    /// </summary>
    internal struct SoundKey : IEquatable<SoundKey>
    {
        internal readonly int A, B, C, D;

        internal SoundKey(int a, int b, int c, int d) { A = a; B = b; C = c; D = d; }

        internal bool IsEmpty => A == 0 && B == 0 && C == 0 && D == 0;

        public bool Equals(SoundKey o) => A == o.A && B == o.B && C == o.C && D == o.D;
        public override bool Equals(object obj) => obj is SoundKey k && Equals(k);
        public override int GetHashCode() => unchecked(((A * 397) ^ B) * 397 ^ (C * 31 + D));

        /// <summary>"{01234567-89ab-cdef-0123-456789abcdef}" -> the key, or false</summary>
        internal static bool TryParse(string text, out SoundKey key)
        {
            key = default;
            if (!SoundFile.IsGuid(text)) return false;
            if (!System.Guid.TryParse(text, out var g)) return false;
            var b = g.ToByteArray();
            key = new SoundKey(BitConverter.ToInt32(b, 0), BitConverter.ToInt32(b, 4), BitConverter.ToInt32(b, 8), BitConverter.ToInt32(b, 12));
            return true;
        }

        public override string ToString()
        {
            var b = new byte[16];
            Array.Copy(BitConverter.GetBytes(A), 0, b, 0, 4);
            Array.Copy(BitConverter.GetBytes(B), 0, b, 4, 4);
            Array.Copy(BitConverter.GetBytes(C), 0, b, 8, 4);
            Array.Copy(BitConverter.GetBytes(D), 0, b, 12, 4);
            return new System.Guid(b).ToString("B");
        }
    }

    /// <summary>what a sound plays on, as far as the game says when it plays it</summary>
    internal sealed class SoundContext
    {
        internal string Item;        // the content ID of the item it plays on, or null
        internal string Level;       // the content ID of the level, or null
        internal string Surface;     // an impact's surface sound name, or null
        internal string Line;        // a voice line's key, or null
    }

    /// <summary>one registered replacement, as the rule set holds it</summary>
    internal sealed class SoundRule
    {
        internal SoundSpec Spec;
        internal string ModName;
        internal string ModModule;               // the mod's content module, for own:<id>
        internal Func<string, string> OwnItem;   // own:<id> -> the content ID of the mod's item, or null
        internal long Order;                     // registration order, later is higher
        internal bool On = true;                 // the handle is enabled and the mod is not off
        internal object Owner;                   // the game side's state of the rule
        internal int LastPick = -1;
        internal Random Rng;

        /// <summary>a random file index, not the one before when there are more than two</summary>
        internal int PickFile(int count)
        {
            if (count <= 1) return 0;
            if (Rng == null) Rng = new Random(unchecked((int)Order * 7919 + Environment.TickCount));
            int i = Rng.Next(count);
            if (count > 2 && i == LastPick) i = (i + 1 + Rng.Next(count - 1)) % count;
            LastPick = i;
            return i;
        }

        internal float Pick(float min, float max)
        {
            if (max <= min) return min;
            if (Rng == null) Rng = new Random(unchecked((int)Order * 7919 + Environment.TickCount));
            return min + (float)Rng.NextDouble() * (max - min);
        }
    }

    internal static class SoundRules
    {
        internal const string GameModule = "footlong.base";

        /// <summary>true when every scope the rule names fits the context</summary>
        internal static bool Fits(SoundRule r, SoundContext c)
        {
            var s = r.Spec;
            if (s.Line != null && (c.Line == null || !string.Equals(s.Line, c.Line, StringComparison.Ordinal))) return false;
            if (s.Surfaces.Count > 0)
            {
                if (c.Surface == null) return false;
                bool any = false;
                foreach (var x in s.Surfaces) if (string.Equals(x, c.Surface, StringComparison.OrdinalIgnoreCase)) { any = true; break; }
                if (!any) return false;
            }
            if (s.Levels.Count > 0)
            {
                if (c.Level == null) return false;
                bool any = false;
                foreach (var x in s.Levels) if (LevelIs(c.Level, x)) { any = true; break; }
                if (!any) return false;
            }
            if (s.Items.Count > 0)
            {
                if (c.Item == null) return false;
                bool any = false;
                foreach (var x in s.Items) if (ItemIs(c.Item, x, r)) { any = true; break; }
                if (!any) return false;
            }
            return true;
        }

        /// <summary>an item's content ID against a rule's name for it: own:&lt;id&gt;, a content ID, or a game item's ID</summary>
        internal static bool ItemIs(string contentId, string asked, SoundRule r)
        {
            if (string.IsNullOrEmpty(contentId) || string.IsNullOrEmpty(asked)) return false;
            if (asked.StartsWith("own:", StringComparison.Ordinal))
            {
                string id = asked.Substring(4);
                string own = r?.OwnItem?.Invoke(id);
                if (own != null && string.Equals(own, contentId, StringComparison.OrdinalIgnoreCase)) return true;
                return r?.ModModule != null && string.Equals(contentId, "extref://" + r.ModModule + "/Item/" + id, StringComparison.OrdinalIgnoreCase);
            }
            if (asked.StartsWith("extref://", StringComparison.Ordinal)) return string.Equals(contentId, asked, StringComparison.OrdinalIgnoreCase);
            string game = "extref://" + GameModule + "/";
            if (!contentId.StartsWith(game, StringComparison.OrdinalIgnoreCase)) return false;
            string rest = contentId.Substring(game.Length);
            if (string.Equals(rest, asked, StringComparison.OrdinalIgnoreCase)) return true;
            int slash = rest.LastIndexOf('/');
            return slash >= 0 && asked.IndexOf('/') < 0 && string.Equals(rest.Substring(slash + 1), asked, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>a level's content ID against a rule's name for it: a content ID, or the last part of one</summary>
        internal static bool LevelIs(string contentId, string asked)
        {
            if (string.IsNullOrEmpty(contentId) || string.IsNullOrEmpty(asked)) return false;
            if (string.Equals(contentId, asked, StringComparison.OrdinalIgnoreCase)) return true;
            if (asked.StartsWith("extref://", StringComparison.Ordinal)) return false;
            string tail = contentId;
            int slash = contentId.LastIndexOf('/');
            if (slash >= 0) tail = contentId.Substring(slash + 1);
            if (string.Equals(tail, asked, StringComparison.OrdinalIgnoreCase)) return true;
            return contentId.EndsWith("/" + asked, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// the rule a sound gets, or null for the game's own sound. tie gets the two rules of different mods that tied
        /// for first, else nulls
        /// </summary>
        internal static SoundRule Choose(IList<SoundRule> rules, SoundContext c, out SoundRule tieA, out SoundRule tieB)
        {
            tieA = tieB = null;
            SoundRule best = null;
            SoundRule second = null;
            if (rules == null) return null;
            for (int i = 0; i < rules.Count; i++)
            {
                var r = rules[i];
                if (r == null || !r.On || r.Spec == null || !r.Spec.Valid || !Fits(r, c)) continue;
                if (best == null || Better(r, best)) { second = best; best = r; }
                else if (second == null || Better(r, second)) second = r;
            }
            if (best != null && second != null && best.Spec.Specificity == second.Spec.Specificity && best.Spec.Priority == second.Spec.Priority &&
                !string.Equals(best.ModName, second.ModName, StringComparison.Ordinal))
            {
                tieA = best;
                tieB = second;
            }
            return best;
        }

        /// <summary>more kinds of scope, then the higher priority, then registered later</summary>
        internal static bool Better(SoundRule a, SoundRule b)
        {
            if (a.Spec.Specificity != b.Spec.Specificity) return a.Spec.Specificity > b.Spec.Specificity;
            if (a.Spec.Priority != b.Spec.Priority) return a.Spec.Priority > b.Spec.Priority;
            return a.Order > b.Order;
        }

        /// <summary>"G17Gen3" for a game item, the full content ID for anything else, as a rule names it</summary>
        internal static string ItemName(string contentId)
        {
            if (string.IsNullOrEmpty(contentId)) return null;
            string game = "extref://" + GameModule + "/";
            return contentId.StartsWith(game, StringComparison.OrdinalIgnoreCase) ? contentId.Substring(game.Length) : contentId;
        }

        /// <summary>the volume of an impact the game says hit with this intensity: from a fifth at 0 to full at 1</summary>
        internal static float ImpactVolume(float intensity)
        {
            if (float.IsNaN(intensity)) return 1f;
            if (intensity < 0f) intensity = 0f;
            if (intensity > 1f) intensity = 1f;
            return 0.2f + 0.8f * intensity;
        }

        /// <summary>the one log line of a sound heard, for the sound names switch</summary>
        internal static string HeardLine(string sound, SoundContext c, string replacedBy)
        {
            var parts = new List<string> { "sound " + sound };
            if (c?.Item != null) parts.Add("on " + ItemName(c.Item));
            if (c?.Surface != null) parts.Add("surface " + c.Surface);
            if (c?.Line != null) parts.Add("line " + c.Line);
            string s = string.Join(", ", parts.ToArray());
            return replacedBy != null ? s + " (replaced by " + replacedBy + ")" : s;
        }

        internal static string Seconds(double s) => s < 0 ? "unknown" : s.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
