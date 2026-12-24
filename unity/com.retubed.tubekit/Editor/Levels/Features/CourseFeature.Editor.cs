// TubeKit for Unity's part of the level feature "course" (the reading part is Editor\Shared\CourseFeature.cs): a level
// with a TubeKit Course is a dynamic shooting course. Its start is the TubeKit Player Start, its areas are TubeKit
// Course Areas, its stop buttons are TubeKit Course's two fields, and its targets are TubeKit Spawns of the kind Course
// Target. The export writes the course block, with these checks (each with its fix where there is one):
//   no stop button (Create a stop button), no area (Add an area at the start), the start outside every area (Add an area
//   at the start), an area that is not a trigger (Turn on Is Trigger) or is tilted, medals not rising (Sort the medals),
//   anything outside the stage of 160 x 40 x 160 m round the level's origin, steel, spinners, plate racks, and climb
//   handles on a moving part, an enemy spawn (Remove it), a target no area can see, an area edge with no floor beyond
//   it, more than 120 targets, a stage with no light at all, and a pack name or a cover that will not do.
// The lighting feature asks IsCourseScene for its Non-Directional rule and its limit of light probes.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    internal sealed partial class CourseFeature
    {
        internal const string Group = "Course";
        /// <summary>more targets than this is a warning: the game's largest course has about 60</summary>
        internal const int ManyTargets = 120;
        /// <summary>how far beyond an area's edge the check looks for a floor, and how far down</summary>
        internal const float MarginOut = 1.5f, MarginDown = 6f;
        /// <summary>the eye's height in an area, for the check of what an area can see</summary>
        internal const float Eye = 1.6f;

        /// <summary>the scene's TubeKit Course, or null: a scene with one is a course</summary>
        internal static TubeKitCourse CourseOf(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var r in scene.GetRootGameObjects())
            {
                var c = r.GetComponentInChildren<TubeKitCourse>(true);
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>true when the scene is a shooting course: the one answer the other features ask (the lighting feature does)</summary>
        internal static bool IsCourseScene(Scene scene) => CourseOf(scene) != null;

        internal override bool Handles(Component c) =>
            c is TubeKitCourse || c is TubeKitCourseArea || (c is BoxCollider b && b.isTrigger && b.GetComponent<TubeKitCourseArea>() != null);

        internal override string InspectorGroup => Group;

        internal override string Since => "1.2.0";

        // ------------------------------------------------------------------------------------------ the inspector
        internal override void Inspector(LevelInspector i)
        {
            var level = i.Level;
            // found once and kept (SceneCache): an inspector draw never searches the scene
            var course = SceneCache.Find<TubeKitCourse>(level.gameObject.scene);
            if (course != null)
            {
                EditorGUILayout.LabelField(" ", "This level is a dynamic shooting course.", EditorStyles.miniLabel);
                if (GUILayout.Button(new GUIContent("Select TubeKit Course", "Its pack, medals, kit, and stop buttons.")))
                    Selection.activeGameObject = course.gameObject;
                return;
            }
            if (GUILayout.Button(new GUIContent("Make It a Course", "Adds TubeKit Course to this level, with an area and a stop button at the player start. Then place TubeKit Spawns of the kind Course Target.")))
                MakeCourse(level);
        }

        /// <summary>the level becomes a course: TubeKit Course on its root, an area around the start, and a stop button beside it</summary>
        internal static TubeKitCourse MakeCourse(TubeKitLevel level)
        {
            Undo.SetCurrentGroupName("Make It a Course");
            var course = Undo.AddComponent<TubeKitCourse>(level.gameObject);
            var start = StartOf(level.gameObject.scene);
            if (Areas(level.gameObject.scene).Count == 0) AddArea(level.gameObject.scene, start);
            AddStop(course, start);
            ExportCache.Bump();
            return course;
        }

        /// <summary>the player start's place and facing, or the level's origin facing +z</summary>
        internal static Pose StartOf(Scene scene)
        {
            foreach (var r in scene.GetRootGameObjects())
            {
                var s = r.GetComponentInChildren<TubeKitPlayerStart>(true);
                if (s == null) continue;
                var fwd = Vector3.ProjectOnPlane(s.transform.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                return new Pose(s.transform.position, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            }
            return new Pose(Vector3.zero, Quaternion.identity);
        }

        /// <summary>the same for a drawing: the player start found once and kept (SceneCache), read where it stands now</summary>
        internal static Pose StartShown(Scene scene)
        {
            var s = SceneCache.Find<TubeKitPlayerStart>(scene);
            if (s == null) return new Pose(Vector3.zero, Quaternion.identity);
            var fwd = Vector3.ProjectOnPlane(s.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            return new Pose(s.transform.position, Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        internal static List<TubeKitCourseArea> Areas(Scene scene)
        {
            var l = new List<TubeKitCourseArea>();
            foreach (var r in scene.GetRootGameObjects()) l.AddRange(r.GetComponentsInChildren<TubeKitCourseArea>(false));
            return l;
        }

        /// <summary>a new area of 3 x 3 x 3 m standing on the floor at the start</summary>
        internal static TubeKitCourseArea AddArea(Scene scene, Pose start)
        {
            var go = new GameObject("Course Area");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(start.position, start.rotation);
            go.AddComponent<BoxCollider>();
            var a = go.AddComponent<TubeKitCourseArea>();
            var b = go.GetComponent<BoxCollider>();
            b.isTrigger = true;
            b.center = new Vector3(0f, 1.5f, 0f);
            b.size = new Vector3(3f, 3f, 3f);
            Undo.RegisterCreatedObjectUndo(go, "Add a course area");
            ExportCache.Bump();
            return a;
        }

        /// <summary>a stop button beside the start, at hand height, as the game's courses have it</summary>
        internal static Transform AddStop(TubeKitCourse course, Pose start)
        {
            bool second = course.stopButton != null;
            var go = new GameObject(second ? "Second Stop Button" : "Stop Button");
            Undo.RegisterCreatedObjectUndo(go, "Create a stop button");
            Undo.SetTransformParent(go.transform, course.transform, "Create a stop button");
            go.transform.SetPositionAndRotation(start.position + start.rotation * new Vector3(second ? -1.3f : 1.3f, 1f, 1.2f), start.rotation);
            Undo.RecordObject(course, "Create a stop button");
            if (second) course.secondStopButton = go.transform;
            else course.stopButton = go.transform;
            EditorUtility.SetDirty(course);
            ExportCache.Bump();
            return go.transform;
        }

        // ------------------------------------------------------------------------------------------ the export
        static float[] V3(Vector3 v) => new[] { v.x, v.y, v.z };

        static float Yaw(Quaternion q)
        {
            var f = Vector3.ProjectOnPlane(q * Vector3.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-6f) return 0f;
            float y = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return Mathf.Round(y * 1000f) / 1000f;
        }

        internal override void Export(LevelExport e)
        {
            var course = CourseOf(e.Scene);
            if (course == null) return;
            var all = new List<TubeKitCourse>();
            foreach (var r in e.Scene.GetRootGameObjects()) all.AddRange(r.GetComponentsInChildren<TubeKitCourse>(true));
            if (all.Count > 1) e.Error("The level has " + all.Count + " TubeKit Courses. A level is one course. Keep one.", all[1]);
            if (course.gameObject != e.Level.gameObject)
                e.Note("TubeKit Course is on " + course.name + ". It belongs on the TubeKit Level's GameObject, where it is easy to find. It works where it is.", course);
            var c = new CoursePart();
            // the pack and its cover
            string pack = (course.pack ?? "").Trim();
            if (pack.Length > MostPackName)
            {
                var i = e.Error("The course's pack name is " + pack.Length + " characters long. It may have " + MostPackName + ".", course);
                string cut = pack.Substring(0, MostPackName);
                i.FixLabel = "Cut it to " + MostPackName;
                i.Fix = () => ExportFix.Change("Cut the pack name", course, () => course.pack = cut);
            }
            else if (pack.Length > 0) c.Pack = pack;
            if (course.packPicture != null) Cover(e, course, c);
            // the medals
            if (course.bronze < 1 || course.gold > MostScore || !(course.bronze < course.silver && course.silver < course.gold))
            {
                var i = e.Error($"The course's medals must rise: bronze below silver below gold, from 1 to {MostScore}. They are {course.bronze}, {course.silver}, and {course.gold}.", course);
                i.FixLabel = "Sort the medals";
                i.Fix = () => ExportFix.Change("Sort the medals", course, () => SortMedals(course));
            }
            c.Medals[0] = Mathf.Clamp(course.bronze, 1, MostScore);
            c.Medals[1] = Mathf.Clamp(course.silver, 1, MostScore);
            c.Medals[2] = Mathf.Clamp(course.gold, 1, MostScore);
            c.Kit = Kits[Mathf.Clamp((int)course.kit, 0, Kits.Length - 1)];
            // the start: the player start
            var start = StartOf(e.Scene);
            c.Start = new CoursePose { Pos = e.Lvl.SpawnPos ?? V3(start.position), Yaw = Yaw(start.rotation) };
            if (!OnStage(c.Start.Pos)) e.Error("The TubeKit Player Start lies outside the course's stage. " + StageWords, e.Level);
            // the stop buttons
            foreach (var t in new[] { course.stopButton, course.secondStopButton })
            {
                if (t == null) continue;
                if (t.gameObject.scene != e.Scene) { e.Error("The stop button " + t.name + " is not in the level's scene.", course); continue; }
                var p = new CoursePose { Pos = V3(t.position), Yaw = Yaw(t.rotation) };
                if (!OnStage(p.Pos)) e.Error("The stop button " + t.name + " lies outside the course's stage. " + StageWords, t);
                c.Stops.Add(p);
            }
            if (c.Stops.Count == 0)
            {
                var i = e.Error("The course has no stop button. The run ends when the player presses or shoots it.", course);
                i.FixLabel = "Create a stop button";
                i.Fix = () => AddStop(course, start);
            }
            // the areas
            var areas = Areas(e.Scene);
            foreach (var a in areas)
            {
                var b = a.GetComponent<BoxCollider>();
                if (b == null || !b.enabled) { e.Error("The course area " + a.name + " has no Box Collider that is on. Its box is the area.", a); continue; }
                if (!b.isTrigger)
                {
                    var i = e.Error("The course area " + a.name + "'s Box Collider is solid. Turn on Is Trigger, so the player and bullets pass through it.", a);
                    i.FixLabel = "Turn on Is Trigger";
                    i.Fix = () => ExportFix.Change("Turn on Is Trigger", b, () => b.isTrigger = true);
                }
                if (Vector3.Angle(a.transform.up, Vector3.up) > 1f)
                    e.Warning("The course area " + a.name + " is tilted. An area turns about the vertical only, so it exports upright.", a);
                var size = Vector3.Scale(b.size, a.transform.lossyScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                var p = new CoursePose { Pos = V3(a.transform.TransformPoint(b.center)), Yaw = Yaw(a.transform.rotation), Size = V3(size) };
                if (!OnStage(p.Pos)) { e.Error("The course area " + a.name + " lies outside the course's stage. " + StageWords, a); continue; }
                if (!(size.x > 0f && size.y > 0f && size.z > 0f)) { e.Error("The course area " + a.name + " has a size of 0 on an axis.", a); continue; }
                if (c.Areas.Count == MostAreas) { e.Error("The course has more than " + MostAreas + " areas. Join some.", a); break; }
                c.Areas.Add(p);
            }
            if (c.Areas.Count == 0)
            {
                var i = e.Error("The course has no TubeKit Course Area. A shot from outside every area costs 10 points.", course);
                i.FixLabel = "Add an area at the start";
                i.Fix = () => AddArea(e.Scene, start);
            }
            else if (!InAnArea(c, start.position + Vector3.up * 1f))
            {
                var i = e.Error("The TubeKit Player Start stands outside every course area, so every shot from the start costs 10 points.", e.Level);
                i.FixLabel = "Add an area at the start";
                var scene = e.Scene;
                i.Fix = () => AddArea(scene, start);
            }
            e.Lvl.Parts.Set(c);
            Stage(e);
            Spawns(e, c);
            Margins(e, areas);
            Dark(e);
            foreach (var r in e.Scene.GetRootGameObjects())
                foreach (var v in r.GetComponentsInChildren<TubeKitVendoPlace>(false))
                    e.Note("A course has no VendO, so the TubeKit VendO Place " + v.name + " does nothing.", v);
        }

        internal const string StageWords = "A course fits in 160 x 40 x 160 m round the level's origin: x and z from -80 to 80, y from -4 to 36.";

        static void SortMedals(TubeKitCourse c)
        {
            var m = new[] { Mathf.Clamp(c.bronze, 1, MostScore), Mathf.Clamp(c.silver, 1, MostScore), Mathf.Clamp(c.gold, 1, MostScore) };
            Array.Sort(m);
            if (m[1] <= m[0]) m[1] = m[0] + 1;
            if (m[2] <= m[1]) m[2] = m[1] + 1;
            c.bronze = m[0];
            c.silver = m[1];
            c.gold = m[2];
        }

        static void Cover(LevelExport e, TubeKitCourse course, CoursePart c)
        {
            string path = AssetDatabase.GetAssetPath(course.packPicture);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
            {
                e.Error("The pack picture " + course.packPicture.name + " must be a PNG or JPG file.", course.packPicture);
                return;
            }
            string rel = "levels/" + (e.Lvl.Id.Length > 0 ? e.Lvl.Id : "course") + "_pack" + (ext == ".png" ? ".png" : ".jpg");
            c.PackPicture = rel;
            if (!e.Building) return;
            try { e.Build.AddFile(rel, File.ReadAllBytes(Path.GetFullPath(path))); }
            catch (Exception x) { e.Error("The pack picture " + course.packPicture.name + " could not be read: " + x.Message, course.packPicture); c.PackPicture = null; }
        }

        /// <summary>true when the point stands in one of the course's areas</summary>
        internal static bool InAnArea(CoursePart c, Vector3 p)
        {
            foreach (var a in c.Areas)
            {
                var local = Quaternion.Inverse(Quaternion.Euler(0f, a.Yaw, 0f)) * (p - new Vector3(a.Pos[0], a.Pos[1], a.Pos[2]));
                if (Mathf.Abs(local.x) <= a.Size[0] * 0.5f && Mathf.Abs(local.y) <= a.Size[1] * 0.5f && Mathf.Abs(local.z) <= a.Size[2] * 0.5f) return true;
            }
            return false;
        }

        /// <summary>everything of the level on the stage: the first renderer or collider outside is an error</summary>
        static void Stage(LevelExport e)
        {
            var box = new Bounds();
            box.SetMinMax(new Vector3(-StageHalfWidth, StageBottom, -StageHalfWidth), new Vector3(StageHalfWidth, StageTop, StageHalfWidth));
            box.Expand(0.002f);
            foreach (var go in e.NodeObjects)
            {
                if (go == null) continue;
                Bounds? b = null;
                var r = go.GetComponent<Renderer>();
                if (r != null && r.enabled) b = r.bounds;
                foreach (var col in go.GetComponents<Collider>())
                {
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    if (b == null) b = col.bounds;
                    else { var x = b.Value; x.Encapsulate(col.bounds); b = x; }
                }
                if (b == null) continue;
                if (box.Contains(b.Value.min) && box.Contains(b.Value.max)) continue;
                e.Error(go.name + " reaches outside the course's stage. " + StageWords + " Move or shrink it.", go);
                return;
            }
        }

        /// <summary>the checks of the level's spawns as a course's: enemies, items, steel on moving parts, and what the areas see</summary>
        static void Spawns(LevelExport e, CoursePart c)
        {
            var spawns = new List<TubeKitSpawn>();
            foreach (var r in e.Scene.GetRootGameObjects()) spawns.AddRange(r.GetComponentsInChildren<TubeKitSpawn>(false));
            int targets = 0;
            foreach (var s in spawns)
            {
                if (s.kind == "enemy")
                {
                    var i = e.Error("The enemy spawn " + s.name + " is in a course. A course has no enemies: the game's scoring has no rule for them.", s);
                    var go = s.gameObject;
                    i.FixLabel = "Remove it";
                    i.Fix = () => { Undo.DestroyObjectImmediate(go); ExportCache.Bump(); };
                    continue;
                }
                if (s.kind == "item")
                {
                    e.Note("The item spawn " + s.name + " is placed again at each start of a run, as the game's courses place their guns on tables.", s);
                    continue;
                }
                if (s.kind != "courseTarget") continue;
                targets++;
                string type = s.targetType ?? "";
                if ((type == "steel" || type == "spinner" || type == "plateRack" || type == "climb") && MotionFeature.Moves(s.gameObject))
                    e.Error("The course target " + s.name + " is a " + CourseTargetKind.TypeLabels[Math.Max(0, Array.IndexOf(CourseTargetKind.Types, type))].ToLowerInvariant()
                            + " under a moving part. It hangs on the world with hinges, so it cannot ride one. Only paper rides a moving part.", s);
                if (type == "climb" || type == "plinth") continue;
                if (!Seen(c, s)) e.Warning("No course area can see the course target " + s.name + ": something stands between it and the eyes in every area.", s);
            }
            if (targets > ManyTargets) e.Warning("The course has " + targets + " targets. The game's largest course has about 60. Above " + ManyTargets + " the setup of each run takes long.", e.Level);
            if (targets == 0) e.Warning("The course has no targets. Add TubeKit Spawns of the kind Course Target.", e.Level);
        }

        /// <summary>true when a line from the eye height of some area's middle reaches the target</summary>
        static bool Seen(CoursePart c, TubeKitSpawn s)
        {
            Physics.SyncTransforms();
            var at = s.transform.position + s.transform.rotation * CourseTargetKind.Middle(s);
            foreach (var a in c.Areas)
            {
                float floor = a.Pos[1] - a.Size[1] * 0.5f;
                var eye = new Vector3(a.Pos[0], floor + Eye, a.Pos[2]);
                var d = at - eye;
                bool blocked = false;
                foreach (var h in Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(s.transform)) { blocked = true; break; }
                if (!blocked) return true;
            }
            return false;
        }

        /// <summary>a floor or a wall beyond each area's edge: a player who steps out there must not fall off the stage</summary>
        static void Margins(LevelExport e, List<TubeKitCourseArea> areas)
        {
            Physics.SyncTransforms();
            foreach (var a in areas)
            {
                var b = a.GetComponent<BoxCollider>();
                if (b == null) continue;
                var t = a.transform;
                var size = Vector3.Scale(b.size, t.lossyScale);
                var center = t.TransformPoint(b.center);
                float floor = center.y - Mathf.Abs(size.y) * 0.5f;
                var yaw = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
                foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    float half = Mathf.Abs(Vector3.Dot(size, new Vector3(Mathf.Abs(dir.x), 0f, Mathf.Abs(dir.z)))) * 0.5f;
                    var edge = new Vector3(center.x, floor + 0.5f, center.z) + yaw * dir * (half + MarginOut);
                    bool ground = Physics.Raycast(edge, Vector3.down, MarginDown, ~0, QueryTriggerInteraction.Ignore);
                    bool wall = Physics.Raycast(new Vector3(center.x, floor + 1f, center.z), yaw * dir, half + MarginOut, ~0, QueryTriggerInteraction.Ignore);
                    if (ground || wall) continue;
                    e.Warning("Beyond an edge of the course area " + a.name + " there is no floor and no wall, so a player who steps out there falls off the stage. TubeKit puts them back at the start, and the run fails. Give the stage a floor or a wall there.", a);
                    break;
                }
            }
        }

        /// <summary>a stage with no bake, no light, and a black ambient light shows black</summary>
        static void Dark(LevelExport e)
        {
            bool baked = LightmapSettings.lightmaps != null && LightmapSettings.lightmaps.Length > 0;
            bool lights = false;
            foreach (var r in e.Scene.GetRootGameObjects())
                foreach (var l in r.GetComponentsInChildren<Light>(false)) if (l.enabled && l.intensity > 0f) lights = true;
            var lv = e.Level;
            bool black = lv.ambient == LevelAmbient.Color && lv.ambientColor.maxColorComponent * lv.ambientIntensity < 0.02f;
            if (!baked && !lights && black)
                e.Warning("The course has no bake, no light, and a black ambient light, so its stage shows black. Raise the ambient light, add a light, or bake.", lv);
        }

        // ------------------------------------------------------------------------------------------ levels.json
        internal override void Write(JsonOut.Obj o, LvlLevel l)
        {
            var c = Of(l);
            if (c == null) return;
            var co = new JsonOut.Obj();
            if (c.Pack != null) co.Add("pack", JsonOut.Text(c.Pack));
            if (c.PackPicture != null) co.Add("packPicture", JsonOut.Text(c.PackPicture));
            var m = new JsonOut.Arr();
            foreach (var x in c.Medals) m.Add(JsonOut.Int(x));
            co.Add("medals", m);
            if (c.Kit != DefaultKit) co.Add("kit", JsonOut.Text(c.Kit));
            co.Add("start", Pose(c.Start));
            var stops = new JsonOut.Arr();
            foreach (var s in c.Stops) stops.Add(Pose(s));
            co.Add("stops", stops);
            var areas = new JsonOut.Arr();
            foreach (var a in c.Areas) areas.Add(Pose(a));
            co.Add("areas", areas);
            o.Add("course", co);
        }

        static JsonOut.Obj Pose(CoursePose p)
        {
            var o = new JsonOut.Obj();
            o.Add("pos", Vec(p.Pos));
            if (p.Yaw != 0f) o.Add("yaw", JsonOut.Num(p.Yaw));
            if (p.Size != null) o.Add("size", Vec(p.Size));
            return o;
        }

        static JsonOut.Arr Vec(float[] v)
        {
            var a = new JsonOut.Arr();
            foreach (var x in v) a.Add(JsonOut.Num(x));
            return a;
        }

        // ------------------------------------------------------------------------------------------ signals
        // a course sends "run started" and "run ended" by itself: a maker need not listen for them
        internal override IEnumerable<string> SignalsSentAnyway(LevelExport e)
        {
            if (CourseOf(e.Scene) == null) yield break;
            yield return RunStarted;
            yield return RunEnded;
        }

        internal override IEnumerable<string> SignalsSent(LevelExport e)
        {
            if (CourseOf(e.Scene) == null) yield break;
            foreach (var r in e.Scene.GetRootGameObjects())
                foreach (var s in r.GetComponentsInChildren<TubeKitSpawn>(false))
                {
                    if (s.kind != "courseTarget") continue;
                    if ((s.targetType == "steel" || s.targetType == "plinth") && !string.IsNullOrEmpty(s.targetSends)) yield return s.targetSends.Trim();
                    if (s.targetType == "plinth" && !string.IsNullOrEmpty(s.targetSendsOff)) yield return s.targetSendsOff.Trim();
                }
        }

        internal override IEnumerable<string> SignalsHeard(LevelExport e)
        {
            if (CourseOf(e.Scene) == null) yield break;
            foreach (var r in e.Scene.GetRootGameObjects())
                foreach (var s in r.GetComponentsInChildren<TubeKitSpawn>(false))
                    if (s.kind == "courseTarget" && s.targetType == "animated" && !string.IsNullOrEmpty(s.targetStartsOn)) yield return s.targetStartsOn.Trim();
        }
    }
}
