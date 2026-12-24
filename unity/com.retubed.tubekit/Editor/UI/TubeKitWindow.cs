// The TubeKit window: one profile, a short setup checklist, the profile's fields, its items with their state, their
// problems, one large Build button, and the tools' output. Steps run as jobs, so the editor never waits for a tool.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    internal sealed class TubeKitWindow : EditorWindow
    {
        enum BuildAction { Build = 0, Install = 1, Zip = 2 }

        static readonly GUIContent[] actionNames =
        {
            new GUIContent(StepTools.StepName(ModStep.Build)), new GUIContent(StepTools.StepName(ModStep.Install)), new GUIContent(StepTools.StepName(ModStep.Package)),
        };
        const int OutputCap = 120000;

        // kept across domain reloads
        [SerializeField] TubeKitModProfile profile;
        [SerializeField] string output = "";
        [SerializeField] Vector2 mainScroll, outScroll;
        [SerializeField] int selectedItem = -1;
        [SerializeField] string testLine = "";
        [SerializeField] bool fieldsOpen = true;
        [SerializeField] List<string> pictures = new List<string>();
        [SerializeField] string pictureSuite = "";

        // the pictures' thumbnails, loaded when first drawn
        Texture2D[] thumbs;

        // rebuilt after a reload
        SerializedObject profileSo;
        readonly ProfileGui profileGui = new ProfileGui();
        IssueList profileIssues = new IssueList();
        readonly Dictionary<GameObject, IssueList> validated = new Dictionary<GameObject, IssueList>();
        IssueList checkedIssues;            // the last Check or build: the deeper checks, until something changes
        IssueList sceneIssues = new IssueList();    // the items' scene copies with changes their prefabs do not have
        bool stale = true;
        double staleSince;
        Vector2 outSize;
        bool outSizeStale = true;

        // the setup checklist, read at most every two seconds
        double checklistAt = -10;
        string retubedFolder = "";
        bool retubedOk, toolsOk, contentOk;
        string toolsWhy = "";
        int contentCount;
        string contentBuild, retubedBuild;  // the game build the content list was made on, and the one RETUBED runs
        List<CopyRow> copyRows = new List<CopyRow>();   // the package's own rows (PackageCopy), only for what is wrong

        // the running job
        ModJob job;
        bool jobIsContent;
        DateTime jobStart;
        // Make Sheets: a tool run of its own, not a profile's step
        ToolJob sheetJob;
        bool sheetCancelled;

        // the last first-game conversion with rounds, magazines, or guns: its settings' name, kept across reloads
        [SerializeField] string conversionName = "";
        [SerializeField] bool convertAfterSheets;
        ConversionSettings conversion;
        ConversionReport conversionReport;
        DateTime conversionStamp, choicesStamp;
        Dictionary<string, string> choices = new Dictionary<string, string>();

        bool Busy { get { return job != null || sheetJob != null; } }

        // ------------------------------------------------------------------------------------------------ opening
        [MenuItem("TubeKit/TubeKit Window", false, 1)]
        static void Menu()
        {
            Open();
        }

        internal static TubeKitWindow Open()
        {
            var w = GetWindow<TubeKitWindow>();
            w.titleContent = new GUIContent("TubeKit");
            w.Show();
            return w;
        }

        internal static TubeKitWindow Open(TubeKitModProfile p)
        {
            var w = Open();
            if (p != null) w.SetProfile(p);
            return w;
        }

        void OnEnable()
        {
            titleContent = new GUIContent("TubeKit");
            minSize = new Vector2(420f, 480f);
            if (profile == null) profile = Ui.OpenProfile;
            EditorApplication.update += Tick;
            EditorApplication.projectChanged += MarkStale;
            Undo.undoRedoPerformed += MarkStale;
            ObjectChangeEvents.changesPublished += OnChanges;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            stale = true;
            staleSince = 0;
            outSizeStale = true;
        }

        void OnDisable()
        {
            FreeThumbs();
            EditorApplication.update -= Tick;
            EditorApplication.projectChanged -= MarkStale;
            Undo.undoRedoPerformed -= MarkStale;
            ObjectChangeEvents.changesPublished -= OnChanges;
            AssemblyReloadEvents.beforeAssemblyReload -= BeforeReload;
            var j = job;
            job = null;
            if (j != null) Ui.Try(() => { j.Cancel(); return true; }, false);
            var sj = sheetJob;
            sheetJob = null;
            if (sj != null) Ui.Try(() => { sj.Cancel(); return true; }, false);
        }

        void OnFocus()
        {
            checklistAt = -10;
            PackageCopy.Forget();
        }

        void OnChanges(ref ObjectChangeEventStream stream)
        {
            MarkStale();
        }

        double holdUntil;

        void MarkStale()
        {
            // problems shown from outside (an import, a check of the selection) stay through the refresh that follows them
            if (EditorApplication.timeSinceStartup < holdUntil) return;
            stale = true;
            staleSince = EditorApplication.timeSinceStartup;
        }

        void BeforeReload()
        {
            var sj = sheetJob;
            if (sj != null)
            {
                sheetJob = null;
                Ui.Try(() => { sj.Cancel(); return true; }, false);
                Append("Stopped: Unity reloaded its scripts.");
            }
            var j = job;
            if (j == null) return;
            job = null;
            Ui.Try(() => { j.Cancel(); return true; }, false);
            Append("Stopped: Unity reloaded its scripts.");
            if (!jobIsContent) Record(j.Step, "stopped");
        }

        internal void SetProfile(TubeKitModProfile p)
        {
            profile = p;
            Ui.OpenProfile = p;
            profileSo = null;
            selectedItem = -1;
            checkedIssues = null;
            testLine = "";
            MarkStale();
            staleSince = 0;
            Repaint();
        }

        // ------------------------------------------------------------------------------------------------ the update loop
        void Tick()
        {
            if (job != null) Poll();
            if (sheetJob != null) PollSheets();
            double now = EditorApplication.timeSinceStartup;
            if (now - checklistAt > 2.0) ReadChecklist();
            if (stale && now - staleSince > 0.4 && !Busy)
            {
                Recheck();
                Repaint();
            }
        }

        void ReadChecklist()
        {
            checklistAt = EditorApplication.timeSinceStartup;
            bool r0 = retubedOk, t0 = toolsOk, c0 = contentOk;
            retubedFolder = Ui.Try(() => TubeKitSettings.RetubedFolder, "") ?? "";
            retubedOk = retubedFolder.Length > 0 && Ui.Try(() => File.Exists(Path.Combine(retubedFolder, "RETUBED.exe")), false);
            string why = "";
            toolsOk = Ui.Try(() => TubeKitSettings.Ready(out why), false);
            toolsWhy = string.IsNullOrEmpty(why) ? "TubeKit's tools are not found." : why;
            contentCount = ContentIdField.Ids(IdKind.GameItem).Count;
            contentOk = Ui.Try(() => ContentList.Loaded, false) && contentCount > 0;
            contentBuild = Ui.Try(() => ContentList.GameBuild, null);
            retubedBuild = retubedOk ? Ui.Try(() => TubeKitSettings.GameBuild, null) : null;
            int k0 = copyRows.Count;
            copyRows = Ui.Try(() => PackageCopy.Rows(PackageCopy.State), new List<CopyRow>()) ?? new List<CopyRow>();
            if (r0 != retubedOk || t0 != toolsOk || c0 != contentOk || k0 != copyRows.Count) Repaint();
        }

        /// <summary>The fast checks: the profile's fields and each item. Outside the GUI pass.</summary>
        void Recheck()
        {
            stale = false;
            checkedIssues = null;
            validated.Clear();
            profileIssues = ProfileGui.Check(profile);
            sceneIssues = SceneCopies.Check(LiveItems());
            if (profile == null || profile.items == null) return;
            foreach (var go in profile.items)
            {
                if (go == null || validated.ContainsKey(go)) continue;
                IssueList list;
                try { list = ItemExporter.Validate(go) ?? new IssueList(); }
                catch (Exception e)
                {
                    list = new IssueList();
                    list.Error("The item's check could not run: " + e.Message, go, ItemId(go));
                }
                validated[go] = list;
            }
        }

        static string ItemId(GameObject go)
        {
            var it = go != null ? go.GetComponent<TubeKitItem>() : null;
            if (it != null) return it.id;
            // format 8: a skin's issues carry its ID
            var skin = go != null ? go.GetComponent<TubeKitSkin>() : null;
            return skin != null && !string.IsNullOrWhiteSpace(skin.id) ? skin.id.Trim() : skin != null ? go.name : null;
        }

        /// <summary>The problems of one item: from the last deep check when there is one, else from the fast check.</summary>
        IssueList IssuesOf(GameObject go)
        {
            if (go == null) return null;
            var list = new IssueList();
            if (checkedIssues != null)
            {
                string id = ItemId(go);
                foreach (var i in checkedIssues)
                    if (i != null && ((!string.IsNullOrEmpty(id) && i.ItemId == id) || BelongsTo(i.Context, go))) list.Add(i);
            }
            else if (validated.TryGetValue(go, out var v)) list.AddRange(v);
            foreach (var i in sceneIssues)
                if (i != null && Ui.PrefabAssetOf(i.Context as GameObject) == go && !list.Contains(i)) list.Add(i);
            return list;
        }

        static bool BelongsTo(Object context, GameObject prefab)
        {
            if (context == null || prefab == null) return false;
            var go = context as GameObject ?? (context is Component c ? c.gameObject : null);
            return go != null && go.transform.root.gameObject == prefab;
        }

        /// <summary>Every problem that is not about one of the profile's fields.</summary>
        List<Issue> AllProblems()
        {
            var list = new List<Issue>();
            if (profile == null) return list;
            if (checkedIssues != null)
            {
                foreach (var i in checkedIssues)
                    if (i != null && !(string.IsNullOrEmpty(i.ItemId) && i.Context == profile)) list.Add(i);
            }
            else if (profile.items != null)
                foreach (var go in profile.items)
                    if (go != null && validated.TryGetValue(go, out var v)) list.AddRange(v);
            foreach (var i in sceneIssues)
                if (i != null && !list.Contains(i)) list.Add(i);
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the GUI
        void OnGUI()
        {
            if (profile != null && (profileSo == null || profileSo.targetObject != profile)) profileSo = new SerializedObject(profile);
            if (profile == null) profileSo = null;

            // The upper part is as tall as what it holds, and the output takes the rest. It gives way only as far as the
            // build rows, the test's pictures, and a few lines of output need, and never below 30 % of the window.
            float reserve = 150f + (profile != null ? 84f : 0f);
            if (profile != null && pictures != null && pictures.Count > 0)
            {
                int perRow = Mathf.Max(1, Mathf.FloorToInt((position.width - 12f + ThumbGap) / (ThumbWidth + ThumbGap)));
                int rows = (pictures.Count + perRow - 1) / perRow;
                reserve += rows * (ThumbWidth * 9f / 16f + ThumbLabel + ThumbGap);
            }
            float room = Mathf.Max(position.height * 0.3f, position.height - reserve);
            float upper = Mathf.Min(upperHeight > 0f ? upperHeight : room, room);
            using (var sv = new EditorGUILayout.ScrollViewScope(mainScroll, GUILayout.Height(upper)))
            {
                mainScroll = sv.scrollPosition;
                EditorGUILayout.BeginVertical();
                ProfileRow();
                EditorGUILayout.Space(4f);
                Checklist();
                if (LoadConversion())
                {
                    EditorGUILayout.Space(6f);
                    Conversion();
                }
                if (profile != null)
                {
                    EditorGUILayout.Space(6f);
                    Fields();
                    EditorGUILayout.Space(6f);
                    Items();
                    EditorGUILayout.Space(6f);
                    Problems();
                }
                EditorGUILayout.EndVertical();
                if (Event.current.type == EventType.Repaint)
                {
                    float h = GUILayoutUtility.GetLastRect().height + 6f;
                    if (Mathf.Abs(h - upperHeight) > 1f)
                    {
                        upperHeight = h;
                        Repaint();
                    }
                }
            }
            EditorGUILayout.Space(4f);
            if (profile != null) BuildRow();
            OutputArea();
        }

        float upperHeight;
        bool scrollToEnd = true;

        void ProfileRow()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                var p = (TubeKitModProfile)EditorGUILayout.ObjectField(GUIContent.none, profile, typeof(TubeKitModProfile), false);
                if (EditorGUI.EndChangeCheck()) Ui.Later(() => SetProfile(p), this);

                var all = Ui.Profiles;
                if (all.Count > 0)
                {
                    var names = new GUIContent[all.Count];
                    int at = -1;
                    for (int i = 0; i < all.Count; i++)
                    {
                        names[i] = new GUIContent(AssetDatabase.GetAssetPath(all[i]).Replace('/', '∕'));
                        if (all[i] == profile) at = i;
                    }
                    EditorGUI.BeginChangeCheck();
                    int chosen = EditorGUILayout.Popup(at, names, GUILayout.Width(22f));
                    if (EditorGUI.EndChangeCheck() && chosen >= 0 && chosen < all.Count)
                    {
                        var pick = all[chosen];
                        Ui.Later(() => SetProfile(pick), this);
                    }
                }
                if (GUILayout.Button("New", EditorStyles.miniButton, GUILayout.Width(44f)))
                    Ui.Later(NewProfile, this);
            }
        }

        void NewProfile()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Mod Profile", "Mod Profile", "asset", "Choose where the profile goes.");
            if (string.IsNullOrEmpty(path)) return;
            var p = CreateInstance<TubeKitModProfile>();
            AssetDatabase.CreateAsset(p, path);
            AssetDatabase.SaveAssets();
            SetProfile(p);
        }

        // ------------------------------------------------------------------------------------------------ checklist
        /// <summary>The Unity version TubeKit for Unity is made and tested with: the one the game is made with.</summary>
        internal const string UnityVersion = "6000.3.3f1";

        /// <summary>The checklist's line in an editor of another version, or null in the right one.</summary>
        internal static string UnityLine(string running) =>
            running == UnityVersion ? null : "This is Unity " + running + ". TubeKit is made for Unity " + UnityVersion + ".";

        void Checklist()
        {
            // A newer editor converts the project when it opens it (Unity Hub offers 6000.3.31f1 before 6000.3.3f1)
            string unity = UnityLine(Application.unityVersion);
            if (unity != null) Row(Mark.Warning, unity, null, null);
            foreach (var c in copyRows) Row(c.Mark, c.Text, c.Button ? PackageCopy.ButtonLabel : null, UseRetubedCopy);
            if (retubedOk)
                Row(Mark.Ok, "RETUBED at " + retubedFolder, "Change...", ChooseRetubed);
            else
                Row(Mark.Error,
                    retubedFolder.Length == 0 ? "Choose the RETUBED folder, the one with RETUBED.exe." : "RETUBED.exe is not in " + retubedFolder + ". Choose the RETUBED folder.",
                    retubedFolder.Length == 0 ? "Choose..." : "Change...", ChooseRetubed);
            if (retubedOk)
                if (!toolsOk) Row(Mark.Error, toolsWhy, null, null);
            if (contentOk)
            {
                // the listing's own stamp against the game build the RETUBED folder runs now
                string line = ContentList.ChecklistLine(contentCount, contentBuild, retubedBuild, out bool old);
                Row(old ? Mark.Warning : Mark.Ok, line, toolsOk ? "Refresh" : null, AskRefreshContent);
            }
            else
                Row(Mark.Warning, "No game content list. ID fields have no search lists.", toolsOk ? "Refresh" : null, AskRefreshContent);
        }

        void Row(Mark mark, string text, string button, Action action)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Ui.MarkBox(mark);
                GUILayout.Label(text, Ui.Wrap);
                if (button != null)
                    using (new EditorGUI.DisabledScope(Busy))
                        if (GUILayout.Button(button, EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                            Ui.Later(action, this);
            }
            var r = GUILayoutUtility.GetLastRect();
            var e = Event.current;
            if (e.type == EventType.ContextClick && r.Contains(e.mousePosition))
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Choose RETUBED Folder..."), false, () => Ui.Later(ChooseRetubed, this));
                if (toolsOk && !Busy) menu.AddItem(new GUIContent("Refresh Game Content List"), false, () => Ui.Later(AskRefreshContent, this));
                menu.ShowAsContext();
                e.Use();
            }
        }

        void UseRetubedCopy()
        {
            string why = Ui.Try(() => PackageCopy.UseRetubedCopy(true, out _), "Use RETUBED's Copy stopped with an error.");
            if (!string.IsNullOrEmpty(why)) Append(why);
            checklistAt = -10;
        }

        void ChooseRetubed()
        {
            var start = string.IsNullOrEmpty(retubedFolder) ? "" : retubedFolder;
            var f = EditorUtility.OpenFolderPanel("RETUBED Folder", start, "");
            if (string.IsNullOrEmpty(f)) return;
            if (!File.Exists(Path.Combine(f, "RETUBED.exe")))
            {
                EditorUtility.DisplayDialog("RETUBED Folder", "RETUBED.exe is not in " + f + ". Choose the folder that holds it.", "OK");
                return;
            }
            try { TubeKitSettings.RetubedFolder = f; }
            catch (Exception e) { Append("The RETUBED folder could not be kept: " + e.Message); }
            checklistAt = -10;
            ReadChecklist();
        }

        // ------------------------------------------------------------------------------------------------ fields
        void Fields()
        {
            fieldsOpen = EditorGUILayout.Foldout(fieldsOpen, "Mod", true);
            if (!fieldsOpen || profileSo == null) return;
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 200f;   // the longest label, Converted Items Are Mine, with the indent
            try
            {
                using (new EditorGUI.IndentLevelScope())
                using (new EditorGUI.DisabledScope(Busy))
                    if (profileGui.Fields(profileSo, profileIssues, false)) MarkStale();
            }
            finally { EditorGUIUtility.labelWidth = labelWidth; }
        }

        // ------------------------------------------------------------------------------------------------ items
        void Items()
        {
            GUILayout.Label("Items", Ui.Header);
            var box = EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            try
            {
                var items = profile.items;
                if (items == null || items.Count == 0)
                    GUILayout.Label("Drop item prefabs here.", Ui.Wrap);
                else
                    for (int i = 0; i < items.Count; i++) ItemRow(i, items[i]);
            }
            finally { EditorGUILayout.EndVertical(); }
            Drop(box);
        }

        void ItemRow(int index, GameObject go)
        {
            var item = go != null ? go.GetComponent<TubeKitItem>() : null;
            var skin = go != null && item == null ? go.GetComponent<TubeKitSkin>() : null;
            Mark mark;
            string text;
            if (go == null) { mark = Mark.Error; text = "Missing prefab. Remove it or put the prefab back."; }
            else if (skin != null)
            {
                mark = Ui.MarkOf(IssuesOf(go));
                string id = string.IsNullOrWhiteSpace(skin.id) ? "(no ID)" : skin.id.Trim();
                text = id + "   " + (string.IsNullOrWhiteSpace(skin.skinName) ? go.name : skin.skinName.Trim()) + " (skin)";
            }
            else if (item == null) { mark = Mark.Error; text = go.name + " has no TubeKit Item on its root."; }
            else
            {
                mark = Ui.MarkOf(IssuesOf(go));
                string id = string.IsNullOrEmpty(item.id) ? "(no ID)" : item.id;
                string name = string.IsNullOrEmpty(item.displayName) ? go.name : item.displayName;
                text = id + "   " + name;
            }
            bool selected = index == selectedItem;
            using (new EditorGUILayout.HorizontalScope())
            {
                Ui.MarkBox(mark);
                var style = selected ? EditorStyles.boldLabel : EditorStyles.label;
                if (GUILayout.Button(new GUIContent(text, go != null ? "Select " + go.name : null), style, GUILayout.ExpandWidth(true)))
                {
                    int i = index;
                    Ui.Later(() =>
                    {
                        selectedItem = selectedItem == i ? -1 : i;
                        if (go != null && selectedItem == i) Ui.Select(go);
                    }, this);
                }
                var minus = Ui.Icon("Toolbar Minus");
                var content = minus != null ? new GUIContent(minus, "Remove from the mod") : new GUIContent("Remove", "Remove from the mod");
                using (new EditorGUI.DisabledScope(Busy))
                    if (GUILayout.Button(content, EditorStyles.iconButton, GUILayout.Width(20f)))
                    {
                        int i = index;
                        Ui.Later(() => RemoveItem(i), this);
                    }
            }
        }

        void RemoveItem(int index)
        {
            if (profile == null || profile.items == null || index < 0 || index >= profile.items.Count) return;
            Undo.RecordObject(profile, "Remove Item");
            profile.items.RemoveAt(index);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            if (selectedItem == index) selectedItem = -1;
            else if (selectedItem > index) selectedItem--;
            MarkStale();
            staleSince = 0;
        }

        void Drop(Rect area)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !area.Contains(e.mousePosition) || Busy) return;
            var found = new List<GameObject>();
            foreach (var o in DragAndDrop.objectReferences)
            {
                var go = o as GameObject;
                if (go == null) continue;
                var asset = Ui.PrefabAssetOf(go);
                if (asset != null && (asset.GetComponent<TubeKitItem>() != null || asset.GetComponent<TubeKitSkin>() != null) && !found.Contains(asset)) found.Add(asset);
            }
            DragAndDrop.visualMode = found.Count > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (e.type == EventType.DragPerform && found.Count > 0)
            {
                DragAndDrop.AcceptDrag();
                Ui.Later(() => AddItems(found), this);
            }
            e.Use();
        }

        internal void AddItems(IEnumerable<GameObject> prefabs)
        {
            if (profile == null) return;
            Undo.RecordObject(profile, "Add Items");
            if (profile.items == null) profile.items = new List<GameObject>();
            foreach (var p in prefabs) if (p != null && !profile.items.Contains(p)) profile.items.Add(p);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            MarkStale();
            staleSince = 0;
        }

        // ------------------------------------------------------------------------------------------------ problems
        void Problems()
        {
            GameObject sel = profile.items != null && selectedItem >= 0 && selectedItem < profile.items.Count ? profile.items[selectedItem] : null;
            List<Issue> list = sel != null ? IssuesOf(sel) : AllProblems();
            if (list == null || list.Count == 0) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                bool serious = false;
                foreach (var i in list) if (i != null && i.Level != IssueLevel.Info) { serious = true; break; }
                string title = serious ? "Problems" : "Notes";
                if (sel != null)
                {
                    var it = sel.GetComponent<TubeKitItem>();
                    title = (serious ? "Problems of " : "Notes on ") + (it != null && !string.IsNullOrEmpty(it.id) ? it.id : sel.name);
                }
                GUILayout.Label(title, Ui.Header);
                GUILayout.FlexibleSpace();
                if (sel != null && GUILayout.Button("Show All", EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    Ui.Later(() => selectedItem = -1, this);
            }
            using (new EditorGUI.DisabledScope(Busy))
                IssueView.Draw(list, sel == null, () => { MarkStale(); staleSince = 0; }, this);
        }

        // ------------------------------------------------------------------------------------------------ build
        BuildAction Action
        {
            get { return (BuildAction)Mathf.Clamp(EditorPrefs.GetInt("TubeKit.BuildAction", 0), 0, 2); }
            set { EditorPrefs.SetInt("TubeKit.BuildAction", (int)value); }
        }

        static ModStep StepOf(BuildAction a)
        {
            return a == BuildAction.Install ? ModStep.Install : a == BuildAction.Zip ? ModStep.Package : ModStep.Build;
        }

        void BuildRow()
        {
            string toolsTip = toolsOk ? null : toolsWhy;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(Busy || !toolsOk))
                {
                    var a = Action;
                    if (GUILayout.Button(new GUIContent(actionNames[(int)a].text, toolsTip), Ui.BigButton, GUILayout.ExpandWidth(true)))
                        Ui.Later(() => RunStep(StepOf(a)), this);
                    var arrow = GUILayoutUtility.GetRect(22f, Ui.BigButton.fixedHeight, GUILayout.Width(22f), GUILayout.Height(Ui.BigButton.fixedHeight));
                    if (EditorGUI.DropdownButton(arrow, new GUIContent("", "Choose what the button does"), FocusType.Passive, EditorStyles.miniPullDown))
                    {
                        var menu = new GenericMenu();
                        for (int i = 0; i < actionNames.Length; i++)
                        {
                            var choice = (BuildAction)i;
                            menu.AddItem(actionNames[i], choice == a, () => { Action = choice; Repaint(); });
                        }
                        menu.DropDown(arrow);
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(Busy))
                    if (GUILayout.Button("Check"))
                        Ui.Later(DeepCheck, this);
                using (new EditorGUI.DisabledScope(Busy || !toolsOk))
                    if (GUILayout.Button(new GUIContent("Test in Game", toolsTip ?? "Runs the mod's self-test in the game on the desktop, without sound.")))
                        Ui.Later(() => RunStep(ModStep.Test), this);
                if (!Busy && SheetRun.Ids(profile).Count > 0)
                    using (new EditorGUI.DisabledScope(!toolsOk))
                        if (GUILayout.Button(new GUIContent(SheetRun.Label, toolsTip ?? SheetRun.Tip)))
                            Ui.Later(() => MakeSheets(SheetRun.Ids(profile)), this);
                if (Busy && GUILayout.Button("Cancel", GUILayout.Width(80f)))
                    Ui.Later(CancelJob, this);
            }
            var last = LastLine();
            if (!string.IsNullOrEmpty(last)) GUILayout.Label(last, Ui.Mini);
            if (!string.IsNullOrEmpty(testLine)) GUILayout.Label(testLine, Ui.Mini);
            Pictures();
            if (Busy) GUILayout.Label(RunningLine(), Ui.Mini);
        }

        string RunningLine()
        {
            int s = (int)(DateTime.Now - jobStart).TotalSeconds;
            if (jobIsContent && sheetJob == null) return ContentRefresh.Running(s);
            string what = sheetJob != null ? "Making sheets" : StepTools.StepName(job != null ? job.Step : ModStep.Build);
            return what + ", " + s + " s";
        }

        /// <summary>The profile's checks and the game's own checks of the whole package, without writing anything.</summary>
        void DeepCheck()
        {
            if (profile == null) return;
            var all = new IssueList();
            all.AddRange(ProfileGui.Check(profile));
            try
            {
                EditorUtility.DisplayProgressBar("TubeKit", "Checking the items", 0.5f);
                var result = ItemExporter.Build(LiveItems(), Options());
                if (result != null && result.Issues != null) all.AddRange(result.Issues);
            }
            catch (Exception e) { all.Error("The items' check could not run: " + e.Message, profile); }
            finally { EditorUtility.ClearProgressBar(); }
            sceneIssues = SceneCopies.Check(LiveItems());
            all.AddRange(sceneIssues);
            profileIssues = ProfileGui.Check(profile);
            checkedIssues = all;
            stale = false;
            Append(CountLine("Check", all));
        }

        List<GameObject> LiveItems()
        {
            var list = new List<GameObject>();
            if (profile != null && profile.items != null)
                foreach (var go in profile.items) if (go != null) list.Add(go);
            return list;
        }

        ExportOptions Options()
        {
            return new ExportOptions { Source = profile.source ?? "", ConvertedItemsAreMine = profile.convertedItemsAreMine, Profile = profile, Levels = profile.levels };
        }

        static string CountLine(string what, IssueList issues)
        {
            int e = issues.CountOf(IssueLevel.Error), w = issues.CountOf(IssueLevel.Warning);
            if (e == 0 && w == 0) return what + ": no errors or warnings.";
            var parts = new List<string>();
            if (e > 0) parts.Add(Ui.Plural(e, "error", "errors"));
            if (w > 0) parts.Add(Ui.Plural(w, "warning", "warnings"));
            return what + ": " + ListFields.Join(parts) + ".";
        }

        void RunStep(ModStep step)
        {
            if (Busy || profile == null) return;
            AssetDatabase.SaveAssets();
            string name = StepTools.StepName(step);

            // the fast checks first: errors stop the step, warnings ask once
            var pre = new IssueList();
            pre.AddRange(ProfileGui.Check(profile));
            foreach (var go in LiveItems())
            {
                try { pre.AddRange(ItemExporter.Validate(go) ?? new IssueList()); }
                catch (Exception e) { pre.Error("The item's check could not run: " + e.Message, go, ItemId(go)); }
            }
            sceneIssues = SceneCopies.Check(LiveItems());
            pre.AddRange(sceneIssues);
            checkedIssues = pre;
            profileIssues = ProfileGui.Check(profile);
            stale = false;
            int errors = pre.CountOf(IssueLevel.Error), warnings = pre.CountOf(IssueLevel.Warning);
            if (errors > 0)
            {
                Append(name + " stopped: " + Ui.Plural(errors, "error", "errors") + ". Fix them and try again.");
                Record(step, "stopped by " + Ui.Plural(errors, "error", "errors"), 0);
                return;
            }
            if (warnings > 0 && !EditorUtility.DisplayDialog(name, Ui.Plural(warnings, "warning", "warnings") + ".", "Continue", "Cancel"))
                return;

            // Begin exports on this thread, then starts the tool and returns
            jobStart = DateTime.Now;
            jobIsContent = false;
            if (step == ModStep.Test) testLine = "";
            FreeThumbs();
            pictures.Clear();
            Append("");
            ModJob started;
            try
            {
                EditorUtility.DisplayProgressBar("TubeKit", "Exporting the items", 0.3f);
                started = ModBuild.Begin(profile, step);
            }
            catch (Exception e)
            {
                Append(name + " could not start: " + e.Message);
                Record(step, "failed at Export", 0);
                return;
            }
            finally { EditorUtility.ClearProgressBar(); }
            job = started;
            Repaint();
        }

        /// <summary>
        /// Make Sheets: `tubekit.py templates` for these templates, into the project's sheet folder. Asks first, as the
        /// game starts on the desktop.
        /// </summary>
        internal void MakeSheets(IList<string> ids)
        {
            if (Busy) return;
            if (ids == null || ids.Count == 0)
            {
                Append("No item of the mod names a template. Set the template of a round, a magazine, or a gun first.");
                return;
            }
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog(SheetRun.Label,
                    "The game starts on the desktop for a minute or two to read " + ListFields.Join(new List<string>(ids)) + ". The sheets describe your own game and stay in this project's UserSettings folder.",
                    SheetRun.Label, "Cancel"))
                return;
            var args = SheetRun.Arguments(ids);
            try { Directory.CreateDirectory(TemplateSheets.Folder); }
            catch (Exception e)
            {
                Append("The sheet folder cannot be made: " + e.Message);
                return;
            }
            jobStart = DateTime.Now;
            Append("");
            Append("> tubekit.py templates --ids " + string.Join(",", ids));
            sheetCancelled = false;
            sheetJob = ToolRunner.Start(args, TubeKitSettings.ProjectFolder, SheetRun.Timeout);
            Repaint();
        }

        void PollSheets()
        {
            var sj = sheetJob;
            var lines = Ui.Try(() => sj.TakeLines(), null);
            if (lines != null && lines.Count > 0)
            {
                foreach (var l in lines) Append(l);
                Repaint();
            }
            if (!sj.Done) return;
            sheetJob = null;
            foreach (var l in Ui.Try(() => sj.TakeLines(), null) ?? new List<string>()) Append(l);
            var r = sj.Result;
            if (r != null && !r.Ok && !sheetCancelled)
                Append(r.StartError ?? (r.TimedOut ? "The game took too long and was stopped." : "TubeKit's templates stopped with exit code " + r.ExitCode + ". The output above says why."));
            TemplateSheets.Changed();
            ItemSheets.Changed();
            scrollToEnd = true;
            MarkStale();
            staleSince = 0;
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            Repaint();
            // sheets made for a conversion: the models line up with them only when the mod is converted again
            if (convertAfterSheets && !sheetCancelled && LoadConversion() && MissingSheets().Count < SheetIds().Count)
            {
                convertAfterSheets = false;
                if (Application.isBatchMode || EditorUtility.DisplayDialog("Convert Again",
                        "The sheets are made. Convert " + conversion.Name + " again, so its models line up with their templates?", "Convert Again", "Later"))
                    Ui.Later(ConvertAgain, this);
            }
            convertAfterSheets = false;
        }

        // ------------------------------------------------------------------------------------------------ conversion
        /// <summary>Shows a conversion's rows: rounds, magazines, and guns with their templates, after an import.</summary>
        internal void ShowConversion(string name)
        {
            conversionName = name ?? "";
            conversion = null;
            conversionReport = null;
            Repaint();
        }

        /// <summary>The conversion's settings and report, read again when the report changed. False when none is shown.</summary>
        bool LoadConversion()
        {
            if (string.IsNullOrEmpty(conversionName)) return false;
            if (conversion == null)
            {
                conversion = ConversionSettings.Load(ConversionSettings.FileOf(conversionName));
                conversionReport = null;
                if (conversion == null) { conversionName = ""; return false; }
            }
            var stamp = Ui.Try(() => File.Exists(conversion.ReportFile) ? File.GetLastWriteTimeUtc(conversion.ReportFile) : DateTime.MinValue, DateTime.MinValue);
            if (conversionReport == null || stamp != conversionStamp)
            {
                conversionStamp = stamp;
                conversionReport = ConversionReport.Read(conversion.ReportFile);
                choicesStamp = DateTime.MinValue.AddDays(1);
            }
            var cs = Ui.Try(() => File.Exists(conversion.ChoicesFile) ? File.GetLastWriteTimeUtc(conversion.ChoicesFile) : DateTime.MinValue, DateTime.MinValue);
            if (cs != choicesStamp)
            {
                choicesStamp = cs;
                choices = ConversionReport.Choices(conversion.ChoicesFile);
            }
            return true;
        }

        /// <summary>The templates of the conversion's items and those whose sheets the converter wanted, each once.</summary>
        List<string> SheetIds()
        {
            var ids = new List<string>();
            if (conversionReport == null) return ids;
            foreach (var it in conversionReport.Items)
            {
                string id = TemplateSheets.IdOf(Chosen(it));
                if (id.Length > 0 && !ids.Contains(id)) ids.Add(id);
            }
            foreach (var w in conversionReport.SheetsWanted)
            {
                string id = TemplateSheets.IdOf(w);
                if (id.Length > 0 && !ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        List<string> MissingSheets()
        {
            var missing = new List<string>();
            foreach (var id in SheetIds()) if (TemplateSheets.Get(id, null) == null) missing.Add(id);
            return missing;
        }

        void Conversion()
        {
            var c = conversion;
            var rep = conversionReport;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(new GUIContent("Converted: " + c.Name, c.AssetFolder), Ui.Header);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Hide", "Hides the rows. The next import of a first-game mod shows its own."), EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                    Ui.Later(() => ShowConversion(""), this);
            }
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (rep.Error != null) GUILayout.Label(rep.Error, Ui.Wrap);
                foreach (var it in rep.Items) ConvertedRow(c, it);
                foreach (var kv in rep.NotConverted)
                    GUILayout.Label("Not converted: " + kv.Key + ". " + kv.Value, Ui.Mini);

                var missing = MissingSheets();
                if (missing.Count > 0)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Ui.MarkBox(Mark.Info);
                        GUILayout.Label("No sheet of " + ListFields.Join(missing) + ". With the sheets, the converter lines the models up with their templates.", Ui.Wrap);
                        using (new EditorGUI.DisabledScope(Busy || !toolsOk))
                            if (GUILayout.Button(new GUIContent(SheetRun.Label, toolsOk ? SheetRun.Tip : toolsWhy), EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                                Ui.Later(() =>
                                {
                                    convertAfterSheets = true;
                                    MakeSheets(missing);
                                    if (sheetJob == null) convertAfterSheets = false;
                                }, this);
                    }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (File.Exists(c.HandworkFile) && GUILayout.Button(new GUIContent("Hand Work", "The converter's notes on each item: what is bound, what was dropped, and what to check in the game."), EditorStyles.miniButtonLeft, GUILayout.ExpandWidth(false)))
                    {
                        string file = c.HandworkFile;
                        Ui.Later(() => EditorUtility.OpenWithDefaultApp(file), this);
                    }
                    using (new EditorGUI.DisabledScope(Busy || !toolsOk))
                        if (GUILayout.Button(new GUIContent("Convert Again", toolsOk ? "Converts the mod again with the templates above and the project's sheets. The items are replaced in place." : toolsWhy),
                                             File.Exists(c.HandworkFile) ? EditorStyles.miniButtonRight : EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                            Ui.Later(ConvertAgain, this);
                }
            }
        }

        void ConvertedRow(ConversionSettings c, ConvertedItem it)
        {
            string chosen = Chosen(it);
            bool changed = chosen != it.Template;
            var tip = new StringBuilder(it.Why.Length > 0 ? "Template: " + it.Why : "");
            if (!string.IsNullOrEmpty(it.Placed)) tip.Append(tip.Length > 0 ? "\n" : "").Append(it.Placed);
            foreach (var l in it.Lines) tip.Append(tip.Length > 0 ? "\n" : "").Append(l);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent(it.Id, tip.ToString()), Ui.WrapLink, GUILayout.Width(150f)))
                {
                    string id = it.Id, folder = c.AssetFolder;
                    Ui.Later(() => SelectImported(folder, id), this);
                }
                GUILayout.Label(TemplatePicks.KindWord(it.Kind), EditorStyles.miniLabel, GUILayout.Width(56f));
                EditorGUI.BeginChangeCheck();
                string typed = EditorGUILayout.DelayedTextField(chosen);
                if (EditorGUI.EndChangeCheck()) SetChoice(c, it, typed);
                var btn = GUILayoutUtility.GetRect(26f, EditorGUIUtility.singleLineHeight, GUILayout.Width(26f));
                var rows = TemplatePicks.Templates(it.Kind);
                if (ContentIdField.PickButton(btn, rows.Count > 0, rows.Count > 0 ? "Choose from the game's " + TemplatePicks.KindWord(it.Kind) + "s." : "No game content list. Refresh it to choose from the game's " + TemplatePicks.KindWord(it.Kind) + "s."))
                {
                    var item = it;
                    ContentIdPicker.Show(btn, rows, chosen, v => { SetChoice(c, item, v); Repaint(); });
                }
                string counts = changed ? "changed" : it.Kind == "firearm" ? it.PartsBound + " bound, " + it.NotBound + " not" : "";
                GUILayout.Label(new GUIContent(counts, changed ? "Convert Again uses it." : "Parts bound to the template's, and the first-game parts with no part of the template."),
                                EditorStyles.miniLabel, GUILayout.Width(84f));
            }
        }

        void SetChoice(ConversionSettings c, ConvertedItem it, string template)
        {
            string t = (template ?? "").Trim();
            if (t.Length == 0 || t == Chosen(it)) return;
            if (!ConversionReport.SetTemplate(c.ChoicesFile, it.Key, t, out string why)) Append(why);
            choicesStamp = DateTime.MinValue.AddDays(1);
        }

        /// <summary>An item's template as the next conversion takes it: the choices file's, else the report's.</summary>
        string Chosen(ConvertedItem it) => choices != null && choices.TryGetValue(it.Key, out var t) ? t : it.Template;

        static void SelectImported(string folder, string id)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var it = go != null ? go.GetComponent<TubeKitItem>() : null;
                if (it != null && it.id == id) { Ui.Select(go); return; }
            }
        }

        void ConvertAgain()
        {
            if (Busy || !LoadConversion()) return;
            var c = conversion;
            if (string.IsNullOrEmpty(c.ModPath) || !(File.Exists(c.ModPath) || Directory.Exists(c.ModPath)))
            {
                Append("The mod is no longer at " + c.ModPath + ". Import it again with TubeKit > Import > H3VR Mod.");
                return;
            }
            Imports.Convert(c, this);
            conversion = null;
            Repaint();
        }

        internal void AskRefreshContent()
        {
            if (Busy) return;
            if (!EditorUtility.DisplayDialog(ContentRefresh.Title, ContentRefresh.Text, "Refresh", "Cancel"))
                return;
            jobStart = DateTime.Now;
            jobIsContent = true;
            Append("");
            try { job = ModBuild.BeginContentRefresh(); }
            catch (Exception e)
            {
                job = null;
                Append("The content list cannot be refreshed: " + e.Message);
            }
            Repaint();
        }

        void Poll()
        {
            var j = job;
            Ui.Try(() => { j.Poll(); return true; }, false);
            TakeLines(j);
            if (j.Done) Finish();
            else if (EditorApplication.timeSinceStartup - lastBeat > 1.0)
            {
                lastBeat = EditorApplication.timeSinceStartup;
                Repaint();
            }
        }

        double lastBeat;

        void TakeLines(ModJob j)
        {
            var lines = Ui.Try(() => j.TakeLines(), null);
            if (lines == null || lines.Count == 0) return;
            foreach (var l in lines) Append(l);
            Repaint();
        }

        void CancelJob()
        {
            var sj = sheetJob;
            if (sj != null)
            {
                sheetCancelled = true;
                Ui.Try(() => { sj.Cancel(); return true; }, false);
                return;
            }
            var j = job;
            if (j == null) return;
            Ui.Try(() => { j.Cancel(); return true; }, false);
            TakeLines(j);
            if (j.Done) Finish();
        }

        void Finish()
        {
            var j = job;
            job = null;
            if (j == null) return;
            TakeLines(j);
            scrollToEnd = true;
            var r = j.Result;
            int secs = (int)Math.Round((DateTime.Now - jobStart).TotalSeconds);

            if (jobIsContent)
            {
                checklistAt = -10;
                ReadChecklist();
                Repaint();
                return;
            }

            string outcome = j.Cancelled ? "stopped"
                : r != null && r.Ok ? DoneWord(j.Step)
                : "failed at " + StepTools.StepName(r != null ? r.FailedAt : j.Step);
            if (r != null && r.Issues != null && r.Issues.Count > 0) checkedIssues = r.Issues;
            if (j.Step == ModStep.Test)
            {
                if (!j.Cancelled && r != null)
                {
                    testLine = "Test " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ": " + r.TestsPassed + " passed, " + r.TestsFailed + " failed.";
                    if (r.TestLines.Count > 0)
                    {
                        Append("");
                        foreach (var l in r.TestLines) Append(l);
                    }
                    FreeThumbs();
                    pictures = new List<string>(r.Pictures);
                    pictureSuite = profile != null && profile.code == ModCodeMode.OwnSource ? (profile.testSuite ?? "").Trim() : "items";
                }
                if (!j.Cancelled && !(r != null && r.Ok) && profile != null && profile.code == ModCodeMode.OwnSource
                    && string.IsNullOrWhiteSpace(profile.testSuite) && r != null && (r.Log ?? "").IndexOf("--suite", StringComparison.Ordinal) >= 0)
                    Append("Set Test Suite in the profile to the suite to run.");
            }
            else Record(j.Step, outcome, secs);
            Repaint();
        }

        // ------------------------------------------------------------------------------------------------ test pictures
        const float ThumbWidth = 200f, ThumbGap = 8f, ThumbLabel = 16f;

        void FreeThumbs()
        {
            if (thumbs == null) return;
            foreach (var t in thumbs) if (t != null) DestroyImmediate(t);
            thumbs = null;
        }

        void LoadThumbs()
        {
            FreeThumbs();
            thumbs = new Texture2D[pictures.Count];
            for (int i = 0; i < pictures.Count; i++)
            {
                try
                {
                    if (!File.Exists(pictures[i])) continue;
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    if (t.LoadImage(File.ReadAllBytes(pictures[i]))) thumbs[i] = t;
                    else DestroyImmediate(t);
                }
                catch (Exception) { }
            }
        }

        /// <summary>The picture's file name without the suite's part in front of it.</summary>
        string PictureName(string path)
        {
            var n = Path.GetFileNameWithoutExtension(path) ?? "";
            if (!string.IsNullOrEmpty(pictureSuite))
            {
                foreach (var sep in new[] { ".", "_", "-" })
                {
                    int at = n.LastIndexOf(pictureSuite + sep, StringComparison.OrdinalIgnoreCase);
                    if (at >= 0) return n.Substring(at + pictureSuite.Length + 1);
                }
            }
            return n;
        }

        /// <summary>The pictures Test in Game took, in rows as wide as the window allows. A click opens one.</summary>
        void Pictures()
        {
            if (pictures == null || pictures.Count == 0) return;
            if (thumbs == null || thumbs.Length != pictures.Count) LoadThumbs();
            int perRow = Mathf.Max(1, Mathf.FloorToInt((position.width - 12f + ThumbGap) / (ThumbWidth + ThumbGap)));
            for (int start = 0; start < pictures.Count; start += perRow)
            {
                float h = 0f;
                for (int i = start; i < Mathf.Min(start + perRow, pictures.Count); i++)
                {
                    var t = thumbs[i];
                    float th = t != null && t.width > 0 ? ThumbWidth * t.height / t.width : ThumbWidth * 0.5f;
                    if (th > h) h = th;
                }
                var row = GUILayoutUtility.GetRect(10f, h + ThumbLabel + 4f, GUILayout.ExpandWidth(true));
                for (int i = start; i < Mathf.Min(start + perRow, pictures.Count); i++)
                {
                    var t = thumbs[i];
                    float th = t != null && t.width > 0 ? ThumbWidth * t.height / t.width : ThumbWidth * 0.5f;
                    var cell = new Rect(row.x + 4f + (i - start) * (ThumbWidth + ThumbGap), row.y, ThumbWidth, th);
                    var label = new Rect(cell.x, row.y + h + 2f, ThumbWidth, ThumbLabel);
                    var path = pictures[i];
                    if (Event.current.type == EventType.Repaint)
                    {
                        if (t != null) GUI.DrawTexture(cell, t, ScaleMode.ScaleToFit);
                        else EditorGUI.DrawRect(cell, new Color(0.5f, 0.5f, 0.5f, 0.2f));
                    }
                    EditorGUIUtility.AddCursorRect(cell, MouseCursor.Link);
                    if (GUI.Button(cell, new GUIContent("", path), GUIStyle.none))
                        Ui.Later(() => EditorUtility.OpenWithDefaultApp(path), this);
                    GUI.Label(label, PictureName(path), EditorStyles.miniLabel);
                }
            }
        }

        static string DoneWord(ModStep step)
        {
            switch (step)
            {
                case ModStep.Install: return "installed";
                case ModStep.Package: return "zip made";
                case ModStep.Test: return "done";
                default: return "built";
            }
        }

        // ------------------------------------------------------------------------------------------------ last build
        string LastKey => LastBuildKey(profile);

        /// <summary>The editor preference that keeps a profile's Last build line, per project and profile.</summary>
        internal static string LastBuildKey(TubeKitModProfile p)
        {
            var path = p != null ? AssetDatabase.GetAssetPath(p) : "";
            return "TubeKit.LastBuild." + Ui.ProjectKey + "." + AssetDatabase.AssetPathToGUID(path);
        }

        void Record(ModStep step, string outcome, int seconds = -1)
        {
            if (profile == null || step == ModStep.Test) return;
            if (seconds < 0) seconds = (int)Math.Round((DateTime.Now - jobStart).TotalSeconds);
            if (seconds < 0 || seconds > 86400) seconds = 0;
            EditorPrefs.SetString(LastKey, DateTime.Now.Ticks + "|" + seconds + "|" + outcome);
        }

        string LastLine()
        {
            if (profile == null) return null;
            var s = EditorPrefs.GetString(LastKey, "");
            var parts = s.Split(new[] { '|' }, 3);
            if (parts.Length < 3 || !long.TryParse(parts[0], out long ticks)) return null;
            var when = new DateTime(ticks);
            return "Last build " + when.ToString("yyyy-MM-dd HH:mm") + ", " + parts[1] + " s, " + parts[2] + ".";
        }

        // ------------------------------------------------------------------------------------------------ output
        internal void Append(string line)
        {
            if (line == null) return;
            output = (output ?? "") + line + "\n";
            if (output.Length > OutputCap)
            {
                int cut = output.IndexOf('\n', output.Length - OutputCap * 3 / 4);
                output = cut > 0 ? output.Substring(cut + 1) : output.Substring(output.Length - OutputCap * 3 / 4);
            }
            outSizeStale = true;
            scrollToEnd = true;
        }

        internal void AppendAll(IEnumerable<string> lines)
        {
            if (lines == null) return;
            foreach (var l in lines) Append(l);
            Repaint();
        }

        /// <summary>Problems found outside the window, such as an import, shown in the problem list until the next check.</summary>
        internal void ShowIssues(string what, IssueList issues)
        {
            checkedIssues = issues ?? new IssueList();
            stale = false;
            holdUntil = EditorApplication.timeSinceStartup + 3.0;
            selectedItem = -1;
            Append(CountLine(what, checkedIssues));
            foreach (var l in IssueView.Lines(checkedIssues)) Append("  " + l);
            Repaint();
        }

        void OutputArea()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Output", Ui.Header);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Copy", EditorStyles.miniButtonLeft, GUILayout.ExpandWidth(false)))
                    EditorGUIUtility.systemCopyBuffer = output ?? "";
                if (GUILayout.Button("Clear", EditorStyles.miniButtonMid, GUILayout.ExpandWidth(false)))
                    Ui.Later(() => { output = ""; outSizeStale = true; testLine = ""; }, this);
                using (new EditorGUI.DisabledScope(profile == null))
                    if (GUILayout.Button("Open Build Folder", EditorStyles.miniButtonRight, GUILayout.ExpandWidth(false)))
                        Ui.Later(OpenBuildFolder, this);
            }
            var rect = GUILayoutUtility.GetRect(10f, 90f, GUILayout.ExpandWidth(true), GUILayout.MinHeight(90f), GUILayout.ExpandHeight(true));
            rect.xMin += 2f;
            rect.xMax -= 2f;
            rect.yMax -= 2f;
            if (Event.current.type == EventType.Repaint) EditorStyles.helpBox.Draw(rect, false, false, false, false);
            if (outSizeStale)
            {
                var size = Ui.Output.CalcSize(new GUIContent(output ?? ""));
                outSize = new Vector2(size.x + 12f, size.y + 8f);
                outSizeStale = false;
            }
            var inner = new Rect(0f, 0f, Mathf.Max(outSize.x, rect.width - 16f), Mathf.Max(outSize.y, rect.height - 4f));
            if (scrollToEnd && Event.current.type == EventType.Repaint)
            {
                // the real height of the area is known only when painting
                outScroll.y = Mathf.Max(0f, inner.height - rect.height + 16f);
                scrollToEnd = false;
            }
            outScroll = GUI.BeginScrollView(rect, outScroll, inner);
            EditorGUI.SelectableLabel(inner, output ?? "", Ui.Output);
            GUI.EndScrollView();
        }

        void OpenBuildFolder()
        {
            var folder = Ui.Try(() => ModBuild.BuildFolder(profile), null);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                Append("No build folder yet. Build first.");
                return;
            }
            var json = Path.Combine(folder, "tubekit.json");
            EditorUtility.RevealInFinder(File.Exists(json) ? json : folder);
        }
    }
}
