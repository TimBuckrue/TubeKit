// The game's part of the course feature that lives longer than a level: the mods' courses, their listing in the course
// picker of the game's Dynamic Shooting scene, the start that builds a course's stage, the end that keeps the run on
// TubeKit's local board (CourseBoard.Game.cs), and the board on the game's own score panel. CourseFeature.Game.cs is
// what a course's build does on its stage. docs\COURSES.md is the design note.
//
// The game's courses never change. Every mod course is one runtime ChallengeDefinition (term "TubeKit/<mod guid>/<id>",
// a bay type of its own from 100 on), made when the Dynamic Shooting scene needs it and destroyed with the scene. The
// picker gets a runtime copy of the scene's pack asset with one pack per mod and pack name appended. The game's asset
// is never written. A course's stage stands above the hall (StageOrigin) from its first start until another mod course
// starts or the scene ends: the shell is a copy of the game's smallest course, emptied, so the game's own runner runs
// the course: the start panel, the kit, the timer, the hits, the stop buttons, the card, and Return To Menu.
//
// The end of a mod course shows the game's card, keeps the run on TubeKit's board, and leaves out everything else the
// game does at the end of its own courses: its save, its online leaderboard, its XP, its toast, and its work order.
//
// Game side (v200599): Challenge_Manager (StartChallenge, CompleteChallenge, GetChallengeScore, LoadDefinitions, bays,
// CurrentChallengeDefinition, _ipsecMode, scoreCard, playerStartPoint, challengeSceneRunner, private
// TeleportAfterScoreCardDismissal), ChallengeDefinition, ChallengeBay, Footlong.PracticalShootingChallenge (its private
// tallies, read at the end), Footlong.Challenge.ChallengePackSO, and Footlong.Challenge.ChallengeSelection's
// ChallengePackSelectionPanel.Initialize, ChallengePackButton.Refresh, ChallengeSelectionPanel.Pack,
// ChallengeSelectionButton.SetChallenge, ChallengePanel.SetChallenge, ChallengeScorePanel.RefreshScores, and
// ChallengeLeaderboardEntry. Each patch is guarded: a mod course is never the game's problem.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Challenge;
using Footlong.Challenge.ChallengeSelection;
using Footlong.Content;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    /// <summary>one mod course, as its package defined it</summary>
    internal sealed class CourseEntry
    {
        internal LvlLevel Level;
        internal LevelDefinition Def;
        internal CoursePart Part;
        internal int Index;
        LevelEntry entry;
        string layout;
        internal Sprite Picture, Cover;
        internal bool PictureRead, CoverRead;

        /// <summary>the level's record in the levels system, found once it was added</summary>
        internal LevelEntry Entry
        {
            get
            {
                if (entry != null) return entry;
                foreach (var e in LevelSystem.All()) if (e.Handle.Definition == Def) { entry = e; break; }
                return entry;
            }
        }

        internal TubeMod Mod => Entry != null ? Entry.Mod : null;
        internal string Name => Def.Name ?? Def.Id;
        internal string Description => Def.Description ?? "";
        /// <summary>the board's key: the mod's GUID and the level's ID</summary>
        internal string Key => (Mod != null ? Mod.Guid : "?") + "/" + Def.Id;
        /// <summary>the game's term of the course: TubeKit/guid/id</summary>
        internal string Term => CourseSystem.TermPrefix + Key;
        internal string PackName => Part.Pack ?? (Mod != null ? Mod.Name : "Mod courses");
        internal string Layout => layout ?? (layout = Part.Layout ?? CourseLayout.Hash(Level, Def.PackageItems));
        internal int Bay => CourseSystem.FirstBay + Index;

        /// <summary>true when the course can be listed: its level is valid and its mod is on</summary>
        internal bool Usable => Entry != null && Entry.Invalid == null && Entry.Mod.Status.State != FeatureState.Off;
    }

    internal static partial class CourseSystem
    {
        internal const string TermPrefix = "TubeKit/", PackTermPrefix = "TubeKit/pack/";
        /// <summary>the bay type of the first mod course: the game's run from 0 to 14</summary>
        internal const int FirstBay = 100;
        /// <summary>where a course's stage stands in the Dynamic Shooting scene: above the hall's roof, clear of every bay</summary>
        internal static readonly Vector3 StageOrigin = new Vector3(0f, 150f, 40f);

        static readonly List<CourseEntry> courses = new List<CourseEntry>();
        static bool booted;
        static Harmony harmony;

        /// <summary>why mod courses are off on this game build, or null</summary>
        internal static string Unavailable;

        /// <summary>the state of the Dynamic Shooting scene loaded now, or null</summary>
        internal static CourseScene Scene;

        /// <summary>the courses, in the order they were added</summary>
        internal static CourseEntry[] All()
        {
            lock (courses) return courses.ToArray();
        }

        /// <summary>a course level was read (CourseFeature.Define): keep it, and start the system the first time</summary>
        internal static void Register(LvlLevel l, LevelDefinition def)
        {
            lock (courses)
            {
                foreach (var c in courses) if (c.Def == def) return;
                courses.Add(new CourseEntry { Level = l, Def = def, Part = CourseFeature.Of(l), Index = courses.Count });
            }
            if (TubeGame.IsMainThread) Boot();
            else Host.Post(Boot);
        }

        // ------------------------------------------------------------------------------------------------ boot

        static void Boot()
        {
            if (booted) return;
            booted = true;
            try { Unavailable = CourseGame.Probe(); }
            catch (Exception e) { Unavailable = "the game's courses are not as TubeKit knows them (" + e.GetType().Name + ": " + e.Message + ")"; }
            if (Unavailable == null)
            {
                harmony = new Harmony(TubeKitInfo.Guid + "/courses");
                try { CourseGame.Patch(harmony); }
                catch (Exception e)
                {
                    Unavailable = "the game's course picker could not be changed (" + e.GetType().Name + ": " + e.Message + ")";
                    try { harmony.UnpatchSelf(); } catch (Exception) { }
                }
            }
            if (Unavailable != null)
            {
                KitLog.Warning("Mod courses are off: " + Unavailable.TrimEnd('.') + ". The game's own courses are not changed.");
                return;
            }
            Lifecycle.SceneLoaded += info => NewScene(info.Scene);
            Lifecycle.SceneLeaving += _ => LeaveScene();
            KitLog.Detail("courses: the course picker of Dynamic Shooting lists mod courses");
        }

        /// <summary>a scene loaded: the state of the scene before goes, unless it was already made for this one (the picker can ask first)</summary>
        static void NewScene(Scene loaded)
        {
            var old = Scene;
            if (old != null && old.UnityScene == loaded && !old.Leaving) return;
            Scene = null;
            old?.Destroy();
        }

        static void LeaveScene()
        {
            var s = Scene;
            if (s == null) return;
            s.Leaving = true;
            // the stage goes with the scene, as any level does (LevelSystem's leave runs its Leaving)
            if (s.Run != null) s.Run.SceneEnds();
        }

        /// <summary>the state of the Dynamic Shooting scene loaded now, made once per load. Null in another scene or when courses are off</summary>
        internal static CourseScene Current(bool make)
        {
            if (Unavailable != null) return null;
            var s = Scene;
            if (s != null && s.Valid) return s;
            if (!make) return null;
            if (!CourseGame.InCourseScene()) return null;
            Scene = s = new CourseScene();
            s.Start();
            return s;
        }

        /// <summary>the mod course of a ChallengeDefinition, or null for the game's own</summary>
        internal static CourseEntry Of(Object def)
        {
            var s = Scene;
            if (def == null || s == null) return null;
            return s.Course(def);
        }

        // ------------------------------------------------------------------------------------------------ the start

        /// <summary>
        /// The game starts the current course (Challenge_Manager.StartChallenge). True: the game goes on. A mod course
        /// whose stage is not built yet is built first, while the view is black, and started again when it stands
        /// </summary>
        internal static bool BeforeStart(Object def)
        {
            var c = Of(def);
            if (c == null) return true;
            var s = Scene;
            var run = s.Run;
            if (run != null && run.Course == c)
            {
                if (run.Ready) { run.Starts++; return true; }
                if (run.Building) return false;
            }
            if (run != null)
            {
                run.TearDown("another mod course starts");
                s.Run = null;
            }
            s.Run = CourseRun.Begin(s, c);
            return false;
        }

        // ------------------------------------------------------------------------------------------------ the board

        /// <summary>the best score of a mod course on the board, for the picker's button, or null for the game's own course</summary>
        internal static int? BestScore(Object def, int mode)
        {
            var c = Of(def);
            if (c == null) return null;
            return CourseBoard.Best(c.Key, c.Layout, mode);
        }
    }

    /// <summary>
    /// The Dynamic Shooting scene as courses see it: the game's templates found in it, the runtime definitions and pack
    /// asset copies made for it, and the stage standing now. One per load of the scene, destroyed with it
    /// </summary>
    internal sealed class CourseScene
    {
        internal CourseTemplates Templates;
        /// <summary>why mod courses are off in this load of the scene (a template is missing), or null</summary>
        internal string Off;
        internal CourseRun Run;
        internal bool Leaving;
        internal readonly Scene UnityScene = SceneManager.GetActiveScene();
        readonly Dictionary<Object, CourseEntry> byDef = new Dictionary<Object, CourseEntry>();
        readonly Dictionary<CourseEntry, Object> defs = new Dictionary<CourseEntry, Object>();
        readonly Dictionary<Object, Object> packCopies = new Dictionary<Object, Object>();
        readonly List<Object> made = new List<Object>();
        /// <summary>a pack's term, its name</summary>
        internal readonly Dictionary<string, string> PackNames = new Dictionary<string, string>(StringComparer.Ordinal);

        internal bool Valid => UnityScene.IsValid() && UnityScene.isLoaded && !Leaving;

        internal void Start()
        {
            try { Templates = CourseGame.FindTemplates(out Off); }
            catch (Exception e) { Off = "the game's courses could not be read (" + e.GetType().Name + ": " + e.Message + ")"; }
            if (Off != null)
                KitLog.WarningOnce("tubekit-courses-off:" + Off, "Mod courses are off: " + Off.TrimEnd('.') + ". A game update may have changed the Dynamic Shooting scene. The game's own courses are not changed.");
            else KitLog.Detail($"courses: the game's templates found in {UnityScene.name}");
        }

        /// <summary>the usable mod courses, each with its runtime definition, made once in this load of the scene</summary>
        internal List<KeyValuePair<CourseEntry, Object>> Definitions()
        {
            var list = new List<KeyValuePair<CourseEntry, Object>>();
            if (Off != null) return list;
            foreach (var c in CourseSystem.All())
            {
                if (!c.Usable) continue;
                if (!defs.TryGetValue(c, out var d))
                {
                    try { d = CourseGame.MakeDefinition(c); }
                    catch (Exception e)
                    {
                        c.Mod?.Log.Warning($"The course {c.Name} is not in the course picker: {e.GetType().Name}: {e.Message}");
                        d = null;
                    }
                    defs[c] = d;
                    if (d != null)
                    {
                        byDef[d] = c;
                        made.Add(d);
                    }
                }
                if (d != null) list.Add(new KeyValuePair<CourseEntry, Object>(c, d));
            }
            return list;
        }

        internal CourseEntry Course(Object def) => def != null && byDef.TryGetValue(def, out var c) ? c : null;

        internal Object DefinitionOf(CourseEntry c) => defs.TryGetValue(c, out var d) ? d : null;

        /// <summary>the picker's pack asset with the mods' packs appended, a copy made once per asset. The original when there is nothing to add</summary>
        internal Object PacksFor(Object original)
        {
            if (original == null || Off != null) return original;
            if (packCopies.ContainsValue(original)) return original;
            if (packCopies.TryGetValue(original, out var copy)) return copy;
            var list = Definitions();
            if (list.Count == 0) return original;
            copy = CourseGame.CopyPacks(original, list, this);
            if (copy == null) return original;
            packCopies[original] = copy;
            made.Add(copy);
            return copy;
        }

        internal void Destroy()
        {
            foreach (var o in made)
                try { if (o != null) Object.Destroy(o); } catch (Exception) { }
            made.Clear();
            byDef.Clear();
            defs.Clear();
            packCopies.Clear();
        }
    }

    /// <summary>
    /// One mod course's stage in the Dynamic Shooting scene: its level built with LevelBuilder.BeginAt, its shell, and
    /// the runs on it. It stands from its first start until another mod course starts or the scene ends
    /// </summary>
    internal sealed class CourseRun
    {
        internal CourseEntry Course;
        internal CourseScene Scene;
        internal LevelBuilder Builder;
        /// <summary>filled by the course feature's build: the shell and what hangs on it</summary>
        internal CourseShell Shell;
        internal bool Building, Ready, Gone;
        /// <summary>true once TearDown took the stage down while the scene stays</summary>
        internal bool TornDown;
        internal int Starts;

        internal static CourseRun Begin(CourseScene s, CourseEntry c)
        {
            var run = new CourseRun { Course = c, Scene = s, Building = true };
            var stage = new LevelStage
            {
                Origin = CourseSystem.StageOrigin,
                Rotation = Quaternion.identity,
                Box = CourseFeature.StageBounds(),
                Hold = true,
                Owner = run,
                Done = run.Built,
            };
            c.Mod.Log.Info($"{c.Name}: building the course on its stage");
            run.Builder = LevelBuilder.BeginAt(c.Entry, s.UnityScene, stage);
            return run;
        }

        void Built(bool ok, string why)
        {
            Building = false;
            if (Gone) return;
            if (ok && (Shell == null || !Shell.Ready))
            {
                ok = false;
                why = Shell == null ? "the course's shell was not made" : "the course's shell is not complete";
                Course.Mod.Log.Error($"{Course.Name}: the course could not be built: {why}.");
                TearDown(null);
            }
            if (!ok)
            {
                Gone = true;
                if (Scene.Run == this) Scene.Run = null;
                // the player stays at the picker, which never changed
                try { LevelGame.FadeIn(0.3f); } catch (Exception) { }
                return;
            }
            Ready = true;
            try { CourseGame.StartAgain(); }
            catch (Exception e)
            {
                Course.Mod.Log.Error($"{Course.Name}: the course was built, and the game did not start it: {e.GetType().Name}: {e.Message}.");
                try { LevelGame.FadeIn(0.3f); } catch (Exception) { }
            }
        }

        /// <summary>takes the stage down while the scene stays (another mod course starts). why null: no log line</summary>
        internal void TearDown(string why)
        {
            if (Gone && Builder == null) return;
            Gone = true;
            Ready = false;
            TornDown = true;
            if (why != null) Course.Mod.Log.Verbose($"{Course.Name}: the course's stage is taken down: {why}");
            var b = Builder;
            Builder = null;
            if (b != null) b.TearDown();
        }

        /// <summary>the scene ends: the stage goes with it (the levels system runs its Leaving and its teardown)</summary>
        internal void SceneEnds()
        {
            Gone = true;
            Ready = false;
        }
    }

    /// <summary>a mod course's runs on TubeKit's board, and the end of a run (from the patches)</summary>
    internal static partial class CourseSystem
    {
        /// <summary>the runner of a mod course ends a run with these tallies: keep it on the board</summary>
        internal static void RunEnded(CourseShell shell, CourseBoard.Run r)
        {
            var c = shell.Course;
            bool kept = CourseBoard.Add(c.Key, c.Name, c.Layout, r.Mode, r, out string why);
            if (kept) c.Mod.Log.Info($"{c.Name}: run kept on the board: score {r.Score} (hit factor {r.HitFactor:0.####}, {r.Points} points, {r.Penalties} penalties, {r.Time:0.00} s), {(r.Mode == 0 ? "Open" : "Predefined")}");
            else c.Mod.Log.Warning($"{c.Name}: the run could not be kept on the board: {why}");
            shell.RunsEnded++;
            shell.LastRun = r;
            shell.Signal(CourseFeature.RunEnded);
        }
    }
}
