// TubeKit Terrain's inspector: Mesh Detail, Ground Material, Tint From Layers, and Trees as Unity draws them, and Surfaces as one row per
// terrain layer, named after the layer, with the game content list's search button as TubeKit Surface has.
using TubeKit.Unity;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitTerrain))]
    internal sealed class TubeKitTerrainEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var so = serializedObject;
            EditorGUILayout.PropertyField(so.FindProperty("meshDetail"));
            EditorGUILayout.PropertyField(so.FindProperty("groundMaterial"));
            EditorGUILayout.PropertyField(so.FindProperty("tintFromLayers"));
            var surfaces = so.FindProperty("surfaces");
            var tk = (TubeKitTerrain)target;
            var t = tk != null ? tk.GetComponent<Terrain>() : null;
            var layers = t != null && t.terrainData != null ? t.terrainData.terrainLayers : null;
            EditorGUILayout.LabelField(new GUIContent("Surfaces", surfaces.tooltip));
            using (new EditorGUI.IndentLevelScope())
            {
                if (layers == null || layers.Length == 0)
                    EditorGUILayout.LabelField("Paint a terrain layer to give it a surface.", EditorStyles.miniLabel);
                else
                {
                    GrowSurfaces(surfaces, layers.Length);
                    for (int k = 0; k < layers.Length; k++)
                    {
                        string name = layers[k] != null ? layers[k].name : "Layer " + k;
                        ContentIdField.Layout(surfaces.GetArrayElementAtIndex(k), new GUIContent(name, surfaces.tooltip), IdKind.Surface);
                    }
                }
            }
            EditorGUILayout.PropertyField(so.FindProperty("trees"));
            so.ApplyModifiedProperties();
        }

        /// <summary>
        /// gives Surfaces a row for each terrain layer. A new row starts empty, the level's Default Surface: Unity's
        /// own growing of an array copies the last row into the new ones, which gave a new layer the last layer's surface
        /// </summary>
        internal static void GrowSurfaces(SerializedProperty surfaces, int count)
        {
            int was = surfaces.arraySize;
            if (was >= count) return;
            surfaces.arraySize = count;
            for (int k = was; k < count; k++) surfaces.GetArrayElementAtIndex(k).stringValue = "";
        }
    }
}
