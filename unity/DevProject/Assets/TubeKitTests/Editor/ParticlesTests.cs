// The level feature "particles" in TubeKit for Unity: every carried field there and back (the cases are written by
// tools\gen_particles.py), the particle material, bursts, vertex streams, sub emitters, the refused modules and modes, and
// the limits, in a level exported and read back as the game reads it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    /// <summary>one field's case: what sets it, and the text the shared reader makes of what the export wrote</summary>
    internal sealed class ParticlesCase
    {
        internal readonly string Module, Field, Expected;
        internal readonly Action<ParticleSystem, ParticleSystemRenderer> Set;

        internal ParticlesCase(string module, string field, Action<ParticleSystem, ParticleSystemRenderer> set, string expected)
        {
            Module = module; Field = field; Set = set; Expected = expected;
        }
    }

    internal static partial class ParticlesTests
    {
        static Gradient Grad()
        {
            var g = new Gradient { mode = GradientMode.Blend };
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.5f, 0f), 0f), new GradientColorKey(new Color(0f, 0.25f, 1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.5f, 1f) });
            return g;
        }

        /// <summary>a key with its weighted mode set after the constructor, which sets Both for a key made with weights</summary>
        static Keyframe Key(float t, float v, float inT, float outT, float inW, float outW, int mode) =>
            new Keyframe(t, v, inT, outT, inW, outW) { weightedMode = (WeightedMode)mode };

        static Mesh cube;

        static Mesh CubeMesh()
        {
            if (cube == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = UnityEngine.Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
                cube.name = "Particle Cube";
                UnityEngine.Object.DestroyImmediate(tmp);
            }
            return cube;
        }

        static Material ParticleMaterial(string name, int blend = 0)
        {
            var m = new Material(Mats.Need(MaterialBridge.UrpParticlesUnlit)) { name = name };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", blend);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return m;
        }

        static ParticleSystem NewSystem(string name, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial(name + " material");
            return ps;
        }

        static JValue Export(ParticleSystem ps, ParticleSystemRenderer r, PackageBuild build, out ParticlesOut c)
        {
            c = new ParticlesOut(build, ps);
            var json = ParticlesExport.System(ps, r, c);
            var sb = new StringBuilder();
            json.Write(sb, 0);
            return PackageJson.Parse(sb.ToString());
        }

        /// <summary>every case of the generated list: set, exported, read back by the shared reader's rule for the field</summary>
        [TkTest]
        static void EveryFieldThereAndBack()
        {
            var build = new PackageBuild(new IssueList());
            int done = 0;
            foreach (var k in Cases)
            {
                var ps = NewSystem("Case", out var r);
                try
                {
                    k.Set(ps, r);
                    var root = Export(ps, r, build, out var c);
                    string what = k.Module + "." + k.Field + " (" + k.Expected + ")";
                    if (!T.True(!c.Refused, what + ": the system is not refused")) continue;
                    var m = root.Get(k.Module);
                    if (!T.True(m != null && !m.IsNull, what + ": the module is written")) continue;
                    var v = m.Get(k.Field);
                    if (k.Expected == "*") { T.True(v != null && !v.IsNull, what + ": written"); done++; continue; }
                    if (!T.True(v != null && !v.IsNull, what + ": written")) continue;
                    string got;
                    try { got = ParticlesFeature.ValueText(null, ParticlesSpec.Find(k.Module, k.Field), v, k.Module + "." + k.Field); }
                    catch (LevelReader.Mistake e) { got = "refused by the reader: " + e.Message; }
                    T.Equal(k.Expected, got, what);
                    done++;
                }
                finally { UnityEngine.Object.DestroyImmediate(ps.gameObject); }
            }
            T.True(done == Cases.Length, done + " of " + Cases.Length + " cases read back");
        }

        [TkTest]
        static void BurstsStreamsAndMaterial()
        {
            var build = new PackageBuild(new IssueList());
            var ps = NewSystem("Burst", out var r);
            try
            {
                var em = ps.emission;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.5f, new ParticleSystem.MinMaxCurve(3f, 7f), 2, 0.25f) { probability = 0.5f } });
                var mat = ParticleMaterial("Spark", 2);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(2f, 1f, 0f));
                mat.SetFloat("_FlipbookBlending", 1f);
                mat.SetFloat("_CameraFadingEnabled", 1f);
                mat.SetFloat("_CameraNearFadeDistance", 0.2f);
                mat.SetFloat("_CameraFarFadeDistance", 1.5f);
                r.sharedMaterial = mat;
                r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.Custom1X });
                var root = Export(ps, r, build, out _);
                var b = ParticlesFeature.ValueText(null, ParticlesSpec.Find("emission", "bursts"), root.Get("emission").Get("bursts"), "bursts");
                T.Equal("[(0.5 c2(3 7) 2 0.25 0.5)]", b, "the burst there and back");
                var s = ParticlesFeature.ValueText(null, ParticlesSpec.Find("renderer", "activeVertexStreams"), root.Get("renderer").Get("activeVertexStreams"), "streams");
                T.Equal("[Position Color UV UV2 AnimBlend]", s, "the vertex streams, custom data left out");
                string id = root.Get("renderer").Get("material").String;
                var d = build.Doc.Material(id);
                T.Need(d != null, "the particle material is in the package: " + id);
                T.True(id.StartsWith("particle:"), "its ID starts with particle:");
                T.True(d.Particle != null && d.Blend == "additive" && d.Particle.FlipbookBlending, "additive, with flip-book blending");
                T.Near(new[] { 0.2f, 1.5f }, d.Particle.CameraFade, 1e-4f, "camera fading");
                T.Near(2f, d.Emission[0], 1e-4f, "emission");
                Issues.NoErrors(build.Issues, "the particle material's export");
            }
            finally { UnityEngine.Object.DestroyImmediate(ps.gameObject); }
        }

        [TkTest]
        static void MaterialProblems()
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            var pre = ParticleMaterial("Pre", 1);
            pre.SetFloat("_SoftParticlesEnabled", 1f);
            pre.SetFloat("_ColorMode", 2f);
            MaterialBridge.ParticleProblems(pre, errors, warnings);
            T.True(errors.Any(x => x.Contains("Premultiply") && x.Contains("Use Alpha or Additive")), "Premultiply is an error: " + string.Join(" | ", errors));
            T.True(warnings.Any(x => x.Contains("Soft Particles are left out")), "soft particles: a warning");
            T.True(warnings.Any(x => x.Contains("Color Mode")), "a color mode: a warning");
            errors.Clear();
            MaterialBridge.ParticleProblems(ParticleMaterial("Mul", 3), errors, warnings);
            T.True(errors.Any(x => x.Contains("Multiply")), "Multiply is an error");
        }

        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            return scene;
        }

        static ParticleSystem InLevel(Scene scene, TubeKitLevel level, string name, out ParticleSystemRenderer r)
        {
            var ps = NewSystem(name, out r);
            SceneManager.MoveGameObjectToScene(ps.gameObject, scene);
            ps.transform.SetParent(level.transform, false);
            return ps;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        [TkTest]
        static void RefusedModulesAndModes()
        {
            var scene = Starter("ParticlesRefused", out var level);
            var ps = InLevel(scene, level, "Fire", out var r);
            var lights = ps.lights;
            lights.enabled = true;
            var i = Issues.Expect(Check(level), IssueLevel.Warning, "the Lights module", "Lights module on", "particle lights");
            T.Need(i != null && i.Fix != null, "a fix turns it off");
            i.Fix();
            T.False(ps.lights.enabled, "the fix turned the Lights module off");
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            Issues.Expect(Check(level), IssueLevel.Warning, "Sprites", "Use the mode Grid");
            sheet.mode = ParticleSystemAnimationMode.Grid;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.SpriteRenderer;
            Issues.Expect(Check(level), IssueLevel.Error, "a sprite shape", "Use a primitive shape or the shape Mesh");
            shape.shapeType = ParticleSystemShapeType.Cone;
            r.sharedMaterial = new Material(Mats.Need(MaterialBridge.UrpParticlesSimpleLit)) { name = "Lit" };
            Issues.Expect(Check(level), IssueLevel.Error, "Simple Lit", "draws black");
            r.sharedMaterial = ParticleMaterial("Fine");
            var main = ps.main;
            main.maxParticles = 5000;
            var max = Issues.Expect(Check(level), IssueLevel.Error, "too many particles", "Max Particles 5,000");
            T.Need(max != null && max.Fix != null, "a fix lowers it");
            max.Fix();
            T.Equal(ParticlesSpec.MaxParticles, ps.main.maxParticles, "Max Particles after the fix");
            var mat = ParticleMaterial("Flip");
            mat.SetFloat("_FlipbookBlending", 1f);
            r.sharedMaterial = mat;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
            var flip = Issues.Expect(Check(level), IssueLevel.Warning, "flip-book streams", "UV2 and AnimBlend");
            T.Need(flip != null && flip.Fix != null, "a fix adds the streams");
            flip.Fix();
            var streams = new List<ParticleSystemVertexStream>();
            r.GetActiveVertexStreams(streams);
            T.True(streams.Contains(ParticleSystemVertexStream.UV2) && streams.Contains(ParticleSystemVertexStream.AnimBlend), "the streams after the fix");
        }

        [TkTest]
        static void ExportedLevelReadsBack()
        {
            var scene = Starter("ParticlesLevel", out var level);
            var ps = InLevel(scene, level, "Fountain", out var r);
            var sub = InLevel(scene, level, "Splash", out _);
            sub.transform.SetParent(ps.transform, false);
            var subs = ps.subEmitters;
            subs.enabled = true;
            subs.AddSubEmitter(sub, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor);
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            Issues.NoErrors(Check(level), "a fountain with a sub emitter and collision");
            EditorSceneManager.SaveScene(scene);
            string folder = Path.Combine(Ctx.DiskDir, "particles");
            var res = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(res.Issues, "the export");
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(File.ReadAllText(Path.Combine(folder, "levels.json")), items, size);
            T.Need(doc.Error == null && doc.Levels.Count == 1, "levels.json reads: " + doc.Error);
            T.Empty(doc.Warnings, "no warning from the reader");
            var nodes = doc.Levels[0].Nodes;
            var fountain = nodes.FindIndex(n => n.Name == "Fountain");
            var splash = nodes.FindIndex(n => n.Name == "Splash");
            T.Need(fountain >= 0 && splash >= 0, "both systems are nodes");
            var part = nodes[fountain].Parts.Get<ParticlesPart>();
            T.Need(part != null, "the fountain's particle system is read");
            T.True(part.Collision && part.Subs.Count == 1 && part.Subs[0].Key == splash, "its collision and its sub emitter, by the splash's node");
            T.True(nodes[splash].Parts.Get<ParticlesPart>() != null, "the splash is read too");
        }
    }
}
