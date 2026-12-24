// COPY of src\Levels\Features\Particles\ParticlesFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "particles": Unity particle systems on a level's nodes, rebuilt in the game on the game's own particle
// shader. This is its part of levels.json, shared by every reader (LevelFeature.cs). The game's part is
// ParticlesFeature.Game.cs and ParticlesApply.Game.cs, TubeKit for Unity's is Editor\Levels\Features\
// ParticlesFeature.Editor.cs and ParticlesExport.cs, the Python validator's is python\tubekit_py\levelfeatures\particles.py.
//
// A node's "particles" is an object of modules by their Unity names (main, emission, shape, ..., renderer), each an object
// of fields by their Unity names: ParticlesSpec (written from particles_spec.py) lists them with their kinds and rules.
// A mistake inside it leaves that particle system out with a warning: the level is fine without it. The level's limits
// (systems, particles added up, trails, collision, sub emitters) are mistakes that leave the level out, as every hard
// limit. minReader stays 1: a TubeKit without particles shows the level without them.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TubeKit.Backend
{
    /// <summary>one field of a particle system: its module, name, kind, and rule (ParticlesSpec.Fields)</summary>
    internal sealed class PField
    {
        internal readonly string Module, Name, Kind, UnityType, Fallback, NeedsField, NeedsValue;
        internal readonly double Lo, Hi;
        internal readonly string[] Allowed;
        /// <summary>int: a value outside is set to the nearest by TubeKit for Unity. material: it is required</summary>
        internal readonly bool Flag;

        internal PField(string module, string name, string kind, double lo, double hi, string unityType, string[] allowed, string fallback,
                        string needsField, string needsValue, bool flag)
        {
            Module = module; Name = name; Kind = kind; Lo = lo; Hi = hi; UnityType = unityType; Allowed = allowed; Fallback = fallback;
            NeedsField = needsField; NeedsValue = needsValue; Flag = flag;
        }

        internal float LoF => double.IsNaN(Lo) ? float.MinValue : (float)Lo;
        internal float HiF => double.IsNaN(Hi) ? float.MaxValue : (float)Hi;
    }

    internal static partial class ParticlesSpec
    {
        /// <summary>the fields of a module, in order</summary>
        internal static List<PField> Of(string module)
        {
            var list = new List<PField>();
            foreach (var f in Fields) if (f.Module == module) list.Add(f);
            return list;
        }

        internal static PField Find(string module, string name)
        {
            foreach (var f in Fields) if (f.Module == module && f.Name == name) return f;
            return null;
        }
    }

    internal sealed partial class ParticlesFeature : LevelFeature
    {
        internal override string Name => "particles";
        internal override int Order => 600;

        internal const string LeftOut = "The particle system is left out.";

        /// <summary>
        /// the action words of a TubeKit On Signal that play and stop the particle system of its node. The motion feature
        /// reads them in a level's listeners (LevelFeature.SignalWords) and hands them back in the game (LevelMotion.AddAction)
        /// </summary>
        internal const string DoPlayParticles = "playParticles", DoStopParticles = "stopParticles";
        static readonly string[] OwnSignalWords = { DoPlayParticles, DoStopParticles };

        internal override string[] SignalWords => OwnSignalWords;
        static readonly string[] CurveKinds = { "c", "c2", "k", "k2" };
        static readonly string[] GradientKinds = { "color", "color2", "gradient", "gradient2", "random" };

        internal override void ReadNode(LevelRead r, JValue node, string path, int index, LvlLevel l, LvlNode n)
        {
            var pv = node.Get("particles");
            if (pv == null || pv.IsNull) return;
            string p = path + ".particles";
            // Unity has one renderer on a GameObject: a mesh's, or the particles'
            if (n.Mesh.HasValue || n.Primitive != null)
            {
                r.Warn(p, "a node with a mesh or a primitive cannot have a particle system. " + LeftOut);
                return;
            }
            try
            {
                var part = System(r, pv, p);
                part.Path = p;
                n.Parts.Set(part);
            }
            catch (LevelReader.Mistake m) { r.Warn(m.Path, m.What + " " + LeftOut); }
        }

        internal override void CheckLevel(LevelRead r, LvlLevel l)
        {
            var nodes = l.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                var s = nodes[i].Parts.Get<ParticlesPart>();
                if (s == null) continue;
                foreach (var sub in s.Subs)
                {
                    if (sub.Key == i || sub.Key >= nodes.Count || nodes[sub.Key].Parts.Get<ParticlesPart>() == null)
                    {
                        r.Warn(sub.Value, "names no other node with a particle system. " + LeftOut);
                        nodes[i].Parts.Set<ParticlesPart>(null);
                        break;
                    }
                }
            }
            int systems = 0, particles = 0, trails = 0, collision = 0, subs = 0;
            foreach (var n in nodes)
            {
                var s = n.Parts.Get<ParticlesPart>();
                if (s == null) continue;
                systems++;
                particles += s.MaxParticles;
                if (s.Trails) trails++;
                if (s.Collision) collision++;
                subs += s.Subs.Count;
                if (systems > ParticlesSpec.MaxSystems) throw new LevelReader.Mistake(s.Path, "the level has more than " + ParticlesSpec.MaxSystems + " particle systems.");
                if (particles > ParticlesSpec.MaxLevelParticles)
                    throw new LevelReader.Mistake(s.Path, "the level's particle systems have more than " + ParticlesSpec.MaxLevelParticles + " particles in all (their maxParticles added up).");
                if (trails > ParticlesSpec.MaxTrails) throw new LevelReader.Mistake(s.Path, "more than " + ParticlesSpec.MaxTrails + " particle systems of the level have trails.");
                if (collision > ParticlesSpec.MaxCollision) throw new LevelReader.Mistake(s.Path, "more than " + ParticlesSpec.MaxCollision + " particle systems of the level have collision.");
                if (subs > ParticlesSpec.MaxSubEmitters) throw new LevelReader.Mistake(s.Path, "the level has more than " + ParticlesSpec.MaxSubEmitters + " sub emitters.");
            }
        }

        internal override string DigestNode(LvlNode n)
        {
            var s = n.Parts.Get<ParticlesPart>();
            if (s == null) return null;
            var mods = new List<string>();
            foreach (var m in s.Texts)
            {
                var fs = new List<string>();
                foreach (var kv in m.Value) fs.Add(kv.Key + "=" + kv.Value);
                mods.Add(m.Key + "{" + string.Join(",", fs.ToArray()) + "}");
            }
            return "particles " + string.Join(";", mods.ToArray());
        }

        internal override void Budget(LvlLevel l, LevelBudget b)
        {
            // each live particle is two triangles at most (a billboard), more with trails; the export adds mesh particles' own
            long tris = 0;
            foreach (var n in l.Nodes)
            {
                var s = n.Parts.Get<ParticlesPart>();
                if (s != null) tris += 2L * s.MaxParticles * (s.Trails ? 3 : 1);
            }
            if (tris > 0) b.Add(LevelBudget.Kind.Triangles, tris, "particles");
        }

        // ------------------------------------------------------------------------------------------ a system
        static ParticlesPart System(LevelRead r, JValue v, string p)
        {
            LevelReader.Obj(v, p);
            for (int k = 0; k < ParticlesSpec.RefusedNames.Length; k++)
            {
                var x = v.Get(ParticlesSpec.RefusedNames[k]);
                if (x != null && !x.IsNull) throw new LevelReader.Mistake(p + "." + ParticlesSpec.RefusedNames[k], ParticlesSpec.RefusedWhy[k] + ".");
            }
            var s = new ParticlesPart { Json = v };
            var kinds = new Dictionary<string, string>(StringComparer.Ordinal);
            var values = new Dictionary<string, JValue>(StringComparer.Ordinal);
            foreach (var m in ParticlesSpec.Modules)
            {
                var mv = v.Get(m);
                string mp = p + "." + m;
                if (mv == null || mv.IsNull)
                {
                    if (Array.IndexOf(ParticlesSpec.Required, m) >= 0) throw new LevelReader.Mistake(mp, "is required.");
                    continue;
                }
                var got = new List<KeyValuePair<string, string>>();
                if (m == "subEmitters")
                {
                    got.Add(new KeyValuePair<string, string>("list", SubEmitters(mv, mp, s.Subs)));
                    s.Texts.Add(new KeyValuePair<string, List<KeyValuePair<string, string>>>(m, got));
                    continue;
                }
                LevelReader.Obj(mv, mp);
                var fields = ParticlesSpec.Of(m);
                foreach (var f in fields)
                {
                    var fv = mv.Get(f.Name);
                    if (fv == null || fv.IsNull) continue;
                    string fp = mp + "." + f.Name;
                    string text = ValueText(r, f, fv, fp);
                    if (f.Kind == "curve") kinds[m + "." + f.Name] = Curve(fv, fp, f.Lo, f.Hi, out string kind) != null ? kind : null;
                    values[m + "." + f.Name] = fv;
                    got.Add(new KeyValuePair<string, string>(f.Name, text));
                }
                foreach (var f in fields)
                {
                    if (f.Kind == "mesh" && !values.ContainsKey(m + "." + f.Name) && values.TryGetValue(m + "." + f.NeedsField, out var need)
                        && need.Kind == JKind.String && need.String == f.NeedsValue)
                        throw new LevelReader.Mistake(mp + "." + f.Name, "is required when " + f.NeedsField + " is " + f.NeedsValue + ".");
                    if (f.Kind == "material" && f.Flag && !values.ContainsKey(m + "." + f.Name)) throw new LevelReader.Mistake(mp + "." + f.Name, "is required.");
                }
                s.Texts.Add(new KeyValuePair<string, List<KeyValuePair<string, string>>>(m, got));
            }
            for (int k = 0; k < ParticlesSpec.SameModeModules.Length; k++)
            {
                string m = ParticlesSpec.SameModeModules[k];
                var names = ParticlesSpec.SameModeNames[k];
                var have = new HashSet<string>(StringComparer.Ordinal);
                foreach (var n in names) if (kinds.TryGetValue(m + "." + n, out var kind)) have.Add(kind);
                if (have.Count > 1)
                {
                    var head = new string[names.Length - 1];
                    Array.Copy(names, head, head.Length);
                    throw new LevelReader.Mistake(p + "." + m, string.Join(", ", head) + ", and " + names[names.Length - 1] + " must be curves of one kind.");
                }
            }
            var trails = v.Get("trails");
            if (trails != null && !trails.IsNull)
            {
                s.Trails = true;
                if (!values.ContainsKey("renderer.trailMaterial")) throw new LevelReader.Mistake(p + ".renderer.trailMaterial", "is required when the system has trails.");
            }
            var col = v.Get("collision");
            s.Collision = col != null && !col.IsNull;
            if (values.TryGetValue("main.maxParticles", out var max)) s.MaxParticles = (int)max.Number;
            return s;
        }

        // ------------------------------------------------------------------------------------------ values
        /// <summary>
        /// one field's value by its kind, checked: its text as the digest writes it. A mesh and a material are checked
        /// against items.json (r null: not checked, for TubeKit for Unity's round trip test)
        /// </summary>
        internal static string ValueText(LevelRead r, PField f, JValue v, string p)
        {
            switch (f.Kind)
            {
                case "bool":
                    if (v.Kind != JKind.Bool) throw new LevelReader.Mistake(p, "must be true or false.");
                    return v.Bool ? "1" : "0";
                case "num":
                    return N(LevelReader.Num(v, p, f.LoF, f.HiF, false));
                case "int":
                    return LevelReader.Int(v, p, (int)f.Lo, (int)f.Hi).ToString(CultureInfo.InvariantCulture);
                case "enum":
                    return LevelReader.Enum(v, p, f.Allowed);
                case "vec2":
                    return V(LevelReader.Vec(v, p, 2));
                case "vec3":
                    return V(LevelReader.Vec(v, p, 3));
                case "curve":
                    return Curve(v, p, f.Lo, f.Hi, out _);
                case "gradient":
                    return Gradient(v, p);
                case "mesh":
                {
                    int id = LevelReader.Int(v, p, 0, int.MaxValue);
                    if (r == null) return id.ToString(CultureInfo.InvariantCulture);
                    var m = r.Items.Mesh(id);
                    if (m == null) throw new LevelReader.Mistake(p, "items.json has no mesh " + id + ".");
                    if (m.Broken != null) throw new LevelReader.Mistake(p, m.Broken);
                    return id.ToString(CultureInfo.InvariantCulture);
                }
                case "material":
                {
                    if (v.Kind != JKind.String || v.String.Length == 0) throw new LevelReader.Mistake(p, "must be text.");
                    if (r == null) return v.String;
                    var m = r.Items.Material(v.String);
                    if (m == null) throw new LevelReader.Mistake(p, "items.json has no material " + v.String + ".");
                    if (m.Broken != null) throw new LevelReader.Mistake(p, m.Broken);
                    if (m.Particle == null) throw new LevelReader.Mistake(p, "the material " + v.String + " is not a particle material.");
                    return v.String;
                }
                case "streams":
                {
                    if (v.Kind != JKind.Array || v.Items.Count == 0) throw new LevelReader.Mistake(p, "must be a list of vertex streams.");
                    var seen = new List<string>();
                    for (int k = 0; k < v.Items.Count; k++)
                    {
                        string sp = p + "[" + k + "]";
                        string s = LevelReader.Enum(v.Items[k], sp, ParticlesSpec.Streams);
                        if (seen.Contains(s)) throw new LevelReader.Mistake(sp, "names the stream " + s + " twice.");
                        seen.Add(s);
                    }
                    return "[" + string.Join(" ", seen.ToArray()) + "]";
                }
                case "bursts":
                    return Bursts(v, p);
            }
            throw new InvalidOperationException("unknown kind " + f.Kind);
        }

        static string Bursts(JValue v, string p)
        {
            if (v.Kind != JKind.Array || v.Items.Count > ParticlesSpec.MaxBursts) throw new LevelReader.Mistake(p, "must be a list of at most " + ParticlesSpec.MaxBursts + " bursts.");
            var out_ = new List<string>();
            for (int k = 0; k < v.Items.Count; k++)
            {
                string bp = p + "[" + k + "]";
                var e = v.Items[k];
                LevelReader.Obj(e, bp);
                var t = e.Get("time");
                if (t == null || t.IsNull) throw new LevelReader.Mistake(bp + ".time", "is required.");
                var c = e.Get("count");
                if (c == null || c.IsNull) throw new LevelReader.Mistake(bp + ".count", "is required.");
                float time = LevelReader.Num(t, bp + ".time", 0f, float.MaxValue, false);
                string count = Curve(c, bp + ".count", 0, double.NaN, out _);
                int cycles = LevelReader.OptInt(e, "cycles", bp + ".cycles", 0, int.MaxValue, 1);
                float interval = LevelReader.OptNum(e, "interval", bp + ".interval", 0f, float.MaxValue, 0.01f);
                float prob = LevelReader.OptNum(e, "probability", bp + ".probability", 0f, 1f, 1f);
                out_.Add("(" + N(time) + " " + count + " " + cycles.ToString(CultureInfo.InvariantCulture) + " " + N(interval) + " " + N(prob) + ")");
            }
            return "[" + string.Join(" ", out_.ToArray()) + "]";
        }

        static string SubEmitters(JValue v, string p, List<KeyValuePair<int, string>> subs)
        {
            if (v.Kind != JKind.Array || v.Items.Count == 0) throw new LevelReader.Mistake(p, "must be a list of sub emitters.");
            var out_ = new List<string>();
            for (int k = 0; k < v.Items.Count; k++)
            {
                string sp = p + "[" + k + "]";
                var e = v.Items[k];
                LevelReader.Obj(e, sp);
                int node = LevelReader.ReqInt(e, "node", sp + ".node", 0, int.MaxValue);
                string type = LevelReader.ReqEnum(e, "type", sp + ".type", ParticlesSpec.SubTypes);
                var inherit = new List<string>();
                var list = LevelReader.OptList(e, "inherit", sp + ".inherit");
                for (int j = 0; j < list.Count; j++)
                {
                    string ip = sp + ".inherit[" + j + "]";
                    string s = LevelReader.Enum(list[j], ip, ParticlesSpec.SubInherit);
                    if (inherit.Contains(s)) throw new LevelReader.Mistake(ip, "names " + s + " twice.");
                    inherit.Add(s);
                }
                float prob = LevelReader.OptNum(e, "probability", sp + ".probability", 0f, 1f, 1f);
                subs.Add(new KeyValuePair<int, string>(node, sp + ".node"));
                out_.Add("(" + node.ToString(CultureInfo.InvariantCulture) + " " + type + " [" + string.Join(" ", inherit.ToArray()) + "] " + N(prob) + ")");
            }
            return "[" + string.Join(" ", out_.ToArray()) + "]";
        }

        /// <summary>a MinMaxCurve: {"c": v}, {"c2": [min, max]}, {"k": keys, "x": multiplier}, or {"k2": [keys, keys], "x": multiplier}</summary>
        static string Curve(JValue v, string p, double lo, double hi, out string kind)
        {
            LevelReader.Obj(v, p);
            kind = null;
            foreach (var k in CurveKinds)
            {
                var x = v.Get(k);
                if (x == null || x.IsNull) continue;
                if (kind != null) { kind = null; break; }
                kind = k;
            }
            int count = 0;
            foreach (var k in CurveKinds) { var x = v.Get(k); if (x != null && !x.IsNull) count++; }
            if (count != 1) throw new LevelReader.Mistake(p, "must have one of c, c2, k, and k2.");
            bool hasLo = !double.IsNaN(lo), hasHi = !double.IsNaN(hi);
            float flo = hasLo ? (float)lo : float.MinValue, fhi = hasHi ? (float)hi : float.MaxValue;
            if (kind == "c") return "c(" + N(LevelReader.Num(v.Get("c"), p + ".c", flo, fhi, false)) + ")";
            if (kind == "c2")
            {
                var a = LevelReader.Vec(v.Get("c2"), p + ".c2", 2);
                foreach (var x in a)
                {
                    if (hasHi && (x < lo || x > hi)) throw new LevelReader.Mistake(p + ".c2", "must be 2 numbers from " + N((float)lo) + " to " + N((float)hi) + ".");
                    if (hasLo && x < lo) throw new LevelReader.Mistake(p + ".c2", "must be 2 numbers, " + N((float)lo) + " or more.");
                }
                return "c2" + V(a);
            }
            float mult = 1f;
            var xv = v.Get("x");
            if (xv != null && !xv.IsNull) mult = LevelReader.Num(xv, p + ".x", hasLo ? 0f : float.MinValue, fhi, false);
            if (kind == "k") return "k" + Keys(v.Get("k"), p + ".k", lo, hi) + "x(" + N(mult) + ")";
            var two = v.Get("k2");
            if (two.Kind != JKind.Array || two.Items.Count != 2) throw new LevelReader.Mistake(p + ".k2", "must be 2 lists of keys.");
            return "k2" + Keys(two.Items[0], p + ".k2[0]", lo, hi) + Keys(two.Items[1], p + ".k2[1]", lo, hi) + "x(" + N(mult) + ")";
        }

        static string Keys(JValue v, string p, double lo, double hi)
        {
            if (v.Kind != JKind.Array || v.Items.Count < 1 || v.Items.Count > ParticlesSpec.MaxKeys)
                throw new LevelReader.Mistake(p, "must be a list of 1 to " + ParticlesSpec.MaxKeys + " keys.");
            var out_ = new List<string>();
            for (int k = 0; k < v.Items.Count; k++)
            {
                string kp = p + "[" + k + "]";
                var a = LevelReader.Vec(v.Items[k], kp, 7);
                if (!double.IsNaN(hi) && (a[1] < lo || a[1] > hi)) throw new LevelReader.Mistake(kp, "its value must be from " + N((float)lo) + " to " + N((float)hi) + ".");
                if (!double.IsNaN(lo) && a[1] < lo) throw new LevelReader.Mistake(kp, "its value must be " + N((float)lo) + " or more.");
                if (a[6] != 0f && a[6] != 1f && a[6] != 2f && a[6] != 3f) throw new LevelReader.Mistake(kp, "its weighted mode must be 0, 1, 2, or 3.");
                out_.Add(V(a));
            }
            return "[" + string.Join(" ", out_.ToArray()) + "]";
        }

        static string Color4(JValue v, string p)
        {
            var a = LevelReader.Vec(v, p, 4);
            if (a[0] < 0f || a[1] < 0f || a[2] < 0f || a[3] < 0f || a[3] > 1f) throw new LevelReader.Mistake(p, "must be 4 numbers, 0 or more, the alpha at most 1.");
            return V(a);
        }

        static string Gradient(JValue v, string p)
        {
            LevelReader.Obj(v, p);
            string kind = null;
            int count = 0;
            foreach (var k in GradientKinds)
            {
                var x = v.Get(k);
                if (x == null || x.IsNull) continue;
                count++;
                if (kind == null) kind = k;
            }
            if (count != 1) throw new LevelReader.Mistake(p, "must have one of color, color2, gradient, gradient2, and random.");
            var val = v.Get(kind);
            if (kind == "color") return "color" + Color4(val, p + ".color");
            if (kind == "color2")
            {
                if (val.Kind != JKind.Array || val.Items.Count != 2) throw new LevelReader.Mistake(p + ".color2", "must be 2 colors.");
                return "color2" + Color4(val.Items[0], p + ".color2[0]") + Color4(val.Items[1], p + ".color2[1]");
            }
            if (kind == "gradient2")
            {
                if (val.Kind != JKind.Array || val.Items.Count != 2) throw new LevelReader.Mistake(p + ".gradient2", "must be 2 gradients.");
                return "gradient2" + G(val.Items[0], p + ".gradient2[0]") + G(val.Items[1], p + ".gradient2[1]");
            }
            return kind + G(val, p + "." + kind);
        }

        static string G(JValue v, string p)
        {
            LevelReader.Obj(v, p);
            var mv = v.Get("mode");
            string text = mv == null || mv.IsNull ? "Blend" : LevelReader.Enum(mv, p + ".mode", ParticlesSpec.GradientModes);
            foreach (var key in new[] { "colors", "alphas" })
            {
                int n = key == "colors" ? 4 : 2;
                var list = v.Get(key);
                if (list == null || list.Kind != JKind.Array || list.Items.Count < 1 || list.Items.Count > ParticlesSpec.MaxGradientKeys)
                    throw new LevelReader.Mistake(p + "." + key, "must be a list of 1 to " + ParticlesSpec.MaxGradientKeys + " keys.");
                var parts = new List<string>();
                for (int k = 0; k < list.Items.Count; k++)
                {
                    string kp = p + "." + key + "[" + k + "]";
                    var a = LevelReader.Vec(list.Items[k], kp, n);
                    bool bad = a[0] < 0f || a[0] > 1f || (n == 2 && a[1] > 1f);
                    for (int j = 1; j < n; j++) if (a[j] < 0f) bad = true;
                    if (bad) throw new LevelReader.Mistake(kp, "must be a time from 0 to 1 and " + (n == 4 ? "a color, 0 or more." : "an alpha from 0 to 1."));
                    parts.Add(V(a));
                }
                text += "[" + string.Join(" ", parts.ToArray()) + "]";
            }
            return text;
        }

        /// <summary>a number as the digest writes it: rounded to 5 places</summary>
        internal static string N(float f)
        {
            double v = Math.Round((double)f, 5);
            return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
        }

        static string V(float[] a)
        {
            var s = new string[a.Length];
            for (int k = 0; k < a.Length; k++) s[k] = N(a[k]);
            return "(" + string.Join(" ", s) + ")";
        }
    }

    /// <summary>what the particles feature read of a node: the checked JSON, and what the level's limits count</summary>
    internal sealed class ParticlesPart
    {
        internal JValue Json;
        internal string Path;
        internal int MaxParticles = 1000;
        internal bool Trails, Collision;
        /// <summary>each sub emitter's node index and the path of its field</summary>
        internal readonly List<KeyValuePair<int, string>> Subs = new List<KeyValuePair<int, string>>();
        /// <summary>each module's fields as the digest writes them, in order</summary>
        internal readonly List<KeyValuePair<string, List<KeyValuePair<string, string>>>> Texts = new List<KeyValuePair<string, List<KeyValuePair<string, string>>>>();
    }
}
