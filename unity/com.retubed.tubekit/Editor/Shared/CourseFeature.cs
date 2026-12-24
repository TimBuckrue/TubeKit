// COPY of src\Levels\Features\Course\CourseFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "course": a dynamic shooting course. A level with a course block is not a sandbox level: it is never
// in the Hub's sandbox panel, it is listed in the course picker of the game's Dynamic Shooting scene, and it is built on
// a stage of that scene when the player starts it, then run by the game's own course runner and scored on a local board.
// This is its part of levels.json, shared by every reader (LevelFeature.cs). The game's part is CourseFeature.Game.cs
// with CourseSystem.Game.cs, TubeKit for Unity's is Editor\Levels\Features\CourseFeature.Editor.cs, the Python
// validator's is python\tubekit_py\levelfeatures\course.py. The targets are spawns of the kind "courseTarget"
// (CourseTargetKind.cs). docs\COURSES.md is the design note.
//
// A level's field "course", an object:
//   pack          the name of the pack the course is listed in, 1 to 64 characters. Missing: the mod's name
//   packPicture   a PNG or JPG of the package, the pack's cover in the picker (600 x 900 looks as the game's). Missing:
//                 the game's own cover. A missing file is a warning
//   medals        3 whole numbers, the scores of bronze, silver, and gold, each 1 to 10000000, rising. A score is the
//                 game's: the hit factor times 1000
//   kit           the kit of the Predefined mode: "none", "glock", "modern1911", "modern1911Climbing",
//                 "modern1911Light", "mosinNagant", or "python". Default "glock". "none" gives eye protection, gloves,
//                 and the outfit only
//   start         where the player stands at the start, facing along yaw: pos (3 numbers, on the stage) and yaw
//                 (degrees, -360 to 360, default 0). The start panel stands in front of it
//   stops         1 or 2 stop buttons, each pos and yaw as start. A press or a shot ends the run
//   areas         1 to 16 boxes the player shoots from: pos (the box's center), yaw, and size (3 numbers above 0). A
//                 shot from outside every area costs 10 points, the game's rule
// The level's name, description, and picture are the course's. Every position is in the level's own space, which the
// game puts on its stage: x and z from -80 to 80 and y from -4 to 36 (StageBox).
//
// minReader is 2: a TubeKit without the field would list the course as a sandbox level, which it is not.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed partial class CourseFeature : LevelFeature
    {
        internal override string Name => "course";
        internal override int Order => 700;

        /// <summary>the space a course may fill, in the level's own space: x and z from -80 to 80, y from -4 to 36</summary>
        internal const float StageHalfWidth = 80f, StageBottom = -4f, StageTop = 36f;
        internal const int MostStops = 2, MostAreas = 16, MostPackName = 64;
        internal const int MostScore = 10000000;
        internal const string StageRule = "must lie on the stage: x and z from -80 to 80, y from -4 to 36.";

        /// <summary>the kits of the Predefined mode, by their word in levels.json</summary>
        internal static readonly string[] Kits = { "none", "glock", "modern1911", "modern1911Climbing", "modern1911Light", "mosinNagant", "python" };
        internal const string DefaultKit = "glock";

        /// <summary>the signals a course sends to the level's parts (the motion feature's), as their names are written</summary>
        internal const string RunStarted = "run started", RunEnded = "run ended";

        internal override void ReadLevel(LevelRead r, JValue level, LvlLevel l)
        {
            var v = level.Get("course");
            if (v == null || v.IsNull) return;
            LevelReader.Obj(v, "course");
            var c = new CoursePart();
            var pack = LevelReader.OptText(v, "pack", "course.pack");
            if (pack != null)
            {
                if (pack.Trim().Length == 0 || pack.Length > MostPackName) throw new LevelReader.Mistake("course.pack", "must be 1 to " + MostPackName + " characters.");
                c.Pack = pack;
            }
            c.PackPicture = LevelReader.Picture(v, "packPicture", "course.packPicture");
            if (c.PackPicture != null && r.ChecksFiles && r.FileSize(c.PackPicture) < 0)
            {
                c.PackPictureMissing = true;
                r.Warn("course.packPicture", "the file " + c.PackPicture + " is missing, so the pack shows the game's cover.");
            }
            var medals = LevelReader.ReqList(v, "medals", "course.medals");
            if (medals.Count != 3) throw new LevelReader.Mistake("course.medals", "must be 3 whole numbers: bronze, silver, and gold.");
            for (int k = 0; k < 3; k++) c.Medals[k] = LevelReader.Int(medals[k], "course.medals[" + k + "]", 1, MostScore);
            if (!(c.Medals[0] < c.Medals[1] && c.Medals[1] < c.Medals[2]))
                throw new LevelReader.Mistake("course.medals", "must rise: bronze below silver below gold.");
            var kit = v.Get("kit");
            if (kit != null && !kit.IsNull) c.Kit = LevelReader.Enum(kit, "course.kit", Kits);
            c.Start = Pose(LevelReader.Need(v, "start", "course.start"), "course.start");
            var stops = LevelReader.ReqList(v, "stops", "course.stops");
            if (stops.Count < 1 || stops.Count > MostStops) throw new LevelReader.Mistake("course.stops", "must have 1 or 2 stop buttons.");
            for (int k = 0; k < stops.Count; k++) c.Stops.Add(Pose(stops[k], "course.stops[" + k + "]"));
            var areas = LevelReader.ReqList(v, "areas", "course.areas");
            if (areas.Count < 1 || areas.Count > MostAreas) throw new LevelReader.Mistake("course.areas", "must have 1 to " + MostAreas + " areas.");
            for (int k = 0; k < areas.Count; k++)
            {
                string p = "course.areas[" + k + "]";
                var a = Pose(areas[k], p);
                a.Size = LevelReader.ReqVec(areas[k], "size", p + ".size", 3);
                if (!(a.Size[0] > 0f && a.Size[1] > 0f && a.Size[2] > 0f)) throw new LevelReader.Mistake(p + ".size", "must be 3 numbers above 0.");
                c.Areas.Add(a);
            }
            l.Parts.Set(c);
        }

        static CoursePose Pose(JValue v, string p)
        {
            LevelReader.Obj(v, p);
            var pose = new CoursePose { Pos = LevelReader.ReqVec(v, "pos", p + ".pos", 3) };
            if (!OnStage(pose.Pos)) throw new LevelReader.Mistake(p + ".pos", StageRule);
            pose.Yaw = LevelReader.OptNum(v, "yaw", p + ".yaw", -360f, 360f, 0f);
            return pose;
        }

        /// <summary>true for a point in the level's own space that lies on the stage</summary>
        internal static bool OnStage(float[] p) =>
            p[0] >= -StageHalfWidth && p[0] <= StageHalfWidth && p[2] >= -StageHalfWidth && p[2] <= StageHalfWidth && p[1] >= StageBottom && p[1] <= StageTop;

        internal override void CheckLevel(LevelRead r, LvlLevel l)
        {
            if (Of(l) == null) return;
            // a course has no enemies: the game's scoring has no rule for them, and a hit on the player fails the run
            var spawns = SpawnsFeature.Of(l);
            for (int k = spawns.Count - 1; k >= 0; k--)
            {
                if (spawns[k].Kind.Word != "enemy") continue;
                r.Warn(spawns[k].Path, "a course has no enemies, so the spawn is left out.");
                spawns.RemoveAt(k);
            }
            // the layout hash, once everything is read: the board's key, the same in every reader (CourseLayout.cs)
            Of(l).Layout = CourseLayout.Hash(l, r.Items);
        }

        internal override int MinReader(LvlLevel l) => Of(l) != null ? 2 : 1;

        internal override string Digest(LvlLevel l)
        {
            var c = Of(l);
            if (c == null) return null;
            var sb = new StringBuilder();
            sb.Append("pack ").Append(c.Pack ?? "-").Append("; picture ").Append(c.PackPicture ?? "-")
              .Append("; medals ").Append(c.Medals[0].ToString(CultureInfo.InvariantCulture)).Append(' ')
              .Append(c.Medals[1].ToString(CultureInfo.InvariantCulture)).Append(' ').Append(c.Medals[2].ToString(CultureInfo.InvariantCulture))
              .Append("; kit ").Append(c.Kit).Append("; start ").Append(PoseText(c.Start));
            foreach (var s in c.Stops) sb.Append("; stop ").Append(PoseText(s));
            foreach (var a in c.Areas) sb.Append("; area ").Append(PoseText(a)).Append(' ').Append(SpawnsFeature.Vec(a.Size));
            sb.Append("; layout ").Append(c.Layout ?? "-");
            return sb.ToString();
        }

        static string PoseText(CoursePose p) => SpawnsFeature.Vec(p.Pos) + " " + SpawnsFeature.Num(p.Yaw);

        /// <summary>the course a level read, or null for a sandbox level</summary>
        internal static CoursePart Of(LvlLevel l) => l != null ? l.Parts.Get<CoursePart>() : null;
    }

    /// <summary>what the course feature read of a level</summary>
    internal sealed class CoursePart
    {
        /// <summary>the pack's name, or null for the mod's name</summary>
        internal string Pack;
        /// <summary>the pack's cover, a path in the package, or null</summary>
        internal string PackPicture;
        internal bool PackPictureMissing;
        /// <summary>bronze, silver, gold: the game's scores (hit factor times 1000)</summary>
        internal readonly int[] Medals = new int[3];
        internal string Kit = CourseFeature.DefaultKit;
        internal CoursePose Start;
        internal readonly List<CoursePose> Stops = new List<CoursePose>();
        internal readonly List<CoursePose> Areas = new List<CoursePose>();
        /// <summary>the layout hash (CourseLayout), set when the level was read whole</summary>
        internal string Layout;
    }

    /// <summary>a place on the stage, in the level's own space: a position, a turn about the vertical, and for an area its size</summary>
    internal sealed class CoursePose
    {
        internal float[] Pos;
        internal float Yaw;
        internal float[] Size;
    }
}
