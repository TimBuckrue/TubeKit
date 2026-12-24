// The Levels test mod's self-test suites, through TubeKit's Testing API (mod.SelfTest).
//
//   levels       both levels listed with name, description, and picture, the placeholder tile shown and replaced, the
//                floor level entered (callback ran, player on its floor), left (tracked assets destroyed, the Hub's
//                own lighting there), entered a second time, the slow level entered, and nothing left in the Hub
//   levels-fail  a level whose build throws sends the player back to the Hub with one error line
//   levels-defaults  a level that sets nothing gets TubeKit's defaults (SelfTestLevelsDefaults.cs)
// Each level feature's suites are in a file of its own, with a method AddFeatureSuites_<Name>(), found by itself.
//
// Start one with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels
using System.Collections;
using System.Collections.Generic;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        void AddSuites()
        {
            Mod.SelfTest.Suite("levels", Levels, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("levels-fail", LevelsFail, new SelfTestOptions { TimeLimitSeconds = 600f });
            AddLoopSuites();
            AddDefaultsSuite();
            // each level feature's suites (SelfTestLevel<Name>.cs): a method of this class named AddFeatureSuites_<Name>
            var methods = new List<System.Reflection.MethodInfo>(GetType().GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic));
            methods.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (var m in methods)
                if (m.Name.StartsWith("AddFeatureSuites_", System.StringComparison.Ordinal) && m.GetParameters().Length == 0) m.Invoke(this, null);
        }

        static bool HasPicture(GameObject item, System.Func<Sprite, bool> match)
        {
            if (item == null) return false;
            foreach (var img in item.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (img != null && img.sprite != null && match(img.sprite)) return true;
            return false;
        }

        static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>the player's head camera, the level's (set in its build) or the main camera</summary>
        Transform Head() => HeadCamera != null ? HeadCamera.transform : (Camera.main != null ? Camera.main.transform : null);

        /// <summary>the head's height above the player rig's root (the feet), or NaN</summary>
        float HeadAboveFeet()
        {
            var head = Head();
            return head != null ? head.position.y - head.root.position.y : float.NaN;
        }

        /// <summary>
        /// The player's feet (the player rig's root, which the game's teleport and reset point place) stand on the named
        /// floor: a ray from 0.5 m above the feet meets it within 5 cm of the feet. The head's height is only reported: on
        /// the desktop no headset tracks it, so it stays near the rig's root.
        /// </summary>
        bool FeetOnFloor(string floorName, out float feetY, out string detail)
        {
            feetY = float.NaN;
            var head = Head();
            if (head == null) { detail = "no head camera"; return false; }
            var feet = head.root.position;
            feetY = feet.y;
            string heads = $"head {HeadAboveFeet():F2} m above the feet here, {HubHeadAboveFeet:F2} m in the Hub";
            foreach (var h in Physics.RaycastAll(feet + Vector3.up * 0.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && h.collider.name == floorName)
                {
                    float gap = feet.y - h.point.y;
                    detail = $"feet at {feet} ({head.root.name}), {gap:F3} m above the floor, {heads}";
                    return Mathf.Abs(gap) < 0.05f;
                }
            detail = $"feet at {feet} ({head.root.name}), no {floorName} below them, {heads}";
            return false;
        }

        float HubHeadAboveFeet = float.NaN;

        /// <summary>the Hub's lighting before the level is entered, to compare when the player is back</summary>
        LightingSnapshot HubLighting;

        static string Join(IEnumerable<string> l) => string.Join(" | ", new List<string>(l).ToArray()).Replace("\n", " ");

        IEnumerator Levels(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            HubHeadAboveFeet = HeadAboveFeet();
            run.Check("TubeKit's Levels module is available", TubeFeatures.Levels.IsAvailable, TubeFeatures.Levels.ToString());
            run.Check("the floor level is listed", Floor.Status.IsAvailable, Floor.Status.ToString());
            run.Check("the floor level's content ID is made from the mod's content module",
                Floor.ContentId == "extref://tubekit.test.levels/Scene/TestFloor", Floor.ContentId);
            run.Check("the floor level's scene ID is 32 hex digits", Floor.SceneGuid != null && Floor.SceneGuid.Length == 32, Floor.SceneGuid);
            var item = Probe.GridItem(Floor.ContentId);
            run.Check("the floor level is in the Hub's sandbox panel", item != null);
            var texts = Probe.Texts(item);
            run.Check("its grid item shows the name", texts.Contains(Floor.Definition.Name), Join(texts));
            run.Check("its grid item shows the grid description", texts.Contains("Sandbox Scene"), Join(texts));
            run.Check("its grid item shows the picture", HasPicture(item, s => s == FloorPicture));

            run.Stage("preparing", 60f);
            StartPreparing();
            yield return Until(() => Probe.Named(Probe.TileName).Count > 0, 5f);
            // A copy goes into every sandbox panel's grid. On the desktop the Hub's panels are not open (the player does
            // not walk to them), so a copy is not drawn: the check is that a copy is switched on in a panel's grid, next
            // to the levels, as a player would find it when the panel opens. Opening the panel needs the game's own UI.
            // the original mod's tile goes the same way: the panel's own grid item prefab, put in the panel's grid container
            GameObject tile = null;
            var copies = new List<string>();
            foreach (var t in Probe.Named(Probe.TileName))
            {
                var parent = t.transform.parent;
                var sibs = new List<string>();
                bool beside = false;
                if (parent != null)
                    foreach (Transform sib in parent)
                    {
                        if (sib == t.transform) continue;
                        sibs.Add(sib.name);
                        if (sib.name.StartsWith(Probe.GridItemPrefix)) beside = true;
                    }
                copies.Add($"{(t.activeSelf ? "on" : "off")} in {(parent != null ? parent.name : "nothing")} beside [{string.Join(", ", sibs.ToArray())}]");
                if (tile == null && t.activeSelf && beside) tile = t;
            }
            run.Check("the placeholder tile is in the panel's grid while the level is prepared", tile != null && Tile.IsShown,
                $"{copies.Count} copies, {Probe.CountActive(Probe.TileName)} drawn now: {string.Join(" | ", copies.ToArray())}");
            run.Check("the tile shows its text", Probe.Texts(tile).Contains(TileText), Join(Probe.Texts(tile)));
            run.Check("the tile stands last in the grid", tile != null &&
                tile.transform.GetSiblingIndex() == tile.transform.parent.childCount - 1,
                tile != null ? $"{tile.transform.GetSiblingIndex() + 1} of {tile.transform.parent.childCount}" : "no tile");
            run.Check("the tile cannot be selected", tile != null
                && !System.Array.Exists(tile.GetComponentsInChildren<UnityEngine.UI.Selectable>(true), s => s.enabled)
                && !System.Array.Exists(tile.GetComponentsInChildren<UnityEngine.UI.Graphic>(true), g => g.raycastTarget));
            run.Check("the slow level is not listed yet", Slow == null && Probe.GridItem("extref://tubekit.test.levels/Scene/TestSlow") == null);
            yield return Until(() => Prepared, PrepareSeconds + 20f);
            run.Check("the slow level was prepared", Prepared && Slow != null);
            run.Check("the tile left the panel when the level was added", TileGoneSameFrame == true && !Tile.IsShown);
            run.Check("the level took the tile's place in the same frame", SlowItemSameFrame == true);
            yield return null;
            run.Check("no tile is left a frame later", Probe.Named(Probe.TileName).Count == 0, Probe.Named(Probe.TileName).Count + " left");
            var slowItem = Slow != null ? Probe.GridItem(Slow.ContentId) : null;
            var slowTexts = Probe.Texts(slowItem);
            run.Check("the slow level is listed", Slow != null && Slow.Status.IsAvailable, Slow != null ? Slow.Status.ToString() : "null");
            run.Check("its grid item shows the name", Slow != null && slowTexts.Contains(Slow.Definition.Name), Join(slowTexts));
            run.Check("its grid item shows the description (no grid description)", slowTexts.Contains("Prepared in the background"), Join(slowTexts));
            run.Check("its grid item shows the picture from its file", HasPicture(slowItem, s => s.texture != null && s.texture.width == 200 && s.texture.height == 100));

            for (int pass = 1; pass <= 2; pass++)
            {
                run.Stage("entering the floor level, time " + pass, 320f);
                HubLighting = LightingSnapshot.Take();
                int builds = FloorBuilds, built = FloorBuilt, unloaded = FloorUnloaded;
                yield return run.LoadLevel(Floor.ContentId);
                yield return Until(() => Floor.IsBuilt, 30f);
                yield return run.WaitGame(2f);
                run.Check($"entering ({pass}) ran the build callback once", FloorBuilds == builds + 1, $"{FloorBuilds - builds} builds");
                run.Check($"entering ({pass}) built the level", Floor.IsBuilt && Floor.IsCurrent && FloorBuilt == built + 1 && Floor.FailReason == null,
                    $"built {Floor.IsBuilt}, current {Floor.IsCurrent}, events {FloorBuilt - built}, fail {Floor.FailReason}");
                if (!Floor.IsBuilt)
                {
                    run.Log($"the floor level was not built ({Floor.FailReason ?? "no reason"}), so the rest of this pass is skipped");
                    if (!(TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub)) yield return run.ReturnToHub();
                    break;
                }
                run.Check($"the mod's current level is the floor ({pass})", Mod.Levels.Current == Floor);
                run.Check($"the game's scene is the level ({pass})", TubeGame.CurrentScene != null && TubeGame.CurrentScene.ContentId == Floor.ContentId && TubeGame.CurrentScene.IsSandbox,
                    TubeGame.CurrentScene != null ? TubeGame.CurrentScene.ToString() : "none");
                run.Check($"the Indoor Range's own content was switched off ({pass})", ((ICollection<string>)Stripped).Contains("Lighting") && ((ICollection<string>)Stripped).Contains("Architecture"), Join(Stripped));
                run.Check($"no unknown objects in the base scene ({pass})", UnknownRoots.Count == 0, Join(UnknownRoots));
                bool onFloor = FeetOnFloor(FloorName, out var feetY, out var where);
                yield return run.WaitGame(1f);
                FeetOnFloor(FloorName, out var feetLater, out _);
                run.Check($"the player stands on the level's floor ({pass})", onFloor, where);
                run.Check($"the player stays on it a second later ({pass})", !float.IsNaN(feetLater) && Mathf.Abs(feetLater - feetY) < 0.02f,
                    $"feet at height {feetY:F3}, then {feetLater:F3}");
                run.Check($"the floor draws with a shader of the game ({pass})", ShaderUsed != null && ShaderUsed.isSupported,
                    ShaderUsed != null ? ShaderUsed.name : "none");
                run.Check($"the level's lighting is on ({pass})", RenderSettings.ambientLight == TestAmbient, RenderSettings.ambientLight.ToString());
                var head = HeadCamera != null ? HeadCamera.transform.position : new Vector3(0f, 1.6f, -4f);
                yield return run.Picture("floor_" + pass, head + new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 3f));
                run.Check($"the level is not black ({pass})", run.LastPictureBrightness > 5f, $"brightness {run.LastPictureBrightness:F1}");

                run.Stage("leaving the floor level, time " + pass, 180f);
                var assets = new List<Object>(FloorAssets);
                LightingBackAtLeave = null;
                LightingDifference = "";
                yield return run.ReturnToHub();
                yield return Until(() => FloorUnloaded > unloaded, 30f);
                run.Check($"leaving ({pass}) unloaded the level once", FloorUnloaded == unloaded + 1 && !Floor.IsCurrent && !Floor.IsBuilt && Mod.Levels.Current == null,
                    $"unloaded events {FloorUnloaded - unloaded}, current {Floor.IsCurrent}, built {Floor.IsBuilt}");
                int alive = 0;
                foreach (var a in assets) if (a != null) alive++;
                run.Check($"leaving ({pass}) destroyed every tracked asset", assets.Count == 4 && alive == 0, $"{alive} of {assets.Count} still there");
                // TubeKit leaves the base scene's lighting to the next scene (LevelTeardown): what counts is the Hub's own
                run.Log($"the base scene's lighting at leaving ({pass}): {(LightingBackAtLeave == true ? "put back" : "left as the level had it")}, {LightingDifference}");
                run.Check($"the player is back in the Hub ({pass})", TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub);
                string hubDiff = "no snapshot of the Hub";
                bool hubSame = HubLighting != null && HubLighting.SameValues(LightingSnapshot.Take(), out hubDiff);
                run.Check($"the Hub has its own lighting after leaving ({pass})", hubSame, hubDiff);
                run.Check($"nothing of the level is left in the Hub ({pass})", Probe.Named(FloorName).Count == 0 && Probe.Named(Floor.Definition.Name).Count == 0
                    && Probe.Named("TubeKit level builder: " + Floor.ContentId).Count == 0);
                run.Check($"the level's lighting is not in the Hub ({pass})", RenderSettings.ambientLight != TestAmbient || RenderSettings.ambientMode != UnityEngine.Rendering.AmbientMode.Flat);
                run.Check($"the floor level is still in the Hub's panel ({pass})", Probe.GridItem(Floor.ContentId) != null);
            }

            if (Slow != null)
            {
                run.Stage("entering the slow level", 320f);
                yield return run.LoadLevel(Slow.ContentId);
                yield return Until(() => Slow.IsBuilt, 30f);
                run.Check("the slow level, added late, is built", Slow.IsBuilt && SlowBuilt == 1 && Slow.FailReason == null, $"built events {SlowBuilt}, fail {Slow.FailReason}");
                run.Stage("leaving the slow level", 180f);
                yield return run.ReturnToHub();
                yield return Until(() => !Slow.IsCurrent, 30f);
                run.Check("the slow level left nothing in the Hub", !Slow.IsCurrent && Probe.Named("TubeKit test slow floor").Count == 0 && Probe.Named(Slow.Definition.Name).Count == 0);
                run.Check("both levels are in the panel after the visits", Probe.GridItem(Floor.ContentId) != null && Probe.GridItem(Slow.ContentId) != null);
            }
        }

        IEnumerator LevelsFail(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            run.Check("the failing level is listed", Fails != null && Fails.Status.IsAvailable, Fails != null ? Fails.Status.ToString() : "not added");
            if (Fails == null) yield break;
            run.Stage("entering a level whose build throws", 240f);
            int unloaded = FailsUnloaded;
            // the level never finishes building. TubeKit tells LoadLevel so through the Testing module's level-failure
            // hook, which ends the wait at once. Without that hook the wait runs to its limit and records a failed check.
            yield return run.LoadLevel(Fails.ContentId, 60f);
            yield return Until(() => FailsUnloaded > unloaded, 60f);
            yield return run.WaitForHub(120f);
            run.Check("the failure is recorded with its step", Fails.FailReason != null && Fails.FailReason.Contains("the test failure"), Fails.FailReason ?? "null");
            run.Check("the level was never built", !Fails.IsBuilt);
            run.Check("the player is back in the Hub", TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub,
                TubeGame.CurrentScene != null ? TubeGame.CurrentScene.ToString() : "none");
            run.Check("the failed level unloaded", FailsUnloaded == unloaded + 1 && !Fails.IsCurrent);
            run.Check("nothing of the failed level is left in the Hub", Probe.Named("TubeKit test fails floor").Count == 0 && Probe.Named(Fails.Definition.Name).Count == 0);
            run.Check("the failing level is still listed", Fails.Status.IsAvailable && Probe.GridItem(Fails.ContentId) != null);
        }
    }
}
