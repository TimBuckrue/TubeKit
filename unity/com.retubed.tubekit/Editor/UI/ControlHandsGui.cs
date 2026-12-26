// Format 8 in the inspector: TubeKit Firearm's Hands, one row for each control of the template that a hand works by a
// button, with a choice of As the template, Either hand, Left hand only, Right hand only, and No hand. As the template
// shows the template's own from its sheet. With no sheet every control has a row. A control the template does not have
// keeps its row while it is set, so its warning's fix can be seen.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class ControlHandsGui
    {
        /// <summary>A control's name in the inspector, such as Magazine Release.</summary>
        internal static string Label(string control)
        {
            switch (control)
            {
                case "magazineRelease": return "Magazine Release";
                case "slideRelease": return "Slide Release";
                case "slideLock": return "Slide Lock";
                case "carrierRelease": return "Carrier Release";
                case "safety": return "Safety";
                case "selector": return "Selector";
                case "actionLock": return "Action Lock";
                case "cylinderRelease": return "Cylinder Release";
                case "ejector": return "Ejector";
                case "hammer": return "Hammer";
            }
            return control;
        }

        /// <summary>A choice's words, such as "right hand only", for the package's word.</summary>
        internal static string Words(string word)
        {
            switch (word)
            {
                case "both": return "either hand";
                case "left": return "left hand only";
                case "right": return "right hand only";
                case "none": return "no hand";
            }
            return word;
        }

        /// <summary>The package's word for a choice, or null for As the template.</summary>
        internal static string Word(ControlHand h)
        {
            switch (h)
            {
                case ControlHand.Both: return "both";
                case ControlHand.Left: return "left";
                case ControlHand.Right: return "right";
                case ControlHand.None: return "none";
            }
            return null;
        }

        /// <summary>The choice of the package's word, As the template for null.</summary>
        internal static ControlHand Of(string word)
        {
            switch (word)
            {
                case "both": return ControlHand.Both;
                case "left": return ControlHand.Left;
                case "right": return ControlHand.Right;
                case "none": return ControlHand.None;
            }
            return ControlHand.Template;
        }

        /// <summary>A control's choice on the gun.</summary>
        internal static ControlHand Get(FirearmHands h, string control)
        {
            if (h == null) return ControlHand.Template;
            switch (control)
            {
                case "magazineRelease": return h.magazineRelease;
                case "slideRelease": return h.slideRelease;
                case "slideLock": return h.slideLock;
                case "carrierRelease": return h.carrierRelease;
                case "safety": return h.safety;
                case "selector": return h.selector;
                case "actionLock": return h.actionLock;
                case "cylinderRelease": return h.cylinderRelease;
                case "ejector": return h.ejector;
                case "hammer": return h.hammer;
            }
            return ControlHand.Template;
        }

        /// <summary>Sets a control's choice on the gun.</summary>
        internal static void Set(FirearmHands h, string control, ControlHand v)
        {
            switch (control)
            {
                case "magazineRelease": h.magazineRelease = v; break;
                case "slideRelease": h.slideRelease = v; break;
                case "slideLock": h.slideLock = v; break;
                case "carrierRelease": h.carrierRelease = v; break;
                case "safety": h.safety = v; break;
                case "selector": h.selector = v; break;
                case "actionLock": h.actionLock = v; break;
                case "cylinderRelease": h.cylinderRelease = v; break;
                case "ejector": h.ejector = v; break;
                case "hammer": h.hammer = v; break;
            }
        }

        /// <summary>The template's hands of each control it has, from its sheet. Null when no sheet says.</summary>
        internal static IReadOnlyDictionary<string, string> TemplateHands(TemplateSheet sheet) =>
            sheet != null && sheet.Firearm != null ? sheet.Firearm.Hands : null;

        /// <summary>The controls with a row: those of the template, and any other that is set. Every control with no sheet.</summary>
        internal static List<string> Rows(TubeKitFirearm gun, TemplateSheet sheet)
        {
            var tpl = TemplateHands(sheet);
            var rows = new List<string>();
            foreach (var c in PackageReader.HandControls)
                if (tpl == null || tpl.ContainsKey(c) || Get(gun != null ? gun.hands : null, c) != ControlHand.Template) rows.Add(c);
            return rows;
        }

        /// <summary>The Hands section of TubeKit Firearm.</summary>
        internal static void Draw(SerializedObject so, TubeKitFirearm gun, TemplateSheet sheet, bool single)
        {
            EditorGUILayout.Space(4f);
            GUILayout.Label(new GUIContent("Hands", "Which hand works each control, for a gun that is not ambidextrous."), Ui.Header);
            var hands = so.FindProperty("hands");
            if (!single || hands.hasMultipleDifferentValues)
            {
                EditorGUILayout.PropertyField(hands, new GUIContent("Hands", hands.tooltip), true);
                return;
            }
            var tpl = TemplateHands(sheet);
            var rows = Rows(gun, sheet);
            if (tpl != null && rows.Count == 0)
            {
                PartGui.Help("The template has no control a hand works by a button.");
                return;
            }
            foreach (var c in rows)
            {
                var p = hands.FindPropertyRelative(c);
                if (p == null) continue;
                string first = "As the template";
                if (tpl != null && tpl.TryGetValue(c, out var w)) first += " (" + Words(w) + ")";
                else if (tpl != null) first += " (the template has none)";
                var options = new[] { new GUIContent(first), new GUIContent("Either hand"), new GUIContent("Left hand only"), new GUIContent("Right hand only"), new GUIContent("No hand") };
                int now = EditorGUILayout.Popup(new GUIContent(Label(c), p.tooltip), p.enumValueIndex, options);
                if (now != p.enumValueIndex) p.enumValueIndex = now;
            }
            if (tpl == null) PartGui.Help("No sheet of the template says which controls it has. Make Sheets reads them.");
            PartGui.Help("The hand is the one that holds the gun. A hand pose is only a look. This decides which hand works a control.");
        }
    }
}
