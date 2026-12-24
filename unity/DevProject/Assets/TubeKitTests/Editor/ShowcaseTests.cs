// The showcase level and its course (ShowcaseScene.cs) built as the batch builds them, without the bake, and exported:
// no error, the only warnings the ones a scene with no bake yet has, and every feature in levels.json. A later change
// that breaks the showcase fails here in seconds, before anyone bakes. Each test writes the export's messages into
// showcase_<scene>_unbaked.txt in the out folder.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class ShowcaseTests
    {
        /// <summary>the warnings of a scene that has Baked lights and light probes and no bake yet</summary>
        static bool NoBakeYet(Issue i) => i.Message.Contains("no bake yet");

        static LevelFixtures.Exported Export(UnityEngine.SceneManagement.Scene scene, string name)
        {
            var e = LevelFixtures.Export(scene, Ctx.Disk(name));
            var lines = e.Result.Issues.Select(i => i.Level + ": " + i.Message + (i.Context != null ? " (" + i.Context.name + ")" : "")).ToList();
            File.WriteAllLines(Path.Combine(Ctx.OutDir, "showcase_" + name + "_unbaked.txt"), lines.Count == 0 ? new[] { "no messages" } : lines.ToArray());
            Issues.NoErrors(e.Result.Issues, "the showcase's " + name);
            var other = e.Result.Issues.Where(i => i.Level == IssueLevel.Warning && !NoBakeYet(i)).ToList();
            T.True(other.Count == 0, "the " + name + "'s only warnings are about the bake to come: " + string.Join(" | ", other.Select(i => i.Message)));
            T.Need(e.Level != null, "the " + name + " exported and reads back");
            return e;
        }

        static int Nodes<TPart>(LvlLevel l) where TPart : class => l.Nodes.Count(n => n.Parts.Get<TPart>() != null);

        /// <summary>the decals as levels.json has them: mesh nodes on a decal material (a Decal Projector has no node kind of its own)</summary>
        static int Decals(LvlLevel l) => l.Nodes.Count(n => n.Mesh != null && n.Materials.Count > 0 && n.Materials[0].StartsWith("decal:", System.StringComparison.Ordinal));

        [TkTest]
        static void YardExportsEveryFeature()
        {
            var scene = ShowcaseScene.Yard(Ctx.AssetDir + "/Yard");
            var l = Export(scene, "yard").Level;
            T.Equal(ShowcaseScene.YardId, l.Id, "the level's ID");
            var spawns = SpawnsFeature.Of(l);
            T.Equal(9, spawns.Count, "spawns: five items on the bench, a popper and a plate, two enemy spawns");
            var motion = l.Parts.Get<MotionPart>();
            T.Need(motion != null, "the motion feature read the level");
            T.Equal(5, motion.Motions.Count, "moving parts: the door, the lift, the gate, its button, and the rail target");
            T.Equal(5, motion.Triggers.Count, "triggers: the door zone's two, the lift zone, the light switch, and the gate button");
            T.Equal(9, motion.Listeners.Count, "listeners: the door's two, the lift, the gate's two, the button, the desk lamp, and the two spawns");
            T.Equal(2, motion.Sounds.Count, "sounds: the generator's hum and the gate's roll");
            T.Equal(4, Decals(l), "decals: three lane numbers and the sign");
            T.Equal(2, Nodes<ParticlesPart>(l), "particle systems: the barrel fire and the chimney's smoke");
            var light = LightingFeature.Of(l);
            T.True(light.Sky != null, "the sky is the skybox's cubemap");
            T.Equal(1, light.Reflections.Count, "one reflection probe");
            T.True(light.Reflections.Count == 1 && light.Reflections[0].BoxProjection, "the room's probe has Box Projection");
            T.True(NavigationFeature.IsOn(l), "enemy navigation is on");
            var flag = l.Nodes.FirstOrDefault(n => n.Name == "Flag");
            T.True(flag != null && flag.Mesh != null, "the flag is a mesh in its pose");
            T.True(l.Nodes.Any(n => n.Light != null && n.Light.Type == "point"), "the desk lamp is a light in real time");
        }

        [TkTest]
        static void CourseExportsEveryFeature()
        {
            var scene = ShowcaseScene.Course(Ctx.AssetDir + "/Course");
            var l = Export(scene, "course").Level;
            T.Equal(ShowcaseScene.CourseId, l.Id, "the course's ID");
            var c = CourseFeature.Of(l);
            T.Need(c != null, "the level is a course");
            T.Equal(1, c.Areas.Count, "one course area");
            var targets = SpawnsFeature.Of(l);
            T.Equal(5, targets.Count, "course targets: two papers, a no-shoot, a popper, and a runner");
            var motion = l.Parts.Get<MotionPart>();
            T.True(motion != null && motion.Motions.Count == 1, "the rail target moves");
            T.Equal(3, Decals(l), "the lane numbers");
        }
    }
}
