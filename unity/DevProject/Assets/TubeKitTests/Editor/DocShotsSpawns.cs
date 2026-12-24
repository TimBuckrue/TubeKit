// DocShots for the pages of the level feature "spawns" (level-items.md, level-enemies.md, level-enemy-navigation.md):
// the docs level Yard in the states those pages leave it (PageLevelSpawns), and the search list of a TubeKit Spawn.
//
//   "level":  "items"       yard, then level-items.md steps 1 to 6: the Table, the AK74 and its magazine on it, and
//                            a classic popper 7.5 m and a plate 9 m downrange, before the walls, each box set on what is under it
//             "enemies"     yard, then level-enemies.md steps 1 to 6: the Guard behind the concrete wall, three
//                            Wanderers in the far corner, and the Patrol with three points
//             "navigation"  enemies, with a crate of cover, and Show Enemy Navigation on for the shot
//   "open":   "spawn-search" the search list of the target spawn's Item or Enemy field, as its search button opens it,
//             as a window of its own at the shot's size, with "search" typed into it
// The boxes have the items' sizes only with a game content list of TubeKit 1.2.0 or newer in the project.
using System;
using System.Collections.Generic;
using System.Reflection;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        /// <summary>the search list of a spawn's field, as a window DocShots can place, with the shot's "search" typed in</summary>
        static EditorWindow SpawnSearch(JValue s, UnityEngine.Object target)
        {
            var spawn = target as TubeKitSpawn;
            if (spawn == null) throw new ArgumentException("a spawn-search shot needs a TubeKitSpawn target");
            var rows = spawn.kind == "enemy" ? EnemySpawnKind.Rows() : ItemSpawnKind.Rows(spawn);
            if (rows.Count == 0) throw new InvalidOperationException("the search list is empty: the project has no game content list");
            CloseAll(typeof(ContentIdPicker));
            var w = ScriptableObject.CreateInstance<ContentIdPicker>();
            var t = typeof(ContentIdPicker);
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var all = t.GetField("all", f).GetValue(w) as System.Collections.IList;
            var rowType = t.GetNestedType("Row", BindingFlags.NonPublic);
            foreach (var r in rows)
            {
                object row = Activator.CreateInstance(rowType);
                string shown = string.IsNullOrEmpty(r.Shown) ? r.Value : r.Shown;
                rowType.GetField("Id", f).SetValue(row, r.Value);
                rowType.GetField("Shown", f).SetValue(row, shown);
                rowType.GetField("Label", f).SetValue(row, r.Label ?? "");
                rowType.GetField("Search", f).SetValue(row, (shown + " " + r.Value + " " + (r.Label ?? "")).ToLowerInvariant());
                all.Add(row);
            }
            t.GetField("search", f).SetValue(w, Str(s, "search", ""));
            t.GetField("focused", f).SetValue(w, true);
            t.GetMethod("Filter", f).Invoke(w, null);
            w.titleContent = new GUIContent("Search");
            w.Show();
            return w;
        }
    }

    /// <summary>the docs level in the states of the spawn pages, after PageLevel made it (PageLevel.Make calls Apply)</summary>
    internal static class PageLevelSpawns
    {
        internal const string AK74 = "extref://footlong.base/AK74", Magazine = "extref://footlong.base/AK74Magazine_545x39_Bakelite30rd";
        internal static readonly string[] Targets =
        {
            "extref://footlong.base/Item/Target_PopSteelClassicNoReset", "extref://footlong.base/Item/Target_PopSteelPlate20cm",
        };
        internal const string Greydog = "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee", SoSec = "extref://footlong.base/SosigProfile/SProfile_SoSecGuard_T0";

        internal static void Apply(Scene scene, string state)
        {
            NavOverlay.Show(scene, state == "navigation");
            if (state == "items") Items(scene);
            if (state == "enemies" || state == "navigation") Enemies(scene, state == "navigation");
        }

        static void Items(Scene scene)
        {
            Cube(scene, "Table", new Vector3(0f, 0.45f, 2f), new Vector3(1.6f, 0.9f, 0.8f));
            Physics.SyncTransforms();
            var gun = Item(scene, "AK74", AK74, new Vector3(-0.3f, 1f, 2.2f), Quaternion.Euler(0f, 0f, 90f));
            var mag = Item(scene, "Magazine", Magazine, new Vector3(0.4f, 1f, 1.8f), Quaternion.Euler(0f, 0f, 90f));
            var steel = new List<TubeKitSpawn>();
            for (int k = 0; k < Targets.Length; k++) steel.Add(Item(scene, "Steel " + (k + 1), Targets[k], new Vector3(-1.5f + 4f * k, 0f, 7.5f + 1.5f * k), Quaternion.Euler(0f, 180f, 0f)));
            foreach (var s in new[] { gun, mag }) Rest(s);
            foreach (var s in steel) Rest(s);
        }

        static void Enemies(Scene scene, bool cover)
        {
            var guard = Enemy(scene, "Guard", Greydog, new Vector3(-3f, 0f, 14f), 180f);
            guard.behavior = SpawnBehavior.Guard;
            var wanderers = Enemy(scene, "Wanderers", Greydog, new Vector3(8f, 0f, 10f), 0f);
            wanderers.behavior = SpawnBehavior.Wander;
            wanderers.radius = 4f;
            wanderers.count = 3;
            wanderers.respawn = 30f;
            var patrol = Enemy(scene, "Patrol", SoSec, new Vector3(-6f, 0f, 9f), 0f);
            patrol.behavior = SpawnBehavior.Patrol;
            foreach (var p in new[] { new Vector3(-6f, 0f, 13.5f), new Vector3(1f, 0f, 14.5f), new Vector3(-6f, 0f, 3f) })
            {
                var go = new GameObject("Point " + (patrol.transform.childCount + 1));
                go.transform.SetParent(patrol.transform, false);
                go.transform.position = p;
            }
            if (cover) Cube(scene, "Crate", new Vector3(4f, 0.6f, 6f), new Vector3(1.2f, 1.2f, 1.2f));
        }

        static TubeKitSpawn Item(Scene scene, string name, string id, Vector3 at, Quaternion rot)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, rot);
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = "item";
            s.item = id;
            return s;
        }

        static TubeKitSpawn Enemy(Scene scene, string name, string id, Vector3 at, float yaw)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = "enemy";
            s.enemy = id;
            return s;
        }

        /// <summary>the item's box set on what is under it, as the check's fix Lift it onto the ground below does</summary>
        static void Rest(TubeKitSpawn s)
        {
            var kind = SpawnKinds.Get<ItemSpawnKind>();
            var box = kind.Box(s);
            if (box == null) return;
            if (ItemSpawnKind.Lift(s, box.Value, out float dy)) s.transform.position += Vector3.up * dy;
        }

        static void Cube(Scene scene, string name, Vector3 at, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            go.transform.localScale = scale;
            Physics.SyncTransforms();
        }
    }
}
