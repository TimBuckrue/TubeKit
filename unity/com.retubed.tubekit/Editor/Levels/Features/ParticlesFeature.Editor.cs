// TubeKit for Unity's part of the level feature "particles" (the reading part is Editor\Shared\ParticlesFeature.cs): a
// Particle System and its renderer, Unity's own inspector as it is, read into the node's "particles" of levels.json.
// ParticlesExport.cs (written from the one list of fields) reads each field. Here: the checks, ParticlesOut (how each
// value is written, and what had to change), the material and mesh, the sub emitters, and the limits.
//
// The walk makes a node of each GameObject with a Particle System (IsContent). Its JSON is made after the walk (Export),
// when every node has its index, so a sub emitter can name another node.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class ParticlesFeature
    {
        /// <summary>a node's particle system as the export wrote it, for WriteNode</summary>
        sealed class ParticlesWrite
        {
            internal JsonOut.Obj Json;
        }

        static readonly ConditionalWeakTable<PackageBuild, Dictionary<Material, string>> madeMaterials = new ConditionalWeakTable<PackageBuild, Dictionary<Material, string>>();

        internal override bool IsContent(GameObject go) => go.GetComponent<ParticleSystem>() != null;

        internal override bool Handles(Component c) => c is ParticleSystem || c is ParticleSystemRenderer;

        // the action words Play Particles and Stop Particles in TubeKit On Signal's menu: offered on an object with a Particle System
        internal override string SignalWordLabel(string word) => word == DoPlayParticles ? "Play Particles" : word == DoStopParticles ? "Stop Particles" : null;

        internal override bool CanDo(string word, GameObject go) =>
            (word == DoPlayParticles || word == DoStopParticles) && go != null && go.GetComponent<ParticleSystem>() != null;

        internal override string Since => "1.2.0";

        internal override string OlderTubeKit(LvlLevel l)
        {
            foreach (var n in l.Nodes) if (n.Parts.Get<ParticlesWrite>() != null || n.Parts.Get<ParticlesPart>() != null) return "leaves its particle systems out";
            return null;
        }

        internal override void WriteNode(JsonOut.Obj node, LvlNode n)
        {
            var w = n.Parts.Get<ParticlesWrite>();
            if (w != null) node.Add("particles", w.Json);
        }

        /// <summary>the game's gravity, in m/s2: about half of Unity's 9.81, measured in the game</summary>
        internal const float GameGravity = 5f;

        static bool UsesGravity(ParticleSystem ps)
        {
            var g = ps.main.gravityModifier;
            switch (g.mode)
            {
                case ParticleSystemCurveMode.Constant: return g.constant != 0f;
                case ParticleSystemCurveMode.TwoConstants: return g.constantMin != 0f || g.constantMax != 0f;
                default: return g.curveMultiplier != 0f;
            }
        }

        internal override void Export(LevelExport e)
        {
            int systems = 0, particles = 0, trails = 0, collision = 0, subs = 0;
            bool gravityNoted = false;
            foreach (var ps in e.Find<ParticleSystem>())
            {
                int index = e.NodeIndex(ps != null ? ps.gameObject : null);
                if (index < 0) continue;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                var c = new ParticlesOut(e, ps);
                if (!Check(e, ps, r, c)) continue;
                if (!gravityNoted && UsesGravity(ps))
                {
                    gravityNoted = true;
                    e.Note("The game's gravity is 5 m/s2, about half of Unity's 9.81, so particles with gravity, such as those of " + ps.name
                           + ", rise twice as high and fall half as fast in the game as Unity shows them. For the look of Unity's preview, set Gravity Modifier to about 2. To preview them as the game plays them, set the project's Gravity to -5 in Project Settings > Physics.", ps);
                }
                var root = ParticlesExport.System(ps, r, c);
                if (c.Refused) continue;
                var n = e.Lvl.Nodes[index];
                n.Parts.Set(new ParticlesWrite { Json = root });
                n.Parts.Set(new ParticlesPart { MaxParticles = ps.main.maxParticles, Trails = ps.trails.enabled, Collision = ps.collision.enabled && c.Carries("collision") });
                systems++;
                particles += ps.main.maxParticles;
                if (ps.trails.enabled) trails++;
                if (ps.collision.enabled && c.Carries("collision")) collision++;
                subs += c.SubEmitterCount;
                Limits(e, ps, systems, particles, trails, collision, subs);
            }
        }

        static void Limits(LevelExport e, ParticleSystem ps, int systems, int particles, int trails, int collision, int subs)
        {
            if (systems == ParticlesSpec.MaxSystems + 1)
                e.Error("The level has more than " + ParticlesSpec.MaxSystems + " Particle Systems. Remove some.", ps);
            if (particles > ParticlesSpec.MaxLevelParticles && particles - ps.main.maxParticles <= ParticlesSpec.MaxLevelParticles)
                e.Error("The level's Particle Systems have more than " + ParticlesSpec.MaxLevelParticles.ToString("N0", CultureInfo.InvariantCulture)
                        + " particles in all (their Max Particles added up). Lower Max Particles.", ps);
            if (trails == ParticlesSpec.MaxTrails + 1 && ps.trails.enabled)
                e.Error("More than " + ParticlesSpec.MaxTrails + " Particle Systems of the level have Trails. Turn some off.", ps);
            if (collision == ParticlesSpec.MaxCollision + 1 && ps.collision.enabled)
                e.Error("More than " + ParticlesSpec.MaxCollision + " Particle Systems of the level have Collision. Turn some off.", ps);
            if (subs > ParticlesSpec.MaxSubEmitters && subs - ps.subEmitters.subEmittersCount <= ParticlesSpec.MaxSubEmitters)
                e.Error("The level has more than " + ParticlesSpec.MaxSubEmitters + " sub emitters. Remove some.", ps);
        }

        static void Turn(LevelExport e, Issue i, ParticleSystem ps, string label, Action off)
        {
            if (i == null) return;
            i.FixLabel = label;
            i.Fix = () => ExportFix.Change(label, ps, off);
        }

        /// <summary>the checks of one system: false when it cannot be exported (an error is said)</summary>
        static bool Check(LevelExport e, ParticleSystem ps, ParticleSystemRenderer r, ParticlesOut c)
        {
            string who = "The Particle System " + ps.name;
            bool ok = true;
            if (r == null)
            {
                e.Error(who + " has no Particle System Renderer. Add one.", ps);
                return false;
            }
            // the modules the game cannot carry: left out, the system kept
            if (ps.lights.enabled)
                Turn(e, e.Warning(who + " has the Lights module on. The game does not draw particle lights: each would be a real light. The module is left out.", ps), ps,
                     "Turn off the Lights module", () => { var m = ps.lights; m.enabled = false; });
            if (ps.trigger.enabled)
                Turn(e, e.Warning(who + " has the Triggers module on. A level runs no scripts. The module is left out.", ps), ps,
                     "Turn off the Triggers module", () => { var m = ps.trigger; m.enabled = false; });
            if (ps.externalForces.enabled)
                Turn(e, e.Warning(who + " has the External Forces module on. Force fields are not part of a level. The module is left out.", ps), ps,
                     "Turn off the External Forces module", () => { var m = ps.externalForces; m.enabled = false; });
            if (ps.customData.enabled)
                Turn(e, e.Warning(who + " has the Custom Data module on. The game's particle shader does not read custom data. The module is left out.", ps), ps,
                     "Turn off the Custom Data module", () => { var m = ps.customData; m.enabled = false; });
            if (ps.textureSheetAnimation.enabled && ps.textureSheetAnimation.mode == ParticleSystemAnimationMode.Sprites)
            {
                c.Skip("textureSheetAnimation");
                e.Warning(who + " animates its texture sheet with Sprites. Use the mode Grid with one texture. The module is left out.", ps);
            }
            if (ps.collision.enabled && ps.collision.type == ParticleSystemCollisionType.Planes)
            {
                c.Skip("collision");
                e.Warning(who + " collides with Planes. Use the type World: its particles then collide with the level. The module is left out.", ps);
            }
            else if (ps.collision.enabled && ps.collision.mode == ParticleSystemCollisionMode.Collision2D)
            {
                c.Skip("collision");
                e.Warning(who + " collides in 2D. Use 3D. The module is left out.", ps);
            }
            if (ps.shape.enabled && ps.shape.texture != null)
                e.Note(who + " has a Texture on its Shape, which is left out.", ps);
            if (ps.main.useUnscaledTime)
                Turn(e, e.Warning(who + " uses Unscaled delta time. It is exported with Scaled, as the game's own particles.", ps), ps,
                     "Set Delta Time to Scaled", () => { var m = ps.main; m.useUnscaledTime = false; });
            if (ps.main.simulationSpace == ParticleSystemSimulationSpace.Custom)
                e.Warning(who + " simulates in a Custom space. It is exported with Local.", ps);
            // what makes the system wrong: errors
            if (ps.main.maxParticles > ParticlesSpec.MaxParticles)
            {
                var i = e.Error(who + " has Max Particles " + ps.main.maxParticles.ToString("N0", CultureInfo.InvariantCulture) + ", above the "
                                + ParticlesSpec.MaxParticles.ToString("N0", CultureInfo.InvariantCulture) + " a level's Particle System may have.", ps);
                Turn(e, i, ps, "Set Max Particles to " + ParticlesSpec.MaxParticles.ToString("N0", CultureInfo.InvariantCulture), () => { var m = ps.main; m.maxParticles = ParticlesSpec.MaxParticles; });
                ok = false;
            }
            var mat = r.sharedMaterial;
            if (r.renderMode == ParticleSystemRenderMode.None)
            {
                e.Error(who + " has the Render Mode None, so it draws nothing. Set a Render Mode.", r);
                ok = false;
            }
            if (mat == null)
            {
                e.Error(who + " has no material. Give its Renderer a material on " + MaterialBridge.UrpParticlesUnlit + ".", r);
                ok = false;
            }
            else ok &= MaterialCheck(e, who, mat, r, ps, false);
            if (ps.trails.enabled)
            {
                if (r.trailMaterial == null)
                {
                    e.Error(who + " has Trails but no Trail Material. Give its Renderer a Trail Material on " + MaterialBridge.UrpParticlesUnlit + ".", r);
                    ok = false;
                }
                else ok &= MaterialCheck(e, who, r.trailMaterial, r, ps, true);
            }
            if (ps.shape.enabled && ps.shape.shapeType == ParticleSystemShapeType.Mesh && ps.shape.mesh == null)
            {
                e.Error(who + " has the Shape Mesh but no mesh. Set its mesh.", ps);
                ok = false;
            }
            if (r.renderMode == ParticleSystemRenderMode.Mesh && r.mesh == null)
            {
                e.Error(who + " draws Meshes but has no mesh. Set the mesh on its Renderer.", r);
                ok = false;
            }
            // overdraw in VR: the largest live particle area
            float size = ps.main.startSize3D ? Mathf.Max(ps.main.startSizeX.constantMax, ps.main.startSizeY.constantMax) : ps.main.startSize.constantMax;
            if (ps.main.startSize.mode == ParticleSystemCurveMode.Curve || ps.main.startSize.mode == ParticleSystemCurveMode.TwoCurves)
                size *= ps.main.startSize.curveMultiplier;
            float area = ps.main.maxParticles * size * size;
            if (area > ParticlesSpec.MaxArea)
                e.Warning(who + " may cover " + area.ToString("N0", CultureInfo.InvariantCulture) + " square meters with particles at once (Max Particles times Start Size squared), above "
                          + ParticlesSpec.MaxArea.ToString("N0", CultureInfo.InvariantCulture) + ". Drawing them all costs much in VR. Lower Max Particles or Start Size.", ps);
            return ok;
        }

        static bool MaterialCheck(LevelExport e, string who, Material mat, ParticleSystemRenderer r, ParticleSystem ps, bool trail)
        {
            string shader = mat.shader != null ? mat.shader.name : "(none)";
            if (shader == MaterialBridge.UrpParticlesSimpleLit)
            {
                e.Error(who + " uses the material " + mat.name + " on " + shader + ", which the game draws black. Use " + MaterialBridge.UrpParticlesUnlit + ".", mat);
                return false;
            }
            if (shader != MaterialBridge.UrpParticlesUnlit)
            {
                e.Error(who + " uses the material " + mat.name + " on the shader " + shader + ". Use " + MaterialBridge.UrpParticlesUnlit + ".", mat);
                return false;
            }
            if (!e.Building)
            {
                // the build says the same through MaterialBridge.Export
                var errors = new List<string>();
                var warnings = new List<string>();
                MaterialBridge.ParticleProblems(mat, errors, warnings);
                foreach (var m in errors) e.Error(m, mat);
                foreach (var m in warnings) e.Warning(m, mat);
                if (errors.Count > 0) return false;
            }
            if (!trail && mat.HasProperty("_FlipbookBlending") && mat.GetFloat("_FlipbookBlending") > 0.5f)
            {
                var streams = new List<ParticleSystemVertexStream>();
                r.GetActiveVertexStreams(streams);
                if (!streams.Contains(ParticleSystemVertexStream.UV2) || !streams.Contains(ParticleSystemVertexStream.AnimBlend))
                {
                    var i = e.Warning(who + " uses Flip-Book Blending, which needs the vertex streams UV2 and AnimBlend. Add them under Custom Vertex Streams on its Renderer.", r);
                    i.FixLabel = "Add UV2 and AnimBlend";
                    i.Fix = () => ExportFix.Change("Add UV2 and AnimBlend", r, () =>
                    {
                        var list = new List<ParticleSystemVertexStream>();
                        r.GetActiveVertexStreams(list);
                        if (!list.Contains(ParticleSystemVertexStream.UV2)) list.Add(ParticleSystemVertexStream.UV2);
                        if (!list.Contains(ParticleSystemVertexStream.AnimBlend)) list.Add(ParticleSystemVertexStream.AnimBlend);
                        r.SetActiveVertexStreams(list);
                    });
                }
            }
            return true;
        }

        /// <summary>the package's ID of a particle material, exported once per build ("particle:" and its name: no material asset's name has a colon)</summary>
        internal static string MaterialId(PackageBuild build, Material m)
        {
            var made = madeMaterials.GetOrCreateValue(build);
            if (made.TryGetValue(m, out var have)) return have;
            string b = "particle:" + m.name, id = b;
            for (int k = 2; build.Doc.Material(id) != null; k++) id = b + " " + k;
            var d = MaterialBridge.Export(m, id, build, m);
            d.Id = id;
            build.Doc.Materials.Add(d);
            made[m] = id;
            return id;
        }
    }

    /// <summary>a Particle System into levels.json: the entry point, around the written ParticlesExport.Modules</summary>
    internal static partial class ParticlesExport
    {
        internal static JsonOut.Obj System(ParticleSystem ps, ParticleSystemRenderer r, ParticlesOut c)
        {
            var root = new JsonOut.Obj();
            Modules(ps, r, root, c);
            return root;
        }
    }

    /// <summary>
    /// How ParticlesExport writes each value: numbers within the field's rule (a value outside is set to the nearest, with a
    /// warning, or refused), curves, gradients, enum values the game takes (or their fallback), meshes and materials added to
    /// the package, the vertex streams, bursts, and sub emitters.
    /// </summary>
    internal sealed class ParticlesOut
    {
        readonly LevelExport e;
        readonly ParticleSystem ps;
        readonly HashSet<string> skipped = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>a value the game cannot take was found: the system is left out (an error was said)</summary>
        internal bool Refused;
        internal int SubEmitterCount;
        /// <summary>the package being built, or null for the inspector's checks</summary>
        internal readonly PackageBuild Build;

        internal ParticlesOut(LevelExport e, ParticleSystem ps)
        {
            this.e = e;
            this.ps = ps;
            Build = e != null ? e.Build : null;
        }

        /// <summary>for TubeKit for Unity's own tests: a build with no level</summary>
        internal ParticlesOut(PackageBuild build, ParticleSystem ps)
        {
            this.ps = ps;
            Build = build;
        }

        string Who => "The Particle System " + (ps != null ? ps.name : "");

        void Warn(string m) { if (e != null) e.Warning(m, ps); }

        void Err(string m)
        {
            Refused = true;
            if (e != null) e.Error(m, ps);
        }

        internal void Skip(string module) => skipped.Add(module);

        internal bool Carries(string module) => !skipped.Contains(module);

        internal void Add(JsonOut.Obj o, string key, JsonOut.Node node)
        {
            if (node != null) o.Add(key, node);
        }

        static string Label(string module, string field) => ObjectNames.NicifyVariableName(field) + " of " + ObjectNames.NicifyVariableName(module);

        internal JsonOut.Node Num(string module, string field, float v)
        {
            var f = ParticlesSpec.Find(module, field);
            if (float.IsNaN(v) || float.IsInfinity(v))
            {
                Warn(Who + " has " + Label(module, field) + " that is not a number. It is exported as 0.");
                v = 0f;
            }
            if (f != null && (v < f.LoF || v > f.HiF))
            {
                float to = Mathf.Clamp(v, f.LoF, f.HiF);
                Warn(Who + " has " + Label(module, field) + " " + ParticlesFeature.N(v) + ", outside what the game takes. It is exported as " + ParticlesFeature.N(to) + ".");
                v = to;
            }
            return JsonOut.Num(v);
        }

        internal JsonOut.Node Int(string module, string field, int v)
        {
            var f = ParticlesSpec.Find(module, field);
            if (f != null && (v < f.Lo || v > f.Hi))
            {
                int to = (int)Math.Max(f.Lo, Math.Min(f.Hi, v));
                // Max Particles has its own error (Check); a field that clamps says it here
                if (f.Flag) Warn(Who + " has " + Label(module, field) + " " + v + ", outside what the game takes. It is exported as " + to + ".");
                else Refused = true;
                v = to;
            }
            return JsonOut.Int(v);
        }

        internal JsonOut.Node Enum(string module, string field, string v)
        {
            var f = ParticlesSpec.Find(module, field);
            if (f == null || Array.IndexOf(f.Allowed, v) >= 0) return JsonOut.Text(v);
            if (f.Fallback != null)
            {
                // a Custom simulation space has its own warning (Check)
                if (!(field == "simulationSpace" && module == "main"))
                    Warn(Who + " has " + Label(module, field) + " " + ObjectNames.NicifyVariableName(v) + ", which the game cannot do. It is exported as " + ObjectNames.NicifyVariableName(f.Fallback) + ".");
                return JsonOut.Text(f.Fallback);
            }
            if (module == "shape" && field == "shapeType")
                Err(Who + " has the Shape " + ObjectNames.NicifyVariableName(v) + ", which the game cannot use. Use a primitive shape or the shape Mesh.");
            else if (module == "renderer" && field == "renderMode") Refused = true;
            else Err(Who + " has " + Label(module, field) + " " + ObjectNames.NicifyVariableName(v) + ", which the game cannot do.");
            return null;
        }

        internal JsonOut.Node Vec(Vector2 v) => Arr(v.x, v.y);
        internal JsonOut.Node Vec(Vector3 v) => Arr(v.x, v.y, v.z);

        static JsonOut.Arr Arr(params float[] xs)
        {
            var a = new JsonOut.Arr();
            foreach (var x in xs) a.Add(JsonOut.Num(x));
            return a;
        }

        internal JsonOut.Node Curve(string module, string field, ParticleSystem.MinMaxCurve c)
        {
            var f = ParticlesSpec.Find(module, field);
            float lo = f != null && !double.IsNaN(f.Lo) ? (float)f.Lo : float.MinValue;
            float hi = f != null && !double.IsNaN(f.Hi) ? (float)f.Hi : float.MaxValue;
            bool clamped = false;
            float L(float x)
            {
                if (float.IsNaN(x) || float.IsInfinity(x)) { clamped = true; return Mathf.Max(lo, 0f); }
                if (x < lo) { clamped = true; return lo; }
                if (x > hi) { clamped = true; return hi; }
                return x;
            }
            float M(float x) => L(lo > float.MinValue ? Mathf.Max(0f, x) : x);
            var o = new JsonOut.Obj();
            switch (c.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    o.Add("c", JsonOut.Num(L(c.constant)));
                    break;
                case ParticleSystemCurveMode.TwoConstants:
                    o.Add("c2", Arr(L(c.constantMin), L(c.constantMax)));
                    break;
                case ParticleSystemCurveMode.Curve:
                    o.Add("k", Keys(c.curve, L, module, field));
                    o.Add("x", JsonOut.Num(M(c.curveMultiplier)));
                    break;
                default:
                    var two = new JsonOut.Arr();
                    two.Add(Keys(c.curveMin, L, module, field));
                    two.Add(Keys(c.curveMax, L, module, field));
                    o.Add("k2", two);
                    o.Add("x", JsonOut.Num(M(c.curveMultiplier)));
                    break;
            }
            if (clamped)
                Warn(Who + " has " + Label(module, field) + " outside " + (hi < float.MaxValue ? ParticlesFeature.N(lo) + " to " + ParticlesFeature.N(hi) : ParticlesFeature.N(lo) + " or more")
                     + ", which the game cannot take. Those values are exported at the nearest it takes.");
            return o;
        }

        JsonOut.Arr Keys(AnimationCurve curve, Func<float, float> value, string module, string field)
        {
            var a = new JsonOut.Arr();
            var keys = curve != null ? curve.keys : new Keyframe[0];
            if (keys.Length == 0) keys = new[] { new Keyframe(0f, 0f) };
            if (keys.Length > ParticlesSpec.MaxKeys)
            {
                Err(Who + " has a curve of " + keys.Length + " keys on " + Label(module, field) + ". A level's curve has at most " + ParticlesSpec.MaxKeys + ".");
                return a;
            }
            foreach (var k in keys)
                a.Add(Arr(k.time, value(k.value), Tangent(k.inTangent), Tangent(k.outTangent), k.inWeight, k.outWeight, (float)(int)k.weightedMode));
            return a;
        }

        /// <summary>an infinite tangent (a step) is written as a very steep one: JSON has no infinity</summary>
        static float Tangent(float t) => float.IsNaN(t) ? 0f : Mathf.Clamp(t, -1e6f, 1e6f);

        internal JsonOut.Node Gradient(ParticleSystem.MinMaxGradient g)
        {
            var o = new JsonOut.Obj();
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Color:
                    o.Add("color", C(g.color));
                    break;
                case ParticleSystemGradientMode.TwoColors:
                    var two = new JsonOut.Arr();
                    two.Add(C(g.colorMin));
                    two.Add(C(g.colorMax));
                    o.Add("color2", two);
                    break;
                case ParticleSystemGradientMode.Gradient:
                    o.Add("gradient", G(g.gradient));
                    break;
                case ParticleSystemGradientMode.TwoGradients:
                    var both = new JsonOut.Arr();
                    both.Add(G(g.gradientMin));
                    both.Add(G(g.gradientMax));
                    o.Add("gradient2", both);
                    break;
                default:
                    o.Add("random", G(g.gradient));
                    break;
            }
            return o;
        }

        static JsonOut.Node C(Color c) => Arr(Mathf.Max(0f, c.r), Mathf.Max(0f, c.g), Mathf.Max(0f, c.b), Mathf.Clamp01(c.a));

        static JsonOut.Node G(Gradient g)
        {
            var o = new JsonOut.Obj();
            if (g == null) g = new Gradient();
            o.Add("mode", JsonOut.Text(g.mode.ToString()));
            var cs = new JsonOut.Arr();
            foreach (var k in g.colorKeys) cs.Add(Arr(Mathf.Clamp01(k.time), Mathf.Max(0f, k.color.r), Mathf.Max(0f, k.color.g), Mathf.Max(0f, k.color.b)));
            o.Add("colors", cs);
            var al = new JsonOut.Arr();
            foreach (var k in g.alphaKeys) al.Add(Arr(Mathf.Clamp01(k.time), Mathf.Clamp01(k.alpha)));
            o.Add("alphas", al);
            return o;
        }

        internal JsonOut.Node Mesh(string module, string field, Mesh mesh)
        {
            if (mesh == null) return null;
            if (Build == null) return JsonOut.Int(0);
            int id = Build.AddMesh(mesh, ps);
            if (id < 0) { Refused = true; return null; }
            return JsonOut.Int(id);
        }

        internal JsonOut.Node Material(string module, string field, Material m)
        {
            if (m == null) return null;
            if (Build == null) return JsonOut.Text("particle:" + m.name);
            return JsonOut.Text(ParticlesFeature.MaterialId(Build, m));
        }

        internal JsonOut.Node Streams(ParticleSystemRenderer r)
        {
            var list = new List<ParticleSystemVertexStream>();
            r.GetActiveVertexStreams(list);
            var a = new JsonOut.Arr();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in list)
            {
                string n = s.ToString();
                if (Array.IndexOf(ParticlesSpec.Streams, n) >= 0 && seen.Add(n)) a.Add(JsonOut.Text(n));
            }
            return seen.Count > 0 ? a : null;
        }

        internal JsonOut.Node Bursts(ParticleSystem.EmissionModule em)
        {
            int count = em.burstCount;
            if (count == 0) return null;
            if (count > ParticlesSpec.MaxBursts)
            {
                Err(Who + " has " + count + " bursts. A level's Particle System has at most " + ParticlesSpec.MaxBursts + ".");
                return null;
            }
            var bursts = new ParticleSystem.Burst[count];
            em.GetBursts(bursts);
            var a = new JsonOut.Arr();
            foreach (var b in bursts)
            {
                var o = new JsonOut.Obj();
                o.Add("time", JsonOut.Num(Mathf.Max(0f, b.time)));
                o.Add("count", Curve("emission", "rateOverTime", b.count));
                o.Add("cycles", JsonOut.Int(Math.Max(0, b.cycleCount)));
                o.Add("interval", JsonOut.Num(Mathf.Max(0f, b.repeatInterval)));
                o.Add("probability", JsonOut.Num(Mathf.Clamp01(b.probability)));
                a.Add(o);
            }
            return a;
        }

        internal JsonOut.Node SubEmitters(ParticleSystem parent)
        {
            var subs = parent.subEmitters;
            var a = new JsonOut.Arr();
            for (int k = 0; k < subs.subEmittersCount; k++)
            {
                var sys = subs.GetSubEmitterSystem(k);
                var type = subs.GetSubEmitterType(k);
                if (sys == null) continue;
                if (type != ParticleSystemSubEmitterType.Birth && type != ParticleSystemSubEmitterType.Collision && type != ParticleSystemSubEmitterType.Death)
                {
                    Warn(Who + " has a sub emitter of the type " + type + ", which a level cannot start. It is left out.");
                    continue;
                }
                int node = e != null ? e.NodeIndex(sys.gameObject) : 0;
                if (node < 0 || sys == parent)
                {
                    Warn(Who + " has the sub emitter " + sys.name + ", which is not a part of the level. It is left out.");
                    continue;
                }
                var o = new JsonOut.Obj();
                o.Add("node", JsonOut.Int(node));
                o.Add("type", JsonOut.Text(type.ToString()));
                var props = subs.GetSubEmitterProperties(k);
                var inherit = new JsonOut.Arr();
                foreach (var name in ParticlesSpec.SubInherit)
                {
                    var flag = (ParticleSystemSubEmitterProperties)System.Enum.Parse(typeof(ParticleSystemSubEmitterProperties), "Inherit" + name);
                    if ((props & flag) != 0) inherit.Add(JsonOut.Text(name));
                }
                o.Add("inherit", inherit);
                o.Add("probability", JsonOut.Num(Mathf.Clamp01(subs.GetSubEmitterEmitProbability(k))));
                a.Add(o);
                SubEmitterCount++;
            }
            return SubEmitterCount > 0 ? a : null;
        }
    }
}
