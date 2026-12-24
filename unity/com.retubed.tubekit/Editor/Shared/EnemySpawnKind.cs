// COPY of src\Levels\Features\Spawns\EnemySpawnKind.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The spawn kind "enemy" (SpawnKind.cs): one or more of the game's enemies (Sosigs) of a profile, placed after the view
// fades in, with an idle behavior of the game's own (Guard, Wander, or Patrol), a team, and an optional respawn. Level
// enemies are kept out of vault scene saves, and a vault scene restore brings them back as at load. The game's part is
// EnemySpawnKind.Game.cs, TubeKit for Unity's is Editor\Levels\Features\EnemySpawnKind.Editor.cs, Python's is
// python\tubekit_py\levelfeatures\spawnkinds\enemy.py.
//
// Its fields:
//   id        the Sosig profile's full content ID, required
//   team      "auto" (default: Infected for the Greydog family, Friendly for the Hub's, Hostile for the rest),
//             "hostile", "friendly", or "infected"
//   behavior  "guard" (default), "wander", or "patrol"
//   count     1 to 8, default 1: spread on the navigation within 1.5 m of the spawn
//   radius    1 to 50 m, default 5: how far a Wander goes from its spawn
//   loop      "loop" (default) or "pingpong": how a Patrol goes round its points
//   points    2 to 32 points, each 3 numbers in level space: a Patrol's route, in order. Required with "patrol"
//   respawn   0 (default, none), or 5 to 3600 s after one of them dies, while the player is 15 m or more away
//   neutral   true or false, default false: Security leaves the player alone until shot at
//   noLoot    true or false, default false: only the held weapon, nothing in the inventory
// A level has at most 64 enemies, counted with count.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed partial class EnemySpawnKind : SpawnKind
    {
        internal override string Word => "enemy";
        internal override string Label => "Enemy";
        internal override int Order => 200;

        internal static readonly string[] Teams = { "auto", "hostile", "friendly", "infected" };
        internal static readonly string[] Behaviors = { "guard", "wander", "patrol" };
        internal static readonly string[] Loops = { "loop", "pingpong" };

        internal const int MostCount = 8, MostEnemies = 64, MostPoints = 32;
        internal const float LeastRadius = 1f, MostRadius = 50f, DefaultRadius = 5f;
        internal const float LeastRespawn = 5f, MostRespawn = 3600f;
        /// <summary>how far from its spawn the second and later enemies of a count stand, and how far the navigation is searched for a place</summary>
        internal const float Spread = 1f, NavSearch = 1.5f;
        /// <summary>the closest the player may be to a spawn for a respawn to come, in meters</summary>
        internal const float RespawnAway = 15f;

        internal override bool Read(LevelRead r, JValue v, string path, LvlSpawn s)
        {
            var e = new EnemySpawn();
            string id = LevelReader.ReqText(v, "id", path + ".id");
            if (!SpawnsFeature.IsContentId(id))
                throw new LevelReader.Mistake(path + ".id", "must be a Sosig profile's full content ID that starts with extref://.");
            e.Id = id;
            e.Team = OptWord(v, "team", path, Teams, e.Team);
            e.Behavior = OptWord(v, "behavior", path, Behaviors, e.Behavior);
            e.Count = LevelReader.OptInt(v, "count", path + ".count", 1, MostCount, 1);
            e.Radius = LevelReader.OptNum(v, "radius", path + ".radius", LeastRadius, MostRadius, DefaultRadius);
            e.Loop = OptWord(v, "loop", path, Loops, e.Loop);
            var pts = LevelReader.OptList(v, "points", path + ".points");
            if (pts.Count > MostPoints) throw new LevelReader.Mistake(path + ".points", "a patrol has at most " + MostPoints + " points.");
            for (int k = 0; k < pts.Count; k++) e.Points.Add(LevelReader.Vec(pts[k], path + ".points[" + k + "]", 3));
            if (e.Behavior == "patrol" && e.Points.Count < 2) throw new LevelReader.Mistake(path + ".points", "a patrol needs at least 2 points.");
            e.Respawn = LevelReader.OptNum(v, "respawn", path + ".respawn", 0f, float.MaxValue, 0f);
            if (e.Respawn != 0f && (e.Respawn < LeastRespawn || e.Respawn > MostRespawn))
                throw new LevelReader.Mistake(path + ".respawn", "must be 0, or from 5 to 3600.");
            e.Neutral = LevelReader.OptBool(v, "neutral", path + ".neutral", false);
            e.NoLoot = LevelReader.OptBool(v, "noLoot", path + ".noLoot", false);
            s.Parts.Set(e);
            return true;
        }

        static string OptWord(JValue v, string key, string path, string[] words, string dflt)
        {
            var w = v.Get(key);
            return w == null || w.IsNull ? dflt : LevelReader.Enum(w, path + "." + key, words);
        }

        internal override void Check(LevelRead r, LvlLevel l, List<LvlSpawn> mine)
        {
            int n = 0;
            foreach (var s in mine) n += s.Parts.Get<EnemySpawn>().Count;
            if (n > MostEnemies) throw new LevelReader.Mistake("spawns", "a level has at most " + MostEnemies + " enemies, counted with count.");
        }

        internal override string Digest(LvlSpawn s)
        {
            var e = s.Parts.Get<EnemySpawn>();
            if (e == null) return "-";
            var sb = new StringBuilder();
            sb.Append(e.Id).Append(' ').Append(e.Team).Append(' ').Append(e.Behavior).Append(' ').Append(e.Count.ToString(CultureInfo.InvariantCulture))
              .Append(' ').Append(SpawnsFeature.Num(e.Radius)).Append(' ').Append(e.Loop).Append(" [");
            for (int k = 0; k < e.Points.Count; k++) sb.Append(k > 0 ? " " : "").Append(SpawnsFeature.Vec(e.Points[k]));
            sb.Append("] ").Append(SpawnsFeature.Num(e.Respawn)).Append(' ').Append(e.Neutral ? "1" : "0").Append(' ').Append(e.NoLoot ? "1" : "0");
            return sb.ToString();
        }
    }

    /// <summary>what the kind "enemy" read of a spawn</summary>
    internal sealed class EnemySpawn
    {
        internal string Id;
        internal string Team = "auto", Behavior = "guard", Loop = "loop";
        internal int Count = 1;
        internal float Radius = EnemySpawnKind.DefaultRadius, Respawn;
        internal readonly List<float[]> Points = new List<float[]>();
        internal bool Neutral, NoLoot;
    }
}
