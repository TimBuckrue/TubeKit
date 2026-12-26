// Suite "templates-melee": format 10's melee weapons (items\melee), each against the game's own as the control.
//   TestKnife     on KitchenKnife: the template's renderers off, blade 0's frame on the node Blade, its length and
//                 sharpness set, its colliders the node Edge's, the blunt parts' the other node colliders, the blunt
//                 damage set, and the grab points moved so the first sits on the node Grip
//   TestCrowbar   on Crowbar: both blades on their nodes, the first one's length set, the template's colliders kept
//   TestKnuckles  on BrassKnuckles_Beat: its grab point is its root, so points.grip is not used and the root keeps it
// Each is spawned and its numbers read from its MeleeWeapon. Then the stab: a Sosig of the blank profile on the friendly
// team, and the game's KitchenKnife thrown point first at its body. When the game's knife starts a cut there
// (MeleeWeapon.IsCutting), TestKnife thrown the same way must start one too. When the game's own knife does not, a throw
// without a hand is not enough to prove a cut, and the suite says the stab is not proven, with no check either way: the
// checks above stay. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.AI;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class MeleeSuite
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly string[] Ids = { "TestKnife", "TestCrowbar", "TestKnuckles" };

        static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Inst | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static float Num(object o, string name) => F(o, name) is float x ? x : float.NaN;

        static List<MeleeBlade> Blades(GameObject g) =>
            (F(g.GetComponent<MeleeWeapon>(), "blades") as IList)?.Cast<MeleeBlade>().ToList() ?? new List<MeleeBlade>();

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var x = Find(t.GetChild(i), name); if (x != null) return x; }
            return null;
        }

        static string Diff(Transform a, Transform b) =>
            a == null || b == null ? "missing" : $"{Vector3.Distance(a.position, b.position) * 1000f:F1} mm, {Quaternion.Angle(a.rotation, b.rotation):F1} degrees";

        static bool Same(Transform a, Transform b) =>
            a != null && b != null && Vector3.Distance(a.position, b.position) < 0.001f && Quaternion.Angle(a.rotation, b.rotation) < 0.5f;

        static bool Read(SelfTestRun run)
        {
            var pkg = Kit.Plugin.Melee;
            var got = pkg != null ? pkg.Items.Select(i => i.Id).ToArray() : new string[0];
            run.Check("TubeKit makes melee weapons on this game build", ItemFeatures.Melee.IsAvailable, ItemFeatures.Melee.ToString());
            return run.Check("the melee package was read: its three items, nothing skipped",
                             pkg != null && pkg.Status.IsAvailable && got.SequenceEqual(Ids) && pkg.Skipped.Count == 0,
                             pkg == null ? "not loaded" : $"{pkg.Status}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
        }

        static IEnumerator Spawn(SelfTestRun run, Place place, string id, float side, Action<GameObject> done)
        {
            GameObject g = null;
            yield return Kit.Spawn(run, id, place.Front(0.8f, side), place.Facing, x => g = x);
            run.Check(id + " spawned", g != null && g.GetComponent<MeleeWeapon>() != null, g != null ? g.name : "nothing spawned");
            yield return run.WaitGame(0.3f);
            done(g);
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 30f);
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // ---------------------------------------------------------------------------------------- the knife
            run.Stage("TestKnife", 120f);
            GameObject control = null, knife = null;
            yield return Spawn(run, place, "KitchenKnife", -0.3f, g => control = g);
            yield return Spawn(run, place, "TestKnife", 0.1f, g => knife = g);
            if (control != null && knife != null)
            {
                var own = new HashSet<Transform>(new[] { "Handle", "Edge" }.Select(n => Find(knife.transform, n)).Where(x => x != null));
                var lit = knife.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !TemplateNode(r.transform, own)).Select(r => r.name).ToList();
                run.Check("TestKnife: the template's renderers are off, its own draw", lit.Count == 0, lit.Count == 0 ? "only its own" : string.Join(", ", lit));
                var blades = Blades(knife);
                var cBlades = Blades(control);
                run.Check("TestKnife: it has the template's one blade", blades.Count == cBlades.Count && blades.Count == 1, $"{blades.Count}, the template {cBlades.Count}");
                if (blades.Count > 0)
                {
                    var b = blades[0];
                    var node = Find(knife.transform, "Blade");
                    run.Check("TestKnife: the blade's frame is the node Blade", Same(b.transform, node), Diff(b.transform, node));
                    run.Check("TestKnife: the blade's length is 0.2 m and its sharpness 1.2", Mathf.Abs(Num(b, "length") - 0.2f) < 1e-5f && Mathf.Abs(Num(b, "sharpness") - 1.2f) < 1e-5f,
                              $"length {Num(b, "length")}, sharpness {Num(b, "sharpness")}, the template's {Num(cBlades[0], "length")} and {Num(cBlades[0], "sharpness")}");
                    var cols = F(b, "colliders") as Collider[];
                    var edge = Find(knife.transform, "Edge");
                    run.Check("TestKnife: the blade's colliders are the node Edge's", cols != null && cols.Length > 0 && cols.All(c => c != null && c.enabled && c.transform.IsChildOf(edge)),
                              cols == null ? "none" : string.Join(", ", cols.Select(c => c == null ? "null" : c.name + (c.enabled ? "" : " (off)"))));
                }
                var mw = knife.GetComponent<MeleeWeapon>();
                run.Check("TestKnife: the blunt damage is 0.8", Mathf.Abs(Num(mw, "bluntDamageMultiplier") - 0.8f) < 1e-5f,
                          $"{Num(mw, "bluntDamageMultiplier")}, the template's {Num(control.GetComponent<MeleeWeapon>(), "bluntDamageMultiplier")}");
                if (F(mw, "blunts") is IList blunts && blunts.Count > 0)
                {
                    var handle = Find(knife.transform, "Handle");
                    var bc = F(blunts[0], "colliders") as Collider[];
                    run.Check("TestKnife: the blunt part's colliders are the node colliders no blade took", bc != null && bc.Length > 0 && bc.All(c => c != null && c.transform.IsChildOf(handle)),
                              bc == null ? "none" : string.Join(", ", bc.Select(c => c == null ? "null" : c.name)));
                }
                var grip = Find(knife.transform, "Grip");
                var first = knife.GetComponentsInChildren<GrabPoint>(true).FirstOrDefault(g => g.transform != knife.transform);
                run.Check("TestKnife: its first grab point sits on the node Grip", first != null && Same(first.transform, grip), first == null ? "no grab point" : Diff(first.transform, grip));
                yield return Kit.Picture(run, "TestKnife_rest", knife);
            }
            Kit.Remove(control, knife);
            yield return run.WaitGame(0.3f);

            // ---------------------------------------------------------------------------------------- the crowbar
            run.Stage("TestCrowbar", 120f);
            GameObject bar = null, cbar = null;
            yield return Spawn(run, place, "Crowbar", -0.3f, g => cbar = g);
            yield return Spawn(run, place, "TestCrowbar", 0.1f, g => bar = g);
            if (bar != null && cbar != null)
            {
                var blades = Blades(bar);
                run.Check("TestCrowbar: it has the template's two blades", blades.Count == 2 && Blades(cbar).Count == 2, $"{blades.Count}, the template {Blades(cbar).Count}");
                if (blades.Count == 2)
                {
                    run.Check("TestCrowbar: blade 0 on the node Top, blade 1 on the node Bottom", Same(blades[0].transform, Find(bar.transform, "Top")) && Same(blades[1].transform, Find(bar.transform, "Bottom")),
                              $"{Diff(blades[0].transform, Find(bar.transform, "Top"))}; {Diff(blades[1].transform, Find(bar.transform, "Bottom"))}");
                    run.Check("TestCrowbar: blade 0's length is 0.05 m, blade 1 keeps the template's", Mathf.Abs(Num(blades[0], "length") - 0.05f) < 1e-5f
                              && Mathf.Abs(Num(blades[1], "length") - Num(Blades(cbar)[1], "length")) < 1e-5f, $"{Num(blades[0], "length")}, {Num(blades[1], "length")}");
                    var cols = F(blades[0], "colliders") as Collider[];
                    var cCols = F(Blades(cbar)[0], "colliders") as Collider[];
                    run.Check("TestCrowbar: the blades keep the template's colliders", cols != null && cCols != null && cols.Length == cCols.Length && cols.All(c => c != null && c.enabled),
                              $"{cols?.Length ?? 0}, the template's {cCols?.Length ?? 0}");
                }
            }
            Kit.Remove(bar, cbar);
            yield return run.WaitGame(0.3f);

            // ---------------------------------------------------------------------------------------- the knuckles
            run.Stage("TestKnuckles", 120f);
            GameObject kn = null;
            yield return Spawn(run, place, "TestKnuckles", 0f, g => kn = g);
            if (kn != null)
                run.Check("TestKnuckles: its grab point is still its root (points.grip is a warning there)", kn.GetComponent<GrabPoint>() != null
                          && kn.GetComponentsInChildren<GrabPoint>(true).All(g => g.transform == kn.transform), string.Join(", ", kn.GetComponentsInChildren<GrabPoint>(true).Select(g => g.name)));
            Kit.Remove(kn);
            yield return run.WaitGame(0.3f);

            yield return Stab(run, place);
        }

        /// <summary>a renderer that is one of the item's own nodes (or under one)</summary>
        static bool TemplateNode(Transform t, HashSet<Transform> own) => own.Any(o => t == o || t.IsChildOf(o));

        // ------------------------------------------------------------------------------------------------ the stab
        static IEnumerator Stab(SelfTestRun run, Place place)
        {
            run.Stage("the stab", 180f);
            SosigProfile profile = null;
            try { profile = ExternalReference<SosigProfile>.Create("extref://footlong.base/Blank Sosig Profile").GetAsset(); }
            catch (Exception e) { run.Log("the blank Sosig profile: " + e.Message); }
            var ai = Singleton<AIManager>.I;
            if (profile == null || ai == null)
            {
                run.Log("the stab is not proven: " + (profile == null ? "the blank Sosig profile was not found" : "the scene has no AIManager"));
                yield break;
            }
            Sosig sosig = null;
            var at = place.Front(2.0f, 0f, 0f);
            try { var _ = ai.SpawnSosigAsync(profile, at, Quaternion.LookRotation(-place.Fwd, Vector3.up), AIManager.Team.Friendly, true, 1, s => sosig = s); }
            catch (Exception e) { run.Log("the Sosig's spawn: " + e.GetType().Name + ": " + e.Message); }
            float t0 = Time.time;
            while (sosig == null && Time.time - t0 < 10f) yield return null;
            if (sosig == null) { run.Log("the stab is not proven: no Sosig spawned for it"); yield break; }
            yield return run.WaitGame(1f);
            bool control = false, mod = false;
            yield return Throw(run, sosig, "KitchenKnife", x => control = x);
            yield return Throw(run, sosig, "TestKnife", x => mod = x);
            if (!control)
                run.Log("the stab is not proven: the game's own KitchenKnife started no cut when thrown point first at a Sosig without a hand, so a throw does not show a cut. The checks of the blades above stand");
            else
                run.Check("TestKnife: thrown point first at a Sosig, it starts a cut as the game's KitchenKnife does", mod, $"the game's knife cut {control}, TestKnife cut {mod}");
            if (sosig != null) UnityEngine.Object.Destroy(sosig.gameObject);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>the knife 0.4 m from the Sosig's body, its blade toward it, thrown at 7 m/s: done gets whether it started a cut within a second</summary>
        static IEnumerator Throw(SelfTestRun run, Sosig sosig, string id, Action<bool> done)
        {
            var body = sosig != null ? sosig.GetComponentsInChildren<SosigLink>(true).OrderByDescending(l => l.transform.position.y).Skip(1).FirstOrDefault() : null;
            if (body == null) { done(false); yield break; }
            GameObject g = null;
            yield return Kit.Spawn(run, id, body.transform.position + Vector3.up * 2f, Quaternion.identity, x => g = x, false);
            var mw = g != null ? g.GetComponent<MeleeWeapon>() : null;
            var blade = g != null ? Blades(g).FirstOrDefault() : null;
            var vrb = g != null ? g.GetComponent<VirtualRigidbody>() : null;
            if (mw == null || blade == null || vrb == null) { Kit.Remove(g); done(false); yield break; }
            // turn the knife so its blade's forward points at the body, then put the blade's origin 0.4 m away
            var target = body.transform.position;
            var start = target + (sosig.transform.forward.sqrMagnitude > 0.5f ? sosig.transform.forward : Vector3.forward) * 0.4f;
            var dir = (target - start).normalized;
            var turn = Quaternion.FromToRotation(blade.transform.forward, dir);
            Kit.Put(g, g.transform.position, turn * g.transform.rotation);
            Kit.Put(g, g.transform.position + (start - blade.transform.position), g.transform.rotation);
            var rb = vrb.Rigidbody;
            if (rb != null) { rb.linearVelocity = dir * 7f; rb.angularVelocity = Vector3.zero; }
            bool cut = false;
            float t0 = Time.time;
            while (Time.time - t0 < 1f) { if (mw.IsCutting) { cut = true; break; } yield return null; }
            run.Log($"{id}: thrown at the Sosig's {body.name}: {(cut ? "a cut started" : "no cut")}");
            Kit.Remove(g);
            yield return run.WaitGame(0.3f);
            done(cut);
        }
    }
}
