// Suites "docs-levels-decals" and "docs-levels-particles": Rail Kit's level Yard with what level-decals.md and
// level-particles.md add, one package per run as the other level suites (SelfTestDocsLevelsUnity.cs):
// items\yard_decals and items\yard_particles, written by tests\docs\make_docs_stuff.py.
//   docs-levels-decals     decals_view     the arrow on the floor ahead and the caution sign on the concrete wall,
//                                          from behind the Player Start at standing eye height
//                          decals_close    the arrow from close by, looking down at it
//   docs-levels-particles  campfire_view   the campfire by the pillar, its flames against the concrete wall behind
// Left out of a release build.
using System.Collections;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsStuff
    {
        internal static LevelPackage Levels;

        /// <summary>Rail Kit's level package for the suite this start runs: items\yard_decals, items\yard_particles, or none</summary>
        internal static void Register(TubeMod mod)
        {
            string suite = DocsCode.Suite();
            string folder = suite == "docs-levels-decals" ? "yard_decals" : suite == "docs-levels-particles" ? "yard_particles" : null;
            if (folder == null) return;
            var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/" + folder));
            if (!pack.Status.IsAvailable) { mod.Log.Error("Rail Kit cannot read the level package " + folder + ": " + pack.Status.Reason); return; }
            Levels = mod.Levels.AddPackage(pack);
        }

        public static IEnumerator RunDecals(SelfTestRun run) => Shots(run, true);

        public static IEnumerator RunParticles(SelfTestRun run) => Shots(run, false);

        static IEnumerator Shots(SelfTestRun run, bool decals)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("Rail Kit read its level file", Levels != null && Levels.Status.IsAvailable && Levels.Skipped.Count == 0,
                           Levels == null ? "no level package" : Levels.Status + ", " + Levels.Skipped.Count + " left out")) yield break;
            var level = Levels.Level("Yard");
            if (!run.Check("Yard is listed", level != null && level.Status.IsAvailable)) yield break;

            run.Stage("inside Yard", 360f);
            yield return run.LoadLevel(level.ContentId, 300f);
            float t0 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return run.WaitGame(decals ? 2f : 4f);
            if (!run.Check("Yard is built", level.IsBuilt && level.FailReason == null, level.FailReason ?? "")) yield break;
            var root = DocsPanels.LevelRoot("Yard");
            if (decals)
            {
                bool both = root != null && root.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.name.EndsWith(" Decal")) == 2;
                run.Check("both decals are drawn", both);
                // from the right of the start, so the VendO stays out of the picture
                var eye = new Vector3(2.8f, 1.7f, 1.5f);
                yield return run.Picture("decals_view", eye, new Vector3(-1f, 0.6f, 8f), 50f);
                Docs.Bright(run, "decals_view");
                yield return run.Picture("decals_close", new Vector3(0f, 1.4f, 2.6f), new Vector3(0f, 0f, 4f), 50f);
                Docs.Bright(run, "decals_close");
            }
            else
            {
                var fire = root != null ? root.GetComponentsInChildren<ParticleSystem>(true).FirstOrDefault(p => p.name == "Campfire") : null;
                run.Check("the campfire burns", fire != null && fire.isPlaying && fire.particleCount > 10, fire == null ? "no campfire" : $"{fire.particleCount} particles");
                // from the left, so the concrete wall stands behind the flames, not the sky
                yield return run.Picture("campfire_view", new Vector3(-6.5f, 1.1f, 2f), new Vector3(-5f, 0.9f, 7f), 38f);
                Docs.Bright(run, "campfire_view");
            }
            yield return run.ReturnToHub();
        }
    }
}
