// The suite "levels-tint": Tint From Layers in the game. The level "Test Tint" comes from the package tint\ beside the
// DLL, which TubeKit for Unity's batch method TubeKit.Unity.DevTests.LevelFixtures.TintLevel exports
// (unity\DevProject\Assets\TubeKitTests\Editor\LevelFixturesTerrain.cs): two flat terrains painted alike with Pale (the
// first layer), Moss over local x 4 to 12, Soil over local x 20 to 28, and Chalk (lighter than Pale in every color) over
// local x 13 to 19 and z 24 to 32, both drawn in Pale's material. Tinted, at
// (-34, 0, 4), has Tint From Layers on, Plain, at (2, 0, 4), has it off. From one picture from above, the suite checks:
//   - where Pale is painted alone, Tinted is drawn as Plain is
//   - where Moss is painted, Tinted is greener than Plain at the same place
//   - where Soil is painted, Tinted is browner (redder against blue, and darker) than Plain at the same place
//   - where Chalk is painted, Tinted is drawn as Plain: Tint From Layers can only darken, so a lighter layer adds nothing
//   - Tinted's chunks draw their vertex colors, Plain's do not
// Pictures: levels-tint_above, and levels-tint_eye from the start toward both.
//
// Without the package folder the suite fails one check that names the command that makes it.
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-tint
using System;
using System.Collections;
using System.IO;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage TintItems;
        internal LevelPackage TintFile;
        internal LevelHandle TintLevel;

        /// <summary>the two terrains' corners in x (both at z 4, 32 m on a side)</summary>
        const float TintedX = -34f, PlainX = 2f;

        void AddFeatureSuites_Tint()
        {
            if (!Mod.SelfTest.Requested) return;
            if (Directory.Exists(Mod.Paths.InPlugin("tint")))
            {
                TintItems = Mod.Items.LoadPackage("tint");
                TintFile = Mod.Levels.AddPackage(TintItems);
                TintLevel = TintFile.Level("TestTint");
            }
            Mod.SelfTest.Suite("levels-tint", TintSuite, new SelfTestOptions { TimeLimitSeconds = 900f });
        }

        static float Luma(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        IEnumerator TintSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the package tint is beside the DLL", TintLevel != null,
                           "make it with Unity: -executeMethod TubeKit.Unity.DevTests.LevelFixtures.TintLevel (it writes tests\\levels\\mod\\tint)"))
                yield break;

            run.Stage("entering", 320f);
            bool built = false;
            yield return EnterPackage(run, TintLevel, b => built = b);
            if (!built) { yield return run.ReturnToHub(); yield break; }

            run.Stage("the materials", 60f);
            var root = LevelRoot(TintLevel);
            float tinted = -1f, plain = -1f;
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var m = r.sharedMaterial;
                    if (m == null || !m.HasProperty("_VertexColorStrength")) continue;
                    if (r.name.StartsWith("Tinted Chunk ", StringComparison.Ordinal)) tinted = m.GetFloat("_VertexColorStrength");
                    else if (r.name.StartsWith("Plain Chunk ", StringComparison.Ordinal)) plain = m.GetFloat("_VertexColorStrength");
                }
            run.Check("Tinted's chunks draw their vertex colors, Plain's do not", tinted == 1f && plain == 0f, $"Tinted {tinted}, Plain {plain} (-1: no such chunk or property)");

            run.Stage("the picture from above", 120f);
            var from = new Vector3(0f, 42f, 12f);
            var look = new Vector3(0f, 0f, 20f);
            yield return run.Picture("above", from, look);
            var px = PicturePixels.Load(run, "above");
            if (px != null)
            {
                Color32 At(float x)
                {
                    var w = new Vector3(x, 0f, 20f);
                    return px.Project(w, from, look, 60f, out var p) ? px.Mean(p, 6) : new Color32(0, 0, 0, 0);
                }
                var tPale = At(TintedX + 16f);
                var pPale = At(PlainX + 16f);
                var tMoss = At(TintedX + 8f);
                var pMoss = At(PlainX + 8f);
                var tSoil = At(TintedX + 24f);
                var pSoil = At(PlainX + 24f);
                Color32 AtZ(float x, float z) => px.Project(new Vector3(x, 0f, z), from, look, 60f, out var q) ? px.Mean(q, 6) : new Color32(0, 0, 0, 0);
                var tChalk = AtZ(TintedX + 16f, 32f);
                var pChalk = AtZ(PlainX + 16f, 32f);
                run.Log($"Pale: Tinted {tPale}, Plain {pPale}. Moss: Tinted {tMoss}, Plain {pMoss}. Soil: Tinted {tSoil}, Plain {pSoil}. Chalk: Tinted {tChalk}, Plain {pChalk}");
                int dc = Mathf.Max(Mathf.Abs(tChalk.r - pChalk.r), Mathf.Abs(tChalk.g - pChalk.g), Mathf.Abs(tChalk.b - pChalk.b));
                run.Check("where Chalk, lighter than the first layer, is painted, Tinted is drawn as Plain: it adds nothing", dc <= 8, $"Tinted {tChalk}, Plain {pChalk}, {dc} apart, at most 8");
                int d = Mathf.Max(Mathf.Abs(tPale.r - pPale.r), Mathf.Abs(tPale.g - pPale.g), Mathf.Abs(tPale.b - pPale.b));
                run.Check("where the first layer is alone, Tinted is drawn as Plain", d <= 8, $"Tinted {tPale}, Plain {pPale}, {d} apart, at most 8");
                float green(Color32 c) => c.g / Mathf.Max(1f, (c.r + c.b) * 0.5f);
                run.Check("where Moss is painted, Tinted is greener than Plain", green(tMoss) > green(pMoss) * 1.15f,
                          $"green against red and blue: Tinted {green(tMoss):F2}, Plain {green(pMoss):F2}");
                float warm(Color32 c) => c.r / Mathf.Max(1f, (float)c.b);
                run.Check("where Soil is painted, Tinted is browner than Plain: redder against blue, and darker", warm(tSoil) > warm(pSoil) * 1.15f && Luma(tSoil) < Luma(pSoil) - 5f,
                          $"red against blue: Tinted {warm(tSoil):F2}, Plain {warm(pSoil):F2}. Brightness: Tinted {Luma(tSoil):F0}, Plain {Luma(pSoil):F0}");
            }
            yield return run.Picture("eye", new Vector3(18f, 1.7f, 2f), new Vector3(-10f, 0f, 22f));

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !TintLevel.IsCurrent, 30f);
            run.Check("nothing of the level is left", Probe.Named("Tinted").Count == 0 && Probe.Named(TintLevel.Definition.Name).Count == 0);
        }
    }
}
