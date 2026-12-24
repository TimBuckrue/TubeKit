// The suite "levels-defaults": a level that sets nothing of its own gets TubeKit's defaults, never what the Indoor Range
// leaves behind. "TubeKit Test Bare" (added only when a self-test runs) is a floor and one far box, built in code, with
// no sky, ambient light, or sound. It checks:
//   - the head camera clears to TubeKit's default sky color, also in a picture (levels-defaults_sky)
//   - the ambient light is TubeKit's neutral gray: Flat, in the ambient probe, and in every light probe of the scene
//   - the gunshot tail, reverb, and ambience are TubeKit's: OutsideOpen, None, and None
//   - the VendO's game mode is the sandbox's
//   - the box where bullets fly holds the far box, 400 m out (a level built in code)
//   - scenery put into the base scene that TubeKit does not know is switched off and named, an object with a mod's
//     script beside it stays on and is not named, and no other unknown top-level object is left on
//   - back in the Hub, its camera clears as it did before
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-defaults
using System;
using System.Collections;
using System.Reflection;
using TubeKit;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        // TubeKit's defaults (LevelRules), sRGB
        static readonly Color DefaultSky = new Color(0.45f, 0.62f, 0.85f), DefaultAmbient = new Color(0.5f, 0.5f, 0.5f);
        static readonly Vector3 FarBox = new Vector3(0f, 1f, 400f);

        internal LevelHandle Bare;
        internal int BareBuilt;
        System.Collections.Generic.IReadOnlyList<string> bareUnknown = new string[0];

        // two objects put into the base scene before TubeKit switches its content off: plain scenery TubeKit does not
        // know (as a game update would add), and an object with a script of this mod (as another mod would add)
        const string PlantedScenery = "TubeKit test unknown scenery", PlantedModObject = "TubeKit test another mod's object";
        bool plantArmed, plantedLate;
        GameObject plantedScenery, plantedModObject;
        bool plantedSceneryOn, plantedModObjectOn;

        sealed class PlantedScript : MonoBehaviour { }

        void PlantIntoBase(UnityEngine.SceneManagement.Scene from, UnityEngine.SceneManagement.Scene to)
        {
            if (!plantArmed) return;
            plantedLate = Bare != null && Bare.IsCurrent;
            plantedScenery = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plantedScenery.name = PlantedScenery;
            plantedScenery.transform.position = new Vector3(0f, 2f, 30f);
            plantedModObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plantedModObject.name = PlantedModObject;
            plantedModObject.transform.position = new Vector3(3f, 2f, 30f);
            plantedModObject.AddComponent<PlantedScript>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(plantedScenery, to);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(plantedModObject, to);
        }

        void AddDefaultsSuite()
        {
            if (!Mod.SelfTest.Requested) return;
            Bare = Mod.Levels.Add(new LevelDefinition
            {
                Id = "TestBare",
                Name = "TubeKit Test Bare",
                Description = "A floor and a far box, with nothing else set. It must get TubeKit's defaults.",
                Build = BuildBare,
            });
            Bare.Built += h => BareBuilt++;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += PlantIntoBase;
            Mod.SelfTest.Suite("levels-defaults", Defaults, new SelfTestOptions { TimeLimitSeconds = 900f });
        }

        IEnumerator BuildBare(LevelBuildContext ctx)
        {
            bareUnknown = ctx.UnknownRoots;
            plantArmed = false;
            plantedSceneryOn = plantedScenery != null && plantedScenery.activeSelf;
            plantedModObjectOn = plantedModObject != null && plantedModObject.activeSelf;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TubeKit test bare floor";
            floor.transform.SetParent(ctx.Root, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            floor.layer = EnvironmentLayer;
            var far = GameObject.CreatePrimitive(PrimitiveType.Cube);
            far.name = "TubeKit test bare far box";
            far.transform.SetParent(ctx.Root, false);
            far.transform.position = FarBox;
            far.layer = EnvironmentLayer;
            var shader = Mod.Bundles.GameShader("Shader Graphs/Footlong Standard");
            if (shader != null)
            {
                var mat = ctx.Track(new Material(shader) { name = "TubeKit test bare material" });
                Paint(mat, new Color(0.6f, 0.6f, 0.6f), null);
                floor.GetComponent<Renderer>().sharedMaterial = mat;
                far.GetComponent<Renderer>().sharedMaterial = mat;
            }
            ctx.SetSpawn(new Vector3(0f, 0f, -4f), Quaternion.identity);
            yield return null;
        }

        /// <summary>the ambient probe TubeKit writes for a color: sRGB times the intensity, to linear, as LevelRules.AmbientLinear</summary>
        static SphericalHarmonicsL2 ProbeOf(Color c)
        {
            float L(float x) => x <= 0.04045f ? x / 12.92f : Mathf.Pow((x + 0.055f) / 1.055f, 2.4f);
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(QualitySettings.activeColorSpace == ColorSpace.Linear ? new Color(L(c.r), L(c.g), L(c.b)) : c);
            return sh;
        }

        static bool SameProbe(SphericalHarmonicsL2 a, SphericalHarmonicsL2 b)
        {
            for (int ch = 0; ch < 3; ch++)
                for (int k = 0; k < 9; k++)
                    if (Mathf.Abs(a[ch, k] - b[ch, k]) > 1e-3f) return false;
            return true;
        }

        /// <summary>the scene's box where bullets fly (GlobalProjectileDelete), or null</summary>
        static Bounds? BulletBox()
        {
            foreach (var g in UnityEngine.Object.FindObjectsByType<Footlong.Ballistics.Content.GlobalProjectileDelete>(FindObjectsSortMode.None))
            {
                var f = typeof(Footlong.Ballistics.Content.GlobalProjectileDelete).GetField("_freezeSetings", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                var settings = f != null ? f.GetValue(g) : null;
                var bf = settings != null ? settings.GetType().GetField("Bounds", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) : null;
                if (bf != null && bf.GetValue(settings) is Bounds b) return b;
            }
            return null;
        }

        IEnumerator Defaults(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            run.Check("the bare level is listed", Bare != null && Bare.Status.IsAvailable, Bare != null ? Bare.Status.ToString() : "not added");
            if (Bare == null) yield break;
            var hubCamera = Camera.main;
            var hubClear = hubCamera != null ? hubCamera.clearFlags : CameraClearFlags.Skybox;

            run.Stage("entering the bare level", 320f);
            int built = BareBuilt;
            plantArmed = true;
            yield return run.LoadLevel(Bare.ContentId);
            yield return Until(() => Bare.IsBuilt || Bare.FailReason != null, 30f);
            yield return run.WaitGame(2f);
            run.Check("the bare level was built", Bare.IsBuilt && BareBuilt == built + 1, Bare.FailReason ?? "");
            if (!Bare.IsBuilt)
            {
                if (!(TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub)) yield return run.ReturnToHub();
                yield break;
            }

            run.Stage("the defaults", 120f);
            var cam = Camera.main;
            run.Check("the head camera clears to TubeKit's default sky", cam != null && cam.clearFlags == CameraClearFlags.SolidColor && Near(cam.backgroundColor, DefaultSky),
                      cam != null ? $"{cam.clearFlags} {cam.backgroundColor}" : "no camera");
            run.Check("the ambient light is TubeKit's gray", RenderSettings.ambientMode == AmbientMode.Flat && Near(RenderSettings.ambientLight, DefaultAmbient),
                      $"{RenderSettings.ambientMode} {RenderSettings.ambientLight}");
            var want = ProbeOf(DefaultAmbient);
            run.Check("the ambient probe holds TubeKit's gray", SameProbe(RenderSettings.ambientProbe, want),
                      $"DC {RenderSettings.ambientProbe[0, 0]:F4}, wanted {want[0, 0]:F4}");
            var probes = LightmapSettings.lightProbes;
            int same = 0, count = probes != null ? probes.count : 0;
            if (probes != null)
                foreach (var p in probes.bakedProbes) if (SameProbe(p, want)) same++;
            run.Check("every light probe holds TubeKit's gray, not the Indoor Range's baked light", count > 0 && same == count, $"{same} of {count}");
            var szc = UnityEngine.Object.FindAnyObjectByType<Footlong.SoundZoneController>();
            run.Check("the sound is TubeKit's: tail OutsideOpen, no reverb, no ambience",
                      szc != null && szc.DefaultTailClass == Footlong.AudioTailClass.OutsideOpen && szc.DefaultReverbClass == Footlong.AudioReverbClass.None
                      && szc.DefaultAmbianceClass == Footlong.AudioAmbianceClass.None,
                      szc != null ? $"{szc.DefaultTailClass}, {szc.DefaultReverbClass}, {szc.DefaultAmbianceClass}" : "no SoundZoneController");
            var ss = Footlong.SceneSettings.Current;
            var sandbox = Footlong.Content.ExternalReference<Footlong.Content.GameModeDef>.Create("extref://footlong.base/GameMode/Sandbox").GetAsset();
            run.Check("the VendO's game mode is the sandbox's", ss != null && sandbox != null && ss.GameModeDef == sandbox,
                      ss != null && ss.GameModeDef != null ? ss.GameModeDef.name : "none");
            var box = BulletBox();
            run.Check("bullets fly out to the far box of a level built in code", box.HasValue && box.Value.Contains(FarBox),
                      box.HasValue ? $"{box.Value.size} around {box.Value.center}" : "no box");
            var others = new System.Collections.Generic.List<string>(bareUnknown);
            bool sceneryNamed = others.Remove(PlantedScenery);
            string planted = plantedScenery == null ? "it was never put into the scene" : plantedLate ? "it came after the level build had begun" : "";
            run.Check("scenery TubeKit does not know is switched off and named", plantedScenery != null && !plantedLate && !plantedSceneryOn && sceneryNamed,
                      planted.Length > 0 ? planted : $"on {plantedSceneryOn}, named {sceneryNamed}");
            run.Check("another mod's object in the base scene stays on and is not named", plantedModObject != null && !plantedLate && plantedModObjectOn && !others.Contains(PlantedModObject),
                      planted.Length > 0 ? planted : $"on {plantedModObjectOn}, named {others.Contains(PlantedModObject)}");
            run.Check("no other unknown object of the base scene is left on", others.Count == 0, Join(others));
            var eye = new Vector3(0f, 1.7f, -4f);
            yield return run.Picture("sky", eye, eye + new Vector3(0f, 10f, 3f));
            CheckSkyPixel(run, "sky", 0.5f, 0.5f, DefaultSky);

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !Bare.IsCurrent, 30f);
            var back = Camera.main;
            run.Check("the Hub's camera clears as before", back != null && back.clearFlags == hubClear, back != null ? back.clearFlags.ToString() : "no camera");
        }
    }
}
