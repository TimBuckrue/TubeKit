// A template sheet's file, <ID>.template.json (docs\TEMPLATE_SHEET.md, format tubekit.template version 1), and the
// run's file, templates.json, that names the sheets written and the IDs that got none. Plain .NET: TemplateSheets fills
// them in the game, and the offline tests (tests\sheets) write them without the game and read them back with both
// readers. Each file is written whole to a .tmp file and moved over the old one, the run's "complete": true last.
//
// Numbers are rounded to 6 decimals (a micrometer, a millionth of a quaternion component). NaN and infinities are null.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed class SheetBox
    {
        internal float[] Center = { 0, 0, 0 }, Size = { 0, 0, 0 };
    }

    internal sealed class SheetCollider
    {
        internal string Shape;                         // box, sphere, capsule, or mesh
        internal float[] Center = { 0, 0, 0 };
        internal float[] Size;                         // box
        internal float Radius, Height;                 // sphere, capsule
        internal int Axis = 1;                         // capsule
        internal SheetBox MeshBox;                     // mesh: its mesh's bounds, or null
        internal bool Convex, Trigger, Enabled = true;
    }

    internal sealed class SheetObject
    {
        internal string Name, Path, Parent;            // Path "" and Parent null for the root
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
        internal bool Active = true, Drawn, ByName = true;
        internal SheetBox Box;                         // the drawn mesh's bounds in the object's own frame, or null
        internal readonly List<SheetCollider> Colliders = new List<SheetCollider>();
    }

    internal sealed class SheetPoint
    {
        internal string Path;                          // the object, or null for a place no object marks
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 };
        internal bool Bindable;                        // a package's firearm.points can move it
    }

    internal sealed class SheetFirearm
    {
        /// <summary>the class, the definition's action tag, and TubeKit's kind of action (ActionTemplates.KindOf)</summary>
        internal string Class, Action, ActionKind;
        internal readonly List<string> FireModes = new List<string>(), Calibers = new List<string>(), Fits = new List<string>();
        /// <summary>the paths the action point moves (topmost), and the paths the muzzle point moves</summary>
        internal readonly List<string> ActionMoves = new List<string>(), MuzzleMoves = new List<string>();
        /// <summary>the mount types of the first barrel's muzzle mount, as full content IDs, empty for none; null when not read</summary>
        internal List<string> MuzzleMounts = null;
        /// <summary>role -> how the game moves that role's objects (TemplateSheetMotions); null when not read</summary>
        internal List<KeyValuePair<string, List<SheetMotion>>> Motions = null;
        /// <summary>format 8: each control the gun has to the hand that may work it (both, left, right, none), in PackageReader.HandControls order; null when not read</summary>
        internal List<KeyValuePair<string, string>> Hands = null;
    }

    /// <summary>
    /// one animation entry of a part: the object it moves, how ("rotation" about its own axes in degrees, "linear" along
    /// its parent's axes in meters, or "scale"), the motion at the full travel, and the motions at points in between
    /// </summary>
    internal sealed class SheetMotion
    {
        internal string Path, Type;
        internal float[] End = { 0, 0, 0 };
        internal bool Additive;
        internal readonly List<SheetMotionKey> Keys = new List<SheetMotionKey>();
        /// <summary>the names of the part's positions, evenly spaced from 0 to 1 (rest and pulled, safe and fire, ...); null when not named</summary>
        internal List<string> Positions;
    }

    internal sealed class SheetMotionKey
    {
        /// <summary>the point of the travel, 0 to 1, and the motion there</summary>
        internal float At;
        internal float[] Move = { 0, 0, 0 };
    }

    internal sealed class SheetMagazine
    {
        internal string Fit, Container, Arrangement, Follower, Spring;
        internal readonly List<string> Calibers = new List<string>();
        internal int Containers = 1;
        internal SheetPoint TopRound, PerRound;        // no Path
        internal readonly List<string> ShownRounds = new List<string>();     // the dummy rounds' paths
        /// <summary>per round list: the places of its first rounds as the game computes them (no Path), or empty</summary>
        internal readonly List<List<SheetPoint>> Stacks = new List<List<SheetPoint>>();
        /// <summary>the first round list's numbers that place its rounds and its follower (MagazineStack), or null</summary>
        internal SheetColumn Column;
    }

    /// <summary>
    /// a round list's numbers as MagazineStack's StackColumn has them, for TubeKit for Unity's round preview. Places in
    /// the magazine's frame, but the follower's rest, which is its pose in its parent (FollowerParent, null for the root)
    /// </summary>
    internal sealed class SheetColumn
    {
        internal float Spacing, Curvature, Straight, DoubleAngle, FollowerOffset;
        internal float[] Axis = { 0, -1, 0 }, CurveAxis = { 0, 0, 1 };
        internal bool RoundLength, StartSide, FollowerMoves, FollowerByLastRound;
        internal int StraightRounds, BlendRounds = 1, Capacity, VisibleRounds, Dummies, DummyStart;
        internal SheetPoint FollowerRest, FollowerParent, FollowerPose;   // no Path
    }

    /// <summary>format 10: a muzzle device's thread (mount types and bore), its mounts' names, and whether it suppresses</summary>
    internal sealed class SheetMuzzleDevice
    {
        internal readonly List<string> MountTypes = new List<string>(), Mounts = new List<string>();
        internal double Bore = double.NaN;
        internal bool Suppressed;
    }

    /// <summary>format 10: a melee weapon's blades, grab points, and blunt parts</summary>
    internal sealed class SheetMelee
    {
        internal readonly List<SheetBlade> Blades = new List<SheetBlade>();
        internal readonly List<string> GrabPoints = new List<string>();
        internal bool GripOnRoot;
        /// <summary>the colliders' paths of each blunt part (MeleeWeapon.blunts), in order</summary>
        internal readonly List<List<string>> Blunts = new List<List<string>>();
    }

    /// <summary>one of a melee weapon's blades (MeleeWeapon.blades[Index]): its object, frame in the root's frame, sizes, and colliders</summary>
    internal sealed class SheetBlade
    {
        internal int Index;
        internal SheetPoint At;                        // Path is the blade's object
        internal double Length = double.NaN, Width = double.NaN, Sharpness = double.NaN;
        internal bool Point;
        internal readonly List<string> Colliders = new List<string>();
    }

    internal sealed class SheetRound
    {
        internal string Caliber, Projectile;
        internal readonly List<string> Live = new List<string>(), Spent = new List<string>();
        internal SheetBox LiveBox, SpentBox;           // in the root's frame
        internal double PressurePsi = double.NaN, RecoilMultiplier = double.NaN, DamageMultiplier = double.NaN, DragMultiplier = double.NaN;
    }

    internal sealed class SheetSound
    {
        /// <summary>the object's path, the component's class, and the field's path from the component, such as fireControlGroup.triggerAudio</summary>
        internal string Path, Component, Field;
        /// <summary>the sound set's class (such as AudioProfileGunTrigger) and its asset's name</summary>
        internal string Kind, Profile;
        /// <summary>field name -> the sound, "event:/..." or an ID in braces</summary>
        internal readonly List<KeyValuePair<string, string>> Events = new List<KeyValuePair<string, string>>();
    }

    internal sealed class TemplateSheetFile
    {
        internal const string FormatName = "tubekit.template";
        internal const int Version = 1;
        internal const string Suffix = ".template.json";

        /// <summary>the roles of firearm.parts, in the order a sheet lists them</summary>
        internal static readonly string[] RoleNames = { "frame", "slide", "bolt", "barrel", "trigger", "hammer", "safety", "selector",
                                                        "slideStop", "magazineCatch", "chargingHandle", "dustCover", "stock", "recoilSpring", "extractor",
                                                        "boltHandle", "latch", "ejector", "breechBlock", "cylinder", "crane", "actionLock", "pump" };

        internal string Id, ContentId, Kind, Name;
        readonly string tubekit, retubed, game, unity;
        internal string Written = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        internal readonly List<SheetObject> Objects = new List<SheetObject>();
        readonly List<KeyValuePair<string, string>> roles = new List<KeyValuePair<string, string>>();
        readonly List<KeyValuePair<string, SheetPoint>> points = new List<KeyValuePair<string, SheetPoint>>();
        readonly List<KeyValuePair<string, double>> values = new List<KeyValuePair<string, double>>();
        internal SheetFirearm Firearm;
        internal SheetMagazine Magazine;
        internal SheetRound Round;
        internal SheetMelee Melee;
        internal SheetMuzzleDevice MuzzleDevice;
        /// <summary>a firearm's or magazine's sound sets and their sounds (TemplateSheetSounds)</summary>
        internal readonly List<SheetSound> Sounds = new List<SheetSound>();
        internal readonly List<string> Problems = new List<string>();

        internal TemplateSheetFile(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        /// <summary>a role's object. A role given twice keeps its first object</summary>
        internal void Role(string role, string path)
        {
            if (string.IsNullOrEmpty(role) || path == null) return;
            foreach (var kv in roles) if (kv.Key == role) return;
            roles.Add(new KeyValuePair<string, string>(role, path));
        }

        internal void Point(string name, SheetPoint p)
        {
            if (string.IsNullOrEmpty(name) || p == null) return;
            foreach (var kv in points) if (kv.Key == name) return;
            points.Add(new KeyValuePair<string, SheetPoint>(name, p));
        }

        /// <summary>a value a package can change, by its field name. NaN writes null: the template has none</summary>
        internal void Value(string field, double v)
        {
            if (string.IsNullOrEmpty(field)) return;
            for (int i = 0; i < values.Count; i++)
                if (values[i].Key == field) { values[i] = new KeyValuePair<string, double>(field, v); return; }
            values.Add(new KeyValuePair<string, double>(field, v));
        }

        internal void Problem(string text)
        {
            if (!string.IsNullOrEmpty(text)) Problems.Add(text);
        }

        /// <summary>the file name of an ID's sheet: its last part, with anything but letters, digits, '_', '.', and '-' as '_'</summary>
        internal static string FileStem(string id)
        {
            id = id ?? "";
            int slash = id.LastIndexOf('/');
            if (slash >= 0) id = id.Substring(slash + 1);
            var sb = new StringBuilder(id.Length);
            foreach (char c in id)
                sb.Append((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-' ? c : '_');
            string s = sb.ToString().Trim('.');
            return s.Length == 0 ? "_" : s;
        }

        // ------------------------------------------------------------------------------------------------ writing
        internal string ToJson()
        {
            var w = new JsonOut();
            w.Open('{');
            w.Key("format").Str(FormatName);
            w.Key("version").Int(Version);
            w.Key("id").Str(Id);
            w.Key("contentId").Str(ContentId);
            w.Key("kind").Str(Kind);
            w.Key("name").Str(Name ?? "");
            w.Key("tubekit").Str(tubekit);
            w.Key("retubed").Str(retubed);
            w.Key("game").Str(game);
            w.Key("unity").Str(unity);
            w.Key("written").Str(Written);

            w.Key("objects").Open('[');
            foreach (var o in Objects)
            {
                w.Item().Inline('{');
                w.Key("name").Str(o.Name ?? "");
                w.Key("path").Str(o.Path ?? "");
                w.Key("parent").Str(o.Parent);
                w.Key("pos").Vec(o.Pos);
                w.Key("rot").Vec(o.Rot);
                w.Key("scale").Vec(o.Scale);
                w.Key("active").Bool(o.Active);
                w.Key("drawn").Bool(o.Drawn);
                w.Key("byName").Bool(o.ByName);
                w.Key("box"); Box(w, o.Box);
                w.Key("colliders").Inline('[');
                foreach (var c in o.Colliders)
                {
                    w.Item().Inline('{');
                    w.Key("shape").Str(c.Shape);
                    w.Key("center").Vec(c.Center);
                    switch (c.Shape)
                    {
                        case "box": w.Key("size").Vec(c.Size ?? new float[] { 0, 0, 0 }); break;
                        case "sphere": w.Key("radius").Num(c.Radius); break;
                        case "capsule": w.Key("radius").Num(c.Radius); w.Key("height").Num(c.Height); w.Key("axis").Int(c.Axis); break;
                        case "mesh": w.Key("box"); Box(w, c.MeshBox); w.Key("convex").Bool(c.Convex); break;
                    }
                    w.Key("trigger").Bool(c.Trigger);
                    w.Key("enabled").Bool(c.Enabled);
                    w.Close('}');
                }
                w.Close(']');
                w.Close('}');
            }
            w.Close(']');

            w.Key("roles").Open('{');
            foreach (var kv in roles) w.Key(kv.Key).Str(kv.Value);
            w.Close('}');

            w.Key("points").Open('{');
            foreach (var kv in points) { w.Key(kv.Key); Point(w, kv.Value, true); }
            w.Close('}');

            w.Key("values").Open('{');
            foreach (var kv in values) w.Key(kv.Key).Num(kv.Value);
            w.Close('}');

            if (Firearm != null)
            {
                w.Key("firearm").Open('{');
                w.Key("class").Str(Firearm.Class);
                w.Key("action").Str(Firearm.Action);
                w.Key("kind").Str(Firearm.ActionKind);
                w.Key("fireModes").Strs(Firearm.FireModes);
                w.Key("calibers").Strs(Firearm.Calibers);
                w.Key("fits").Strs(Firearm.Fits);
                w.Key("actionMoves").Strs(Firearm.ActionMoves);
                w.Key("muzzleMoves").Strs(Firearm.MuzzleMoves);
                if (Firearm.MuzzleMounts != null) w.Key("muzzleMounts").Strs(Firearm.MuzzleMounts);
                if (Firearm.Motions != null)
                {
                    w.Key("motions").Open('{');
                    foreach (var kv in Firearm.Motions)
                    {
                        w.Key(kv.Key).Open('[');
                        foreach (var m in kv.Value)
                        {
                            w.Item().Inline('{');
                            w.Key("path").Str(m.Path);
                            w.Key("type").Str(m.Type);
                            w.Key("end").Vec(m.End);
                            w.Key("keys").Inline('[');
                            foreach (var k in m.Keys)
                            {
                                w.Item().Inline('{');
                                w.Key("at").Num(k.At);
                                w.Key("move").Vec(k.Move);
                                w.Close('}');
                            }
                            w.Close(']');
                            w.Key("additive").Bool(m.Additive);
                            if (m.Positions != null) w.Key("positions").Strs(m.Positions);
                            w.Close('}');
                        }
                        w.Close(']');
                    }
                    w.Close('}');
                }
                if (Firearm.Hands != null)
                {
                    w.Key("hands").Open('{');
                    foreach (var kv in Firearm.Hands) w.Key(kv.Key).Str(kv.Value);
                    w.Close('}');
                }
                w.Close('}');
            }
            if (Magazine != null)
            {
                var m = Magazine;
                w.Key("magazine").Open('{');
                w.Key("fit").Str(m.Fit);
                w.Key("calibers").Strs(m.Calibers);
                w.Key("container").Str(m.Container);
                w.Key("arrangement").Str(m.Arrangement);
                w.Key("containers").Int(m.Containers);
                w.Key("topRound"); Point(w, m.TopRound, false);
                w.Key("perRound"); Point(w, m.PerRound, false);
                w.Key("follower").Str(m.Follower);
                w.Key("spring").Str(m.Spring);
                w.Key("shownRounds").Strs(m.ShownRounds);
                w.Key("stacks").Open('[');
                foreach (var stack in m.Stacks)
                {
                    w.Item().Inline('[');
                    foreach (var p in stack) Point(w, p, false);
                    w.Close(']');
                }
                w.Close(']');
                if (m.Column != null)
                {
                    var c = m.Column;
                    w.Key("column").Open('{');
                    w.Key("spacing").Num(c.Spacing);
                    w.Key("axis").Vec(c.Axis);
                    w.Key("curveAxis").Vec(c.CurveAxis);
                    w.Key("curvature").Num(c.Curvature);
                    w.Key("straight").Num(c.Straight);
                    w.Key("roundLength").Bool(c.RoundLength);
                    w.Key("doubleAngle").Num(c.DoubleAngle);
                    w.Key("startSide").Bool(c.StartSide);
                    w.Key("straightRounds").Int(c.StraightRounds);
                    w.Key("blendRounds").Int(c.BlendRounds);
                    w.Key("capacity").Int(c.Capacity);
                    w.Key("visibleRounds").Int(c.VisibleRounds);
                    w.Key("followerMoves").Bool(c.FollowerMoves);
                    w.Key("followerRest"); Point(w, c.FollowerRest, false);
                    w.Key("followerParent"); Point(w, c.FollowerParent, false);
                    w.Key("followerOffset").Num(c.FollowerOffset);
                    w.Key("followerPose"); Point(w, c.FollowerPose, false);
                    w.Key("followerByLastRound").Bool(c.FollowerByLastRound);
                    w.Key("dummies").Int(c.Dummies);
                    w.Key("dummyStart").Int(c.DummyStart);
                    w.Close('}');
                }
                w.Close('}');
            }
            if (Round != null)
            {
                var r = Round;
                w.Key("round").Open('{');
                w.Key("caliber").Str(r.Caliber);
                w.Key("projectile").Str(r.Projectile);
                w.Key("live").Strs(r.Live);
                w.Key("spent").Strs(r.Spent);
                w.Key("liveBox"); Box(w, r.LiveBox);
                w.Key("spentBox"); Box(w, r.SpentBox);
                w.Key("pressurePSI").Num(r.PressurePsi);
                w.Key("recoilMultiplier").Num(r.RecoilMultiplier);
                w.Key("damageMultiplier").Num(r.DamageMultiplier);
                w.Key("dragMultiplier").Num(r.DragMultiplier);
                w.Close('}');
            }
            if (Melee != null)
            {
                var m = Melee;
                w.Key("melee").Open('{');
                w.Key("blades").Open('[');
                foreach (var b in m.Blades)
                {
                    w.Item().Inline('{');
                    w.Key("index").Int(b.Index);
                    w.Key("path").Str(b.At.Path);
                    w.Key("pos").Vec(b.At.Pos);
                    w.Key("rot").Vec(b.At.Rot);
                    w.Key("length").Num(b.Length);
                    w.Key("width").Num(b.Width);
                    w.Key("sharpness").Num(b.Sharpness);
                    w.Key("point").Bool(b.Point);
                    w.Key("colliders").Strs(b.Colliders);
                    w.Close('}');
                }
                w.Close(']');
                w.Key("grabPoints").Strs(m.GrabPoints);
                w.Key("gripOnRoot").Bool(m.GripOnRoot);
                w.Key("blunts").Open('[');
                foreach (var bl in m.Blunts) { w.Item(); w.Strs(bl); }
                w.Close(']');
                w.Close('}');
            }
            if (MuzzleDevice != null)
            {
                var d = MuzzleDevice;
                w.Key("muzzleDevice").Open('{');
                w.Key("mountTypes").Strs(d.MountTypes);
                w.Key("bore").Num(d.Bore);
                w.Key("mounts").Strs(d.Mounts);
                w.Key("suppressed").Bool(d.Suppressed);
                w.Close('}');
            }
            if (Kind != "round")
            {
                w.Key("sounds").Open('[');
                foreach (var s in Sounds)
                {
                    w.Item().Inline('{');
                    w.Key("path").Str(s.Path);
                    w.Key("component").Str(s.Component);
                    w.Key("field").Str(s.Field);
                    w.Key("kind").Str(s.Kind);
                    w.Key("profile").Str(s.Profile);
                    w.Key("events").Inline('{');
                    foreach (var kv in s.Events) w.Key(kv.Key).Str(kv.Value);
                    w.Close('}');
                    w.Close('}');
                }
                w.Close(']');
            }
            w.Key("problems").Strs(Problems);
            w.Close('}');
            return w.Text();
        }

        static void Box(JsonOut w, SheetBox b)
        {
            if (b == null) { w.Null(); return; }
            w.Inline('{');
            w.Key("center").Vec(b.Center);
            w.Key("size").Vec(b.Size);
            w.Close('}');
        }

        static void Point(JsonOut w, SheetPoint p, bool withPath)
        {
            if (p == null) { w.Null(); return; }
            w.Inline('{');
            if (withPath) w.Key("path").Str(p.Path);
            w.Key("pos").Vec(p.Pos);
            w.Key("rot").Vec(p.Rot);
            if (withPath) w.Key("bindable").Bool(p.Bindable);
            w.Close('}');
        }

        /// <summary>writes the sheet whole. Never throws: false on failure</summary>
        internal bool Write(string path) => WriteText(path, ToJson());

        internal static bool WriteText(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// the run's file, templates.json: {"format": 1, "kind": "tubekit-template-sheets", "tubekit", "retubed", "game",
    /// "unity", "written", "asked": [IDs], "sheets": [{"id", "kind", "file"}], "problems": ["ID: why"], "complete": true}
    /// </summary>
    internal sealed class TemplateSheetRun
    {
        internal const int Format = 1;
        internal const string FileName = "templates.json";

        readonly string tubekit, retubed, game, unity;
        internal readonly List<string> Asked = new List<string>();
        readonly List<string[]> sheets = new List<string[]>();
        internal readonly List<string> Problems = new List<string>();

        internal TemplateSheetRun(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        internal int Count => sheets.Count;

        internal void Sheet(string id, string kind, string file) => sheets.Add(new[] { id ?? "", kind ?? "", file ?? "" });

        /// <summary>one line for an ID that got no sheet: "ID: why"</summary>
        internal void Problem(string id, string why) => Problems.Add((id ?? "") + ": " + (why ?? "it could not be read"));

        internal string ToJson()
        {
            var w = new JsonOut();
            w.Open('{');
            w.Key("format").Int(Format);
            w.Key("kind").Str("tubekit-template-sheets");
            w.Key("tubekit").Str(tubekit);
            w.Key("retubed").Str(retubed);
            w.Key("game").Str(game);
            w.Key("unity").Str(unity);
            w.Key("written").Str(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            w.Key("asked").Strs(Asked);
            w.Key("sheets").Open('[');
            foreach (var s in sheets)
            {
                w.Item().Inline('{');
                w.Key("id").Str(s[0]);
                w.Key("kind").Str(s[1]);
                w.Key("file").Str(s[2]);
                w.Close('}');
            }
            w.Close(']');
            w.Key("problems").Strs(Problems);
            w.Key("complete").Bool(true);
            w.Close('}');
            return w.Text();
        }

        internal bool Write(string path) => TemplateSheetFile.WriteText(path, ToJson());
    }

    /// <summary>
    /// a small JSON writer: objects and lists opened on their own lines or inline, keys and items separated by commas
    /// as they come. Strings escaped as ContentListFile does
    /// </summary>
    internal sealed class JsonOut
    {
        readonly StringBuilder sb = new StringBuilder(1 << 14);
        readonly List<bool> first = new List<bool>();      // per open container: nothing written in it yet
        readonly List<bool> block = new List<bool>();      // per open container: one entry per line

        string Indent => new string(' ', 2 * first.Count);

        void Sep()
        {
            int n = first.Count - 1;
            if (n < 0) return;
            if (!first[n]) sb.Append(',');
            first[n] = false;
            if (block[n]) sb.Append('\n').Append(Indent);
            else if (sb.Length > 0 && sb[sb.Length - 1] != '[' && sb[sb.Length - 1] != '{') sb.Append(' ');
        }

        bool afterKey;

        void Begin()
        {
            if (afterKey) { afterKey = false; return; }
            Sep();
        }

        internal JsonOut Key(string k)
        {
            Sep();
            sb.Append(Q(k)).Append(": ");
            afterKey = true;
            return this;
        }

        /// <summary>the next item of a list (Inline or Open follows)</summary>
        internal JsonOut Item() => this;

        internal JsonOut Open(char c)
        {
            Begin();
            sb.Append(c);
            first.Add(true);
            block.Add(true);
            return this;
        }

        internal JsonOut Inline(char c)
        {
            Begin();
            sb.Append(c);
            first.Add(true);
            block.Add(false);
            return this;
        }

        internal JsonOut Close(char c)
        {
            int n = first.Count - 1;
            bool wasBlock = block[n], empty = first[n];
            first.RemoveAt(n);
            block.RemoveAt(n);
            if (wasBlock && !empty) sb.Append('\n').Append(Indent);
            sb.Append(c);
            return this;
        }

        internal JsonOut Str(string s) { Begin(); sb.Append(Q(s)); return this; }
        internal JsonOut Null() { Begin(); sb.Append("null"); return this; }
        internal JsonOut Bool(bool b) { Begin(); sb.Append(b ? "true" : "false"); return this; }
        internal JsonOut Int(int i) { Begin(); sb.Append(i.ToString(CultureInfo.InvariantCulture)); return this; }
        internal JsonOut Num(double v) { Begin(); sb.Append(N(v)); return this; }

        internal JsonOut Vec(float[] a)
        {
            Begin();
            if (a == null) { sb.Append("null"); return this; }
            sb.Append('[');
            for (int i = 0; i < a.Length; i++) sb.Append(i == 0 ? "" : ", ").Append(N(a[i]));
            sb.Append(']');
            return this;
        }

        internal JsonOut Strs(IEnumerable<string> list)
        {
            Begin();
            sb.Append('[');
            bool f = true;
            foreach (var s in list ?? new string[0])
            {
                if (s == null) continue;
                sb.Append(f ? "" : ", ").Append(Q(s));
                f = false;
            }
            sb.Append(']');
            return this;
        }

        internal string Text() => sb.ToString() + "\n";

        /// <summary>a number rounded to 6 decimals, or null when it is not finite</summary>
        internal static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            double r = Math.Round(v, 6, MidpointRounding.AwayFromZero);
            if (r == 0) return "0";
            return r.ToString("R", CultureInfo.InvariantCulture);
        }

        internal static string Q(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
