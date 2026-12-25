// Suite "saves", stage 1 of mod items in saves: the restore guards and the backup copy (src\Items\Backend\Saves). A save
// that names an item that is not installed loads without it, everything else as saved, and nothing throws.
//
// It works only after it checked that the game's data folder is the runner's private one (<output folder>\userdata,
// from -recomp-userdata). Otherwise it restores and writes nothing and says why.
//
//   guards      the features are on
//   a gun       a game M4A1 with a laser on its top rail, a magazine of rounds, and a round chambered, saved by the game
//   unchanged   its save restores as it was, and the guards do nothing to it
//   unknown     copies of its save in which one part names an ID that does not exist: the magazine, the laser, the gun
//               itself, a round in the magazine, the chambered round, and the laser as a removed Quest mod's item. Each
//               loads with no exception and no empty entry, the rest as saved, the parts held by the missing gun loose,
//               and the game's own saved group unchanged by the load
//   mount       the laser's rail renamed to one the gun does not have (a rail a template gun had when it was saved and
//               does not have now): the laser comes out loose, not stuck to the gun
//   holders     a hand, a pocket of the player's, and a storage grid of the level (when it has one) restoring a group
//               with an unknown part
//   backups     after such a load the next write of a profile file is preceded by one copy of the profile folder in
//               TubeKit\Backups, a second write makes no second copy, and a Load from the vault page makes none
//
// After the run, tests\saves\check_saves.py reads <output folder>\userdata. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.FirearmModules;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitSavesTest
{
    public partial class SavesTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("saves", SavesSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900 });
            Mod.SelfTest.Suite("saves-vault", VaultSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200 });
            Mod.SelfTest.Suite("saves-missing", MissingSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900 });
            Mod.SelfTest.Suite("hub-missing", HubMissingSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900 });
            Mod.SelfTest.Suite("saves-switch", SwitchSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200 });
            Mod.SelfTest.Suite("saves-switch-restart", SwitchSuite.Restart, new SelfTestOptions { TimeLimitSeconds = 1200 });
            DesktopHands.InstallFor(ModInfo.Guid, "saves-missing");
        }
    }

    internal static class SavesSuite
    {
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        const string Missing = "extref://tubekit.test.missing/Item/";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        internal static SelfTestRun R;
        static readonly List<GameObject> Made = new List<GameObject>();
        static Type guards, backups;

        // ------------------------------------------------------------------------------------------------ helpers
        static object Kit(Type t, string name) => t?.GetField(name, Any)?.GetValue(null);
        static int Count(string name) => Kit(guards, name) is int n ? n : -1;
        static List<string> LastUnknown() => Kit(guards, "LastUnknown") as List<string> ?? new List<string>();
        static List<string> Backups() => new List<string>((Kit(backups, "Made") as List<string>) ?? new List<string>());

        static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(name, Any);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            }
            return null;
        }

        static Vector3 Spot(float right, float up = 1.2f, float ahead = 1.3f)
        {
            var p = Singleton<Player>.I != null ? Singleton<Player>.I.transform : null;
            if (p == null) return new Vector3(right, up, ahead);
            var fwd = p.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            return p.position + fwd * ahead + Vector3.Cross(Vector3.up, fwd) * right + Vector3.up * up;
        }

        static IEnumerator Spawn(string id, Vector3 at, Action<GameObject> got)
        {
            GameObject g = null;
            yield return R.Spawn(id, at, x => g = x);
            if (g != null) { Made.Add(g); R.Arms.Steady(g); }
            got(g);
        }

        static void Clear()
        {
            foreach (var g in Made) if (g != null) UnityEngine.Object.Destroy(g);
            Made.Clear();
        }

        static readonly List<string> heard = new List<string>();
        static int exceptions;
        static void OnLog(string text, string stack, LogType type)
        {
            if (type != LogType.Exception) return;
            exceptions++;
            if (heard.Count < 6) heard.Add(text.Length > 200 ? text.Substring(0, 200) : text);
        }
        static void Listen() { heard.Clear(); exceptions = 0; Application.logMessageReceived += OnLog; }
        static string Heard() { Application.logMessageReceived -= OnLog; return exceptions == 0 ? "no exception logged" : exceptions + " exception(s) logged: " + string.Join(" || ", heard); }

        static string Short(Exception e)
        {
            var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            return inner.GetType().Name + ": " + inner.Message;
        }

        static int Rounds(Magazine m, out int nulls)
        {
            nulls = 0;
            var list = m != null ? F(m.RoundHolder, "_rounds") as IList : null;
            if (list == null) return -1;
            foreach (var x in list) if (x == null) nulls++;
            return list.Count;
        }

        /// <summary>
        /// the round in the gun's first chamber: its barrel's chamber (Chamber is a plain class of the barrel, not a
        /// component, so it is read through SelfLoadingFirearm.GetBarrel), "empty", or "no chamber"
        /// </summary>
        static string Chambered(GameObject gun)
        {
            var slf = gun != null ? gun.GetComponent<SelfLoadingFirearm>() : null;
            var ch = slf != null ? slf.GetBarrel(0)?.chamber : null;
            if (ch == null) return "no chamber";
            RoundData r = null;
            try { r = ch.Loaded() ? ch.LoadedRound() : null; } catch (Exception) { }
            return r == null ? "empty" : (r.def != null ? r.def.RefId.RefId : "no def");
        }

        static bool Affixed(GameObject g)
        {
            var v = g != null ? g.GetComponent<VirtualRigidbody>() : null;
            return v != null && v.affixedBodies != null && v.affixedBodies.Count > 0;
        }

        /// <summary>what a restore gave back, in one line</summary>
        static string Describe(GameObject[] got)
        {
            if (got == null) return "no array";
            var parts = new List<string>();
            foreach (var g in got)
            {
                if (g == null) { parts.Add("null"); continue; }
                string s = g.name;
                var well = g.GetComponentInChildren<MagazineWell>(true);
                if (well != null) s += ", magazine " + (well.CurrentMagazine != null ? "in its well" : "none") + ", chamber " + Chambered(g);
                var mag = g.GetComponent<Magazine>();
                if (mag != null) { int n = Rounds(mag, out int nulls); s += $", {n} rounds ({nulls} empty)"; }
                var att = g.GetComponent<Attachment>();
                if (att != null) s += att.AttachedMount != null ? ", on " + att.AttachedMount.name : ", on no mount";
                if (Affixed(g)) s += ", affixed";
                parts.Add("[" + s + "]");
            }
            return got.Length + " object(s): " + string.Join(" ", parts);
        }

        sealed class Result
        {
            internal GameObject[] Got;
            internal string Exception = "none";
            internal bool StateUnchanged;
            internal string Log;
            internal GameObject Gun => Got?.FirstOrDefault(g => g != null && g.GetComponentInChildren<MagazineWell>(true) != null && g.GetComponent<Magazine>() == null);
            internal GameObject Laser => Got?.FirstOrDefault(g => g != null && g.GetComponent<Attachment>() != null);
            internal GameObject Mag => Got?.FirstOrDefault(g => g != null && g.GetComponent<Magazine>() != null);
            internal bool NoNulls => Got != null && Got.All(g => g != null);
        }

        /// <summary>the saved group read as a game file is, restored by the game's call; the group itself compared before and after</summary>
        static Result Restore(string label, string json, Vector3 at)
        {
            var r = new Result();
            Listen();
            try
            {
                var state = JsonConvert.DeserializeObject<CompoundObjectState>(json);
                string before = Shape(state);
                r.Got = ObjectSerialization.RestoreObjects(state, at, Quaternion.identity);
                r.StateUnchanged = Shape(state) == before;
            }
            catch (Exception e) { r.Exception = Short(e); }
            r.Log = Heard();
            if (r.Got != null) foreach (var g in r.Got) if (g != null) Made.Add(g);
            R.Log($"restore {label}: exception {r.Exception}; {Describe(r.Got)}; {r.Log}; unknown {string.Join(", ", LastUnknown().ToArray())}");
            return r;
        }

        /// <summary>what the guards could change in a saved group: its objects, their components, and its affixments</summary>
        static string Shape(CompoundObjectState s)
        {
            var parts = new List<string>();
            foreach (var o in s.Objects)
                parts.Add(o == null ? "null" : o.ItemDef.RefId + "(" + string.Join(",", (o.Components ?? new CompoundObjectState.ComponentState[0]).Select(c => c == null ? "null" : c.Id).ToArray()) + ")");
            foreach (var a in s.Affixments) parts.Add("[" + string.Join(",", (a.ObjectIndices ?? new int[0]).Select(i => i.ToString()).ToArray()) + "]");
            return string.Join(" ", parts);
        }

        static string Swap(string json, Func<JObject, JToken> pick, string to)
        {
            var jo = JObject.Parse(json);
            var tok = pick(jo);
            if (!(tok is JValue v) || v.Type != JTokenType.String) return null;
            v.Value = to;
            return jo.ToString(Formatting.None);
        }

        static JToken ObjectId(JObject jo, Func<string, bool> match) =>
            ((JArray)jo["Objects"]).Select(o => o["ItemDef"]).FirstOrDefault(t => t != null && t.Type == JTokenType.String && match((string)t));

        static JToken FirstPath(JObject jo, Func<string, bool> pathMatch) =>
            jo.Descendants().FirstOrDefault(t => t is JValue v && v.Type == JTokenType.String && ((string)v).StartsWith("extref://") && pathMatch(v.Path));

        internal static string SafeFolder(SelfTestRun run)
        {
            try
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                string unity = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/');
                var args = Environment.GetCommandLineArgs();
                int i = Array.FindIndex(args, a => string.Equals(a, RecompPaths.UserDataArg, StringComparison.OrdinalIgnoreCase));
                string arg = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]).TrimEnd('\\', '/') : null;
                if (!RecompPaths.Redirected) return "the game's data folder is not redirected";
                if (arg == null) return "the game was not started with " + RecompPaths.UserDataArg;
                if (!string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase) || !string.Equals(pdp, arg, StringComparison.OrdinalIgnoreCase))
                    return $"the data folder {pdp} is not the runner's {want}";
                if (string.Equals(pdp, unity, StringComparison.OrdinalIgnoreCase)) return "the data folder is the player's own";
                return null;
            }
            catch (Exception e) { return "the data folder cannot be read (" + Short(e) + ")"; }
        }

        // ------------------------------------------------------------------------------------------------ the suite
        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: restoring and writing are allowed", why == null, why ?? RecompPaths.PersistentDataPath);
            if (why != null) { run.Log("saves: nothing restored or written. " + why); yield break; }

            run.Stage("guards", 30f);
            var kit = typeof(TubeMod).Assembly;
            guards = kit.GetType("TubeKit.Backend.SaveGuards");
            backups = kit.GetType("TubeKit.Backend.SaveBackups");
            var fs = new[] { Kit(guards, "Status"), Kit(guards, "Rounds"), Kit(backups, "Status") }.Select(x => x as Feature).ToArray();
            run.Check("the restore guards, the round guard, and the backups are on", fs.All(f => f != null && f.IsAvailable),
                      string.Join("; ", fs.Select(f => f == null ? "missing" : f.Name + " " + f.State + (f.Reason != null ? " (" + f.Reason + ")" : "")).ToArray()));
            if (fs.Any(f => f == null || !f.IsAvailable)) yield break;

            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();
            yield return run.WaitGame(0.5f);

            string full = null;
            yield return run.Guard("a gun", AGun(s => full = s));
            if (full == null) yield break;
            yield return run.Guard("unchanged and unknown", Unknown(full));
            yield return run.Guard("mount", Mount(full));
            yield return run.Guard("holders", Holders(full));
            yield return run.Guard("backups", BackupSteps(full));
            Clear();
        }

        // ------------------------------------------------------------------------------------------------ the gun
        internal static IEnumerator AGun(Action<string> done)
        {
            R.Stage("a game gun with a laser, a magazine, and a chambered round", 120f);
            GameObject gun = null, laser = null, mag = null;
            yield return Spawn("M4A1", Spot(0f), g => gun = g);
            yield return Spawn("Laser_Nstar", Spot(0.4f), g => laser = g);
            string magId = R.Arms.MagazineFor("M4A1");
            string roundId = R.Arms.RoundFor(magId ?? "M4A1");
            if (magId != null) yield return Spawn(magId, Spot(-0.4f), g => mag = g);
            if (!R.Check("the M4A1, the laser, and a magazine spawned", gun != null && laser != null && mag != null, $"magazine {magId}, round {roundId}")) yield break;
            yield return R.WaitGame(0.3f);
            bool on = false;
            var att = laser.GetComponent<Attachment>();
            foreach (var m in gun.GetComponentsInChildren<AttachmentMount>(true))
            {
                foreach (float pos in new[] { 0.5f, 0.25f, 0.75f })
                {
                    try { on = att.DirectAttach(m, 0, 0, pos, false, 0f); } catch (Exception e) { R.Log("DirectAttach: " + Short(e)); }
                    if (on) break;
                }
                if (on) break;
            }
            R.Arms.Fill(mag, roundId);
            bool inserted = false, chambered = false;
            yield return R.Arms.Insert(gun, mag, x => inserted = x);
            yield return R.Arms.Chamber(gun, x => chambered = x);
            yield return R.WaitGame(0.5f);
            string json = null;
            try { json = JsonConvert.SerializeObject(ObjectSerialization.SaveObjectState(gun)); } catch (Exception e) { R.Log("saving the gun: " + Short(e)); }
            R.Check("the gun is saved with the laser on a rail, the magazine in, and a round chambered",
                    on && inserted && chambered && json != null && JObject.Parse(json)["Objects"].Count() == 3,
                    $"laser on {on}, inserted {inserted}, chambered {chambered}, {(json == null ? "no save" : json.Length + " characters")}");
            if (json != null) File.WriteAllText(Path.Combine(R.OutputFolder, "saves_gun.json"), JToken.Parse(json).ToString(Formatting.Indented));
            Clear();
            yield return R.WaitGame(0.3f);
            done(json);
        }

        // ------------------------------------------------------------------------------------------------ unchanged and unknown
        static IEnumerator Unknown(string full)
        {
            R.Stage("a known save, and saves with an unknown part", 240f);
            int full0 = JObject.Parse(full).SelectToken("Objects")
                .SelectMany(o => o.SelectTokens("Components[*].State.LoadedRounds[*]")).Count();
            int g0 = Count("Guarded"), l0 = Count("Loosened");
            var r = Restore("as saved", full, Spot(0f, 1.2f, 2.4f));
            R.Check("as saved: the gun with the laser on its rail and the magazine in its well, and the guards did nothing",
                    r.Exception == "none" && r.NoNulls && r.Got.Length == 3 && r.Laser != null && r.Laser.GetComponent<Attachment>().AttachedMount != null &&
                    r.Gun != null && r.Gun.GetComponentInChildren<MagazineWell>(true).CurrentMagazine != null && Chambered(r.Gun).StartsWith("extref://") &&
                    Count("Guarded") == g0 && Count("Loosened") == l0,
                    $"{r.Exception}; {Describe(r.Got)}; guarded {Count("Guarded") - g0}, loosened {Count("Loosened") - l0}");
            yield return R.WaitGame(0.5f);
            Clear();

            // the magazine unknown: the gun and the laser on it
            var v = Swap(full, jo => ObjectId(jo, id => id.Contains("Mag")), Missing + "magazine");
            r = Restore("the magazine unknown", v, Spot(-0.8f, 1.2f, 2.4f));
            R.Check("the magazine unknown: no exception, the gun with the laser on its rail, no empty entry, named in the log line",
                    r.Exception == "none" && r.NoNulls && r.Got.Length == 2 && r.Laser != null && r.Laser.GetComponent<Attachment>().AttachedMount != null &&
                    LastUnknown().Contains(Missing + "magazine") && r.StateUnchanged,
                    $"{r.Exception}; {Describe(r.Got)}; the saved group unchanged {r.StateUnchanged}");
            yield return R.WaitGame(0.5f);
            Clear();

            // the laser unknown, then as a removed Quest mod's item (the game's own module)
            foreach (var (label, id) in new[] { ("the laser unknown", Missing + "laser"), ("the laser as a removed Quest mod's item", "extref://footlong.base/Mod_TubeKitTestRemoved") })
            {
                v = Swap(full, jo => ObjectId(jo, x => x.Contains("Laser")), id);
                r = Restore(label, v, Spot(0f, 1.2f, 2.4f));
                R.Check(label + ": no exception, the gun with its magazine in the well and the round chambered",
                        r.Exception == "none" && r.NoNulls && r.Got.Length == 2 && r.Gun != null && r.Gun.GetComponentInChildren<MagazineWell>(true).CurrentMagazine != null &&
                        Chambered(r.Gun).StartsWith("extref://") && LastUnknown().Contains(id) && r.StateUnchanged,
                        $"{r.Exception}; {Describe(r.Got)}");
                yield return R.WaitGame(0.5f);
                Clear();
            }

            // the gun itself unknown: what it held comes out loose
            l0 = Count("Loosened");
            v = Swap(full, jo => ((JArray)jo["Objects"])[0]["ItemDef"], Missing + "gun");
            r = Restore("the gun unknown", v, Spot(0.8f, 1.2f, 2.4f));
            yield return R.WaitGame(0.3f);
            R.Check("the gun unknown: no exception, the laser and the magazine loose, no empty entry, the saved group unchanged",
                    r.Exception == "none" && r.NoNulls && r.Got.Length == 2 && r.Laser != null && r.Mag != null &&
                    r.Laser.GetComponent<Attachment>().AttachedMount == null && !Affixed(r.Laser) && !Affixed(r.Mag) && r.StateUnchanged,
                    $"{r.Exception}; {Describe(r.Got)}; loosened {Count("Loosened") - l0}; unchanged {r.StateUnchanged}");
            Clear();

            // a round in the magazine unknown: one round fewer, no empty slot
            int d0 = Count("RoundsDropped");
            v = Swap(full, jo => FirstPath(jo, p => p.Contains("LoadedRounds")), Missing + "round");
            r = Restore("a round in the magazine unknown", v, Spot(0f, 1.2f, 2.4f));
            int n = Rounds(r.Mag != null ? r.Mag.GetComponent<Magazine>() : null, out int nulls);
            R.Check("a round in the magazine unknown: no exception, one round fewer and no empty slot, the round named",
                    r.Exception == "none" && r.Got != null && r.Got.Length == 3 && n == full0 - 1 && nulls == 0 && Count("RoundsDropped") == d0 + 1 && LastUnknown().Contains(Missing + "round"),
                    $"{r.Exception}; {n} of {full0} rounds, {nulls} empty; dropped {Count("RoundsDropped") - d0}; {r.Log}");
            yield return R.WaitGame(0.5f);
            Clear();

            // the chambered round unknown: the chamber empty
            v = Swap(full, jo => FirstPath(jo, p => p.Contains("LoadedRound") && !p.Contains("LoadedRounds")), Missing + "chambered");
            r = Restore("the chambered round unknown", v, Spot(0f, 1.2f, 2.4f));
            R.Check("the chambered round unknown: no exception, everything else as saved, the chamber empty, the round named",
                    r.Exception == "none" && r.NoNulls && r.Got.Length == 3 && r.Gun != null && Chambered(r.Gun) == "empty" &&
                    r.Laser != null && r.Laser.GetComponent<Attachment>().AttachedMount != null && LastUnknown().Contains(Missing + "chambered"),
                    $"{r.Exception}; {Describe(r.Got)}");
            yield return R.WaitGame(0.5f);
            Clear();
        }

        // ------------------------------------------------------------------------------------------------ mount
        static IEnumerator Mount(string full)
        {
            R.Stage("a rail the gun does not have now", 60f);
            var jo = JObject.Parse(full);
            JObject rail = null;
            foreach (var c in jo.SelectTokens("Objects[*].Components[*]").OfType<JObject>())
                if (c["State"]?["AttachedObjects"] is JArray a && a.Count > 0) { rail = c; break; }
            if (!R.Check("the gun's save names the rail that holds the laser", rail != null)) yield break;
            string was = (string)rail["Id"];
            rail["Id"] = "TubeKitTestNoSuchRail";
            int l0 = Count("Loosened"), g0 = Count("Guarded");
            var r = Restore("the laser's rail gone", jo.ToString(Formatting.None), Spot(0f, 1.2f, 2.4f));
            yield return R.WaitGame(0.3f);
            R.Check($"the laser's rail ({was}) gone: no exception, the laser loose, the magazine in the gun",
                    r.Exception == "none" && r.NoNulls && r.Got.Length == 3 && r.Laser != null && r.Laser.GetComponent<Attachment>().AttachedMount == null &&
                    !Affixed(r.Laser) && r.Gun != null && r.Gun.GetComponentInChildren<MagazineWell>(true).CurrentMagazine != null && Count("Guarded") == g0,
                    $"{r.Exception}; {Describe(r.Got)}; loosened {Count("Loosened") - l0}");
            Clear();
        }

        // ------------------------------------------------------------------------------------------------ holders
        static IEnumerator Holders(string full)
        {
            R.Stage("a hand, a pocket, and a storage grid", 120f);
            var player = Singleton<Player>.I;
            string gunGone = Swap(full, jo => ((JArray)jo["Objects"])[0]["ItemDef"], Missing + "gun");
            string laserGone = Swap(full, jo => ObjectId(jo, x => x.Contains("Laser")), Missing + "laser");

            // a hand holding a group whose first object is unknown (the game stopped the player's restore there)
            string ex = "none";
            Listen();
            try { player.RestoreHolding(Footlong.Input.XRHand.Right, new SavedPlayerState.SavedHoldingInHand { State = JsonConvert.DeserializeObject<CompoundObjectState>(gunGone) }); }
            catch (Exception e) { ex = Short(e); }
            yield return R.WaitGame(0.5f);
            string log = Heard();
            var held = player.RightInteractionHand.HoldingInteractable;
            R.Log($"a hand restoring a group whose first object is unknown: exception {ex}; it holds {(held != null ? held.name : "nothing")}; {log}");
            R.Check("a hand restoring a group whose first object is unknown: no exception", ex == "none" && !log.Contains("exception(s)"), ex + "; " + log);
            if (held != null) Made.Add(held.gameObject);
            try { player.RightInteractionHand.ForceDrop(); } catch (Exception) { }
            yield return R.WaitGame(0.3f);
            Clear();

            // a pocket of the player's
            Pocket pocket = null;
            try { pocket = player.pockets.AllPockets().FirstOrDefault(p => p != null && !p.virtualPocket && p.isActiveAndEnabled && !p.Occupied); }
            catch (Exception e) { R.Log("the player's pockets: " + Short(e)); }
            if (pocket == null) R.Log("no empty pocket of the player's: the pocket is not tried");
            else
            {
                ex = "none";
                Listen();
                try
                {
                    var st = new Pocket.SavedState { contents = JsonConvert.DeserializeObject<CompoundObjectState>(laserGone), targetAlignRot = Quaternion.identity, targetAlignScl = 1f };
                    pocket.RestoreState(new SaveStateContext(new[] { pocket.gameObject }), st);
                }
                catch (Exception e) { ex = Short(e); }
                yield return R.WaitGame(0.5f);
                log = Heard();
                var stored = pocket.Occupied ? pocket.GetMainStored() : null;
                R.Log($"the pocket {pocket.name} restoring a group with an unknown laser: exception {ex}; it holds {(stored != null ? stored.name : "nothing")}; {log}");
                R.Check("a pocket restoring a group with an unknown part: no exception", ex == "none" && !log.Contains("exception(s)"), ex + "; " + log);
                if (stored != null)
                {
                    try { pocket.Remove(stored); } catch (Exception) { }
                    UnityEngine.Object.Destroy(stored.gameObject);
                }
            }

            // a storage grid of the level
            var grid = UnityEngine.Object.FindObjectsByType<GridStorage>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(g => g != null && g.isActiveAndEnabled);
            if (grid == null) R.Log("the level has no storage grid: the grid is not tried");
            else
            {
                ex = "none";
                Listen();
                try
                {
                    var c = JsonConvert.DeserializeObject<CompoundObjectState>(laserGone);
                    var size = new Vector2Int(Mathf.Min(Mathf.Max(1, c.GridSize.x), grid.GridSize.x), Mathf.Min(Mathf.Max(1, c.GridSize.y), grid.GridSize.y));
                    var st = new GridStorage.SavedState { gridSize = grid.GridSize };
                    st.items.Add(new GridStorage.SavedState.SavedItem { contents = c, rectMin = Vector2Int.zero, rectSize = size, position = Vector3.zero, rotation = Quaternion.identity });
                    grid.RestoreState(st);
                }
                catch (Exception e) { ex = Short(e); }
                yield return R.WaitGame(0.5f);
                log = Heard();
                R.Log($"the grid {grid.name} restoring a group with an unknown laser: exception {ex}; {log}");
                R.Check("a storage grid restoring a group with an unknown part: no exception", ex == "none" && !log.Contains("exception(s)"), ex + "; " + log);
                try { grid.RestoreState(new GridStorage.SavedState { gridSize = grid.GridSize }); } catch (Exception) { }
            }
            R.ClearEverything();
            yield return R.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ backups
        static void WriteProfile()
        {
            var data = SaveManager.CurrentProfile.GetOrCreateComponent<InventoryManager.InventorySaveData>("footlong.base", "Inventory");
            data.SaveImmediate();
        }

        static IEnumerator BackupSteps(string full)
        {
            R.Stage("the backup before a save that drops something", 60f);
            string laserGone = Swap(full, jo => ObjectId(jo, x => x.Contains("Laser")), Missing + "laser");
            // the earlier stages' loads left parts out too: the first write takes that copy (said in the log), then a write
            // with nothing left out since must make none
            string ex = "none";
            var bp = Backups();
            try { WriteProfile(); } catch (Exception e) { ex = Short(e); }
            R.Log($"the first profile write after the earlier stages: {Backups().Count - bp.Count} copy(ies)");
            var b0 = Backups();
            try { WriteProfile(); } catch (Exception e) { ex = Short(e); }
            R.Check("a profile write with nothing left out since the last one makes no copy", ex == "none" && Backups().Count == b0.Count,
                    $"{ex}; {Backups().Count - b0.Count} copy(ies)");

            Restore("a load that leaves the laser out", laserGone, Spot(0f, 1.2f, 2.4f));
            ex = "none";
            try { WriteProfile(); } catch (Exception e) { ex = Short(e); }
            var b1 = Backups();
            string made = b1.Count > b0.Count ? b1[b1.Count - 1] : null;
            string root = Path.GetFullPath(Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Backups"));
            string profile = made != null ? Path.Combine(made, "SaveData", "Profile" + SaveIndex()) : null;
            int files = profile != null && Directory.Exists(profile) ? Directory.GetFiles(profile, "*", SearchOption.AllDirectories).Length : 0;
            R.Check("the next profile write after it is preceded by one copy of the profile folder in TubeKit\\Backups",
                    ex == "none" && made != null && Path.GetFullPath(made).StartsWith(root, StringComparison.OrdinalIgnoreCase) && files > 0,
                    $"{ex}; {(made ?? "no copy")}; {files} file(s)");

            try { WriteProfile(); } catch (Exception e) { ex = Short(e); }
            R.Check("a second write makes no second copy", Backups().Count == b1.Count, (Backups().Count - b1.Count) + " more");

            // a Load from the vault page changes no profile file: no copy
            var page = UnityEngine.Object.FindObjectsByType<VaultListItemSpawnerPage>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p != null && p.gameObject.scene.isLoaded);
            if (page == null) R.Log("no vault page in the level: the vault Load is not tried");
            else
            {
                ex = "none";
                try { page.LoadObject(JsonConvert.DeserializeObject<CompoundObjectState>(laserGone)); } catch (Exception e) { ex = Short(e); }
                yield return R.WaitGame(0.5f);
                try { WriteProfile(); } catch (Exception e) { ex += "; write " + Short(e); }
                R.Check("a Load from the vault page that leaves the laser out makes no copy at the next write", ex == "none" && Backups().Count == b1.Count, ex);
            }
            R.ClearEverything();
            yield return R.WaitGame(0.3f);
        }

        static int SaveIndex()
        {
            var sm = typeof(SaveManager);
            return sm.GetField("_currentProfileIndex", Any)?.GetValue(null) is int i ? i : 0;
        }
    }
}
