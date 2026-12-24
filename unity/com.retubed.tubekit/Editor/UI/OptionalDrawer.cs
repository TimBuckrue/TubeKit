// One line for a value the template supplies unless the item sets it (Runtime\TemplateTypes.cs): the label, a toggle,
// and the value. Off, the line shows "template's" in place of the value, with the template's number when a sheet gives
// it, or what the caller says stands there, such as 0 for the price of a prop that has no template. One drawer serves
// all five optional types.
using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomPropertyDrawer(typeof(OptionalFloat))]
    [CustomPropertyDrawer(typeof(OptionalInt))]
    [CustomPropertyDrawer(typeof(OptionalBool))]
    [CustomPropertyDrawer(typeof(OptionalVector3))]
    [CustomPropertyDrawer(typeof(OptionalRotation))]
    internal sealed class OptionalDrawer : PropertyDrawer
    {
        internal const string TemplateWord = "template's";
        internal const string DefaultWord = "default";
        /// <summary>What a Hub price left off is on a prop or an attachment, which has no template to take one from.</summary>
        internal const string ZeroWord = "0";
        const float ToggleWidth = 18f;

        static GUIStyle offStyle;

        static GUIStyle OffStyle
        {
            get
            {
                if (offStyle == null)
                {
                    offStyle = new GUIStyle(EditorStyles.label) { fontStyle = FontStyle.Italic };
                    var c = offStyle.normal.textColor;
                    offStyle.normal.textColor = new Color(c.r, c.g, c.b, c.a * 0.6f);
                }
                return offStyle;
            }
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) => Draw(position, property, label, null);

        /// <summary>True for a property of one of the five optional types.</summary>
        internal static bool IsOptional(SerializedProperty p) =>
            p != null && (p.type == nameof(OptionalFloat) || p.type == nameof(OptionalInt) || p.type == nameof(OptionalBool)
                          || p.type == nameof(OptionalVector3) || p.type == nameof(OptionalRotation));

        /// <summary>
        /// What stands in place of the value while it is off: offWord when given, else "template's", or "default" for a
        /// switch, and the template's value when known.
        /// </summary>
        internal static string OffText(SerializedProperty property, string templateValue, string offWord = null)
        {
            if (!string.IsNullOrEmpty(offWord)) return offWord;
            string word = property != null && property.type == nameof(OptionalBool) ? DefaultWord : TemplateWord;
            return string.IsNullOrEmpty(templateValue) ? word : word + ": " + templateValue;
        }

        /// <summary>What the line shows in place of the toggle's right side: the value when on, else OffText. For tests.</summary>
        internal static string Shown(SerializedProperty property, string templateValue = null, string offWord = null)
        {
            var set = property?.FindPropertyRelative("set");
            var value = property?.FindPropertyRelative("value");
            if (set == null || value == null) return null;
            if (!set.boolValue) return OffText(property, templateValue, offWord);
            switch (value.propertyType)
            {
                case SerializedPropertyType.Float: return Num(value.floatValue);
                case SerializedPropertyType.Integer: return value.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return value.boolValue ? "on" : "off";
                case SerializedPropertyType.Vector3: return Vec(value.vector3Value);
                case SerializedPropertyType.Quaternion: return Vec(Angles(value.quaternionValue));
                default: return null;
            }
        }

        internal static string Num(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

        /// <summary>
        /// A rotation as the field shows it: Euler angles in degrees, each from -180 to 180, rounded to a thousandth of a
        /// degree, finer than a quaternion of six decimals holds, so 338.0001 shows as -22 and -0 as 0.
        /// </summary>
        internal static Vector3 Angles(Quaternion q)
        {
            var e = q.eulerAngles;
            return new Vector3(Angle(e.x), Angle(e.y), Angle(e.z));
        }

        internal static float Angle(float degrees)
        {
            double a = Math.Round(degrees, 3);
            a = a - 360.0 * Math.Floor((a + 180.0) / 360.0);
            if (a == -180.0) a = 180.0;
            a = Math.Round(a, 3);
            return a == 0.0 ? 0f : (float)a;
        }

        static string Vec(Vector3 v) => Num(v.x) + ", " + Num(v.y) + ", " + Num(v.z);

        /// <summary>
        /// The line in a rect, with the template's value shown while it is off when templateValue is given, or offWord in
        /// place of "template's" when given.
        /// </summary>
        internal static void Draw(Rect position, SerializedProperty property, GUIContent label, string templateValue, string offWord = null)
        {
            var set = property.FindPropertyRelative("set");
            var value = property.FindPropertyRelative("value");
            if (set == null || value == null)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }
            position.height = EditorGUIUtility.singleLineHeight;
            label = EditorGUI.BeginProperty(position, label, property);
            int indent = EditorGUI.indentLevel;
            try
            {
                var rest = EditorGUI.PrefixLabel(position, label);
                EditorGUI.indentLevel = 0;
                var toggle = new Rect(rest.x, rest.y, ToggleWidth, rest.height);
                var field = new Rect(rest.x + ToggleWidth, rest.y, Mathf.Max(0f, rest.width - ToggleWidth), rest.height);

                EditorGUI.showMixedValue = set.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                string offTip = !string.IsNullOrEmpty(offWord) ? offWord : "the " + (property.type == nameof(OptionalBool) ? DefaultWord : TemplateWord);
                bool on = EditorGUI.Toggle(toggle, new GUIContent("", "On: the item's value. Off: " + offTip + "."), set.boolValue);
                if (EditorGUI.EndChangeCheck()) set.boolValue = on;
                EditorGUI.showMixedValue = false;

                if (set.boolValue || set.hasMultipleDifferentValues) Value(field, value);
                else EditorGUI.LabelField(field, OffText(property, templateValue, offWord), OffStyle);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                EditorGUI.showMixedValue = false;
                EditorGUI.EndProperty();
            }
        }

        /// <summary>The same in the layout.</summary>
        internal static void Layout(SerializedProperty property, GUIContent label, string templateValue = null, string offWord = null)
        {
            if (property == null) return;
            var r = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            Draw(r, property, label ?? new GUIContent(property.displayName, property.tooltip), templateValue, offWord);
        }

        static void Value(Rect field, SerializedProperty value)
        {
            EditorGUI.showMixedValue = value.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            switch (value.propertyType)
            {
                case SerializedPropertyType.Float:
                {
                    float f = EditorGUI.DelayedFloatField(field, value.floatValue);
                    if (EditorGUI.EndChangeCheck()) value.floatValue = f;
                    break;
                }
                case SerializedPropertyType.Integer:
                {
                    int i = EditorGUI.DelayedIntField(field, value.intValue);
                    if (EditorGUI.EndChangeCheck()) value.intValue = i;
                    break;
                }
                case SerializedPropertyType.Boolean:
                {
                    bool b = EditorGUI.Toggle(field, value.boolValue);
                    if (EditorGUI.EndChangeCheck()) value.boolValue = b;
                    break;
                }
                case SerializedPropertyType.Vector3:
                {
                    var v = EditorGUI.Vector3Field(field, GUIContent.none, value.vector3Value);
                    if (EditorGUI.EndChangeCheck()) value.vector3Value = v;
                    break;
                }
                case SerializedPropertyType.Quaternion:
                {
                    // shown as Euler angles in degrees from -180 to 180, as the Transform shows a rotation
                    var e = EditorGUI.Vector3Field(field, GUIContent.none, Angles(value.quaternionValue));
                    if (EditorGUI.EndChangeCheck()) value.quaternionValue = Quaternion.Euler(e);
                    break;
                }
                default:
                    EditorGUI.EndChangeCheck();
                    EditorGUI.PropertyField(field, value, GUIContent.none);
                    break;
            }
            EditorGUI.showMixedValue = false;
        }
    }
}
