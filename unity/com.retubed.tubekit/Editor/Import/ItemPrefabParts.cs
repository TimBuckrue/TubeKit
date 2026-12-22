// Format 6: a node's laser, reflex sight, scope, or mount as its component, read backwards from ItemPassParts.cs so an
// export of the prefab writes the same fields. A value at the reader's default becomes the component's default.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static partial class ItemPrefab
    {
        static void AttachmentParts(PkgItem it, Dictionary<string, GameObject> gos, ImportRun run)
        {
            foreach (var n in it.Nodes)
            {
                if (!gos.TryGetValue(n.Name, out var go)) continue;
                if (n.Laser != null)
                {
                    var l = go.AddComponent<TubeKitLaser>();
                    l.copyFrom = n.Laser.CopyFrom ?? "Laser_Nstar";
                    if (n.Laser.Color != null)
                        l.color = new OptionalColor(new Color(n.Laser.Color[0], n.Laser.Color[1], n.Laser.Color[2], n.Laser.Color.Length > 3 ? n.Laser.Color[3] : 1f));
                    if (n.Laser.Range.HasValue) l.range = new OptionalFloat(n.Laser.Range.Value);
                    l.startsOn = n.Laser.On;
                }
                if (n.Reflex != null)
                {
                    var r = go.AddComponent<TubeKitReflexSight>();
                    var p = n.Reflex;
                    r.copyFrom = p.CopyFrom ?? "Reflex_MicroT2";
                    r.holographic = !p.Holographic.HasValue ? HolographicMode.Game : p.Holographic.Value ? HolographicMode.On : HolographicMode.Off;
                    if (p.Distance.HasValue) r.distance = new OptionalFloat(p.Distance.Value);
                    r.reticle = run.TextureOf(p.Reticle);
                    r.reticleSize = p.ReticleSize;
                    r.colors = new List<Color>();
                    if (p.Colors != null) foreach (var c in p.Colors) r.colors.Add(new Color(c[0], c[1], c[2], c.Length > 3 ? c[3] : 1f));
                    r.brightness = p.Brightness != null ? new List<float>(p.Brightness) : new List<float>();
                }
                if (n.Scope != null)
                {
                    var s = go.AddComponent<TubeKitScope>();
                    var p = n.Scope;
                    s.copyFrom = p.CopyFrom ?? "Scope_VRZ_1_6x24mm";
                    s.objective = p.Objective != null && gos.TryGetValue(p.Objective, out var o) ? o : null;
                    s.ring = p.Ring != null && gos.TryGetValue(p.Ring, out var g) ? g : null;
                    if (p.Zoom != null && p.Zoom.Length >= 2) s.zoom = new OptionalRange(p.Zoom[0], p.Zoom[1]);
                    if (p.FieldOfView.HasValue) s.fieldOfView = new OptionalFloat(p.FieldOfView.Value);
                    if (p.RingTurn.HasValue) s.ringTurn = new OptionalFloat(p.RingTurn.Value);
                    s.reticle = run.TextureOf(p.Reticle);
                    s.reticleSize = p.ReticleSize;
                }
                if (n.Mount != null)
                {
                    var m = go.AddComponent<TubeKitMount>();
                    m.mountType = n.Mount.Type == null || n.Mount.Type == PackageReader.Picatinny ? "" : n.Mount.Type;
                    m.length = n.Mount.Length;
                }
            }
        }
    }
}
