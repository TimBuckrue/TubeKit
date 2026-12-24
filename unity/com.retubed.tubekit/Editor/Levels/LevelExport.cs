// What a level feature's export works with (LevelFeature.Editor.cs): the level's scene and its TubeKit Level, the level
// as it is being written, its nodes and their GameObjects, the package being built, and the checks, each issue on the
// object it names. And what its inspector part works with: LevelInspector, the TubeKit Level's fields by name.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    internal sealed class LevelExport
    {
        readonly LevelPass pass;

        internal LevelExport(LevelPass pass, LevelFeature feature)
        {
            this.pass = pass;
            Feature = feature;
        }

        internal LevelFeature Feature { get; }

        /// <summary>the level's scene</summary>
        internal Scene Scene => pass.Scene;

        /// <summary>the scene's TubeKit Level</summary>
        internal TubeKitLevel Level => pass.Level;

        /// <summary>the level as it is being written: the feature puts its part into Lvl.Parts</summary>
        internal LvlLevel Lvl => pass.Lvl;

        /// <summary>the level's ID for messages</summary>
        internal string Id => pass.Id;

        /// <summary>true while a package is being built (Build, Test in Game), false for the inspector's checks: then nothing is written</summary>
        internal bool Building => pass.Build != null;

        /// <summary>the package being built, or null during the inspector's checks. Add files with Build.AddFile</summary>
        internal PackageBuild Build => pass.Build;

        /// <summary>the exported GameObjects, in the order of Lvl.Nodes</summary>
        internal IReadOnlyList<GameObject> NodeObjects => pass.NodeObjects;

        /// <summary>the node index of a GameObject, or -1 when it is not a node</summary>
        internal int NodeIndex(GameObject go) => go != null ? pass.NodeObjects.IndexOf(go) : -1;

        /// <summary>
        /// the chunk nodes of the level's terrains, each the node's index and its Terrain (LevelPassTerrain.cs). A chunk has
        /// no renderer in the scene: what Unity gave the Terrain (its lightmap) applies to it, as its UV1 runs 0 to 1 over
        /// the whole terrain. Empty during the inspector's checks, as chunks are made only while building
        /// </summary>
        internal IReadOnlyList<KeyValuePair<int, Terrain>> TerrainChunkNodes => pass.TerrainChunkNodes;

        /// <summary>the components of a type on the scene's exported GameObjects (active, not EditorOnly)</summary>
        internal List<T> Find<T>() where T : Component => pass.FindExported<T>();

        /// <summary>an error: the export stops. Set the issue's FixLabel and Fix for a fix button</summary>
        internal Issue Error(string message, Object context) => pass.ErrorOf(message, context);

        internal Issue Warning(string message, Object context) => pass.WarnOf(message, context);

        internal Issue Note(string message, Object context) => pass.NoteOf(message, context);
    }

    /// <summary>
    /// The TubeKit Level's inspector for a level feature: its group's heading is drawn already. Prop draws a field of
    /// the TubeKit Level by its serialized name, with its tooltip.
    /// </summary>
    internal sealed class LevelInspector
    {
        /// <summary>the inspector's own groups, in their order</summary>
        internal const string Identity = "Identity", SkyAndLight = "Sky and Light", Surfaces = "Surfaces", Game = "Game";

        internal LevelInspector(SerializedObject so, TubeKitLevel level)
        {
            Object = so;
            Level = level;
        }

        internal SerializedObject Object { get; }

        /// <summary>the TubeKit Level, as it is now (read its fields to show only those that apply)</summary>
        internal TubeKitLevel Level { get; }

        /// <summary>draws a field of the TubeKit Level. False when it has no field of that name</summary>
        internal bool Prop(string name, string label = null)
        {
            var p = Object.FindProperty(name);
            if (p == null) return false;
            EditorGUILayout.PropertyField(p, new GUIContent(label ?? p.displayName, p.tooltip), true);
            return true;
        }

        /// <summary>draws a field one step in, under the field it belongs to</summary>
        internal bool Indented(string name, string label = null)
        {
            using (new EditorGUI.IndentLevelScope()) return Prop(name, label);
        }
    }
}
