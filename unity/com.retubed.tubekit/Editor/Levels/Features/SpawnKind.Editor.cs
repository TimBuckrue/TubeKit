// TubeKit for Unity's part of a kind of spawn (SpawnKind.cs is the part every reader shares): its fields on TubeKit
// Spawn's inspector, its export of one spawn with the checks and their fixes, its fields in levels.json, and what the
// Scene view draws for it. A kind's own file is Editor\Levels\Features\<Name>SpawnKind.Editor.cs, a partial class in
// the namespace TubeKit.Backend, and its fields on the component are Runtime\TubeKitSpawn.<Name>.cs.
using System.Collections.Generic;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal abstract partial class SpawnKind
    {
        /// <summary>draws the kind's fields of the spawn, between Kind and Starts</summary>
        internal virtual void Inspector(SpawnInspector i) { }

        /// <summary>
        /// Exports one spawn of the kind into s.Parts, with its checks (each on the spawn, with a fix where there is
        /// one). False when the spawn cannot be written: then it gave an error, or a warning when the level is fine
        /// without it.
        /// </summary>
        internal abstract bool Export(SpawnExport e, TubeKitSpawn spawn, LvlSpawn s);

        /// <summary>checks of every spawn of the kind in the level together: counts and limits. Runs after each was exported</summary>
        internal virtual void ExportAll(SpawnExport e, List<KeyValuePair<TubeKitSpawn, LvlSpawn>> mine) { }

        /// <summary>writes the kind's own fields of a spawn into levels.json. Leave out what equals the reader's default</summary>
        internal abstract void Write(JsonOut.Obj o, LvlSpawn s);

        /// <summary>draws the spawn in the Scene view, always, so the level can be read at a glance. selected: its object is selected</summary>
        internal virtual void Gizmo(TubeKitSpawn spawn, bool selected) { }

        /// <summary>the box the placed thing takes in the spawn's space, for the Scene view's frame (F), or null</summary>
        internal virtual Bounds? Box(TubeKitSpawn spawn) => null;

        /// <summary>the kind's word for a new spawn of the GameObject menu, and its name there, such as "Item Spawn"</summary>
        internal virtual string MenuName => Label + " Spawn";
    }
}

namespace TubeKit.Unity.Editor
{
    /// <summary>what a kind's export works with: the level's export (its checks, nodes, and package) and the things spawns name</summary>
    internal sealed class SpawnExport
    {
        internal SpawnExport(LevelExport level) { Level = level; }

        internal LevelExport Level { get; }

        /// <summary>true while a package is being built, false for the inspector's checks</summary>
        internal bool Building => Level.Building;

        List<OwnItemInfo> own;
        NavOverlay nav;

        /// <summary>the items of the mod, from the profiles that list the level's scene, read once per check</summary>
        internal List<OwnItemInfo> OwnItems => own ?? (own = SpawnContent.OwnItems(Level.Scene, true));

        /// <summary>where enemies walk in the level's scene, made or confirmed once per check</summary>
        internal NavOverlay Nav => nav ?? (nav = NavOverlay.Of(Level.Scene));

        internal Issue Error(string message, Object context) => Level.Error(message, context);
        internal Issue Warning(string message, Object context) => Level.Warning(message, context);
        internal Issue Note(string message, Object context) => Level.Note(message, context);
    }

    /// <summary>
    /// TubeKit Spawn's inspector for a kind's fields. Prop draws a field of the spawn by its serialized name, with its
    /// tooltip.
    /// </summary>
    internal sealed class SpawnInspector
    {
        internal SpawnInspector(SerializedObject so, TubeKitSpawn spawn)
        {
            Object = so;
            Spawn = spawn;
        }

        internal SerializedObject Object { get; }

        /// <summary>the spawn as it is now (read its fields to show only those that apply)</summary>
        internal TubeKitSpawn Spawn { get; }

        /// <summary>true when this spawn's search list should open now (a check's fix asked for it)</summary>
        internal bool OpenPicker;

        internal SerializedProperty Find(string name) => Object.FindProperty(name);

        /// <summary>draws a field of the spawn. False when it has no field of that name</summary>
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
