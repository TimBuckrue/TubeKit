// Suite "docs-start": the pictures of the first mod (start-first-mod.md steps 15 to 18, item-vendo-entry.md). In the
// Indoor Range, as the reader does it, through the VendO's own buttons:
//   vendo_first_page  the VendO's first page, VENDOS: the app buttons SPAWNR, HIFIVR, CONFIGUR, WIENRPEDIA, RECYCLR
//   spawnr_folders    SPAWNR open in its folder view: the folder tiles, Tools and Toys among them (folders and items
//                     share one scrolling grid, folders first)
//   crate_listed      Tools and Toys open, its grid shown where the Crate's tile is
//   crate_in_vendo    the Crate's page, opened by a press of its tile: its name, its picture, and Spawn
//   crate_spawned     the Crate where the page's Spawn put it, after it landed
// The log names every button on each screen with its place (fractions of the screen), and the Crate's row in the
// grid, for the page's steps. A failed check saves docs-start_failed_<stage>.png. Left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.VendOS.ItemSpawner;
using TMPro;
using TubeKit;
using UnityEngine;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitDocsShots
{
    internal static class DocsStart
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("loading the Indoor Range", 480f);
            yield return run.WaitForHub();
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            run.Stage("the item spawner", 120f);
            var crate = Docs.Def("Crate");
            var s = Docs.RangeSpawner();
            if (!run.Check("the Rail Kit's Crate is an item of the game, and the range has a VendO", crate != null && s != null,
                           $"Crate {(crate != null ? "there" : "not there (the item package did not load: see the log)")}, VendO {(s != null ? s.VendOS.name : "none")}")) yield break;
            var spawner = Docs.Spawner(crate);
            var v = s.VendOS;

            // 1. the VendO's first page, and the button that opens the item spawner on it, pressed as the player does
            try { v.NavigateHome(); } catch (Exception e) { run.Log("home: " + e.Message); }
            for (int i = 0; i < 10; i++) yield return null;
            Docs.Describe(run, v, "on its first page");
            yield return Docs.VendoPicture(run, "vendo_first_page", v);
            // the first page's app buttons (AppLauncher) are pictures of the apps' names, without text: SPAWNR is the one
            // whose app is the item spawner
            var launchers = v.GetComponentsInChildren<Footlong.VendOS.Home.AppLauncher>(true).Where(l => l != null && l.isActiveAndEnabled).ToList();
            run.Log("the first page's app buttons: " + string.Join(", ", launchers.Select(l => (Docs.F(l, "_app") as Footlong.VendOS.App)?.AppName ?? "none")));
            var launcher = launchers.FirstOrDefault(l => ReferenceEquals(Docs.F(l, "_app"), s));
            var open = launcher != null ? launcher.GetComponent<UnityEngine.UI.Button>() : null;
            run.Check("the first page has the item spawner's button (drawn SPAWNR)", open != null, $"{launchers.Count} app button(s)");
            if (open == null) { yield return Docs.FailedPicture(run, v, "first_page"); yield break; }
            try { open.onClick.Invoke(); } catch (Exception e) { run.Log("pressing it: " + e.Message); }
            // 2. SPAWNR's folders, found by what is drawn: the tile whose text reads Tools and Toys
            TMP_Text tools = null;
            yield return WaitText(v, "Tools and Toys", 20f, t => tools = t);
            DumpTree(run, v, "on reaching SPAWNR");
            if (!run.Check("the text Tools and Toys is shown on the VendO's screen", tools != null, v.CurrentApp != null ? "app " + v.CurrentApp.AppName : "no app"))
            { yield return Docs.FailedPicture(run, v, "item_spawner"); yield break; }
            Docs.Describe(run, v, "in SPAWNR's folders");
            yield return Docs.VendoPicture(run, "spawnr_folders", v);
            string how = PressText(tools);
            if (!run.Check("a press of the tile Tools and Toys", how.StartsWith("pressed", StringComparison.Ordinal), how))
            { yield return Docs.FailedPicture(run, v, "tools_and_toys"); yield break; }
            run.Log("Tools and Toys " + how);

            // 3. the Crate's tile in Tools and Toys, scrolled to when it is not in view
            run.Stage("the Crate in Tools and Toys", 90f);
            for (int i = 0; i < 15; i++) yield return null;
            TMP_Text crateText = null;
            string where = null;
            yield return FindTile(v, "Crate", (t, w) => { crateText = t; where = w; });
            DumpTree(run, v, "in Tools and Toys");
            if (!run.Check("the Crate's tile shows in Tools and Toys", crateText != null, where))
            { yield return Docs.FailedPicture(run, v, "crate_tile"); yield break; }
            run.Log("the Crate in Tools and Toys: " + where);
            Docs.Describe(run, v, "in Tools and Toys with the Crate in view");
            yield return Docs.VendoPicture(run, "crate_listed", v);

            run.Stage("the Crate's page", 90f);
            how = PressText(crateText);
            run.Log("the Crate's tile " + how);
            for (int i = 0; i < 15; i++) yield return null;
            var page = UnityEngine.Object.FindObjectsByType<ItemItemSpawnerPage>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(p => p != null && p.isActiveAndEnabled && p.Item == crate);
            if (!run.Check("a press of the Crate's button opens its page", page != null))
            { yield return Docs.FailedPicture(run, v, "crate_page"); yield break; }
            yield return new WaitForSecondsRealtime(0.5f);
            string title = Docs.Text(page, "_name");
            var spawn = Docs.F(page, "_spawnButton") as UnityEngine.UI.Button;
            run.Check("the page says Crate and has its Spawn button", title == "Crate" && spawn != null && spawn.isActiveAndEnabled && spawn.interactable,
                      $"title {title ?? "none"}, Spawn {(spawn == null ? "none" : spawn.isActiveAndEnabled ? (spawn.interactable ? "shown" : "dimmed") : "hidden")}");
            var image = Docs.F(page, "_image") as UnityEngine.UI.Image;
            run.Check("the page shows the Crate's picture", image != null && image.isActiveAndEnabled && image.sprite != null,
                      image == null ? "no picture" : image.sprite == null ? "no sprite" : image.sprite.texture.width + " x " + image.sprite.texture.height);
            Docs.Describe(run, v, "on the Crate's page");
            yield return Docs.VendoPicture(run, "crate_in_vendo", v);

            run.Stage("the Crate spawned", 120f);
            // TubeKit's VendO item tells of every object it spawns
            var item = Docs.Mod.Vendo.Items.FirstOrDefault(i => i.Definition.Id == "Crate");
            if (!run.Check("TubeKit lists the Crate as an item of the mod", item != null)) yield break;
            GameObject made = null;
            Action<GameObject> seen = g => made = g;
            item.Spawned += seen;
            int before = item.Spawns;
            try { spawn.onClick.Invoke(); }
            catch (Exception e) { run.Log("Spawn: " + e.GetType().Name + ": " + e.Message); }
            float t0 = Time.realtimeSinceStartup;
            while (made == null && Time.realtimeSinceStartup - t0 < 30f)
            {
                if (made == null && item.Spawns > before) made = item.Live.LastOrDefault();
                if (made == null) yield return null;
            }
            item.Spawned -= seen;
            if (!run.Check("Spawn on the page made a Crate", made != null, made != null ? $"{made.name} at {made.transform.position}" : $"nothing in 30 s ({item.Spawns - before} spawns counted)")) yield break;
            // as it lands: wait until it is still
            var body = made.GetComponent<Rigidbody>();
            t0 = Time.realtimeSinceStartup;
            yield return run.WaitGame(0.5f);
            while (body != null && Time.realtimeSinceStartup - t0 < 8f && (body.linearVelocity.sqrMagnitude > 1e-4f || body.angularVelocity.sqrMagnitude > 1e-3f)) yield return null;
            run.Check("the Crate came to rest", body == null || body.linearVelocity.magnitude < 0.02f, body == null ? "no body" : $"speed {body.linearVelocity.magnitude:F3} m/s");
            // from the player's side of the VendO, looking down a little, as a standing player sees it
            var screen = s.VendOS.GetComponent<RectTransform>();
            var toPlayer = screen != null ? -screen.forward : -made.transform.forward;
            yield return Docs.Frame(run, "crate_spawned", new[] { made }, toPlayer,
                                    new Docs.Look { Elevation = 30f, WidthShare = 0.3f, MinShare = 0.15f, MaxShare = 0.5f, Fov = 35f });
            try { s.VendOS.NavigateHome(); } catch (Exception) { }
            run.ClearEverything();
        }

        /// <summary>the active text under the VendO that reads exactly this and is on the screen, or null</summary>
        internal static TMP_Text Shown(VendOSApp v, string text)
        {
            var screen = v.GetComponent<RectTransform>();
            var sc = new Vector3[4];
            screen.GetWorldCorners(sc);
            foreach (var t in v.GetComponentsInChildren<TMP_Text>(false))
            {
                if (t == null || !t.isActiveAndEnabled || t.text.Trim() != text) continue;
                var c = new Vector3[4];
                t.rectTransform.GetWorldCorners(c);
                var mid = (c[0] + c[2]) * 0.5f;
                float fx = Vector3.Dot(mid - sc[1], (sc[2] - sc[1]).normalized) / Vector3.Distance(sc[1], sc[2]);
                float fy = Vector3.Dot(mid - sc[1], (sc[0] - sc[1]).normalized) / Vector3.Distance(sc[1], sc[0]);
                if (fx < 0f || fx > 1f || fy < 0f || fy > 1f) continue;
                // inside every mask above it (a scrolled-out tile is still active, under the grid's mask)
                bool masked = false;
                foreach (var m in t.GetComponentsInParent<UnityEngine.UI.RectMask2D>(false))
                    if (!Within(mid, m.rectTransform)) masked = true;
                foreach (var m in t.GetComponentsInParent<UnityEngine.UI.Mask>(false))
                    if (!Within(mid, m.rectTransform)) masked = true;
                if (!masked) return t;
            }
            return null;
        }

        static bool Within(Vector3 world, RectTransform area)
        {
            var p = area.InverseTransformPoint(world);
            var r = area.rect;
            return p.x >= r.xMin - 1f && p.x <= r.xMax + 1f && p.y >= r.yMin - 1f && p.y <= r.yMax + 1f;
        }

        internal static IEnumerator WaitText(VendOSApp v, string text, float seconds, Action<TMP_Text> done)
        {
            float t0 = Time.realtimeSinceStartup;
            TMP_Text t = null;
            while (Time.realtimeSinceStartup - t0 < seconds && (t = Shown(v, text)) == null) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
            done(Shown(v, text) ?? t);
        }

        /// <summary>
        /// presses what a text is drawn on, as the game's UI takes a press: the nearest Button above it (as the page's
        /// Spawn button is pressed), else the nearest object that takes a pointer click. -> "pressed ..." or why not
        /// </summary>
        internal static string PressText(TMP_Text t)
        {
            if (t == null) return "no text to press";
            var b = t.GetComponentInParent<UnityEngine.UI.Button>();
            // an item tile has its name beside its Button, under the tile, not on the Button as a folder tile has it
            if (b == null && t.transform.parent != null) b = t.transform.parent.GetComponentInChildren<UnityEngine.UI.Button>(false);
            if (b != null && b.isActiveAndEnabled && b.interactable)
            {
                try { b.onClick.Invoke(); return "pressed: the Button on " + Path(b.transform); }
                catch (Exception e) { return "the Button on " + Path(b.transform) + " threw " + e.GetType().Name + ": " + e.Message; }
            }
            for (var tr = t.transform; tr != null; tr = tr.parent)
            {
                if (tr.GetComponent<UnityEngine.EventSystems.IPointerClickHandler>() == null) continue;
                try
                {
                    UnityEngine.EventSystems.ExecuteEvents.Execute(tr.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current),
                                                                   UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                    return "pressed: a pointer click on " + Path(tr);
                }
                catch (Exception e) { return "a pointer click on " + Path(tr) + " threw " + e.GetType().Name + ": " + e.Message; }
            }
            return "nothing above " + Path(t.transform) + " takes a press" + (b != null ? $" (a Button, {(b.isActiveAndEnabled ? "" : "hidden, ")}{(b.interactable ? "" : "dimmed")})" : "");
        }

        /// <summary>
        /// the tile with this text in the grid, in view: when it is not, the grid (its LoopScrollRect, found above the
        /// tiles' texts) is refilled from each row in turn until it is. done gets the text and where, or null and why
        /// </summary>
        internal static IEnumerator FindTile(VendOSApp v, string text, Action<TMP_Text, string> done)
        {
            var t = Shown(v, text);
            if (t != null) { done(t, "in view without scrolling"); yield break; }
            Component loop = null;
            foreach (var any in v.GetComponentsInChildren<TMP_Text>(false))
            {
                for (var tr = any.transform; tr != null && loop == null; tr = tr.parent)
                    loop = tr.GetComponents<Component>().FirstOrDefault(c => c != null && IsLoopScroll(c.GetType()));
                if (loop != null) break;
            }
            int total = loop != null && Docs.F(loop, "totalCount") is int n ? n : -1;
            int cols = loop != null && Docs.F(loop, "contentConstraintCount") is int c2 && c2 > 0 ? c2 : 1;
            if (loop == null || total < 1) { done(null, $"not in view, and no scrolling grid found ({total} entries)"); yield break; }
            for (int start = 0; start < total; start += cols)
            {
                try { Docs.Invoke(loop, "RefillCells", System.Math.Max(0, start - cols), 0f); }
                catch (Exception e) { done(null, "the grid does not scroll: " + (e.InnerException ?? e).Message); yield break; }
                for (int i = 0; i < 4; i++) yield return null;
                t = Shown(v, text);
                if (t != null)
                {
                    // the row may only peek in at the bottom edge: put the row above it at the top of the grid
                    try { Docs.Invoke(loop, "RefillCells", start, 0f); } catch (Exception) { }
                    for (int i = 0; i < 4; i++) yield return null;
                    var whole = Shown(v, text);
                    if (whole != null) t = whole;
                    else { try { Docs.Invoke(loop, "RefillCells", System.Math.Max(0, start - cols), 0f); } catch (Exception) { } for (int i = 0; i < 4; i++) yield return null; t = Shown(v, text); }
                    done(t, $"in row {start / cols + 1} of {(total + cols - 1) / cols} of the grid ({total} tiles, {cols} to a row), after scrolling");
                    yield break;
                }
            }
            done(null, $"not among the grid's {total} tiles");
        }

        // the game's grid is a LoopVerticalScrollRect: the class or one of its base classes is a LoopScrollRect
        static bool IsLoopScroll(Type t)
        {
            for (; t != null; t = t.BaseType)
                if (t.Name.StartsWith("Loop") && t.Name.Contains("ScrollRect")) return true;
            return false;
        }

        static string Path(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>
        /// the screen's tree in the log: every active object under the VendO with its path, its components' type names,
        /// and its text, at most 400 lines; then each Button with its path and the nearest text
        /// </summary>
        static void DumpTree(SelfTestRun run, VendOSApp v, string when)
        {
            var lines = new List<string>();
            void Walk(Transform t, int depth)
            {
                if (lines.Count >= 400 || !t.gameObject.activeInHierarchy) return;
                var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
                var txt = t.GetComponent<TMP_Text>();
                lines.Add(new string(' ', depth) + t.name + (comps.Length > 0 ? " [" + comps + "]" : "") + (txt != null ? " \"" + txt.text.Trim().Replace("\n", " ") + "\"" : ""));
                for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1);
            }
            Walk(v.transform, 0);
            run.Log($"the VendO's tree {when} ({lines.Count} lines{(lines.Count >= 400 ? ", cut at 400" : "")}):\n" + string.Join("\n", lines));
            var buttons = v.GetComponentsInChildren<UnityEngine.UI.Button>(false).Where(b => b.isActiveAndEnabled)
                .Select(b => $"  {Path(b.transform)}: \"{b.GetComponentsInChildren<TMP_Text>(false).Select(x => x.text.Trim()).FirstOrDefault(x => x.Length > 0) ?? ""}\"");
            run.Log($"the VendO's buttons {when}:\n" + string.Join("\n", buttons));
        }
    }
}
