// The inspector of an item's root: its fields in groups, the content ID it will have, buttons that add parts, and the
// item's problems at the bottom.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitItem))]
    internal sealed class TubeKitItemEditor : UnityEditor.Editor
    {
        readonly ListFields lists = new ListFields();
        IssueList issues;
        bool stale = true, deep;
        string checkError;

        SerializedProperty id, displayName, kind, contentId, mass, overrideRecoilMass, recoilMass, drag, angularDrag,
            gravity, kinematic, grabbable, distanceGrab, distanceGrabWhileKinematic, twoHanded, hoverVolume, pullToPalm,
            defaultSurface, attachSound, detachSound, impactSound, attachment, vendo, hub;

        void OnEnable()
        {
            var so = serializedObject;
            id = so.FindProperty("id");
            displayName = so.FindProperty("displayName");
            kind = so.FindProperty("kind");
            contentId = so.FindProperty("contentId");
            mass = so.FindProperty("mass");
            overrideRecoilMass = so.FindProperty("overrideRecoilMass");
            recoilMass = so.FindProperty("recoilMass");
            drag = so.FindProperty("drag");
            angularDrag = so.FindProperty("angularDrag");
            gravity = so.FindProperty("gravity");
            kinematic = so.FindProperty("kinematic");
            grabbable = so.FindProperty("grabbable");
            distanceGrab = so.FindProperty("distanceGrab");
            distanceGrabWhileKinematic = so.FindProperty("distanceGrabWhileKinematic");
            twoHanded = so.FindProperty("twoHanded");
            hoverVolume = so.FindProperty("hoverVolume");
            pullToPalm = so.FindProperty("pullToPalm");
            defaultSurface = so.FindProperty("defaultSurface");
            attachSound = so.FindProperty("attachSound");
            detachSound = so.FindProperty("detachSound");
            impactSound = so.FindProperty("impactSound");
            attachment = so.FindProperty("attachment");
            vendo = so.FindProperty("vendo");
            hub = so.FindProperty("hub");
            ObjectChangeEvents.changesPublished += OnChanges;
            Undo.undoRedoPerformed += MarkStale;
            stale = true;
        }

        void OnDisable()
        {
            ObjectChangeEvents.changesPublished -= OnChanges;
            Undo.undoRedoPerformed -= MarkStale;
        }

        void OnChanges(ref ObjectChangeEventStream stream)
        {
            MarkStale();
        }

        void MarkStale()
        {
            stale = true;
            deep = false;
            Repaint();
        }

        TubeKitItem Item { get { return target as TubeKitItem; } }

        bool IsAttachment
        {
            get { return kind != null && !kind.hasMultipleDifferentValues && kind.enumValueIndex == (int)ItemKind.Attachment && Template == null; }
        }

        /// <summary>
        /// The kind's component when the item is a round, a magazine, or a gun (every target, for a multi-edit), else null.
        /// Such an item reads only its identity, the default surface, the impact sound, and the VendO from TubeKit Item.
        /// </summary>
        Component Template
        {
            get
            {
                Component first = null;
                foreach (var t in targets)
                {
                    var c = TemplateGhost.KindOf(t as TubeKitItem);
                    if (c == null) return null;
                    if (first == null) first = c;
                }
                return first;
            }
        }

        static bool Fold(string name, bool open = true)
        {
            string key = "TubeKit.Item.Fold." + name;
            bool was = SessionState.GetBool(key, open);
            bool now = EditorGUILayout.BeginFoldoutHeaderGroup(was, name);
            EditorGUILayout.EndFoldoutHeaderGroup();
            if (now != was) SessionState.SetBool(key, now);
            return now;
        }

        public override void OnInspectorGUI()
        {
            var item = Item;
            if (item == null) return;
            if (Event.current.type == EventType.Layout && stale) Recheck(false);

            serializedObject.Update();
            EditorGUI.BeginChangeCheck();

            var tpl = Template;
            if (Fold("Identity")) Identity(item);
            if (tpl != null)
            {
                if (Fold("Physics")) TemplatePhysics(tpl);
            }
            else
            {
                if (Fold("Physics")) Physics();
                if (Fold("Grab")) Grab();
            }
            if (Fold("Sounds")) Sounds();
            if (IsAttachment && Fold("Attachment")) Attachment();
            if (Fold("VendO")) Vendo();
            if (Fold("Hub and Facility")) Hub(tpl != null);

            if (EditorGUI.EndChangeCheck()) stale = true;
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(6f);
            Buttons(item);
            Problems();
        }

        // ------------------------------------------------------------------------------------------------ groups
        void Identity(TubeKitItem item)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(id, new GUIContent("ID", id.tooltip));
                if (!id.hasMultipleDifferentValues && string.IsNullOrEmpty(id.stringValue)
                    && GUILayout.Button(new GUIContent("Set from name", "The display name, or else the object's name, in letters, digits, and underscores."),
                                        EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                {
                    var from = string.IsNullOrEmpty(displayName.stringValue) ? item.gameObject.name : displayName.stringValue;
                    id.stringValue = Ui.IdFromName(from);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(displayName, new GUIContent("Display Name", displayName.tooltip));
                if (!displayName.hasMultipleDifferentValues && string.IsNullOrEmpty(displayName.stringValue)
                    && GUILayout.Button(new GUIContent("Set from name", "The object's name."), EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    displayName.stringValue = Ui.NameFromId(item.gameObject.name);
            }
            // a round, a magazine, or a gun is its kind whatever Kind says: Kind is drawn only to set an Attachment back
            if (Template == null || kind.hasMultipleDifferentValues || kind.enumValueIndex == (int)ItemKind.Attachment) EditorGUILayout.PropertyField(kind);
            EditorGUILayout.PropertyField(contentId, new GUIContent("Content ID", contentId.tooltip));
            if (!contentId.hasMultipleDifferentValues && string.IsNullOrEmpty(contentId.stringValue) && !id.hasMultipleDifferentValues)
            {
                // the module is the mod's that lists the item: another profile's would be a wrong ID
                var profile = Ui.ProfileOf(Ui.PrefabAssetOf(item.gameObject));
                string itemId = string.IsNullOrEmpty(id.stringValue) ? "<ID>" : id.stringValue;
                if (profile == null)
                    EditorGUILayout.LabelField(" ", "No profile lists the item, so its content ID is not known yet.", Ui.Mini);
                else
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.TextField(new GUIContent(" ", "The content ID the item will have."), "extref://" + Ui.ModuleOf(profile.guid) + "/Item/" + itemId);
            }
        }

        void Physics()
        {
            EditorGUILayout.PropertyField(mass, new GUIContent("Mass", mass.tooltip));
            if (IsAttachment)
            {
                EditorGUILayout.PropertyField(overrideRecoilMass, new GUIContent("Override Recoil Mass", overrideRecoilMass.tooltip));
                if (overrideRecoilMass.boolValue || overrideRecoilMass.hasMultipleDifferentValues)
                    using (new EditorGUI.IndentLevelScope())
                        EditorGUILayout.PropertyField(recoilMass, new GUIContent("Recoil Mass", "Kilograms."));
            }
            EditorGUILayout.PropertyField(drag);
            EditorGUILayout.PropertyField(angularDrag);
            EditorGUILayout.PropertyField(gravity);
            EditorGUILayout.PropertyField(kinematic);
            ContentIdField.Layout(defaultSurface, new GUIContent("Default Surface", defaultSurface.tooltip), IdKind.Surface);
        }

        /// <summary>A round's, a magazine's, a gun's, or a glove's physics: the template's, but for the mass on the kind's component.</summary>
        void TemplatePhysics(Component tpl)
        {
            string title = tpl is TubeKitRound ? "TubeKit Round" : tpl is TubeKitMagazine ? "TubeKit Magazine" : tpl is TubeKitGloves ? "TubeKit Gloves" : tpl is TubeKitMelee ? "TubeKit Melee" : tpl is TubeKitMuzzleDevice ? "TubeKit Muzzle Device" : "TubeKit Firearm";
            PartGui.Help("The mass is on " + title + ". Drag, gravity, and grabbing are the template's.");
            ContentIdField.Layout(defaultSurface, new GUIContent("Default Surface", defaultSurface.tooltip), IdKind.Surface);
        }

        void Grab()
        {
            EditorGUILayout.PropertyField(grabbable);
            if (!grabbable.boolValue && !grabbable.hasMultipleDifferentValues) return;
            EditorGUILayout.PropertyField(distanceGrab);
            if (distanceGrab.boolValue || distanceGrab.hasMultipleDifferentValues)
                using (new EditorGUI.IndentLevelScope())
                    EditorGUILayout.PropertyField(distanceGrabWhileKinematic, new GUIContent("Distance Grab While Kinematic", "A distance grab can take it while physics does not move it."));
            EditorGUILayout.PropertyField(twoHanded);
            EditorGUILayout.PropertyField(hoverVolume);
            EditorGUILayout.PropertyField(pullToPalm);
            EditorGUI.BeginChangeCheck();
            bool hand = EditorGUILayout.Toggle(new GUIContent("Show Hand Size", "A 9 cm sphere at each grab point in the Scene view."), TubeKitGizmos.HandSize);
            if (EditorGUI.EndChangeCheck())
            {
                TubeKitGizmos.HandSize = hand;
                SceneView.RepaintAll();
            }
        }

        void Sounds()
        {
            EditorGUILayout.PropertyField(impactSound, new GUIContent("Impact Sound"));
            if (!IsAttachment) return;
            EditorGUILayout.PropertyField(attachSound, new GUIContent("Attach Sound"));
            EditorGUILayout.PropertyField(detachSound, new GUIContent("Detach Sound"));
        }

        void Attachment()
        {
            if (attachment == null) return;
            EditorGUILayout.PropertyField(attachment.FindPropertyRelative("kind"));
            // format 6: the profile's own mount types are offered first, as own:<ID>
            var profile = TemplatePicks.ProfileFor(Item != null ? Item.gameObject : null);
            lists.RowList(attachment.FindPropertyRelative("mounts"), new GUIContent("Mounts", "The mount types it fits: content IDs, or own:<ID> for the profile's Mount Types. Empty means the Picatinny rail."),
                          () => MountPicks.Rows(profile), MountPicks.Tip, MountPicks.NoneTip);
            var auto = attachment.FindPropertyRelative("autoRailFootprint");
            EditorGUILayout.PropertyField(auto, new GUIContent("Auto Rail Footprint", auto.tooltip));
            if (!auto.boolValue || auto.hasMultipleDifferentValues)
                using (new EditorGUI.IndentLevelScope())
                {
                    var from = attachment.FindPropertyRelative("railFrom");
                    var to = attachment.FindPropertyRelative("railTo");
                    EditorGUILayout.PropertyField(from, new GUIContent("Rail From", from.tooltip));
                    EditorGUILayout.PropertyField(to, new GUIContent("Rail To", to.tooltip));
                    if (!from.hasMultipleDifferentValues && !to.hasMultipleDifferentValues && from.floatValue > to.floatValue)
                        EditorGUILayout.HelpBox("Rail From is past Rail To. Swap them.", MessageType.Warning);
                }
            EditorGUILayout.PropertyField(attachment.FindPropertyRelative("allowDirectGrab"));
            var sounds = attachment.FindPropertyRelative("railSoundsFrom");
            ContentIdField.Layout(sounds, new GUIContent("Rail Sounds From", sounds.tooltip), IdKind.GameItem);
        }

        void Vendo()
        {
            if (vendo == null) return;
            var listed = vendo.FindPropertyRelative("listed");
            EditorGUILayout.PropertyField(listed);
            if (!listed.boolValue && !listed.hasMultipleDifferentValues) return;
            var name = vendo.FindPropertyRelative("name");
            EditorGUILayout.PropertyField(name, new GUIContent("Name", name.tooltip));
            EditorGUILayout.PropertyField(vendo.FindPropertyRelative("type"));
            var folders = vendo.FindPropertyRelative("folders");
            lists.FolderList(folders, new GUIContent("Folders", folders.tooltip));
            if (!folders.hasMultipleDifferentValues)
            {
                var values = new List<string>();
                for (int i = 0; i < folders.arraySize; i++) values.Add(folders.GetArrayElementAtIndex(i).stringValue);
                // a glove with no folder is listed in the game's Gloves folder (the run time's default for the kind)
                bool glove = targets.Length == 1 && target is Component c && c.GetComponent<TubeKitGloves>() != null;
                EditorGUILayout.LabelField(ListFields.WhereListed(values, HubPlaces(), glove ? "the game's Gloves folder" : null), Ui.Mini);
            }
            var related = vendo.FindPropertyRelative("related");
            lists.IdList(related, new GUIContent("Related", related.tooltip), IdKind.GameItemFull);
            EditorGUILayout.PropertyField(vendo.FindPropertyRelative("description"));
            var icon = vendo.FindPropertyRelative("icon");
            EditorGUILayout.PropertyField(icon, new GUIContent("Icon", icon.tooltip));
        }

        /// <summary>The Hub's and the Facility's part of the VendO line, from the Hub and Facility group. Empty with mixed values.</summary>
        string HubPlaces()
        {
            if (hub == null) return "";
            var on = hub.FindPropertyRelative("inHubAndFacility");
            var byLevel = hub.FindPropertyRelative("unlockByLevel");
            var level = hub.FindPropertyRelative("unlockLevel");
            var chips = hub.FindPropertyRelative("chipLevels");
            if (on.hasMultipleDifferentValues || byLevel.hasMultipleDifferentValues || level.hasMultipleDifferentValues || chips.hasMultipleDifferentValues) return "";
            return ListFields.HubPlaces(on.boolValue, byLevel.boolValue, level.intValue, chips.intValue);
        }

        /// <summary>What a Hub price box left off shows: null for "template's" on a round, a magazine, or a gun, else 0.</summary>
        internal static string PriceOffWord(bool templateKind) => templateKind ? null : OptionalDrawer.ZeroWord;

        /// <summary>
        /// format 5: the price, the unlock level, and the chip, with the recycle line the game's rule gives. A round, a
        /// magazine, or a gun takes a price left off from its template. A prop or an attachment has none: a price left off is 0
        /// </summary>
        void Hub(bool templateKind)
        {
            if (hub == null) return;
            var on = hub.FindPropertyRelative("inHubAndFacility");
            EditorGUILayout.PropertyField(on, new GUIContent("In The Hub And Facility", on.tooltip));
            if (!on.boolValue && !on.hasMultipleDifferentValues) return;
            var meat = hub.FindPropertyRelative("meat");
            var mustard = hub.FindPropertyRelative("mustard");
            var metal = hub.FindPropertyRelative("metal");
            // a box left off says what it is: the template's price, or 0 on a prop or an attachment
            string offWord = PriceOffWord(templateKind);
            OptionalDrawer.Layout(meat, null, null, offWord);
            OptionalDrawer.Layout(mustard, null, null, offWord);
            OptionalDrawer.Layout(metal, null, null, offWord);
            bool own = true, any = false, mixed = false;
            var values = new int[3];
            int k = 0;
            foreach (var p in new[] { meat, mustard, metal })
            {
                var set = p.FindPropertyRelative("set");
                var value = p.FindPropertyRelative("value");
                mixed |= set.hasMultipleDifferentValues || value.hasMultipleDifferentValues;
                own &= set.boolValue;
                any |= set.boolValue;
                // a prop's or an attachment's price left off is 0
                values[k++] = set.boolValue ? Math.Max(0, value.intValue) : 0;
            }
            if (mixed) { }
            else if (!templateKind && !any)
                EditorGUILayout.LabelField("A prop or an attachment needs a price: turn on Meat, Mustard, or Metal. A price left off is 0", Ui.Mini);
            else if (templateKind && !own)
                EditorGUILayout.LabelField("Off: the template's price. It recycles by the game's rule on the price it has", Ui.Mini);
            else
                EditorGUILayout.LabelField(Backend.HubMath.RecycleLine(values[0], values[1], values[2]), Ui.Mini);
            var byLevel = hub.FindPropertyRelative("unlockByLevel");
            EditorGUILayout.PropertyField(byLevel, new GUIContent("Unlock By Level", byLevel.tooltip));
            if (byLevel.boolValue || byLevel.hasMultipleDifferentValues)
            {
                var level = hub.FindPropertyRelative("unlockLevel");
                EditorGUILayout.PropertyField(level, new GUIContent("Unlock Level", level.tooltip));
            }
            var chips = hub.FindPropertyRelative("chipLevels");
            EditorGUILayout.PropertyField(chips, new GUIContent("Chip Levels", chips.tooltip));
            if (chips.intValue != 0 || chips.hasMultipleDifferentValues)
            {
                var chance = hub.FindPropertyRelative("chipChance");
                EditorGUILayout.PropertyField(chance, new GUIContent("Chip Chance", chance.tooltip));
            }
        }

        // ------------------------------------------------------------------------------------------------ buttons
        void Buttons(TubeKitItem item)
        {
            bool att = IsAttachment;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Check", "The item's checks and the game's own checks of its package."), EditorStyles.miniButtonLeft))
                    Ui.Later(() => Recheck(true));
                if (GUILayout.Button("Take Picture", EditorStyles.miniButtonRight))
                    Ui.Later(() => PictureWindow.Open(item));
            }
            // a round, a magazine, or a gun keeps the template's grab points and has no toggles
            if (Template != null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (att)
                {
                    if (GUILayout.Button("Add Attach Point", EditorStyles.miniButtonLeft))
                        Ui.Later(() => Parts.Change(item, "Add Attach Point", Parts.AddAttachPoint));
                    if (GUILayout.Button("Add Mount Sensor", EditorStyles.miniButtonMid))
                        Ui.Later(() => Parts.Change(item, "Add Mount Sensor", it => Parts.AddMountSensor(it, new Vector3(0.02f, 0.008f, 0.05f))));
                }
                if (GUILayout.Button("Add Grab Point", att ? EditorStyles.miniButtonMid : EditorStyles.miniButtonLeft))
                    Ui.Later(() => Parts.Change(item, "Add Grab Point", it =>
                    {
                        var b = Parts.LocalBounds(it.gameObject);
                        bool a = it.kind == ItemKind.Attachment;
                        return Parts.AddGrabPoint(it, b.center, a ? Parts.RailDonor : "", "");
                    }));
                if (GUILayout.Button("Add Toggle", EditorStyles.miniButtonRight))
                    Ui.Later(() => Parts.Change(item, "Add Toggle", it => { Parts.AddToggle(it, "Light"); return null; }));
            }
            // format 6: working parts (PartEditorsAttach.cs). Sights come from the starters
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add Laser", EditorStyles.miniButtonLeft))
                    Ui.Later(() => Parts.Change(item, "Add Laser", AttachParts.AddLaser));
                if (GUILayout.Button("Add Mount", EditorStyles.miniButtonRight))
                    Ui.Later(() => Parts.Change(item, "Add Mount", AttachParts.AddMount));
            }
        }

        // ------------------------------------------------------------------------------------------------ problems
        void Recheck(bool full)
        {
            stale = false;
            deep = full;
            checkError = null;
            var item = Item;
            if (item == null) { issues = null; return; }
            try
            {
                if (full)
                {
                    var profile = Ui.ProfileOf(Ui.PrefabAssetOf(item.gameObject)) ?? Ui.OpenProfile;
                    var options = new ExportOptions
                    {
                        Source = profile != null ? profile.source ?? "" : "",
                        ConvertedItemsAreMine = profile != null && profile.convertedItemsAreMine,
                        Profile = profile,
                    };
                    var result = ItemExporter.Build(new[] { item.gameObject }, options);
                    issues = result != null ? result.Issues : new IssueList();
                }
                else issues = ItemExporter.Validate(item.gameObject) ?? new IssueList();
                // a scene copy with changes: the build reads the prefab
                var copy = SceneCopies.Of(item.gameObject);
                if (copy != null) (issues = issues ?? new IssueList()).Insert(0, copy);
            }
            catch (Exception e)
            {
                issues = new IssueList();
                checkError = "The check could not run: " + e.Message;
            }
            Repaint();
        }

        void Problems()
        {
            if (!string.IsNullOrEmpty(checkError))
            {
                EditorGUILayout.HelpBox(checkError, MessageType.Error);
                return;
            }
            if (issues == null || issues.Count == 0) return;
            EditorGUILayout.Space(4f);
            IssueView.Draw(issues, false, () => Recheck(deep));
        }
    }
}
