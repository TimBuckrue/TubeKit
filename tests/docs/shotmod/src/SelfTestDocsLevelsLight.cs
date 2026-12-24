// Suite "docs-levels-light": the game pictures of level-light-sky-fog.md, from the two levels LightingDocs.Make (Unity,
// TubeKit's DevTests) bakes and exports into items\light_bake and items\light_sky. They are read for this suite only.
//   light_bake_on    Lit Hall from its start: the Baked lamps' light, their soft shadows, the light bounced on the ceiling
//   light_bake_off   the same view with the level's lightmaps switched off for the picture: only the ambient light
//   light_chrome     the chrome ball through the lens, mirroring the hall from its box-projected reflection probe
//   light_sky        Sky Yard toward its low sun: the evening skybox drawn by the game's own cubemap sky
// Left out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsLevelsLight
    {
        internal static LevelHandle Hall, Sky;

        /// <summary>the two levels, read when this start runs docs-levels-light</summary>
        internal static void Register(TubeMod mod)
        {
            if (DocsCode.Suite() != "docs-levels-light") return;
            foreach (var (folder, id) in new[] { ("light_bake", "LitHall"), ("light_sky", "SkyYard") })
            {
                var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/" + folder));
                if (!pack.Status.IsAvailable) { mod.Log.Error("The guide's level package " + folder + " cannot be read: " + pack.Status.Reason); continue; }
                var h = mod.Levels.AddPackage(pack).Level(id);
                if (id == "LitHall") Hall = h;
                else Sky = h;
            }
        }

        static IEnumerator Enter(SelfTestRun run, LevelHandle level)
        {
            yield return run.LoadLevel(level.ContentId, 300f);
            float t = Time.realtimeSinceStartup;
            while (!level.IsBuilt && level.FailReason == null && Time.realtimeSinceStartup - t < 30f) yield return null;
            yield return run.WaitGame(2f);
            run.Check(level.Definition.Name + " is built", level.IsBuilt && level.FailReason == null, level.FailReason ?? "");
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("the guide's two levels are read", Hall != null && Sky != null, "items\\light_bake and items\\light_sky, made by LightingDocs.Make")) yield break;

            run.Stage("Lit Hall", 420f);
            yield return Enter(run, Hall);
            if (Hall.IsBuilt)
            {
                var root = DocsPanels.LevelRoot("Lit Hall");
                var feet = DocsPanels.Feet(root, out _);
                var eye = feet + Vector3.up * 1.65f;
                var at = new Vector3(0.6f, 1.3f, 6f);
                yield return run.Picture("light_bake_on", eye, at, 68f);
                Docs.Bright(run, "light_bake_on");
                var lit = root != null ? root.GetComponentsInChildren<MeshRenderer>().Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < 65534).ToList() : new List<MeshRenderer>();
                run.Check("the hall's surfaces are lightmapped", lit.Count >= 6, lit.Count + " renderers");
                var keep = lit.ToDictionary(r => r, r => r.lightmapIndex);
                foreach (var r in lit) r.lightmapIndex = -1;
                yield return run.WaitGame(0.3f);
                yield return run.Picture("light_bake_off", eye, at, 68f);
                foreach (var kv in keep) if (kv.Key != null) kv.Key.lightmapIndex = kv.Value;
                yield return run.WaitGame(0.3f);
                var ball = root != null ? root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Chrome Ball") : null;
                if (run.Check("the chrome ball is there", ball != null))
                    yield return Docs.Frame(run, "light_chrome", new[] { ball.gameObject }, new Vector3(-0.3f, 0f, -1f),
                                            // a round subject: its bounds' corners and depth put the camera back, so it asks for more than it spans
                                            new Docs.Look { Elevation = 12f, WidthShare = 0.56f, MinShare = 0.3f, MaxShare = 0.6f, Lights = false, MinBrightness = 30f });
            }
            yield return run.ReturnToHub();

            run.Stage("Sky Yard", 420f);
            yield return Enter(run, Sky);
            if (Sky.IsBuilt)
            {
                var feet = DocsPanels.Feet(DocsPanels.LevelRoot("Sky Yard"), out _);
                var eye = feet + Vector3.up * 1.65f;
                // toward the sun, low over the horizon: the sun's light comes along its forward
                var sun = RenderSettings.sun != null ? -RenderSettings.sun.transform.forward : Vector3.forward;
                var flat = Vector3.ProjectOnPlane(sun, Vector3.up).normalized;
                // a step back and a little to the side of the sun, so no block stands cut off at the edge
                var aim = Quaternion.AngleAxis(15f, Vector3.up) * flat;
                var from = eye - flat * 3f + Vector3.up * 0.4f;
                yield return run.Picture("light_sky", from, from + aim * 10f + Vector3.up * 1.2f, 60f);
                Docs.Bright(run, "light_sky");
                run.Check("the head camera clears to the level's skybox", Camera.main != null && Camera.main.clearFlags == CameraClearFlags.Skybox && RenderSettings.skybox != null);
            }
            yield return run.ReturnToHub();
        }
    }
}
