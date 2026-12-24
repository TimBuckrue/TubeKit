// The game's part of a level feature (LevelFeature.cs is the part every reader shares): what the feature gives a level
// built from a package, its steps at defined points of a level's life, and the check of the game members it uses.
// LevelPipeline runs the steps, each inside a guard: a step that throws or runs out of time is logged once with the
// level and the feature named, and the level loads without that feature. docs\LEVEL_FEATURES.md.
using System;
using System.Collections;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal abstract partial class LevelFeature
    {
        /// <summary>
        /// Copies what the feature read of a package's level into its LevelDefinition, when the definition has a field
        /// for it (a code level sets the same field), so the steps read one place. Runs once, when the package is added.
        /// </summary>
        internal virtual void Define(LvlLevel level, LevelDefinition definition) { }

        /// <summary>Adds the feature's steps. Called once for each build of each level, package levels and code levels alike.</summary>
        internal virtual void Steps(LevelSteps steps) { }

        /// <summary>
        /// Null when every game member (and every assembly of the game) the steps use is there, else the first one
        /// missing. Checked once, the first time a level is built: a feature that misses one is off, with one log line,
        /// and levels load without it. Name game members only in the feature's .Game.cs file, in methods of their own
        /// marked NoInlining, as LevelGame does.
        /// </summary>
        internal virtual string Probe() => null;

        /// <summary>the longest one step of this feature may hold the view black, in seconds</summary>
        internal virtual float StepSeconds => 10f;
    }

    /// <summary>
    /// The points of a level's life where features run, in this order. The build phases run while the view is black and
    /// the player cannot move; their steps may be coroutines, and the black view waits for them.
    /// </summary>
    internal enum LevelPhase
    {
        /// <summary>after the base scene was stripped and the level's defaults set, before the level's Build routine (for a package level, before its nodes)</summary>
        BeforeNodes = 0,
        /// <summary>after the Build routine: every node stands (LevelContext.Node), the level's colliders are in place</summary>
        AfterNodes = 1,
        /// <summary>after AfterNodes: the sun, sky, ambient light, and fog of the level are set. Lightmaps, probes, and reflections go here</summary>
        Lighting = 2,
        /// <summary>after the view started to fade in and the player can move. Steps here are not waited for</summary>
        AfterFadeIn = 3,
        /// <summary>the player is leaving (the game's BeforeSceneExit), or the build failed: the level still stands. Put back what outlasts the scene. Reverse order</summary>
        Leaving = 4,
        /// <summary>a few frames after the next scene (the Hub) has loaded: the level and its scene are gone. Free what is left. Reverse order</summary>
        AfterHub = 5,
    }

    /// <summary>what a feature's Steps adds: one step at a phase, as a coroutine or at once</summary>
    internal sealed class LevelSteps
    {
        internal readonly List<KeyValuePair<LevelPhase, Func<LevelContext, IEnumerator>>> List = new List<KeyValuePair<LevelPhase, Func<LevelContext, IEnumerator>>>();

        /// <summary>a step that may take several frames: yield null for the next frame, or another IEnumerator to run it inside this step</summary>
        internal void Add(LevelPhase phase, Func<LevelContext, IEnumerator> step)
        {
            if (step != null) List.Add(new KeyValuePair<LevelPhase, Func<LevelContext, IEnumerator>>(phase, step));
        }

        /// <summary>a step that is done at once</summary>
        internal void Add(LevelPhase phase, Action<LevelContext> step)
        {
            if (step != null) List.Add(new KeyValuePair<LevelPhase, Func<LevelContext, IEnumerator>>(phase, c => Once(step, c)));
        }

        static IEnumerator Once(Action<LevelContext> step, LevelContext c)
        {
            step(c);
            yield break;
        }
    }
}
