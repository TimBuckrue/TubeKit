// The suite "levels-particles", of the level feature "particles" (found by its method AddFeatureSuites_Particles). The
// package particles\ (make_particles.py) has the level "Test Particles": a fountain with a splash as its death sub
// emitter, smoke, stretched sparks with collision and trails, a flip-book fire, and a system with the Lights module,
// which the game leaves out.
//   - the systems stand on their nodes, the refused one has none, and the level's counts are within the limits
//   - each is pictured, and its colors are on the picture: blue drops, gray smoke over the dark wall, orange sparks and fire
//   - they move the right way over time: the fountain's drops rise and fall, the smoke rises, the sparks fly fast and
//     stretched, the fire animates its sheet with flip-book blending, the splash is born when drops die
//   - the start color the particles have is the file's, within 3 of 255
//   - stopped, each is empty within its lifetime
//   - after the return to the Hub no system and no material of the level is left
// Every number measured is in the log.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-particles
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage ParticleItems;
        internal LevelPackage ParticleFile;
        internal LevelHandle Particles;

        // the places make_particles.py writes
        static readonly Vector3 FountainAt = new Vector3(-3f, 0f, 5f), SmokeAt = new Vector3(-1f, 0f, 5f), SparksAt = new Vector3(1f, 1f, 5f), FireAt = new Vector3(3f, 0f, 5f);
        static readonly string[] SystemNames = { "Fountain", "Splash", "Smoke", "Sparks", "Fire" };
        static readonly string[] MaterialNames = { "particle:Water", "particle:Smoke", "particle:Spark", "particle:Fire" };

        void AddFeatureSuites_Particles()
        {
            ParticleItems = Mod.Items.LoadPackage("particles");
            ParticleFile = Mod.Levels.AddPackage(ParticleItems);
            Particles = ParticleFile.Level("Particles");
            Mod.SelfTest.Suite("levels-particles", ParticlesSuite, new SelfTestOptions { TimeLimitSeconds = 900f });
        }

        IEnumerator ParticlesSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            run.Check("the particle package and its level were read",
                      ParticleItems != null && ParticleItems.Status.IsAvailable && ParticleItems.FormatVersion == 9 && ParticleFile != null && ParticleFile.Status.IsAvailable && Particles != null,
                      ParticleFile == null ? "null" : $"items {ParticleItems?.Status}; levels {ParticleFile.Status}, format {ParticleFile.FormatVersion}");
            if (Particles == null) yield break;

            run.Stage("entering the level", 320f);
            yield return run.LoadLevel(Particles.ContentId);
            yield return Until(() => Particles.IsBuilt || Particles.FailReason != null, 30f);
            yield return run.WaitGame(1.5f);
            run.Check("Test Particles was built", Particles.IsBuilt, Particles.FailReason ?? "");
            if (!Particles.IsBuilt) yield break;

            run.Stage("the systems", 60f);
            GameObject root = null;
            foreach (var go in Probe.Named("Test Particles")) if (go.transform.parent == null && go.activeInHierarchy) root = go;
            var sys = new Dictionary<string, ParticleSystem>();
            foreach (var n in SystemNames)
            {
                var go = Under(root != null ? root.transform : null, n);
                sys[n] = go != null ? go.GetComponent<ParticleSystem>() : null;
            }
            var refused = Under(root != null ? root.transform : null, "Refused");
            var all = root != null ? root.GetComponentsInChildren<ParticleSystem>(true) : new ParticleSystem[0];
            run.Check("each of the five systems stands on its node, and the refused one has none",
                      SystemNames.All(n => sys[n] != null) && refused != null && refused.GetComponent<ParticleSystem>() == null && all.Length == 5,
                      $"{all.Length} systems: {string.Join(", ", all.Select(p => p.name))}; refused node {(refused == null ? "missing" : refused.GetComponent<ParticleSystem>() == null ? "without a system" : "with a system")}");
            if (SystemNames.Any(n => sys[n] == null)) yield break;
            int maxSum = all.Sum(p => p.main.maxParticles);
            run.Check("the level's counts are within the limits: at most 64 systems, 10,000 particles, 16 with trails, 16 with collision",
                      all.Length <= 64 && maxSum <= 10000 && all.Count(p => p.trails.enabled) <= 16 && all.Count(p => p.collision.enabled) <= 16,
                      $"{all.Length} systems, {maxSum} particles at most, {all.Count(p => p.trails.enabled)} with trails, {all.Count(p => p.collision.enabled)} with collision");
            var sparksR = sys["Sparks"].GetComponent<ParticleSystemRenderer>();
            var fireR = sys["Fire"].GetComponent<ParticleSystemRenderer>();
            var streams = new List<ParticleSystemVertexStream>();
            fireR.GetActiveVertexStreams(streams);
            run.Check("the materials are the game's particle shader, and the sparks are stretched with collision on the level and trails",
                      all.All(p => p.GetComponent<ParticleSystemRenderer>().sharedMaterial != null && p.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name.StartsWith("Universal Render Pipeline/Particles/Unlit", StringComparison.Ordinal))
                      && sparksR.renderMode == ParticleSystemRenderMode.Stretch && sys["Sparks"].collision.enabled && sys["Sparks"].collision.collidesWith == (1 << 3)
                      && sys["Sparks"].trails.enabled && sparksR.trailMaterial != null,
                      $"sparks {sparksR.renderMode}, collision {sys["Sparks"].collision.enabled} with {sys["Sparks"].collision.collidesWith.value}, trails {sys["Sparks"].trails.enabled}");
            run.Check("the fire animates a 2 x 2 sheet with flip-book blending and sends UV2 and AnimBlend",
                      sys["Fire"].textureSheetAnimation.enabled && sys["Fire"].textureSheetAnimation.numTilesX == 2 && fireR.sharedMaterial.IsKeywordEnabled("_FLIPBOOKBLENDING_ON")
                      && streams.Contains(ParticleSystemVertexStream.UV2) && streams.Contains(ParticleSystemVertexStream.AnimBlend),
                      $"sheet {sys["Fire"].textureSheetAnimation.numTilesX} x {sys["Fire"].textureSheetAnimation.numTilesY}, keywords {string.Join(" ", fireR.sharedMaterial.shaderKeywords)}, streams {string.Join(" ", streams)}");

            run.Stage("over time", 60f);
            yield return run.WaitGame(1.5f);
            foreach (var n in new[] { "Fountain", "Smoke", "Sparks", "Fire" })
                run.Check(n + " is playing and has particles", sys[n].isPlaying && sys[n].particleCount > 0,
                          $"playing {sys[n].isPlaying}, emitting {sys[n].isEmitting}, paused {sys[n].isPaused}, Play On Awake {sys[n].main.playOnAwake}, {sys[n].particleCount} particles, sub emitters {sys[n].subEmitters.subEmittersCount}");
            var drops = Snapshot(sys["Fountain"]);
            float top = drops.Length > 0 ? drops.Max(p => p.position.y) : 0f;
            int falling = drops.Count(p => p.velocity.y < -0.5f);
            // the highest a drop reaches is v squared over twice the gravity it falls by: the game's own gravity (Physics.gravity)
            // times the system's gravity modifier, as the built system holds them
            var fm = sys["Fountain"].main;
            float speed = fm.startSpeed.constantMax, g = -Physics.gravity.y * fm.gravityModifier.constantMax;
            float reach = g > 0.01f ? speed * speed / (2f * g) : 100f;
            run.Check("the built fountain holds the file's start speed 5 m/s and gravity modifier 1",
                      Mathf.Abs(speed - 5f) < 1e-3f && Mathf.Abs(fm.gravityModifier.constantMax - 1f) < 1e-3f,
                      $"start speed {fm.startSpeed.mode} {speed}, gravity modifier {fm.gravityModifier.mode} {fm.gravityModifier.constantMax}, the game's gravity {Physics.gravity}");
            run.Check("the fountain's drops rise and fall: some above half their reach, some falling, none more than 10 percent above the height the speed and the game's gravity give",
                      top > 0.5f * reach && top < 1.1f * reach + 0.1f && falling > 0,
                      $"{drops.Length} drops, the highest {top:F2} m, {falling} falling; the reach {reach:F2} m at {speed} m/s and {g:F2} m/s2 (the game's gravity {Physics.gravity.y:F2} times {fm.gravityModifier.constantMax})");
            var color = drops.Length > 0 ? (Color32)drops[0].startColor : new Color32(0, 0, 0, 0);
            Color32 want = new Color(0.3f, 0.6f, 1f, 1f);
            run.Check("the drops have the file's start color within 3", drops.Length > 0 && Mathf.Abs(color.r - want.r) <= 3 && Mathf.Abs(color.g - want.g) <= 3 && Mathf.Abs(color.b - want.b) <= 3,
                      $"({color.r}, {color.g}, {color.b}), the file ({want.r}, {want.g}, {want.b})");
            // the smoke rises by its Velocity over Lifetime, which a particle's own velocity does not hold: measured by the
            // positions of the same puffs (by their random seeds) over half a second of game time
            var smoke = Snapshot(sys["Smoke"]);
            float t0 = Time.time;
            yield return run.WaitGame(0.5f);
            var later = Snapshot(sys["Smoke"]).ToDictionary(p => p.randomSeed, p => p.position);
            float dt = Mathf.Max(0.01f, Time.time - t0);
            var rises = smoke.Where(p => later.ContainsKey(p.randomSeed)).Select(p => (later[p.randomSeed].y - p.position.y) / dt).ToList();
            float rise = rises.Count > 0 ? rises.Average() : 0f;
            run.Check("the smoke rises", rises.Count > 5 && rise > 0.3f, $"{rises.Count} puffs seen twice, {dt:F2} s apart, rising at {rise:F2} m/s on average");
            var sparks = Snapshot(sys["Sparks"]);
            float fast = sparks.Length > 0 ? sparks.Max(p => p.velocity.magnitude) : 0f;
            run.Check("the sparks fly fast", sparks.Length > 0 && fast > 2f, $"{sparks.Length} sparks, the fastest {fast:F1} m/s");
            int splash = 0;
            for (int k = 0; k < 30 && splash == 0; k++)
            {
                splash = Math.Max(splash, sys["Splash"].particleCount);
                yield return run.WaitGame(0.1f);
            }
            run.Check("the splash is born where drops die", splash > 0, $"{splash} splash particles at most");

            run.Stage("pictures", 120f);
            yield return run.Picture("all", new Vector3(0f, 1.4f, -1.5f), new Vector3(0f, 1.2f, 5f), 60f);
            yield return Region(run, "fountain", FountainAt, c => c.b > c.r + 40, "blue drops", 30);
            yield return Region(run, "smoke", SmokeAt + Vector3.up * 1.5f, c => c.r > 60 && Mathf.Abs(c.r - c.b) < 30, "gray smoke over the dark wall", 200);
            yield return Region(run, "sparks", SparksAt, c => c.r > c.b + 60, "orange sparks", 15);
            yield return Region(run, "fire", FireAt + Vector3.up * 0.5f, c => c.r > c.b + 60, "orange fire", 100);

            run.Stage("stopping", 60f);
            foreach (var p in all) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            yield return run.WaitGame(4.6f);
            run.Check("stopped, every system is empty within its lifetime", all.All(p => p.particleCount == 0), string.Join(", ", all.Select(p => p.name + " " + p.particleCount)));

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !Particles.IsCurrent, 30f);
            yield return run.WaitGame(2f);
            int systemsLeft = all.Count(p => p != null);
            int materialsLeft = Resources.FindObjectsOfTypeAll<Material>().Count(m => m != null && MaterialNames.Contains(m.name));
            run.Check("after the return to the Hub no system and no particle material of the level is left", systemsLeft == 0 && materialsLeft == 0,
                      $"{systemsLeft} systems, {materialsLeft} materials left");
        }

        static ParticleSystem.Particle[] Snapshot(ParticleSystem ps)
        {
            var list = new ParticleSystem.Particle[ps.main.maxParticles];
            int n = ps.GetParticles(list);
            Array.Resize(ref list, n);
            return list;
        }

        /// <summary>a picture of one system from 2.5 m in front: how many pixels in a 1.5 m box around it meet the rule</summary>
        IEnumerator Region(SelfTestRun run, string name, Vector3 at, Func<Color32, bool> rule, string what, int least)
        {
            Vector3 look = new Vector3(at.x, Mathf.Max(at.y, 1f), at.z);
            Vector3 from = look + new Vector3(0f, 0.2f, -2.5f);
            yield return run.Picture(name, from, look, 45f);
            var tex = Read(run, name);
            if (tex == null) { run.Check(name + ": " + what + " on the picture", false, "no picture"); yield break; }
            var lo = PixelOf(tex, from, look, 45f, at + new Vector3(-0.75f, -0.75f, 0f));
            var hi = PixelOf(tex, from, look, 45f, at + new Vector3(0.75f, 1.5f, 0f));
            int count = 0, seen = 0;
            for (int y = Mathf.Max(0, lo.y); y <= Mathf.Min(tex.height - 1, hi.y); y += 2)
                for (int x = Mathf.Max(0, lo.x); x <= Mathf.Min(tex.width - 1, hi.x); x += 2)
                {
                    seen++;
                    if (rule(tex.GetPixel(x, y))) count++;
                }
            run.Check(name + ": " + what + " on the picture", count >= least, $"{count} of {seen} pixels sampled, at least {least}");
            Destroy(tex);
        }
    }
}
