// The inspectors of the kinds made from a template (TubeKit Round, TubeKit Magazine, TubeKit Firearm), of a gun's parts
// and points, and the sheet's lines under each: the template's values while a field is off, the template object a
// part stands for, and a toggle for the template drawn in the Scene view.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>What the three kinds' inspectors share: the template picker, optional values, and the sheet's lines.</summary>
    internal abstract class TemplateKindEditor : UnityEditor.Editor
    {
        protected readonly ListFields lists = new ListFields();
        /// <summary>The template's sheet for a single target, or null.</summary>
        protected TemplateSheet Sheet;
        protected TubeKitModProfile Profile;

        /// <summary>The sheet's kind: round, magazine, or firearm.</summary>
        protected abstract string Kind { get; }

        protected abstract void Fields();

        protected Component Comp => target as Component;

        protected bool Single => targets.Length == 1;

        public override void OnInspectorGUI()
        {
            var c = Comp;
            if (c == null) return;
            Sheet = Single ? TemplateSheets.Get(TemplateSheets.TemplateOf(c), Kind) : null;
            Profile = Single ? TemplatePicks.ProfileFor(c.gameObject) : Ui.OpenProfile;
            serializedObject.Update();
            Fields();
            serializedObject.ApplyModifiedProperties();
            if (Single) SheetLines(c);
            if (Single) HandMenus.KindButton(c);      // Shape Hands, also in the component's menu (HandMenus.cs)
        }

        // ------------------------------------------------------------------------------------------------ fields
        protected SerializedProperty P(string name) => serializedObject.FindProperty(name);

        protected void Template()
        {
            var p = P("template");
            string word = TemplatePicks.KindWord(Kind);
            PickField.Layout(p, new GUIContent("Template", p.tooltip), TemplatePicks.Templates(Kind), null,
                             Kind == "firearm" ? "Choose from the game's guns. Only those that may be a template are listed." : "Choose from the game's " + word + "s.",
                             TemplatePicks.Listed(Kind) ? "None of the game's " + word + "s may be a template."
                                                        : "No game content list, or one older than rounds, magazines, and guns. Refresh it in the TubeKit window to choose from the game's " + word + "s.");
            if (p.hasMultipleDifferentValues) return;
            string id = TemplateSheets.IdOf(p.stringValue);
            if (id.Length == 0) return;
            if (TemplatePicks.Listed(Kind))
            {
                bool listed = false;
                foreach (var x in Ui.Try(() => ContentList.ItemsOfKind(Kind == "round" ? ContentList.Round : Kind == "magazine" ? ContentList.Magazine : Kind == "melee" ? ContentList.Melee : Kind == "muzzleDevice" ? ContentList.MuzzleDevice : ContentList.Firearm), null) ?? Array.Empty<string>())
                    if (x == id) { listed = true; break; }
                if (!listed)
                {
                    EditorGUILayout.HelpBox(id + " is not a " + word + " of the game's content list.", MessageType.Warning);
                    return;
                }
            }
            string why = TemplatePicks.Refused(Kind, id, out string note);
            if (why != null) EditorGUILayout.HelpBox(id + " " + why + ". Choose another template.", MessageType.Warning);
            else if (TemplatePicks.Listed(Kind) && !TemplatePicks.ListingKnowsTemplates(Kind))
                PartGui.Help("The content list is older than this TubeKit. Refresh it in the TubeKit window to see which items can be templates.");
        }

        /// <summary>An optional value, with the sheet's present value of the package field while it is off.</summary>
        protected void Opt(string name, string field = null, string unit = "")
        {
            var p = P(name);
            if (p == null) return;
            OptionalDrawer.Layout(p, new GUIContent(p.displayName, p.tooltip), SheetValue(field, unit));
        }

        protected void OptRel(SerializedProperty parent, string name, string field = null, string unit = "")
        {
            var p = parent != null ? parent.FindPropertyRelative(name) : null;
            if (p == null) return;
            OptionalDrawer.Layout(p, new GUIContent(p.displayName, p.tooltip), SheetValue(field, unit));
        }

        protected string SheetValue(string field, string unit)
        {
            if (Sheet == null || field == null || !Sheet.TryValue(field, out double? v) || !v.HasValue) return null;
            return OptionalDrawer.Num(v.Value) + unit;
        }

        protected void Field(string name)
        {
            var p = P(name);
            if (p != null) EditorGUILayout.PropertyField(p, true);
        }

        /// <summary>A single caliber or fit: the template's, or one of the mod's own.</summary>
        protected void OwnRef(string name, DefinitionKind kind)
        {
            var p = P(name);
            string word = DefinitionPass.KindWord(kind);
            PickField.Layout(p, new GUIContent(p.displayName, p.tooltip), TemplatePicks.Refs(kind, Profile, true), OptionalDrawer.TemplateWord,
                             "Choose the template's " + word + ", or one of the mod's own.", null);
        }

        /// <summary>A list of calibers or fits: template, the mod's own, or the game's.</summary>
        protected void RefList(string name, DefinitionKind kind)
        {
            var p = P(name);
            string word = DefinitionPass.KindWord(kind);
            var profile = Profile;
            lists.RowList(p, new GUIContent(p.displayName + (p.arraySize == 0 && !p.hasMultipleDifferentValues ? " (template's)" : ""), p.tooltip),
                          () => TemplatePicks.Refs(kind, profile, false),
                          "Choose the template's " + word + "s, one of the mod's own, or one of the game's.", null);
        }

        /// <summary>Hide Template Names, with the sheet's objects to choose from.</summary>
        protected void HideNames()
        {
            var p = P("hideTemplateNames");
            var sheet = Sheet;
            lists.RowList(p, new GUIContent("Hide Template Names", p.tooltip), () => TemplatePicks.Objects(sheet),
                          "Choose one of the template's objects.", "No sheet of the template. Make Sheets reads it from your game.");
        }

        // ------------------------------------------------------------------------------------------------ the sheet
        void SheetLines(Component c)
        {
            string id = TemplateSheets.IdOf(TemplateSheets.TemplateOf(c));
            EditorGUILayout.Space(6f);
            GUILayout.Label("Template Sheet", Ui.Header);
            if (id.Length > 0)
            {
                var res = TemplateSheets.Read(id);
                if (res == null) PartGui.Help("No sheet of " + id + " in this project.");
                else if (res.Sheet == null) EditorGUILayout.HelpBox("The sheet of " + id + " does not read: " + res.Error + " Make it again.", MessageType.Warning);
                else if (res.Sheet.Kind != Kind)
                    EditorGUILayout.HelpBox("The sheet of " + id + " is of a " + TemplatePicks.KindWord(res.Sheet.Kind) + ". Choose a " + TemplatePicks.KindWord(Kind) + " as the template.", MessageType.Warning);
                else
                {
                    var s = res.Sheet;
                    string from = (string.IsNullOrEmpty(s.Game) ? "" : "Game build " + s.Game) + (string.IsNullOrEmpty(s.Written) || s.Written.Length < 10 ? "" : (string.IsNullOrEmpty(s.Game) ? "Read " : ", read ") + s.Written.Substring(0, 10));
                    if (from.Length > 0) PartGui.Help(from + ".");
                    foreach (var problem in s.Problems) PartGui.Help("Not read: " + problem);
                }
                // the real model behind the item, from the template's item sheet
                var real = Ui.Try(() => ItemSheets.Read(id), null);
                if (real == null) PartGui.Help("No item sheet of " + id + " yet, so wire boxes stand in for the real model. Make Sheets reads it.");
                else if (real.Value == null) EditorGUILayout.HelpBox("The item sheet of " + id + " does not read: " + real.Error + " Make Sheets again.", MessageType.Warning);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                bool show = EditorGUILayout.ToggleLeft(new GUIContent("Show in Scene View", TemplateGhost.Legend), TemplateGhost.Shown);
                if (EditorGUI.EndChangeCheck())
                {
                    TemplateGhost.Shown = show;
                    SceneView.RepaintAll();
                }
                SheetRun.Button(() => SheetRun.ForItem(c), GUILayout.Width(110f));
            }
        }
    }

    [CustomEditor(typeof(TubeKitMuzzleDevice))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitMuzzleDeviceEditor : TemplateKindEditor
    {
        protected override string Kind => "muzzleDevice";

        protected override void Fields()
        {
            Template();
            Opt("mass", "mass", " kg");
            Field("colliders");
            Opt("suppressed");
            Opt("flashSuppression", "muzzleDevice.flashSuppression");
            Opt("smokeSuppression", "muzzleDevice.smokeSuppression");
            Opt("inaccuracy", "muzzleDevice.inaccuracyMOA", " MOA");
            if (Single && Sheet?.MuzzleDevice != null)
            {
                var d = Sheet.MuzzleDevice;
                PartGui.Help("It threads on where the root is. Its mounts: " + (d.Mounts.Count > 0 ? string.Join(", ", d.Mounts) : "none")
                             + ". A TubeKit Point with Muzzle moves where the shot leaves, and a TubeKit Mount adds a rail of its own.");
            }
        }
    }

    [CustomEditor(typeof(TubeKitMelee))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitMeleeEditor : TemplateKindEditor
    {
        protected override string Kind => "melee";

        protected override void Fields()
        {
            Template();
            Opt("mass", "mass", " kg");
            Field("colliders");
            Opt("bluntDamage", "melee.bluntDamage");
            if (Single && Sheet?.Melee != null)
            {
                var m = Sheet.Melee;
                PartGui.Help("The template has " + m.Blades.Count + " blade" + (m.Blades.Count == 1 ? "" : "s") + ". A child with a TubeKit Blade moves one: the starter's Blade sits on blade 0."
                             + (m.GripOnRoot ? " Its grab point is its root: TubeKit Hand Shapes say how it is held." : ""));
            }
        }
    }

    [CustomEditor(typeof(TubeKitRound))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitRoundEditor : TemplateKindEditor
    {
        protected override string Kind => "round";

        protected override void Fields()
        {
            Template();
            OwnRef("caliber", DefinitionKind.Caliber);
            Opt("mass", "mass", " kg");
            lists.ObjectList(P("liveNodes"), new GUIContent("Live Nodes", P("liveNodes").tooltip));
            lists.ObjectList(P("spentNodes"), new GUIContent("Spent Nodes", P("spentNodes").tooltip));
            Opt("projectiles", "round.projectiles");
            Opt("velocity", "round.velocity", " m/s");
            Opt("velocityScale");
            Opt("pressureScale");
            Opt("recoilScale");
            Opt("spread", "round.spread", " MOA");
            Opt("inaccuracy", "round.inaccuracy", " MOA");
            var own = P("ownProjectile");
            EditorGUILayout.PropertyField(own);
            if (own.boolValue || own.hasMultipleDifferentValues)
                using (new EditorGUI.IndentLevelScope())
                {
                    var pr = P("projectile");
                    OptRel(pr, "mass", "round.projectile.mass", " kg");
                    OptRel(pr, "diameter", "round.projectile.diameter", " m");
                    OptRel(pr, "length", "round.projectile.length", " m");
                    OptRel(pr, "damageScale");
                    OptRel(pr, "dragScale");
                }
            Field("inLoot");
        }
    }

    [CustomEditor(typeof(TubeKitMagazine))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitMagazineEditor : TemplateKindEditor
    {
        protected override string Kind => "magazine";

        protected override void Fields()
        {
            Template();
            OwnRef("fit", DefinitionKind.MagazineFit);
            Opt("mass", "mass", " kg");
            Opt("capacity", "magazine.capacity");
            Opt("visibleRounds", "magazine.visibleRounds");
            var hide = P("hideTemplate");
            EditorGUILayout.PropertyField(hide);
            if (hide.hasMultipleDifferentValues || hide.enumValueIndex == (int)MagazineHide.Listed)
                using (new EditorGUI.IndentLevelScope()) HideNames();
            Field("follower");
            Opt("spring");
            var own = P("ownStack");
            EditorGUILayout.PropertyField(own);
            if (own.boolValue || own.hasMultipleDifferentValues)
                using (new EditorGUI.IndentLevelScope())
                {
                    var st = P("stack");
                    TopField(st, "topPosition");
                    TopField(st, "topRotation");
                    OptRel(st, "spacing", "magazine.stack.spacing", " m");
                    OptRel(st, "straight", "magazine.stack.straight", " m");
                    OptRel(st, "lean", null, "");
                    if (Single && own.boolValue) LeanSquare((TubeKitMagazine)target, st.FindPropertyRelative("lean"));
                    var curve = st.FindPropertyRelative("curve");
                    EditorGUILayout.PropertyField(curve);
                    if (curve.hasMultipleDifferentValues || curve.enumValueIndex == (int)StackCurve.Radius)
                        using (new EditorGUI.IndentLevelScope()) EditorGUILayout.PropertyField(st.FindPropertyRelative("curveRadius"));
                    // the values a drum or a model with witness holes needs, folded away, and open while one is set
                    var prp = st.FindPropertyRelative("perRoundPosition");
                    var prr = st.FindPropertyRelative("perRoundRotation");
                    var steps = st.FindPropertyRelative("topSteps");
                    bool used = prp.FindPropertyRelative("set").boolValue || prr.FindPropertyRelative("set").boolValue || steps.arraySize > 0
                                || prp.hasMultipleDifferentValues || prr.hasMultipleDifferentValues || steps.hasMultipleDifferentValues;
                    bool open = EditorGUILayout.Foldout(used || prp.isExpanded, new GUIContent(DrumFold, DrumFoldTip), true);
                    if (!used) prp.isExpanded = open;
                    if (open)
                        using (new EditorGUI.IndentLevelScope())
                        {
                            OptRel(st, "perRoundPosition");
                            OptRel(st, "perRoundRotation");
                            EditorGUILayout.PropertyField(steps, new GUIContent("Top Steps", steps.tooltip), true);
                        }
                }
            Field("colliders");
            RefList("calibers", DefinitionKind.Caliber);
            Field("inLoot");
            if (Single) RoundPreview.Gui((TubeKitMagazine)target, Sheet);       // Preview Rounds (RoundPreview.cs)
        }

        internal const string SquareLabel = "Square to the Top Round";
        internal const string SquareTip = "Sets Lean so the stack's line runs square to the top round.";

        /// <summary>
        /// Under Lean, with the template's sheet: where the stack's line runs against the top round, from the numbers
        /// Preview Rounds draws by, and Square to the Top Round, which sets Lean to make it square. Nothing without a sheet.
        /// </summary>
        void LeanSquare(TubeKitMagazine m, SerializedProperty lean)
        {
            serializedObject.ApplyModifiedProperties();
            var plan = Ui.Try(() => RoundPreview.Plan(m, Sheet), null);
            float? d = plan != null && plan.Why == null ? RoundPreview.FromSquare(plan.Column) : null;
            string line = RoundPreview.SquareLine(d);
            if (line == null) return;
            using (new EditorGUI.IndentLevelScope())
            {
                PartGui.Help(line);
                float want = (float)Math.Round(RoundPreview.LeanNow(m) + d.Value, 2);
                if (Mathf.Abs(want) > TubeKit.Backend.PackageReader.MaxLean)
                {
                    PartGui.Help("Square to the top round needs a lean of " + want.ToString("0.0", CultureInfo.InvariantCulture) + " degrees, past "
                                 + TubeKit.Backend.PackageReader.MaxLean.ToString("0", CultureInfo.InvariantCulture) + ".");
                    return;
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(Mathf.Abs(d.Value) < 0.05f))
                        if (GUILayout.Button(new GUIContent(SquareLabel, SquareTip), GUILayout.Width(170f)))
                        {
                            lean.FindPropertyRelative("set").boolValue = true;
                            lean.FindPropertyRelative("value").floatValue = want;
                            serializedObject.ApplyModifiedProperties();
                        }
                }
            }
        }

        internal const string DrumFold = "Drums and Witness Holes";
        internal const string DrumFoldTip = "Per Round Position and Per Round Rotation for a drum, and Top Steps for a model with witness holes.";

        /// <summary>
        /// Top Position or Top Rotation. Turned on, it starts at the template's top round from the sheet, so the rounds
        /// stay where they were until the value is changed.
        /// </summary>
        void TopField(SerializedProperty st, string name)
        {
            var p = st.FindPropertyRelative(name);
            var set = p.FindPropertyRelative("set");
            bool was = set.boolValue || set.hasMultipleDifferentValues;
            OptRel(st, name);
            if (was || !set.boolValue || !Single) return;
            var top = Sheet?.Magazine?.TopRound;
            if (top == null) return;
            var value = p.FindPropertyRelative("value");
            // the sheet's own numbers, as the game's data holds them: no rounding, only w turned to 0 or more
            if (name == "topPosition") value.vector3Value = SheetMath.V(top.Pos);
            else value.quaternionValue = TopRoundHandle.SameTurn(SheetMath.Q(top.Rot));
        }
    }

    [CustomEditor(typeof(TubeKitFirearm))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitFirearmEditor : TemplateKindEditor
    {
        protected override string Kind => "firearm";

        protected override void Fields()
        {
            Template();
            Opt("mass", "mass", " kg");
            var hide = P("hideTemplate");
            EditorGUILayout.PropertyField(hide);
            if (hide.hasMultipleDifferentValues || hide.enumValueIndex == (int)FirearmHide.Listed)
                using (new EditorGUI.IndentLevelScope()) HideNames();
            Field("colliders");
            Opt("slideTravel", "firearm.slideTravel", " m");
            Opt("recoilFactor");
            Opt("inaccuracyMOA", "firearm.inaccuracyMOA", " MOA");
            var shot = P("shotSoundFrom");
            var guns = new List<PickRow>();
            foreach (var g in Ui.Try(() => ContentList.ItemsOfKind(ContentList.Firearm), null) ?? Array.Empty<string>())
                guns.Add(new PickRow(g, Ui.Try(() => ContentList.Label(ContentList.Items, g), null) ?? ""));
            PickField.Layout(shot, new GUIContent("Shot Sound From", shot.tooltip), guns, OptionalDrawer.TemplateWord, "Choose from the game's guns.",
                             "No game content list. Refresh it in the TubeKit window to choose from the game's guns.");
            Field("keepTags");
            RefList("calibers", DefinitionKind.Caliber);
            RefList("fits", DefinitionKind.MagazineFit);
            MuzzleMountsGui.Draw(serializedObject, (TubeKitFirearm)target, Sheet, Single);     // format 8 (MuzzleMountsGui.cs)
            ControlHandsGui.Draw(serializedObject, (TubeKitFirearm)target, Sheet, Single);     // format 8 (ControlHandsGui.cs)
            if (Single) Bindings((TubeKitFirearm)target);
            if (Single) TemplatePointList.Gui((TubeKitFirearm)target, Sheet);       // Template's Points and Parts (TemplatePointList.cs)
            if (Single) MagazinePreview.Gui((TubeKitFirearm)target);       // Preview Magazine (MagazinePreview.cs)
        }

        /// <summary>The gun's parts and points, each a line that selects its node.</summary>
        void Bindings(TubeKitFirearm gun)
        {
            EditorGUILayout.Space(6f);
            GUILayout.Label("Parts and Points", Ui.Header);
            int n = 0;
            foreach (var part in gun.GetComponentsInChildren<TubeKitPart>(true))
            {
                if (part.gameObject == gun.gameObject) continue;
                string what = part.role == PartRole.ObjectName ? "object " + (part.objectName ?? "").Trim() : SheetMath.RoleWords(part.role);
                if (Sheet != null)
                {
                    var o = SheetMath.Bound(Sheet, part.role, part.objectName);
                    what += o != null ? (part.role == PartRole.ObjectName ? "" : " (" + (o.Path.Length == 0 ? "the root" : o.Name) + ")") : ", not in the template";
                }
                Line(part.gameObject, part.gameObject.name + ": " + what);
                n++;
            }
            foreach (var point in gun.GetComponentsInChildren<TubeKitPoint>(true))
            {
                string key = SheetMath.PointKey(point.role, point.railName);
                if (key == null) continue;
                string what = point.role == PointRole.Rail ? "rail " + (point.railName ?? "").Trim() : ObjectNames.NicifyVariableName(point.role.ToString()).ToLowerInvariant() + " point";
                if (Sheet != null && Sheet.Point(key) == null) what += ", not in the template";
                Line(point.gameObject, point.gameObject.name + ": " + what);
                n++;
            }
            if (n == 0) PartGui.Help("Nodes without a TubeKit Part are fixed to the frame. Add a TubeKit Part to a node to draw it as a part of the template.");
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                var sheet = Sheet;
                if (GUILayout.Button(new GUIContent("Add Point", sheet != null ? "An empty child with a TubeKit Point, at the template's muzzle." : "An empty child with a TubeKit Point."),
                                     EditorStyles.miniButton, GUILayout.Width(90f)))
                {
                    var item = gun.GetComponent<TubeKitItem>();
                    Ui.Later(() =>
                    {
                        if (item == null) return;
                        var muzzle = sheet != null ? sheet.Point("muzzle") : null;
                        Parts.Change(item, "Add Point", it =>
                        {
                            var go = Parts.Child(it, "Muzzle", muzzle != null ? SheetMath.V(muzzle.Pos) : Vector3.zero);
                            if (muzzle != null) go.transform.localRotation = SheetMath.Q(muzzle.Rot);
                            Parts.Add<TubeKitPoint>(go).role = PointRole.Muzzle;
                            return go;
                        });
                    });
                }
            }
        }

        static void Line(GameObject go, string text)
        {
            if (GUILayout.Button(new GUIContent(text, "Select " + go.name), Ui.WrapLink))
                Ui.Later(() => Ui.Select(go));
        }
    }

    [CustomEditor(typeof(TubeKitPart))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitPartEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var role = serializedObject.FindProperty("role");
            var objectName = serializedObject.FindProperty("objectName");
            var part = (TubeKitPart)target;
            var root = Single ? Ui.ItemOf(part.gameObject) : null;
            var gun = root != null ? root.GetComponent<TubeKitFirearm>() : null;
            var sheet = gun != null ? TemplateSheets.Get(gun.template, "firearm") : null;

            EditorGUILayout.PropertyField(role, new GUIContent("Role", role.tooltip));
            bool byName = role.hasMultipleDifferentValues || role.intValue == (int)PartRole.ObjectName;
            if (byName)
                using (new EditorGUI.IndentLevelScope())
                    PickField.Layout(objectName, new GUIContent("Object Name", objectName.tooltip), TemplatePicks.Objects(sheet), null,
                                     "Choose one of the template's objects.", "No sheet of the template. Make Sheets on the gun reads it from your game.");
            // the slide, the bolt, and the barrel are placed by the action point and take no pivot
            var pivotProp = serializedObject.FindProperty("pivot");
            bool placed = !role.hasMultipleDifferentValues && TemplatePlaces.PlacedByAction((PartRole)role.intValue);
            if (pivotProp != null && !placed) EditorGUILayout.PropertyField(pivotProp, new GUIContent("Pivot", pivotProp.tooltip));
            var positions = role.hasMultipleDifferentValues || byName ? null : TubeKitPart.MotionPositions((PartRole)role.intValue);
            if (positions != null) MotionFields(positions);
            serializedObject.ApplyModifiedProperties();
            if (!Single) return;

            if (root == null) { PartGui.RootOrMessage(part); return; }
            if (root.gameObject == part.gameObject)
            {
                EditorGUILayout.HelpBox("The root is the template's root and is not drawn as a part. Put the part on a child node.", MessageType.Error);
                return;
            }
            if (gun == null)
            {
                EditorGUILayout.HelpBox("A part is only for a gun. Add a TubeKit Firearm to the item's root.", MessageType.Warning);
                return;
            }
            if (sheet == null) return;
            var o = SheetMath.Bound(sheet, part.role, part.objectName);
            if (part.role == PartRole.ObjectName)
            {
                string n = (part.objectName ?? "").Trim();
                if (n.Length == 0) return;
                if (o == null) EditorGUILayout.HelpBox("The template " + sheet.Id + " has no object " + n + ". Choose one of its objects.", MessageType.Warning);
                else PartGui.Help("At " + o.Path + (o.Drawn ? "" : ", not drawn") + ".");
            }
            else if (o == null)
                EditorGUILayout.HelpBox("The template " + sheet.Id + " has no " + SheetMath.RoleWords(part.role) + ", so this node is drawn on the frame. Choose a part it has, or Object Name.", MessageType.Warning);
            else PartGui.Help("Stands for " + (o.Path.Length == 0 ? "the template's root" : "the template's " + o.Name) + ".");
            PivotLine(part, gun, sheet, o);
            if (o != null && TubeKitPart.MotionPositions(part.role) != null)
            {
                string line = TemplateMotionLine(sheet, part.role);
                if (line != null) PartGui.Help(line);
            }
        }

        /// <summary>Own Motion, and under it Type, Axis, and one value for each of the role's positions.</summary>
        void MotionFields(string[] positions)
        {
            var own = serializedObject.FindProperty("ownMotion");
            if (own == null) return;
            EditorGUILayout.PropertyField(own, new GUIContent("Own Motion", own.tooltip));
            if (own.hasMultipleDifferentValues || !own.boolValue) return;
            using (new EditorGUI.IndentLevelScope())
            {
                var type = serializedObject.FindProperty("motionType");
                var axis = serializedObject.FindProperty("motionAxis");
                var at = serializedObject.FindProperty("motionAt");
                EditorGUILayout.PropertyField(type, new GUIContent("Type", type.tooltip));
                EditorGUILayout.PropertyField(axis, new GUIContent("Axis", axis.tooltip));
                if (at.arraySize < TubeKitPart.MotionSlots) at.arraySize = TubeKitPart.MotionSlots;
                string unit = !type.hasMultipleDifferentValues && type.enumValueIndex == (int)PartMotionType.Linear ? " (m)" : " (°)";
                for (int k = 0; k < positions.Length; k++)
                {
                    var v = at.GetArrayElementAtIndex(k);
                    EditorGUILayout.PropertyField(v, new GUIContent(ObjectNames.NicifyVariableName(positions[k]) + unit, at.tooltip));
                }
            }
        }

        /// <summary>
        /// How the template moves the role's object, from the sheet's first motion for it, in one line. Null when the
        /// sheet is older than motions or the motion is a scale.
        /// </summary>
        internal static string TemplateMotionLine(TemplateSheet sheet, PartRole role)
        {
            int k = (int)role;
            if (sheet?.Firearm == null || k < 0 || k >= TubeKit.Backend.PackageReader.PartRoles.Length) return null;
            var list = sheet.Firearm.MotionsOf(TubeKit.Backend.PackageReader.PartRoles[k]);
            if (list == null) return null;
            if (list.Count == 0) return "Template: the part does not move.";
            var m = list[0];
            if (m.End == null || m.End.Length != 3 || m.Type == "scale") return null;
            string span = m.Positions != null && m.Positions.Count >= 2 ? " from " + m.Positions[0] + " to " + m.Positions[m.Positions.Count - 1] : "";
            int axis = -1;
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(m.End[i]) > 1e-6f) { if (axis >= 0) { axis = -2; break; } axis = i; }
            bool turn = m.Type == "rotation";
            if (axis == -1) return "Template: the part does not move.";
            if (axis == -2) return "Template: " + (turn ? "turns about" : "moves along") + " more than one axis" + span + ".";
            string a = "XYZ".Substring(axis, 1);
            float v = m.End[axis];
            return turn
                ? "Template: turns " + v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "° about " + a + span + "."
                : "Template: moves " + (v * 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " mm along its parent's " + a + span + ".";
        }

        /// <summary>With Pivot off, how far the template's part, once the gun's points moved it, is from this node.</summary>
        static void PivotLine(TubeKitPart part, TubeKitFirearm gun, TemplateSheet sheet, TemplateSheetObject o)
        {
            if (o == null || o.Path.Length == 0 || part.pivot || TemplatePlaces.PlacedByAction(part.role)) return;
            var moved = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun), TemplatePlaces.Pivots(gun, sheet));
            if (!moved.Objects.TryGetValue(o.Path, out var at)) return;
            var here = gun.transform.InverseTransformPoint(part.transform.position);
            float d = (here - at.Pos).magnitude;
            if (d > 0.005f)
                EditorGUILayout.HelpBox("The template's pivot is " + SheetMath.Mm(d) + " mm from this node. Turn Pivot on, or move the node.", MessageType.Info);
        }

        bool Single => targets.Length == 1;
    }

    [CustomEditor(typeof(TubeKitPoint))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitPointEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var role = serializedObject.FindProperty("role");
            var railName = serializedObject.FindProperty("railName");
            var p = (TubeKitPoint)target;
            bool single = targets.Length == 1;
            var root = single ? Ui.ItemOf(p.gameObject) : null;
            var gun = root != null ? root.GetComponent<TubeKitFirearm>() : null;
            var sheet = gun != null ? TemplateSheets.Get(gun.template, "firearm") : null;

            var ownRail = serializedObject.FindProperty("ownRail");
            EditorGUILayout.PropertyField(role, new GUIContent("Role", role.tooltip));
            if (role.hasMultipleDifferentValues || role.intValue == (int)PointRole.Rail)
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUILayout.PropertyField(ownRail, new GUIContent("Own Rail", ownRail.tooltip));
                    if (!ownRail.hasMultipleDifferentValues && ownRail.boolValue)
                    {
                        // a rail of the gun's own: its name, its length, and its mount type
                        EditorGUILayout.PropertyField(railName, new GUIContent("Rail Name", railName.tooltip));
                        var len = serializedObject.FindProperty("railLength");
                        EditorGUILayout.PropertyField(len, new GUIContent("Rail Length", len.tooltip));
                        // format 6: the profile's own mount types first, as own:<ID> (MountTypes.cs)
                        PickField.Layout(serializedObject.FindProperty("mountType"), new GUIContent("Mount Type", serializedObject.FindProperty("mountType").tooltip),
                                         MountPicks.Rows(TemplatePicks.ProfileFor(p.gameObject)), "Picatinny rail", MountPicks.Tip, MountPicks.NoneTip);
                    }
                    else
                        PickField.Layout(railName, new GUIContent("Rail Name", railName.tooltip), TemplatePicks.Rails(sheet), null,
                                         "Choose one of the template's rails.", gun != null ? "No sheet of the template. Make Sheets on the gun reads it from your game." : "Rails are a gun's.");
                }
            if (!role.hasMultipleDifferentValues && role.intValue == (int)PointRole.ForeGrip)
                using (new EditorGUI.IndentLevelScope())
                {
                    var hold = serializedObject.FindProperty("hold");
                    EditorGUILayout.PropertyField(hold, new GUIContent("Hold", hold.tooltip));
                }
            serializedObject.ApplyModifiedProperties();
            if (!single) return;

            if (root == null) { PartGui.RootOrMessage(p); return; }
            if (p.role == PointRole.ForeGrip && p.hold > 1)
            {
                if (gun != null) PartGui.Help("An extra hold of the template's fore grip, here. The support hand takes the nearest hold.");
                if (gun != null) return;
            }
            if (p.role == PointRole.Well || p.role == PointRole.WellEntry)
            {
                var path = TubeKitGizmos.WellPath(root.gameObject);
                if (path.HasValue)
                    PartGui.Help("The well's path: " + SheetMath.Mm(path.Value.length) + " mm, " + path.Value.degrees.ToString("0.0", CultureInfo.InvariantCulture)
                                 + " degrees from the well's y axis. The Scene view draws it from the entry to the well.");
                else if (p.role == PointRole.WellEntry)
                    EditorGUILayout.HelpBox("A Well Entry needs a Well point on the gun: the path runs from here to it.", MessageType.Info);
                if (gun != null) MagazinePreview.Toggle();       // the magazine seated here while the point is dragged
                if (p.role == PointRole.WellEntry) { serializedObject.ApplyModifiedProperties(); return; }
            }
            string key = SheetMath.PointKey(p.role, p.railName);
            bool gunOnly = p.role == PointRole.Action || p.role == PointRole.MainGrip || p.role == PointRole.ForeGrip || p.role == PointRole.Stock || p.role == PointRole.Rail
                           || p.role == PointRole.Well || p.role == PointRole.WellEntry;
            if (gun == null)
            {
                if (gunOnly) EditorGUILayout.HelpBox("This is a gun's point. Add a TubeKit Firearm to the item's root, or change the role.", MessageType.Error);
                else PartGui.Help("Kept for later item kinds. TubeKit uses it for nothing yet.");
                return;
            }
            if (key == null) { PartGui.Help("Kept for later item kinds. TubeKit uses it for nothing yet."); return; }
            if (p.role == PointRole.Rail && p.ownRail)
            {
                PartGui.Help("A rail of the gun's own: " + SheetMath.Mm(p.railLength) + " mm along z, centered here, attachments on its +y side. The Scene view draws it.");
                return;
            }
            if (sheet == null) return;
            var tp = sheet.Point(key);
            if (tp == null)
            {
                if (p.role != PointRole.Rail || (p.railName ?? "").Trim().Length > 0)
                    EditorGUILayout.HelpBox("The template " + sheet.Id + " has no " + (p.role == PointRole.Rail ? "rail " + (p.railName ?? "").Trim() : ObjectNames.NicifyVariableName(p.role.ToString()).ToLowerInvariant() + " point")
                                            + ", so this point moves nothing." + (p.role == PointRole.Rail ? " Turn on Own Rail for a rail of the gun's own." : ""), MessageType.Warning);
                return;
            }
            if (p.role == PointRole.Rail && TemplatePicks.IsMuzzleMount(sheet, p.railName))
                EditorGUILayout.HelpBox((p.railName ?? "").Trim() + " is the template's muzzle mount, where muzzle devices thread on. A Muzzle point moves it with the "
                                        + "muzzle. Moved by this Rail point, it leaves the muzzle, so use a Muzzle point instead.", MessageType.Warning);
            var at = SheetMath.V(tp.Pos);
            var atRot = SheetMath.Q(tp.Rot);
            var here = root.transform.InverseTransformPoint(p.transform.position);
            var hereRot = Quaternion.Inverse(root.transform.rotation) * p.transform.rotation;
            PartGui.Help(TemplatePointList.PointLine(at, atRot, here, hereRot));
        }

        static string Vec(Vector3 v) =>
            v.x.ToString("0.###", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.###", CultureInfo.InvariantCulture) + ", " + v.z.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
