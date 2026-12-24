// Preview Magazine on TubeKit Firearm: while the gun is selected, one of its points is, or its prefab is open, the Scene
// view draws a magazine seated in the well where the game puts it. The game seats a locked magazine with its root on the
// well's place and turn (MagazineWell.GetMagazinePose at the end of its path): the gun's Well point when it has one, else
// the template's well moved by the action point (TemplatePlaces). With a Well Entry, the same magazine is drawn faint at
// the path's start, turned as the well, so the path's tilt shows.
//
// The magazine: the mod's own magazine that the gun takes when its profile has one, a choice when it has several, else
// a game magazine of the gun's fit, drawn from its item sheet, or as its template sheet's wire boxes without one. A mod
// magazine is drawn from its prefab's own meshes and materials, with the template magazine's parts it keeps (its item
// sheet), and its top round where its stack puts it (RoundPreview), every round while Preview Rounds is on.
//
// The switch and the choice are the author's own view, kept in EditorPrefs. Nothing is selectable, saved in a scene or
// a prefab, exported, or packed. The profile's magazines are found when the selection or the project changes, and a
// prefab's meshes are read again when the project changes, so a saved prefab shows at once and the draw path does no
// asset search. While the switch is off, the Scene view handlers return at once.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    /// <summary>A magazine Preview Magazine can draw: a prefab of the mod, or a game magazine by its ID.</summary>
    internal sealed class PreviewMagazineChoice
    {
        internal string Label;
        internal TubeKitMagazine Magazine;
        /// <summary>The game magazine's ID in field form, for a game magazine.</summary>
        internal string GameId;
    }

    /// <summary>What Preview Magazine draws for a gun.</summary>
    internal sealed class MagazinePreviewPlan
    {
        /// <summary>Why nothing is drawn, or null.</summary>
        internal string Why;
        internal readonly List<PreviewMagazineChoice> Choices = new List<PreviewMagazineChoice>();
        internal PreviewMagazineChoice Chosen;
        /// <summary>The magazine root's seat in the gun root's frame.</summary>
        internal Matrix4x4 Seat;
        /// <summary>The magazine root at the well path's start, in the gun root's frame, or null.</summary>
        internal Matrix4x4? Entry;
        internal TemplateSheet MagazineSheet;
        internal ItemSheet GameModel;
        internal RoundPreviewPlan Rounds;
        /// <summary>The line that says what is drawn.</summary>
        internal string LookLine;
    }

    [InitializeOnLoad]
    internal static class MagazinePreview
    {
        const string OnKey = "TubeKit.PreviewMagazine", ChoiceKey = "TubeKit.PreviewMagazine.Choice.";
        internal const string SwitchTip = "Draws a magazine seated in the well where the game puts it. Your own view: nothing of it is saved, exported, or packed.";
        internal const string ChoiceTip = "The magazine drawn: one of the mod's magazines that the gun takes.";
        internal const string NoSeat = "Preview Magazine needs the template's sheet or a Well point. Make Sheets reads the sheet.";
        internal const string NoMagazine = "No magazine of the mod or the game fits this gun.";

        static readonly ItemLook GameLook = new ItemLook(Color.white, 0.95f, 1f);
        static readonly ItemLook EntryLook = new ItemLook(new Color(0.55f, 0.9f, 1f), 0.9f, 0.18f);
        static readonly Color EntryWire = new Color(0.35f, 0.85f, 0.95f, 0.35f);
        static readonly Color BoxWire = new Color(1f, 0.93f, 0.85f, 0.9f);
        static readonly Color RoundColor = new Color(0.95f, 0.85f, 0.35f);
        static Material entryMaterial;
        static bool on;

        /// <summary>The mod's magazines a gun takes, by the gun's instance ID: found when the selection or the project changes.</summary>
        static readonly Dictionary<int, List<PreviewMagazineChoice>> choices = new Dictionary<int, List<PreviewMagazineChoice>>();
        /// <summary>The game magazine of a gun's fits, by the fits: found when the selection or the project changes.</summary>
        static readonly Dictionary<string, string> gameMagazines = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>A prefab's meshes as drawn, by the prefab's instance ID: read again when the project changes.</summary>
        static readonly Dictionary<int, List<Part>> parts = new Dictionary<int, List<Part>>();
        /// <summary>A mesh's vertices for the check line, by the mesh's instance ID.</summary>
        static readonly Dictionary<int, Vector3[]> vertices = new Dictionary<int, Vector3[]>();

        /// <summary>One mesh of a prefab: its place in the prefab root's frame and its materials.</summary>
        internal struct Part
        {
            internal Mesh Mesh;
            internal Material[] Materials;
            internal Matrix4x4 Place;
        }

        static MagazinePreview()
        {
            on = EditorPrefs.GetBool(OnKey, false);
            SceneView.duringSceneGui -= OnScene;
            SceneView.duringSceneGui += OnScene;
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
            Selection.selectionChanged -= Forget;
            Selection.selectionChanged += Forget;
            EditorApplication.projectChanged -= ForgetAll;
            EditorApplication.projectChanged += ForgetAll;
            AssemblyReloadEvents.beforeAssemblyReload -= Free;
            AssemblyReloadEvents.beforeAssemblyReload += Free;
        }

        static void Forget()
        {
            choices.Clear();
            gameMagazines.Clear();
        }

        /// <summary>The project changed: the profile's magazines and every prefab's meshes are read again.</summary>
        internal static void ForgetAll()
        {
            choices.Clear();
            gameMagazines.Clear();
            parts.Clear();
            vertices.Clear();
        }

        static void Free()
        {
            if (entryMaterial != null) UnityEngine.Object.DestroyImmediate(entryMaterial);
            entryMaterial = null;
        }

        /// <summary>The switch, kept per user.</summary>
        internal static bool On
        {
            get { return on; }
            set
            {
                on = value;
                EditorPrefs.SetBool(OnKey, value);
                SceneView.RepaintAll();
            }
        }

        // ------------------------------------------------------------------------------------------------ the seat
        /// <summary>The gun's first switched-on point of a role, or null.</summary>
        static TubeKitPoint PointOf(TubeKitFirearm gun, PointRole role)
        {
            // switched on in the prefab: a prefab asset is never active in a scene, so the hierarchy is walked
            foreach (var p in gun.GetComponentsInChildren<TubeKitPoint>(true))
                if (p.role == role && p.enabled && ActiveUnder(p.transform, gun.transform)) return p;
            return null;
        }

        /// <summary>
        /// Where the game seats a magazine's root in the gun root's frame: the Well point, else the template's well moved
        /// by the action point. entry: the root at the well path's start, turned as the well, when the gun has a Well
        /// Entry beside its Well point. False when neither the point nor the sheet says.
        /// </summary>
        internal static bool Seat(TubeKitFirearm gun, TemplateSheet sheet, out Matrix4x4 seat, out Matrix4x4? entry)
        {
            seat = Matrix4x4.identity;
            entry = null;
            var root = gun.transform;
            var inv = Quaternion.Inverse(root.rotation);
            var well = PointOf(gun, PointRole.Well);
            if (well != null)
            {
                var rot = inv * well.transform.rotation;
                seat = Matrix4x4.TRS(root.InverseTransformPoint(well.transform.position), rot, Vector3.one);
                var start = PointOf(gun, PointRole.WellEntry);
                if (start != null) entry = Matrix4x4.TRS(root.InverseTransformPoint(start.transform.position), rot, Vector3.one);
                return true;
            }
            if (sheet == null || sheet.Point("well") == null) return false;
            var moved = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun), TemplatePlaces.Pivots(gun, sheet));
            if (!moved.Points.TryGetValue("well", out var at)) return false;
            seat = Matrix4x4.TRS(at.Pos, at.Rot, Vector3.one);
            return true;
        }

        // ------------------------------------------------------------------------------------------------ the magazine
        /// <summary>The magazine fits the gun takes, as IDs: own:&lt;ID&gt; for the mod's own, a game fit's short ID otherwise.</summary>
        internal static List<string> GunFits(TubeKitFirearm gun, TemplateSheet sheet)
        {
            var fits = new List<string>();
            bool template = gun.fits == null || gun.fits.Count == 0;
            foreach (var f in gun.fits ?? new List<string>())
            {
                string t = (f ?? "").Trim();
                if (t.Length == 0 || t == "template") template = true;
                else if (t.StartsWith("own:", StringComparison.Ordinal)) fits.Add(t);
                else fits.Add(TemplateSheets.IdOf(t));
            }
            if (template && sheet?.Firearm != null)
                foreach (var f in sheet.Firearm.Fits) fits.Add(TemplateSheets.IdOf(f));
            return fits;
        }

        /// <summary>A magazine's fit as an ID: own:&lt;ID&gt;, or a game fit's short ID (its template's for the template's fit). Null when not known.</summary>
        internal static string FitOf(TubeKitMagazine m)
        {
            string f = (m.fit ?? "").Trim();
            if (f.StartsWith("own:", StringComparison.Ordinal)) return f;
            if (f.Length > 0 && f != "template") return TemplateSheets.IdOf(f);
            string tpl = TemplateSheets.IdOf(m.template);
            string fit = TemplateSheets.Get(tpl, "magazine")?.Magazine?.Fit ?? Ui.Try(() => ContentList.ItemField(tpl, "fit"), null);
            return string.IsNullOrEmpty(fit) ? null : TemplateSheets.IdOf(fit);
        }

        /// <summary>The mod's magazines the gun takes, from its profile, in the profile's order. Found once per selection or project change.</summary>
        internal static List<PreviewMagazineChoice> ModMagazines(TubeKitFirearm gun, TemplateSheet sheet)
        {
            int key = gun.GetInstanceID();
            if (choices.TryGetValue(key, out var have)) return have;
            var list = new List<PreviewMagazineChoice>();
            var fits = GunFits(gun, sheet);
            var profile = Ui.Try(() => TemplatePicks.ProfileFor(gun.gameObject), null);
            if (profile != null && profile.items != null)
                foreach (var prefab in profile.items)
                {
                    var m = prefab != null ? prefab.GetComponent<TubeKitMagazine>() : null;
                    string fit = m != null ? FitOf(m) : null;
                    if (fit == null || !fits.Contains(fit)) continue;
                    var item = prefab.GetComponent<TubeKitItem>();
                    list.Add(new PreviewMagazineChoice { Label = item != null && !string.IsNullOrEmpty(item.id) ? item.id : prefab.name, Magazine = m });
                }
            choices[key] = list;
            return list;
        }

        /// <summary>
        /// A game magazine of one of the gun's game fits, from the content list: the first with an item sheet, else the
        /// first with a template sheet, else the first. Null when none is listed.
        /// </summary>
        internal static string GameMagazine(List<string> fits)
        {
            string key = string.Join("|", fits);
            if (gameMagazines.TryGetValue(key, out var have)) return have;
            return gameMagazines[key] = FindGameMagazine(fits);
        }

        static string FindGameMagazine(List<string> fits)
        {
            var found = new List<string>();
            foreach (var id in Ui.Try(() => ContentList.ItemsOfKind(ContentList.Magazine), null) ?? Array.Empty<string>())
            {
                string fit = Ui.Try(() => ContentList.ItemField(id, "fit"), null);
                string container = Ui.Try(() => ContentList.ItemField(id, "container"), null);
                if (fit != null && fits.Contains(TemplateSheets.IdOf(fit)) && (container == null || container == "Magazine")) found.Add(id);
            }
            foreach (var id in found) if (Ui.Try(() => ItemSheets.Get(id), null) != null) return id;
            foreach (var id in found) if (TemplateSheets.Get(id, "magazine") != null) return id;
            return found.Count > 0 ? found[0] : null;
        }

        static string ChoiceKeyOf(TubeKitFirearm gun)
        {
            var item = gun.GetComponent<TubeKitItem>();
            return ChoiceKey + (item != null && !string.IsNullOrEmpty(item.id) ? item.id : gun.name);
        }

        /// <summary>The magazine chosen for the gun, kept per user: a label of its choices.</summary>
        internal static void Choose(TubeKitFirearm gun, string label)
        {
            EditorPrefs.SetString(ChoiceKeyOf(gun), label ?? "");
            SceneView.RepaintAll();
        }

        /// <summary>Everything Preview Magazine draws for the gun.</summary>
        internal static MagazinePreviewPlan Plan(TubeKitFirearm gun)
        {
            var plan = new MagazinePreviewPlan();
            var sheet = TemplateSheets.Get(TemplateSheets.IdOf(gun.template), "firearm");
            if (!Seat(gun, sheet, out plan.Seat, out plan.Entry)) { plan.Why = NoSeat; return plan; }
            plan.Choices.AddRange(ModMagazines(gun, sheet));
            if (plan.Choices.Count == 0)
            {
                var game = GameMagazine(GunFits(gun, sheet));
                if (game != null) plan.Choices.Add(new PreviewMagazineChoice { Label = game, GameId = game });
            }
            if (plan.Choices.Count == 0) { plan.Why = NoMagazine; return plan; }
            string kept = EditorPrefs.GetString(ChoiceKeyOf(gun), "");
            plan.Chosen = plan.Choices.Find(c => c.Label == kept) ?? plan.Choices[0];
            var chosen = plan.Chosen;
            if (chosen.Magazine != null)
            {
                plan.MagazineSheet = TemplateSheets.Get(TemplateSheets.IdOf(chosen.Magazine.template), "magazine");
                plan.Rounds = RoundPreview.Plan(chosen.Magazine, plan.MagazineSheet, RoundPreview.On ? -1 : int.MaxValue);
                plan.LookLine = "Magazine drawn as " + chosen.Label + ", from its prefab.";
                return plan;
            }
            plan.MagazineSheet = TemplateSheets.Get(chosen.GameId, "magazine");
            plan.GameModel = Ui.Try(() => ItemSheets.Get(chosen.GameId), null);
            plan.LookLine = plan.GameModel != null ? "Magazine drawn as " + chosen.GameId + ", from its item sheet."
                          : plan.MagazineSheet != null ? "Magazine drawn as wire boxes of " + chosen.GameId + ". Read Item draws its model."
                          : "No sheet of " + chosen.GameId + " yet. Read Item draws its model.";
            return plan;
        }

        /// <summary>A prefab's switched-on meshes, each in the prefab root's frame with its materials. Read once per project change.</summary>
        internal static List<Part> PartsOf(GameObject prefab)
        {
            int key = prefab.GetInstanceID();
            if (parts.TryGetValue(key, out var have)) return have;
            var list = new List<Part>();
            var toRoot = prefab.transform.worldToLocalMatrix;
            foreach (var mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr.enabled || !ActiveUnder(mr.transform, prefab.transform)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                list.Add(new Part { Mesh = mf.sharedMesh, Materials = mr.sharedMaterials, Place = toRoot * mr.transform.localToWorldMatrix });
            }
            parts[key] = list;
            return list;
        }

        static bool ActiveUnder(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (!x.gameObject.activeSelf) return false;
                if (x == root) break;
            }
            return true;
        }

        // ------------------------------------------------------------------------------------------------ the check line
        /// <summary>A mesh's vertices, read once per project change, or its bounds' corners when it cannot be read.</summary>
        static Vector3[] VerticesOf(Mesh mesh)
        {
            int key = mesh.GetInstanceID();
            if (vertices.TryGetValue(key, out var have)) return have;
            Vector3[] v = null;
            if (mesh.isReadable) v = Ui.Try(() => mesh.vertices, null);
            if (v == null || v.Length == 0)
            {
                var b = mesh.bounds;
                v = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    v[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            }
            vertices[key] = v;
            return v;
        }

        /// <summary>The highest point of meshes in a frame, along its y, or null with none.</summary>
        static float? Top(IEnumerable<KeyValuePair<Mesh, Matrix4x4>> meshes)
        {
            float? top = null;
            foreach (var kv in meshes)
                foreach (var p in VerticesOf(kv.Key))
                {
                    float y = kv.Value.MultiplyPoint3x4(p).y;
                    if (!top.HasValue || y > top.Value) top = y;
                }
            return top;
        }

        /// <summary>
        /// How far the seated magazine's own meshes reach above the gun's own meshes, along the gun's y, in meters. Only
        /// what the game draws of each model counts: not the template's parts, the rounds, or the entry. Null while either
        /// model has no mesh, or the magazine is a game magazine.
        /// </summary>
        internal static float? Above(TubeKitFirearm gun, MagazinePreviewPlan plan)
        {
            if (plan == null || plan.Why != null || plan.Chosen?.Magazine == null) return null;
            var toGun = gun.transform.worldToLocalMatrix;
            var gunMeshes = new List<KeyValuePair<Mesh, Matrix4x4>>();
            foreach (var mr in gun.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!mr.enabled || !ActiveUnder(mr.transform, gun.transform)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) gunMeshes.Add(new KeyValuePair<Mesh, Matrix4x4>(mf.sharedMesh, toGun * mr.transform.localToWorldMatrix));
            }
            var magMeshes = new List<KeyValuePair<Mesh, Matrix4x4>>();
            foreach (var p in PartsOf(plan.Chosen.Magazine.gameObject)) magMeshes.Add(new KeyValuePair<Mesh, Matrix4x4>(p.Mesh, plan.Seat * p.Place));
            var gunTop = Top(gunMeshes);
            var magTop = Top(magMeshes);
            if (!gunTop.HasValue || !magTop.HasValue) return null;
            return magTop.Value - gunTop.Value;
        }

        /// <summary>The check line for a reach above the gun's top, or null below a millimeter.</summary>
        internal static string AboveLine(float? above) =>
            above.HasValue && above.Value > 0.001f ? "The magazine's top is " + SheetMath.Mm(above.Value) + " mm above the gun's top." : null;

        // ------------------------------------------------------------------------------------------------ the inspector
        /// <summary>The switch alone, in a Well or Well Entry point's inspector.</summary>
        internal static void Toggle()
        {
            EditorGUI.BeginChangeCheck();
            bool show = EditorGUILayout.ToggleLeft(new GUIContent("Preview Magazine", SwitchTip), On);
            if (EditorGUI.EndChangeCheck()) On = show;
        }

        /// <summary>Preview Magazine on TubeKit Firearm's inspector: the switch, the choice, and the lines that say what is drawn.</summary>
        internal static void Gui(TubeKitFirearm gun)
        {
            EditorGUILayout.Space(4f);
            Toggle();
            if (!On) return;
            using (new EditorGUI.IndentLevelScope())
            {
                var plan = Ui.Try(() => Plan(gun), null);
                if (plan == null) return;
                if (plan.Why != null) { PartGui.Help(plan.Why); return; }
                if (plan.Choices.Count > 1 && plan.Chosen?.Magazine != null)
                {
                    var labels = new List<string>();
                    foreach (var c in plan.Choices) labels.Add(c.Label);
                    EditorGUI.BeginChangeCheck();
                    int k = EditorGUILayout.Popup(new GUIContent("Magazine", ChoiceTip), Math.Max(0, plan.Choices.IndexOf(plan.Chosen)),
                                                  labels.ConvertAll(l => new GUIContent(l)).ToArray());
                    if (EditorGUI.EndChangeCheck()) Choose(gun, plan.Choices[k].Label);
                }
                PartGui.Help(plan.LookLine);
                string above = AboveLine(Ui.Try(() => Above(gun, plan), null));
                if (above != null) EditorGUILayout.HelpBox(above, MessageType.Warning);
                if (plan.Chosen.GameId != null && plan.GameModel == null)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        string id = plan.Chosen.GameId;
                        ItemRead.Button(() => new List<string> { id }, GUILayout.Width(110f));
                    }
                ItemRead.Status();
            }
        }

        // ------------------------------------------------------------------------------------------------ drawing
        /// <summary>The gun the preview draws for now: the selected one, one whose point is selected, or the open prefab's. Null while off.</summary>
        static TubeKitFirearm Target(SceneView sv)
        {
            if (!on || sv == null || sv.camera == null || Event.current == null || Event.current.type != EventType.Repaint) return null;
            var gun = TemplateGhost.Target() as TubeKitFirearm;
            return gun != null && StageUtility.IsGameObjectRenderedByCamera(gun.gameObject, sv.camera) ? gun : null;
        }

        static Material EntryMaterial()
        {
            if (entryMaterial != null) return entryMaterial;
            var shader = Shader.Find(MaterialBridge.UrpLit) ?? Shader.Find("Standard");
            if (shader == null) return null;
            entryMaterial = new Material(shader) { name = "TubeKit preview magazine entry", hideFlags = HideFlags.HideAndDontSave };
            entryMaterial.SetColor("_BaseColor", new Color(0.55f, 0.9f, 1f, 0.18f));
            ItemDraw.SeeThrough(entryMaterial);
            return entryMaterial;
        }

        static Matrix4x4 M(float[] pos, float[] rot) => Matrix4x4.TRS(SheetMath.V(pos), SheetMath.Q(rot), Vector3.one);

        /// <summary>Before the camera draws: the magazine's meshes seated, faint at the entry, and its rounds' model.</summary>
        static void BeforeScene(SceneView sv)
        {
            if (!on) return;
            try
            {
                var gun = Target(sv);
                if (gun == null) return;
                var plan = Plan(gun);
                if (plan.Why != null) return;
                var gunM = Matrix4x4.TRS(gun.transform.position, gun.transform.rotation, Vector3.one);
                var seat = gunM * plan.Seat;
                var entry = plan.Entry.HasValue ? gunM * plan.Entry.Value : (Matrix4x4?)null;
                var mag = plan.Chosen.Magazine;
                if (mag != null)
                {
                    var faint = EntryMaterial();
                    foreach (var p in PartsOf(mag.gameObject))
                        for (int s = 0; s < p.Mesh.subMeshCount; s++)
                        {
                            var mat = p.Materials != null && p.Materials.Length > 0 ? p.Materials[Math.Min(s, p.Materials.Length - 1)] : null;
                            if (mat != null) Graphics.DrawMesh(p.Mesh, seat * p.Place, mat, 0, sv.camera, s, null, ShadowCastingMode.Off, false);
                            if (entry.HasValue && faint != null) Graphics.DrawMesh(p.Mesh, entry.Value * p.Place, faint, 0, sv.camera, s, null, ShadowCastingMode.Off, false);
                        }
                    // the template magazine's parts it keeps, such as the follower and the spring
                    var real = TemplateGhost.RealSheet(mag);
                    if (real != null)
                        foreach (var kv in TemplateGhost.RealModel(mag, real, plan.MagazineSheet))
                            if (kv.Value.Value == GhostState.Drawn && !RoundPreview.Moves(mag, real.Renderers[kv.Key].Path))
                                ItemDraw.Draw(real, kv.Key, seat * kv.Value.Key, ItemDraw.Of(GhostState.Drawn), sv.camera);
                    DrawRoundModels(plan, seat, sv.camera);
                }
                else if (plan.GameModel != null)
                {
                    var real = plan.GameModel;
                    for (int i = 0; i < real.Renderers.Count; i++)
                    {
                        var r = real.Renderers[i];
                        if (!r.Enabled || r.Skinned || !ItemDraw.Active(real, r.Object)) continue;
                        var place = ItemSheets.Place(real, r);
                        ItemDraw.Draw(real, i, seat * place, GameLook, sv.camera);
                        if (entry.HasValue) ItemDraw.Draw(real, i, entry.Value * place, EntryLook, sv.camera);
                    }
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        /// <summary>The rounds as the game's round model: the top round, or every round while Preview Rounds is on.</summary>
        static void DrawRoundModels(MagazinePreviewPlan plan, Matrix4x4 seat, Camera cam)
        {
            var rp = plan.Rounds;
            if (rp == null || rp.Why != null || rp.Places == null || rp.Look != RoundLook.Model) return;
            int n = RoundPreview.On ? rp.Places.RoundPos.Length : Math.Min(1, rp.Places.RoundPos.Length);
            for (int k = 0; k < n; k++)
            {
                var at = seat * M(rp.Places.RoundPos[k], rp.Places.RoundRot[k]);
                for (int i = 0; i < rp.RoundModel.Renderers.Count; i++)
                {
                    var r = rp.RoundModel.Renderers[i];
                    if (!r.Enabled || r.Skinned || !ItemDraw.Active(rp.RoundModel, r.Object)) continue;
                    ItemDraw.Draw(rp.RoundModel, i, at * ItemSheets.Place(rp.RoundModel, r), RoundPreview.RoundModelLook, cam);
                }
            }
        }

        /// <summary>In the Scene view: a game magazine's wire boxes without its item sheet, and the rounds as cylinders or boxes.</summary>
        static void OnScene(SceneView sv)
        {
            if (!on) return;
            var oldMatrix = Handles.matrix;
            var oldColor = Handles.color;
            var oldZ = Handles.zTest;
            try
            {
                var gun = Target(sv);
                if (gun == null) return;
                var plan = Plan(gun);
                if (plan.Why != null) return;
                var gunM = Matrix4x4.TRS(gun.transform.position, gun.transform.rotation, Vector3.one);
                var seat = gunM * plan.Seat;
                Handles.zTest = CompareFunction.Always;
                if (plan.Chosen.GameId != null && plan.GameModel == null && plan.MagazineSheet != null)
                {
                    foreach (var o in plan.MagazineSheet.Objects)
                    {
                        if (!o.Drawn || o.Box == null) continue;
                        Handles.color = BoxWire;
                        Handles.matrix = seat * SheetMath.Place(o);
                        Handles.DrawWireCube(SheetMath.V(o.Box.Center), SheetMath.V(o.Box.Size));
                        if (!plan.Entry.HasValue) continue;
                        Handles.color = EntryWire;
                        Handles.matrix = gunM * plan.Entry.Value * SheetMath.Place(o);
                        Handles.DrawWireCube(SheetMath.V(o.Box.Center), SheetMath.V(o.Box.Size));
                    }
                    var top = plan.MagazineSheet.Magazine?.TopRound;
                    if (top != null)
                    {
                        // the game magazine's top round, a box of a round's width
                        var column = RoundPreview.ColumnOf(plan.MagazineSheet, out _);
                        float d = column != null ? Mathf.Max(column.Spacing, 0.001f) : 0.01f;
                        Handles.color = RoundColor;
                        Handles.matrix = seat * M(top.Pos, top.Rot);
                        Handles.DrawWireCube(new Vector3(0f, 0f, d * 0.5f), new Vector3(d, d, d * 3f));
                    }
                }
                var rp = plan.Rounds;
                if (rp != null && rp.Why == null && rp.Places != null && rp.Look != RoundLook.Model)
                {
                    Handles.color = RoundColor;
                    int n = RoundPreview.On ? rp.Places.RoundPos.Length : Math.Min(1, rp.Places.RoundPos.Length);
                    for (int k = 0; k < n; k++)
                    {
                        Handles.matrix = seat * M(rp.Places.RoundPos[k], rp.Places.RoundRot[k]);
                        if (rp.Look == RoundLook.Size) RoundPreview.Cylinder(rp.RoundBox);
                        else RoundPreview.Box(rp);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Handles.matrix = oldMatrix;
                Handles.color = oldColor;
                Handles.zTest = oldZ;
            }
        }
    }
}
