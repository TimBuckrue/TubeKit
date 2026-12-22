// TubeKit's Bundles module in the game: a test mod that ships a tiny shader bundle (myshaders.bundle, built with Unity
// 6000.3.3f1 for StandaloneWindows64 with Vulkan, one shader "Hidden/MyMod/Glow") and two variants of it made by
// tests\bundles\make_test_bundles.py (tk_android.bundle, marked as built for Android, and tk_copy.bundle, the same
// shader under another internal name). Its suite "bundles" runs in the Hub:
//
//   python tools\tubekit.py test-kit --only bundles --tubekit build\TubeKit.dll --retubed C:\RETUBED
using System;
using System.Collections;
using System.Linq;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("tubekit.test.bundles", "TubeKit Bundles Test", "0.1.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class BundlesTestMod : BaseUnityPlugin
{
    const string Glow = "Hidden/MyMod/Glow";
    const string Standard = "Shader Graphs/Footlong Standard";
    TubeMod mod;

    void Awake()
    {
        mod = TubeMod.Register(this);
        mod.SelfTest.Suite("bundles", Suite, new SelfTestOptions { TimeLimitSeconds = 900 });
    }

    IEnumerator Suite(SelfTestRun run)
    {
        run.Stage("wrong platform and missing", 60);
        run.Check("the Bundles module is available", TubeFeatures.Bundles.IsAvailable, TubeFeatures.Bundles.ToString());
        var android = mod.Bundles.Load("tk_android.bundle", Glow);
        run.Check("a bundle built for another platform is unavailable", android.Status.State == FeatureState.Unavailable && android.Bundle == null, android.Status.ToString());
        run.Check("its reason names the platform and the fix", android.Status.Reason.StartsWith("tk_android.bundle was built for Android, not for StandaloneWindows64.") &&
                  android.Status.Reason.Contains("Unity 6000.3.3f1"), android.Status.Reason);
        run.Check("a lookup on it gives null", android.Shader(Glow) == null && android.Asset<Shader>(Glow) == null);
        var missing = mod.Bundles.Load("not_there.bundle", Glow);
        run.Check("a missing bundle is unavailable", missing.Status.State == FeatureState.Unavailable && missing.Bundle == null, missing.Status.ToString());
        run.Check("its reason is one sentence naming the file", missing.Status.Reason.StartsWith("not_there.bundle is missing from ") &&
                  missing.Status.Reason.EndsWith("Install the mod again from its zip."), missing.Status.Reason);

        run.Stage("own bundle", 60);
        var b = mod.Bundles.Load("myshaders.bundle", Glow);
        run.Check("the bundle beside the mod loads", b.Status.IsAvailable && b.Bundle != null, b.Status.ToString());
        run.Log("bundle: " + b);
        var glow = b.Shader(Glow);
        run.Check("its shader is found by name", glow != null && glow.name == Glow);
        run.Check("its shader is supported here", glow != null && glow.isSupported);
        run.Check("no shader of it is unsupported", b.UnsupportedShaders.Count == 0, string.Join(", ", b.UnsupportedShaders.ToArray()));
        run.Check("a second load returns the same bundle", ReferenceEquals(mod.Bundles.Load("myshaders.bundle"), b));
        run.Check("an asset by its path in the bundle", b.Asset<Shader>("assets/mymod/glow.shader") != null || b.Asset<Shader>("Glow") != null);
        run.Log("Shader.Find(\"" + Glow + "\") after the load is " + (Shader.Find(Glow) == null ? "null" : "found"));
        if (glow != null)
        {
            // the shader draws: a cube in its color fills the picture
            var from = new Vector3(0, 300, 0);
            yield return run.Picture("glow_without", from, from + Vector3.forward, 40);
            float without = run.LastPictureBrightness;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>());
            cube.transform.position = from + Vector3.forward * 2f;
            cube.transform.localScale = Vector3.one * 3f;
            var mat = new Material(glow);
            mat.SetColor("_Color", new Color(1f, 0.6f, 0.1f, 1f));
            cube.GetComponent<Renderer>().sharedMaterial = mat;
            yield return run.Picture("glow_with", from, from + Vector3.forward, 40);
            float with = run.LastPictureBrightness;
            Destroy(cube);
            run.Check("the bundle's shader draws (the picture changed)", Mathf.Abs(with - without) > 0.05f, $"without {without:0.000}, with {with:0.000}");
        }

        run.Stage("required shader", 60);
        var copy = mod.Bundles.Load("tk_copy.bundle", Glow, "Hidden/MyMod/Missing");
        run.Check("a missing required shader makes the bundle unavailable", copy.Status.State == FeatureState.Unavailable, copy.Status.ToString());
        run.Check("its reason names the shader", copy.Status.Reason == "tk_copy.bundle loaded, but it has no shader Hidden/MyMod/Missing. Check the shader names in the bundle.", copy.Status.Reason);
        run.Check("the bundle stays loaded and its other shader works", copy.Bundle != null && copy.Shader(Glow) != null);

        run.Stage("game shaders in the Hub", 60);
        run.Log("Shader.Find(\"" + Standard + "\") is " + (Shader.Find(Standard) == null ? "null, as the modding guide says" : "found"));
        var std = mod.Bundles.GameShader(Standard);
        run.Check("Footlong Standard is found in the Hub", std != null && std.name == Standard);
        var lit = FirstRendererWith(s => Shader.Find(s.name) == null);
        run.Check("a loaded object draws with a shader Shader.Find cannot give", lit != null, lit != null ? lit.name : "none");
        if (lit != null)
        {
            var got = mod.Bundles.ShaderOf(lit.gameObject);
            run.Check("ShaderOf takes the game's shader from the loaded material", got != null && got == lit.sharedMaterial.shader && Shader.Find(got.name) == null,
                      got != null ? got.name : "null");
            run.Check("GameShader finds the same shader by name", got != null && mod.Bundles.GameShader(got.name) == got);
        }
        run.Check("ShaderOf of nothing is null", mod.Bundles.ShaderOf(null) == null);
        run.Check("an unknown game shader is null", mod.Bundles.GameShader("Hidden/No Such Shader") == null);

        var sky = mod.Bundles.HoldGameShader("Skybox/Cubemap");
        run.Check("the sky shader is held", sky.Shader != null && sky.Shader.name == "Skybox/Cubemap", sky.Source);
        run.Log("sky shader from " + sky.Source);
        sky.Release();
        sky.Release();
        run.Check("releasing a hold twice is safe", true);
        var none = mod.Bundles.HoldGameShader("Hidden/No Such Shader");
        run.Check("a hold of an unknown shader has no shader and says so", none.Shader == null && none.Source.StartsWith("not found"), none.Source);
        none.Release();

        run.Stage("game shaders in a level", 400);
        yield return run.Guard("a level", InLevel(run));
    }

    IEnumerator InLevel(SelfTestRun run)
    {
        yield return run.LoadLevel("extref://footlong.base/Scene/Sandbox_IndoorRange");
        var std = mod.Bundles.GameShader(Standard);
        run.Check("Footlong Standard is found in a level", std != null && std.name == Standard);
        var sky = mod.Bundles.HoldGameShader("Skybox/Cubemap");
        run.Check("the sky shader is held in a level", sky.Shader != null, sky.Source);
        run.Log("sky shader in the level from " + sky.Source);
        yield return run.ReturnToHub();
        run.Check("back in the Hub after the level", TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub, TubeGame.CurrentScene?.ToString() ?? "no scene");
    }

    static Renderer FirstRendererWith(Func<Shader, bool> test)
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            var m = r.sharedMaterial;
            if (m != null && m.shader != null && test(m.shader)) return r;
        }
        return null;
    }
}
