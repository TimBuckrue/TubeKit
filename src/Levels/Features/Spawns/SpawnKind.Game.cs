// The game's part of a kind of spawn (SpawnKind.cs is the part every reader shares): how the game places one spawn of
// the kind, when (while the view is black, or after the fade-in), and what it puts back when the player leaves.
// SpawnsFeature.Game.cs runs the kinds. Name game members only in methods of their own marked NoInlining, as
// SpawnsGame does.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Backend
{
    internal abstract partial class SpawnKind
    {
        /// <summary>
        /// true: the level's spawns of this kind that start on load are placed while the view is black, after the
        /// navigation (items). false: after the view fades in (enemies)
        /// </summary>
        internal virtual bool WhileBlack => true;

        /// <summary>null when every game member the kind uses is there, else the first one missing. A kind that misses one places nothing, with one log line</summary>
        internal virtual string Probe() => null;

        /// <summary>once per level, before the first spawn of the kind is placed: per-level state, updates, and patches</summary>
        internal virtual void Begin(SpawnRun run, List<SpawnState> mine) { }

        /// <summary>
        /// Places one spawn now (it starts on load, or a signal started it). Yield null to wait a frame, never anything
        /// else. Put what it made into st.Objects. A failure is one log line through run.Log, never an exception the
        /// level sees.
        /// </summary>
        internal abstract IEnumerator Place(SpawnRun run, SpawnState st);

        /// <summary>the player leaves while the level still stands: stop what the kind runs</summary>
        internal virtual void Leaving(SpawnRun run, List<SpawnState> mine) { }
    }

    /// <summary>one spawn as the game runs it: whether it was started, and what it made</summary>
    internal sealed class SpawnState
    {
        internal readonly LvlSpawn Spawn;
        /// <summary>true once it was placed or started (on load, or by a signal): a signal starts it once</summary>
        internal bool Started;
        /// <summary>what it placed that still stands (destroyed objects are left in until the kind clears them)</summary>
        internal readonly List<GameObject> Objects = new List<GameObject>();
        /// <summary>for an item: false when vault scenes do not keep what it placed, so a restore needs it placed again</summary>
        internal bool KeptInVault = true;

        internal SpawnState(LvlSpawn s) { Spawn = s; }
    }
}
