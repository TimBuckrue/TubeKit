// Suites "docs-vendo" and "docs-vendo-folders": My Mod's VendO pages (code-vendo-item.md, code-runtime-item.md,
// code-vendo-folders.md, code-vendo-buttons.md), in the Indoor Range, through the VendO as the reader goes.
// docs-vendo (the Target Plate in Tools and Toys, and the Rail Lamp, DocsMyModCode.cs):
//   plate_page          SPAWNR on the Target Plate's page, after its drawn picture is there
//   plate_spawned       the plate on the ground in front of the VendO after a press of the page's Spawn
//   rail_lamp_on_rail   the Rail Lamp on a game M4A1's top rail, switched on, from the rifle's right and ahead
// docs-vendo-folders (My Mod's folder with the plate in it, and the buttons MY MOD and MY SETTINGS):
//   folder_tile         Tools and Toys open, its grid at the top, where its folders are: My Mod among them
//   folder_open         My Mod's folder open after a press of its tile, the Target Plate's tile in it
//   main_page           the VendO's first page with MY MOD and MY SETTINGS after the game's buttons
// Each suite checks what it pictures. A failed check saves <suite>_failed_<what>.png. The rifle helpers are copied from
// SelfTestDocsItems.cs (another page group's file). Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.VendOS.ItemSpawner;
using TMPro;
using TubeKit;
using UnityEngine;
using ItemSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;

namespace TubeKitDocsShots
{
    internal static class DocsVendo
    {
        const string Rifle = "extref://footlong.base/M4A1";

        static TubeMod My => MyModPlugin.I != null ? MyModPlugin.I.Mod : null;

        static IEnumerator ToRange(SelfTestRun run)
        {
            run.Stage("loading the Indoor Range", 480f);
            yield return run.WaitForHub();
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ docs-vendo
        public static IEnumerator RunItem(SelfTestRun run)
        {
            yield return ToRange(run);
            var plate = MyVendoItem.Plate;
            var s = Docs.RangeSpawner();
            if (!run.Check("My Mod's Target Plate is registered, and the range has a VendO", My != null && plate != null && s != null)) yield break;
            run.Check("the Target Plate is listed", plate.Status.IsAvailable, plate.Status.ToString());
            var def = Docs.Def(plate.ContentId);
            if (!run.Check("the Target Plate is an item of the game", def != null, plate.ContentId)) yield break;
            var v = s.VendOS;

            run.Stage("the Target Plate's page", 120f);
            ItemItemSpawnerPage page = null;
            string why = null;
            yield return Docs.OpenItemPage(s, def, (p, w) => { page = p; why = w; });
            // the first showing starts the drawing of its picture: wait for it, then open the page again
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 20f && !Ready(plate.IconState)) yield return null;
            run.Log("the Target Plate's picture: " + plate.IconState);
            yield return new WaitForSecondsRealtime(1f);
            yield return Docs.OpenItemPage(s, def, (p, w) => { page = p; why = w; });
            if (!run.Check("the Target Plate's page is shown", page != null, why)) { yield return Docs.FailedPicture(run, v, "plate_page"); yield break; }
            yield return new WaitForSecondsRealtime(0.5f);
            string title = Docs.Text(page, "_name");
            var spawn = Docs.F(page, "_spawnButton") as UnityEngine.UI.Button;
            var image = Docs.F(page, "_image") as UnityEngine.UI.Image;
            run.Check("the page says Target Plate and has Spawn", title == "Target Plate" && spawn != null && spawn.isActiveAndEnabled && spawn.interactable, $"title {title ?? "none"}");
            run.Check("the page shows the drawn picture", Ready(plate.IconState) && image != null && image.isActiveAndEnabled && image.sprite != null, plate.IconState);
            Docs.Describe(run, v, "on the Target Plate's page");
            yield return Docs.VendoPicture(run, "plate_page", v);

            run.Stage("the Target Plate spawned", 120f);
            GameObject made = null;
            Action<GameObject> seen = g => made = g;
            plate.Spawned += seen;
            try { spawn.onClick.Invoke(); } catch (Exception e) { run.Log("Spawn: " + e.GetType().Name + ": " + e.Message); }
            t0 = Time.realtimeSinceStartup;
            while (made == null && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            plate.Spawned -= seen;
            if (!run.Check("Spawn on the page made a Target Plate", made != null)) yield break;
            var body = made.GetComponent<Rigidbody>();
            yield return run.WaitGame(0.5f);
            t0 = Time.realtimeSinceStartup;
            while (body != null && Time.realtimeSinceStartup - t0 < 8f && (body.linearVelocity.sqrMagnitude > 1e-4f || body.angularVelocity.sqrMagnitude > 1e-3f)) yield return null;
            run.Check("the plate came to rest standing", Vector3.Dot(made.transform.up, Vector3.up) > 0.9f, $"its up axis {made.transform.up}");
            var screen = v.GetComponent<RectTransform>();
            yield return Docs.Frame(run, "plate_spawned", new[] { made }, screen != null ? -screen.forward : -made.transform.forward,
                                    new Docs.Look { Elevation = 15f, WidthShare = 0.3f, MinShare = 0.15f, MaxShare = 0.5f, Fov = 35f });
            run.ClearEverything();
            try { v.NavigateHome(); } catch (Exception) { }

            run.Stage("the Rail Lamp on a rifle", 180f);
            yield return LampOnRifle(run, s);
            run.ClearEverything();
        }

        /// <summary>the picture is there: drawn ("drawn ...", "drawn and kept as ...") or loaded from the cache</summary>
        static bool Ready(string state) =>
            state != null && (state.StartsWith("drawn", StringComparison.Ordinal) || state.StartsWith("loaded from", StringComparison.Ordinal));

        static IEnumerator LampOnRifle(SelfTestRun run, ItemSpawner s)
        {
            var lampItem = MyRailLamp.Lamp;
            if (!run.Check("the Rail Lamp is listed", lampItem != null && lampItem.Status.IsAvailable, lampItem != null ? lampItem.Status.ToString() : "not registered")) yield break;
            var screen = s.VendOS.GetComponent<RectTransform>();
            var outward = Vector3.ProjectOnPlane(-screen.forward, Vector3.up).normalized;
            var spot = screen.position + outward * 1.4f;
            float? floor = Docs.FloorUnder(spot);
            if (!run.Check("there is a floor in front of the VendO", floor != null)) yield break;
            spot.y = floor.Value + 1.2f;
            var pose = Quaternion.LookRotation(Aim(spot, outward), Vector3.up);
            GameObject gun = null, lamp = null;
            yield return run.Spawn(Rifle, spot, g => gun = g, 60f);
            if (!run.Check("a game M4A1 spawned", gun != null)) yield break;
            Docs.Put(gun, spot, pose);
            run.Check("the rifle is held still", run.Arms.Steady(gun));
            yield return run.WaitGame(0.3f);
            var mount = TopRail(gun);
            if (!run.Check("the rifle has a top rail", mount != null)) yield break;
            yield return run.Spawn(lampItem.ContentId, mount.transform.position + mount.transform.up * 0.02f, g => lamp = g, 60f);
            if (!run.Check("the Rail Lamp spawned", lamp != null)) yield break;
            string held = null;
            yield return PutOn(run, lamp, mount, w => held = w);
            if (!run.Check("the Rail Lamp stays on the rail", held == null, held ?? "")) yield break;
            var built = My.Items.Live.FirstOrDefault(b => b != null && b.Root == lamp);
            bool on = built != null && built.SetToggle("Light", true);
            yield return run.WaitGame(0.5f);
            var beam = lamp.GetComponentsInChildren<Light>(false).FirstOrDefault();
            run.Check("the Rail Lamp is switched on and shines", on && built.IsOn("Light") && beam != null && beam.isActiveAndEnabled, beam == null ? "no light shown" : "on");
            // from the right and ahead, so the lit lens shows: straight from the side (trial 7) it read as switched off
            yield return Docs.Frame(run, "rail_lamp_on_rail", new[] { gun, lamp }, (gun.transform.right + gun.transform.forward * 0.8f).normalized,
                                    new Docs.Look { Elevation = 8f, WidthShare = 0.7f, MinShare = 0.35f, MaxShare = 0.9f });
        }

        // ---------------------------------------------------------------------------------------- docs-vendo-folders
        public static IEnumerator RunFolders(SelfTestRun run)
        {
            yield return ToRange(run);
            var s = Docs.RangeSpawner();
            if (!run.Check("My Mod's folder, plate, and buttons are registered, and the range has a VendO",
                           My != null && MyVendoFolder.Folder != null && MyVendoItem.Plate != null && MyVendoButtons.Folder != null && s != null)) yield break;
            run.Check("the folder is available", MyVendoFolder.Folder.Status.IsAvailable, MyVendoFolder.Folder.Status.ToString());
            var v = s.VendOS;

            run.Stage("the folder My Mod in Tools and Toys", 120f);
            try { v.NavigateAppState(s, null); } catch (Exception e) { run.Log("opening SPAWNR: " + e.Message); }
            TMP_Text tools = null;
            yield return DocsStart.WaitText(v, "Tools and Toys", 20f, t => tools = t);
            string how = DocsStart.PressText(tools);
            if (!run.Check("a press of the tile Tools and Toys", how.StartsWith("pressed", StringComparison.Ordinal), how))
            { yield return Docs.FailedPicture(run, v, "tools_and_toys"); yield break; }
            for (int i = 0; i < 15; i++) yield return null;
            TMP_Text folder = null;
            string where = null;
            yield return DocsStart.FindTile(v, "My Mod", (t, w) => { folder = t; where = w; });
            if (!run.Check("the folder tile My Mod shows in Tools and Toys", folder != null, where))
            { yield return Docs.FailedPicture(run, v, "folder_tile"); yield break; }
            run.Log("My Mod's folder: " + where);
            Docs.Describe(run, v, "in Tools and Toys");
            yield return Docs.VendoPicture(run, "folder_tile", v);

            run.Stage("inside the folder My Mod", 90f);
            how = DocsStart.PressText(folder);
            run.Log("the folder tile " + how);
            for (int i = 0; i < 15; i++) yield return null;
            TMP_Text plateTile = null;
            yield return DocsStart.FindTile(v, "Target Plate", (t, w) => { plateTile = t; where = w; });
            if (!run.Check("the folder holds the Target Plate's tile", plateTile != null, where))
            { yield return Docs.FailedPicture(run, v, "folder_open"); yield break; }
            yield return Docs.VendoPicture(run, "folder_open", v);

            run.Stage("the buttons on the first page", 120f);
            try { v.NavigateHome(); } catch (Exception e) { run.Log("home: " + e.Message); }
            for (int i = 0; i < 15; i++) yield return null;
            run.Check("MY MOD shows on the first page", run.VendoButtonShown(MyVendoButtons.Folder));
            run.Check("MY SETTINGS shows on the first page", run.VendoButtonShown(MyVendoButtons.Settings));
            Docs.Describe(run, v, "on its first page with My Mod's buttons");
            yield return Docs.VendoPicture(run, "main_page", v);
            yield return run.PressVendoButton(MyVendoButtons.Folder);
            for (int i = 0; i < 15; i++) yield return null;
            TMP_Text again = null;
            yield return DocsStart.WaitText(v, "Target Plate", 10f, t => again = t);
            run.Check("a press of MY MOD opens the folder with the Target Plate", again != null, run.VendoCurrentApp());
            try { v.NavigateHome(); } catch (Exception) { }
            for (int i = 0; i < 15; i++) yield return null;
            yield return run.PressVendoButton(MyVendoButtons.Settings);
            yield return new WaitForSecondsRealtime(0.5f);
            run.Check("a press of MY SETTINGS opens ConfiguR on My Mod", run.VendoCurrentApp() == "ConfiguR" && run.SettingsTabText(My.Settings.Pages[0]) == "My Mod",
                      $"{run.VendoCurrentApp()}, tab {run.SettingsTabText(My.Settings.Pages[0])}");
            try { v.NavigateHome(); } catch (Exception) { }
        }

        // ---------------------------------------------------- a rifle's rail, copied from SelfTestDocsItems.cs (docs-items)
        static Vector3 Aim(Vector3 spot, Vector3 fallback)
        {
            Vector3 best = fallback;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                var dir = Quaternion.AngleAxis(i * 22.5f, Vector3.up) * fallback;
                if (!Physics.Raycast(spot, dir, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < 1.5f || hit.distance > 5f) continue;
                float score = Mathf.Abs(hit.distance - 3f);
                if (score < bestScore) { bestScore = score; best = dir; }
            }
            return best;
        }

        static IEnumerator PutOn(SelfTestRun run, GameObject item, AttachmentMount mount, Action<string> done)
        {
            string why = null;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                var rb = item.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                bool tried = Attach(run, item, mount);
                var att = item.GetComponent<Attachment>();
                yield return run.WaitGame(1f);
                if (OnRail(item, mount, out string now)) { done(null); yield break; }
                why = $"try {attempt}: TryAttach {tried}, then {(att != null && att.Attached ? "attached" : "loose")}, {now}";
                run.Log(why);
                if (att != null && att.Attached) try { att.Detach(false); } catch (Exception) { }
                yield return null;
            }
            done(why);
        }

        static bool OnRail(GameObject item, AttachmentMount mount, out string where)
        {
            var att = item.GetComponent<Attachment>();
            var point = att != null && att.AttachPoints != null && att.AttachPoints.Length > 0 ? att.AttachPoints[0].Point : null;
            var p = point != null ? point.WorldPosition(att.transform) : item.transform.position;
            Rail(mount, out var at, out var turn);
            var local = Quaternion.Inverse(turn) * (p - at);
            float off = new Vector2(local.x, local.y).magnitude;
            where = $"{off * 100f:F1} cm off the rail line";
            return off < 0.01f;
        }

        static AttachmentMount TopRail(GameObject gun)
        {
            var mounts = gun.GetComponentsInChildren<AttachmentMount>(true)
                .Where(m => m.Mounts.Any(x => x.IsRail) && Vector3.Dot(m.transform.up, Vector3.up) > 0.8f).ToList();
            if (mounts.Count == 0) return null;
            return mounts.FirstOrDefault(m => m.name.Contains("HandguardRailTop"))
                ?? mounts.OrderByDescending(m => Vector3.Dot(m.transform.position - gun.transform.position, gun.transform.forward)).First();
        }

        static bool Attach(SelfTestRun run, GameObject item, AttachmentMount mount)
        {
            var att = item != null ? item.GetComponent<Attachment>() : null;
            if (att == null || att.AttachPoints == null || att.AttachPoints.Length == 0) { run.Log("no attach point on " + (item != null ? item.name : "nothing")); return false; }
            var p = att.AttachPoints[0].Point;
            Rail(mount, out var at, out var turn);
            var rot = turn * Quaternion.Inverse(p.localRotation);
            Docs.Put(item, at - rot * p.localPosition, rot);
            try
            {
                if (!mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _)) { run.Log($"the rail {mount.name} does not take {item.name}"); return false; }
                return att.TryAttach(mount) && att.Attached && att.AttachedMount == mount;
            }
            catch (Exception e) { run.Log("TryAttach: " + e.Message); return false; }
        }

        static void Rail(AttachmentMount mount, out Vector3 at, out Quaternion turn)
        {
            var mp = mount.Mounts != null && mount.Mounts.Length > 0 ? mount.Mounts[0].Point : null;
            at = mp != null ? mp.WorldPosition(mount.transform) : mount.transform.position;
            turn = mp != null ? mp.WorldRotation(mount.transform) : mount.transform.rotation;
        }
    }
}
