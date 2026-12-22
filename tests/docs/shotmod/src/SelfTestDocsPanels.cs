// What the level suites share (SelfTestDocsLevels.cs, SelfTestDocsLevelsUnity.cs): the Hub's sandbox panel shown as a
// player sees it, and the player's feet on a level's own ground.
//   ShowSandboxPanel  the game shows a Hub panel's canvas only while the player's head is in the panel's UIVolume (it
//                     switches the canvas off otherwise: the first trial's "Canvas (off)/GridScreen is switched off").
//                     The player is put where a player stands to use it, as docs-campaigns does for the Facility panel
//                     (tests\campaigns\mod: StandAtPanel), and the panel goes to its grid with its own ReturnToGrid
//   Feet              the player's feet (the Player's own position, as TubeKit's generated level test reads it,
//                     SelfTestLevels.cs.txt) and the collider of the level under them. The first trial measured from 2 m
//                     above the camera rig against every collider, and hit the player's own body 0.56 m up
// Copied from TubeKit's test mods, not TubeKit API. Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsPanels
    {
        /// <summary>
        /// the sandbox panel above a grid item, shown: the player stands at it, its canvas is on and faded in, and it is
        /// on its grid page. done gets the grid page, or null with a failed check that says why
        /// </summary>
        internal static IEnumerator ShowSandboxPanel(SelfTestRun run, GameObject gridItem, Action<RectTransform> done)
        {
            var panel = gridItem != null ? gridItem.GetComponentInParent<SandboxPanel>(true) : null;
            if (!run.Check("the sandbox panel is found above the level's tile", panel != null)) { done(null); yield break; }
            for (var t = panel.transform; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            yield return null;

            UIVolume uv = null;
            foreach (var v in UnityEngine.Object.FindObjectsByType<UIVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var c = Docs.F(v, "canvas") as Canvas;
                if (c != null && (panel.transform.IsChildOf(c.transform) || c.transform.IsChildOf(panel.transform) || gridItem.transform.IsChildOf(c.transform))) { uv = v; break; }
            }
            if (!run.Check("the sandbox panel has the game's UIVolume that shows it to a player standing at it", uv != null)) { done(null); yield break; }
            var vol = uv.GetComponent<Volume>();
            var group = Docs.F(uv, "canvasGroup") as CanvasGroup;
            var target = vol.transform.TransformPoint(vol.shape == Volume.Shape.Box ? vol.boxBounds.center : vol.shapeCenter);
            var p = Singleton<Player>.I;
            var offset = p.Head.position - p.transform.position;
            var face = Vector3.ProjectOnPlane(panel.transform.position - target, Vector3.up);
            if (face.sqrMagnitude < 1e-4f) face = panel.transform.forward;
            try { p.Teleport(target - offset, face.normalized); } catch (Exception e) { run.Log("Teleport: " + e.Message); }
            float t0 = Time.realtimeSinceStartup;
            while (!(uv.canvasActive && (group == null || group.alpha > 0.99f)) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            try { panel.ReturnToGrid(); } catch (Exception e) { run.Log("ReturnToGrid: " + e.Message); }
            for (int i = 0; i < 10; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            var grid = (Docs.F(panel, "_gridPage") as GameObject)?.transform as RectTransform;
            bool shown = uv.canvasActive && (group == null || group.alpha > 0.99f) && grid != null && grid.gameObject.activeInHierarchy && gridItem.activeInHierarchy;
            run.Check("the sandbox panel is drawn, on its grid page, with the level's tile", shown,
                      $"canvas {(uv.canvasActive ? "on" : "off")}, alpha {(group != null ? group.alpha.ToString("F2") : "no group")}, " +
                      $"grid {(grid == null ? "none" : grid.gameObject.activeInHierarchy ? "shown" : "off")}, tile {(gridItem.activeInHierarchy ? "shown" : "off")}");
            done(shown ? grid : null);
        }

        /// <summary>
        /// the sky in the picture just taken, 40 px below its top middle, against the sky the level asks for, per channel
        /// within 24 of 255, TubeKit's levels-package suite's SkyTolerance (the seventh trial drew Yard's sky 3 apart, the
        /// dusk's 9 apart). The first trial drew (35, 67, 121) for both Yard's light blue and the dusk's orange: Unity's
        /// default camera background, which the self-test camera drew instead of the head camera's sky
        /// </summary>
        internal static void CheckSky(SelfTestRun run, string picture, Color32 want)
        {
            string file = System.IO.Path.Combine(run.OutputFolder ?? "", run.Suite + "_" + picture + ".png");
            Texture2D tex = null;
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!System.IO.File.Exists(file) || !tex.LoadImage(System.IO.File.ReadAllBytes(file))) { run.Check("the drawn sky is the level's color", false, "no picture " + file); return; }
                Color32 got = tex.GetPixel(tex.width / 2, tex.height - 1 - 40);
                int d = Mathf.Max(Mathf.Abs(got.r - want.r), Mathf.Abs(got.g - want.g), Mathf.Abs(got.b - want.b));
                run.Check("the drawn sky is the level's color", d <= 24, $"drawn ({got.r}, {got.g}, {got.b}), asked ({want.r}, {want.g}, {want.b}), {d} apart, at most 24");
            }
            catch (Exception e) { run.Check("the drawn sky is the level's color", false, e.GetType().Name + ": " + e.Message); }
            finally { if (tex != null) UnityEngine.Object.Destroy(tex); }
        }

        /// <summary>the level's root object: TubeKit names it after the level (as SelfTestLevels.cs.txt finds it)</summary>
        internal static GameObject LevelRoot(string name)
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.scene.IsValid() && go.transform.parent == null && go.name == name && go.activeInHierarchy) return go;
            return null;
        }

        /// <summary>the player's feet, and the level's collider under them within 5 cm (null when there is none)</summary>
        internal static Vector3 Feet(GameObject root, out Collider ground)
        {
            ground = null;
            var p = Singleton<Player>.I;
            var feet = p != null ? p.transform.position : Vector3.zero;
            if (root == null) return feet;
            foreach (var h in Physics.RaycastAll(feet + Vector3.up * 0.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (h.collider.transform.IsChildOf(root.transform) && Mathf.Abs(feet.y - h.point.y) < 0.05f) { ground = h.collider; break; }
            return feet;
        }
    }
}
