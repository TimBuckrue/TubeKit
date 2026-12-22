// Suite "docs-levels": My Mod's level and the Hub's sandbox panel (code-sandbox-level.md, code-first-start-task.md).
//   level_tile    the Hub's sandbox panel, its grid with My Range's tile after the game's levels
//   task_tile     the same grid, scrolled to its end, with the tile "My Mod preparing, please wait..." last: the
//                 tile a task with that HubTileText shows, made here with mod.Levels.ShowPreparingTile, the same tile,
//                 without the ten seconds of work
//   level_inside  My Range from beside its start point, at standing eye height, along the row of posts
// The panel pictures are taken straight on at the panel's grid page, with the player standing at the panel so the game
// shows it (DocsPanels.ShowSandboxPanel): the game switches a Hub panel's canvas off while the player is away from it.
// The floor is the level's own under the Player's feet (DocsPanels.Feet). Left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsLevels
    {
        const string GridItemPrefix = "TubeKit level: ", TileName = "TubeKit preparing tile";

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            var my = MyModPlugin.I != null ? MyModPlugin.I.Mod : null;
            var level = MyLevel.Level;
            if (!run.Check("My Range is registered", my != null && level != null)) yield break;
            run.Check("My Range is listed", level.Status.IsAvailable, level.Status.ToString());

            run.Stage("My Range's tile in the sandbox panel", 60f);
            GameObject item = null;
            float t0 = Time.realtimeSinceStartup;
            while (item == null && Time.realtimeSinceStartup - t0 < 10f) { item = Named(GridItemPrefix + level.ContentId).FirstOrDefault(g => g.activeSelf); if (item == null) yield return null; }
            if (!run.Check("My Range has a tile in the panel's grid", item != null)) yield break;
            var texts = item.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).ToList();
            run.Check("the tile says My Range and Sandbox Scene", texts.Contains("My Range") && texts.Contains("Sandbox Scene"), string.Join(" | ", texts));
            RectTransform grid = null;
            yield return DocsPanels.ShowSandboxPanel(run, item, g => grid = g);
            if (grid != null)
            {
                yield return Docs.ScreenPicture(run, "level_tile", grid);
                var name = item.GetComponentsInChildren<TMPro.TMP_Text>(false).FirstOrDefault(t => t.text == "My Range");
                int px = name != null ? run.PixelsIn(name) : -1;
                run.Check("the picture shows the tile's name", px > 15, $"{px} pixels stand out");
            }

            run.Stage("a task's tile in the sandbox panel", 60f);
            var tile = my.Levels.ShowPreparingTile("My Mod preparing,\nplease wait...");
            GameObject copy = null;
            t0 = Time.realtimeSinceStartup;
            while (copy == null && Time.realtimeSinceStartup - t0 < 5f) { copy = Named(TileName).FirstOrDefault(g => g.activeInHierarchy); if (copy == null) yield return null; }
            run.Check("the tile is in the panel's grid, last", copy != null && copy.transform.GetSiblingIndex() == copy.transform.parent.childCount - 1);
            for (int i = 0; i < 10; i++) yield return null;
            // the tile is the grid's seventh, below the six of the level_tile picture: the grid is scrolled to its end
            // (the trial-7 picture showed only its top edge)
            var scroll = copy != null ? copy.GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
            if (scroll != null) { scroll.StopMovement(); scroll.verticalNormalizedPosition = 0f; }
            for (int i = 0; i < 10; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            run.Check("the tile is in view, whole", copy != null && Whole(copy.transform as RectTransform, scroll != null ? scroll.viewport ?? scroll.transform as RectTransform : grid),
                      scroll != null ? "the grid scrolled to its end" : "no ScrollRect above the tile");
            if (grid != null) yield return Docs.ScreenPicture(run, "task_tile", grid);
            tile.Remove();

            run.Stage("inside My Range", 360f);
            yield return run.LoadLevel(level.ContentId, 300f);
            t0 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return run.WaitGame(2f);
            if (!run.Check("My Range is built", level.IsBuilt && level.FailReason == null, level.FailReason ?? "")) yield break;
            Docs.Player(out var head, out var forward);
            var root = DocsPanels.LevelRoot("My Range");
            var feet = DocsPanels.Feet(root, out var ground);
            run.Check("the player stands on the field", ground != null, ground != null ? $"on {ground.name}, feet at {feet.y:F2} m" : $"no ground of My Range under the feet at {feet}");
            var eye = feet + Vector3.up * 1.65f;
            // toward the row of posts, as the spawn faces: the head of a run without a headset keeps the way it faced in
            // the Hub (trial 7 looked away from the posts, at an empty field)
            var first = (root != null ? root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Post 0") : null)
                        ?? Named("Post 0").Select(g => g.transform).FirstOrDefault();
            var toPosts = first != null ? Vector3.ProjectOnPlane(first.position - eye, Vector3.up) : Vector3.zero;
            run.Check("the row of posts is found", first != null && toPosts.sqrMagnitude > 0.01f,
                      first != null ? $"Post 0 {toPosts.magnitude:F1} m ahead" : "no Post 0 under My Range");
            if (toPosts.sqrMagnitude > 0.01f) forward = toPosts.normalized;
            // straight down the row the posts hide behind the first one (v1 run 1: one post): the picture is taken 2.5 m
            // to the right of the start, toward the row 25 m past its first post, so the row goes off into the distance
            // and the sandbox VendO at the left of the start stays out of the picture
            var second = (root != null ? root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Post 1") : null)
                         ?? Named("Post 1").Select(g => g.transform).FirstOrDefault();
            var row = first != null && second != null ? Vector3.ProjectOnPlane(second.position - first.position, Vector3.up) : forward;
            if (row.sqrMagnitude < 0.01f) row = forward;
            row = row.normalized;
            var from = eye + Vector3.Cross(Vector3.up, row) * 2.5f;
            var at = first != null ? new Vector3(first.position.x, feet.y + 0.5f, first.position.z) + row * 25f : eye + forward * 20f + Vector3.down * 1.2f;
            yield return run.Picture("level_inside", from, at, 60f);
            Docs.Bright(run, "level_inside");
            yield return run.ReturnToHub();
        }

        /// <summary>every corner of r inside area, give or take a pixel's worth</summary>
        static bool Whole(RectTransform r, RectTransform area)
        {
            if (r == null || area == null) return false;
            var a = new Vector3[4];
            var b = new Vector3[4];
            r.GetWorldCorners(a);
            area.GetWorldCorners(b);
            foreach (var c in a)
            {
                var l = area.InverseTransformPoint(c);
                var lo = area.InverseTransformPoint(b[0]);
                var hi = area.InverseTransformPoint(b[2]);
                if (l.x < lo.x - 1f || l.x > hi.x + 1f || l.y < lo.y - 1f || l.y > hi.y + 1f) return false;
            }
            return true;
        }

        static List<GameObject> Named(string name)
        {
            var list = new List<GameObject>();
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.scene.IsValid() && go.name == name) list.Add(go);
            return list;
        }
    }
}
