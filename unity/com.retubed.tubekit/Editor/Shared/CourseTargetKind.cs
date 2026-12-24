// COPY of src\Levels\Features\Course\CourseTargetKind.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The spawn kind "courseTarget" (SpawnKind.cs): one element of a shooting course, the game's own, placed on the course's
// stage. Only a level with a course block (CourseFeature.cs) has them: elsewhere each is left out with a warning. The
// game's part is CourseTargetKind.Game.cs, TubeKit for Unity's is Editor\Levels\Features\CourseTargetKind.Editor.cs,
// Python's is python\tubekit_py\levelfeatures\spawnkinds\coursetarget.py.
//
// A spawn's pos and rot place the element: its front (+z) faces the shooter. Its fields:
//   type      "paper", "noShoot", "animated", "steel", "spinner", "plateRack", "plinth", or "climb"
//   variant   the type's shape (Variants). Missing: the type's first
//   motion    animated only: "slideUp", "slideLeft", "slideRight", "swingLeft", or "swingRight". Default "slideUp"
//   on        animated only: the signal that starts its motion, a signal's name as the motion feature's (1 to 40 letters,
//             digits, spaces, hyphens, and underscores). Missing: the run's start
//   send      steel: the signal it sends when it falls. plinth: the signal it sends while a hand holds it
//   sendOff   plinth only: the signal it sends when the hand lets go
//   rides     paper, noShoot, and animated: the index of the node of a moving part it rides. It follows that node
// A field the type does not use is a warning, and it is ignored.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal sealed partial class CourseTargetKind : SpawnKind
    {
        internal override string Word => "courseTarget";
        internal override string Label => "Course Target";
        internal override int Order => 300;

        internal const int MostSignal = 40;
        /// <summary>a signal's name, as the motion feature's readers say it</summary>
        internal const string SignalRule = "must be a signal's name: 1 to 40 letters, digits, spaces, hyphens, or underscores.";

        /// <summary>every type of element, in the order makers read them</summary>
        internal static readonly string[] Types = { "paper", "noShoot", "animated", "steel", "spinner", "plateRack", "plinth", "climb" };

        /// <summary>each type's variants, the first the default</summary>
        internal static readonly Dictionary<string, string[]> Variants = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "paper", new[] { "full", "diagonalLeft", "diagonalRight", "halfLeft", "halfRight", "halfUp", "tuxedo" } },
            { "noShoot", new[] { "full" } },
            { "animated", new[] { "full" } },
            { "steel", new[] { "popper", "popperMini", "plate20", "plate30", "pepper", "pepperMini" } },
            { "spinner", new[] { "texasStar4", "texasStar3", "texasStar5", "texasStar6", "plateRack4", "plateRack6", "plateRack8" } },
            { "plateRack", new[] { "stand" } },
            { "plinth", new[] { "left", "right" } },
            { "climb", new[] { "long", "short" } },
        };

        /// <summary>the game items of the targets that are items, by "type/variant"</summary>
        internal static readonly Dictionary<string, string> ItemIds = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "steel/popper", "extref://footlong.base/Item/Target_PopSteelClassicNoReset" },
            { "steel/popperMini", "extref://footlong.base/Item/Target_PopSteelClassicMiniNoReset" },
            { "steel/plate20", "extref://footlong.base/Item/Target_PopSteelPlate20cmNoReset" },
            { "steel/plate30", "extref://footlong.base/Item/Target_PopSteelPlate30cmNoReset" },
            { "steel/pepper", "extref://footlong.base/Item/Target_PopSteelPepperNoReset" },
            { "steel/pepperMini", "extref://footlong.base/Item/Target_PopSteelPepperMiniNoReset" },
            { "spinner/texasStar3", "extref://footlong.base/Item/Target_SpinnerTexasStar3" },
            { "spinner/texasStar4", "extref://footlong.base/Item/Target_SpinnerTexasStar4" },
            { "spinner/texasStar5", "extref://footlong.base/Item/Target_SpinnerTexasStar5" },
            { "spinner/texasStar6", "extref://footlong.base/Item/Target_SpinnerTexasStar6" },
            { "spinner/plateRack4", "extref://footlong.base/Item/Target_SpinnerPolishPlateRack4" },
            { "spinner/plateRack6", "extref://footlong.base/Item/Target_SpinnerPolishPlateRack6" },
            { "spinner/plateRack8", "extref://footlong.base/Item/Target_SpinnerPolishPlateRack8" },
            { "plateRack/stand", "extref://footlong.base/Item/Target_StandPlateRack" },
        };

        /// <summary>
        /// The turn of a game item about the vertical, in degrees, from "front facing the shooter" to how the game stands
        /// it in its courses: the game's plates stand with their back to the shooter (they fall away from a hit on the
        /// face the shooter sees), its poppers, spinners, and plate racks face the shooter
        /// </summary>
        internal static float ItemTurn(string key) => key == "steel/plate20" || key == "steel/plate30" ? 180f : 0f;

        internal static readonly string[] Motions = { "slideUp", "slideLeft", "slideRight", "swingLeft", "swingRight" };

        internal override bool Read(LevelRead r, JValue v, string path, LvlSpawn s)
        {
            var t = new CourseTarget { Type = LevelReader.ReqEnum(v, "type", path + ".type", Types) };
            if (s.WaitsForSignal)
            {
                r.Warn(path + ".starts", "a course target is placed when the course is built, so it does not wait for a signal.");
                s.Starts = SpawnsFeature.StartsOnLoad;
            }
            var variants = Variants[t.Type];
            var vv = v.Get("variant");
            t.Variant = vv != null && !vv.IsNull ? LevelReader.Enum(vv, path + ".variant", variants) : variants[0];
            bool animated = t.Type == "animated", steel = t.Type == "steel", plinth = t.Type == "plinth";
            t.Motion = Field(r, v, path, "motion", animated, "animated") ? LevelReader.Enum(v.Get("motion"), path + ".motion", Motions) : Motions[0];
            if (Field(r, v, path, "on", animated, "animated")) t.On = Signal(v, "on", path);
            if (Field(r, v, path, "send", steel || plinth, "steel and plinth")) t.Send = Signal(v, "send", path);
            if (Field(r, v, path, "sendOff", plinth, "plinth")) t.SendOff = Signal(v, "sendOff", path);
            bool paper = t.Type == "paper" || t.Type == "noShoot" || animated;
            if (Field(r, v, path, "rides", paper, "paper, noShoot, and animated")) t.Rides = LevelReader.Int(v.Get("rides"), path + ".rides", 0, int.MaxValue);
            s.Parts.Set(t);
            return true;
        }

        /// <summary>true when the field is there and the type uses it. A field the type does not use is a warning</summary>
        static bool Field(LevelRead r, JValue v, string path, string key, bool used, string types)
        {
            var f = v.Get(key);
            if (f == null || f.IsNull) return false;
            if (used) return true;
            r.Warn(path + "." + key, "is only for the type " + types + ", so it is ignored.");
            return false;
        }

        static string Signal(JValue v, string key, string path)
        {
            string s = LevelReader.ReqText(v, key, path + "." + key);
            if (!MotionFeature.IsSignalName(s)) throw new LevelReader.Mistake(path + "." + key, SignalRule);
            return s;
        }

        internal override void Check(LevelRead r, LvlLevel l, List<LvlSpawn> mine)
        {
            if (mine.Count == 0) return;
            if (CourseFeature.Of(l) != null)
            {
                foreach (var s in mine)
                {
                    var t = s.Parts.Get<CourseTarget>();
                    if (t != null && t.Rides.HasValue && t.Rides.Value >= l.Nodes.Count)
                        throw new LevelReader.Mistake(s.Path + ".rides", "the level has no node " + t.Rides.Value + ".");
                }
                return;
            }
            var all = SpawnsFeature.Of(l);
            foreach (var s in mine)
            {
                r.Warn(s.Path, "a course target belongs in a course, and this level has none, so it is left out.");
                all.Remove(s);
            }
        }

        internal override string Digest(LvlSpawn s)
        {
            var t = s.Parts.Get<CourseTarget>();
            if (t == null) return "-";
            return t.Type + " " + t.Variant + " " + (t.Type == "animated" ? t.Motion : "-") + " " + (t.On ?? "-") + " " + (t.Send ?? "-") + " " + (t.SendOff ?? "-") + " " + (t.Rides.HasValue ? t.Rides.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-");
        }
    }

    /// <summary>what the kind "courseTarget" read of a spawn</summary>
    internal sealed class CourseTarget
    {
        internal string Type, Variant, Motion = "slideUp";
        /// <summary>animated: the signal that starts it, or null for the run's start</summary>
        internal string On;
        /// <summary>steel: sent when it falls. plinth: sent while held</summary>
        internal string Send;
        /// <summary>plinth: sent when the hand lets go</summary>
        internal string SendOff;
        /// <summary>paper, noShoot, animated: the node of a moving part it rides, or null</summary>
        internal int? Rides;
    }
}
