// The hand drawn in the Scene view on the selected TubeKit Hand Shapes' grab point: the hand sheet's model posed by the
// joints, skinned on the processor each time it is drawn (as cheap as a drag needs). Solid, it is drawn with the
// model's own materials and maps (HandMeshBuild.MakeMaterial) through the render pipeline, lit as the scene is: it is
// handed to the Scene view's camera before the camera draws. See-through, or without the maps, it is drawn after the
// scene in the model's colors, lit from the view. Then the handles. Unity's own move and turn handles are hidden while
// the hand's are shown.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    [InitializeOnLoad]
    internal static class HandView
    {
        sealed class Drawn
        {
            internal Mesh Mesh;
            internal V3[] Pos, Nrm;
            internal Vector3[] Verts, Normals;
            internal Color32[] Colors;
            internal Color[] Base;
            internal int Subs;
        }

        static readonly Dictionary<string, Drawn> drawn = new Dictionary<string, Drawn>();
        // per model and hand: its materials with their maps, or null when one of them could not be made
        static readonly Dictionary<string, Material[]> looks = new Dictionary<string, Material[]>();
        static Material flat;
        static bool hidTools;

        static HandView()
        {
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
            SceneView.duringSceneGui -= OnScene;
            SceneView.duringSceneGui += OnScene;
            Undo.undoRedoPerformed -= SceneView.RepaintAll;
            Undo.undoRedoPerformed += SceneView.RepaintAll;
            Selection.selectionChanged -= OnSelection;
            Selection.selectionChanged += OnSelection;
            AssemblyReloadEvents.beforeAssemblyReload -= Free;
            AssemblyReloadEvents.beforeAssemblyReload += Free;
            HandSheets.Cleared -= FreeLooks;
            HandSheets.Cleared += FreeLooks;
        }

        /// <summary>The selected TubeKit Hand Shapes in a scene or in prefab mode, or null.</summary>
        internal static TubeKitHandShapes Target()
        {
            var go = Selection.activeGameObject;
            if (go == null || EditorUtility.IsPersistent(go)) return null;
            var c = go.GetComponent<TubeKitHandShapes>();
            return c != null && c.isActiveAndEnabled ? c : null;
        }

        static TubeKitHandShapes lastTarget;

        static void OnSelection()
        {
            var t = Target();
            if (t == null) ShowTools();
            // what was picked on the hand stays picked while the same hand shapes stay selected
            if (t != lastTarget) HandHandles.Forget();
            lastTarget = t;
            SceneView.RepaintAll();
        }

        static void HideTools()
        {
            if (!hidTools) { hidTools = true; Tools.hidden = true; }
        }

        static void ShowTools()
        {
            if (hidTools) { hidTools = false; Tools.hidden = false; }
        }

        static void Free()
        {
            ShowTools();
            foreach (var d in drawn.Values) if (d.Mesh != null) UnityEngine.Object.DestroyImmediate(d.Mesh);
            drawn.Clear();
            FreeLooks();
            if (flat != null) UnityEngine.Object.DestroyImmediate(flat);
            flat = null;
        }

        static void FreeLooks()
        {
            foreach (var mats in looks.Values)
            {
                if (mats == null) continue;
                foreach (var m in mats)
                {
                    if (m == null) continue;
                    foreach (var name in m.GetTexturePropertyNames())
                    {
                        var t = m.GetTexture(name);
                        if (t != null && !EditorUtility.IsPersistent(t)) UnityEngine.Object.DestroyImmediate(t);
                    }
                    UnityEngine.Object.DestroyImmediate(m);
                }
            }
            looks.Clear();
        }

        /// <summary>The context when the selected hand shapes are drawn in this view, else null.</summary>
        static HandContext Context(SceneView sv)
        {
            var c = Target();
            if (c == null || sv == null || sv.camera == null) return null;
            if (!StageUtility.IsGameObjectRenderedByCamera(c.gameObject, sv.camera)) return null;
            var ctx = HandContext.Of(c);
            return ctx.Ready ? ctx : null;
        }

        /// <summary>Before the camera draws: the solid hands with their own materials, so the pipeline lights them.</summary>
        static void BeforeScene(SceneView sv)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || HandTool.SeeThrough) return;
            try
            {
                var ctx = Context(sv);
                if (ctx == null) return;
                foreach (bool left in new[] { false, true })
                {
                    if (!HandTool.Visible(left)) continue;
                    var mats = Look(ctx, left, out var d);
                    if (mats == null) continue;
                    Pose(ctx, left, d);
                    for (int s = 0; s < d.Subs && s < mats.Length; s++)
                        Graphics.DrawMesh(d.Mesh, Matrix4x4.identity, mats[s], 0, sv.camera, s);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        static void OnScene(SceneView sv)
        {
            try
            {
                var target = Target();
                if (target == null) { ShowTools(); return; }
                var ctx = Context(sv);
                if (ctx == null)
                {
                    // Unity's handles come back while the hand cannot be drawn
                    if (!Ui.Try(() => HandContext.Of(target).Ready, false)) ShowTools();
                    return;
                }
                HideTools();
                HandHandles.Begin();
                foreach (bool left in new[] { false, true })
                {
                    if (!HandTool.Visible(left)) continue;
                    var pose = HandTool.Drawn(ctx, left);
                    var world = pose.World(ctx.Place);
                    if (Event.current.type == EventType.Repaint && (HandTool.SeeThrough || Look(ctx, left, out _) == null)) Flat(ctx, left, world, sv.camera);
                    HandHandles.Do(ctx, left, pose, world);
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        // ------------------------------------------------------------------------------------------------ the model
        static HandSkin Skin(HandContext ctx, bool left, out string key, out HandModelSkins model, out HandSheetHand hand)
        {
            string id = HandTool.ModelFor(ctx.Sheet, left);
            model = HandSheets.Model(ctx.Sheet, id);
            var entry = ctx.Sheet.Model(id);
            hand = entry == null ? null : left ? entry.Left : entry.Right;
            key = HandSheets.Folder + "|" + id + (left ? "|L" : "|R");
            return model != null ? model.Skin(left) : null;
        }

        /// <summary>The materials of a hand's model with their maps, and its mesh. Null when a material has no map or cannot be made.</summary>
        static Material[] Look(HandContext ctx, bool left, out Drawn d)
        {
            d = null;
            var skin = Skin(ctx, left, out string key, out var model, out var hand);
            if (skin == null || hand == null || skin.Uvs == null) return null;
            d = Mesh(key, skin, model.Colors(left));
            if (looks.TryGetValue(key, out var mats)) return mats;
            mats = new Material[hand.Materials.Count];
            for (int s = 0; s < mats.Length && mats != null; s++)
            {
                var m = hand.Materials[s];
                Material made = null;
                if (m != null && !string.IsNullOrEmpty(m.BaseMap)) made = Ui.Try(() => HandMeshBuild.MakeMaterial(m, HandSheets.Folder), null);
                if (made == null || Map(made) == null)
                {
                    if (made != null) UnityEngine.Object.DestroyImmediate(made);
                    for (int k = 0; k < s; k++) UnityEngine.Object.DestroyImmediate(mats[k]);
                    mats = null;
                    break;
                }
                made.hideFlags = HideFlags.HideAndDontSave;
                foreach (var name in made.GetTexturePropertyNames())
                {
                    var t = made.GetTexture(name);
                    if (t != null) t.hideFlags = HideFlags.HideAndDontSave;
                }
                mats[s] = made;
            }
            if (mats != null && mats.Length < d.Subs) mats = null;
            looks[key] = mats;
            return mats;
        }

        static Texture Map(Material m) =>
            m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;

        /// <summary>Poses a hand's mesh: vertices and normals for these joints.</summary>
        static void Pose(HandContext ctx, bool left, Drawn d)
        {
            var skin = Skin(ctx, left, out _, out _, out _);
            var world = HandTool.Drawn(ctx, left).World(ctx.Place);
            Pose(skin, d, world);
        }

        static void Pose(HandSkin skin, Drawn d, Frame[] world)
        {
            skin.Pose(world, d.Pos, skin.Normals != null ? d.Nrm : null);
            for (int i = 0; i < d.Verts.Length; i++) d.Verts[i] = HandContext.Vec(d.Pos[i]);
            d.Mesh.vertices = d.Verts;
            if (skin.Normals != null)
            {
                for (int i = 0; i < d.Normals.Length; i++) d.Normals[i] = HandContext.Vec(d.Nrm[i]);
                d.Mesh.normals = d.Normals;
            }
            else
            {
                d.Mesh.RecalculateNormals();
                var n = d.Mesh.normals;
                for (int i = 0; i < n.Length; i++) d.Nrm[i] = HandContext.V(n[i]);
            }
            d.Mesh.RecalculateBounds();
        }

        static Drawn Mesh(string key, HandSkin skin, float[][] colors)
        {
            if (drawn.TryGetValue(key, out var d) && d.Mesh != null && d.Verts.Length == skin.Count) return d;
            int n = skin.Count;
            d = new Drawn
            {
                Mesh = new Mesh { name = "TubeKit Hand", hideFlags = HideFlags.HideAndDontSave },
                Pos = new V3[n], Nrm = new V3[n], Verts = new Vector3[n], Normals = new Vector3[n], Colors = new Color32[n], Base = new Color[n],
                Subs = Math.Max(1, skin.SubStart.Length),
            };
            d.Mesh.MarkDynamic();
            if (n > 65535) d.Mesh.indexFormat = IndexFormat.UInt32;
            for (int i = 0; i < n; i++)
            {
                d.Base[i] = new Color(0.8f, 0.8f, 0.8f, 1f);
                d.Verts[i] = HandContext.Vec(skin.Bind[i]);
            }
            if (colors != null)
                for (int s = 0; s < skin.SubStart.Length && s < colors.Length; s++)
                    for (int k = 0; k < skin.SubCount[s]; k++)
                    {
                        var c = colors[s];
                        d.Base[skin.Triangles[skin.SubStart[s] + k]] = new Color(c[0], c[1], c[2], 1f);
                    }
            d.Mesh.vertices = d.Verts;
            if (skin.Uvs != null && skin.Uvs.Length >= n * 2)
            {
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++) uv[i] = new Vector2(skin.Uvs[i * 2], skin.Uvs[i * 2 + 1]);
                d.Mesh.uv = uv;
            }
            d.Mesh.subMeshCount = d.Subs;
            if (skin.SubStart.Length == 0) d.Mesh.SetTriangles(skin.Triangles, 0, false);
            for (int s = 0; s < skin.SubStart.Length; s++)
            {
                var t = new int[skin.SubCount[s]];
                Array.Copy(skin.Triangles, skin.SubStart[s], t, 0, t.Length);
                d.Mesh.SetTriangles(t, s, false);
            }
            drawn[key] = d;
            return d;
        }

        // ------------------------------------------------------------------------------------------------ flat
        static Material Flat()
        {
            if (flat != null) return flat;
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return null;
            flat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return flat;
        }

        static void Set(Material m, string name, int v)
        {
            if (m.HasProperty(name)) m.SetInt(name, v);
        }

        /// <summary>A hand in its model's colors, lit from the view: faces toward the eye bright, side on darker.</summary>
        static void Flat(HandContext ctx, bool left, Frame[] world, Camera cam)
        {
            var skin = Skin(ctx, left, out string key, out var model, out _);
            if (skin == null) { Bones(world); return; }
            var d = Mesh(key, skin, model.Colors(left));
            Pose(skin, d, world);
            var fwd = HandContext.V(cam.transform.forward);
            for (int i = 0; i < d.Colors.Length; i++)
            {
                float s = 0.38f + 0.62f * Mathf.Abs((float)V3.Dot(d.Nrm[i], fwd));
                var b = d.Base[i];
                d.Colors[i] = new Color(b.r * s, b.g * s, b.b * s, 1f);
            }
            d.Mesh.colors32 = d.Colors;
            var mat = Flat();
            if (mat == null) { Bones(world); return; }
            bool see = HandTool.SeeThrough;
            Set(mat, "_SrcBlend", (int)BlendMode.SrcAlpha);
            Set(mat, "_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            Set(mat, "_Cull", (int)CullMode.Back);
            Set(mat, "_ZWrite", see ? 0 : 1);
            Set(mat, "_ZTest", (int)CompareFunction.LessEqual);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(1f, 1f, 1f, see ? 0.38f : 1f));
            mat.SetPass(0);
            for (int s = 0; s < d.Subs; s++) Graphics.DrawMeshNow(d.Mesh, Matrix4x4.identity, s);
        }

        /// <summary>Without a model: the bones as lines.</summary>
        static void Bones(Frame[] world)
        {
            Handles.color = new Color(0.95f, 0.8f, 0.65f);
            for (int i = 0; i < world.Length; i++)
            {
                int p = TubeKit.Backend.HandJoints.Parents[i];
                if (p < 0) continue;
                Handles.DrawLine(HandContext.Vec(world[p].P), HandContext.Vec(world[i].P), 2f);
            }
        }
    }
}
