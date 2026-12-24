// Every use of a game type by the course feature: the probe of the members it needs, its patches of the course picker
// and the course runner, the templates it copies from the Dynamic Shooting scene, the runtime definitions and pack
// copies, the shell, and the reading of a run's tallies. Each method is its own and never inlined, and every patch body
// is guarded, so a game update that changed what it uses turns mod courses off with one log line, and the game's own
// courses go on. CourseSystem.Game.cs says what the course system does with them.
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
using Footlong.Serialization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    /// <summary>the game's objects a course is copied from, found by name in the Dynamic Shooting scene</summary>
    internal sealed class CourseTemplates
    {
        /// <summary>the game's smallest course, copied and emptied as the shell of every mod course</summary>
        internal GameObject Shell;
        /// <summary>a paper target of each variant ("full", "noShoot", ...), the animated target, the plinths, the climb handles</summary>
        internal readonly Dictionary<string, GameObject> Elements = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        /// <summary>each element's turn in its course, relative to facing the shooter: a copy turns by the spawn's rot, then this</summary>
        internal readonly Dictionary<string, Quaternion> Turns = new Dictionary<string, Quaternion>(StringComparer.Ordinal);
        /// <summary>a fault line on a course's floor, scaled to each area's edges</summary>
        internal GameObject FaultLine;
    }

    internal static class CourseGame
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        /// <summary>the game's smallest course: the shell of every mod course (its definition's term ends so)</summary>
        internal const string ShellTerm = "/IPSCOnboarding1";
        /// <summary>a test may name a template as missing, to see mod courses turned off (the self-test's failure case)</summary>
        internal static string TestMissing = null;

        /// <summary>the scene objects of each element, by its key (CourseTargetKind's type, or type/variant)</summary>
        internal static readonly Dictionary<string, string> ElementNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "paper/full", "OctagonalTarget_Full" },
            { "paper/diagonalLeft", "OctagonalTarget_DiagonalLeft" },
            { "paper/diagonalRight", "OctagonalTarget_DiagonalRight" },
            { "paper/halfLeft", "OctagonalTarget_HalfLeft" },
            { "paper/halfRight", "OctagonalTarget_HalfRight" },
            { "paper/halfUp", "OctagonalTarget_HalfUp" },
            { "paper/tuxedo", "OctagonalTarget_Tuxedo" },
            { "noShoot/full", "OctagonalTarget_NoShoot" },
            { "plinth/left", "HandPlinthLeft" },
            { "plinth/right", "HandPlinthRight" },
            { "climb/long", "ClimbHandle_0.8m" },
            { "climb/short", "ClimbHandle_0.2m" },
        };

        /// <summary>the game items of the elements that are items, by their key (CourseTargetKind.cs, shared with TubeKit for Unity)</summary>
        internal static Dictionary<string, string> ElementItems => CourseTargetKind.ItemIds;

        /// <summary>the game's kits by the course's word</summary>
        internal static readonly Dictionary<string, string> KitNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "none", "KitDef_Empty" }, { "glock", "KitDef_Glock" }, { "modern1911", "KitDef_Modern1911" },
            { "modern1911Climbing", "KitDef_Modern1911Climbing" }, { "modern1911Light", "KitDef_Modern1911Light" },
            { "mosinNagant", "KitDef_MosinNagant" }, { "python", "KitDef_Python" },
        };

        static FieldInfo packButtonPackF, packButtonNameF, selPackF, selPackNameF, buttonTitleF, panelNameF, panelDescF;
        static FieldInfo scoreChallengeF, scoreModeF, scoreGlobalF, scoreFriendsF, scoreDebugF, idPrereqF;
        static MethodInfo scoreFadeM, teleportM;
        static readonly Dictionary<string, FieldInfo> tallies = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
        internal static readonly string[] TallyNames =
            { "score", "hitFactor", "timeOfLastShot", "shotsFired", "shotsOnTargets", "aHits", "cHits", "dHits", "points", "penalties", "targetsMissed", "totalNoShoot", "shotsOOB", "reactiveTargets" };

        static FieldInfo F(Type t, string name)
        {
            for (var x = t; x != null; x = x.BaseType)
            {
                var f = x.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            throw new MissingFieldException(t.Name, name);
        }

        static MethodInfo M(Type t, string name, params Type[] args)
        {
            var m = args == null ? t.GetMethod(name, Any) : t.GetMethod(name, Any, null, args, null);
            if (m == null) throw new MissingMethodException(t.Name, name);
            return m;
        }

        // ------------------------------------------------------------------------------------------------ probe and patches

        /// <summary>null when every game member the courses use is there, else the first one missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            try
            {
                packButtonPackF = F(typeof(ChallengePackButton), "_challengePack");
                packButtonNameF = F(typeof(ChallengePackButton), "_nameText");
                selPackF = F(typeof(ChallengeSelectionPanel), "_pack");
                selPackNameF = F(typeof(ChallengeSelectionPanel), "_challengePackName");
                buttonTitleF = F(typeof(ChallengeSelectionButton), "_title");
                panelNameF = F(typeof(ChallengePanel), "_challengeName");
                panelDescF = F(typeof(ChallengePanel), "_challengeDescription");
                scoreChallengeF = F(typeof(ChallengeScorePanel), "_challenge");
                scoreModeF = F(typeof(ChallengeScorePanel), "_ipsecMode");
                scoreGlobalF = F(typeof(ChallengeScorePanel), "_globalLeaderboardEntries");
                scoreFriendsF = F(typeof(ChallengeScorePanel), "_friendsLeaderboardEntries");
                scoreDebugF = F(typeof(ChallengeScorePanel), "_debugText");
                scoreFadeM = M(typeof(ChallengeScorePanel), "FadeInPanel", Type.EmptyTypes);
                teleportM = M(typeof(Challenge_Manager), "TeleportAfterScoreCardDismissal", typeof(Transform));
                idPrereqF = F(typeof(ChallengeDefinition), "prerequisiteChallengeIds");
                foreach (var n in TallyNames) tallies[n] = F(typeof(PracticalShootingChallenge), n);
                _ = F(typeof(PracticalShootingChallenge), "running");
                _ = F(typeof(Challenge_Manager), "_ipsecMode");
            }
            catch (MissingMemberException e) { return e.Message.TrimEnd('.') + " is missing"; }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(Harmony h)
        {
            var me = typeof(CourseGame);
            HarmonyMethod Hm(string n) => new HarmonyMethod(me.GetMethod(n, Any));
            h.Patch(M(typeof(Challenge_Manager), nameof(Challenge_Manager.StartChallenge), Type.EmptyTypes), prefix: Hm(nameof(BeforeStart)));
            h.Patch(M(typeof(Challenge_Manager), nameof(Challenge_Manager.CompleteChallenge), typeof(string), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float)), prefix: Hm(nameof(BeforeComplete)));
            h.Patch(M(typeof(Challenge_Manager), nameof(Challenge_Manager.GetChallengeScore), typeof(ChallengeDefinition), typeof(int)), prefix: Hm(nameof(BeforeScore)));
            h.Patch(M(typeof(Challenge_Manager), nameof(Challenge_Manager.LoadDefinitions), Type.EmptyTypes), postfix: Hm(nameof(AfterLoadDefinitions)));
            h.Patch(M(typeof(ChallengePackSelectionPanel), nameof(ChallengePackSelectionPanel.Initialize), typeof(ChallengePackSO), typeof(ChallengeHoloPanel)), prefix: Hm(nameof(BeforePacks)));
            h.Patch(M(typeof(ChallengePackButton), nameof(ChallengePackButton.Refresh), Type.EmptyTypes), postfix: Hm(nameof(AfterPackButton)));
            h.Patch(AccessTools.PropertySetter(typeof(ChallengeSelectionPanel), nameof(ChallengeSelectionPanel.Pack)) ?? throw new MissingMethodException("ChallengeSelectionPanel", "set_Pack"), postfix: Hm(nameof(AfterSetPack)));
            h.Patch(M(typeof(ChallengeSelectionButton), nameof(ChallengeSelectionButton.SetChallenge), null), postfix: Hm(nameof(AfterButton)));
            h.Patch(M(typeof(ChallengePanel), nameof(ChallengePanel.SetChallenge), typeof(ChallengeDefinition), typeof(int)), postfix: Hm(nameof(AfterPanel)));
            h.Patch(M(typeof(ChallengeScorePanel), nameof(ChallengeScorePanel.RefreshScores), Type.EmptyTypes), prefix: Hm(nameof(BeforeRefresh)));
            h.Patch(M(typeof(PracticalShootingChallenge), nameof(PracticalShootingChallenge.Setup), typeof(int)), postfix: Hm(nameof(AfterSetup)));
            h.Patch(M(typeof(PracticalShootingChallenge), nameof(PracticalShootingChallenge.StartChallenge), Type.EmptyTypes), postfix: Hm(nameof(AfterRunStart)));
            h.Patch(M(typeof(PracticalShootingChallenge), nameof(PracticalShootingChallenge.EndChallenge), Type.EmptyTypes), prefix: Hm(nameof(BeforeEnd)), postfix: Hm(nameof(AfterEnd)));
        }

        // ------------------------------------------------------------------------------------------------ the scene

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool InCourseScene() =>
            Object.FindAnyObjectByType<Challenge_Manager>(FindObjectsInactive.Include) != null
            && Object.FindAnyObjectByType<ChallengeHoloPanel>(FindObjectsInactive.Include) != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Challenge_Manager Manager() => Object.FindAnyObjectByType<Challenge_Manager>(FindObjectsInactive.Include);

        static string BaseName(string n)
        {
            int i = n.IndexOf(" (", StringComparison.Ordinal);
            return i > 0 ? n.Substring(0, i) : n;
        }

        /// <summary>the game's objects a course is copied from. off: why mod courses cannot be built here, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static CourseTemplates FindTemplates(out string off)
        {
            var t = new CourseTemplates();
            off = null;
            // in a stable order, by name and then by path: the order Unity finds them in changes from run to run, and the
            // first of each kind found is the one copied
            var found = Object.FindObjectsByType<PracticalShootingChallenge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var courses = new List<PracticalShootingChallenge>();
            foreach (var c in found) if (c != null) courses.Add(c);
            courses.Sort((x, y) =>
            {
                int n = string.CompareOrdinal(x.name, y.name);
                return n != 0 ? n : string.CompareOrdinal(PathOf(x.transform), PathOf(y.transform));
            });
            foreach (var c in courses)
            {
                if (c == null || c.challengeDefinition == null) continue;
                string term = c.challengeDefinition.id;
                if (term != null && term.EndsWith(ShellTerm, StringComparison.Ordinal)) { t.Shell = c.gameObject; break; }
            }
            string shellProblem = t.Shell == null ? "the game's course " + ShellTerm.TrimStart('/') + " is missing" : ShellProblem(t.Shell);
            if (TestMissing == "shell") shellProblem = "the game's course " + ShellTerm.TrimStart('/') + " is missing (a test named it missing)";
            if (shellProblem != null) { off = shellProblem; return t; }
            // the elements: the first of each name under one of the game's courses, not inside an animated target
            var wanted = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in ElementNames) wanted[kv.Value] = kv.Key;
            foreach (var c in courses)
            {
                if (c == null) continue;
                foreach (var tr in c.GetComponentsInChildren<Transform>(true))
                {
                    if (!wanted.TryGetValue(BaseName(tr.name), out var key) || t.Elements.ContainsKey(key) || key == TestMissing) continue;
                    if (!Usable(key, tr)) continue;
                    t.Elements[key] = tr.gameObject;
                    t.Turns[key] = Squared(c, tr);
                }
            }
            // the animated targets, one per motion: the game's own target that its course's steel starts with that motion.
            // A clip keys the paper's place in the target, so each motion needs the target the game set up for it
            foreach (var c in courses)
            {
                if (c == null) continue;
                foreach (var pop in c.GetComponentsInChildren<PopTarget>(true))
                    foreach (var call in Triggers(pop.OnScoredEvent))
                    {
                        var an = call.Key;
                        if (an == null || an.GetComponentInChildren<ComplexTarget>(true) == null) continue;
                        string motion = char.ToLowerInvariant(call.Value[0]) + call.Value.Substring(1);
                        string key = "animated/" + motion;
                        if (t.Elements.ContainsKey(key) || key == TestMissing || System.Array.IndexOf(CourseTargetKind.Motions, motion) < 0) continue;
                        t.Elements[key] = an.gameObject;
                        t.Turns[key] = Squared(c, an.transform);
                    }
            }
            foreach (var tr in t.Shell.GetComponentsInChildren<Transform>(true))
                if (tr.name == "FaultLines" && tr.GetComponent<MeshRenderer>() != null && tr.GetComponent<MeshFilter>() != null) { t.FaultLine = tr.gameObject; break; }
            if (!t.Elements.ContainsKey("paper/full")) { off = "the game's paper target " + ElementNames["paper/full"] + " is missing"; return t; }
            return t;
        }

        /// <summary>
        /// an element's turn from facing the shooter to how it stands: its turn in its course (the game's courses face +z,
        /// their targets face back), with its heading about the vertical rounded to the nearest quarter turn. The game sets
        /// many targets at an angle in its courses, such as 22.5°, and which target is found first is the game's level
        /// design, so its exact heading would lean every copy by it. The quarter turn says which of its sides faces the
        /// shooter, and any tilt of it (a climb handle's, say) is kept. A paper's face is its forward: every paper target
        /// of the game rounds to no turn
        /// </summary>
        static Quaternion Squared(PracticalShootingChallenge course, Transform tr)
        {
            var inCourse = Quaternion.Inverse(Quaternion.Euler(0f, 180f, 0f)) * Quaternion.Inverse(course.transform.rotation) * tr.rotation;
            // its heading: its forward on the level, or its up when the forward stands upright
            var f = inCourse * Vector3.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) { f = inCourse * Vector3.up; f.y = 0f; }
            float yaw = f.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            var tilt = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * inCourse;
            return Quaternion.Euler(0f, Mathf.Round(yaw / 90f) * 90f, 0f) * tilt;
        }

        static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            for (var x = t.parent; x != null; x = x.parent) sb.Insert(0, x.name + "/");
            return sb.ToString();
        }

        static FieldInfo callsF, callListF, callTargetF, callMethodF, callArgsF, argStringF;

        /// <summary>the Animators a steel's event sets a trigger on, each with the trigger's name, read from the event's persistent calls</summary>
        static List<KeyValuePair<Animator, string>> Triggers(UnityEventBase ev)
        {
            var list = new List<KeyValuePair<Animator, string>>();
            if (ev == null) return list;
            try
            {
                if (callsF == null) callsF = typeof(UnityEventBase).GetField("m_PersistentCalls", Any);
                var group = callsF?.GetValue(ev);
                if (group == null) return list;
                if (callListF == null) callListF = group.GetType().GetField("m_Calls", Any);
                if (!(callListF?.GetValue(group) is System.Collections.IList calls)) return list;
                foreach (var call in calls)
                {
                    var ct = call.GetType();
                    if (callTargetF == null) { callTargetF = ct.GetField("m_Target", Any); callMethodF = ct.GetField("m_MethodName", Any); callArgsF = ct.GetField("m_Arguments", Any); }
                    if (callMethodF?.GetValue(call) as string != "SetTrigger") continue;
                    var args = callArgsF?.GetValue(call);
                    if (args != null && argStringF == null) argStringF = args.GetType().GetField("m_StringArgument", Any);
                    var trigger = args != null ? argStringF?.GetValue(args) as string : null;
                    if (callTargetF?.GetValue(call) is Animator an && !string.IsNullOrEmpty(trigger)) list.Add(new KeyValuePair<Animator, string>(an, trigger));
                }
            }
            catch (Exception) { }
            return list;
        }

        static bool Usable(string key, Transform tr)
        {
            if (key.StartsWith("paper/", StringComparison.Ordinal) || key.StartsWith("noShoot/", StringComparison.Ordinal))
                return tr.GetComponent<ComplexTarget>() != null && tr.GetComponentInParent<Animator>(true) == null;
            if (key.StartsWith("animated/", StringComparison.Ordinal))
                return tr.GetComponent<Animator>() != null && tr.GetComponentInChildren<ComplexTarget>(true) != null;
            if (key.StartsWith("plinth/", StringComparison.Ordinal))
                return tr.GetComponentInChildren<PracticalChallengeHandPanel>(true) != null;
            if (key.StartsWith("climb/", StringComparison.Ordinal))
                return tr.GetComponent<Climbable>() != null;
            return true;
        }

        /// <summary>null when the shell has what a course needs, else what it misses</summary>
        static string ShellProblem(GameObject shell)
        {
            if (shell.GetComponentInChildren<ChallengeBay>(true) == null) return "the game's course " + shell.name + " has no bay";
            if (shell.GetComponentInChildren<PracticalChallengeHandPanel>(true) == null) return "the game's course " + shell.name + " has no start panel";
            var objects = shell.transform.Find("[GAMEOBJECTS]");
            if (objects == null) return "the game's course " + shell.name + " has no [GAMEOBJECTS]";
            if (objects.GetComponentInChildren<PhysicsButton>(true) == null) return "the game's course " + shell.name + " has no stop button";
            if (shell.GetComponentInChildren<ChallengeBounds>(true) == null) return "the game's course " + shell.name + " has no area";
            return null;
        }

        // ------------------------------------------------------------------------------------------------ definitions and packs

        /// <summary>a course's runtime ChallengeDefinition for the Dynamic Shooting scene loaded now</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Object MakeDefinition(CourseEntry c)
        {
            var ss = SceneSettings.Current;
            if (ss == null || ss.SceneDef == null) throw new InvalidOperationException("the scene has no SceneSettings");
            var kit = Kit(c.Part.Kit);
            if (kit == null && c.Part.Kit != "none")
            {
                c.Mod.Log.Warning($"The course {c.Name}: the game has no kit {KitNames[c.Part.Kit]}, so the course gives the kit of eye protection, gloves, and the outfit only.");
                kit = Kit("none");
            }
            if (kit == null) throw new InvalidOperationException("the game has no kit " + KitNames["none"]);
            var d = ScriptableObject.CreateInstance<ChallengeDefinition>();
            d.name = "TubeKit course " + c.Key;
            d.id = c.Term;
            d.sceneDef = ss.SceneDef;
            d.bay = (ChallengeSO.Bays)c.Bay;
            d.isIpsec = true;
            d.kitDef = new[] { kit };
            d.image = Picture(c);
            idPrereqF.SetValue(d, Array.CreateInstance(idPrereqF.FieldType.GetElementType(), 0));
            d.bronzeScore = c.Part.Medals[0];
            d.silverScore = c.Part.Medals[1];
            d.goldScore = c.Part.Medals[2];
            d.scoreMultiplier = 1f;
            d.timeMultiplier = 1f;
            d.showLabels = false;
            return d;
        }

        static KitDef Kit(string word)
        {
            if (!KitNames.TryGetValue(word, out var name)) return null;
            foreach (var k in ContentLoadManager.GetAssetsOfType<KitDef>())
            {
                if (k == null) continue;
                string id = null;
                try { id = k.RefId != null ? k.RefId.RefId : null; } catch (Exception) { }
                if (id != null && id.EndsWith("/" + name, StringComparison.Ordinal)) return k;
            }
            return null;
        }

        /// <summary>the course's picture (its level's), read once, or null</summary>
        static Sprite Picture(CourseEntry c)
        {
            if (c.PictureRead) return c.Picture;
            c.PictureRead = true;
            c.Picture = LoadSprite(c, c.Level.Picture != null && !c.Level.PictureMissing ? c.Level.Picture : null, "picture");
            return c.Picture;
        }

        static Sprite Cover(CourseEntry c)
        {
            if (c.CoverRead) return c.Cover;
            c.CoverRead = true;
            c.Cover = LoadSprite(c, c.Part.PackPicture != null && !c.Part.PackPictureMissing ? c.Part.PackPicture : null, "pack picture");
            return c.Cover;
        }

        static Sprite LoadSprite(CourseEntry c, string rel, string what)
        {
            if (rel == null || c.Def.PackageFolder == null) return null;
            string path = Packages.FullPath(c.Def.PackageFolder, rel);
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "TubeKit course " + what + " " + c.Def.Id };
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false))
                {
                    Object.Destroy(tex);
                    throw new InvalidDataException("it is not a PNG or JPG");
                }
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                tex.wrapMode = TextureWrapMode.Clamp;
                var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                s.name = tex.name;
                s.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return s;
            }
            catch (Exception e)
            {
                c.Mod.Log.Warning($"The {what} of the course {c.Name} was not read from {rel}: {e.Message}");
                return null;
            }
        }

        /// <summary>a copy of the picker's pack asset with one pack per mod and pack name appended</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Object CopyPacks(Object original, List<KeyValuePair<CourseEntry, Object>> courses, CourseScene scene)
        {
            var src = original as ChallengePackSO;
            if (src == null || src.ChallengePacks == null) return null;
            var copy = Object.Instantiate(src);
            copy.name = src.name + " (with mod courses)";
            var packs = new List<ChallengePackSO.ChallengePack>(src.ChallengePacks);
            Sprite gameCover = null;
            foreach (var p in src.ChallengePacks)
            {
                string term = p.ID;
                if (term != null && term.EndsWith("/dynamicshooting", StringComparison.Ordinal)) gameCover = p.Cover;
            }
            if (gameCover == null && src.ChallengePacks.Length > 0) gameCover = src.ChallengePacks[0].Cover;
            var order = new List<string>();
            var groups = new Dictionary<string, List<KeyValuePair<CourseEntry, Object>>>(StringComparer.Ordinal);
            foreach (var kv in courses)
            {
                string term = CourseSystem.PackTermPrefix + kv.Key.Mod.Guid + "/" + kv.Key.PackName;
                if (!groups.TryGetValue(term, out var g)) { groups[term] = g = new List<KeyValuePair<CourseEntry, Object>>(); order.Add(term); }
                g.Add(kv);
            }
            foreach (var term in order)
            {
                var g = groups[term];
                Sprite cover = null;
                foreach (var kv in g) if (cover == null) cover = Cover(kv.Key);
                var defs = new ChallengeDefinition[g.Count];
                for (int i = 0; i < defs.Length; i++) defs[i] = (ChallengeDefinition)g[i].Value;
                var pack = new ChallengePackSO.ChallengePack { ID = term, Cover = cover ?? gameCover, Challenges = defs, New = false };
                packs.Add(pack);
                scene.PackNames[term] = g[0].Key.PackName;
            }
            copy.ChallengePacks = packs.ToArray();
            return copy;
        }

        /// <summary>the game starts its current course again: the stage of a mod course now stands</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void StartAgain()
        {
            var m = Manager();
            if (m == null) throw new InvalidOperationException("the scene has no Challenge_Manager");
            m.StartChallenge();
        }

        // ------------------------------------------------------------------------------------------------ the patches

        static bool BeforeStart(Challenge_Manager __instance)
        {
            try { return CourseSystem.BeforeStart(__instance.CurrentChallengeDefinition); }
            catch (Exception e)
            {
                KitLog.WarningOnce("tubekit-course-start", "TubeKit could not start a mod course: " + e.GetType().Name + ": " + e.Message);
                return CourseSystem.Of(__instance.CurrentChallengeDefinition) == null;
            }
        }

        static bool BeforeComplete(Challenge_Manager __instance, string challengeDefinitionID, float pointsScore, float timeScore, float totalScore)
        {
            CourseEntry c;
            try { c = CourseSystem.Of(__instance.CurrentChallengeDefinition); }
            catch (Exception) { return true; }
            if (c == null) return true;
            // a mod course: the game's card, then the game's teleport back after it is dismissed. Nothing is saved or sent
            try
            {
                __instance.currentID = challengeDefinitionID;
                var d = __instance.CurrentChallengeDefinition;
                __instance.scoreCard.ShowCompletedCard((int)pointsScore, timeScore, (int)totalScore, d.bronzeScore, d.silverScore, d.goldScore, 0f, true);
                __instance.StartCoroutine((IEnumerator)teleportM.Invoke(__instance, new object[] { __instance.playerStartPoint }));
            }
            catch (Exception e) { c.Mod.Log.Warning($"{c.Name}: the score card could not be shown: {e.GetType().Name}: {e.Message}"); }
            return false;
        }

        static bool BeforeScore(ChallengeDefinition def, int ipsecMode, ref int __result)
        {
            try
            {
                var best = CourseSystem.BestScore(def, ipsecMode);
                if (best == null) return true;
                __result = best.Value;
                return false;
            }
            catch (Exception) { return true; }
        }

        static void AfterLoadDefinitions(Challenge_Manager __instance)
        {
            try
            {
                var s = CourseSystem.Current(true);
                if (s == null || __instance.Challenges == null) return;
                var have = new HashSet<ChallengeDefinition>(__instance.Challenges);
                var list = new List<ChallengeDefinition>(__instance.Challenges);
                foreach (var kv in s.Definitions())
                    if (kv.Value is ChallengeDefinition d && have.Add(d)) list.Add(d);
                if (list.Count != __instance.Challenges.Length) __instance.Challenges = list.ToArray();
            }
            catch (Exception e) { KitLog.WarningOnce("tubekit-course-defs", "TubeKit could not add the mod courses to the game's list: " + e.GetType().Name + ": " + e.Message); }
        }

        static void BeforePacks(ref ChallengePackSO challengePacks)
        {
            try
            {
                var s = CourseSystem.Current(true);
                if (s != null) challengePacks = (ChallengePackSO)s.PacksFor(challengePacks);
            }
            catch (Exception e) { KitLog.WarningOnce("tubekit-course-packs", "TubeKit could not add the mod courses to the course picker: " + e.GetType().Name + ": " + e.Message); }
        }

        static string PackName(object pack)
        {
            var s = CourseSystem.Scene;
            if (s == null || !(pack is ChallengePackSO.ChallengePack p)) return null;
            string term = p.ID;
            return term != null && s.PackNames.TryGetValue(term, out var n) ? n : null;
        }

        static void AfterPackButton(ChallengePackButton __instance)
        {
            try
            {
                var name = PackName(packButtonPackF.GetValue(__instance));
                if (name != null && packButtonNameF.GetValue(__instance) is TMP_Text t && t != null) t.text = name;
            }
            catch (Exception) { }
        }

        static void AfterSetPack(ChallengeSelectionPanel __instance)
        {
            try
            {
                var name = PackName(selPackF.GetValue(__instance));
                // a pack of the game's: its courses' panel shows the game's own headings at once
                if (name == null && __instance.ChallengePanel != null) Headings(__instance.ChallengePanel.ScorePanel, false);
                if (name != null && selPackNameF.GetValue(__instance) is TMP_Text t && t != null) t.text = name;
            }
            catch (Exception) { }
        }

        static void AfterButton(ChallengeSelectionButton __instance, ChallengeDefinition challenge)
        {
            try
            {
                var c = CourseSystem.Of(challenge);
                if (c != null && buttonTitleF.GetValue(__instance) is TMP_Text t && t != null) t.text = c.Name;
            }
            catch (Exception) { }
        }

        static void AfterPanel(ChallengePanel __instance, ChallengeDefinition challenge)
        {
            try
            {
                var c = CourseSystem.Of(challenge);
                // every change of the selected course sets the headings: the board's words for a mod course, the game's for its own
                Headings(__instance.ScorePanel, c != null);
                if (c == null) return;
                if (panelNameF.GetValue(__instance) is TMP_Text n && n != null) n.text = c.Name;
                if (panelDescF.GetValue(__instance) is TMP_Text d && d != null) d.text = c.Description;
            }
            catch (Exception) { }
        }

        /// <summary>the game's score panel shows a mod course's board: its best runs under the first heading, its last runs under the second</summary>
        static bool BeforeRefresh(ChallengeScorePanel __instance)
        {
            CourseEntry c;
            try { c = CourseSystem.Of(scoreChallengeF.GetValue(__instance) as Object); }
            catch (Exception) { return true; }
            Headings(__instance, c != null);
            if (c == null) return true;
            try
            {
                int mode = (int)scoreModeF.GetValue(__instance);
                Fill(scoreGlobalF.GetValue(__instance) as ChallengeLeaderboardEntry[], CourseBoard.Best(c.Key, c.Layout, mode, 10));
                Fill(scoreFriendsF.GetValue(__instance) as ChallengeLeaderboardEntry[], CourseBoard.Last(c.Key, c.Layout, mode, 10));
                if (scoreDebugF.GetValue(__instance) is TMP_Text dbg && dbg != null) dbg.gameObject.SetActive(false);
                // the panel fades in when it is shown: a panel that is not on now gets its rows, and its next showing fades it in
                if (__instance.isActiveAndEnabled) scoreFadeM.Invoke(__instance, null);
            }
            catch (Exception e) { c.Mod.Log.Warning($"{c.Name}: the board could not be shown: {e.GetType().Name}: {e.Message}"); }
            return false;
        }

        /// <summary>the panel's headings: for a mod course what its local board holds, the best runs and the latest, for the game's courses the game's own words again</summary>
        internal const string BestHeading = "Best", LatestHeading = "Latest";
        static readonly Dictionary<TMP_Text, string> headings = new Dictionary<TMP_Text, string>();

        static void Headings(ChallengeScorePanel panel, bool mod)
        {
            if (panel == null) return;
            try
            {
                if (headings.Count > 16)
                {
                    var dead = new List<TMP_Text>();
                    foreach (var k in headings.Keys) if (k == null) dead.Add(k);
                    foreach (var k in dead) headings.Remove(k);
                }
                foreach (var pair in new[] { new KeyValuePair<string, string>("Global", BestHeading), new KeyValuePair<string, string>("Friends", LatestHeading) })
                {
                    var t = panel.transform.Find(pair.Key + "/Text (TMP)")?.GetComponent<TMP_Text>();
                    if (t == null) continue;
                    // the game's own words, taken from the object the first time it is touched, never written by TubeKit
                    if (!headings.ContainsKey(t)) headings[t] = t.text;
                    else if (!mod && t.text == headings[t]) continue;
                    t.text = mod ? pair.Value : headings[t];
                }
            }
            catch (Exception) { }
        }

        static void Fill(ChallengeLeaderboardEntry[] rows, List<CourseBoard.Run> runs)
        {
            if (rows == null) return;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                bool on = i < runs.Count;
                rows[i].gameObject.SetActive(on);
                if (!on) continue;
                var r = runs[i];
                rows[i].SetEntry(new LeaderboardEntry { Rank = i + 1, UserName = r.Label, Score = r.Score });
            }
        }

        static void AfterSetup(PracticalShootingChallenge __instance)
        {
            var shell = CourseShell.Of(__instance);
            if (shell == null) return;
            Safe.Run(shell.Course.Mod.Log, shell.Course.Name + ": the course's setup", shell.Setup);
        }

        static void AfterRunStart(PracticalShootingChallenge __instance)
        {
            var shell = CourseShell.Of(__instance);
            if (shell == null) return;
            Safe.Run(shell.Course.Mod.Log, shell.Course.Name + ": the run's start", shell.RunStarted);
        }

        static void BeforeEnd(PracticalShootingChallenge __instance, out bool __state)
        {
            __state = false;
            try { __state = __instance.running; } catch (Exception) { }
        }

        static void AfterEnd(PracticalShootingChallenge __instance, bool __state)
        {
            if (!__state) return;
            var shell = CourseShell.Of(__instance);
            if (shell == null) return;
            Safe.Run(shell.Course.Mod.Log, shell.Course.Name + ": keeping the run", () =>
            {
                var r = Tallies(__instance);
                var m = Manager();
                r.Mode = m != null ? m._ipsecMode : 1;
                CourseSystem.RunEnded(shell, r);
            });
        }

        /// <summary>a run's tallies as the game's runner counted them, read at its end</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static CourseBoard.Run Tallies(Object course)
        {
            int I(string n) => Convert.ToInt32(tallies[n].GetValue(course));
            float Fl(string n) => Convert.ToSingle(tallies[n].GetValue(course));
            float hf = System.Math.Max(0f, Fl("hitFactor"));
            int shots = I("shotsFired"), onTargets = I("shotsOnTargets");
            return new CourseBoard.Run
            {
                Score = float.IsInfinity(hf * 1000f) || float.IsNaN(hf) ? 0 : (int)(hf * 1000f),
                HitFactor = hf,
                Points = I("points"),
                Penalties = I("penalties"),
                Time = Fl("timeOfLastShot"),
                A = I("aHits"),
                C = I("cHits"),
                D = I("dHits"),
                Misses = I("targetsMissed"),
                NoShoot = I("totalNoShoot"),
                Outside = I("shotsOOB"),
                Shots = shots,
                OffTarget = System.Math.Max(0, shots - onTargets),
                Steel = I("reactiveTargets"),
            };
        }

        // ------------------------------------------------------------------------------------------------ the shell

        /// <summary>
        /// A copy of the game's smallest course, made under an inactive holder so nothing of it starts yet, and emptied:
        /// its walls, targets, steel, fault lines, and arrows go. Kept: the runner, its bay, the start panel, the stop
        /// button, the holder of what setup switches on, and one area box to copy. Its root stands at the start
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void MakeShell(CourseShell shell, CourseTemplates t, Transform holder, Vector3 start, Quaternion facing, Object definition, int bay)
        {
            // put to rest as every copy of the game's live scene is (CopyAtRest): the shell's start panel, its bay, and its
            // stop button start the same way whatever pose the game's course is in at this moment
            var go = CopyAtRest(t.Shell, holder, null, false);
            go.name = "TubeKit course " + shell.Course.Key;
            go.transform.SetPositionAndRotation(start, facing);
            go.transform.localScale = Vector3.one;
            var course = go.GetComponent<PracticalShootingChallenge>();
            shell.Root = go;
            shell.Challenge = course;
            course.challengeDefinition = (ChallengeDefinition)definition;
            course.ItemSpawns = new List<PracticalShootingChallenge.ChallengeItem>();
            course.doorLaser = null;
            course.autoStart = false;
            // the game's scoring, the same in every course of the game
            course.pointsA = 5; course.pointsC = 4; course.pointsD = 2; course.pointsSteel = 5;
            course.deductionNoShoot = 10; course.deductionMiss = 10; course.deductionLeaveArea = 10;
            var b = go.GetComponentInChildren<ChallengeBay>(true);
            b.bayType = (ChallengeSO.Bays)bay;
            shell.Bay = b;
            shell.Spawn = b.PlayerSpawnPoint != null ? b.PlayerSpawnPoint : b.transform;
            var objects = go.transform.Find("[GAMEOBJECTS]");
            shell.Targets = objects;
            PhysicsButton stop = objects.GetComponentInChildren<PhysicsButton>(true);
            shell.StopTemplate = stop.gameObject;
            foreach (Transform ch in Children(objects)) if (ch != stop.transform && !stop.transform.IsChildOf(ch)) Object.DestroyImmediate(ch.gameObject);
            var geometry = go.transform.Find("[GEOMETRY]");
            if (geometry != null) Object.DestroyImmediate(geometry.gameObject);
            var bounds = go.GetComponentInChildren<ChallengeBounds>(true);
            shell.Boundaries = bounds.transform.parent;
            shell.AreaTemplate = bounds.gameObject;
            bounds.gameObject.SetActive(false);
            foreach (Transform ch in Children(shell.Boundaries)) if (ch != bounds.transform) Object.DestroyImmediate(ch.gameObject);
            shell.StartPanel = go.GetComponentInChildren<PracticalChallengeHandPanel>(true).gameObject;
        }

        static List<Transform> Children(Transform t)
        {
            var l = new List<Transform>();
            if (t != null) foreach (Transform c in t) l.Add(c);
            return l;
        }

        /// <summary>the stop buttons, the areas with their fault lines, and the bay in the manager's list</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Finish(CourseShell shell, CourseTemplates t, List<Pose> stops, List<KeyValuePair<Pose, Vector3>> areas)
        {
            for (int i = 0; i < stops.Count; i++)
            {
                var go = i == 0 ? shell.StopTemplate : Object.Instantiate(shell.StopTemplate, shell.Targets);
                go.name = "TubeKit stop button " + i;
                go.transform.SetPositionAndRotation(stops[i].position, stops[i].rotation);
                shell.Stops.Add(go);
            }
            for (int i = 0; i < areas.Count; i++)
            {
                var a = Object.Instantiate(shell.AreaTemplate, shell.Boundaries);
                a.name = "TubeKit area " + i;
                a.transform.SetPositionAndRotation(areas[i].Key.position, areas[i].Key.rotation);
                a.transform.localScale = areas[i].Value;
                a.SetActive(true);
                shell.Areas.Add(a);
                if (t.FaultLine != null) FaultLines(shell, t.FaultLine, areas[i].Key, areas[i].Value);
            }
            var m = Manager();
            var list = new List<ChallengeBay>(m.bays ?? new ChallengeBay[0]);
            list.Add((ChallengeBay)shell.Bay);
            m.bays = list.ToArray();
        }

        /// <summary>four strips on the floor of an area, along its edges, copies of the game's fault line</summary>
        static void FaultLines(CourseShell shell, GameObject template, Pose area, Vector3 size)
        {
            var mf = template.GetComponent<MeshFilter>();
            var ms = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size : Vector3.one;
            if (ms.x <= 0f || ms.z <= 0f) return;
            const float width = 0.06f, height = 0.008f;
            var floor = area.position - area.rotation * new Vector3(0f, size.y * 0.5f - height * 0.5f, 0f);
            var edges = new[]
            {
                new KeyValuePair<Vector3, float>(new Vector3(0f, 0f, size.z * 0.5f), size.x),
                new KeyValuePair<Vector3, float>(new Vector3(0f, 0f, -size.z * 0.5f), size.x),
                new KeyValuePair<Vector3, float>(new Vector3(size.x * 0.5f, 0f, 0f), size.z),
                new KeyValuePair<Vector3, float>(new Vector3(-size.x * 0.5f, 0f, 0f), size.z),
            };
            for (int k = 0; k < edges.Length; k++)
            {
                var line = Object.Instantiate(template, shell.Boundaries);
                line.name = "TubeKit fault line";
                foreach (var c in line.GetComponents<Collider>()) Object.Destroy(c);
                bool alongX = k < 2;
                var rot = area.rotation * (alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f));
                line.transform.SetPositionAndRotation(floor + area.rotation * edges[k].Key, rot);
                line.transform.localScale = new Vector3((edges[k].Value + width) / ms.x, height / System.Math.Max(ms.y, 1e-4f), width / ms.z);
                line.SetActive(true);
            }
        }

        /// <summary>takes the bay out of the manager's list again</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RemoveBay(Object bay)
        {
            var m = Manager();
            if (m == null || m.bays == null || bay == null) return;
            var list = new List<ChallengeBay>(m.bays);
            if (list.RemoveAll(b => b == (ChallengeBay)bay || b == null) > 0) m.bays = list.ToArray();
        }

        /// <summary>a copy of an element's template under the shell's targets, at the spawn's place, turned as the template is in its course</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static GameObject CopyElement(CourseTemplates t, string key, Transform parent, Vector3 pos, Quaternion rot)
        {
            if (!t.Elements.TryGetValue(key, out var src) || src == null) return null;
            bool animated = key.StartsWith("animated/", StringComparison.Ordinal);
            // the game's own target may be in the middle of a clip (or not yet posed by its Animator) at this moment, and a
            // copy of a pose in motion would start off its place and slide along a turned axis
            var copy = CopyOff(src, true);
            var go = copy.Root;
            // an object whose own Animator animates it (the animated target: its swings and its pop-up turn it) sits in a
            // wrapper of ours that carries the place and the heading. Inside it the object stands at the wrapper's origin,
            // unturned, before its Animator binds, so the default the Animator writes back while a slide plays is square,
            // whatever place and turn the game's own object had in its course
            Transform placed;
            if (src.GetComponent<Animator>() != null)
            {
                var wrap = new GameObject("TubeKit animated");
                wrap.transform.SetParent(parent, false);
                go.transform.SetParent(wrap.transform, false);
                Square(go.transform, src);
                placed = wrap.transform;
            }
            else
            {
                go.transform.SetParent(parent, false);
                placed = go.transform;
            }
            copy.Done();
            SampleRest(copy.Animators, animated ? key.Substring("animated/".Length) : null);
            if (placed != go.transform) Square(go.transform, src);
            placed.SetPositionAndRotation(pos, rot * t.Turns[key]);
            if (placed == go.transform) go.transform.localScale = src.transform.lossyScale;
            // an animated target: its paper faces the shooter as a plain paper target does, so the clip's slide or swing goes
            // to the shooter's side as in the game, and the paper rests where the spawn stands
            if (animated)
            {
                var paper = go.GetComponentInChildren<ComplexTarget>(true);
                if (paper != null)
                {
                    // the heading comes from the spawn and from constants: the paper's turn as a plain paper target stands
                    // (squared, see Squared), and the paper's turn inside the game's object read from the copy's own local
                    // values, now that the object stands unturned in the wrapper with its clips at rest. Nothing is read
                    // from where the game's object stood in its course
                    var paperTurn = t.Turns.TryGetValue("paper/full", out var pt) ? pt : Quaternion.identity;
                    var inRoot = Quaternion.identity;
                    for (var x = paper.transform; x != null && x != go.transform; x = x.parent) inRoot = x.localRotation * inRoot;
                    placed.rotation = rot * paperTurn * Quaternion.Inverse(inRoot);
                    placed.position += pos - paper.transform.position;
                }
                var course = src.GetComponentInParent<PracticalShootingChallenge>(true);
                KitLog.Detail($"courses: {key} copied from {src.name} in {(course != null ? course.name : "no course")}, there at {src.transform.localPosition.ToString("F3")} turned {src.transform.localEulerAngles.ToString("F1")}; the paper's turn {(t.Turns.TryGetValue("paper/full", out var ptl) ? ptl.eulerAngles.ToString("F1") : "none")} from {(t.Elements.TryGetValue("paper/full", out var pg) && pg != null ? PathOf(pg.transform) : "none")}");
            }
            Bind(copy);
            // a plinth's wiring pointed at its own course's blockers: it is cut, and the course's signals take its place
            foreach (var hp in go.GetComponentsInChildren<PracticalChallengeHandPanel>(true))
            {
                hp.OnSuccessfulHold = new UnityEvent();
                hp.OnSuccessfulDrop = new UnityEvent();
            }
            return placed.gameObject;
        }

        /// <summary>an object in its wrapper: at the wrapper's origin, unturned, at its source's size in the world</summary>
        static void Square(Transform t, GameObject src)
        {
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = src.transform.lossyScale;
        }

        /// <summary>a copy of the game's scene with its Animators off, still under the inactive holder it was made in</summary>
        sealed class Copy
        {
            internal GameObject Root, Holder;
            internal Animator[] Animators;
            internal bool[] Enabled;

            /// <summary>the holder goes, once the copy is moved under its parent</summary>
            internal void Done()
            {
                if (Holder != null) Object.Destroy(Holder);
                Holder = null;
            }
        }

        /// <summary>
        /// a copy of an object of the game's live scene, made under an inactive holder with every Animator off, so none
        /// binds to the pose it was copied in. The caller moves it under its parent, places it, and binds it (Bind)
        /// </summary>
        static Copy CopyOff(GameObject src, bool makeActive)
        {
            var holder = new GameObject("TubeKit copy");
            holder.SetActive(false);
            var go = Object.Instantiate(src, holder.transform);
            if (makeActive) go.SetActive(true);
            var animators = go.GetComponentsInChildren<Animator>(true);
            var enabled = new bool[animators.Length];
            for (int i = 0; i < animators.Length; i++) { enabled[i] = animators[i].enabled; animators[i].enabled = false; }
            return new Copy { Root = go, Holder = holder, Animators = animators, Enabled = enabled };
        }

        /// <summary>
        /// a copy of an object of the game's live scene, put to rest before anything reads it: CopyOff, moved under the
        /// parent, its Animators set to their rest (SampleRest) and bound (Bind). Every copy the courses make of the game's
        /// scene goes through here or through CopyElement, which places it before it binds. The copy keeps its source's
        /// active state unless it is made active
        /// </summary>
        static GameObject CopyAtRest(GameObject src, Transform parent, string motion, bool makeActive)
        {
            var copy = CopyOff(src, makeActive);
            copy.Root.transform.SetParent(parent, false);
            copy.Done();
            SampleRest(copy.Animators, motion);
            Bind(copy);
            return copy.Root;
        }

        /// <summary>
        /// each Animator of a fresh copy (still off) set to its authored rest, whatever pose the copy was taken in: every
        /// clip of its controller sampled at its start, the motion's own clip last, found by its name. Nothing is read from
        /// the game's live target
        /// </summary>
        static void SampleRest(Animator[] animators, string motion)
        {
            string own = motion != null ? Letters(motion) : null;
            foreach (var an in animators)
            {
                if (an == null) continue;
                try
                {
                    var clips = an.runtimeAnimatorController != null ? an.runtimeAnimatorController.animationClips : null;
                    if (clips == null) continue;
                    AnimationClip last = null;
                    foreach (var clip in clips)
                    {
                        if (clip == null) continue;
                        if (own != null && last == null && Letters(clip.name).Contains(own)) { last = clip; continue; }
                        clip.SampleAnimation(an.gameObject, 0f);
                    }
                    if (last != null) last.SampleAnimation(an.gameObject, 0f);
                }
                catch (Exception e) { KitLog.Detail("courses: an animated copy's rest pose: " + e.GetType().Name + ": " + e.Message); }
            }
        }

        /// <summary>each Animator of a placed copy turned back on, bound to the pose it stands in now, and its default state written at time 0 (when it is active; else it binds when it wakes, to that same pose)</summary>
        static void Bind(Copy copy)
        {
            for (int i = 0; i < copy.Animators.Length; i++)
            {
                var an = copy.Animators[i];
                if (an == null) continue;
                an.enabled = copy.Enabled[i];
                if (an.enabled && an.isActiveAndEnabled)
                {
                    an.Rebind();
                    an.Update(0f);
                }
            }
        }

        static string Letters(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s) if (char.IsLetter(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        /// <summary>a plinth's hand panel sends a signal while held, and another when let go</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void WirePlinth(GameObject go, Action held, Action released)
        {
            foreach (var hp in go.GetComponentsInChildren<PracticalChallengeHandPanel>(true))
            {
                if (held != null) hp.OnSuccessfulHold.AddListener(() => held());
                if (released != null) hp.OnSuccessfulDrop.AddListener(() => released());
            }
        }

        /// <summary>a steel of the game: what falls sends its signal once a fall</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int WireSteel(GameObject item, Action fell)
        {
            int n = 0;
            foreach (var pop in item.GetComponentsInChildren<PopTarget>(true))
            {
                pop.OnScoredAction += fell;
                n++;
            }
            return n;
        }

        static FieldInfo popCourseF;

        /// <summary>an item placed under the shell: it belongs to the course, not to the scene's loose items, and its steel answers to the course's runner</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Adopt(GameObject item, Transform parent, Object course)
        {
            item.transform.SetParent(parent, true);
            var root = item.GetComponent<SerializableObjectRoot>();
            if (root != null) root.enabled = false;
            if (popCourseF == null) popCourseF = typeof(PopTarget).GetField("challenge", Any);
            if (popCourseF != null)
                foreach (var pop in item.GetComponentsInChildren<PopTarget>(true)) popCourseF.SetValue(pop, course as PracticalShootingChallenge);
        }


        /// <summary>the animated target's motion starts</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Trigger(GameObject animated, string motion)
        {
            // the Animator is on the game's object inside TubeKit's wrapper (CopyElement)
            var an = animated != null ? animated.GetComponentInChildren<Animator>(true) : null;
            if (an == null) return;
            string trigger = char.ToUpperInvariant(motion[0]) + motion.Substring(1);
            an.SetTrigger(trigger);
        }

        /// <summary>true while the shell's run is on</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Running(Object course) => course is PracticalShootingChallenge c && c != null && c.running;

        /// <summary>
        /// the run fails as a death would fail it: the game's failed card, and its teleport after it. The game's own way
        /// (ChallengeScene.FailChallenge) stops the clock and shows the card, but leaves the course's runner on until the
        /// card is dismissed (a death in this scene reloads it, so the game never needed more). The runner is stopped here
        /// too, as its own EndChallenge and DisableChallenge stop it, so no shot counts on a failed run
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void FailRun(Object course)
        {
            if (course is PracticalShootingChallenge c && c != null) c.running = false;
            var m = Manager();
            if (m != null && m.challengeSceneRunner != null) m.challengeSceneRunner.FailChallenge();
        }

        /// <summary>the player's feet, and the player put at a place facing a way</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void TeleportPlayer(Transform to)
        {
            var p = Singleton<Player>.I;
            if (p != null && to != null) p.Teleport(to.position, to.forward);
        }

        /// <summary>the player's head, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Head()
        {
            var p = Singleton<Player>.I;
            return p != null ? p.Head : null;
        }
    }
}
