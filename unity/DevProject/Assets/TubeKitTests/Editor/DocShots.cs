// The Unity editor's pictures for TubeKit 4 Weenies (docs\weenies). Developer only: it lives in the development project,
// never in the package mod makers get. Run Unity with its window shown (not -batchmode), on the main monitor:
//
//   Unity.exe -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.DocShots.Run
//             -docShots <TubeKit>\tools\docs\shots.json -docOut <folder> [-docOnly id,id]
//
// tools\docs\shots.py unity runs it, with Unity's UI Scaling at 150 percent for the run.
//
// First it measures the screen (DocShotsGeometry.cs): a marker window of its own (DocShotsMarker, magenta with a cyan
// corner) is shown at two known positions, as a floating window and as a utility window, and found on a grab of the
// screen. That gives where a window's content lands for a position, the screen pixels per GUI point, and the title's
// height above the content, whatever Unity's UI scale and Windows' display scale are. The log's first lines say whether
// it worked. Without a calibration no picture is taken.
//
// Then for each shot of kind "unity" in the shot list it sets the editor up as the shot's "setup" says, puts the
// window's content at the top left of the working area (the screen less the taskbar) at the asked size in GUI points,
// waits for it to draw, and grabs exactly that content from the screen in physical pixels (DocShotsScreen.cs, no title
// bar, no neighbors). It moves the window and grabs it again: when the two grabs differ, the frame held something that
// is not the window, and the shot fails with that reason instead of saving a wrong picture. It writes <id>.png and
// <id>.json (the place, the size, and the measured pixels per point, for tools\docs\annotate.py), and exits Unity.
//
// The pictures show the docs' example mod, "Rail Kit" by yourname, made here from TubeKit's starters under
// Assets/_TkDocs (scratch, like _TkShots). Set TUBEKIT_RETUBED to C:\RETUBED (a junction to the real folder is fine) so
// the checklist shows the docs' example path.
//
// The setup of a shot (tools\docs\shots.json):
//   "open":   "tubekit-window", "properties" (Unity's floating Properties window of the target), "picture-window",
//             "import-h3vr", or "scene" (a floating Scene view of its own on a copy of the target's item)
//   "target": "profile", "item:<ID>", or "item:<ID>/<child path>" with an optional ":<component type name>", or
//             "material:<name>" for a material of the fixture's folder (the Properties window shows its inspector)
//   "fixture": "broken", "mount-types", "vendo", or "hub" (an item target for all but mount-types): the fixture as an item page leaves it, for this shot only
//             (ItemFixture), or "in-mod": the target item, beside the mod, listed by the profile for this shot
//   "focus":  [meters]: a scene shot centered on its selected part at that view size, not on the whole item
//   "handles": false hides Unity's move and turn handles for the shot, so a gizmo under them shows
//   "size":   [width, height] of the window's content in GUI points (default 760 x 840, the Scene view 800 x 520). The
//             import dialog keeps its own fixed size
//   "view":   [pitch, yaw] of the Scene view, "select": what the Scene view has selected (the same forms as target)
//   "sound":  a game sound's name. For this shot the profile has one sound replacement of it: Clips holding shot (a
//             short tone written to Assets/_TkDocs/Rail Kit/shot.wav), Items own:Pistol, the Pistol among the mod's
//             items, and TubeKit Version 1.0.0. Every other shot has the profile without them
//   "scroll": "bottom" shows a Properties window scrolled to its end, for a field far down a long inspector, and
//             "scrollBack": N points short of its end, for a list whose start the end would cut
//   "run":    "build-install" or "make-zip": the TubeKit window's Build and Install, or its Make Zip, before the picture
//   "code":   "own-source" sets the profile's Code to Own Source with Source Folder ModSource/RailKit, and writes the
//             plugin of code-with-unity.md there, beside Assets, for this shot. Every other shot has Code Generated
//   the gun pages' "sheets", "set", "definitions", "well", and "frame": see DocShotsGuns.cs
//   the 1.2.0 pages' "skin:" targets, "itemSheet", "skinPaint", "gamePart", "previewRounds", "seeThrough", and
//             "grabPoint": see DocShotsFeatures.cs
//
// The log, <docOut>\docshots.txt, is written as it goes: the calibration, then "<id>: taken, ..." or
// "<id>: failed: <why>" per shot.
//
// What it cannot capture: Unity's main menu and right-click menus, and Unity's dialogs (EditorUtility.DisplayDialog).
// On Windows these are the system's own menus and boxes, modal to the editor, so no script of the editor runs while
// they are open. The docs write menu paths as text instead (TubeKit > TubeKit Window).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        const string Active = "TubeKitTests.DocShots.Active", At = "TubeKitTests.DocShots.Index",
                     Notes = "TubeKitTests.DocShots.Notes", Started = "TubeKitTests.DocShots.Start",
                     FailedCount = "TubeKitTests.DocShots.Failed";
        const string Fixture = "Assets/_TkDocs/Rail Kit";
        /// <summary>screen pixels between the working area's edge and a window</summary>
        const int Margin = 16;
        /// <summary>screen pixels a window is moved by for the second grab</summary>
        const int Move = 40;
        /// <summary>the largest share of pixels the two grabs may differ in (a blinking caret, a redrawn handle)</summary>
        const double MostDiffer = 0.01;

        sealed class Shot
        {
            internal string Id;
            internal JValue Setup;
        }

        static List<Shot> shots;
        static IEnumerator work;
        static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
        static GameObject sceneCopy;
        static SceneView shotScene;
        static Calibration floating, utility;

        static void Note(string line)
        {
            SessionState.SetString(Notes, SessionState.GetString(Notes, "") + line + "\n");
            // written as it goes, so a run that stops half way still says how far it got
            try
            {
                Directory.CreateDirectory(OutDir());
                File.WriteAllText(Path.Combine(OutDir(), "docshots.txt"), SessionState.GetString(Notes, ""), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        static void Failed(string id, string why)
        {
            Note(id + ": failed: " + why);
            SessionState.SetInt(FailedCount, SessionState.GetInt(FailedCount, 0) + 1);
        }

        public static void Run()
        {
            SessionState.SetBool(Active, true);
            SessionState.SetInt(At, 0);
            SessionState.SetString(Notes, "");
            SessionState.SetInt(FailedCount, 0);
            SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
            SessionState.SetBool(LastBuildCleared, false);
            // the example mod is made again at every run, so it is what TubeKit's starters make today
            if (AssetDatabase.IsValidFolder("Assets/_TkDocs")) AssetDatabase.DeleteAsset("Assets/_TkDocs");
            Arm();
        }

        // Unity may reload its scripts after the entry point ran: the place in the list is kept in SessionState, and the
        // screen is measured again
        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (SessionState.GetBool(Active, false)) EditorApplication.delayCall += Arm;
        }

        static void Arm()
        {
            try
            {
                shots = Load(Cli.Get("-docShots"), Cli.List("-docOnly"));
                work = Work();
                steps.Clear();
                steps.Push(work);
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            catch (Exception e)
            {
                Note("failed: " + e.Message);
                Finish(1);
            }
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > RunLimit())
                {
                    Note($"stopped: {RunLimit() / 60:0} minutes passed");
                    Finish(1);
                    return;
                }
                // An editor update is no coroutine runner: a yielded IEnumerator is run here, innermost first, and
                // anything else yielded waits one editor update.
                while (true)
                {
                    var top = steps.Peek();
                    if (!top.MoveNext())
                    {
                        steps.Pop();
                        if (steps.Count == 0) { Finish(SessionState.GetInt(FailedCount, 0) > 0 ? 1 : 0); return; }
                        continue;
                    }
                    if (top.Current is IEnumerator inner) { steps.Push(inner); continue; }
                    return;
                }
            }
            catch (Exception e)
            {
                Note("failed: " + e);
                Finish(1);
            }
        }

        static List<Shot> Load(string path, List<string> only)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new InvalidOperationException("-docShots names no shot list: " + path);
            var root = PackageJson.Parse(File.ReadAllText(path));
            var list = new List<Shot>();
            var all = root.Get("shots");
            if (all == null || all.Items == null) return list;
            foreach (var s in all.Items)
            {
                var kind = s.Get("kind");
                var id = s.Get("id");
                if (kind == null || kind.String != "unity" || id == null) continue;
                if (only.Count > 0 && !only.Contains(id.String)) continue;
                list.Add(new Shot { Id = id.String, Setup = s.Get("setup") });
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the work
        static IEnumerator Work()
        {
            var screen = DocShotsScreen.Virtual();
            var area = DocShotsScreen.WorkArea();
            Note($"Unity {Application.unityVersion}, UI scale {Mathf.RoundToInt(EditorGUIUtility.pixelsPerPoint * 100f)} % (pixels per point {EditorGUIUtility.pixelsPerPoint.ToString(CultureInfo.InvariantCulture)}), " +
                 $"the screen {screen}, its working area {area}");
            if (Application.isBatchMode) { Note("calibration failed: Unity runs in batch mode, so nothing is drawn. Start it with its window (no -batchmode)"); Finish(1); yield break; }
            Calibration cal = null;
            yield return Calibrate(false, c => cal = c);
            floating = cal;
            yield return Calibrate(true, c => cal = c);
            utility = cal;
            foreach (var (name, c) in new[] { ("floating windows", floating), ("utility windows", utility) })
            {
                if (c == null || c.Problem != null)
                {
                    Note($"calibration failed for {name}: {(c == null ? "no result" : c.Problem)}. No picture is taken.");
                    Finish(1);
                    yield break;
                }
                Note($"calibration of {name}: ok, {c}");
            }
            var most = ShotGeometry.MostPoints(area, floating.Headroom, Margin, floating.PixelsPerPoint);
            Note(string.Format(CultureInfo.InvariantCulture, "a floating window's content fits up to {0:0} x {1:0} GUI points on this screen", most.w, most.h));

            for (int i = SessionState.GetInt(At, 0); i < shots.Count; i++)
            {
                yield return Take(shots[i], area);
                SessionState.SetInt(At, i + 1);
            }
            Note(SessionState.GetInt(FailedCount, 0) == 0 ? "done: every shot taken" : $"done: {SessionState.GetInt(FailedCount, 0)} shot(s) failed");
        }

        static IEnumerator Frames(int n, double seconds, EditorWindow w = null)
        {
            double until = EditorApplication.timeSinceStartup + seconds;
            for (int i = 0; i < n || EditorApplication.timeSinceStartup < until; i++)
            {
                if (w != null) w.Repaint();
                yield return null;
            }
        }

        /// <summary>the marker window at two places, found on the screen -> the calibration (with its problem, if any)</summary>
        static IEnumerator Calibrate(bool asUtility, Action<Calibration> done)
        {
            var places = new[] { new PosRect(120, 140, 300, 200), new PosRect(420, 300, 460, 300) };
            var found = new PxRect[2];
            float guiWidth = 0, ppp = EditorGUIUtility.pixelsPerPoint;
            int headroom = 0;
            var notes = new List<string>();
            for (int k = 0; k < 2; k++)
            {
                var m = ScriptableObject.CreateInstance<DocShotsMarker>();
                m.titleContent = new GUIContent("DocShots");
                if (asUtility) m.ShowUtility(); else m.Show();
                m.position = new Rect((float)places[k].X, (float)places[k].Y, (float)places[k].W, (float)places[k].H);
                m.Focus();
                yield return Frames(20, 0.8, m);
                var screen = DocShotsScreen.Virtual();
                var grab = DocShotsScreen.Grab(screen);
                var frame = DocShotsScreen.Foreground();
                if (grab == null) { notes.Add("Windows gave no picture of the screen"); m.Close(); break; }
                var box = ShotGeometry.FindColor(grab, screen.W, screen.H, DocShotsMarker.Field.r, DocShotsMarker.Field.g, DocShotsMarker.Field.b);
                var corner = ShotGeometry.FindColor(grab, screen.W, screen.H, DocShotsMarker.Corner.r, DocShotsMarker.Corner.g, DocShotsMarker.Corner.b);
                if (box.Empty) notes.Add($"the marker at {places[k]} is not on the screen (drawn {m.Draws} times)");
                else
                {
                    box = new PxRect(box.X + screen.X, box.Y + screen.Y, box.W, box.H);
                    corner = new PxRect(corner.X + screen.X, corner.Y + screen.Y, corner.W, corner.H);
                    if (corner.Empty || Math.Abs(corner.X - box.X) > 3 || Math.Abs(corner.Y - box.Y) > 3)
                        notes.Add($"the marker's top-left corner is not where it was drawn (corner {corner}, marker {box}): the screen is read flipped or cut");
                    found[k] = box;
                    if (k == 0)
                    {
                        guiWidth = m.DrawnWidth;
                        ppp = m.DrawnPixelsPerPoint > 0 ? m.DrawnPixelsPerPoint : ppp;
                        if (!frame.Empty && box.Inside(frame)) headroom = box.Y - frame.Y;
                    }
                    Note($"  marker {(asUtility ? "utility" : "floating")} at {places[k]} position units: content at {box} screen pixels, window frame {frame}, drew {m.DrawnWidth:F0} x {m.DrawnHeight:F0} points");
                }
                m.Close();
                yield return Frames(5, 0.2);
            }
            if (notes.Count > 0) { done(new Calibration { Problem = string.Join("; ", notes) }); yield break; }
            var c = Calibration.Solve(places[0], found[0], places[1], found[1], guiWidth, ppp, headroom);
            if (c.Headroom <= 0) { c.Headroom = (int)Math.Ceiling(60 * c.ScaleY); Note($"  the window frame was not readable: {c.Headroom} pixels of title assumed"); }
            done(c);
        }

        static IEnumerator Take(Shot shot, PxRect area)
        {
            EditorWindow win = null;
            bool isUtility = false;
            float[] size = null;
            string why = null;
            // a window an earlier shot left floating would stand over this one (DocShotsHands.cs)
            CloseStrays(shot.Id);
            try { ClearLastBuild(); }
            catch (Exception e) { Failed(shot.Id, "could not clear the Last build line: " + e.Message); yield break; }
            try { SoundFixture(Str(shot.Setup, "sound")); }
            catch (Exception e) { Failed(shot.Id, "could not set up the sound replacement: " + e.Message); yield break; }
            try { CodeFixture(Str(shot.Setup, "code")); }
            catch (Exception e) { Failed(shot.Id, "could not set up Own Source: " + e.Message); yield break; }
            try { ItemFixture(Str(shot.Setup, "fixture"), Str(shot.Setup, "target", "profile")); }
            catch (Exception e) { Failed(shot.Id, "could not set up the fixture " + Str(shot.Setup, "fixture") + ": " + e.Message); yield break; }
            try { ActionFixture(Str(shot.Setup, "action")); }
            catch (Exception e) { Failed(shot.Id, "could not set the big button: " + e.Message); yield break; }
            try { LevelFixture(Str(shot.Setup, "level")); }
            catch (Exception e) { Failed(shot.Id, "could not set up the docs level: " + e.Message); yield break; }
            // the gun pages' setups (DocShotsGuns.cs): sheets, fields set for the shot, the definitions
            string gunWhy;
            try { gunWhy = GunSetup(shot.Setup, () => Target(Str(shot.Setup, "target", "profile"))); }
            catch (Exception e) { gunWhy = "could not set up: " + (e.InnerException ?? e).Message; }
            if (gunWhy != null) { Failed(shot.Id, gunWhy); PutBackGuns(); yield break; }
            // the 1.2.0 pages' setups (DocShotsFeatures.cs): item sheets, the skin's paint, Preview Rounds, a grab point
            string featureWhy;
            try { featureWhy = FeatureSetup(shot.Setup); FeatureHands(shot.Setup); }
            catch (Exception e) { featureWhy = "could not set up: " + (e.InnerException ?? e).Message; }
            if (featureWhy != null) { Failed(shot.Id, featureWhy); PutBackFeatures(); PutBackGuns(); yield break; }
            try { win = Open(shot, out isUtility, out size); }
            catch (Exception e) { why = "could not set up: " + (e.InnerException ?? e).Message; }
            if (win == null) { Failed(shot.Id, why ?? "no window opened"); yield break; }
            yield return Frames(10, 0.5, win);
            var cal = isUtility ? utility : floating;

            // the content's place and size on the screen, then the position that gives it
            var now = win.position;
            int cw = isUtility ? cal.Content(Pos(now)).W : (int)Math.Round(size[0] * cal.PixelsPerPoint);
            int ch = isUtility ? cal.Content(Pos(now)).H : (int)Math.Round(size[1] * cal.PixelsPerPoint);
            var place = ShotGeometry.Place(area, cw, ch, cal.Headroom, Margin, out string fit);
            if (place == null) { Failed(shot.Id, fit); Close(win); yield break; }
            var want = isUtility ? cal.PlaceFor(place.Value.X, place.Value.Y, now.width, now.height)
                                 : cal.PositionFor(place.Value.X, place.Value.Y, size[0], size[1]);
            win.position = new Rect((float)want.X, (float)want.Y, (float)want.W, (float)want.H);
            focusSize = Nums(shot.Setup, "focus") is float[] fz && fz.Length > 0 ? fz[0] : 0f;
            var handlesVal = shot.Setup != null ? shot.Setup.Get("handles") : null;
            bool hideHandles = handlesVal != null && handlesVal.Kind == JKind.Bool && !handlesVal.Bool;
            bool toolsWere = Tools.hidden;
            if (hideHandles) Tools.hidden = true;
            if (win is SceneView sv && sceneCopy != null) Reframe(sv);
            // the Animation window knows its clip only after it was drawn at its place: its timeline is fitted then
            if (Str(shot.Setup, "open") == "animation")
            {
                yield return Frames(10, 0.5, win);
                FitTimeline(win, Target(Str(shot.Setup, "target", "profile")));
            }
            win.Focus();
            DocShotsScreen.ParkCursor();
            yield return Frames(40, 2.5, win);
            var got = win.position;
            if (Math.Abs(got.width - want.W) > 1 || Math.Abs(got.height - want.H) > 1)
                Note($"{shot.Id}: note: asked {want} position units, the window took {Pos(got)} (its own smallest or largest size)");
            if (Str(shot.Setup, "scroll") == "bottom")
            {
                // twice: the inspector's height is known only after it was drawn at the first place
                for (int k = 0; k < 2; k++)
                {
                    if (!ScrollToEnd(win, ScrollBack(shot.Setup))) { Failed(shot.Id, "the window has nothing to scroll"); Close(win); yield break; }
                    yield return Frames(10, 0.5, win);
                }
            }
            string run = Str(shot.Setup, "run");
            if (run == "test")
            {
                string failed = null;
                yield return RunTest(win, w => failed = w);
                if (failed != null) { Failed(shot.Id, failed); Close(win); yield break; }
                yield return Frames(20, 1.0, win);
            }
            if (run == "build-install" || run == "make-zip")
            {
                string failed = null;
                yield return BuildInstall(win, w => failed = w, run == "make-zip");
                if (failed != null) { Failed(shot.Id, failed); Close(win); yield break; }
                yield return Frames(20, 1.0, win);
            }
            var rect = cal.Content(Pos(got));
            if (!rect.Inside(DocShotsScreen.Virtual())) { Failed(shot.Id, $"its content {rect} is not all on the screen"); Close(win); yield break; }
            // a window of another program in front covers every editor window: wait for it, then name it
            for (int k = 0; k < 20 && !DocShotsScreen.ForegroundIsOurs(); k++)
            {
                win.Focus();
                yield return Frames(5, 0.5, win);
            }
            if (!DocShotsScreen.ForegroundIsOurs())
            {
                Failed(shot.Id, "another program's window is in front of Unity, so a picture would show it: " + DocShotsScreen.ForegroundWindow());
                Close(win);
                yield break;
            }
            var first = DocShotsScreen.Grab(rect);
            if (first == null) { Failed(shot.Id, "Windows gave no picture of the screen"); Close(win); yield break; }
            if (ShotGeometry.Flat(first)) { Failed(shot.Id, $"the {rect.W} x {rect.H} pixels at {rect} are one flat color: the window was not drawn, or is under another"); Close(win); yield break; }

            // the check: the same window a little further on must give the same picture
            win.position = new Rect(got.x + (float)(Move / cal.ScaleX), got.y + (float)(Move / cal.ScaleY), got.width, got.height);
            win.Focus();
            yield return Frames(15, 0.8, win);
            var askedMoved = win.position;
            var moved = cal.Content(Pos(win.position));
            var second = moved.W == rect.W && moved.H == rect.H ? DocShotsScreen.Grab(moved) : null;
            double differ = ShotGeometry.Differ(first, second);
            // twice more, from the first place again: a window still drawing (a list being checked, a picture being
            // made) differs once and then holds still
            for (int retry = 0; retry < 2 && differ > MostDiffer; retry++)
            {
                Note(string.Format(CultureInfo.InvariantCulture, "{0}: note: {1:0.#} % differ, tried again", shot.Id, differ * 100));
                win.position = got;
                win.Focus();
                yield return Frames(30, 1.5, win);
                first = DocShotsScreen.Grab(rect);
                win.position = askedMoved;
                win.Focus();
                yield return Frames(15, 0.8, win);
                moved = cal.Content(Pos(win.position));
                second = moved.W == rect.W && moved.H == rect.H ? DocShotsScreen.Grab(moved) : null;
                differ = ShotGeometry.Differ(first, second);
            }
            if (differ > MostDiffer)
            {
                // the two grabs, to look at: <id>.differ-first.png at the window's place, <id>.differ-moved.png moved
                SaveGrab(shot.Id + ".differ-first", first, rect);
                SaveGrab(shot.Id + ".differ-moved", second, moved);
                Failed(shot.Id, string.Format(CultureInfo.InvariantCulture,
                    "the picture changed when the window moved {0} pixels: {1:0.#} % of its pixels differ, so the frame {2} holds something that is not the window's content. "
                    + "The window was asked to {3} and is at {4}. {5}. The two grabs are {6}.differ-first.png and {6}.differ-moved.png",
                    Move, differ * 100, rect, askedMoved, win.position, Windows(), shot.Id));
                Close(win);
                yield break;
            }
            Save(shot.Id, first, rect, got, win, cal);
            if (hideHandles) Tools.hidden = toolsWere;
            PutBackIcons();
            Close(win);
            // a scene shot's copy of the item goes at once: a copy left in the scene is a warning for Build and Install
            if (sceneCopy != null) { UnityEngine.Object.DestroyImmediate(sceneCopy); sceneCopy = null; }
            yield return Frames(3, 0.1);
        }

        static PosRect Pos(Rect r) => new PosRect(r.x, r.y, r.width, r.height);

        static void Close(EditorWindow w)
        {
            try { if (w != null) w.Close(); } catch (Exception) { }
            if (w == shotScene) shotScene = null;
        }

        /// <summary>
        /// the item filling the view: its renderers' bounds (no minimum box, which left a 6 cm rail cover small), the
        /// view's size a little over their radius so the gizmos around it show too
        /// </summary>
        static float focusSize;

        static void Reframe(SceneView sv)
        {
            // the finger's rings again: the selection a scene shot makes forgets them (DocShotsHands.cs)
            if (handRings) HandHandles.Show(1, false);
            Bounds? b = null;
            foreach (var r in sceneCopy.GetComponentsInChildren<Renderer>())
            {
                if (b == null) b = r.bounds;
                else { var x = b.Value; x.Encapsulate(r.bounds); b = x; }
            }
            var box = b ?? new Bounds(sceneCopy.transform.position, Vector3.one * 0.1f);
            // a gun of a few shapes on its template: the template's sheet framed with it ("frame": "sheet")
            // "frame": "parts": the moving parts' shapes alone, close
            if (frameOverride != null && frameParts) box = frameOverride.Value;
            else if (frameOverride != null) { var f = frameOverride.Value; f.Encapsulate(box); box = f; }
            // "focus": [meters]: the view centered on the selected part at that size, for a small gizmo on a larger item
            if (focusSize > 0f && Selection.activeTransform != null) { sv.LookAt(Selection.activeTransform.position, sv.rotation, focusSize, false, true); return; }
            // "zoom": a factor on the view's size, smaller is closer (DocShotsGuns.cs)
            sv.LookAt(box.center, sv.rotation, Mathf.Max(0.02f, box.extents.magnitude * 1.15f * frameZoom), false, true);
        }

        // ------------------------------------------------------------------------------------------------ Build and Install
        const string BuildActionKey = "TubeKit.BuildAction", BuildActionSaved = "TubeKitTests.DocShots.BuildAction";

        /// <summary>
        /// the TubeKit window's Build and Install, as the reader presses it: the arrow's choice set to Build and Install
        /// (the editor preference it keeps, put back when DocShots ends), the Output cleared, then the window's own step.
        /// It builds the fixture into the project's TubeKitBuild\RailKit and installs it into TUBEKIT_RETUBED's
        /// recompdata\mods\BepInEx\plugins\RailKit, the test copy (the game's self-test runs never load installed mods).
        /// It refuses when a warning would ask in a dialog box (no script runs while one is open), or when the Output would
        /// show a folder of this PC (open the project through the C:\RailKit link: shots.py unity --link). With zip, the
        /// window's Make Zip instead: the zip goes to the build folder's dist, and nothing is installed
        /// </summary>
        static IEnumerator BuildInstall(EditorWindow win, Action<string> failed, bool zip = false)
        {
            string name = zip ? "Make Zip" : "Build and Install";
            string project = Ctx.ProjectFolder;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home) && project.StartsWith(home, StringComparison.OrdinalIgnoreCase))
            {
                failed($"the Output would show this PC's folder {project}: run shots.py unity --link, which opens the project as C:\\RailKit");
                yield break;
            }
            var profile = Profile();
            var pre = new IssueList();
            pre.AddRange(ProfileGui.Check(profile));
            var live = profile.items.Where(g => g != null).ToList();
            foreach (var go in live) pre.AddRange(ItemExporter.Validate(go) ?? new IssueList());
            // what the window's own step adds: a changed copy of an item in the open scene is a warning (SceneCopies)
            pre.AddRange(SceneCopies.Check(live));
            int errors = pre.CountOf(IssueLevel.Error), warnings = pre.CountOf(IssueLevel.Warning);
            if (errors + warnings > 0)
            {
                failed($"the example mod has {errors} error(s) and {warnings} warning(s), so {name} would stop or ask in a dialog box: " +
                       string.Join(" | ", pre.Select(i => i.ToString()).Take(4)));
                yield break;
            }
            if (!SessionState.GetBool(BuildActionSaved + ".Kept", false))
            {
                SessionState.SetBool(BuildActionSaved + ".Kept", true);
                SessionState.SetBool(BuildActionSaved + ".Had", EditorPrefs.HasKey(BuildActionKey));
                SessionState.SetInt(BuildActionSaved, EditorPrefs.GetInt(BuildActionKey, 0));
            }
            // the arrow's choice as the reader leaves it: 1 Build and Install, 2 Make Zip (TubeKitWindow.BuildAction)
            EditorPrefs.SetInt(BuildActionKey, zip ? 2 : 1);
            var t = win.GetType();
            var outputField = t.GetField("output", Flags);
            var jobField = t.GetField("job", Flags);
            var runStep = t.GetMethod("RunStep", Flags);
            if (outputField == null || jobField == null || runStep == null) { failed("the TubeKit window has no output, job, or RunStep as DocShots knows them"); yield break; }
            outputField.SetValue(win, "");
            var stepType = runStep.GetParameters()[0].ParameterType;
            runStep.Invoke(win, new[] { Enum.Parse(stepType, zip ? "Package" : "Install") });
            double start = EditorApplication.timeSinceStartup;
            yield return Frames(5, 0.3, win);
            while (jobField.GetValue(win) != null)
            {
                if (EditorApplication.timeSinceStartup - start > 300) { failed(name + " did not end in 5 minutes"); yield break; }
                win.Repaint();
                yield return null;
            }
            string text = (outputField.GetValue(win) as string ?? "").TrimEnd();
            var last = text.Split('\n');
            string tail = string.Join(" | ", last.Skip(Math.Max(0, last.Length - 3)));
            // Make Zip's packager ends with "<path>.zip: N files, ..." (tools\tk\package.py), Build and Install's with the folder
            bool done = zip ? text.Contains(".zip: ") : text.Contains("installed in");
            if (!done || !text.EndsWith("Done.", StringComparison.Ordinal))
                failed(name + " did not end with " + (zip ? "the zip made: " : "the mod installed: ") + tail);
            else
                Note($"  {name}: {Math.Round(EditorApplication.timeSinceStartup - start)} s, the Output ends: {tail}");
        }

        const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

        // ------------------------------------------------------------------------------------------------ the Last build line
        const string LastBuildCleared = "TubeKitTests.DocShots.LastBuildCleared", LastBuildWas = "TubeKitTests.DocShots.LastBuildWas";

        /// <summary>
        /// The fixture's Last build line, which the TubeKit window keeps in an editor preference across runs, taken off
        /// before the run's first shot, so a picture shows only the line of a build this run made (start-first-mod-build-
        /// install and every shot after it), never one of an earlier run. Put back as it was at the end of the run.
        /// </summary>
        static void ClearLastBuild()
        {
            if (SessionState.GetBool(LastBuildCleared, false)) return;
            string key = TubeKitWindow.LastBuildKey(Profile());
            bool had = EditorPrefs.HasKey(key);
            SessionState.SetString(LastBuildWas, key + "\n" + (had ? EditorPrefs.GetString(key, "") : ""));
            SessionState.SetBool(LastBuildWas + ".Had", had);
            EditorPrefs.DeleteKey(key);
            SessionState.SetBool(LastBuildCleared, true);
        }

        static void PutBackLastBuild()
        {
            if (!SessionState.GetBool(LastBuildCleared, false)) return;
            string[] was = SessionState.GetString(LastBuildWas, "").Split(new[] { '\n' }, 2);
            if (was.Length == 2 && was[0].Length > 0)
            {
                if (SessionState.GetBool(LastBuildWas + ".Had", false)) EditorPrefs.SetString(was[0], was[1]);
                else EditorPrefs.DeleteKey(was[0]);
            }
            SessionState.SetBool(LastBuildCleared, false);
        }

        static void PutBackBuildAction()
        {
            if (!SessionState.GetBool(BuildActionSaved + ".Kept", false)) return;
            if (SessionState.GetBool(BuildActionSaved + ".Had", false)) EditorPrefs.SetInt(BuildActionKey, SessionState.GetInt(BuildActionSaved, 0));
            else EditorPrefs.DeleteKey(BuildActionKey);
            SessionState.EraseBool(BuildActionSaved + ".Kept");
        }

        // ------------------------------------------------------------------------------------------------ sound replacement
        const string SoundOn = "TubeKitTests.DocShots.Sound", SoundVersionWas = "TubeKitTests.DocShots.SoundVersion",
                     SoundAddedPistol = "TubeKitTests.DocShots.SoundPistol";

        /// <summary>
        /// The profile as the page "A sound for one gun only" leaves it (a shot's "sound"), or as every other page has it
        /// (null): one replacement of the game's sound by the clip shot on own:Pistol, the Pistol in the mod, TubeKit
        /// Version 1.0.0.
        /// </summary>
        static void SoundFixture(string sound)
        {
            var p = Profile();
            bool on = !string.IsNullOrEmpty(sound), was = SessionState.GetBool(SoundOn, false);
            if (!on && !was) return;
            var pistol = ItemPrefab(p, "Pistol");
            if (on)
            {
                if (pistol == null) throw new InvalidOperationException("the fixture has no Pistol");
                string wav = Fixture + "/shot.wav";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wav);
                if (clip == null)
                {
                    File.WriteAllBytes(Path.Combine(Ctx.ProjectFolder, wav), Tone(0.25f, 220f));
                    AssetDatabase.ImportAsset(wav, ImportAssetOptions.ForceSynchronousImport);
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wav);
                }
                if (clip == null) throw new InvalidOperationException(wav + " did not import as a sound");
                if (!was)
                {
                    SessionState.SetString(SoundVersionWas, p.tubeKitVersion ?? "");
                    SessionState.SetBool(SoundAddedPistol, !p.items.Contains(pistol));
                }
                if (!p.items.Contains(pistol)) Starters.AddToProfile(p, pistol);
                p.tubeKitVersion = "1.0.0";
                var row = new TubeKitSoundReplacement { sound = sound, items = "own:Pistol" };
                row.clips.Add(clip);
                p.soundReplacements = new List<TubeKitSoundReplacement> { row };
                SessionState.SetBool(SoundOn, true);
                // Clips open, so the picture shows the clip in it (the fold is the editor's own state of the property)
                using (var so = new SerializedObject(p))
                {
                    var clips = so.FindProperty("soundReplacements").GetArrayElementAtIndex(0).FindPropertyRelative("clips");
                    if (clips != null) clips.isExpanded = true;
                }
            }
            else
            {
                p.soundReplacements = new List<TubeKitSoundReplacement>();
                if (SessionState.GetBool(SoundAddedPistol, false) && pistol != null) p.items.Remove(pistol);
                p.tubeKitVersion = SessionState.GetString(SoundVersionWas, p.tubeKitVersion);
                SessionState.SetBool(SoundOn, false);
            }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
        }

        const string CodeOn = "TubeKitTests.DocShots.Code";

        /// <summary>
        /// The profile as code-with-unity.md leaves it (a shot's "code": "own-source"): Code Own Source, Source Folder
        /// ModSource/RailKit with the page's two files in it, read from the page itself (as Batch.UnityModsInGame does),
        /// Test Suite empty. Null puts Code back to Generated and the
        /// Source Folder back to empty. The folder stays: it is outside Assets, so Unity never compiles it
        /// </summary>
        static void CodeFixture(string code)
        {
            var p = Profile();
            bool on = code == "own-source", was = SessionState.GetBool(CodeOn, false);
            if (!string.IsNullOrEmpty(code) && !on) throw new InvalidOperationException("setup.code is \"own-source\" or nothing, not " + code);
            if (!on && !was) return;
            if (on)
            {
                string folder = Path.Combine(Ctx.ProjectFolder, "ModSource", "RailKit");
                Directory.CreateDirectory(folder);
                string page = Path.Combine(RepoRoot(), "docs", "weenies", "code-with-unity.md");
                var blocks = File.Exists(page) ? PageText.CSharpBlocks(File.ReadAllText(page, Encoding.UTF8)) : new List<string>();
                if (blocks.Count != 2) throw new InvalidOperationException(page + " does not have the two files of steps 2 and 5");
                File.WriteAllText(Path.Combine(folder, "RailKit.cs"), blocks[0]);
                File.WriteAllText(Path.Combine(folder, "SelfTestRailKit.cs"), blocks[1]);
                p.code = ModCodeMode.OwnSource;
                p.sourceFolder = "ModSource/RailKit";
                p.testSuite = "";
            }
            else
            {
                p.code = ModCodeMode.Generated;
                p.sourceFolder = "";
            }
            SessionState.SetBool(CodeOn, on);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
        }

        // ------------------------------------------------------------------------------------------------ the item pages
        /// <summary>
        /// The items of the "Make an item in Unity" pages, beside the mod (not in it, so the start pages' window lists four
        /// items), each made as its page makes it:
        ///   Mug              item-prop-from-model: tests\docs\shotmod\art\Mug.obj placed in the scene and wrapped by the Prop starter
        ///   Rail Laser, Reflex Sight, Scope   the starters, untouched (item-rail-laser, item-reflex-sight, item-scope)
        ///   Foregrip         item-foregrip: the Rail Attachment starter, its Body a grip hanging along y, Kind Grip, its Grip
        ///                    copying Foregrip_KVertForegrip's first grab point
        ///   Riser            item-mount-on-item: the Rail Attachment starter and Add Mount, Length 0.04
        ///   Dovetail Riser, Dovetail Block   item-mount-type: the same riser with Mount Type own:Dovetail, and a Rail
        ///                    Attachment whose Mounts is own:Dovetail (the profile declares Dovetail only for the shots with
        ///                    "fixture": "mount-types")
        /// and the material "Item Preview" on TubeKit/Item Preview (item-materials, target "material:Item Preview").
        /// A failure is a note: the shots that need the item then fail with "Rail Kit has no item".
        /// </summary>
        static void ItemPageExtras()
        {
            string items = Fixture + "/Items/";
            foreach (var (kind, name, id) in new[]
                     {
                         (StarterKind.RailLaser, "Rail Laser", "RailLaser"), (StarterKind.ReflexSight, "Reflex Sight", "ReflexSight"),
                         (StarterKind.Scope, "Scope", "Scope"), (StarterKind.RailAttachment, "Foregrip", "Foregrip"),
                         (StarterKind.RailAttachment, "Riser", "Riser"), (StarterKind.RailAttachment, "Dovetail Riser", "DovetailRiser"),
                         (StarterKind.RailAttachment, "Dovetail Block", "DovetailBlock"),
                     })
            {
                var asset = Starters.Make(kind, items + name + ".prefab", id, name, null, false, out string why);
                if (asset == null) { Note("fixture: " + name + ": " + why); continue; }
                var item = asset.GetComponent<TubeKitItem>();
                switch (name)
                {
                    case "Foregrip":
                        Parts.Change(item, "Foregrip", it =>
                        {
                            it.mass = 0.15f;
                            it.attachment.kind = AttachmentKind.Grip;
                            it.attachment.railFrom = -0.015f;
                            it.attachment.railTo = 0.015f;
                            var body = it.transform.Find("Body");
                            body.localPosition = new Vector3(0f, 0.05f, 0f);
                            body.localScale = new Vector3(0.028f, 0.1f, 0.028f);
                            var grip = it.transform.Find("Grip");
                            grip.localPosition = new Vector3(0f, -0.01f, 0.02f);      // item-foregrip.md step 6: at the rail, turned over
                            grip.localRotation = Quaternion.Euler(340f, 0f, 180f);
                            var g = grip.GetComponent<TubeKitGrabPoint>();
                            g.copyFrom = "Foregrip_KVertForegrip";
                            g.copyPoint = "";
                            return null;
                        });
                        break;
                    case "Riser":
                    case "Dovetail Riser":
                        bool dovetail = name == "Dovetail Riser";
                        Parts.Change(item, "Add Mount", it =>
                        {
                            var mount = AttachParts.AddMount(it).GetComponent<TubeKitMount>();
                            mount.length = 0.04f;
                            if (dovetail) mount.mountType = "own:Dovetail";
                            return null;
                        });
                        break;
                    case "Dovetail Block":
                        Parts.Change(item, "Mounts", it => { it.attachment.mounts = new List<string> { "own:Dovetail" }; return null; });
                        break;
                }
            }
            try { MugFixture(items); }
            catch (Exception e) { Note("fixture: Mug: " + e.Message); }
            var preview = Shader.Find("TubeKit/Item Preview");
            if (preview == null) Note("fixture: no shader TubeKit/Item Preview");
            else
            {
                var m = new Material(preview) { name = "Item Preview" };
                m.SetColor("_BaseColor", new Color(0.55f, 0.42f, 0.3f));
                m.SetFloat("_Roughness", 0.7f);
                m.SetFloat("_Metal", 0f);
                AssetDatabase.CreateAsset(m, Fixture + "/Item Preview.mat");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>item-grab-points.md step 6: Grip's Position and Rotation on the docs mug, as the page writes them</summary>
        internal static readonly Vector3 MugGripPosition = new Vector3(-0.05f, 0f, 0f), MugGripEuler = new Vector3(270f, 90f, 0f);
        internal const string MugGripPositionPage = "`-0.05`, `0`, `0`", MugGripEulerPage = "`270`, `90`, `0`";

        /// <summary>
        /// Null when a grab point at that place of the mug item (as the Prop starter wraps the model: the root at the
        /// model's middle) lies on the outer side of the handle, which is on the mug's -x side, the side the page's turn is
        /// for. Else why not, with the handle's bounds in the item's frame
        /// </summary>
        internal static string MugGripProblem(GameObject mug, Vector3 at)
        {
            var handle = mug != null ? mug.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Handle") : null;
            if (handle == null) return "the mug has no renderer named Handle";
            var wb = handle.bounds;
            var b = new Bounds(mug.transform.InverseTransformPoint(wb.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                b.Encapsulate(mug.transform.InverseTransformPoint(wb.center + Vector3.Scale(wb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            string span = "the handle spans " + b.min.ToString("F4") + " to " + b.max.ToString("F4") + " in the item's frame";
            if (b.center.x >= 0f) return "the handle is on the mug's +x side, and the page's turn is for one on -x: " + span;
            // the outer side: within the handle's 12 mm thickness from its outermost x
            if (at.x < b.min.x - 0.001f || at.x > b.min.x + 0.012f || at.y < b.min.y || at.y > b.max.y || at.z < b.min.z || at.z > b.max.z)
                return "a grab point at " + at.ToString("F4") + " is not on the handle's outer side: " + span;
            return null;
        }

        /// <summary>item-prop-from-model: the docs' own model, a mug of two objects (Body and Handle), wrapped as the page does</summary>
        static void MugFixture(string items)
        {
            // the repository's folder from the shot list's path: through the C:\RailKit link, two up from the project is not it
            string src = Path.Combine(RepoRoot(), "tests", "docs", "shotmod", "art", "Mug.obj");
            if (!File.Exists(src)) throw new FileNotFoundException("no model at " + src);
            string models = Fixture + "/Models";
            Starters.EnsureFolder(models);
            string obj = models + "/Mug.obj";
            File.Copy(src, Path.Combine(Ctx.ProjectFolder, obj), true);
            AssetDatabase.ImportAsset(obj, ImportAssetOptions.ForceSynchronousImport);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(obj);
            if (model == null) throw new InvalidOperationException(obj + " did not import as a model");
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(model);
            placed.name = "Mug";
            GameObject mug;
            try
            {
                mug = Starters.Make(StarterKind.Prop, items + "Mug.prefab", "Mug", "Mug", placed, false, out string why);
                if (mug == null) throw new InvalidOperationException(why);
            }
            finally { if (placed != null) UnityEngine.Object.DestroyImmediate(placed); }
            // item-grab-points: Add Grab Point, Copy From LootItem_CoffeeMug, placed and turned as step 6 says. A page number
            // that misses the model's handle stops the fixture
            string problem = MugGripProblem(mug, MugGripPosition);
            if (problem != null) throw new InvalidOperationException("item-grab-points.md step 6: " + problem);
            Parts.Change(mug.GetComponent<TubeKitItem>(), "Add Grab Point", it =>
            {
                var go = Parts.AddGrabPoint(it, MugGripPosition, "LootItem_CoffeeMug", "");
                go.transform.localRotation = Quaternion.Euler(MugGripEuler);
                return go;
            });
        }

        const string StateOn = "TubeKitTests.DocShots.State", StateTarget = "TubeKitTests.DocShots.StateTarget",
                     StateVersionWas = "TubeKitTests.DocShots.StateVersion", StateKept = "TubeKitTests.DocShots.StateKept";

        /// <summary>
        /// A shot's "fixture", set before it and taken off before the next shot (null: none):
        ///   "broken"       the target item has no ID (item-checks: the Crate, its Problems line and its fix)
        ///   "mount-types"  the profile declares the mount type Dovetail (ID Dovetail, Name Dovetail, Template 1913Rail), the
        ///                  Dovetail Riser and Dovetail Block are in the mod, TubeKit Version 1.0.0 (item-mount-type)
        ///   "vendo"        the target item's VendO group as item-vendo-entry leaves it: Folders game:ToolsAndToys, Related Box,
        ///                  Description "A wooden crate to carry and throw."
        ///   "hub"          the target item is sold in the Hub and the Facility: 60 Meat, 15 Mustard, 70 Metal, Unlock Level 2,
        ///                  Chip Levels Offices and Warehouses, Chip Chance 0.25, TubeKit Version 1.0.0 or newer (item-hub-facility)
        /// The target's group is put back as it was after the shot.
        /// </summary>
        static void ItemFixture(string state, string target)
        {
            var p = Profile();
            string was = SessionState.GetString(StateOn, "");
            state = state ?? "";
            if (was.Length > 0)
            {
                switch (was)
                {
                    case "broken":
                    {
                        var g = AssetDatabase.LoadAssetAtPath<GameObject>(SessionState.GetString(StateTarget, ""));
                        var item = g != null ? g.GetComponent<TubeKitItem>() : null;
                        if (item != null) { item.id = SessionState.GetString(StateKept, ""); EditorUtility.SetDirty(item); AssetDatabase.SaveAssetIfDirty(item); }
                        break;
                    }
                    case "in-mod":
                    {
                        var g = AssetDatabase.LoadAssetAtPath<GameObject>(SessionState.GetString(StateTarget, ""));
                        if (g != null) p.items.Remove(g);
                        break;
                    }
                    case "mount-types":
                        p.mountTypes = new List<TubeKitMountType>();
                        p.items.Remove(ItemPrefab(p, "DovetailRiser"));
                        p.items.Remove(ItemPrefab(p, "DovetailBlock"));
                        break;
                    case "hub":
                    case "vendo":
                    {
                        var it = Target(SessionState.GetString(StateTarget, "")) as GameObject;
                        var item = it != null ? it.GetComponent<TubeKitItem>() : null;
                        if (item != null)
                        {
                            // the group as it was before the shot
                            if (was == "hub") JsonUtility.FromJsonOverwrite(SessionState.GetString(StateKept, "{}"), item.hub);
                            else JsonUtility.FromJsonOverwrite(SessionState.GetString(StateKept, "{}"), item.vendo);
                            EditorUtility.SetDirty(item);
                            AssetDatabase.SaveAssetIfDirty(item);
                        }
                        break;
                    }
                }
                p.tubeKitVersion = SessionState.GetString(StateVersionWas, p.tubeKitVersion);
                SessionState.SetString(StateOn, "");
            }
            if (state.Length > 0)
            {
                SessionState.SetString(StateVersionWas, p.tubeKitVersion ?? "");
                switch (state)
                {
                    case "broken":
                    {
                        var go = Target(target) as GameObject;
                        var item = go != null ? go.GetComponent<TubeKitItem>() : null;
                        if (item == null) throw new InvalidOperationException("\"fixture\": \"broken\" needs an item target, not " + target);
                        SessionState.SetString(StateKept, item.id ?? "");
                        SessionState.SetString(StateTarget, AssetDatabase.GetAssetPath(go));
                        item.id = "";
                        EditorUtility.SetDirty(item);
                        AssetDatabase.SaveAssetIfDirty(item);
                        break;
                    }
                    case "mount-types":
                        p.mountTypes = new List<TubeKitMountType> { new TubeKitMountType { id = "Dovetail", displayName = "Dovetail", template = "1913Rail", contentId = "" } };
                        foreach (var id in new[] { "DovetailRiser", "DovetailBlock" })
                        {
                            var g = ItemPrefab(p, id);
                            if (g == null) throw new InvalidOperationException("the fixture has no " + id);
                            Starters.AddToProfile(p, g);
                        }
                        p.tubeKitVersion = "1.0.0";
                        break;
                    case "in-mod":
                    {
                        // an item beside the mod listed by the profile for this shot, so its inspector shows the content ID a
                        // reader's item has (item-prop-from-model), not "No profile lists the item"
                        var go = Target(target) as GameObject;
                        if (go == null || go.GetComponent<TubeKitItem>() == null) throw new InvalidOperationException("\"fixture\": \"in-mod\" needs an item target, not " + target);
                        var root = go.transform.root.gameObject;
                        if (p.items.Contains(root)) throw new InvalidOperationException(root.name + " is in the mod already");
                        SessionState.SetString(StateTarget, AssetDatabase.GetAssetPath(root));
                        p.items.Add(root);
                        break;
                    }
                    case "vendo":
                    {
                        var go = Target(target) as GameObject;
                        var item = go != null ? go.GetComponent<TubeKitItem>() : null;
                        if (item == null) throw new InvalidOperationException("\"fixture\": \"vendo\" needs an item target, not " + target);
                        SessionState.SetString(StateKept, JsonUtility.ToJson(item.vendo));
                        item.vendo.folders = new List<string> { "game:ToolsAndToys" };
                        item.vendo.related = new List<string> { "Box" };
                        item.vendo.description = "A wooden crate to carry and throw.";
                        EditorUtility.SetDirty(item);
                        AssetDatabase.SaveAssetIfDirty(item);
                        SessionState.SetString(StateTarget, target);
                        break;
                    }
                    case "hub":
                    {
                        var go = Target(target) as GameObject;
                        var item = go != null ? go.GetComponent<TubeKitItem>() : null;
                        if (item == null) throw new InvalidOperationException("\"fixture\": \"hub\" needs an item target, not " + target);
                        SessionState.SetString(StateKept, JsonUtility.ToJson(item.hub));
                        item.hub = new HubSettings
                        {
                            inHubAndFacility = true,
                            meat = new OptionalInt(60), mustard = new OptionalInt(15), metal = new OptionalInt(70),
                            unlockByLevel = true, unlockLevel = 2,
                            chipLevels = ChipLevel.Offices | ChipLevel.Warehouses, chipChance = 0.25f,
                        };
                        EditorUtility.SetDirty(item);
                        AssetDatabase.SaveAssetIfDirty(item);
                        if (ItemExporter.OlderThan(p.tubeKitVersion, ItemExporter.FormatFiveVersion)) p.tubeKitVersion = ItemExporter.FormatFiveVersion;
                        SessionState.SetString(StateTarget, target);
                        break;
                    }
                    default:
                        throw new InvalidOperationException("setup.fixture is broken, in-mod, mount-types, vendo, or hub, not " + state);
                }
                SessionState.SetString(StateOn, state);
            }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
            // the checks' cache of each item, cleared now: its change events come a frame later, and a window opened at once
            // showed the emptied ID with a green mark and no Problems (start-tubekit-window-overview, trial 7)
            ExportCache.Bump();
        }

        /// <summary>a WAV file of one fading tone: 16 bit, mono, 44.1 kHz</summary>
        static byte[] Tone(float seconds, float hertz)
        {
            const int rate = 44100;
            int n = (int)(seconds * rate);
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
                for (int i = 0; i < n; i++)
                {
                    double fade = 1.0 - (double)i / n;
                    w.Write((short)(Math.Sin(2 * Math.PI * hertz * i / rate) * fade * 0.5 * short.MaxValue));
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>the window's tallest scroll view at its end. False when it has none</summary>
        static bool ScrollToEnd(EditorWindow win, float back = 0f)
        {
            UnityEngine.UIElements.ScrollView best = null;
            foreach (var sv in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.ScrollView>(win.rootVisualElement).ToList())
                if (best == null || sv.layout.height > best.layout.height) best = sv;
            if (best == null) return false;
            best.scrollOffset = new Vector2(0f, Mathf.Max(0f, best.verticalScroller.highValue - back));
            win.Repaint();
            return true;
        }

        // ------------------------------------------------------------------------------------------------ inspector folds
        static readonly string[] ItemGroups = { "Identity", "Physics", "Grab", "Sounds", "Attachment", "VendO", "Hub and Facility" };

        /// <summary>the TubeKit Item inspector's groups (session-only state of the editor): all open, then the shot's "fold" closed</summary>
        static void Folds(JValue setup)
        {
            var fold = new HashSet<string>(Strings(setup, "fold"));
            foreach (var g in ItemGroups) SessionState.SetBool("TubeKit.Item.Fold." + g, !fold.Contains(g));
        }

        /// <summary>the shot's "collapse": components of the target's object shown folded to their header</summary>
        static void Collapse(JValue setup, UnityEngine.Object target)
        {
            var go = target as GameObject ?? (target as Component)?.gameObject;
            if (go == null) return;
            var names = new HashSet<string>(Strings(setup, "collapse"));
            foreach (var c in go.GetComponents<Component>())
                if (c != null) UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(c, !names.Contains(c.GetType().Name));
        }

        static List<string> Strings(JValue o, string key)
        {
            var v = o != null ? o.Get(key) : null;
            var r = new List<string>();
            if (v != null && v.Items != null) foreach (var x in v.Items) if (x != null && x.Kind == JKind.String) r.Add(x.String);
            return r;
        }

        static string OutDir()
        {
            var v = Cli.Get("-docOut");
            return string.IsNullOrEmpty(v) ? Path.Combine(Ctx.ProjectFolder, "DocShotsOut") : Path.GetFullPath(v);
        }

        static void Save(string id, byte[] bgra, PxRect rect, Rect position, EditorWindow win, Calibration cal)
        {
            var px = new Color32[rect.W * rect.H];
            for (int y = 0; y < rect.H; y++)
            {
                int src = y * rect.W * 4, dst = (rect.H - 1 - y) * rect.W;       // a texture's rows go bottom-up
                for (int x = 0; x < rect.W; x++, src += 4)
                    px[dst + x] = new Color32(bgra[src + 2], bgra[src + 1], bgra[src], 255);
            }
            var tex = new Texture2D(rect.W, rect.H, TextureFormat.RGB24, false);
            try
            {
                tex.SetPixels32(px);
                tex.Apply(false);
                string dir = OutDir();
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, id + ".png"), tex.EncodeToPNG());
                var ci = CultureInfo.InvariantCulture;
                string side = "{\n  \"id\": \"" + id + "\",\n  \"pixelsPerPoint\": " + cal.PixelsPerPoint.ToString("0.####", ci) +
                              ",\n  \"unityPixelsPerPoint\": " + cal.UnityPixelsPerPoint.ToString("0.####", ci) +
                              ",\n  \"scalePercent\": " + Math.Round(cal.PixelsPerPoint * 100).ToString(ci) +
                              ",\n  \"screenRect\": [" + rect.X + ", " + rect.Y + ", " + rect.W + ", " + rect.H + "]" +
                              ",\n  \"position\": [" + string.Join(", ", new[] { position.x, position.y, position.width, position.height }.Select(f => f.ToString(ci))) +
                              "],\n  \"windowType\": \"" + win.GetType().Name + "\",\n  \"targets\": {}\n}\n";
                File.WriteAllText(Path.Combine(dir, id + ".json"), side, new UTF8Encoding(false));
                Note(string.Format(ci, "{0}: taken, {1} x {2} pixels at {3}, {4:0} x {5:0} GUI points ({6})", id, rect.W, rect.H, rect,
                                   rect.W / cal.PixelsPerPoint, rect.H / cal.PixelsPerPoint, win.GetType().Name));
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Active, false);
            if (shotScene != null) { try { shotScene.Close(); } catch (Exception) { } shotScene = null; }
            foreach (var m in Resources.FindObjectsOfTypeAll<DocShotsMarker>()) try { m.Close(); } catch (Exception) { }
            if (sceneCopy != null) { UnityEngine.Object.DestroyImmediate(sceneCopy); sceneCopy = null; }
            PutBackBuildAction();
            try { PutBackIcons(); } catch (Exception) { }
            try { PutBackLastBuild(); } catch (Exception) { }
            try { PutBackGuns(); } catch (Exception) { }
            try { PutBackFeatures(); } catch (Exception) { }
            // every fixture state of the last shot taken off too, so the fixture ends as the pages start it
            try { ItemFixture(null, null); } catch (Exception e) { Note("the item fixture could not be put back: " + e.Message); }
            try { SoundFixture(null); } catch (Exception e) { Note("the sound fixture could not be put back: " + e.Message); }
            try { CodeFixture(null); } catch (Exception e) { Note("the code fixture could not be put back: " + e.Message); }
            try { LevelFixture(null); } catch (Exception e) { Note("the docs level could not be put away: " + e.Message); }
            Debug.Log("[DocShots]\n" + SessionState.GetString(Notes, ""));
            SessionState.SetInt(FailedCount, 0);
            try { AssetDatabase.SaveAssets(); } catch (Exception) { }
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------------------------------------ the fixture
        /// <summary>
        /// The docs' example mod as a reader's project has it: Rail Kit by yourname with Set Up Project's three samples
        /// (Box, Rail Cover, Rail Light: the same names, IDs, and description), the first mod's Crate, and the gun pages'
        /// Pistol, Magazine, and Round, each from TubeKit's own starters. tests\docs\shotmod has the same items for the
        /// game's pictures. Made once.
        /// </summary>
        internal static TubeKitModProfile Profile()
        {
            string path = Fixture + "/Rail Kit.asset";
            var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(path);
            if (p != null) return p;
            Starters.EnsureFolder(Fixture + "/Items");
            // as Set Up Project makes it for a project named Rail Kit (Setup.Sample): its fields, then its three items
            p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.guid = "yourname.railkit";
            p.modName = "Rail Kit";
            p.version = "1.0.0";
            p.author = "yourname";
            p.description = "A box, a rail cover, and a rail light.";
            AssetDatabase.CreateAsset(p, path);
            var made = new[]
            {
                (StarterKind.Prop, "Box", "Box", true), (StarterKind.RailAttachment, "Rail Cover", "RailCover", true),
                (StarterKind.RailLight, "Rail Light", "RailLight", true),
                // the first mod's crate, added as the reader adds it (GameObject > TubeKit > Prop, then ID and name)
                (StarterKind.Prop, "Crate", "Crate", true),
                // the gun pages' items: made beside the mod, not in it, so the start pages' window lists four items
                (StarterKind.Pistol, "Pistol", "Pistol", false), (StarterKind.Magazine, "Magazine", "Magazine", false),
                (StarterKind.Round, "Round", "Round", false),
                // the glove page's gloves, beside the mod too (item-glove-skin.md)
                (StarterKind.Gloves, "Gloves", "Gloves", false),
            };
            foreach (var (kind, name, id, inMod) in made)
            {
                var asset = Starters.Make(kind, Fixture + "/Items/" + name + ".prefab", id, name, null, false, out string why);
                if (asset == null) { Note("fixture: " + id + ": " + why); continue; }
                if (inMod) Starters.AddToProfile(p, asset);
            }
            // the rifle and the guns of the five other kinds, beside the mod too (DocShotsGuns.cs)
            GunFixtures(p);
            // the skin, the game part's prop, and the threaded pistol of the 1.2.0 pages, beside the mod too (DocShotsFeatures.cs)
            FeatureFixtures();
            ItemPageExtras();
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            Note($"fixture: Rail Kit with {p.items.Count} items, TubeKit Version {p.tubeKitVersion}, and the gun pages' Pistol, Magazine, and Round beside it");
            return p;
        }

        /// <summary>the fixture's item prefab of an ID: one of the mod's, else one beside it</summary>
        static GameObject ItemPrefab(TubeKitModProfile p, string id)
        {
            foreach (var g in p.items)
            {
                var it = g != null ? g.GetComponent<TubeKitItem>() : null;
                if (it != null && it.id == id) return g;
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Fixture + "/Items" }))
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var it = g != null ? g.GetComponent<TubeKitItem>() : null;
                if (it != null && it.id == id) return g;
            }
            // by its prefab's name: a shot whose fixture empties the item's ID ("fixture": "broken") still finds it
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Fixture + "/Items" }))
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (g != null && g.name == id && g.GetComponent<TubeKitItem>() != null) return g;
            }
            return null;
        }

        /// <summary>"profile", "item:ID", "item:ID/child/path[:Type]", "skin:ID", or "material:&lt;name&gt;" (a material of the fixture's folder) -> the object</summary>
        static UnityEngine.Object Target(string spec)
        {
            var p = Profile();
            if (string.IsNullOrEmpty(spec) || spec == "profile") return p;
            if (spec.StartsWith("material:", StringComparison.Ordinal))
            {
                string mat = Fixture + "/" + spec.Substring(9) + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(mat);
                if (m == null) throw new ArgumentException("Rail Kit has no material " + mat);
                return m;
            }
            if (spec.StartsWith("level:", StringComparison.Ordinal)) return LevelTarget(spec);
            if (spec.StartsWith("skin:", StringComparison.Ordinal)) return SkinTarget(spec);
            if (!spec.StartsWith("item:", StringComparison.Ordinal)) throw new ArgumentException("unknown target " + spec);
            string rest = spec.Substring(5), type = null;
            int colon = rest.IndexOf(':');
            if (colon >= 0) { type = rest.Substring(colon + 1); rest = rest.Substring(0, colon); }
            int slash = rest.IndexOf('/');
            string id = slash < 0 ? rest : rest.Substring(0, slash);
            GameObject item = ItemPrefab(p, id);
            if (item == null) throw new ArgumentException("Rail Kit has no item " + id);
            var go = item;
            if (slash >= 0)
            {
                var t = item.transform.Find(rest.Substring(slash + 1));
                if (t == null) throw new ArgumentException(id + " has no child " + rest.Substring(slash + 1));
                go = t.gameObject;
            }
            if (type == null) return go;
            foreach (var c in go.GetComponents<Component>())
                if (c != null && c.GetType().Name == type) return c;
            throw new ArgumentException(go.name + " has no " + type);
        }

        // ------------------------------------------------------------------------------------------------ opening
        static string Str(JValue o, string key, string fallback = null)
        {
            var v = o != null ? o.Get(key) : null;
            return v != null && v.Kind == JKind.String ? v.String : fallback;
        }

        /// <summary>the shot's "scrollBack": points short of the inspector's end, or 0</summary>
        static float ScrollBack(JValue o)
        {
            var v = o != null ? o.Get("scrollBack") : null;
            return v != null && v.Kind == JKind.Number && v.Number > 0 ? (float)v.Number : 0f;
        }

        static float[] Nums(JValue o, string key)
        {
            var v = o != null ? o.Get(key) : null;
            if (v == null || v.Items == null) return null;
            var r = new float[v.Items.Count];
            for (int i = 0; i < r.Length; i++) r[i] = (float)v.Items[i].Number;
            return r;
        }

        /// <summary>opens the shot's window, not placed yet -> the window, whether it is a utility window (its size is its own), and the content size asked in GUI points</summary>
        static EditorWindow Open(Shot shot, out bool isUtility, out float[] size)
        {
            var s = shot.Setup;
            string open = Str(s, "open", "");
            var target = Target(Str(s, "target", "profile"));
            isUtility = false;
            switch (open)
            {
                case "tubekit-window":
                    size = Size(s, 760f, 840f);
                    Selection.activeObject = target;
                    CloseAll(typeof(TubeKitWindow));
                    var tw = TubeKitWindow.Open(target as TubeKitModProfile ?? Profile());
                    // "fields": false shows the window with its Mod group folded, so Items, Problems, and the rest fit
                    var fv = s != null ? s.Get("fields") : null;
                    var ff = typeof(TubeKitWindow).GetField("fieldsOpen", Flags);
                    if (ff != null) ff.SetValue(tw, !(fv != null && fv.Kind == JKind.Bool && !fv.Bool));
                    // "import": a first-game mod of the repository imported first, as the reader does (DocShotsHands.cs)
                    string import = Str(s, "import");
                    if (!string.IsNullOrEmpty(import)) ImportFirstGameMod(import, tw);
                    tw.Repaint();
                    return tw;
                case "properties":
                    size = Size(s, 520f, 840f);
                    Folds(s);
                    Collapse(s, target);
                    // "copy": the component of a copy in the scene, with the hand setups on it (DocShotsHands.cs)
                    return Properties(HandTarget(s, target));
                case "picture-window":
                    size = Size(s, 760f, 620f);
                    var go = target as GameObject ?? (target as Component)?.gameObject;
                    Selection.activeObject = go;
                    CloseAll(typeof(PictureWindow));
                    return PictureWindow.Open(go);
                case "import-h3vr":
                    size = null;
                    isUtility = true;
                    foreach (var t in typeof(TubeKitWindow).Assembly.GetTypes())
                    {
                        if (t.Name != "H3vrImportDialog") continue;
                        CloseAll(t);
                        var m = t.GetMethod("Open", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public |
                                                    System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                        if (m == null) throw new MissingMethodException("H3vrImportDialog has no Open()");
                        m.Invoke(null, null);        // ShowUtility at a fixed size: never Show() it again, which would make it a normal window
                        EditorWindow w = null;
                        foreach (var o in Resources.FindObjectsOfTypeAll(t)) w = o as EditorWindow;
                        if (w != null) { w.Focus(); w.Repaint(); }
                        return w;
                    }
                    throw new MissingMemberException("TubeKit for Unity has no H3vrImportDialog");
                case "spawn-search":
                    size = Size(s, 420f, 320f);
                    return SpawnSearch(s, target);
                case "animation":
                    size = Size(s, 800f, 360f);
                    return AnimationOn(target);
                case "scene":
                    size = Size(s, 800f, 520f);
                    if (Str(s, "target", "").StartsWith("level:", StringComparison.Ordinal)) return SceneOnLevel(target, Nums(s, "view"), Nums(s, "levelFrame"));
                    return Scene(target, Nums(s, "view"), Str(s, "select"), s);
                default:
                    // windows the level features' shots open (DocShotsLighting.cs)
                    var own = OpenOfFeature(open, s, out size);
                    if (own != null) return own;
                    throw new ArgumentException("unknown open '" + open + "'");
            }
        }

        static float[] Size(JValue s, float w, float h) => Nums(s, "size") ?? new[] { w, h };

        /// <summary>closes every open window of a type, so the next one opens floating, not docked</summary>
        static void CloseAll(Type t)
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(t))
                if (o is EditorWindow w) try { w.Close(); } catch (Exception) { }
        }

        static EditorWindow Properties(UnityEngine.Object target)
        {
            Selection.activeObject = target;
            Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.PropertyEditor");
            var before = new HashSet<UnityEngine.Object>(Resources.FindObjectsOfTypeAll(type));
            EditorUtility.OpenPropertyEditor(target);
            foreach (var o in Resources.FindObjectsOfTypeAll(type))
                if (!before.Contains(o) && o.GetType() == type) return (EditorWindow)o;
            return null;
        }

        static EditorWindow Scene(UnityEngine.Object target, float[] view, string select, JValue setup = null)
        {
            var go = target as GameObject ?? (target as Component)?.gameObject;
            var item = go != null ? go.GetComponentInParent<TubeKitItem>(true) : null;
            if (item == null) throw new ArgumentException("a scene shot needs an item target");
            var prefab = item.transform.root.gameObject;
            if (sceneCopy != null) UnityEngine.Object.DestroyImmediate(sceneCopy);
            sceneCopy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            sceneCopy.transform.position = Vector3.zero;
            sceneCopy.transform.rotation = Quaternion.identity;
            GunScene(setup, sceneCopy);
            FeatureScene(setup, sceneCopy);
            Selection.activeGameObject = sceneCopy;
            if (!string.IsNullOrEmpty(select) && select.Contains("/"))
            {
                var t = sceneCopy.transform.Find(select.Substring(select.IndexOf('/') + 1).Split(':')[0]);
                if (t != null) Selection.activeGameObject = t.gameObject;
            }
            // a Scene view of its own, floating at a fixed size: the editor's docked one has the layout's size
            if (shotScene != null) { try { shotScene.Close(); } catch (Exception) { } }
            var sv = ScriptableObject.CreateInstance<SceneView>();
            sv.titleContent = new GUIContent("Scene");
            sv.Show();
            shotScene = sv;
            sv.drawGizmos = true;
            FeatureView(setup, sv);
            // Unity's own light from the view, so a part's color shows (the scene has no light of its own)
            sv.sceneLighting = false;
            try
            {
                var oc = typeof(EditorWindow).GetProperty("overlayCanvas", Flags)?.GetValue(sv);
                oc?.GetType().GetProperty("overlaysEnabled", Flags)?.SetValue(oc, false);
            }
            catch (Exception) { }
            var b = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            foreach (var r in sceneCopy.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            sv.rotation = Quaternion.Euler(view != null ? view[0] : 18f, view != null && view.Length > 1 ? view[1] : -35f, 0f);
            sv.Frame(b, true);
            return sv;
        }

    }
}
