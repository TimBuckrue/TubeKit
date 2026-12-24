// A window that draws one object's inspector, for the cost measurement of the spawns (SpawnCost.cs): its draws are
// timed one by one. Developer only. Unity needs the window in a file of its own name.
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal sealed class SpawnCostInspector : EditorWindow
    {
        internal UnityEditor.Editor Inspector;
        Vector2 scroll;

        void OnGUI()
        {
            if (Inspector == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            Inspector.OnInspectorGUI();
            EditorGUILayout.EndScrollView();
        }
    }
}
