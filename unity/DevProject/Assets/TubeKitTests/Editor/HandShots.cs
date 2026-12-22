// The pictures Batch.Screenshots takes of the hand tool: the TubeKit Hand Shapes inspector, and the Scene view with the
// hand on the starter pistol's main grip, bare and gloved, with a finger's rings, with the fingertip handles close up,
// and with the wrist's handles. The hand sheet comes from -tkHands <folder>, or TubeKit's made-up sheet
// (tests\hands\vectors) when it is not given. A sheet is never copied into the project. The pistol is a copy in the
// scene, set apart from the other pictures' copies, found again by its name after Unity reloads its scripts.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class HandShots
    {
        const string CopyName = "Hand Shot Pistol";
        static readonly Vector3 Apart = new Vector3(5f, 0f, 0f);

        /// <summary>-tkHands, or the made-up sheet of the repository.</summary>
        internal static string HandFolder()
        {
            string given = Cli.Get("-tkHands");
            if (!string.IsNullOrEmpty(given)) return Path.GetFullPath(given);
            return Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "hands", "vectors"));
        }

        /// <summary>The pistol's copy in the scene with a TubeKit Hand Shapes on its main grip, made once.</summary>
        static TubeKitHandShapes Copy(GameObject pistol)
        {
            if (HandSheets.FolderOverride != HandFolder()) HandSheets.FolderOverride = HandFolder();
            var go = GameObject.Find(CopyName);
            if (go == null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(pistol);
                go.name = CopyName;
                go.transform.position = Apart;
                go.transform.rotation = Quaternion.identity;
            }
            var gun = go.GetComponent<TubeKitFirearm>();
            var c = go.GetComponentInChildren<TubeKitHandShapes>(true);
            if (c == null) c = HandMenus.AddFor(gun, null);
            return c;
        }

        /// <summary>The inspector of the pistol's hand shapes, in a Properties window of its own.</summary>
        internal static EditorWindow Inspector(GameObject pistol, int w, int h)
        {
            var c = Copy(pistol);
            Look(HandTool.Worn, HandsShown.Right, -1, false);
            Selection.activeGameObject = c.gameObject;
            Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.PropertyEditor");
            var before = new HashSet<UnityEngine.Object>(Resources.FindObjectsOfTypeAll(type));
            EditorUtility.OpenPropertyEditor(c);
            EditorWindow got = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(type))
                if (!before.Contains(o) && o.GetType() == type) got = (EditorWindow)o;
            if (got == null) return null;
            got.position = new Rect(60, 60, w, h);
            got.Focus();
            got.Repaint();
            return got;
        }

        static void Look(string model, HandsShown shown, int ringsOn, bool wrist)
        {
            HandTool.ModelChoice = model;
            HandTool.Shown = shown;
            HandTool.SeeThrough = false;
            HandHandles.Forget();
            if (ringsOn >= 0) HandHandles.Show(ringsOn, false);
            HandHandles.ShowWrist(wrist, false);
        }

        /// <summary>A glove of the sheet: the gloves worn when there are some, else the first glove model.</summary>
        static string Glove()
        {
            var r = HandSheets.Sheet();
            if (r == null || r.Value == null) return HandTool.Worn;
            foreach (var m in r.Value.Models) if (!m.Bare && m.Worn != null) return HandTool.Worn;
            foreach (var m in r.Value.Models) if (!m.Bare) return m.Id;
            return HandTool.Worn;
        }

        /// <summary>
        /// The Scene view on the pistol with its hand: bare or gloved (glove), the index finger's rings (rings), the
        /// wrist's handles (wrist), framed on the hand and the grip, or close on the fingertips (close).
        /// </summary>
        internal static EditorWindow Scene(GameObject pistol, bool glove, bool rings, bool wrist, bool close)
        {
            var c = Copy(pistol);
            Look(glove ? Glove() : HandTool.Bare, HandsShown.Right, rings ? 1 : -1, wrist);
            Selection.activeGameObject = c.gameObject;
            var sv = EditorWindow.GetWindow<SceneView>();
            sv.Focus();
            sv.drawGizmos = true;
            var ctx = HandContext.Of(c);
            var b = new Bounds(c.transform.position, Vector3.one * 0.05f);
            if (ctx.Ready)
            {
                var world = HandTool.Drawn(ctx, false).World(ctx.Place);
                var tips = new Bounds(HandContext.Vec(world[HandJoints.Wrist].P), Vector3.zero);
                foreach (var f in HandFinger.All) tips.Encapsulate(HandContext.Vec(world[f.Tip].P));
                if (close) b = tips;
                else
                {
                    b = tips;
                    foreach (var r in c.transform.root.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                }
            }
            else foreach (var r in c.transform.root.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            sv.rotation = close ? Quaternion.Euler(10f, -110f, 0f) : Quaternion.Euler(12f, -70f, 0f);
            sv.Frame(b, true);
            SceneView.RepaintAll();
            return sv;
        }

        /// <summary>
        /// The Scene view close on the gloved hand with one thing picked: the index finger's middle joint with Unity's
        /// three rings (tip false), or the index fingertip with Unity's three arrows (tip true), in the joint's own frame.
        /// </summary>
        /// <summary>
        /// The Scene view close on the gloved hand after a Ctrl drag of the index fingertip: set down on the gun's
        /// surface under the camera's middle, nearest the tip, with the mark where it found it.
        /// </summary>
        internal static EditorWindow Snap(GameObject pistol)
        {
            var sv = (SceneView)Scene(pistol, true, false, false, false);
            var c = GameObject.Find(CopyName).GetComponentInChildren<TubeKitHandShapes>(true);
            var ctx = HandContext.Of(c);
            if (!ctx.Ready) return sv;
            var tip = HandContext.Vec(HandTool.Drawn(ctx, false).World(ctx.Place)[HandFinger.All[1].Tip].P);
            // from the camera's side, through a point a little in front of the tip, so the ray meets the gun near it
            var from = sv.camera != null ? sv.camera.transform.position : tip + Vector3.right * 0.3f;
            bool hit = HandHandles.SnapFor(ctx, false, 1, from, (tip - from).normalized);
            if (!hit) HandHandles.SnapFor(ctx, false, 1, tip + Vector3.right * 0.3f, Vector3.left);
            HandHandles.Show(1, false);
            SceneView.RepaintAll();
            return sv;
        }

        internal static EditorWindow Picked(GameObject pistol, bool tip)
        {
            var sv = Scene(pistol, true, false, false, true);
            Tools.pivotRotation = PivotRotation.Local;
            if (tip) HandHandles.PickTip(1, false);
            else HandHandles.PickJoint(HandJoints.IndexOf("index3"), false);
            SceneView.RepaintAll();
            return sv;
        }
    }
}
