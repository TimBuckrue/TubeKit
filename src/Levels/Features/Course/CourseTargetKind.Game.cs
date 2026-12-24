// The game's part of the spawn kind "courseTarget" (CourseTargetKind.cs reads it): each element goes into the course's
// shell (CourseFeature.Game.cs), under the holder the game's setup switches on, so the game's own runner finds it, resets
// it, and scores it as one of its own.
//   paper, noShoot, animated, plinth, climb   a copy of the game's own object of that name in the Dynamic Shooting
//                                             scene, turned as the game turns it toward its shooter
//   steel, spinner, plateRack                 the game's item, spawned through the game's own spawning and adopted by
//                                             the shell (it is no loose item of the scene)
// A steel's send and a plinth's send and sendOff go out as the course's signals. An animated target starts with the
// run, or when its signal arrives. An element whose game object or item is missing (after a game update) is left out
// with one warning, and the course runs without it.
using System.Collections;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class CourseTargetKind
    {
        /// <summary>the longest one item may take to spawn, in seconds</summary>
        internal const float ItemSeconds = 10f;

        internal override IEnumerator Place(SpawnRun run, SpawnState st)
        {
            var s = st.Spawn;
            var t = s.Parts.Get<CourseTarget>();
            var shell = run.C.Find<CourseShell>();
            if (t == null) yield break;
            if (shell == null || shell.Targets == null)
            {
                run.Missing("courseTarget:shell", $"{s.Path}: the course targets are not placed: the course has no shell.");
                yield break;
            }
            string key = t.Type + "/" + t.Variant;
            var pos = run.Position(s);
            var rot = run.Rotation(s);
            GameObject go;
            if (CourseGame.ElementItems.TryGetValue(key, out var id))
            {
                var def = SpawnsGame.Item(id);
                if (def == null)
                {
                    run.Missing(id, $"{s.Path}: the game has no item {id}, so this {t.Type} and every other of its kind are not placed. A game update may have changed it.");
                    yield break;
                }
                bool done = false;
                go = null;
                string error = null;
                SpawnsGame.SpawnItem(def, pos, rot * Quaternion.Euler(0f, ItemTurn(key), 0f), (g, e) => { go = g; error = e; done = true; });
                float until = Time.realtimeSinceStartup + ItemSeconds;
                while (!done && Time.realtimeSinceStartup < until && !run.Left) yield return null;
                if (go == null)
                {
                    if (!run.Left) run.Log.Warning($"{s.Path}: the item {id} did not spawn{(error != null ? " (" + error + ")" : done ? "" : " in " + ItemSeconds.ToString("0") + " s")}.");
                    yield break;
                }
                if (run.Left || shell.Targets == null)
                {
                    Object.Destroy(go);
                    yield break;
                }
                CourseGame.Adopt(go, shell.Targets, shell.Challenge);
                if (t.Type == "steel" && t.Send != null)
                {
                    string send = t.Send;
                    CourseGame.WireSteel(go, () => { if (CourseGame.Running(shell.Challenge)) shell.Signal(send); });
                }
            }
            else
            {
                if (t.Type == "animated") key = "animated/" + t.Motion;
                go = CourseGame.CopyElement(shell.Run.Scene.Templates, key, shell.Targets, pos, rot);
                if (go == null)
                {
                    string name = CourseGame.ElementNames.TryGetValue(key, out var n) ? n : t.Type == "animated" ? "animated target that a steel starts with " + t.Motion : key;
                    run.Missing(key, $"{s.Path}: the game's {name} is missing, so this {t.Type} and every other of its kind are not placed. A game update may have changed the Dynamic Shooting scene.");
                    yield break;
                }
                if (t.Rides.HasValue)
                {
                    var node = run.C.Node(t.Rides.Value);
                    if (node == null) run.Log.Warning($"{s.Path}: the node {t.Rides.Value} it rides is not there, so it stands still.");
                    else shell.Riders.Add(new CourseRider(go.transform, node.transform));
                }
                if (t.Type == "animated") shell.Animated.Add(new CourseAnimated { Target = go, Motion = t.Motion, On = t.On });
                if (t.Type == "plinth")
                {
                    string held = t.Send, released = t.SendOff;
                    CourseGame.WirePlinth(go, held != null ? () => shell.Signal(held) : (System.Action)null, released != null ? () => shell.Signal(released) : (System.Action)null);
                }
            }
            go.name = "TubeKit course target " + s.Index + " " + key;
            st.Objects.Add(go);
            shell.Placed++;
        }
    }
}
