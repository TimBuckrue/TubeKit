// TubeKit for Unity's part of a level feature (the reading part is the shared copy Editor\Shared\LevelFeature.cs, the
// game's part is the game's own): what of the scene it exports, its checks with their fixes, its part of levels.json,
// and what it draws on the TubeKit Level's inspector and in the Scene view. A feature's own file is
// Editor\Levels\Features\<Name>Feature.Editor.cs, a partial class in the namespace TubeKit.Backend.
// docs\LEVEL_FEATURES.md.
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal abstract partial class LevelFeature
    {
        /// <summary>true when the GameObject is part of the level for this feature, though it has no mesh, collider, or light (it then becomes a node)</summary>
        internal virtual bool IsContent(GameObject go) => false;

        /// <summary>
        /// true when the feature exports this inactive GameObject, with what is under it, as a hidden node that the level
        /// switches on later (a signal, or a clip that switches it on). Inactive objects are left out otherwise
        /// </summary>
        internal virtual bool ExportsHidden(GameObject go) => false;

        /// <summary>true when the feature exports this component, so the level's note does not list it as left out</summary>
        internal virtual bool Handles(Component c) => false;

        /// <summary>Exports what the feature reads of one node's GameObject into the node (n.Parts), with its checks. Runs in the walk, after the node's own parts.</summary>
        internal virtual void ExportNode(LevelExport e, GameObject go, LvlNode n, int index) { }

        /// <summary>Exports the feature's part of the level (e.Lvl.Parts) from the TubeKit Level and the scene, with its checks. Runs after the walk, every node made.</summary>
        internal virtual void Export(LevelExport e) { }

        /// <summary>writes the feature's fields of a level into levels.json (before the nodes). Leave out what equals the reader's default</summary>
        internal virtual void Write(JsonOut.Obj level, LvlLevel l) { }

        /// <summary>writes the feature's fields of a node into levels.json (after the node's own)</summary>
        internal virtual void WriteNode(JsonOut.Obj node, LvlNode n) { }

        /// <summary>the words of a TubeKit On Signal's action menu for this feature's SignalWords, such as "Spawn" for "spawn", or null for the word itself</summary>
        internal virtual string SignalWordLabel(string word) => null;

        /// <summary>true when the object can carry out one of this feature's SignalWords (it has what the action needs), so TubeKit On Signal offers it there</summary>
        internal virtual bool CanDo(string word, GameObject go) => false;

        /// <summary>the signals this feature's parts of the level send (a course target that falls, for one), so the check of signals nothing listens for counts them</summary>
        internal virtual System.Collections.Generic.IEnumerable<string> SignalsSent(LevelExport e) => null;

        /// <summary>
        /// the signals this feature sends by itself, whether or not a maker asked (a course's "run started", for one):
        /// they count as sent, so a listener for one is not warned that nothing sends it, but they are never reported
        /// as heard by nothing
        /// </summary>
        internal virtual System.Collections.Generic.IEnumerable<string> SignalsSentAnyway(LevelExport e) => null;

        /// <summary>the signals this feature's parts of the level wait for (a spawn that waits for a signal, for one)</summary>
        internal virtual System.Collections.Generic.IEnumerable<string> SignalsHeard(LevelExport e) => null;

        /// <summary>
        /// the objects of this feature's that do nothing until a TubeKit On Signal on the same object does one of its
        /// SignalWords (a spawn that waits for a signal, for one), each with that word. The motion feature's check warns
        /// for one with no such On Signal, as it would never start
        /// </summary>
        internal virtual System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<GameObject, string>> WaitForAction(LevelExport e) => null;

        /// <summary>the TubeKit Level inspector group the feature's fields go in: one of LevelInspector's groups, or a name of its own drawn after them</summary>
        internal virtual string InspectorGroup => LevelInspector.Game;

        /// <summary>draws the feature's fields of the TubeKit Level, in its group</summary>
        internal virtual void Inspector(LevelInspector i) { }

        /// <summary>draws in the Scene view while the TubeKit Level is selected</summary>
        internal virtual void SceneGui(TubeKitLevel level) { }

        /// <summary>the oldest TubeKit that knows the feature, such as "1.2.0", for the profile's TubeKit Version check, or null</summary>
        internal virtual string Since => null;

        /// <summary>
        /// what an older TubeKit than Since does with this level, when it matters to the player, such as "builds it
        /// without its lightmaps". Null: nothing a player would miss, no warning
        /// </summary>
        internal virtual string OlderTubeKit(LvlLevel l) => null;
    }
}
