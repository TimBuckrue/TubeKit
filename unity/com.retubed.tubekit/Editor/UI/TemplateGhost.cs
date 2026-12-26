// The template drawn in the Scene view behind the author's model, from its sheet (docs\TEMPLATE_SHEET.md): while an
// item with a TubeKit Round, Magazine, or Firearm is selected, or its prefab is open, each object the template draws is
// a wire box in its place, colored by what will happen to it, each point is small axes with its name, a magazine shows
// its top round and the line of its stack, and a round the box of its live round. Shown or hidden per user.
//
// With the template's item sheet in the project (docs\ITEM_SHEET.md) the template's real model is drawn too, before the
// camera draws, with the sheet's pictures of the game's textures: an object the template still draws dimmed, one a node
// of the author's replaces see-through green, and one that is hidden faint gray (ItemDraw.Of). The wire boxes then stay
// as a faint outline of each state. Nothing of it is selectable, saved in the scene, or exported.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    /// <summary>What happens to a drawn object of the template.</summary>
    internal enum GhostState
    {
        /// <summary>Hidden, and one of the author's nodes is drawn in its place.</summary>
        Replaced = 0,
        /// <summary>Hidden, with nothing in its place.</summary>
        Hidden = 1,
        /// <summary>Still drawn by the template.</summary>
        Drawn = 2,
    }

    [InitializeOnLoad]
    internal static class TemplateGhost
    {
        const string ShownKey = "TubeKit.ShowTemplate";
        internal const string Legend = "Draws the template's sheet behind the model: green where a node of yours replaces it, gray where it is hidden, and orange where the template is still drawn. With the template's item sheet, its real model is drawn too.";

        static readonly Color Replaced = new Color(0.3f, 0.85f, 0.45f);
        static readonly Color Hidden = new Color(0.62f, 0.62f, 0.62f, 0.55f);
        static readonly Color StillDrawn = new Color(1f, 0.6f, 0.2f);
        static readonly Color PointColor = new Color(1f, 1f, 1f);
        static readonly Color FixedPoint = new Color(0.75f, 0.75f, 0.75f);
        static readonly Color RoundColor = new Color(0.95f, 0.85f, 0.35f);

        static TemplateGhost()
        {
            SceneView.duringSceneGui -= OnScene;
            SceneView.duringSceneGui += OnScene;
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
        }

        /// <summary>The template's item sheet, when the project has one: the real model is drawn from it.</summary>
        internal static ItemSheet RealSheet(Component kind)
        {
            string template = kind != null ? TemplateSheets.TemplateOf(kind) : null;
            return string.IsNullOrWhiteSpace(template) ? null : Ui.Try(() => ItemSheets.Get(template), null);
        }

        /// <summary>
        /// The template's real model as it is drawn: each renderer that is switched on in the prefab, its place in the
        /// item's root frame (moved where a gun's points move its object, as the wire boxes are), and its look by its
        /// object's state. The states come from the template sheet when there is one, else every object is still drawn.
        /// </summary>
        internal static List<KeyValuePair<int, KeyValuePair<Matrix4x4, GhostState>>> RealModel(Component kind, ItemSheet real, TemplateSheet sheet)
        {
            var list = new List<KeyValuePair<int, KeyValuePair<Matrix4x4, GhostState>>>();
            if (kind == null || real == null) return list;
            var states = sheet != null ? States(kind, sheet) : new Dictionary<string, GhostState>();
            var gun = kind as TubeKitFirearm;
            var itemPoints = gun != null && sheet != null ? TemplatePlaces.ItemPoints(gun) : null;
            var moved = itemPoints != null ? TemplatePlaces.Move(sheet, itemPoints, TemplatePlaces.Pivots(gun, sheet)) : null;
            for (int i = 0; i < real.Renderers.Count; i++)
            {
                var r = real.Renderers[i];
                if (!r.Enabled || !ItemDraw.Active(real, r.Object)) continue;
                var o = sheet != null ? sheet.ObjectAt(r.Path) : null;
                Matrix4x4 place;
                if (o != null && moved != null && moved.Objects.TryGetValue(o.Path, out var at))
                    place = Matrix4x4.TRS(at.Pos, at.Rot, o.Scale != null ? SheetMath.V(o.Scale) : Vector3.one);
                else place = o != null ? SheetMath.Place(o) : ItemSheets.Place(real, r);
                var st = states.TryGetValue(r.Path, out var s) ? s : GhostState.Drawn;
                list.Add(new KeyValuePair<int, KeyValuePair<Matrix4x4, GhostState>>(i, new KeyValuePair<Matrix4x4, GhostState>(place, st)));
            }
            return list;
        }

        /// <summary>Before the camera draws: the template's real model, lit as the scene, when its item sheet is there.</summary>
        static void BeforeScene(SceneView sv)
        {
            if (!Shown || Event.current == null || Event.current.type != EventType.Repaint) return;
            try
            {
                var kind = Target();
                if (kind == null || sv == null || sv.camera == null) return;
                if (!StageUtility.IsGameObjectRenderedByCamera(kind.gameObject, sv.camera)) return;
                var real = RealSheet(kind);
                if (real == null) return;
                var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(kind), TemplateSheets.KindOf(kind));
                var root = kind.transform;
                var rootM = Matrix4x4.TRS(root.position, root.rotation, Vector3.one);
                var pulled = PartPreview.TemplateFor(kind);      // the trigger where the hand tool's trigger state puts it
                foreach (var kv in RealModel(kind, real, sheet))
                {
                    string path = real.Renderers[kv.Key].Path;
                    if (RoundPreview.Moves(kind, path)) continue;      // Preview Rounds draws it where the game moves it
                    var place = pulled != null && pulled.TryGetValue(path, out var move) ? move * kv.Value.Key : kv.Value.Key;
                    ItemDraw.Draw(real, kv.Key, rootM * place, ItemDraw.Of(kv.Value.Value), sv.camera);
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        /// <summary>Shown in the Scene view: kept per user, on by default.</summary>
        internal static bool Shown
        {
            get { return EditorPrefs.GetBool(ShownKey, true); }
            set { EditorPrefs.SetBool(ShownKey, value); }
        }

        /// <summary>
        /// True when the Scene view's template labels this point of the item: the template is shown for its gun and has
        /// a point of that name. The point's own gizmo then leaves its label out, so each point has one.
        /// </summary>
        internal static bool LabelsPoint(TubeKitPoint p)
        {
            if (!Shown || p == null || !p.isActiveAndEnabled) return false;
            var gun = Target() as TubeKitFirearm;
            if (gun == null || Ui.ItemOf(p.gameObject) == null || Ui.ItemOf(p.gameObject).gameObject != gun.gameObject) return false;
            string key = SheetMath.PointKey(p.role, p.railName);
            if (key == null) return false;
            var sheet = TemplateSheets.Get(gun.template, "firearm");
            if (sheet == null || sheet.Point(key) == null) return false;
            // only the first point of a name is the item's
            var first = TemplatePlaces.ItemPoints(gun);
            return first.ContainsKey(key) && FirstOf(gun, key) == p;
        }

        static TubeKitPoint FirstOf(TubeKitFirearm gun, string key)
        {
            foreach (var q in gun.GetComponentsInChildren<TubeKitPoint>(false))
                if (SheetMath.PointKey(q.role, q.railName) == key) return q;
            return null;
        }

        internal static Color ColorOf(GhostState s) => s == GhostState.Replaced ? Replaced : s == GhostState.Hidden ? Hidden : StillDrawn;

        /// <summary>The kind's component of the selected item, or of the open prefab's root. Null when there is none.</summary>
        internal static Component Target()
        {
            var item = Ui.ItemOf(Selection.activeGameObject);
            if (item == null || EditorUtility.IsPersistent(item))
            {
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                item = stage != null && stage.prefabContentsRoot != null ? stage.prefabContentsRoot.GetComponent<TubeKitItem>() : null;
            }
            return KindOf(item);
        }

        internal static Component KindOf(TubeKitItem item)
        {
            if (item == null) return null;
            Component c = item.GetComponent<TubeKitRound>();
            if (c == null) c = item.GetComponent<TubeKitMagazine>();
            if (c == null) c = item.GetComponent<TubeKitFirearm>();
            if (c == null) c = item.GetComponent<TubeKitGloves>();
            if (c == null) c = item.GetComponent<TubeKitMelee>();
            if (c == null) c = item.GetComponent<TubeKitMuzzleDevice>();
            return c;
        }

        static void OnScene(SceneView sv)
        {
            if (!Shown || Event.current == null || Event.current.type != EventType.Repaint) return;
            try
            {
                var kind = Target();
                if (kind == null || sv == null || sv.camera == null) return;
                if (!StageUtility.IsGameObjectRenderedByCamera(kind.gameObject, sv.camera)) return;
                var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(kind), TemplateSheets.KindOf(kind));
                if (sheet == null) return;
                Draw(kind, sheet, sv.camera);
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        // ------------------------------------------------------------------------------------------------ the states
        /// <summary>What happens to each drawn object of the sheet, by path, as the run time decides it.</summary>
        internal static Dictionary<string, GhostState> States(Component kind, TemplateSheet sheet)
        {
            var states = new Dictionary<string, GhostState>(StringComparer.Ordinal);
            if (kind == null || sheet == null) return states;
            if (kind is TubeKitFirearm gun) Firearm(gun, sheet, states);
            else if (kind is TubeKitMagazine mag) Magazine(mag, sheet, states);
            else if (kind is TubeKitRound round) Round(round, sheet, states);
            return states;
        }

        static IEnumerable<TemplateSheetObject> DrawnObjects(TemplateSheet sheet)
        {
            foreach (var o in sheet.Objects) if (o.Drawn && o.Box != null) yield return o;
        }

        static bool UnderAny(string path, List<string> under)
        {
            foreach (var u in under) if (SheetMath.Under(path, u)) return true;
            return false;
        }

        static List<string> Listed(TemplateSheet sheet, List<string> names)
        {
            var paths = new List<string>();
            if (names != null)
                foreach (var n in names)
                {
                    var o = SheetMath.ByName(sheet, n);
                    if (o != null) paths.Add(o.Path);
                }
            return paths;
        }

        static void Firearm(TubeKitFirearm gun, TemplateSheet sheet, Dictionary<string, GhostState> states)
        {
            var bound = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in gun.GetComponentsInChildren<TubeKitPart>(false))
            {
                if (part.gameObject == gun.gameObject) continue;
                var o = SheetMath.Bound(sheet, part.role, part.objectName);
                if (o != null) bound.Add(o.Path);
            }
            bool frame = bound.Contains("");
            // the objects that own the renderers under them: every role's object and every bound one, the root left out
            var owners = new List<string>();
            foreach (var kv in sheet.Roles) if (kv.Value.Length > 0 && !owners.Contains(kv.Value)) owners.Add(kv.Value);
            foreach (var b in bound) if (b.Length > 0 && !owners.Contains(b)) owners.Add(b);
            var listed = gun.hideTemplate == FirearmHide.Listed ? Listed(sheet, gun.hideTemplateNames) : null;
            foreach (var o in DrawnObjects(sheet))
            {
                string owner = null;
                foreach (var p in owners)
                    if (SheetMath.Under(o.Path, p) && (owner == null || p.Length > owner.Length)) owner = p;
                bool boundOwner = owner == null ? frame : bound.Contains(owner);
                bool hidden = gun.hideTemplate == FirearmHide.All || (gun.hideTemplate == FirearmHide.Bound && boundOwner)
                              || (listed != null && UnderAny(o.Path, listed));
                states[o.Path] = hidden ? (boundOwner ? GhostState.Replaced : GhostState.Hidden) : GhostState.Drawn;
            }
        }

        static bool ItemDraws(Component kind)
        {
            foreach (var mr in kind.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) return true;
            }
            return false;
        }

        static void Magazine(TubeKitMagazine mag, TemplateSheet sheet, Dictionary<string, GhostState> states)
        {
            var sm = sheet.Magazine;
            string follower = sm != null ? sm.Follower : null, spring = sm != null ? sm.Spring : null;
            bool draws = ItemDraws(mag);
            bool keepSpring = mag.spring.set ? mag.spring.value : mag.follower == null;
            var mode = mag.hideTemplate == MagazineHide.Auto ? (draws ? MagazineHide.Body : MagazineHide.None) : mag.hideTemplate;
            var listed = mode == MagazineHide.Listed ? Listed(sheet, mag.hideTemplateNames) : null;
            foreach (var o in DrawnObjects(sheet))
            {
                bool inFollower = SheetMath.Under(o.Path, follower), inSpring = SheetMath.Under(o.Path, spring);
                // the shown rounds stay with the follower and the spring when the body is hidden
                bool shownRound = sm != null && UnderAny(o.Path, sm.ShownRounds);
                GhostState s;
                if (inFollower && mag.follower != null) s = GhostState.Replaced;
                else if (inSpring && !keepSpring) s = GhostState.Hidden;
                else
                    switch (mode)
                    {
                        case MagazineHide.All: s = draws ? GhostState.Replaced : GhostState.Hidden; break;
                        case MagazineHide.Body: s = inFollower || inSpring || shownRound ? GhostState.Drawn : draws ? GhostState.Replaced : GhostState.Hidden; break;
                        case MagazineHide.Listed: s = UnderAny(o.Path, listed) ? GhostState.Hidden : GhostState.Drawn; break;
                        default: s = GhostState.Drawn; break;
                    }
                states[o.Path] = s;
            }
        }

        static void Round(TubeKitRound round, TemplateSheet sheet, Dictionary<string, GhostState> states)
        {
            var sr = sheet.Round;
            bool ownSpent = round.spentNodes != null && round.spentNodes.Exists(g => g != null);
            foreach (var o in DrawnObjects(sheet))
            {
                bool live = sr != null && UnderAny(o.Path, sr.Live), spent = sr != null && UnderAny(o.Path, sr.Spent);
                states[o.Path] = live ? GhostState.Replaced : spent ? (ownSpent ? GhostState.Replaced : GhostState.Drawn) : GhostState.Drawn;
            }
        }

        // ------------------------------------------------------------------------------------------------ drawing
        struct Label
        {
            internal Vector3 World;
            internal string Text;
            internal Color Color;
        }

        static void Draw(Component kind, TemplateSheet sheet, Camera cam)
        {
            var root = kind.transform;
            var rootM = Matrix4x4.TRS(root.position, root.rotation, Vector3.one);
            var states = States(kind, sheet);
            // a gun's points move the template's objects and points first: drawn where the run time puts them
            var gun = kind as TubeKitFirearm;
            var itemPoints = gun != null ? TemplatePlaces.ItemPoints(gun) : null;
            var moved = gun != null ? TemplatePlaces.Move(sheet, itemPoints, TemplatePlaces.Pivots(gun, sheet)) : null;
            // a model of its own layout: the hidden parts nothing moves are left where the sheet has them, far from the
            // model, and drawn so faint that the eye goes to what matters
            var sheetAction = sheet.Point("action");
            bool ownLayout = itemPoints != null && sheetAction != null && itemPoints.TryGetValue("action", out var act)
                             && (act.Pos - SheetMath.V(sheetAction.Pos)).magnitude > 0.005f;
            var pulled = PartPreview.TemplateFor(kind);
            Matrix4x4 PlaceOf(TemplateSheetObject o)
            {
                var place = moved != null && moved.Objects.TryGetValue(o.Path, out var at)
                    ? Matrix4x4.TRS(at.Pos, at.Rot, o.Scale != null ? SheetMath.V(o.Scale) : Vector3.one)
                    : SheetMath.Place(o);
                // the trigger where the hand tool's trigger state puts it
                return pulled != null && pulled.TryGetValue(o.Path, out var move) ? move * place : place;
            }
            var labels = new List<Label>();
            // the real model drawn from the item sheet: the boxes stay as a faint outline of each state
            float boxes = RealSheet(kind) != null ? 0.35f : 1f;
            var oldMatrix = Handles.matrix;
            var oldColor = Handles.color;
            var oldZ = Handles.zTest;
            try
            {
                // the boxes: bright where nothing is in front, faint behind the model
                foreach (var pass in new[] { CompareFunction.LessEqual, CompareFunction.Greater })
                {
                    Handles.zTest = pass;
                    float a = (pass == CompareFunction.LessEqual ? 1f : 0.3f) * boxes;
                    foreach (var o in sheet.Objects)
                    {
                        if (!o.Drawn || o.Box == null || RoundPreview.Moves(kind, o.Path)) continue;
                        var st = states.TryGetValue(o.Path, out var s) ? s : GhostState.Drawn;
                        var c = ColorOf(st);
                        bool faint = ownLayout && st == GhostState.Hidden && !moved.Moved.Contains(o.Path);
                        if (faint && pass != CompareFunction.LessEqual) continue;
                        Handles.color = new Color(c.r, c.g, c.b, c.a * a * (faint ? 0.22f : 1f));
                        Handles.matrix = rootM * PlaceOf(o);
                        Handles.DrawWireCube(SheetMath.V(o.Box.Center), SheetMath.V(o.Box.Size));
                    }
                    if (sheet.Round != null && sheet.Round.LiveBox != null)
                    {
                        Handles.matrix = rootM;
                        Handles.color = new Color(RoundColor.r, RoundColor.g, RoundColor.b, a);
                        Handles.DrawWireCube(SheetMath.V(sheet.Round.LiveBox.Center), SheetMath.V(sheet.Round.LiveBox.Size));
                    }
                }
                Handles.zTest = CompareFunction.Always;
                Handles.matrix = Matrix4x4.identity;

                foreach (var kv in sheet.Points)
                {
                    var m = moved != null && moved.Points.TryGetValue(kv.Key, out var at)
                        ? rootM * Matrix4x4.TRS(at.Pos, at.Rot, Vector3.one)
                        : rootM * SheetMath.Place(kv.Value);
                    var color = kv.Value.Bindable ? PointColor : FixedPoint;
                    var world = m.MultiplyPoint3x4(Vector3.zero);
                    if (itemPoints != null && itemPoints.TryGetValue(kv.Key, out var mine))
                    {
                        // the item's point takes the label, and the template's place in the sheet is a faint mark
                        world = rootM.MultiplyPoint3x4(mine.Pos);
                        var was = rootM.MultiplyPoint3x4(SheetMath.V(kv.Value.Pos));
                        if ((was - world).sqrMagnitude > 0.0005f * 0.0005f)
                        {
                            float r = Mathf.Clamp(HandleUtility.GetHandleSize(was) * 0.02f, 0.0015f, 0.006f);
                            Handles.color = new Color(color.r, color.g, color.b, 0.35f);
                            Handles.DrawWireDisc(was, Camera.current != null ? Camera.current.transform.forward : Vector3.forward, r);
                            Handles.DrawLine(was, world, 1f);
                        }
                    }
                    else Axes(m);
                    bool muzzleMount = kv.Key.StartsWith(TubeKit.Backend.PackageReader.RailPoint, StringComparison.Ordinal)
                                       && TemplatePicks.IsMuzzleMount(sheet, kv.Key.Substring(TubeKit.Backend.PackageReader.RailPoint.Length));
                    labels.Add(new Label { World = world, Text = muzzleMount ? kv.Key + " (muzzle mount)" : kv.Key, Color = color });
                }
                // a melee weapon's blades: each an arrow of its length along its frame's z axis, where the cut runs
                if (sheet.Melee != null)
                    foreach (var b in sheet.Melee.Blades)
                    {
                        var m = rootM * Matrix4x4.TRS(SheetMath.V(b.Pos), SheetMath.Q(b.Rot), Vector3.one);
                        var from = m.MultiplyPoint3x4(Vector3.zero);
                        float len = b.Length.HasValue && b.Length.Value > 0 ? (float)b.Length.Value : 0.1f;
                        var to = m.MultiplyPoint3x4(Vector3.forward * len);
                        Handles.color = PointColor;
                        Handles.DrawLine(from, to, 2f);
                        Handles.DrawWireDisc(to, m.MultiplyVector(Vector3.forward), Mathf.Clamp(len * 0.08f, 0.002f, 0.01f));
                        labels.Add(new Label { World = from, Text = "blade " + b.Index, Color = PointColor });
                    }
                if (sheet.Magazine != null && sheet.Magazine.TopRound != null && kind is TubeKitMagazine mag)
                {
                    var m = rootM * SheetMath.Place(sheet.Magazine.TopRound);
                    Axes(m);
                    labels.Add(new Label { World = m.MultiplyPoint3x4(Vector3.zero), Text = "top round", Color = RoundColor });
                    Stack(mag, sheet, rootM, labels);
                }
                if (sheet.Round != null && sheet.Round.LiveBox != null)
                {
                    var b = sheet.Round.LiveBox;
                    var size = SheetMath.V(b.Size);
                    var top = SheetMath.V(b.Center) + new Vector3(0f, size.y * 0.5f, 0f);
                    labels.Add(new Label
                    {
                        World = rootM.MultiplyPoint3x4(top),
                        Text = "live round " + SheetMath.Mm(size.z) + " x " + SheetMath.Mm(Mathf.Max(size.x, size.y)) + " mm",
                        Color = RoundColor,
                    });
                }
            }
            finally
            {
                Handles.matrix = oldMatrix;
                Handles.color = oldColor;
                Handles.zTest = oldZ;
            }
            Labels(labels, cam);
        }

        static void Axes(Matrix4x4 m)
        {
            var at = m.MultiplyPoint3x4(Vector3.zero);
            float len = Mathf.Clamp(HandleUtility.GetHandleSize(at) * 0.12f, 0.004f, 0.03f);
            Handles.color = Handles.xAxisColor;
            Handles.DrawLine(at, at + m.MultiplyVector(Vector3.right).normalized * len, 2f);
            Handles.color = Handles.yAxisColor;
            Handles.DrawLine(at, at + m.MultiplyVector(Vector3.up).normalized * len, 2f);
            Handles.color = Handles.zAxisColor;
            Handles.DrawLine(at, at + m.MultiplyVector(Vector3.forward).normalized * len, 2f);
        }

        /// <summary>
        /// The line the magazine's rounds stack along, below the top round: straight, then bent forward by the curve. The
        /// item's own stack where it sets one, else the template's numbers. A tick at every round.
        /// </summary>
        static void Stack(TubeKitMagazine mag, TemplateSheet sheet, Matrix4x4 rootM, List<Label> labels)
        {
            // the template's own stack, as the game places its rounds, when the sheet has it and the item keeps it
            if (!mag.ownStack && sheet.Magazine.Stacks.Count > 0)
            {
                Handles.color = RoundColor;
                int lists = 0;
                foreach (var places in sheet.Magazine.Stacks)
                {
                    if (places.Count < 2) continue;
                    var pts = new Vector3[places.Count];
                    for (int k = 0; k < places.Count; k++) pts[k] = rootM.MultiplyPoint3x4(SheetMath.V(places[k].Pos));
                    Handles.DrawAAPolyLine(2f, pts);
                    for (int k = 1; k < pts.Length; k++)
                        Handles.DrawLine(pts[k] + rootM.MultiplyVector(Vector3.left) * 0.003f, pts[k] + rootM.MultiplyVector(Vector3.right) * 0.003f);
                    if (lists++ == 0) labels.Add(new Label { World = pts[pts.Length - 1], Text = "stack", Color = RoundColor });
                }
                if (lists > 0) return;
            }
            double? v;
            float spacing = mag.ownStack && mag.stack != null && mag.stack.spacing.set ? mag.stack.spacing.value
                          : sheet.TryValue("magazine.stack.spacing", out v) && v.HasValue ? (float)v.Value : 0f;
            int count = mag.capacity.set ? mag.capacity.value : sheet.TryValue("magazine.capacity", out v) && v.HasValue ? (int)v.Value : 0;
            float straight = mag.ownStack && mag.stack != null && mag.stack.straight.set ? mag.stack.straight.value
                           : sheet.TryValue("magazine.stack.straight", out v) && v.HasValue ? (float)v.Value : 0f;
            float radius = 0f;
            if (mag.ownStack && mag.stack != null && mag.stack.curve == StackCurve.Radius) radius = mag.stack.curveRadius;
            else if (!(mag.ownStack && mag.stack != null && mag.stack.curve == StackCurve.Straight) && sheet.TryValue("magazine.stack.curveRadius", out v) && v.HasValue)
                radius = (float)v.Value;
            if (!(spacing > 0f) || count < 2) return;
            count = Mathf.Min(count, 200);
            var start = SheetMath.V(sheet.Magazine.TopRound.Pos);
            Vector3 At(float s)
            {
                if (radius <= 0f || s <= straight) return start + Vector3.down * s;
                float a = (s - straight) / radius;
                var bend = start + Vector3.down * straight;
                return bend + Vector3.forward * radius * (1f - Mathf.Cos(a)) + Vector3.down * radius * Mathf.Sin(a);
            }
            float length = spacing * (count - 1);
            int steps = Mathf.Clamp(Mathf.CeilToInt(length / 0.002f), 2, 400);
            var line = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++) line[i] = rootM.MultiplyPoint3x4(At(length * i / steps));
            Handles.color = RoundColor;
            Handles.DrawAAPolyLine(2f, line);
            float tick = 0.003f;
            for (int k = 1; k < count; k++)
            {
                var p = rootM.MultiplyPoint3x4(At(spacing * k));
                Handles.DrawLine(p + rootM.MultiplyVector(Vector3.left) * tick, p + rootM.MultiplyVector(Vector3.right) * tick);
            }
            labels.Add(new Label { World = line[line.Length - 1], Text = "stack, " + count + " rounds", Color = RoundColor });
        }

        static GUIStyle labelStyle;

        /// <summary>The labels in screen space, moved down past each other when they would overlap, with a line back to their point.</summary>
        static void Labels(List<Label> labels, Camera cam)
        {
            if (labels.Count == 0) return;
            if (labelStyle == null) labelStyle = new GUIStyle(EditorStyles.miniLabel) { padding = new RectOffset(3, 3, 1, 1) };
            var items = new List<KeyValuePair<Vector2, Label>>();
            foreach (var l in labels)
            {
                var vp = cam.WorldToViewportPoint(l.World);
                if (vp.z <= 0f) continue;
                items.Add(new KeyValuePair<Vector2, Label>(HandleUtility.WorldToGUIPoint(l.World), l));
            }
            items.Sort((a, b) => a.Key.y.CompareTo(b.Key.y));
            var placed = new List<Rect>();
            Handles.BeginGUI();
            try
            {
                foreach (var kv in items)
                {
                    var p = kv.Key;
                    var size = labelStyle.CalcSize(new GUIContent(kv.Value.Text));
                    var r = new Rect(p.x + 6f, p.y - size.y * 0.5f, size.x, size.y);
                    for (int guard = 0; guard < 60; guard++)
                    {
                        bool hit = false;
                        foreach (var q in placed) if (q.Overlaps(r)) { hit = true; r.y = q.yMax + 1f; break; }
                        if (!hit) break;
                    }
                    placed.Add(r);
                    if (Mathf.Abs(r.center.y - p.y) > size.y * 0.5f)
                    {
                        Handles.color = new Color(kv.Value.Color.r, kv.Value.Color.g, kv.Value.Color.b, 0.6f);
                        Handles.DrawAAPolyLine(1.5f, new Vector3(p.x, p.y, 0f), new Vector3(r.x, r.center.y, 0f));
                    }
                    EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.62f));
                    labelStyle.normal.textColor = kv.Value.Color;
                    GUI.Label(r, kv.Value.Text, labelStyle);
                }
            }
            finally { Handles.EndGUI(); }
        }
    }
}
