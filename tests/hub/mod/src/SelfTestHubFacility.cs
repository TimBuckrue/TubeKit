// Suite "hub-facility": a real Facility run, entered from the Hub's own Facility panel as RETUBED's own probe does
// (port\unity_test_kit\Assets\PortTest\Game\FacilityAutopilot.cs: the panel's campaign screen and its GoToFacility, which
// grinds the player into a run). The campaign's first stage is Upper Reach or Infected Reach, each with one VendO. HubMag
// names both with a chance of 1, so every VendO of the stage carries it on a chip, by the game's own SpawnAt in the
// game's own level generation. HubPistol names Offices only, so no VendO of the stage carries it. The player is at level
// 1, below HubMag's unlock level 6, so only the chip can list it.
//   the roll     TubeKit drew for HubMag (won) and HubHalf, and not for HubPistol
//   the chips    each VendO the game's SpawnAt made has a chip of the game's own item holding HubMag and HubCrate (a prop,
//                stage 1 too), with its save component off, and no chip holds HubPistol or HubRail (Offices only). A VendO that is part of a room (Upper Reach's start room
//                has one) has no loot chips, and none of ours
//   the VendO    it charges from the run's wallet (the game set its mode from the run), and its own rule lists HubMag
//   the picture  our chip and one of the game's own chips of the same VendO, each photographed with its renderers on
//                and off by a camera that culls the Facility's rooms for itself, as the head camera does: ours is drawn as
//                the game's own is (see Pictures)
//   carried      a HubRail put in a pocket in the Hub before the run is in that pocket in the run, and back in the Hub
//                after the game's extraction to the Hub (its grinder, then the scoreboard's Continue), as the game's own
//                laser in the left hand is
// Then the suite returns to the Hub. If the panel cannot start a run on the runner's fresh profile, the suite fails with
// the reason, and the chip is proven only by "hub-chips". This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;
using UnityEngine.SceneManagement;
using ItemSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;

namespace TubeKitHubTest
{
    internal static class FacilitySuite
    {
        static SelfTestRun R;

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            string why = Hub.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: a run may be saved", why == null, why ?? "");
            if (why != null) yield break;
            Hub.SwitchOn(run);
            Hub.SetLevel(1);
            yield return run.WaitGame(1f);
            string carried = null, control = null;
            yield return run.Guard("a rail block to carry", Pack((x, y) => { carried = x; control = y; }));

            bool started = false;
            yield return run.Guard("starting a run", Start(ok => started = ok));
            if (!started) yield break;
            if (carried != null)
                run.Check("HubRail, an attachment, was carried from the Hub into the run in its pocket, the game's laser in the hand with it",
                          Carry.Possessions().Contains(carried) && (control == null || Carry.Possessions().Contains(control)),
                          $"expected {carried} and {control}; now {string.Join(" | ", Carry.Possessions())}");
            yield return run.Guard("the level's VendOs", Level());
            // home the way the game takes a player home with what they carry: its extraction to the Hub (the grinder,
            // then the scoreboard's Continue). The pause menu's return abandons the run, and the game then keeps nothing
            // the player carries, its own items included
            bool home = false;
            yield return run.Guard("extracted to the Hub", Extract(ok => home = ok));
            if (!home) yield break;
            var now = Carry.Possessions();
            run.Check("HubRail was carried back from the run to the Hub in its pocket, as the game's laser in the left hand was",
                      carried != null && control != null && now.Contains(carried) && now.Contains(control),
                      $"expected {carried ?? "(the rail was not packed)"} and {control ?? "(the laser was not packed)"}; now {string.Join(" | ", now)}");
        }

        /// <summary>
        /// a HubRail in a pocket of the player's in the Hub, and the game's own laser in the left hand as the control (a
        /// fresh profile has one pocket of its own, the sling, and no belt), to carry into the run and back. done gets
        /// their lines
        /// </summary>
        static IEnumerator Pack(Action<string, string> done)
        {
            R.Stage("a rail block in a pocket", 120f);
            GameObject rail = null, laser = null;
            yield return R.Spawn(Hub.Id("HubRail"), Carry.Front(0.6f), g => rail = g);
            yield return R.Spawn(Hub.Base + "Laser_Nstar", Carry.Front(0.6f) + Vector3.right * 0.3f, g => laser = g);
            yield return R.WaitGame(0.5f);
            string where = Carry.StoreAnywhere(rail);
            // the hand's grab settles over frames, so what it holds is read from the possessions after the wait, not from
            // what Grab returned at once
            Carry.Grab(Singleton<Player>.I?.LeftInteractionHand, laser);
            yield return R.WaitGame(0.5f);
            string line = where != null ? Carry.Possessions().FirstOrDefault(l => l.StartsWith("pocket " + where + ":", StringComparison.Ordinal) && l.EndsWith(": HubRail", StringComparison.Ordinal)) : null;
            string lineLaser = Carry.Possessions().FirstOrDefault(l => l == "left hand: Laser_Nstar");
            R.Check("HubRail in a pocket of the player's in the Hub, and the game's laser in the left hand", line != null && lineLaser != null,
                    string.Join(" | ", Carry.Possessions()) + (rail == null || laser == null ? $"; spawned rail {rail != null}, laser {laser != null}" : ""));
            done(line, lineLaser);
        }

        /// <summary>the game's extraction to the Hub: the run's grinder to the Hub, then the scoreboard's Continue</summary>
        static IEnumerator Extract(Action<bool> done)
        {
            R.Stage("extracted to the Hub", 600f);
            var f = Singleton<Facility>.I;
            var mode = Facility.Run?.config?.GetMode();
            foreach (var o in UnityEngine.Object.FindObjectsByType<PauseMenuSceneOptions>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (o != null && o.useReturnToSceneButton) R.Log($"the run's pause menu returns to {(o.returnToScene != null ? o.returnToScene.name : "none")} keeping the player {o.keepPlayerState}");
            if (!R.Check("the run's mode lets the player bring equipment home", f != null && mode != null && mode.canBringEquipment,
                         f == null ? "no Facility" : mode == null ? "no mode" : "canBringEquipment " + mode.canBringEquipment)) { done(false); yield break; }
            try { f.PlayerEnteredGrinderToHub(); }
            catch (Exception e) { R.Check("the grinder to the Hub", false, e.GetType().Name + ": " + e.Message); done(false); yield break; }
            FacilityScoreboard board = null;
            float t0 = Time.realtimeSinceStartup;
            while ((board = UnityEngine.Object.FindFirstObjectByType<FacilityScoreboard>()) == null && Time.realtimeSinceStartup - t0 < 180f) yield return null;
            if (!R.Check("the game took the player to its scoreboard", board != null, board != null ? board.name : "no FacilityScoreboard in 180 s")) { done(false); yield break; }
            yield return R.WaitGame(3f);
            try { board.ButtonContinue(); }
            catch (Exception e) { R.Check("the scoreboard's Continue", false, e.GetType().Name + ": " + e.Message); done(false); yield break; }
            yield return R.WaitGame(2f, 10f);
            yield return R.WaitForHub(300f);
            yield return R.WaitGame(2f);
            bool hub = Facility.Run == null || UnityEngine.Object.FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include) != null;
            R.Check("back in the Hub by the scoreboard's Continue", hub, "Facility panel " + (UnityEngine.Object.FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include) != null));
            done(hub);
        }

        static IEnumerator Start(Action<bool> done)
        {
            R.Stage("starting a Facility run from the Hub's panel", 400f);
            FacilityPanel panel = null;
            float t0 = Time.realtimeSinceStartup;
            while ((panel = UnityEngine.Object.FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include)) == null && Time.realtimeSinceStartup - t0 < 120f)
                yield return null;
            if (!R.Check("the Hub has its Facility panel", panel != null, panel != null ? panel.name : "no FacilityPanel in 120 s")) { done(false); yield break; }
            var activated = new List<string>();
            for (var t = panel.transform; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) { activated.Add(t.name); t.gameObject.SetActive(true); }
            if (activated.Count > 0) R.Log("activated the panel's objects, as the player walking up does: " + string.Join(" <- ", activated));
            for (int i = 0; i < 30; i++) yield return null;
            try { panel.GoToCampaignScreen(); }
            catch (Exception e) { R.Check("the panel's campaign screen opens", false, e.GetType().Name + ": " + e.Message); done(false); yield break; }
            for (int i = 0; i < 60; i++) yield return null;
            string before = SceneManager.GetActiveScene().name;
            try { panel.GoToFacility(); }
            catch (Exception e) { R.Check("the panel starts a run", false, e.GetType().Name + ": " + e.Message); done(false); yield break; }
            t0 = Time.realtimeSinceStartup;
            while ((Facility.Run == null || SceneManager.GetActiveScene().name == before) && Time.realtimeSinceStartup - t0 < 90f) yield return null;
            if (!R.Check("the panel started a campaign run and the scene changed", Facility.Run != null && SceneManager.GetActiveScene().name != before,
                         $"run {Facility.Run != null}, scene {SceneManager.GetActiveScene().name}")) { done(false); yield break; }
            t0 = Time.realtimeSinceStartup;
            while (!(Singleton<Facility>.I != null && Singleton<Facility>.I.State == Facility.GameState.Playing) && Time.realtimeSinceStartup - t0 < 300f)
                yield return new WaitForSecondsRealtime(0.5f);
            bool playing = Singleton<Facility>.I != null && Singleton<Facility>.I.State == Facility.GameState.Playing;
            R.Check("the Facility level was generated and is being played", playing, Singleton<Facility>.I != null ? Singleton<Facility>.I.State.ToString() : "no Facility");
            yield return R.WaitGame(2f);
            done(playing);
        }

        /// <summary>
        /// TubeKit's chip beside one of the game's own chips of the same VendO, the control, each photographed the same way:
        ///   1. as the head camera's culling of the Facility's rooms leaves the renderers (the first run's pictures: a room
        ///      the player is not in is hidden from every camera that does not cull for itself), for the record only
        ///   2. by a camera that culls the rooms for itself, as the game's head camera does (PROcclusionCamera): the room
        ///      it stands in is live for it, as for a player standing there
        ///   3. if the game's chip is still not drawn: the player moved in front of the VendO (Player.Teleport), a while
        ///      waited, and 2 again
        /// Ours passes when it is drawn as the game's own is: both drawn, ours at least a quarter of the game chip's pixels,
        /// and both seen by the camera. When the game's own chip is never drawn either, the check compares the two and says
        /// so as the limit of a desktop run
        /// </summary>
        static IEnumerator Pictures(int n, Footlong.Vendo v, GameObject ours, CHIP game)
        {
            var gameGo = game != null ? game.GetComponentInParent<SerializableObjectRoot>()?.gameObject ?? game.gameObject : null;
            if (!R.Check($"VendO {n}: a game chip of the same VendO is there for the control", gameGo != null,
                         gameGo != null ? string.Join(" ", Hub.Items(game).Select(Hub.Tail)) : "the VendO has no chip of the game's")) yield break;
            // the side both chips face out of their sockets: ours's best side, else +z
            int a = -1, at = 0, g = -1, gt = 0;
            string ad = "", gd = "";
            yield return Hub.Drawn(R, $"facility_chip_{n}_head_culling", ours, (x, y, d) => { a = x; at = y; ad = d; });
            yield return Hub.Drawn(R, $"facility_game_chip_{n}_head_culling", gameGo, (x, y, d) => { g = x; gt = y; gd = d; });
            R.Log($"VendO {n}, with the head camera's room culling: ours {a} of {at} ({ad}); the game's {g} of {gt} ({gd})");

            string side = Side(ad) ?? "+z";
            yield return Hub.Drawn(R, $"facility_chip_{n}", ours, (x, y, d) => { a = x; at = y; ad = d; }, true, side);
            yield return Hub.Drawn(R, $"facility_game_chip_{n}", gameGo, (x, y, d) => { g = x; gt = y; gd = d; }, true, side);
            // the game's chip in another socket may have that side blocked: then its best clear side
            if (g < 0) yield return Hub.Drawn(R, $"facility_game_chip_{n}", gameGo, (x, y, d) => { g = x; gt = y; gd = d; }, true);
            string how = "a camera that culls the rooms for itself";
            if (g <= 40)
            {
                var p = Singleton<Player>.I;
                if (p != null)
                {
                    var front = v.transform.position + v.transform.forward * 1.2f;
                    try { p.Teleport(front, -v.transform.forward); } catch (Exception e) { R.Log("Teleport: " + e.Message); }
                    yield return R.WaitGame(3f);
                    yield return Hub.Drawn(R, $"facility_chip_{n}_player_there", ours, (x, y, d) => { a = x; at = y; ad = d; }, true, side);
                    yield return Hub.Drawn(R, $"facility_game_chip_{n}_player_there", gameGo, (x, y, d) => { g = x; gt = y; gd = d; }, true, side);
                    how = "the player moved in front of the VendO and a camera that culls the rooms for itself";
                }
            }
            bool Seen(string d) => d.Contains(" visible to the camera") && !d.Contains("not visible to the camera");
            bool oursSeen = Seen(ad), gameSeen = Seen(gd);
            string detail = $"{how}: ours {a} of {at}, the game's chip {g} of {gt}; ours: {ad}; the game's: {gd}";
            if (g > 40)
                R.Check($"VendO {n}: TubeKit's chip is drawn in its socket as the game's own chip is", a > 40 && a >= g / 4 && oursSeen == gameSeen, detail);
            else
                R.Check($"VendO {n}: TubeKit's chip is drawn as the game's own chip is. Limit of a desktop run: the game's own chip is not drawn here either",
                        a <= 40 && oursSeen == gameSeen, detail);
        }

        /// <summary>the best side a picture step names ("best side +z"), or null</summary>
        static string Side(string detail)
        {
            const string key = "best side ";
            int i = detail.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return null;
            string s = detail.Substring(i + key.Length).Split(';')[0].Trim();
            return s == "none" ? null : s;
        }

        static IEnumerator Level()
        {
            R.Stage("the level's VendOs", 300f);
            var level = Facility.Run?.GetCurrentLevel()?.GetLevel();
            string name = level != null ? level.name : "none";
            bool stage1 = name == FacilityLevels.UpperReach || name == FacilityLevels.InfectedReach;
            if (!R.Check("the run's level is the campaign's first stage", stage1, name)) yield break;
            var draws = (List<string>)Hub.Static("HubBackend", "LastDraws");
            string d = string.Join(" | ", draws);
            R.Check("TubeKit drew for HubMag (won) and HubHalf, and not for HubPistol, at the last VendO",
                    draws.Any(x => x.StartsWith(Hub.Id("HubMag") + " ", StringComparison.Ordinal) && x.EndsWith(" won", StringComparison.Ordinal))
                    && draws.Any(x => x.StartsWith(Hub.Id("HubHalf") + " ", StringComparison.Ordinal))
                    && !draws.Any(x => x.StartsWith(Hub.Id("HubPistol") + " ", StringComparison.Ordinal)), d);
            // the level's loot VendOs are the ones the game's SpawnAt made, which TubeKit's roll ran for. A level has other
            // VendOs of its own (Upper Reach's start room has one, part of the room): they carry no loot chips at all
            var vendos = UnityEngine.Object.FindObjectsByType<Footlong.Vendo>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(v => v != null).ToList();
            var rolled = ((List<Footlong.Vendo>)Hub.Static("HubBackend", "RolledVendos")).Where(v => v != null).ToList();
            string Where(Footlong.Vendo v)
            {
                var parts = new List<string>();
                for (var t = v.transform; t != null && parts.Count < 3; t = t.parent) parts.Insert(0, t.name);
                return string.Join("/", parts);
            }
            if (!R.Check("the game's SpawnAt made the level's loot VendOs, and TubeKit's roll ran for each",
                         rolled.Count > 0 && rolled.All(vendos.Contains),
                         $"{vendos.Count} VendO(s): " + string.Join(", ", vendos.Select(v => Where(v) + (rolled.Contains(v) ? " (rolled)" : " (not made by SpawnAt)")))))
                yield break;
            int n = 0;
            foreach (var v in vendos)
            {
                n++;
                var chips = Hub.SocketChips(v);
                string all = chips.Count == 0 ? "no chip" : string.Join(" | ", chips.Select(c => string.Join(" ", Hub.Items(c).Select(Hub.Tail))));
                if (!rolled.Contains(v))
                {
                    R.Check($"VendO {n} ({Where(v)}), not made by SpawnAt: no chip of it holds a mod item, as no loot chip of the game's is there",
                            !chips.Any(c => Hub.Items(c).Any(Hub.IsMod)), all);
                    continue;
                }
                var ours = chips.FirstOrDefault(c => Hub.Items(c).Count > 0 && Hub.Items(c).All(Hub.IsMod));
                R.Check($"VendO {n} ({Where(v)}): a chip holds HubMag and HubCrate (a prop), and no chip holds HubPistol or HubRail",
                        chips.Any(c => Hub.Items(c).Contains(Hub.Id("HubMag"))) && chips.Any(c => Hub.Items(c).Contains(Hub.Id("HubCrate")))
                        && !chips.Any(c => Hub.Items(c).Contains(Hub.Id("HubPistol")) || Hub.Items(c).Contains(Hub.Id("HubRail"))), all);
                var sor = ours != null ? ours.GetComponentInParent<SerializableObjectRoot>() : null;
                R.Check($"VendO {n}: TubeKit's chip is the game's own chip item with its save component off",
                        sor != null && !sor.enabled && sor.ItemDef.RefId == Hub.Base + Hub.Chip, sor == null ? "no chip of TubeKit's: " + all : sor.ItemDef.RefId + (sor.enabled ? ", save component on" : ""));
                var items = v.GetComponentInChildren<ItemSpawner>(true);
                if (items != null && items.VendOS != null)
                {
                    var vos = items.VendOS;
                    R.Check($"VendO {n}: it charges from the run's wallet, as the game set it", vos.UseResources && !vos.InHubMode && !vos.InSandboxMode,
                            $"UseResources {vos.UseResources}, Hub {vos.InHubMode}, sandbox {vos.InSandboxMode}");
                    var mag = Hub.Spawner(Hub.Def("HubMag"));
                    bool visible = items.ShouldItemBeVisible(mag), sold = items.ShouldItemBeAccessible(mag);
                    var chipItems = Hub.F(items, "_chipItems") as HashSet<ItemDef>;
                    R.Check($"VendO {n}: its own rule lists and sells HubMag by the chip, at level 1", visible && sold,
                            $"listed {visible}, sold {sold}; the item spawner reads {chipItems?.Count ?? -1} chip item(s): "
                            + string.Join(" ", (chipItems ?? new HashSet<ItemDef>()).Select(x => Hub.Tail(x.RefId.RefId))));
                    var crate = Hub.Spawner(Hub.Def("HubCrate"));
                    R.Check($"VendO {n}: its own rule lists and sells HubCrate by the chip, at level 1, below its unlock level 3",
                            items.ShouldItemBeVisible(crate) && items.ShouldItemBeAccessible(crate), $"listed {items.ShouldItemBeVisible(crate)}, sold {items.ShouldItemBeAccessible(crate)}");
                }
                else R.Check($"VendO {n}: it has an item spawner", false, "no item spawner below " + Where(v));
                if (ours != null) yield return Pictures(n, v, sor.gameObject, chips.FirstOrDefault(c => c != ours));
            }
        }
    }
}
