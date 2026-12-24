// What the muzzle suites share: the place in the Indoor Range, the level and its reload, spawning, a gun's first barrel
// and its muzzle mount, a device put on and taken off through the game's own attaching, a mount cover's state, a gun
// made ready and fired once, a vault save and load, and pictures. The game's classes are named here only to look at
// what TubeKit made. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitMuzzleTest
{
    public partial class MuzzleTestMod
    {
        partial void AddSuites()
        {
            Mod.SelfTest.Suite("muzzle-unknowns", UnknownsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            Mod.SelfTest.Suite("muzzle", MuzzleSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1800f });
            Mod.SelfTest.Suite("muzzle-covers", CoversSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("muzzle-control", ControlSuite.Run, new SelfTestOptions { TimeLimitSeconds = 600f });
        }
    }

    /// <summary>where a suite works: in front of the player</summary>
    internal sealed class Place
    {
        public Vector3 Head, Fwd, Right;
        public Vector3 Front(float along, float side = 0f, float up = -0.25f) => Head + Fwd * along + Right * side + Vector3.up * up;
        public Quaternion Facing => Quaternion.LookRotation(Fwd, Vector3.up);

        public static Place Now()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var p = new Place { Head = head != null ? head.position : Vector3.up * 1.6f };
            p.Fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (p.Fwd.sqrMagnitude < 0.5f) p.Fwd = Vector3.forward;
            p.Right = Vector3.Cross(Vector3.up, p.Fwd).normalized;
            return p;
        }
    }

    internal static class Kit
    {
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const string Base = "extref://footlong.base/";
        internal const string Narrow = "MuzzleThreaded_Narrow", AkThread = "MountType_AKMuzzleThread";
        /// <summary>the built muzzle mount's object name and save ID (TubeKit's MuzzleMounts)</summary>
        internal const string BuiltName = "TubeKit_MuzzleMount", BuiltSaveId = "TubeKit.MuzzleMount";
        /// <summary>a thread-on suppressor for the narrow, medium, and large pistol threads, wide enough for a 9 mm bullet</summary>
        internal const string Magma = "Suppressor_Magma45";
        /// <summary>the AK thread's suppressor: put on and taken off, never fired from a 9 mm gun (its bore is narrower)</summary>
        internal const string Pbs1 = "Suppressor_PBS1";
        internal const string Choke12 = "Suppressor_Vittra12_10inch";
        /// <summary>a flash hider of the narrow thread, which carries a quick-detach mount, and the suppressor that goes on it</summary>
        internal const string FlashHider = "MuzzleDevice_KM4FlashHider", QdSuppressor = "Suppressor_KNT4";

        internal static TubeMod Mod => MuzzleTestMod.I.Mod;

        /// <summary>the content ID of a package item, or of a game item by its name</summary>
        internal static string Id(string id)
        {
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            var it = MuzzleTestMod.I.Package?.Item(id);
            return it != null ? it.ContentId : Base + id;
        }

        internal static IEnumerator LoadRange(SelfTestRun run, Action<Place> done)
        {
            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            done(Place.Now());
        }

        /// <summary>the same level again: in place when the game reloads it, else by way of the Hub</summary>
        internal static IEnumerator Reload(SelfTestRun run)
        {
            var marker = new GameObject("TubeKit muzzle test scene marker");
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            if (marker != null)
            {
                UnityEngine.Object.Destroy(marker);
                yield return run.ReturnToHub(180f);
                yield return run.LoadLevel(IndoorRange, 360f);
                yield return run.WaitGame(1f);
            }
        }

        /// <summary>a game item or a package item spawned through the game's own spawning, put at a pose, and held still</summary>
        internal static IEnumerator Spawn(SelfTestRun run, string id, Vector3 pos, Quaternion rot, Action<GameObject> done, bool steady = true)
        {
            GameObject g = null;
            yield return run.Spawn(Id(id), pos, x => g = x, 60f);
            if (g != null)
            {
                Put(g, pos, rot);
                if (steady) run.Arms.Steady(g);
            }
            done(g);
        }

        internal static void Put(GameObject g, Vector3 pos, Quaternion rot)
        {
            var rb = g.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = pos; rb.rotation = rot; }
            g.transform.SetPositionAndRotation(pos, rot);
            Physics.SyncTransforms();
        }

        internal static void Remove(params GameObject[] gos)
        {
            foreach (var g in gos) if (g != null) UnityEngine.Object.Destroy(g);
        }

        // ------------------------------------------------------------------------------------------------ the barrel
        internal static Barrel Barrel(GameObject gun)
        {
            var fb = gun != null ? gun.GetComponent<FirearmBase>() : null;
            var bs = fb != null ? fb.GetBarrels() : null;
            return bs != null && bs.Length > 0 ? bs[0] : null;
        }

        internal static AttachmentMount MuzzleMount(GameObject gun) => Barrel(gun)?.muzzleAttachmentMount;

        static string Tail(string id) => id == null ? "(none)" : id.Substring(id.LastIndexOf('/') + 1);

        /// <summary>the mount types of a mount, by their IDs' last part</summary>
        internal static List<string> Types(AttachmentMount m)
        {
            var list = new List<string>();
            if (m == null || m.Mounts == null) return list;
            foreach (var s in m.Mounts)
            {
                string id = null;
                try { id = s?.MountType != null ? s.MountType.RefId.RefId : null; } catch (Exception) { }
                list.Add(Tail(id));
            }
            return list;
        }

        internal static string Describe(AttachmentMount.Mount s)
        {
            string t;
            try { t = s.MountType != null ? Tail(s.MountType.RefId.RefId) : "(no type)"; } catch (Exception e) { t = "(" + e.GetType().Name + ")"; }
            string d = t + " " + s.Shape;
            if (s.IsThreaded) d += $" axis {s.ThreadAxis} length {s.ThreadLength:F2} mm pitch {s.ThreadPitch:F3}";
            return d;
        }

        internal static Attachment AttachmentOf(GameObject go) => go == null ? null : go.GetComponent<Attachment>() ?? go.GetComponentInChildren<Attachment>();

        internal static MuzzleDevice DeviceOf(GameObject go) => go == null ? null : go.GetComponent<MuzzleDevice>() ?? go.GetComponentInChildren<MuzzleDevice>();

        /// <summary>true when the mount takes the device by the game's own fit</summary>
        internal static bool Takes(AttachmentMount mount, GameObject device)
        {
            var att = AttachmentOf(device);
            if (mount == null || att == null) return false;
            try { return mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _); }
            catch (Exception) { return false; }
        }

        /// <summary>an attachment brought to a mount as a hand brings it, its attach point on the mount's first point, and put on</summary>
        internal static string PutOn(Attachment att, AttachmentMount mount)
        {
            if (att == null || mount == null) return "no attachment or no mount";
            if (att.AttachPoints == null || att.AttachPoints.Length == 0) return att.name + " has no attach point";
            var p = att.AttachPoints[0].Point;
            var mp = mount.Mounts != null && mount.Mounts.Length > 0 ? mount.Mounts[0].Point : null;
            var at = mp != null ? mp.WorldPosition(mount.transform) : mount.transform.position;
            var turn = mp != null ? mp.WorldRotation(mount.transform) : mount.transform.rotation;
            var rot = turn * Quaternion.Inverse(p.localRotation);
            Put(att.gameObject, at - rot * p.localPosition, rot);
            if (!mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _)) return $"the mount {mount.name} does not take {att.name}";
            if (!att.TryAttach(mount)) return $"the game did not put {att.name} on {mount.name}";
            if (att.Attached && att.AttachedMountSlot.IsThreaded) att.SetThreaded(0f);
            return att.Attached && att.AttachedMount == mount ? null : $"{att.name} did not stay on {mount.name}";
        }

        /// <summary>the device taken off through the game's own detaching: true when it came off and the mount holds nothing of it</summary>
        internal static bool TakeOff(SelfTestRun run, GameObject device, AttachmentMount mount)
        {
            var att = AttachmentOf(device);
            if (att == null) return false;
            bool off = false;
            try { off = att.Detach(); } catch (Exception e) { run.Log("Detach: " + e.GetType().Name + ": " + e.Message); }
            return off && !att.Attached && (mount == null || !mount.MountedAttachments.Contains(att));
        }

        /// <summary>the detail of a take-off check: whether it was on before, and what holds it now</summary>
        internal static string OffDetail(GameObject device, bool wasOn)
        {
            var att = AttachmentOf(device);
            if (att == null) return "not an attachment";
            return (wasOn ? "it was on" : "it was off already") + ", now " + (att.Attached ? "on " + (att.AttachedMount != null ? att.AttachedMount.name : "a mount") : "off");
        }

        // ------------------------------------------------------------------------------------------------ the shot
        /// <summary>
        /// what a player notices of a device on the muzzle: the barrel's last muzzle is the device, the shot's place (the
        /// barrel's MuzzleTransform) is the device's muzzle, its properties are in the barrel's, and its mass counts
        /// </summary>
        internal static void DeviceIsTheMuzzle(SelfTestRun run, string label, GameObject gun, GameObject device)
        {
            var b = Barrel(gun);
            var dev = DeviceOf(device);
            if (!run.Check(label + ": the gun has a barrel and the device is a muzzle device", b != null && dev != null)) return;
            float gap = dev.MuzzleTransform != null ? (b.MuzzleTransform.position - dev.MuzzleTransform.position).magnitude : float.MaxValue;
            var att = dev.Attachment;
            float home = att != null && att.Attached && att.AttachedMountSlot.IsThreaded ? att.ThreadedTurns : 0f;
            // the barrel puts the shot where the device's muzzle is when it is screwed home (Barrel.UpdateMuzzles takes the
            // device's mounted pose), so the device is checked screwed home first: 0 turns still to go
            run.Check(label + ": the device is screwed home", home == 0f, home == 0f ? "home" : $"{home:F2} turns still to go");
            run.Check(label + ": the barrel's last muzzle is the device, and the shot leaves from the device's muzzle (within 2 mm)",
                      b.LastMuzzle == dev && gap < 0.002f, $"last muzzle {(b.LastMuzzle != null ? b.LastMuzzle.name : "none")}, {gap * 1000f:F1} mm from the device's muzzle");
            run.Check(label + ": the device's sound and flash properties are the barrel's", b.MuzzleProperties.Contains(dev.MuzzleProperties) && b.HasMuzzle,
                      $"{b.MuzzleProperties.Length} properties, has a muzzle {b.HasMuzzle}");
            run.Check(label + ": the device's mass counts toward the gun's", b.AttachedMassGrams > 0f, $"{b.AttachedMassGrams:F0} g");
        }

        /// <summary>the barrel with nothing on: the shot leaves from the bare muzzle again</summary>
        internal static void BareMuzzle(SelfTestRun run, string label, GameObject gun)
        {
            var b = Barrel(gun);
            if (b == null) return;
            float gap = (b.MuzzleTransform.position - b.muzzle.position).magnitude;
            run.Check(label + ": no device left, the shot leaves from the bare muzzle", b.LastMuzzle == null && gap < 0.0005f && b.AttachedMassGrams == 0f,
                      $"last muzzle {(b.LastMuzzle != null ? b.LastMuzzle.name : "none")}, {gap * 1000f:F2} mm from the muzzle, {b.AttachedMassGrams:F0} g on it");
        }

        /// <summary>the gun made ready with its template's magazine and round, then one shot: the device takes part in it</summary>
        internal static IEnumerator FireOnce(SelfTestRun run, Place place, string label, GameObject gun, string template, GameObject device)
        {
            var arms = run.Arms;
            string magId = arms.MagazineFor(template), roundId = arms.RoundFor(template);
            if (!run.Check(label + ": the catalog has the template's magazine and round", magId != null && roundId != null, $"magazine {magId ?? "none"}, round {roundId ?? "none"}")) yield break;
            GameObject mag = null;
            yield return Spawn(run, magId, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            bool seated = false, chambered = false, semi = false;
            int held = mag != null ? arms.Fill(mag, roundId, 3) : 0;
            if (mag != null) yield return arms.Insert(gun, mag, ok => seated = ok);
            yield return arms.Chamber(gun, ok => chambered = ok);
            yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            if (!run.Check(label + ": ready to fire", held == 3 && seated && chambered && semi, $"magazine holds {held}, seated {seated}, chambered {chambered}, semi {semi}"))
            {
                Remove(mag);
                yield break;
            }
            var dev = DeviceOf(device);
            var b = Barrel(gun);
            int used = 0;
            Action<Barrel> seen = x => { if (x == b) used++; };
            if (dev != null) dev.OnShot += seen;
            ShotReport r = null;
            yield return arms.Fire(gun, 1, x => r = x);
            if (dev != null) dev.OnShot -= seen;
            run.Log(label + ": " + r);
            run.Check(label + ": one shot fired", r != null && r.ShotsFired == 1 && r.Problem == null, r != null ? r.ToString() : "no report");
            if (dev != null)
                run.Check(label + ": the device took part in the shot (its sound and flash)", used == 1, used + " time(s)");
            if (device != null)
            {
                var att = AttachmentOf(device);
                run.Check(label + ": the device is still on after the shot", att != null && att.Attached && att.AttachedMount != null, att != null && att.Attached ? "on" : "off");
            }
            GameObject back = null;
            yield return arms.Release(gun, m => back = m);
            Remove(mag, back);
        }

        // ------------------------------------------------------------------------------------------------ mount covers
        /// <summary>the node of the gun of that name, its renderers drawn or not, or null when it has none</summary>
        internal static bool? Drawn(GameObject gun, string node)
        {
            var t = gun != null ? gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == node) : null;
            if (t == null) return null;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return null;
            return rs.All(r => r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy);
        }

        internal static void Cover(SelfTestRun run, string label, GameObject gun, string node, bool drawn)
        {
            var d = Drawn(gun, node);
            run.Check($"{label}: {node} is {(drawn ? "drawn" : "hidden")}", d == drawn, d == null ? "no such node with a renderer" : d.Value ? "drawn" : "hidden");
        }

        // ------------------------------------------------------------------------------------------------ saving
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        static Type T(string name) => KitDll.GetType("TubeKit.Backend." + name);
        static void Call(string type, string method, params object[] args) =>
            T(type).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);

        /// <summary>null when the game's data folder is the runner's private one, else why saving is not allowed</summary>
        internal static string SafeFolder(SelfTestRun run)
        {
            try
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                string unity = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/');
                if (!RecompPaths.Redirected) return "the game's data folder is not redirected";
                if (!string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase)) return $"the data folder {pdp} is not the runner's {want}";
                if (string.Equals(pdp, unity, StringComparison.OrdinalIgnoreCase)) return "the data folder is the player's own";
                return null;
            }
            catch (Exception e) { return "the data folder cannot be read (" + e.GetType().Name + ": " + e.Message + ")"; }
        }

        /// <summary>
        /// the object saved as a vault object as the vault page saves it, the level cleared, and the entry loaded back as the
        /// page's Load does. done gets what came back (null when nothing did)
        /// </summary>
        internal static IEnumerator SaveAndLoad(SelfTestRun run, Place place, string label, GameObject go, Action<GameObject[]> done)
        {
            string why = SafeFolder(run);
            if (!run.Check(label + ": the game's data folder is the runner's private one, so saving is allowed", why == null, why ?? "private"))
            {
                done(null);
                yield break;
            }
            string name = "TubeKitMuzzleTest_" + System.Text.RegularExpressions.Regex.Replace(label, "[^A-Za-z0-9]+", "_");
            string error = null;
            try { Call("SaveSwitch", "TurnOnForTests"); } catch (Exception e) { error = "turning TubeKit's saves on: " + e.GetType().Name + ": " + e.Message; }
            if (error == null)
            {
                Call("SaveForms", "VaultIn");
                try
                {
                    var state = ObjectSerialization.SaveObjectState(go);
                    if (state == null) error = "the game found nothing to save";
                    else VaultSystem.SaveObject(state, name);
                }
                catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
                finally { Call("SaveForms", "VaultOut", new object[] { null }); }
            }
            run.Check(label + ": saved as a vault object", error == null, error ?? name);
            if (error != null) { done(null); yield break; }
            run.ClearEverything();
            yield return run.WaitGame(1f);
            GameObject[] got = null;
            try { got = ObjectSerialization.RestoreObjects(VaultSystem.GetSavedObject(name), place.Front(0.8f), place.Facing); }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            yield return run.WaitGame(1f);
            run.Check(label + ": loaded back from the vault", error == null && got != null && got.Length > 0,
                      error ?? (got == null ? "nothing" : string.Join(", ", got.Where(g => g != null).Select(g => g.name).ToArray())));
            try { VaultSystem.DeleteSavedObject(name); } catch (Exception) { }
            done(error == null ? got : null);
        }

        // ------------------------------------------------------------------------------------------------ pictures
        /// <summary>a picture of the gun's muzzle end, from the side and a little above</summary>
        internal static IEnumerator Picture(SelfTestRun run, string name, GameObject gun)
        {
            if (gun == null) yield break;
            var b = Barrel(gun);
            var t = gun.transform;
            var at = b != null && b.muzzle != null ? b.muzzle.position - t.forward * 0.04f : t.position;
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var side = head != null ? Vector3.Cross(Vector3.up, (t.position - head.position).normalized).normalized : t.right;
            if (side.sqrMagnitude < 0.5f) side = t.right;
            yield return run.Picture(name, at - side * 0.35f + Vector3.up * 0.08f, at, 35f);
            run.Check("picture " + name + " is not black", run.LastPictureBrightness > 5f, "brightness " + run.LastPictureBrightness.ToString("F1"));
        }
    }
}
