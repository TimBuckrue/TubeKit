// Item package format 9's materials in TubeKit for Unity: a transparent URP Lit or Simple Lit material is lit
// transparent, Unlit and additive stay a glow, and TubeKit/Item Preview carries Lit Transparent, Vertex Colors, and Decal
// Order there and back, with the queue and keywords the game gives them.
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class MaterialsNineTests
    {
        static PkgMaterial Export(Material m, out PackageBuild build)
        {
            build = new PackageBuild(new IssueList());
            var d = MaterialBridge.Export(m, m.name, build, m);
            T.Need(d != null, "MaterialBridge.Export never returns null");
            Issues.NoErrors(build.Issues, "export of " + m.name);
            return d;
        }

        [TkTest]
        static void LitTransparentFromUrp()
        {
            foreach (var (blend, name) in new[] { (0, "Alpha"), (1, "Premultiply") })
            {
                var m = Mats.Plain("Glass " + name, new Color(1f, 1f, 1f, 0.4f));
                Mats.Transparent(m, blend);
                var d = Export(m, out var b);
                T.Equal("transparent", d.Blend, name + ": blend");
                T.True(d.Lit, name + ": URP Lit transparent is lit transparent");
                T.True(MaterialBridge.LitFromUrp(b).Contains(m), name + ": listed for the one-time note");
                T.True(Issues.Find(b.Issues, IssueLevel.Info, "unlit glow") == null, name + ": no glow note");
            }
            var mul = Mats.Plain("Glass Multiply", new Color(1f, 1f, 1f, 0.4f));
            Mats.Transparent(mul, 3);
            var dm = Export(mul, out var bm);
            T.True(dm.Lit, "Multiply: lit transparent");
            Issues.Expect(bm.Issues, IssueLevel.Warning, "Multiply", "Multiply blending");

            var add = Mats.Plain("Glow", new Color(1f, 1f, 0f, 1f));
            Mats.Transparent(add, 2);
            var da = Export(add, out var ba);
            T.True(da.Blend == "additive" && !da.Lit, "additive stays an unlit glow");
            Issues.Expect(ba.Issues, IssueLevel.Info, "additive", "unlit glow");

            var simple = new Material(Mats.Need(Mats.SimpleLit)) { name = "Visor" };
            simple.SetColor("_BaseColor", new Color(0.2f, 0.3f, 0.4f, 0.5f));
            Mats.Transparent(simple, 0);
            T.True(Export(simple, out _).Lit, "Simple Lit transparent is lit transparent");

            var unlit = new Material(Mats.Need(Mats.Unlit)) { name = "Lens" };
            unlit.SetColor("_BaseColor", new Color(1f, 0.9f, 0.6f, 0.5f));
            Mats.Transparent(unlit, 0);
            var du = Export(unlit, out var bu);
            T.True(du.Blend == "transparent" && !du.Lit, "URP Unlit transparent stays a glow");
            Issues.Expect(bu.Issues, IssueLevel.Info, "Unlit transparent", "unlit glow");
        }

        [TkTest]
        static void LitTransparentEmissiveWarns()
        {
            var m = Mats.Plain("Lit Lamp", new Color(1f, 1f, 1f, 0.5f));
            Mats.Transparent(m, 0);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1f, 0.5f, 0f));
            Export(m, out var b);
            Issues.Expect(b.Issues, IssueLevel.Warning, "lit transparent and emissive", "does not glow");
        }

        [TkTest]
        static void PreviewCarriesFormatNine()
        {
            var cases = new[]
            {
                new PkgMaterial { Id = "Lit", Blend = "transparent", Lit = true, Color = new[] { 1f, 1f, 1f, 0.5f }, VertexColors = 0.5f },
                new PkgMaterial { Id = "LitDecal", Blend = "transparent", Lit = true, Decal = 3 },
                new PkgMaterial { Id = "GlowDecal", Blend = "additive", Decal = 0 },
                new PkgMaterial { Id = "Tinted", VertexColors = 1f },
            };
            foreach (var d in cases)
            {
                var mat = MaterialBridge.Import(d, p => null);
                if (!T.True(mat != null, d.Id + ": Import")) continue;
                mat.name = d.Id;
                var b = new PackageBuild(new IssueList());
                var e = MaterialBridge.Export(mat, d.Id, b, mat);
                T.Equal(d.Lit, e.Lit, d.Id + ": lit");
                T.Near(d.VertexColors, e.VertexColors, 1e-4f, d.Id + ": vertex colors");
                T.Equal(d.Decal.HasValue ? d.Decal.Value : -1, e.Decal.HasValue ? e.Decal.Value : -1, d.Id + ": decal");
                T.Equal(d.Blend, e.Blend, d.Id + ": blend");
                int queue = d.Decal.HasValue ? MaterialRules.QueueDecal + d.Decal.Value : d.Blend == "opaque" ? MaterialRules.QueueOpaque : MaterialRules.QueueTransparent;
                T.Equal(queue, mat.renderQueue, d.Id + ": the preview's queue is the game's");
                T.Equal(d.Lit, mat.IsKeywordEnabled(TubeKitItemPreviewGUI.KeywordLitTransparent), d.Id + ": the lit transparent keyword");
                T.Equal(d.Blend == "opaque", mat.GetShaderPassEnabled("DepthOnly"), d.Id + ": only opaque draws into the depth passes");
            }
        }

        [TkTest]
        static void PlanForDecalAndParticle()
        {
            var lit = MaterialRules.Decide(new MaterialInput { Blend = "transparent", Lit = true, Decal = 5 });
            T.Equal(MaterialRules.QueueDecal + 5, lit.Queue, "a lit decal's queue");
            T.Equal(true, lit.RoughMetalVector, "a lit decal's roughness and metal are its own values");
            T.Equal(false, MaterialRules.Decide(new MaterialInput { Blend = "transparent", Lit = true }).RoughMetalVector, "glass reads its packed map");
            var p = MaterialRules.Decide(new MaterialInput { Blend = "opaque", Particle = true });
            T.Equal("particle", p.Shader, "a particle material is on the particle shader");
            T.Equal(MaterialRules.QueueOpaque, p.Queue, "an opaque particle material's queue");
        }
    }
}
