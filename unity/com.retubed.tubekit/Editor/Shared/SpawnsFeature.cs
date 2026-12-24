// COPY of src\Levels\Features\Spawns\SpawnsFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "spawns": what the game places in a level when it loads, or when a signal starts it, such as a game
// item, an item of the same package, or an enemy. This is its part of levels.json, shared by every reader
// (LevelFeature.cs). The game's part is SpawnsFeature.Game.cs, TubeKit for Unity's is
// Editor\Levels\Features\SpawnsFeature.Editor.cs, the Python validator's is python\tubekit_py\levelfeatures\spawns.py.
//
// A level's field: "spawns", a list of at most 256. Each spawn has
//   kind     the kind's word (SpawnKind.cs): "item", "enemy", or a later kind's
//   pos      3 numbers, level space
//   rot      4 numbers, a rotation of length 1, default none
//   starts   "load" (default) or "signal"
//   node     the index of the node of the spawn's object: what a signal names. Required with "signal"
// and its kind's own fields. A spawn that waits is started by a listener of the motion feature with the action word
// "spawn" on its node (SignalWords). A kind this TubeKit does not know is left out with a warning, so a newer writer's level
// still loads. A spawn whose kind finds it unusable (an item of the package that items.json does not have) is left out
// with a warning too. A broken field is a mistake, and the level is left out.
//
// minReader stays 1: a TubeKit that does not know spawns builds the level without them, as before.
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed partial class SpawnsFeature : LevelFeature
    {
        internal override string Name => "spawns";
        internal override int Order => 400;

        /// <summary>the most spawns a level has</summary>
        internal const int MostSpawns = 256;

        internal const string StartsOnLoad = "load", StartsOnSignal = "signal";
        internal static readonly string[] StartWords = { StartsOnLoad, StartsOnSignal };

        /// <summary>
        /// the action word of a TubeKit On Signal that starts the spawns waiting on its node. The motion feature reads it
        /// in a level's listeners (LevelFeature.SignalWords) and hands it back in the game (LevelMotion.AddAction)
        /// </summary>
        internal const string DoSpawn = "spawn";
        static readonly string[] OwnSignalWords = { DoSpawn };

        internal override string[] SignalWords => OwnSignalWords;

        internal override void ReadLevel(LevelRead r, JValue level, LvlLevel l)
        {
            var part = new SpawnsPart();
            l.Parts.Set(part);
            var list = LevelReader.OptList(level, "spawns", "spawns");
            if (list.Count > MostSpawns) throw new LevelReader.Mistake("spawns", "a level has at most " + MostSpawns + " spawns.");
            for (int k = 0; k < list.Count; k++)
            {
                var s = Spawn(r, list[k], k);
                if (s != null) part.List.Add(s);
            }
        }

        static LvlSpawn Spawn(LevelRead r, JValue v, int index)
        {
            string p = "spawns[" + index + "]";
            LevelReader.Obj(v, p);
            string word = LevelReader.ReqText(v, "kind", p + ".kind");
            var kind = SpawnKinds.Of(word);
            if (kind == null)
            {
                r.Warn(p + ".kind", "\"" + word + "\" is not a kind of spawn this TubeKit knows, so the spawn is left out.");
                return null;
            }
            var s = new LvlSpawn { Index = index, Kind = kind };
            s.Pos = LevelReader.ReqVec(v, "pos", p + ".pos", 3);
            s.Rot = LevelReader.OptRot(v, "rot", p + ".rot", s.Rot);
            var st = v.Get("starts");
            if (st != null && !st.IsNull) s.Starts = LevelReader.Enum(st, p + ".starts", StartWords);
            var nv = v.Get("node");
            if (nv != null && !nv.IsNull) s.Node = LevelReader.Int(nv, p + ".node", 0, int.MaxValue);
            else if (s.WaitsForSignal) throw new LevelReader.Mistake(p + ".node", "is required when starts is signal.");
            return kind.Read(r, v, p, s) ? s : null;
        }

        internal override void CheckLevel(LevelRead r, LvlLevel l)
        {
            var part = l.Parts.Get<SpawnsPart>();
            if (part == null) return;
            foreach (var s in part.List)
                if (s.Node.HasValue && s.Node.Value >= l.Nodes.Count)
                    throw new LevelReader.Mistake(s.Path + ".node", "the level has no node " + s.Node.Value + ".");
            foreach (var k in SpawnKinds.All)
            {
                var mine = part.List.FindAll(s => s.Kind == k);
                k.Check(r, l, mine);
            }
        }

        internal override string Digest(LvlLevel l)
        {
            var part = l.Parts.Get<SpawnsPart>();
            if (part == null || part.List.Count == 0) return null;
            var sb = new StringBuilder();
            sb.Append(part.List.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var s in part.List)
            {
                sb.Append("; ").Append(s.Index.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(s.Kind.Word).Append(' ')
                  .Append(s.Node.HasValue ? s.Node.Value.ToString(CultureInfo.InvariantCulture) : "-").Append(' ').Append(s.Starts).Append(' ')
                  .Append(Vec(s.Pos)).Append(' ').Append(Vec(s.Rot)).Append(' ').Append(s.Kind.Digest(s));
            }
            return sb.ToString();
        }

        /// <summary>the level's spawns as read, never null</summary>
        internal static List<LvlSpawn> Of(LvlLevel l)
        {
            var p = l != null ? l.Parts.Get<SpawnsPart>() : null;
            return p != null ? p.List : new List<LvlSpawn>();
        }

        /// <summary>
        /// a full content ID as a spawn names it: extref:// and something after it, with no space at either end and no
        /// control character. Spaces inside are the game's own: "extref://footlong.base/Sosig Spawn Gun",
        /// "extref://footlong.base/SosigProfile/Melee Test"
        /// </summary>
        internal static bool IsContentId(string id)
        {
            if (id == null || !id.StartsWith("extref://", System.StringComparison.Ordinal) || id.Length <= 9) return false;
            if (id[id.Length - 1] == ' ' || id[9] == ' ') return false;
            foreach (char c in id) if (c < ' ') return false;
            return true;
        }

        /// <summary>a number as the offline test's digest writes it: rounded to 5 places, no trailing zeros</summary>
        internal static string Num(float f)
        {
            double v = System.Math.Round((double)f, 5);
            return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
        }

        internal static string Vec(float[] a)
        {
            var parts = new string[a.Length];
            for (int k = 0; k < a.Length; k++) parts[k] = Num(a[k]);
            return "(" + string.Join(" ", parts) + ")";
        }
    }

    /// <summary>what the spawns feature read of a level</summary>
    internal sealed class SpawnsPart
    {
        internal readonly List<LvlSpawn> List = new List<LvlSpawn>();
    }
}
