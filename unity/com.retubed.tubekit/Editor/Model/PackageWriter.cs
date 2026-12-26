// items.json, formats 1 to 9, from a PkgDoc (docs\ITEM_PACKAGE.md). Unity-free: tests\unity\ compiles it on plain .NET with the shared
// reader, and checks that reading what it writes gives the same document.
//
// The text: fields in the order of the format's example, two spaces of indentation, lists of plain values on one
// line, numbers in the invariant culture, and each float in the shortest form that reads back as the same float. A
// field at its default is left out where the reader gives the same value for a missing field.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>PkgDoc to items.json: stable order, every field of the format, invariant numbers.</summary>
    internal static class PackageWriter
    {
        internal const string FormatName = "tubekit.items";

        internal static string ToJson(PkgDoc doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            var root = new JsonOut.Obj();
            root.Add("format", JsonOut.Text(FormatName));
            root.Add("version", JsonOut.Int(doc.Version));
            root.Add("minReader", JsonOut.Int(doc.MinReader));
            if (!string.IsNullOrEmpty(doc.Producer)) root.Add("producer", JsonOut.Text(doc.Producer));
            if (!string.IsNullOrEmpty(doc.Source)) root.Add("source", JsonOut.Text(doc.Source));
            var mats = new JsonOut.Arr();
            foreach (var m in doc.Materials) mats.Add(Material(m));
            root.Add("materials", mats);
            var meshes = new JsonOut.Arr();
            foreach (var m in doc.Meshes) meshes.Add(Mesh(m));
            root.Add("meshes", meshes);
            var sounds = new JsonOut.Arr();
            foreach (var s in doc.Sounds)
            {
                var o = new JsonOut.Obj();
                o.Add("id", JsonOut.Text(s.Id));
                o.Add("file", JsonOut.Text(s.File));
                sounds.Add(o);
            }
            root.Add("sounds", sounds);
            if (doc.Definitions.Count > 0)
            {
                var defs = new JsonOut.Arr();
                foreach (var d in doc.Definitions) defs.Add(Definition(d));
                root.Add("definitions", defs);
            }
            var items = new JsonOut.Arr();
            foreach (var it in doc.Items) items.Add(Item(it));
            root.Add("items", items);
            if (doc.Skins.Count > 0)
            {
                var skins = new JsonOut.Arr();
                foreach (var s in doc.Skins) skins.Add(Skin(s));
                root.Add("skins", skins);
            }
            var sb = new StringBuilder();
            root.Write(sb, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        // ------------------------------------------------------------------------------------------ parts
        static JsonOut.Node Material(PkgMaterial m)
        {
            var o = new JsonOut.Obj();
            o.Add("id", JsonOut.Text(m.Id));
            if (m.Base != null) o.Add("base", JsonOut.Text(m.Base));
            if (m.Normal != null) o.Add("normal", JsonOut.Text(m.Normal));
            if (m.Packed != null) o.Add("packed", JsonOut.Text(m.Packed));
            if (m.EmissionMap != null) o.Add("emissionMap", JsonOut.Text(m.EmissionMap));
            if (!Same(m.Color, 1, 1, 1, 1)) o.Add("color", Color(m.Color));
            if (m.NormalScale != 1f) o.Add("normalScale", JsonOut.Num(m.NormalScale));
            if (m.Roughness != 0.6f) o.Add("roughness", JsonOut.Num(m.Roughness));
            if (m.Metal != 0f) o.Add("metal", JsonOut.Num(m.Metal));
            if (!Same(m.Emission, 0, 0, 0, 1)) o.Add("emission", Color(m.Emission));
            if (m.Cutout != 0f) o.Add("cutout", JsonOut.Num(m.Cutout));
            if (m.TwoSided) o.Add("twoSided", JsonOut.Bool(true));
            if (m.Blend != "opaque") o.Add("blend", JsonOut.Text(m.Blend));
            if (!Same(m.Tiling, 1, 1)) o.Add("tiling", Vec(m.Tiling));
            if (!Same(m.Offset, 0, 0)) o.Add("offset", Vec(m.Offset));
            // format 9
            if (m.Lit) o.Add("lit", JsonOut.Bool(true));
            if (m.VertexColors != 0f) o.Add("vertexColors", JsonOut.Num(m.VertexColors));
            if (m.Decal.HasValue) o.Add("decal", JsonOut.Int(m.Decal.Value));
            if (m.Particle != null)
            {
                var pl = new JsonOut.Obj();
                if (m.Particle.FlipbookBlending) pl.Add("flipbookBlending", JsonOut.Bool(true));
                if (m.Particle.CameraFade != null) pl.Add("cameraFade", Vec(m.Particle.CameraFade));
                o.Add("particle", pl);
            }
            return o;
        }

        static JsonOut.Node Mesh(PkgMesh m)
        {
            var o = new JsonOut.Obj();
            o.Add("id", JsonOut.Int(m.Id));
            o.Add("name", JsonOut.Text(m.Name));
            o.Add("off", JsonOut.Long(m.Off));
            o.Add("len", JsonOut.Long(m.Len));
            o.Add("v", JsonOut.Int(m.V));
            o.Add("i", JsonOut.Int(m.I));
            o.Add("flags", JsonOut.Int(m.Flags));
            var sub = new JsonOut.Arr();
            foreach (var s in m.Sub)
            {
                var pair = new JsonOut.Arr();
                if (s != null) foreach (var x in s) pair.Add(JsonOut.Int(x));
                sub.Add(pair);
            }
            o.Add("sub", sub);
            o.Add("bounds", Vec(m.Bounds));
            return o;
        }

        static JsonOut.Node Item(PkgItem it)
        {
            var o = new JsonOut.Obj();
            o.Add("id", JsonOut.Text(it.Id));
            if (it.ContentId != null) o.Add("contentId", JsonOut.Text(it.ContentId));
            o.Add("kind", JsonOut.Text(it.Kind));
            o.Add("name", JsonOut.Text(it.Name));
            bool template = Array.IndexOf(PackageReader.TemplateKinds, it.Kind) >= 0;
            // a template kind with no mass of its own keeps the template's
            if (!template || it.HasMass) o.Add("mass", JsonOut.Num(it.Mass));
            if (it.RecoilMass.HasValue) o.Add("recoilMass", JsonOut.Num(it.RecoilMass.Value));
            if (it.Drag != 0f) o.Add("drag", JsonOut.Num(it.Drag));
            if (it.AngularDrag != 0.05f) o.Add("angularDrag", JsonOut.Num(it.AngularDrag));
            if (!it.Gravity) o.Add("gravity", JsonOut.Bool(false));
            if (it.Kinematic) o.Add("kinematic", JsonOut.Bool(true));
            var nodes = new JsonOut.Arr();
            foreach (var n in it.Nodes) nodes.Add(Node(n));
            o.Add("nodes", nodes);
            if (it.Toggles.Count > 0)
            {
                var tl = new JsonOut.Arr();
                foreach (var t in it.Toggles) tl.Add(Toggle(t));
                o.Add("toggles", tl);
            }
            if (!template)
            {
                if (it.Grab == null) o.Add("grab", JsonOut.Null());
                else if (!DefaultGrab(it.Grab)) o.Add("grab", Grab(it.Grab));
            }
            if (it.Attachment != null) o.Add("attachment", Attachment(it.Attachment));
            if (it.Round != null) o.Add("round", Round(it.Round));
            if (it.Magazine != null) o.Add("magazine", Magazine(it.Magazine));
            if (it.Firearm != null) o.Add("firearm", Firearm(it.Firearm));
            if (it.Gloves != null) o.Add("gloves", Gloves(it.Gloves));
            if (it.Melee != null) o.Add("melee", Melee(it.Melee));
            if (it.MuzzleDevice != null) o.Add("muzzleDevice", MuzzleDevice(it.MuzzleDevice));
            if (it.HandShapes.Count > 0)
            {
                var hl = new JsonOut.Arr();
                foreach (var h in it.HandShapes) hl.Add(HandShape(h));
                o.Add("handShapes", hl);
            }
            if (it.Sounds.Count > 0)
            {
                var so = new JsonOut.Obj();
                foreach (var key in SoundKeys(it.Sounds)) so.Add(key, it.Sounds[key] == null ? JsonOut.Null() : JsonOut.Text(it.Sounds[key]));
                o.Add("sounds", so);
            }
            if (it.Vendo != null) o.Add("vendo", Vendo(it.Vendo));
            if (it.Hub != null) o.Add("hub", Hub(it.Hub));
            return o;
        }

        /// <summary>format 5: the item in the Hub and the Facility. A field left out is the template's or none</summary>
        static JsonOut.Node Hub(PkgHub h)
        {
            var o = new JsonOut.Obj();
            if (h.Meat.HasValue || h.Mustard.HasValue || h.Metal.HasValue)
            {
                var po = new JsonOut.Obj();
                if (h.Meat.HasValue) po.Add("meat", JsonOut.Int(h.Meat.Value));
                if (h.Mustard.HasValue) po.Add("mustard", JsonOut.Int(h.Mustard.Value));
                if (h.Metal.HasValue) po.Add("metal", JsonOut.Int(h.Metal.Value));
                o.Add("price", po);
            }
            if (h.UnlockLevel.HasValue) o.Add("unlockLevel", JsonOut.Int(h.UnlockLevel.Value));
            if (h.ChipLevels.Count > 0)
            {
                var co = new JsonOut.Obj();
                var ll = new JsonOut.Arr();
                foreach (var l in h.ChipLevels) ll.Add(JsonOut.Text(l));
                co.Add("levels", ll);
                if (h.ChipChance != 0.25f) co.Add("chance", JsonOut.Num(h.ChipChance));
                o.Add("chip", co);
            }
            return o;
        }

        /// <summary>the format's events first, in its order, then any others in ordinal order</summary>
        static List<string> SoundKeys(Dictionary<string, string> sounds)
        {
            var known = PackageReader.SoundEvents;
            var keys = new List<string>();
            foreach (var k in known) if (sounds.ContainsKey(k)) keys.Add(k);
            var rest = new List<string>();
            foreach (var k in sounds.Keys) if (Array.IndexOf(known, k) < 0) rest.Add(k);
            rest.Sort(StringComparer.Ordinal);
            keys.AddRange(rest);
            return keys;
        }

        static JsonOut.Node Node(PkgNode n)
        {
            var o = new JsonOut.Obj();
            o.Add("name", JsonOut.Text(n.Name));
            if (n.Parent != null) o.Add("parent", JsonOut.Text(n.Parent));
            if (!Same(n.Pos, 0, 0, 0)) o.Add("pos", Vec(n.Pos));
            if (!Same(n.Rot, 0, 0, 0, 1)) o.Add("rot", Vec(n.Rot));
            if (!Same(n.Scale, 1, 1, 1)) o.Add("scale", Vec(n.Scale));
            if (n.Mesh.HasValue) o.Add("mesh", JsonOut.Int(n.Mesh.Value));
            if (n.Primitive != null) o.Add("primitive", JsonOut.Text(n.Primitive));
            if (n.GamePart != null) o.Add("gamePart", GamePart(n.GamePart));
            if (n.Materials.Count > 0)
            {
                var ml = new JsonOut.Arr();
                foreach (var m in n.Materials) ml.Add(JsonOut.Text(m));
                o.Add("materials", ml);
            }
            if (n.CastShadows) o.Add("castShadows", JsonOut.Bool(true));
            if (n.Colliders.Count > 0)
            {
                var cl = new JsonOut.Arr();
                foreach (var c in n.Colliders) cl.Add(Collider(c));
                o.Add("colliders", cl);
            }
            if (n.Light != null) o.Add("light", Light(n.Light));
            if (n.Laser != null) o.Add("laser", Laser(n.Laser));
            if (n.Reflex != null) o.Add("reflex", Reflex(n.Reflex));
            if (n.Scope != null) o.Add("scope", Scope(n.Scope));
            if (n.Mount != null) o.Add("mount", Mount(n.Mount));
            if (n.MountCover != null)
            {
                var mc = new JsonOut.Obj();
                mc.Add("mount", JsonOut.Text(n.MountCover.Mount));
                mc.Add("whileMounted", JsonOut.Text(n.MountCover.WhileMounted));
                o.Add("mountCover", mc);
            }
            if (n.ShowWhen != null) o.Add("showWhen", JsonOut.Text(n.ShowWhen));
            if (n.Role != null) o.Add("role", JsonOut.Text(n.Role));
            return o;
        }

        /// <summary>format 8: a node's game part: the game item, the part's path (left out for the whole item), and its colliders</summary>
        static JsonOut.Node GamePart(PkgGamePart g)
        {
            var o = new JsonOut.Obj();
            o.Add("item", JsonOut.Text(g.Item));
            if (!string.IsNullOrEmpty(g.Part)) o.Add("part", JsonOut.Text(g.Part));
            if (g.Colliders) o.Add("colliders", JsonOut.Bool(true));
            return o;
        }

        /// <summary>format 8: a skin on the game's items: its ID, name, items, and one entry per material it changes</summary>
        static JsonOut.Node Skin(PkgSkin s)
        {
            var o = new JsonOut.Obj();
            o.Add("id", JsonOut.Text(s.Id));
            o.Add("name", JsonOut.Text(s.Name));
            var il = new JsonOut.Arr();
            foreach (var i in s.Items) il.Add(JsonOut.Text(i));
            o.Add("items", il);
            var ml = new JsonOut.Arr();
            foreach (var m in s.Materials)
            {
                var mo = new JsonOut.Obj();
                mo.Add("material", JsonOut.Text(m.Material));
                if (m.Mode != PackageReader.Overlay) mo.Add("mode", JsonOut.Text(m.Mode));
                if (m.Base != null) mo.Add("base", JsonOut.Text(m.Base));
                if (m.Normal != null) mo.Add("normal", JsonOut.Text(m.Normal));
                if (m.Packed != null) mo.Add("packed", JsonOut.Text(m.Packed));
                if (m.Color != null) mo.Add("color", Color(m.Color));
                Opt(mo, "normalScale", m.NormalScale);
                ml.Add(mo);
            }
            o.Add("materials", ml);
            return o;
        }

        static JsonOut.Node Collider(PkgCollider c)
        {
            var o = new JsonOut.Obj();
            o.Add("shape", JsonOut.Text(c.Shape));
            if (!Same(c.Center, 0, 0, 0)) o.Add("center", Vec(c.Center));
            switch (c.Shape)
            {
                case "box":
                    o.Add("size", Vec(c.Size));
                    break;
                case "sphere":
                    o.Add("radius", JsonOut.Num(c.Radius));
                    break;
                case "capsule":
                    o.Add("radius", JsonOut.Num(c.Radius));
                    o.Add("height", JsonOut.Num(c.Height));
                    if (c.Axis != 1) o.Add("axis", JsonOut.Int(c.Axis));
                    break;
                case "convexMesh":
                    o.Add("mesh", c.Mesh.HasValue ? JsonOut.Int(c.Mesh.Value) : JsonOut.Null());
                    break;
                default:
                    // a shape the format does not have: every value, so the reader names the shape
                    if (c.Size != null) o.Add("size", Vec(c.Size));
                    if (c.Radius != 0f) o.Add("radius", JsonOut.Num(c.Radius));
                    if (c.Height != 0f) o.Add("height", JsonOut.Num(c.Height));
                    if (c.Mesh.HasValue) o.Add("mesh", JsonOut.Int(c.Mesh.Value));
                    break;
            }
            if (c.Surface != null) o.Add("surface", JsonOut.Text(c.Surface));
            return o;
        }

        static JsonOut.Node Light(PkgLight l)
        {
            var o = new JsonOut.Obj();
            o.Add("type", JsonOut.Text(l.Type));
            if (!Same(l.Color, 1, 1, 1, 1)) o.Add("color", Color(l.Color));
            if (l.Intensity != 1f) o.Add("intensity", JsonOut.Num(l.Intensity));
            if (l.Range != 10f) o.Add("range", JsonOut.Num(l.Range));
            if (l.SpotAngle != 30f) o.Add("spotAngle", JsonOut.Num(l.SpotAngle));
            if (l.InnerAngle.HasValue) o.Add("innerAngle", JsonOut.Num(l.InnerAngle.Value));
            if (l.Shadows) o.Add("shadows", JsonOut.Bool(true));
            return o;
        }

        // ---- format 6: a node's working part. A field at the reader's default is left out
        static JsonOut.Node Laser(PkgLaser l)
        {
            var o = new JsonOut.Obj();
            if (l.CopyFrom != null && l.CopyFrom != "Laser_Nstar") o.Add("copyFrom", JsonOut.Text(l.CopyFrom));
            if (l.Color != null) o.Add("color", Color(l.Color));
            Opt(o, "range", l.Range);
            if (l.On) o.Add("on", JsonOut.Bool(true));
            return o;
        }

        static JsonOut.Node Reflex(PkgReflex r)
        {
            var o = new JsonOut.Obj();
            if (r.CopyFrom != null && r.CopyFrom != "Reflex_MicroT2") o.Add("copyFrom", JsonOut.Text(r.CopyFrom));
            if (r.Holographic.HasValue) o.Add("holographic", JsonOut.Bool(r.Holographic.Value));
            Opt(o, "distance", r.Distance);
            if (r.Reticle != null) o.Add("reticle", JsonOut.Text(r.Reticle));
            if (r.ReticleSize != 1f) o.Add("reticleSize", JsonOut.Num(r.ReticleSize));
            if (r.Colors != null)
            {
                var cl = new JsonOut.Arr();
                foreach (var c in r.Colors) cl.Add(Color(c));
                o.Add("colors", cl);
            }
            if (r.Brightness != null)
            {
                var bl = new JsonOut.Arr();
                foreach (var b in r.Brightness) bl.Add(JsonOut.Num(b));
                o.Add("brightness", bl);
            }
            return o;
        }

        static JsonOut.Node Scope(PkgScope s)
        {
            var o = new JsonOut.Obj();
            if (s.CopyFrom != null && s.CopyFrom != "Scope_VRZ_1_6x24mm") o.Add("copyFrom", JsonOut.Text(s.CopyFrom));
            if (s.Objective != null) o.Add("objective", JsonOut.Text(s.Objective));
            if (s.Ring != null) o.Add("ring", JsonOut.Text(s.Ring));
            if (s.Zoom != null) o.Add("zoom", Vec(s.Zoom));
            Opt(o, "fieldOfView", s.FieldOfView);
            Opt(o, "ringTurn", s.RingTurn);
            if (s.Reticle != null) o.Add("reticle", JsonOut.Text(s.Reticle));
            if (s.ReticleSize != 1f) o.Add("reticleSize", JsonOut.Num(s.ReticleSize));
            return o;
        }

        static JsonOut.Node Mount(PkgMount m)
        {
            var o = new JsonOut.Obj();
            if (m.Type != null && m.Type != PackageReader.Picatinny) o.Add("type", JsonOut.Text(m.Type));
            o.Add("length", JsonOut.Num(m.Length));
            return o;
        }

        static JsonOut.Node Toggle(PkgToggle t)
        {
            var o = new JsonOut.Obj();
            o.Add("name", JsonOut.Text(t.Name));
            if (t.Button != "secondary") o.Add("button", JsonOut.Text(t.Button));
            if (t.On) o.Add("on", JsonOut.Bool(true));
            if (!t.WhileAttached) o.Add("whileAttached", JsonOut.Bool(false));
            if (t.MaxPress != 0.6f) o.Add("maxPress", JsonOut.Num(t.MaxPress));
            if (t.SoundOn != null) o.Add("soundOn", JsonOut.Text(t.SoundOn));
            if (t.SoundOff != null) o.Add("soundOff", JsonOut.Text(t.SoundOff));
            return o;
        }

        static bool DefaultGrab(PkgGrab g) =>
            g.Distance && !g.DistanceWhileKinematic && !g.TwoHanded && g.Volume && g.PullToPalm && g.Points.Count == 0;

        static JsonOut.Node Grab(PkgGrab g)
        {
            var o = new JsonOut.Obj();
            if (!g.Distance) o.Add("distance", JsonOut.Bool(false));
            if (g.DistanceWhileKinematic) o.Add("distanceWhileKinematic", JsonOut.Bool(true));
            if (g.TwoHanded) o.Add("twoHanded", JsonOut.Bool(true));
            if (!g.Volume) o.Add("volume", JsonOut.Bool(false));
            if (!g.PullToPalm) o.Add("pullToPalm", JsonOut.Bool(false));
            if (g.Points.Count > 0)
            {
                var pl = new JsonOut.Arr();
                foreach (var p in g.Points) pl.Add(GrabPoint(p));
                o.Add("points", pl);
            }
            return o;
        }

        static JsonOut.Node GrabPoint(PkgGrabPoint p)
        {
            var o = new JsonOut.Obj();
            if (p.Name != null) o.Add("name", JsonOut.Text(p.Name));
            if (p.Node != null) o.Add("node", JsonOut.Text(p.Node));
            o.Add("copyFrom", JsonOut.Text(p.CopyFrom));
            if (p.CopyPoint != null) o.Add("copyPoint", JsonOut.Text(p.CopyPoint));
            if (!Same(p.Pos, 0, 0, 0)) o.Add("pos", Vec(p.Pos));
            if (!Same(p.Rot, 0, 0, 0, 1)) o.Add("rot", Vec(p.Rot));
            if (p.Shape != "point") o.Add("shape", JsonOut.Text(p.Shape));
            if (p.EdgeLength != 0f) o.Add("edgeLength", JsonOut.Num(p.EdgeLength));
            if (p.Slide) o.Add("slide", JsonOut.Bool(true));
            if (p.NearOnly) o.Add("nearOnly", JsonOut.Bool(true));
            if (p.Hands != "both") o.Add("hands", JsonOut.Text(p.Hands));
            if (p.DistanceMultiplier != 1f) o.Add("distanceMultiplier", JsonOut.Num(p.DistanceMultiplier));
            if (p.CopiesAround != 0) o.Add("copiesAround", JsonOut.Int(p.CopiesAround));
            if (!Same(p.CopiesAxis, 0, 1, 0)) o.Add("copiesAxis", Vec(p.CopiesAxis));
            return o;
        }

        static JsonOut.Node Attachment(PkgAttachment a)
        {
            var o = new JsonOut.Obj();
            if (a.Kind != "other") o.Add("kind", JsonOut.Text(a.Kind));
            // no mounts: left out, which the reader reads as the Picatinny rail
            if (a.Mounts.Count > 0)
            {
                var ml = new JsonOut.Arr();
                foreach (var m in a.Mounts) ml.Add(JsonOut.Text(m));
                o.Add("mounts", ml);
            }
            if (a.RailFootprint != null) o.Add("railFootprint", Vec(a.RailFootprint));
            if (!a.AllowDirectGrab) o.Add("allowDirectGrab", JsonOut.Bool(false));
            if (a.RailSoundsFrom != null) o.Add("railSoundsFrom", JsonOut.Text(a.RailSoundsFrom));
            return o;
        }

        static JsonOut.Node Vendo(PkgVendo v)
        {
            var o = new JsonOut.Obj();
            if (v.Name != null) o.Add("name", JsonOut.Text(v.Name));
            if (v.Type != null) o.Add("type", JsonOut.Text(v.Type));
            if (v.Folders.Count > 0)
            {
                var fl = new JsonOut.Arr();
                foreach (var f in v.Folders) fl.Add(JsonOut.Text(f));
                o.Add("folders", fl);
            }
            if (v.Related.Count > 0)
            {
                var rl = new JsonOut.Arr();
                foreach (var r in v.Related) rl.Add(JsonOut.Text(r));
                o.Add("related", rl);
            }
            if (!string.IsNullOrEmpty(v.Description)) o.Add("description", JsonOut.Text(v.Description));
            if (v.Icon != null) o.Add("icon", JsonOut.Text(v.Icon));
            return o;
        }

        // ------------------------------------------------------------------------------------------ format 2
        static JsonOut.Node Definition(PkgDefinition d)
        {
            var o = new JsonOut.Obj();
            o.Add("kind", JsonOut.Text(d.Kind));
            o.Add("id", JsonOut.Text(d.Id));
            o.Add("name", JsonOut.Text(d.Name));
            o.Add("template", JsonOut.Text(d.Template));
            if (d.ContentId != null) o.Add("contentId", JsonOut.Text(d.ContentId));
            return o;
        }

        /// <summary>format 7: a glove's template and the maps and values that replace the template's. One left out is the template's</summary>
        static JsonOut.Node Gloves(PkgGloves g)
        {
            var m = new JsonOut.Obj();
            m.Add("base", JsonOut.Text(g.Base ?? ""));
            if (g.Normal != null) m.Add("normal", JsonOut.Text(g.Normal));
            if (g.Packed != null) m.Add("packed", JsonOut.Text(g.Packed));
            if (g.Color != null) m.Add("color", Color(g.Color));
            Opt(m, "normalScale", g.NormalScale);
            var o = new JsonOut.Obj();
            o.Add("template", JsonOut.Text(g.Template));
            o.Add("material", m);
            return o;
        }

        /// <summary>format 10: a melee weapon's template, its blades, and its values. One left out is the template's</summary>
        static JsonOut.Node Melee(PkgMelee m)
        {
            var o = new JsonOut.Obj();
            o.Add("template", JsonOut.Text(m.Template));
            if (m.HideTemplate != null) o.Add("hideTemplate", JsonOut.Text(m.HideTemplate));
            if (m.Colliders != null) o.Add("colliders", JsonOut.Text(m.Colliders));
            Opt(o, "bluntDamage", m.BluntDamage);
            if (m.Blades.Count > 0)
            {
                var list = new JsonOut.Arr();
                foreach (var b in m.Blades)
                {
                    var bo = new JsonOut.Obj();
                    bo.Add("index", JsonOut.Int(b.Index));
                    if (b.Node != null) bo.Add("node", JsonOut.Text(b.Node));
                    Opt(bo, "length", b.Length);
                    Opt(bo, "width", b.Width);
                    Opt(bo, "sharpness", b.Sharpness);
                    if (b.Colliders != null) bo.Add("colliders", JsonOut.Text(b.Colliders));
                    list.Add(bo);
                }
                o.Add("blades", list);
            }
            if (m.Grip != null)
            {
                var pts = new JsonOut.Obj();
                pts.Add("grip", JsonOut.Text(m.Grip));
                o.Add("points", pts);
            }
            return o;
        }

        /// <summary>format 10: a muzzle device's template, its points, and its values. One left out is the template's</summary>
        static JsonOut.Node MuzzleDevice(PkgMuzzleDevice m)
        {
            var o = new JsonOut.Obj();
            o.Add("template", JsonOut.Text(m.Template));
            if (m.HideTemplate != null) o.Add("hideTemplate", JsonOut.Text(m.HideTemplate));
            if (m.Colliders != null) o.Add("colliders", JsonOut.Text(m.Colliders));
            if (m.Points.Count > 0)
            {
                var pts = new JsonOut.Obj();
                foreach (var kv in m.Points) pts.Add(kv.Key, JsonOut.Text(kv.Value));
                o.Add("points", pts);
            }
            if (m.Suppressed.HasValue) o.Add("suppressed", JsonOut.Bool(m.Suppressed.Value));
            Opt(o, "flashSuppression", m.FlashSuppression);
            Opt(o, "smokeSuppression", m.SmokeSuppression);
            Opt(o, "inaccuracyMOA", m.InaccuracyMOA);
            return o;
        }

        static JsonOut.Node Round(PkgRound r)
        {
            var o = new JsonOut.Obj();
            o.Add("template", JsonOut.Text(r.Template));
            if (r.Caliber != null && r.Caliber != "template") o.Add("caliber", JsonOut.Text(r.Caliber));
            if (r.LiveNodes != null) o.Add("liveNodes", Names(r.LiveNodes));
            if (r.SpentNodes != null) o.Add("spentNodes", Names(r.SpentNodes));
            if (r.Projectiles.HasValue) o.Add("projectiles", JsonOut.Int(r.Projectiles.Value));
            Opt(o, "velocity", r.Velocity);
            Opt(o, "velocityScale", r.VelocityScale);
            Opt(o, "pressureScale", r.PressureScale);
            Opt(o, "recoilScale", r.RecoilScale);
            Opt(o, "spread", r.Spread);
            Opt(o, "inaccuracy", r.Inaccuracy);
            if (r.Projectile != null)
            {
                var p = new JsonOut.Obj();
                Opt(p, "mass", r.Projectile.Mass);
                Opt(p, "diameter", r.Projectile.Diameter);
                Opt(p, "length", r.Projectile.Length);
                Opt(p, "damageScale", r.Projectile.DamageScale);
                Opt(p, "dragScale", r.Projectile.DragScale);
                o.Add("projectile", p);
            }
            if (r.InLoot) o.Add("inLoot", JsonOut.Bool(true));
            return o;
        }

        static JsonOut.Node Magazine(PkgMagazine m)
        {
            var o = new JsonOut.Obj();
            o.Add("template", JsonOut.Text(m.Template));
            if (m.Fit != null && m.Fit != "template") o.Add("fit", JsonOut.Text(m.Fit));
            if (m.Capacity.HasValue) o.Add("capacity", JsonOut.Int(m.Capacity.Value));
            if (m.VisibleRounds.HasValue) o.Add("visibleRounds", JsonOut.Int(m.VisibleRounds.Value));
            if (m.HideTemplate != null) o.Add("hideTemplate", m.HideTemplate == "list" ? Names(m.HideTemplateNames) : JsonOut.Text(m.HideTemplate));
            if (m.Follower != null) o.Add("follower", JsonOut.Text(m.Follower));
            if (m.Spring.HasValue) o.Add("spring", JsonOut.Bool(m.Spring.Value));
            if (m.Stack != null)
            {
                var s = m.Stack;
                var so = new JsonOut.Obj();
                Opt(so, "spacing", s.Spacing);
                Opt(so, "straight", s.Straight);
                if (s.Straighten) so.Add("curveRadius", JsonOut.Null());
                else Opt(so, "curveRadius", s.CurveRadius);
                if (s.PerRoundPos != null || s.PerRoundRot != null)
                {
                    var pr = new JsonOut.Obj();
                    if (s.PerRoundPos != null) pr.Add("pos", Vec(s.PerRoundPos));
                    if (s.PerRoundRot != null) pr.Add("rot", Vec(s.PerRoundRot));
                    so.Add("perRound", pr);
                }
                if (s.TopPos != null || s.TopRot != null)
                {
                    var tp = new JsonOut.Obj();
                    if (s.TopPos != null) tp.Add("pos", Vec(s.TopPos));
                    if (s.TopRot != null) tp.Add("rot", Vec(s.TopRot));
                    so.Add("top", tp);
                }
                Opt(so, "lean", s.Lean);
                if (s.TopSteps != null && s.TopSteps.Length > 0) so.Add("topSteps", Vec(s.TopSteps));
                o.Add("stack", so);
            }
            if (m.Colliders != null) o.Add("colliders", JsonOut.Text(m.Colliders));
            if (m.InLoot) o.Add("inLoot", JsonOut.Bool(true));
            if (m.Calibers != null) o.Add("calibers", Names(m.Calibers));
            return o;
        }

        static JsonOut.Node Firearm(PkgFirearm f)
        {
            var o = new JsonOut.Obj();
            o.Add("template", JsonOut.Text(f.Template));
            if (f.Parts.Count > 0)
            {
                var pl = new JsonOut.Arr();
                foreach (var p in f.Parts)
                {
                    var po = new JsonOut.Obj();
                    if (p.Part != null) po.Add("part", JsonOut.Text(p.Part));
                    if (p.Role != null) po.Add("role", JsonOut.Text(p.Role));
                    po.Add("node", JsonOut.Text(p.Node));
                    if (p.Pivot) po.Add("pivot", JsonOut.Bool(true));
                    if (p.Motion != null)
                    {
                        var mo = new JsonOut.Obj();
                        mo.Add("type", JsonOut.Text(p.Motion.Type));
                        mo.Add("axis", JsonOut.Text(p.Motion.Axis));
                        var at = new JsonOut.Obj();
                        var names = PackageReader.PositionsOf(p.Role);
                        if (names != null && p.Motion.At != null)
                            for (int k = 0; k < names.Length && k < p.Motion.At.Length; k++) at.Add(names[k], JsonOut.Num(p.Motion.At[k]));
                        mo.Add("at", at);
                        po.Add("motion", mo);
                    }
                    pl.Add(po);
                }
                o.Add("parts", pl);
            }
            if (f.HideTemplate == "list") o.Add("hideTemplate", Names(f.HideTemplateNames));
            else if (f.HideTemplate != null && f.HideTemplate != "all") o.Add("hideTemplate", JsonOut.Text(f.HideTemplate));
            if (f.Colliders != null) o.Add("colliders", JsonOut.Text(f.Colliders));
            if (f.Points.Count > 0)
            {
                var po = new JsonOut.Obj();
                foreach (var kv in f.Points) po.Add(kv.Key, JsonOut.Text(kv.Value));
                o.Add("points", po);
            }
            if (f.Rails.Count > 0)
            {
                var rl = new JsonOut.Arr();
                foreach (var r in f.Rails)
                {
                    var ro = new JsonOut.Obj();
                    if (r.Name != r.Node) ro.Add("name", JsonOut.Text(r.Name));
                    ro.Add("node", JsonOut.Text(r.Node));
                    ro.Add("length", JsonOut.Num(r.Length));
                    if (r.Type != PackageReader.Picatinny) ro.Add("type", JsonOut.Text(r.Type));
                    rl.Add(ro);
                }
                o.Add("rails", rl);
            }
            Opt(o, "slideTravel", f.SlideTravel);
            Opt(o, "recoilFactor", f.RecoilFactor);
            Opt(o, "inaccuracyMOA", f.InaccuracyMOA);
            if (f.ShotSoundFrom != null) o.Add("shotSoundFrom", JsonOut.Text(f.ShotSoundFrom));
            if (f.KeepTags) o.Add("keepTags", JsonOut.Bool(true));
            if (f.Calibers != null) o.Add("calibers", Names(f.Calibers));
            if (f.Fits != null) o.Add("fits", Names(f.Fits));
            if (f.MuzzleMounts != null) o.Add("muzzleMounts", Names(f.MuzzleMounts));
            Opt(o, "muzzleThreadLength", f.MuzzleThreadLength);
            if (f.Hands != null && f.Hands.Count > 0)
            {
                var h = new JsonOut.Obj();
                foreach (var c in PackageReader.HandControls)
                    if (f.Hands.TryGetValue(c, out var w)) h.Add(c, JsonOut.Text(w));
                o.Add("hands", h);
            }
            return o;
        }

        // ------------------------------------------------------------------------------------------ format 3
        static JsonOut.Node HandShape(PkgHandShape h)
        {
            var o = new JsonOut.Obj();
            o.Add("grabPoint", JsonOut.Text(h.GrabPoint));
            if (h.Shape != null && h.Shape != PkgHandShape.Main) o.Add("shape", JsonOut.Text(h.Shape));
            if (h.Left != null) o.Add("left", Hand(h.Left));
            if (h.Right != null) o.Add("right", Hand(h.Right));
            return o;
        }

        /// <summary>a hand: the joints in TubeKit's joint order, whatever order the PkgHand holds them in</summary>
        static JsonOut.Node Hand(PkgHand h)
        {
            var o = new JsonOut.Obj();
            if (h.Base != null && h.Base != PkgHand.Game) o.Add("base", JsonOut.Text(h.Base));
            if (h.Joints.Count > 0)
            {
                var jo = new JsonOut.Obj();
                foreach (var name in HandJoints.Names)
                    foreach (var kv in h.Joints)
                        if (kv.Key == name) { jo.Add(name, Vec(kv.Value)); break; }
                foreach (var kv in h.Joints)
                    if (Array.IndexOf(HandJoints.Names, kv.Key) < 0) jo.Add(kv.Key, Vec(kv.Value));   // the reader names it
                o.Add("joints", jo);
            }
            if (h.HasWrist)
            {
                var w = new JsonOut.Obj();
                if (h.WristMove != null) w.Add("move", Vec(h.WristMove));
                if (h.WristTurn != null) w.Add("turn", Vec(h.WristTurn));
                o.Add("wrist", w);
            }
            return o;
        }

        static void Opt(JsonOut.Obj o, string key, float? f)
        {
            if (f.HasValue) o.Add(key, JsonOut.Num(f.Value));
        }

        static JsonOut.Node Names(List<string> names)
        {
            var a = new JsonOut.Arr();
            foreach (var n in names) a.Add(JsonOut.Text(n));
            return a;
        }

        // ------------------------------------------------------------------------------------------ values
        static bool Same(float[] a, params float[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int k = 0; k < a.Length; k++) if (a[k] != b[k]) return false;
            return true;
        }

        static JsonOut.Node Vec(float[] a)
        {
            if (a == null) return JsonOut.Null();
            var r = new JsonOut.Arr();
            foreach (var f in a) r.Add(JsonOut.Num(f));
            return r;
        }

        /// <summary>3 numbers when alpha is 1 (the reader's default), else 4</summary>
        static JsonOut.Node Color(float[] c)
        {
            if (c == null) return JsonOut.Null();
            if (c.Length == 4 && c[3] == 1f) return Vec(new[] { c[0], c[1], c[2] });
            return Vec(c);
        }
    }

    /// <summary>A small JSON text writer: a tree of values, written with two-space indentation.</summary>
    internal static class JsonOut
    {
        internal abstract class Node
        {
            internal abstract bool Plain { get; }
            internal abstract void Write(StringBuilder sb, int indent);
        }

        sealed class Raw : Node
        {
            readonly string text;
            internal Raw(string t) { text = t; }
            internal override bool Plain => true;
            internal override void Write(StringBuilder sb, int indent) => sb.Append(text);
        }

        internal sealed class Arr : Node
        {
            readonly List<Node> items = new List<Node>();
            internal void Add(Node n) => items.Add(n);

            /// <summary>a list of plain values, or of lists of them, goes on one line</summary>
            internal override bool Plain
            {
                get { foreach (var n in items) if (!n.Plain) return false; return true; }
            }

            internal override void Write(StringBuilder sb, int indent)
            {
                if (items.Count == 0) { sb.Append("[]"); return; }
                if (Plain)
                {
                    sb.Append('[');
                    for (int k = 0; k < items.Count; k++)
                    {
                        if (k > 0) sb.Append(", ");
                        items[k].Write(sb, indent);
                    }
                    sb.Append(']');
                    return;
                }
                sb.Append("[\n");
                for (int k = 0; k < items.Count; k++)
                {
                    sb.Append(' ', indent + 2);
                    items[k].Write(sb, indent + 2);
                    sb.Append(k + 1 < items.Count ? ",\n" : "\n");
                }
                sb.Append(' ', indent).Append(']');
            }
        }

        internal sealed class Obj : Node
        {
            readonly List<KeyValuePair<string, Node>> fields = new List<KeyValuePair<string, Node>>();
            internal void Add(string key, Node value) => fields.Add(new KeyValuePair<string, Node>(key, value));
            internal override bool Plain => false;

            internal override void Write(StringBuilder sb, int indent)
            {
                if (fields.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\n");
                for (int k = 0; k < fields.Count; k++)
                {
                    sb.Append(' ', indent + 2);
                    Quote(sb, fields[k].Key);
                    sb.Append(": ");
                    fields[k].Value.Write(sb, indent + 2);
                    sb.Append(k + 1 < fields.Count ? ",\n" : "\n");
                }
                sb.Append(' ', indent).Append('}');
            }
        }

        internal static Node Null() => new Raw("null");
        internal static Node Bool(bool b) => new Raw(b ? "true" : "false");
        internal static Node Int(int i) => new Raw(i.ToString(CultureInfo.InvariantCulture));
        internal static Node Long(long i) => new Raw(i.ToString(CultureInfo.InvariantCulture));
        internal static Node Num(float f) => new Raw(Float(f));

        internal static Node Text(string s)
        {
            if (s == null) return Null();
            var sb = new StringBuilder(s.Length + 2);
            Quote(sb, s);
            return new Raw(sb.ToString());
        }

        /// <summary>
        /// The shortest digits that the package reader (a double parse, then a cast to float) reads back as exactly this
        /// float, written as people write numbers: 80, 1500, 0.025, 0.19999996, never 8E+01. A float that is not finite
        /// is written as text, so the reader's check names it. The converter's Python writer (tubekit_py.items.number)
        /// writes the same text for the same float.
        /// </summary>
        internal static string Float(float f)
        {
            if (float.IsNaN(f)) return "\"NaN\"";
            if (float.IsInfinity(f)) return f > 0 ? "\"Infinity\"" : "\"-Infinity\"";
            if (f == 0f) return "0";
            for (int p = 1; p <= 9; p++)
            {
                string s = f.ToString("G" + p, CultureInfo.InvariantCulture);
                if (ReadsAs(s, f)) return Plain(s, f);
            }
            return Plain(((double)f).ToString("R", CultureInfo.InvariantCulture), f);
        }

        /// <summary>
        /// The bounds of a plain decimal: a number from 1e-7 up to 1e15 (in size) is written without an exponent. Past
        /// them the plain form would run to 8 or more zeros, which no item, level, or sound value comes near, so the
        /// exponent stays (1E-08, 1E+15).
        /// </summary>
        internal const double PlainFrom = 1e-7, PlainBelow = 1e15;

        /// <summary>a number's digits as a plain decimal, when it has an exponent and is within the bounds</summary>
        internal static string Plain(string s, double value)
        {
            int e = s.IndexOfAny(new[] { 'E', 'e' });
            double a = Math.Abs(value);
            if (e < 0 || a < PlainFrom || a >= PlainBelow) return s;
            string mant = s.Substring(0, e);
            int exp = int.Parse(s.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            bool neg = mant.StartsWith("-", StringComparison.Ordinal);
            if (neg) mant = mant.Substring(1);
            int dot = mant.IndexOf('.');
            string digits = (dot < 0 ? mant : mant.Remove(dot, 1)).TrimStart('0');
            int intLen = (dot < 0 ? mant.Length : dot) - (mant.Length - (dot < 0 ? 0 : 1) - digits.Length) + exp;
            string r;
            if (intLen <= 0) r = "0." + new string('0', -intLen) + digits;
            else if (intLen >= digits.Length) r = digits + new string('0', intLen - digits.Length);
            else r = digits.Substring(0, intLen) + "." + digits.Substring(intLen);
            if (r.IndexOf('.') >= 0) r = r.TrimEnd('0').TrimEnd('.');
            return (neg ? "-" : "") + r;
        }

        static bool ReadsAs(string s, float f)
        {
            // the reader refuses a number past float's range, even one that would round to the largest float
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && Math.Abs(d) <= float.MaxValue && (float)d == f;
        }

        /// <summary>
        /// A JSON string: quotes, backslashes, control characters, the two line separators that break JavaScript and
        /// some editors, and unpaired surrogates as escapes. Everything else as it is (the file is UTF-8).
        /// </summary>
        internal static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int k = 0; k < s.Length; k++)
            {
                char c = s[k];
                switch (c)
                {
                    case '"': sb.Append("\\\""); continue;
                    case '\\': sb.Append("\\\\"); continue;
                    case '\n': sb.Append("\\n"); continue;
                    case '\r': sb.Append("\\r"); continue;
                    case '\t': sb.Append("\\t"); continue;
                    case '\b': sb.Append("\\b"); continue;
                    case '\f': sb.Append("\\f"); continue;
                }
                bool escape = c < 0x20 || c == 0x7F || c == (char)0x2028 || c == (char)0x2029;
                if (char.IsHighSurrogate(c))
                {
                    if (k + 1 < s.Length && char.IsLowSurrogate(s[k + 1])) { sb.Append(c).Append(s[k + 1]); k++; continue; }
                    escape = true;
                }
                else if (char.IsLowSurrogate(c)) escape = true;
                if (escape) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }
}
