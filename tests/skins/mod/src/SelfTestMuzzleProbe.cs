// Suite "muzzle-probe": what the design of a gun's own choice of muzzle mounts needs to know, read from the game's
// prefabs in the Hub. It changes nothing. The findings are the PROBE lines of the log.
//   1. every firearm's barrels: the muzzle mount, each of its mounts (type, shape, thread, semi-permanent, point),
//      its colliders, and where it sits against the muzzle. Firearms whose barrels have no muzzle mount are listed
//   2. every attachment: the mount types each of its attach points goes on, and the mounts it carries itself, with
//      the muzzle devices marked
//   3. for each mount type a barrel's muzzle mount uses: the firearms that have it and the numbers they agree on
// Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using TubeKit;
using UnityEngine;

namespace TubeKitSkinsTest
{
    internal static class MuzzleProbe
    {
        static string Tail(string id)
        {
            if (id == null) return "(none)";
            int s = id.LastIndexOf('/');
            return s >= 0 ? id.Substring(s + 1) : id;
        }

        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return parts.Count == 0 ? "." : string.Join("/", parts);
        }

        static string TypeOf(AttachmentMount.Mount m)
        {
            try { var d = m.MountType; return d != null ? Tail(d.RefId.RefId ?? d.name) : "(no type)"; }
            catch (Exception e) { return "(" + e.GetType().Name + ")"; }
        }

        static string V(Vector3 v) => $"({v.x:F4}, {v.y:F4}, {v.z:F4})";

        static string Describe(AttachmentMount.Mount m)
        {
            string s = $"{TypeOf(m)} shape {m.Shape}";
            if (m.IsThreaded) s += $" thread axis {V(m.ThreadAxis)} length {m.ThreadLength:F3} pitch {m.ThreadPitch:F3}";
            try { s += $" semiPermanent {m.IsSemiPermanent}"; } catch (Exception) { }
            try { s += $" point {V(m.Point.localPosition)}"; } catch (Exception) { }
            return s;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("finding the game's items", 120f);
            yield return run.WaitGame(1f);
            var items = new List<ItemDef>();
            try
            {
                foreach (var d in ItemDb.GetAllItems())
                    if (d != null && !items.Contains(d) && d.RefId.RefId != null && d.RefId.RefId.Contains("footlong.")) items.Add(d);
            }
            catch (Exception e) { run.Log("PROBE reading the item database: " + e.GetType().Name + ": " + e.Message); }
            run.Check("the game has items", items.Count > 0, items.Count + " items");

            run.Stage("1. and 2. the firearms' muzzle mounts and the attachments", 900f);
            var byType = new Dictionary<string, List<string>>(StringComparer.Ordinal);       // mount type -> "gun: numbers"
            var none = new List<string>();
            var goesOn = new Dictionary<string, List<string>>(StringComparer.Ordinal);       // mount type -> attachments
            int guns = 0, atts = 0, n = 0;
            foreach (var d in items)
            {
                n++;
                string name = Tail(d.RefId.RefId);
                bool gun = false, att = false;
                try { gun = d.HasProperty<ItemFirearmDef>(); att = d.HasProperty<ItemAttachmentDef>() || d.HasProperty<ItemMuzzleDeviceDef>(); } catch (Exception) { }
                if (!gun && !att) continue;
                ObjectHandle<GameObject> h = null;
                try
                {
                    h = d.Prefab.GetHandle();
                    var go = h != null ? h.Object : null;
                    if (go == null) { run.Log($"PROBE {name}: no prefab"); continue; }
                    if (gun)
                    {
                        guns++;
                        // a barrel is a module of the firearm's component, not a component itself
                        var fb = go.GetComponent<FirearmBase>() ?? go.GetComponentInChildren<FirearmBase>(true);
                        Barrel[] barrels = new Barrel[0];
                        try { barrels = fb != null ? fb.GetBarrels() ?? new Barrel[0] : new Barrel[0]; }
                        catch (Exception e) { run.Log($"PROBE gun {name}: GetBarrels on the prefab: {e.GetType().Name}: {e.Message}"); }
                        bool any = false;
                        int bi = -1;
                        foreach (var b in barrels)
                        {
                            bi++;
                            var am = b != null ? b.muzzleAttachmentMount : null;
                            if (am == null) continue;
                            any = true;
                            string where = b.muzzle != null ? V(b.muzzle.InverseTransformPoint(am.transform.position)) : "(no muzzle transform)";
                            float angle = b.muzzle != null ? Quaternion.Angle(b.muzzle.rotation, am.transform.rotation) : -1f;
                            var cols = am.GetComponentsInChildren<Collider>(true).Select(c => $"{c.GetType().Name}{(c.isTrigger ? " trigger" : "")} layer {LayerMask.LayerToName(c.gameObject.layer)} on {PathOf(c.transform, am.transform)}").ToList();
                            run.Log($"PROBE gun {name}: barrel {bi} of {fb.GetType().Name} (muzzle {(b.muzzle != null ? PathOf(b.muzzle, go.transform) : "none")}), muzzle mount {PathOf(am.transform, go.transform)} at {where} of the muzzle, {angle:F1} deg off it, child of the muzzle {(b.muzzle != null && am.transform.IsChildOf(b.muzzle))}, layer {LayerMask.LayerToName(am.gameObject.layer)}, {am.Mounts.Length} mount(s), colliders [{string.Join("; ", cols)}], components [{string.Join(", ", am.GetComponents<Component>().Select(c => c != null ? c.GetType().Name : "null"))}]");
                            foreach (var m in am.Mounts)
                            {
                                string desc = Describe(m);
                                run.Log($"PROBE gun {name}:   mount {desc}");
                                string t = TypeOf(m);
                                if (!byType.TryGetValue(t, out var l)) byType[t] = l = new List<string>();
                                l.Add(name + ": " + desc.Substring(t.Length).Trim());
                            }
                        }
                        if (!any) none.Add(name + (fb == null ? " (no firearm component)" : barrels.Length == 0 ? " (" + fb.GetType().Name + ", no barrel)" : " (" + fb.GetType().Name + ")"));
                        // other mounts of the gun that take a muzzle-like type are not the barrel's: listed for the record
                    }
                    if (att)
                    {
                        atts++;
                        var a = go.GetComponent<Attachment>() ?? go.GetComponentInChildren<Attachment>(true);
                        bool md = go.GetComponentInChildren<MuzzleDevice>(true) != null;
                        bool mdDef = false;
                        try { mdDef = d.HasProperty<ItemMuzzleDeviceDef>(); } catch (Exception) { }
                        var own = go.GetComponentsInChildren<AttachmentMount>(true);
                        var on = new List<string>();
                        if (a != null && a.AttachPoints != null)
                            foreach (var p in a.AttachPoints)
                            {
                                var types = new List<string>();
                                if (p.CompatibleMounts != null)
                                    foreach (var r in p.CompatibleMounts)
                                    {
                                        string t = "(none)";
                                        try { var def = r.GetAsset(); t = def != null ? Tail(def.RefId.RefId ?? def.name) : Tail(r.RefId); } catch (Exception) { try { t = Tail(r.RefId); } catch (Exception) { } }
                                        types.Add(t);
                                        if (md || mdDef)
                                        {
                                            if (!goesOn.TryGetValue(t, out var l)) goesOn[t] = l = new List<string>();
                                            if (!l.Contains(name)) l.Add(name);
                                        }
                                    }
                                on.Add($"{p.Shape}{(p.IsThreaded ? " thread " + p.ThreadLength.ToString("F3") : "")} on [{string.Join(", ", types)}]");
                            }
                        if (md || mdDef || own.Length > 0 && on.Any(x => x.Contains("Muzzle") || x.Contains("QD")))
                            run.Log($"PROBE attachment {name}: MuzzleDevice component {md}, muzzle device item {mdDef}, goes {string.Join(" | ", on)}, carries [{string.Join(" | ", own.SelectMany(o => o.Mounts).Select(Describe))}]");
                    }
                }
                catch (Exception e) { run.Log($"PROBE {name}: {e.GetType().Name}: {e.Message}"); }
                finally { try { h?.Release(); } catch (Exception) { } }
                if (n % 6 == 0) yield return null;
            }
            run.Check("1. the firearms were read", guns > 0, guns + " firearms, " + atts + " attachments and muzzle devices");
            run.Log($"PROBE firearms without a muzzle mount on any barrel ({none.Count} of {guns}): {string.Join(", ", none)}");

            run.Stage("3. each muzzle mount type", 60f);
            foreach (var kv in byType.OrderBy(x => x.Key))
            {
                var numbers = kv.Value.Select(x => x.Substring(x.IndexOf(": ", StringComparison.Ordinal) + 2)).Distinct().ToList();
                run.Log($"PROBE type {kv.Key}: on {kv.Value.Count} barrel(s) of {string.Join(", ", kv.Value.Select(x => x.Substring(0, x.IndexOf(": ", StringComparison.Ordinal))).Distinct())}");
                foreach (var x in numbers) run.Log($"PROBE type {kv.Key}:   {x}");
                run.Log($"PROBE type {kv.Key}: muzzle devices that go on it: {(goesOn.TryGetValue(kv.Key, out var l) ? string.Join(", ", l) : "(none)")}");
            }
            foreach (var kv in goesOn.Where(x => !byType.ContainsKey(x.Key)).OrderBy(x => x.Key))
                run.Log($"PROBE type {kv.Key} (on no barrel): muzzle devices that go on it: {string.Join(", ", kv.Value)}");
            run.Check("3. the types were listed", true, byType.Count + " types on barrels");
        }
    }
}
