// Extra fore grips (TubeKit 1.4.0): firearm.points.foreGrip2 to foreGrip9, each a further hold of the template's fore
// grip at its own place. The game's guns have several support holds of this kind already (the M4A1 is held at its
// handguard and at its magazine well): each is a Grip with its GrabPoint, listed in FirearmAiming.builtInGrips and the
// Interactable's grab points, and the hand takes the nearest grab point in reach. So an extra hold is made the way the
// game's are, while the copy is switched off, before anything wakes:
//   - the template's fore grip object (the first Grip that is not the main one, at its grab point) is copied beside it,
//     with only its GrabPoint, Grip, and Volume (the reach): controls on the first hold, such as a magazine release or a
//     selector, stay on the first, and nothing draws or collides twice
//   - the copy is put at the node, and named after the template's hold and the point, such as _HandguardGrab_foreGrip2
//   - every list on the gun that holds the template's fore grip or its grab point gets the copy too, so each holds it as
//     it holds the first: the aiming's grips, the grab points, a break action's grips that let go while it is open, a
//     bolt action's quick-bolt grips, a folding stock's grips
// Left out with a warning: a template with no fore grip, a fore grip whose grab point is on another object, and a
// pistol's support hold (its PistolGrip ties it to the main grip one to one). A hand shape of the template's fore grip
// shapes its extra holds too (HandShapes), unless the package shapes an extra hold by its own name.
//
// Game side (v200609): Grip (grabPoint, IsMainGrip), GrabPoint, Volume, PistolGrip, FirearmAiming.builtInGrips,
// Interactable.grabPoints, BreakActionHingePhysical._disableForegripsWhenBroken, BoltAction.quickboltableForegrips,
// FoldingStock._gripsWhenLocked.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>marks an extra hold, with the name of the template's fore grip it copies (HandShapes reads it)</summary>
    internal sealed class ExtraForeGrip : MonoBehaviour
    {
        internal string Of;
        internal string Point;
    }

    internal static class ExtraForeGrips
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>the extra holds of the item's points, made from the template's fore grip (FirearmTemplates and ActionTemplates)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Add(TemplateCopy.Copy c, Func<string, Transform> node, Transform mainGrip)
        {
            var points = new List<KeyValuePair<int, string>>();
            foreach (var kv in c.Item.Data.Firearm.Points)
            {
                int n = PackageReader.ExtraForeGrip(kv.Key);
                if (n > 0) points.Add(new KeyValuePair<int, string>(n, kv.Key));
            }
            if (points.Count == 0) return;
            points.Sort((a, b) => a.Key.CompareTo(b.Key));
            var root = c.Root;
            Grip fore = null;
            foreach (var g in root.GetComponentsInChildren<Grip>(true))
                if (g != null && !g.IsMainGrip && (mainGrip == null || g.transform != mainGrip)) { fore = g; break; }
            string why = fore == null ? "the template has no fore grip"
                       : fore.grabPoint == null || fore.grabPoint.gameObject != fore.gameObject ? "the template's fore grip has its grab point on another object"
                       : fore.GetComponent<PistolGrip>() != null ? "the template's fore grip is a pistol's support hold, which goes with its main grip one to one"
                       : null;
            foreach (var p in points)
            {
                var at = node(p.Value);
                if (at == null) continue;
                if (why != null) { c.Warn("noforegrip:" + p.Value, why + ", so the " + p.Value + " point is not used"); continue; }
                var copy = UnityEngine.Object.Instantiate(fore.gameObject, fore.transform.parent, false);
                copy.name = fore.name + "_" + p.Value;
                Strip(copy);
                copy.transform.SetPositionAndRotation(at.position, at.rotation);
                var mark = copy.AddComponent<ExtraForeGrip>();
                mark.Of = fore.name;
                mark.Point = p.Value;
                int lists = Join(root, copy, fore, copy.GetComponent<Grip>(), fore.grabPoint, copy.GetComponent<GrabPoint>());
                KitLog.Detail($"items: {c.Item.What}: an extra hold {copy.name} at {p.Value}, in {lists} list(s) of the gun beside the template's fore grip");
            }
        }

        /// <summary>the copy keeps its GrabPoint, Grip, and Volume, and its children only their transforms and volumes</summary>
        static void Strip(GameObject copy)
        {
            // several rounds: a component another needs goes after the one that needs it
            for (int round = 0; round < 4; round++)
            {
                bool left = false;
                foreach (var comp in copy.GetComponentsInChildren<Component>(true))
                {
                    if (comp == null || comp is Transform || comp is Volume) continue;
                    if (comp.gameObject == copy && (comp is GrabPoint || comp is Grip)) continue;
                    try { UnityEngine.Object.DestroyImmediate(comp); }
                    catch (Exception) { left = true; }
                }
                if (!left) break;
            }
        }

        /// <summary>
        /// every list of Grip or GrabPoint on the gun (outside the copy) that holds the template's fore grip or its grab
        /// point gets the copy's too, so the copy is held, aimed with, and let go of as the first. Returns how many
        /// </summary>
        static int Join(GameObject root, GameObject copy, Grip fore, Grip grip, GrabPoint forePoint, GrabPoint point)
        {
            int n = 0;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.transform.IsChildOf(copy.transform)) continue;
                for (var t = mb.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                    foreach (var f in t.GetFields(Inst))
                    {
                        if (f.IsStatic || f.IsInitOnly) continue;
                        if (Append(mb, f, typeof(Grip), fore, grip)) n++;
                        else if (Append(mb, f, typeof(GrabPoint), forePoint, point)) n++;
                    }
            }
            return n;
        }

        /// <summary>a field that is an array or a list of the element type holding was: the item added after it</summary>
        static bool Append(object owner, FieldInfo f, Type element, UnityEngine.Object was, UnityEngine.Object item)
        {
            var ft = f.FieldType;
            if (ft.IsArray && ft.GetElementType() == element)
            {
                var arr = f.GetValue(owner) as Array;
                if (arr == null || Array.IndexOf(arr, was) < 0 || Array.IndexOf(arr, item) >= 0) return false;
                var bigger = Array.CreateInstance(element, arr.Length + 1);
                Array.Copy(arr, bigger, arr.Length);
                bigger.SetValue(item, arr.Length);
                f.SetValue(owner, bigger);
                return true;
            }
            if (ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(List<>) && ft.GetGenericArguments()[0] == element)
            {
                var list = f.GetValue(owner) as IList;
                if (list == null || !list.Contains(was) || list.Contains(item)) return false;
                list.Add(item);
                return true;
            }
            return false;
        }
    }
}
