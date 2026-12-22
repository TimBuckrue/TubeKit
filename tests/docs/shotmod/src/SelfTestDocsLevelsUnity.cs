// Suites "docs-levels-unity" and "docs-levels-dusk": Rail Kit's level Yard, made in the Unity editor (level-first.md,
// level-light-sky-fog.md). Rail Kit adds one level package for the suite that runs, never both, so the Hub's sandbox
// panel lists one Yard: items\yard (Yard as level-first.md leaves it) for docs-levels-unity, items\yard_dusk (as
// level-light-sky-fog.md leaves it) for docs-levels-dusk. tests\docs\make_docs_levels.py writes both, as TubeKit for
// Unity's export writes the starter of TubeKit > Create > Level after the pages' steps. Rail Kit adds them with
// mod.Levels.AddPackage, as the plugin TubeKit for Unity generates does.
//   docs-levels-unity  yard_tile   the Hub's sandbox panel, its grid with Yard's tile and picture after the game's levels
//                      yard_view   Yard from the Player Start at standing eye height, a little to the left, so the
//                                  floor, the two walls, the pillar, and the VendO at the left are in it
//   docs-levels-dusk   dusk_view   the same view of Yard at dusk: orange sky and fog, the low sun, the lamp's light on
//                                  the steel wall
// The panel picture is taken straight on at the panel's grid page, with the player standing at the panel so the game
// shows it (DocsPanels.ShowSandboxPanel). The floor is the level's own under the Player's feet (DocsPanels.Feet). Left
// out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsLevelsUnity
    {
        const string GridItemPrefix = "TubeKit level: ";
        internal static LevelPackage Levels;

        /// <summary>Rail Kit's level package for the suite this start runs: items\yard, items\yard_dusk, or none</summary>
        internal static void Register(TubeMod mod)
        {
            string suite = DocsCode.Suite();
            string folder = suite == "docs-levels-unity" ? "yard" : suite == "docs-levels-dusk" ? "yard_dusk" : null;
            if (folder == null) return;
            var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/" + folder));
            if (!pack.Status.IsAvailable) { mod.Log.Error("Rail Kit cannot read the level package " + folder + ": " + pack.Status.Reason); return; }
            Levels = mod.Levels.AddPackage(pack);
        }

        public static IEnumerator Run(SelfTestRun run) => Shots(run, false);

        public static IEnumerator RunDusk(SelfTestRun run) => Shots(run, true);

        static IEnumerator Shots(SelfTestRun run, bool dusk)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("Rail Kit read its level file", Levels != null && Levels.Status.IsAvailable && Levels.Skipped.Count == 0,
                           Levels == null ? "no level package: is items\\yard staged?" : Levels.Status + ", " + Levels.Skipped.Count + " left out")) yield break;
            var level = Levels.Level("Yard");
            if (!run.Check("Yard is listed", level != null && level.Status.IsAvailable, level == null ? "no level Yard" : level.Status.ToString())) yield break;

            if (!dusk)
            {
                run.Stage("Yard's tile in the sandbox panel", 60f);
                GameObject item = null;
                float t0 = Time.realtimeSinceStartup;
                while (item == null && Time.realtimeSinceStartup - t0 < 10f) { item = Named(GridItemPrefix + level.ContentId).FirstOrDefault(g => g.activeSelf); if (item == null) yield return null; }
                if (run.Check("Yard has a tile in the panel's grid", item != null))
                {
                    var texts = item.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).ToList();
                    run.Check("the tile says Yard and Sandbox Scene", texts.Contains("Yard") && texts.Contains("Sandbox Scene"), string.Join(" | ", texts));
                    RectTransform grid = null;
                    yield return DocsPanels.ShowSandboxPanel(run, item, g => grid = g);
                    if (grid != null)
                    {
                        yield return Docs.ScreenPicture(run, "yard_tile", grid);
                        var name = item.GetComponentsInChildren<TMPro.TMP_Text>(false).FirstOrDefault(t => t.text == "Yard");
                        int px = name != null ? run.PixelsIn(name) : -1;
                        run.Check("the picture shows the tile's name", px > 15, $"{px} pixels stand out");
                    }
                }
            }

            run.Stage("inside Yard", 360f);
            yield return run.LoadLevel(level.ContentId, 300f);
            float t1 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && Time.realtimeSinceStartup - t1 < 30f) yield return null;
            yield return run.WaitGame(2f);
            if (!run.Check("Yard is built", level.IsBuilt && level.FailReason == null, level.FailReason ?? "")) yield break;
            Docs.Player(out var head, out var forward);
            var feet = DocsPanels.Feet(DocsPanels.LevelRoot("Yard"), out var ground);
            run.Check("the player stands on the level's floor", ground != null, ground != null ? $"on {ground.name}, feet at {feet.y:F2} m" : $"no ground of Yard under the feet at {feet}");
            var eye = feet + Vector3.up * 1.65f;
            // straight ahead, the way the player faces: the walls and the pillar, the VendO at the left edge (turned 10 degrees
            // left, the seventh trial's VendO filled a third of the frame and hid the pillar)
            var look = forward;
            string name2 = dusk ? "dusk_view" : "yard_view";
            yield return run.Picture(name2, eye, eye + look * 12f + Vector3.down * 1.2f, 70f);
            Docs.Bright(run, name2);
            // the sky at the picture's top middle, against the sky the level asks for (make_docs_levels.py), within the
            // tolerance TubeKit's levels-package suite allows (SkyTolerance there: 24 of 255 per channel)
            DocsPanels.CheckSky(run, name2, dusk ? new Color32(230, 140, 80, 255) : new Color32(115, 158, 217, 255));
            yield return run.ReturnToHub();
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
