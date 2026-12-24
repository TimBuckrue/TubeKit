// The game part suites. Each starts in the Hub.
//   parts          the props of items\parts as a player gets them: Part Box draws the G17Gen3's slide on its Slide node
//                  and a whole Modern1911 on its Whole node, with the game's own meshes and materials, each where its node
//                  is, the Modern1911's colliders with it, and Part No Colliders the same item without them. Then every
//                  copy of both game items destroyed and unused assets unloaded: the Part Box in the level and a new one
//                  still draw meshes that are there. Part Mistakes is built with its right part and without the two that
//                  are wrong. After a level change a new Part Box draws again. Pictures at each step
//   parts-control  no package: TubeKit holds no game item for a part
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitSkinsTest
{
    public partial class SkinsTestMod
    {
        static void AddPartSuites()
        {
            Mod.SelfTest.Suite("parts", PartsSuite.Run, new SelfTestOptions { TimeLimitSeconds = 1200f });
            Mod.SelfTest.Suite("parts-control", PartsSuite.Control, new SelfTestOptions { TimeLimitSeconds = 300f });
        }
    }

    internal static class PartsSuite
    {
        const string Box = "PartBox", NoColliders = "PartNoColliders", Mistakes = "PartMistakes";

        static string Cid(string id) => SkinsTestMod.Package?.Item(id)?.ContentId ?? id;

        static Transform Node(GameObject g, string name) => g == null ? null : g.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>the renderers TubeKit copied under a node (its children's, not the node's own)</summary>
        static List<MeshRenderer> Drawn(Transform node) =>
            node == null ? new List<MeshRenderer>() : node.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.transform != node).ToList();

        static bool Whole(List<MeshRenderer> rs, out string detail)
        {
            var bad = rs.Where(r => r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh == null || r.GetComponent<MeshFilter>().sharedMesh.vertexCount == 0
                                    || r.sharedMaterials.Length == 0 || r.sharedMaterials.Any(m => m == null)).ToList();
            detail = $"{rs.Count} renderers, {bad.Count} without a mesh or a material: " + string.Join(", ", bad.Take(5).Select(r => r.name));
            return rs.Count > 0 && bad.Count == 0;
        }

        /// <summary>both of a Part Box's parts drawn whole</summary>
        static bool BoxWhole(GameObject box, out string detail)
        {
            bool a = Whole(Drawn(Node(box, "Slide")), out var da);
            bool b = Whole(Drawn(Node(box, "Whole")), out var db);
            detail = "Slide: " + da + "; Whole: " + db;
            return box != null && a && b;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 60f);
            yield return run.WaitGame(1f);
            var pkg = SkinsTestMod.Package;
            var got = pkg != null ? pkg.Items.Select(i => i.Id).ToArray() : new string[0];
            if (!run.Check("the package was read: format 8, the three props", pkg != null && pkg.Status.IsAvailable && pkg.FormatVersion == 8 && got.SequenceEqual(new[] { Box, NoColliders, Mistakes }),
                           pkg == null ? "no package" : $"{pkg.Status}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}")) yield break;

            run.Stage("Part Box: the slide and the whole Modern1911", 180f);
            Sk.Where(out var at, out var fwd, out var right);
            GameObject box = null, plain = null, gun = null, pistol = null;
            yield return Sk.SpawnAt(run, Cid(Box), at - right * 0.2f, right, x => box = x);
            yield return Sk.SpawnAt(run, Sk.G17, at + right * 0.2f + Vector3.up * 0.1f, right, x => pistol = x);
            yield return Sk.SpawnAt(run, Sk.M1911, at + right * 0.2f - Vector3.up * 0.1f, right, x => gun = x);
            var slide = Node(box, "Slide");
            var slideDrawn = Drawn(slide);
            run.Check("the Slide node draws the slide with a mesh and materials", Whole(slideDrawn, out var d), d);
            var gameSlide = Node(pistol, "G17Gen3_Slide");
            var gameMats = gameSlide != null && gameSlide.GetComponent<MeshRenderer>() != null ? gameSlide.GetComponent<MeshRenderer>().sharedMaterials : new Material[0];
            var mine = slide != null ? slide.Find("G17Gen3_Slide") : null;
            var mineR = mine != null ? mine.GetComponent<MeshRenderer>() : null;
            run.Check("the slide shares the game's own mesh and material objects", mineR != null && gameSlide != null
                      && mine.GetComponent<MeshFilter>().sharedMesh == gameSlide.GetComponent<MeshFilter>().sharedMesh && mineR.sharedMaterials.SequenceEqual(gameMats),
                      mineR == null ? "no slide under the node" : $"mesh {mine.GetComponent<MeshFilter>().sharedMesh?.GetInstanceID()} materials {Sk.Describe(mineR.sharedMaterials)}; the game's {Sk.Describe(gameMats)}");
            run.Check("the slide sits at its node's place", mine != null && (mine.position - slide.position).magnitude < 0.0005f && Quaternion.Angle(mine.rotation, slide.rotation) < 0.1f,
                      mine == null ? "none" : $"{mine.position} at node {slide.position}");
            int gameCount = gun != null ? gun.GetComponentsInChildren<MeshRenderer>(true).Length : -1;
            var whole = Drawn(Node(box, "Whole"));
            run.Check("the Whole node draws every renderer of a Modern1911", Whole(whole, out d) && whole.Count == gameCount, d + $"; a spawned Modern1911 has {gameCount}");
            run.Check("no script of the game came with the parts", Node(box, "Whole").GetComponentsInChildren<MonoBehaviour>(true).Length == 0,
                      string.Join(", ", Node(box, "Whole").GetComponentsInChildren<MonoBehaviour>(true).Select(m => m.GetType().Name)));
            int cols = Node(box, "Whole").GetComponentsInChildren<Collider>(true).Length;
            run.Check("with colliders, the Modern1911's colliders came too", cols > 0, cols + " colliders");
            yield return Sk.Picture(run, "part_box_beside_g17_and_modern1911", at, fwd, 0.8f);
            yield return Sk.SpawnAt(run, Cid(NoColliders), at - right * 0.2f + Vector3.up * 0.25f, right, x => plain = x);
            var plainWhole = Node(plain, "Whole");
            run.Check("Part No Colliders draws the Modern1911 with no collider of it", Whole(Drawn(plainWhole), out d) && plainWhole.GetComponentsInChildren<Collider>(true).Length == 0,
                      d + "; colliders " + (plainWhole != null ? plainWhole.GetComponentsInChildren<Collider>(true).Length : -1));

            // the trap: every copy of the game items gone and unused assets unloaded, the parts must still have their meshes
            run.Stage("the game items gone and unloaded", 180f);
            Sk.Drop(pistol, gun, plain);
            foreach (var r in UnityEngine.Object.FindObjectsByType<Footlong.Serialization.SerializableObjectRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r != null && r.gameObject != box && (r.name.StartsWith(Sk.G17) || r.name.StartsWith(Sk.M1911))) UnityEngine.Object.Destroy(r.gameObject);
            yield return run.WaitGame(1f);
            var op = Resources.UnloadUnusedAssets();
            float t0 = Time.realtimeSinceStartup;
            while (!op.isDone && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return run.WaitGame(1f);
            run.Check("after the unload the Part Box in the level still draws whole", BoxWhole(box, out d), d);
            GameObject again = null;
            yield return Sk.SpawnAt(run, Cid(Box), at, right, x => again = x);
            run.Check("a Part Box spawned after the unload draws whole", BoxWhole(again, out d), d);
            yield return Sk.Picture(run, "part_boxes_after_the_unload", at - right * 0.1f, fwd, 0.8f);
            Sk.Drop(box, again);

            run.Stage("Part Mistakes", 120f);
            GameObject wrong = null;
            yield return Sk.SpawnAt(run, Cid(Mistakes), at, right, x => wrong = x);
            run.Check("Part Mistakes is built, its right part drawn", wrong != null && Whole(Drawn(Node(wrong, "Slide")), out d), wrong == null ? "nothing spawned" : d);
            run.Check("its node of an item the game does not have draws nothing", wrong != null && Node(wrong, "NoItem") != null && Node(wrong, "NoItem").childCount == 0);
            run.Check("its node of a path the item does not have draws nothing", wrong != null && Node(wrong, "NoPath") != null && Node(wrong, "NoPath").childCount == 0);
            run.Log("the two left out are each one line in the mod's log: \"Item PartMistakes: the game part of node NoItem is left out: ...\" and the same for NoPath");
            Sk.Drop(wrong);

            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(Sk.IndoorRange, 360f);
            yield return run.WaitGame(1.5f);
            run.Stage("after the level change", 120f);
            Sk.Where(out at, out fwd, out right);
            GameObject range = null;
            yield return Sk.SpawnAt(run, Cid(Box), at, right, x => range = x);
            run.Check("in the Indoor Range a Part Box draws whole", BoxWhole(range, out d), d);
            yield return Sk.Picture(run, "part_box_in_the_indoor_range", at, fwd, 0.6f);
            Sk.Drop(range);
        }

        public static IEnumerator Control(SelfTestRun run)
        {
            run.Stage("no mod with a game part", 60f);
            yield return run.WaitGame(1f);
            run.Check("this mod read no package", SkinsTestMod.Package == null);
            run.Check("TubeKit holds no game item for a part", Sk.Static("GameParts", "Held") is int n && n == 0, "" + Sk.Static("GameParts", "Held"));
        }
    }
}
