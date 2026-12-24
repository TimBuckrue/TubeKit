// Suites "docs-skins" and "docs-parts": the game pictures of item-gun-skin.md and item-game-part.md. Rail Kit's Red Stripe
// (items\skins: a skin of G17Gen3 with a red stripe on clear, drawn by tests\docs\make_format8.py, never a game texture)
// and Rail Kit's Prop (items\gameparts: the Prop starter's box with the slide of G17Gen3 as a game part). Each package is
// read only for its own suite (Register), so the other suites show Rail Kit as their pages describe it. In the Indoor
// Range the item is spawned 1.2 m above the floor, held still, checked, and pictured by Docs.Frame (lights of its own, a
// clear view, focus blur). Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsSkins
    {
        internal const string SkinSuite = "docs-skins", PartSuite = "docs-parts";
        internal const string Gun = "G17Gen3", Skin = "RedStripe", Material = "G17Gen3", Prop = "Prop", Node = "Game Part";
        static ItemPackage skins, parts;

        /// <summary>both suites, and the package of the one this start of the game runs, read in Awake</summary>
        internal static void Register(RailKitPlugin plugin)
        {
            plugin.Mod.SelfTest.Suite(SkinSuite, RunSkin, new SelfTestOptions { TimeLimitSeconds = 900f });
            plugin.Mod.SelfTest.Suite(PartSuite, RunPart, new SelfTestOptions { TimeLimitSeconds = 900f });
            string suite = DocsCode.Suite();
            if (suite != SkinSuite && suite != PartSuite) return;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(plugin.Info.Location) ?? "";
                var pack = plugin.Mod.Items.LoadPackage(System.IO.Path.Combine(dir, "items", suite == SkinSuite ? "skins" : "gameparts"));
                if (!pack.Status.IsAvailable) { plugin.Mod.Log.Warning("Rail Kit cannot read its " + suite + " package: " + pack.Status.Reason); return; }
                if (suite == SkinSuite) skins = pack;
                else { parts = pack; plugin.Mod.Vendo.AddPackage(pack); }
            }
            catch (Exception e) { plugin.Mod.Log.Warning("Rail Kit's " + suite + " package: " + e.Message); }
        }

        /// <summary>the Indoor Range loaded, and the place 1.2 m above the floor in front of the player with the way the player looks</summary>
        static IEnumerator Range(SelfTestRun run, Action<Vector3, Vector3> done)
        {
            run.Stage("loading the Indoor Range", 480f);
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            var p = Singleton<Player>.I;
            var head = p != null ? p.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            var hp = head != null ? head.position : Vector3.up * 1.6f;
            float floor = Docs.FloorUnder(hp + fwd * 0.6f) ?? hp.y;
            done(new Vector3(hp.x, floor + 1.2f, hp.z) + fwd * 0.6f, fwd);
        }

        static IEnumerator RunSkin(SelfTestRun run)
        {
            run.Check("TubeKit's skins work on this game build", ItemFeatures.Skins.IsAvailable, ItemFeatures.Skins.ToString());
            if (!run.Check("Rail Kit's Red Stripe is read", skins != null && skins.Skins.Any(s => s.Id == Skin), skins == null ? "items\\skins was not read" : skins.Status.ToString())) yield break;
            Vector3 at = Vector3.zero, fwd = Vector3.forward;
            yield return Range(run, (a, f) => { at = a; fwd = f; });
            GameObject gun = null;
            yield return run.Spawn(Gun, at, g => gun = g);
            if (!run.Check("a Glock 17 is spawned", gun != null)) yield break;
            run.Arms.Steady(gun);
            gun.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(Vector3.up, fwd), Vector3.up));
            yield return run.WaitGame(1f);
            var mats = gun.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null && (m.name == Material || m.name == Material + " (" + Skin + ")")).ToList();
            run.Check("its material G17Gen3 draws Red Stripe", mats.Count > 0 && mats.All(m => m.name == Material + " (" + Skin + ")"),
                      string.Join(", ", mats.Select(m => m.name).Distinct().ToArray()));
            run.Stage("the picture", 300f);
            // from the gun's own side as it lies now (the hold keeps the pose the game gave it, so the range's forward is
            // not the gun's side: run 1 of these pictures looked down the barrel)
            yield return Docs.Frame(run, "skin_g17", new[] { gun }, -gun.transform.right, new Docs.Look { Elevation = 10f, WidthShare = 0.7f, MinShare = 0.3f });
            // TUBEKIT_DOCS_COMPARE=1: the game's own look under the same lights, for a person to compare with: the G22Gen3
            // draws with the same texture and has no skin
            if (Environment.GetEnvironmentVariable("TUBEKIT_DOCS_COMPARE") == "1")
            {
                var rot = gun.transform.rotation;
                UnityEngine.Object.Destroy(gun);
                yield return run.WaitGame(0.3f);
                GameObject other = null;
                yield return run.Spawn("G22Gen3", at, g => other = g);
                if (other != null)
                {
                    run.Arms.Steady(other);
                    other.transform.SetPositionAndRotation(at, rot);
                    yield return run.WaitGame(1f);
                    yield return Docs.Frame(run, "game_g22", new[] { other }, -other.transform.right, new Docs.Look { Elevation = 10f, WidthShare = 0.7f, MinShare = 0.3f });
                }
            }
        }

        static IEnumerator RunPart(SelfTestRun run)
        {
            var it = parts != null ? parts.Item(Prop) : null;
            if (!run.Check("Rail Kit's Prop is read", it != null, parts == null ? "items\\gameparts was not read" : parts.Status.ToString())) yield break;
            Vector3 at = Vector3.zero, fwd = Vector3.forward;
            yield return Range(run, (a, f) => { at = a; fwd = f; });
            GameObject prop = null;
            yield return run.Spawn(it.ContentId, at, g => prop = g);
            if (!run.Check("the Prop is spawned", prop != null)) yield break;
            run.Arms.Steady(prop);
            prop.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(Vector3.up, fwd), Vector3.up));
            yield return run.WaitGame(1f);
            var node = prop.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Node);
            var drawn = node != null ? node.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null).ToList() : null;
            run.Check("its node Game Part draws the Glock's slide", drawn != null && drawn.Count > 0, node == null ? "no node Game Part" : (drawn?.Count ?? 0) + " meshes under it");
            run.Stage("the picture", 300f);
            // from the prop's side and a little from its front, so the slide on the box shows its length
            yield return Docs.Frame(run, "part_box", new[] { prop }, -prop.transform.right + prop.transform.forward * 0.35f, new Docs.Look { Elevation = 25f, WidthShare = 0.6f, MinShare = 0.3f });
        }
    }
}
