// Format 6: the working parts of a prop or an attachment (FORMAT6, "Node fields"), each a component on a node: TubeKit
// Laser, TubeKit Reflex Sight, TubeKit Scope, and TubeKit Mount. The third part of ItemPass: the same walk, the same
// messages' style, and every mistake the reader would refuse found here first, with the object to select.
//
// A reticle picture goes out as a .f45t file: an imported .f45t byte for byte, any other texture as a linear DXT5 mask,
// white where the picture is bright and opaque, in both RGB and alpha, so the game's lens shader sees it whichever
// channel it reads.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>A part's object: the laser, the sight, the scope, or the mount on a node.</summary>
        static Component[] PartsOn(GameObject go)
        {
            var list = new List<Component>();
            if (go == null) return list.ToArray();
            Component c = go.GetComponent<TubeKitLaser>();
            if (c != null) list.Add(c);
            c = go.GetComponent<TubeKitReflexSight>();
            if (c != null) list.Add(c);
            c = go.GetComponent<TubeKitScope>();
            if (c != null) list.Add(c);
            c = go.GetComponent<TubeKitMount>();
            if (c != null) list.Add(c);
            return list.ToArray();
        }

        static string PartTitle(Component c) =>
            c is TubeKitLaser ? "TubeKit Laser" : c is TubeKitReflexSight ? "TubeKit Reflex Sight" : c is TubeKitScope ? "TubeKit Scope" : "TubeKit Mount";

        static string PartWord(Component c) =>
            c is TubeKitLaser ? "laser" : c is TubeKitReflexSight ? "reflex sight" : c is TubeKitScope ? "scope" : "mount";

        /// <summary>The lasers written, for the check of a toggle on the same button.</summary>
        readonly List<KeyValuePair<Node, TubeKitLaser>> writtenLasers = new List<KeyValuePair<Node, TubeKitLaser>>();

        // ------------------------------------------------------------------------------------------ the parts
        void DoParts()
        {
            // the root and the grab points are not nodes a part can be on
            foreach (var c in PartsOn(Root))
                Error("The root has a " + PartTitle(c) + ". A " + PartWord(c) + " goes on a child node of the item. Move it to a child.", c);
            foreach (var g in Grips)
                foreach (var c in PartsOn(g.Go))
                    Error("The grab point " + Who(g.Go) + " has a " + PartTitle(c) + ". A grab point is an empty object. Put the " + PartWord(c) + " on a node.", c);

            Node sight = null;
            foreach (var n in Nodes)
            {
                if (n.IsRoot) continue;
                var parts = PartsOn(n.Go);
                if (parts.Length == 0) continue;
                if (parts.Length > 1)
                {
                    var names = new List<string>();
                    foreach (var c in parts) names.Add(PartTitle(c));
                    Error(Who(n.Go) + " has a " + ExportText.List(names) + ". A node has one of them. Move the others to nodes of their own.", parts[1]);
                    continue;
                }
                var part = parts[0];
                if (template && !(device != null && part is TubeKitMount))
                {
                    Warn(Who(n.Go) + " has a " + PartTitle(part) + ", which is for a prop or an attachment, so it is left out of this " + KindLabel + ". Remove it.", part);
                    continue;
                }
                if (part is TubeKitReflexSight || part is TubeKitScope)
                {
                    if (sight != null)
                    {
                        Error(Who(sight.Go) + " and " + Who(n.Go) + " are both sights. An item has one. Remove the " + PartTitle(part) + " from one of them.", part);
                        continue;
                    }
                    sight = n;
                }
                switch (part)
                {
                    case TubeKitLaser l: DoLaser(n, l); break;
                    case TubeKitReflexSight r: DoReflex(n, r); break;
                    case TubeKitScope s: DoScope(n, s); break;
                    case TubeKitMount m: DoMount(n, m); break;
                }
            }
            LaserButton();
        }

        /// <summary>a game item's ID to copy from, or null with an error</summary>
        string CopyFromOf(string value, string dflt, string what, Component c)
        {
            string s = (value ?? "").Trim();
            if (s.Length == 0)
            {
                Error("The " + what + " copies no game item. Set Copy From to a game item's ID, such as " + dflt + ".", c);
                return null;
            }
            if (s.IndexOf(' ') >= 0)
            {
                Error("The " + what + " copies " + s + ", which has a space. Set Copy From to a game item's ID, such as " + dflt + ".", c);
                return null;
            }
            return s;
        }

        void DoLaser(Node n, TubeKitLaser l)
        {
            string what = "laser on " + Who(n.Go);
            bool ok = true;
            string copy = CopyFromOf(l.copyFrom, "Laser_Nstar", what, l);
            if (copy == null) ok = false;
            var c = l.color.value;
            if (l.color.set && (!(c.r >= 0f) || !(c.g >= 0f) || !(c.b >= 0f) || !(c.a >= 0f && c.a <= 1f)))
            {
                Error("The " + what + " has a Color with a channel below 0 or an alpha above 1. Set red, green, and blue to 0 or more, and alpha from 0 to 1.", l);
                ok = false;
            }
            if (l.range.set && !(l.range.value > 0f))
            {
                Error("The " + what + " has a Range of " + ExportText.Num(l.range.value) + ". Set it above 0 meters, or turn it off for the game laser's.", l);
                ok = false;
            }
            Align(n, l, what);
            // the game's laser switch reads the hand on a grab point: without one the reader drops the laser
            if (Pkg.Grab == null || Pkg.Grab.Points.Count == 0)
            {
                var item = Item;
                var i = Warn("The item has no grab point, and the game's laser switch reads the hand on one, so the " + what + " is left out. "
                             + (Item.grabbable ? "Add a grab point." : "Turn on Grabbable and add a grab point."), l);
                i.FixLabel = "Add Grab Point";
                i.Fix = () => Parts.Change(item, "Add Grab Point", it =>
                {
                    it.grabbable = true;
                    return Parts.AddGrabPoint(it, Parts.LocalBounds(it.gameObject).center, Parts.RailDonor, Parts.RailDonorPoint);
                });
                return;
            }
            if (!ok) return;
            n.Pkg.Laser = new PkgLaser
            {
                CopyFrom = copy,
                Color = l.color.set ? new[] { c.r, c.g, c.b, c.a } : null,
                Range = l.range.set ? l.range.value : (float?)null,
                On = l.startsOn,
            };
            writtenLasers.Add(new KeyValuePair<Node, TubeKitLaser>(n, l));
        }

        void DoReflex(Node n, TubeKitReflexSight r)
        {
            string what = "reflex sight on " + Who(n.Go);
            bool ok = true;
            string copy = CopyFromOf(r.copyFrom, "Reflex_MicroT2", what, r);
            if (copy == null) ok = false;
            if (!Lens(n, r, what)) ok = false;
            if (r.distance.set && !(r.distance.value > 0f))
            {
                Error("The " + what + " has a Distance of " + ExportText.Num(r.distance.value) + ". Set it above 0 meters, or turn it off for the game sight's.", r);
                ok = false;
            }
            if (!ReticleChecks(r.reticle, r.reticleSize, what, r)) ok = false;
            var colors = r.colors ?? new List<Color>();
            for (int k = 0; k < colors.Count; k++)
            {
                var c = colors[k];
                if (c.r >= 0f && c.r <= 1f && c.g >= 0f && c.g <= 1f && c.b >= 0f && c.b <= 1f && c.a >= 0f && c.a <= 1f) continue;
                Error("Color " + (k + 1) + " of the " + what + " has a channel outside 0 to 1. Set every channel from 0 to 1.", r);
                ok = false;
                break;
            }
            var steps = r.brightness ?? new List<float>();
            for (int k = 0; k < steps.Count; k++)
            {
                if (steps[k] > 0f && !float.IsInfinity(steps[k])) continue;
                Error("Brightness step " + (k + 1) + " of the " + what + " is " + ExportText.Num(steps[k]) + ". Set every step above 0.", r);
                ok = false;
                break;
            }
            Align(n, r, what);
            if (!ok) return;
            var p = new PkgReflex
            {
                CopyFrom = copy,
                Holographic = r.holographic == HolographicMode.On ? true : r.holographic == HolographicMode.Off ? false : (bool?)null,
                Distance = r.distance.set ? r.distance.value : (float?)null,
            };
            if (r.reticle != null)
            {
                p.Reticle = ReticleFile(r.reticle, what, r);
                p.ReticleSize = r.reticleSize;
            }
            if (colors.Count > 0)
            {
                p.Colors = new List<float[]>();
                foreach (var c in colors) p.Colors.Add(new[] { c.r, c.g, c.b, c.a });
            }
            if (steps.Count > 0) p.Brightness = new List<float>(steps);
            n.Pkg.Reflex = p;
        }

        void DoScope(Node n, TubeKitScope s)
        {
            string what = "scope on " + Who(n.Go);
            bool ok = true;
            string copy = CopyFromOf(s.copyFrom, "Scope_VRZ_1_6x24mm", what, s);
            if (copy == null) ok = false;
            if (!Lens(n, s, what)) ok = false;

            Node objective = null, ring = null;
            if (s.objective != null)
            {
                objective = PartNode(n, s.objective, "Objective", what, s);
                if (objective == null) ok = false;
                else if (objective.Renderer == null)
                {
                    Error("The objective " + Who(objective.Go) + " of the " + what + " draws no mesh, and it draws the front lens. Give it a Mesh Filter and a Mesh Renderer, such as a Quad.", s);
                    ok = false;
                }
            }
            if (s.ring != null)
            {
                ring = PartNode(n, s.ring, "Ring", what, s);
                if (ring == null) ok = false;
                else if (Pkg.Grab == null)
                {
                    Warn("No hand can take the item, so the ring " + Who(ring.Go) + " of the " + what + " cannot be twisted, and it is left out. Turn on Grabbable, or clear Ring.", s);
                    ring = null;
                }
            }
            if (s.zoom.set)
            {
                if (!(s.zoom.lowest > 0f))
                {
                    Error("The " + what + " has a lowest zoom of " + ExportText.Num(s.zoom.lowest) + ". Set it above 0.", s);
                    ok = false;
                }
                else if (!(s.zoom.highest >= s.zoom.lowest))
                {
                    Error("The " + what + " has a lowest zoom of " + ExportText.Num(s.zoom.lowest) + ", above its highest, " + ExportText.Num(s.zoom.highest) + ". Swap them.", s);
                    ok = false;
                }
                else if (ring != null && s.zoom.highest == s.zoom.lowest)
                    Note("The " + what + " zooms from " + ExportText.Num(s.zoom.lowest) + " to " + ExportText.Num(s.zoom.highest) + ", so its ring " + Who(ring.Go)
                         + " turns nothing. Set a higher Highest, or clear Ring.", s);
            }
            if (s.fieldOfView.set && !(s.fieldOfView.value > 0f && s.fieldOfView.value < 90f))
            {
                Error("The " + what + " has a Field Of View of " + ExportText.Num(s.fieldOfView.value) + ". Set it above 0 and below 90 degrees, or turn it off for the game scope's.", s);
                ok = false;
            }
            if (s.ringTurn.set && (s.ringTurn.value == 0f || float.IsNaN(s.ringTurn.value) || float.IsInfinity(s.ringTurn.value)))
            {
                Error("The " + what + " has a Ring Turn of 0. Set the degrees the ring turns from the lowest zoom to the highest, or turn it off for the game scope's.", s);
                ok = false;
            }
            if (!ReticleChecks(s.reticle, s.reticleSize, what, s)) ok = false;
            Align(n, s, what);
            if (!ok) return;
            var p = new PkgScope
            {
                CopyFrom = copy,
                Objective = objective != null ? objective.Name : null,
                Ring = ring != null ? ring.Name : null,
                Zoom = s.zoom.set ? new[] { s.zoom.lowest, s.zoom.highest } : null,
                FieldOfView = s.fieldOfView.set ? s.fieldOfView.value : (float?)null,
                RingTurn = s.ringTurn.set ? s.ringTurn.value : (float?)null,
            };
            if (s.reticle != null)
            {
                p.Reticle = ReticleFile(s.reticle, what, s);
                p.ReticleSize = s.reticleSize;
            }
            n.Pkg.Scope = p;
        }

        void DoMount(Node n, TubeKitMount m)
        {
            string what = "mount on " + Who(n.Go);
            string type = (m.mountType ?? "").Trim();
            if (type.Length == 0) type = PackageReader.Picatinny;
            else if (!MountTypeRefs.IsRef(type, out string own))
            {
                Error("The " + what + " has the Mount Type " + type + ", which is not a mount type ID. Use a full content ID, such as " + PackageReader.Picatinny
                      + ", or own:<ID>, or leave it empty for the Picatinny rail.", m);
                return;
            }
            else if (own != null && MountTypeRefs.Check(this, Defs, own, "The " + what, m) != null) return;
            if (!(m.length >= 0f) || float.IsInfinity(m.length))
            {
                Error("The " + what + " has a Length of " + ExportText.Num(m.length) + ". Set it to 0 meters or more.", m);
                return;
            }
            n.Pkg.Mount = new PkgMount { Type = type, Length = m.length };
        }

        // ------------------------------------------------------------------------------------------ shared checks
        /// <summary>A sight's node draws the lens. False, with an error, when it draws nothing.</summary>
        bool Lens(Node n, Component c, string what)
        {
            if (n.Renderer != null) return true;
            Error("The " + what + " needs a lens to draw: give " + Who(n.Go) + " a Mesh Filter and a Mesh Renderer, such as a Quad, with +z from the eye to the target.", c);
            return false;
        }

        /// <summary>The node of this item a field names: not the part's own node, and a node of the item. Null, with an error.</summary>
        Node PartNode(Node self, GameObject go, string field, string what, Component c)
        {
            if (go == self.Go)
            {
                Error("The " + what + " has its own node as its " + field + ". Set another node of the item, or clear " + field + ".", c);
                return null;
            }
            foreach (var n in Nodes)
                if (n.Go == go && !n.IsRoot) return n;
            Error("The " + what + " has " + go.name + " as its " + field + ", which is not a node of this item. Set a node under the item's root, or clear " + field + ".", c);
            return null;
        }

        /// <summary>A reticle's size, and notes on how the export takes the picture. False, with an error, when it cannot be written.</summary>
        bool ReticleChecks(Texture2D tex, float size, string what, Component c)
        {
            if (tex == null) return true;
            bool ok = true;
            if (!(size > 0f) || float.IsInfinity(size))
            {
                Error("The " + what + " has a Reticle Size of " + ExportText.Num(size) + ". Set it above 0 degrees.", c);
                ok = false;
            }
            if (tex.width != tex.height)
                Note("The reticle " + tex.name + " of the " + what + " is " + tex.width + " x " + tex.height + ". The export keeps its shape, and the game draws it square, so it looks stretched. Use a square picture.", tex);
            if (!IsF45TAsset(tex) && !tex.isReadable)
                Note("The reticle " + tex.name + " of the " + what + " is not marked Read/Write, so the export reads it through the graphics card, which a build without one cannot do. Turn on Read/Write in its import settings to export it anywhere.", tex);
            return ok;
        }

        /// <summary>
        /// The angle of a laser's beam or a sight's lens to the attach point's z axis, on an attachment. More than 5
        /// degrees: a warning, with a fix that turns the part to the attach point's rotation.
        /// </summary>
        void Align(Node n, Component c, string what)
        {
            if (!attachment) return;
            Node ap = null;
            foreach (var x in Nodes) if (x.Role == "attachPoint") { ap = x; break; }
            if (ap == null) return;
            var mine = n.ToItem.MultiplyVector(Vector3.forward);
            var rail = ap.ToItem.MultiplyVector(Vector3.forward);
            if (mine.sqrMagnitude < 1e-12f || rail.sqrMagnitude < 1e-12f) return;
            float angle = Vector3.Angle(mine, rail);
            if (angle <= 5f) return;
            var part = n.Go.transform;
            var point = ap.Go.transform;
            var i = Warn("The " + what + " points " + ExportText.Num(Mathf.Round(angle * 10f) / 10f) + " degrees off the attach point's z axis, so it does not aim along the gun. Turn its z axis to the attach point's.", c);
            i.FixLabel = "Align With Rail";
            i.Fix = () => ExportFix.Change("Align With Rail", part, () => part.rotation = point.rotation);
        }

        /// <summary>A laser and a toggle that both answer the Secondary button flip together.</summary>
        void LaserButton()
        {
            if (writtenLasers.Count == 0) return;
            foreach (var t in Toggles)
            {
                if (t == null || t.button != ToggleButton.Secondary || !toggleNames.Contains(t.toggleName ?? "")) continue;
                Warn("The laser on " + Who(writtenLasers[0].Key.Go) + " switches with the Secondary button, and so does the toggle " + t.toggleName
                     + ", so one press flips both. Set the toggle's Button to Trigger to switch them apart.", t);
            }
        }

        /// <summary>A path's part on a node, such as nodes[2].laser.color: the component, or null.</summary>
        static Component ResolvePart(Node node, string path)
        {
            if (node == null || node.Go == null || path == null) return null;
            if (path.Contains(".laser")) return node.Go.GetComponent<TubeKitLaser>();
            if (path.Contains(".reflex")) return node.Go.GetComponent<TubeKitReflexSight>();
            if (path.Contains(".scope")) return node.Go.GetComponent<TubeKitScope>();
            if (path.Contains(".mount")) return node.Go.GetComponent<TubeKitMount>();
            return null;
        }

        // ------------------------------------------------------------------------------------------ reticles
        /// <summary>the reticle files of a build, one per texture</summary>
        static readonly ConditionalWeakTable<PackageBuild, Dictionary<Texture2D, string>> reticleFiles = new ConditionalWeakTable<PackageBuild, Dictionary<Texture2D, string>>();

        static bool IsF45TAsset(Texture tex)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            return !string.IsNullOrEmpty(path) && path.EndsWith(".f45t", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The reticle's .f45t path in the package, added once per build. Null without a build, or with an error.</summary>
        string ReticleFile(Texture2D tex, string what, Component c)
        {
            if (build == null || tex == null) return null;
            var done = reticleFiles.GetOrCreateValue(build);
            if (done.TryGetValue(tex, out var have))
            {
                if (have == null) Errors++;
                return have;
            }
            string path = AssetDatabase.GetAssetPath(tex);
            string name = string.IsNullOrEmpty(path) ? tex.name : Path.GetFileNameWithoutExtension(path);
            string result = null;
            if (IsF45TAsset(tex))
            {
                try { result = build.AddTextureFile(name, File.ReadAllBytes(Path.GetFullPath(path))); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Error("The reticle file " + path + " of the " + what + " could not be read (" + e.Message.TrimEnd('.') + "). Reimport it.", c);
                }
            }
            else
            {
                var px = ReticlePixels(tex, out int w, out int h, out string why);
                if (px == null) Error("The reticle " + tex.name + " of the " + what + " could not be read (" + why + ").", c);
                else
                {
                    var file = F45T.FromPixels(ReticleMask(px), w, h, F45T.Kind.Mask, out string fail);
                    if (file == null) Error("The reticle " + tex.name + " of the " + what + " could not be converted (" + fail + ").", c);
                    else result = build.AddTextureFile(name, file);
                }
            }
            if (result == null) Errors++;
            done[tex] = result;
            return result;
        }

        /// <summary>The picture's pixels, bottom row first: its own when it is readable, else read through the graphics card.</summary>
        static Color32[] ReticlePixels(Texture2D tex, out int w, out int h, out string why)
        {
            w = tex.width;
            h = tex.height;
            why = null;
            if (tex.isReadable)
            {
                try
                {
                    var own = tex.GetPixels32();
                    if (own != null && own.Length == w * h) return own;
                }
                catch (Exception) { }
            }
            var p = TextureConvert.Copy(tex, true, out why);
            if (p == null) return null;
            w = p.Width;
            h = p.Height;
            return p.Data;
        }

        /// <summary>
        /// The mask: white where the picture is bright and opaque (its luminance times its alpha), the same in red, green,
        /// blue, and alpha.
        /// </summary>
        internal static Color32[] ReticleMask(Color32[] px)
        {
            var mask = new Color32[px.Length];
            for (int k = 0; k < px.Length; k++)
            {
                var p = px[k];
                float lum = (0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b) / 255f;
                byte m = (byte)Mathf.Clamp(Mathf.RoundToInt(lum * p.a), 0, 255);
                mask[k] = new Color32(m, m, m, m);
            }
            return mask;
        }
    }
}
