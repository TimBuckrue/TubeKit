// TubeKit for Unity's part of the level feature "spawns" (the reading part is Editor\Shared\SpawnsFeature.cs): every
// TubeKit Spawn of the level's scene becomes a spawn in levels.json, by its kind (SpawnKind.Editor.cs), with its place,
// its turn, when it starts, and, when it waits for a signal, the node of its object (the object is then a node, so the
// signal can name it). The checks of each kind come with their fixes. The TubeKit Level has no field of its own for
// spawns: the component is the whole interface. A spawn that waits is started by a TubeKit On Signal set to Spawn on
// its object: the motion feature's menu offers the word there through SignalWordLabel and CanDo.
using System.Collections.Generic;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class SpawnsFeature
    {
        internal override bool IsContent(GameObject go)
        {
            var s = go.GetComponent<TubeKitSpawn>();
            return s != null && s.starts == SpawnStarts.Signal;
        }

        internal override bool Handles(Component c) => c is TubeKitSpawn;

        // the action word "spawn" in TubeKit On Signal's menu: offered on an object whose TubeKit Spawn waits for a signal
        internal override string SignalWordLabel(string word) => word == DoSpawn ? "Spawn" : null;

        // a spawn that waits starts only by a TubeKit On Signal set to Spawn on its object: the motion feature warns without one
        internal override IEnumerable<KeyValuePair<GameObject, string>> WaitForAction(LevelExport e)
        {
            var list = new List<KeyValuePair<GameObject, string>>();
            foreach (var s in e.Find<TubeKitSpawn>())
                if (s != null && s.starts == SpawnStarts.Signal) list.Add(new KeyValuePair<GameObject, string>(s.gameObject, DoSpawn));
            return list;
        }

        internal override bool CanDo(string word, GameObject go)
        {
            if (word != DoSpawn || go == null) return false;
            var s = go.GetComponent<TubeKitSpawn>();
            return s != null && s.starts == SpawnStarts.Signal;
        }

        internal override void Export(LevelExport e)
        {
            var part = new SpawnsPart();
            e.Lvl.Parts.Set(part);
            var spawns = e.Find<TubeKitSpawn>();
            ExportMoreVendos(e, part);
            if (spawns.Count == 0) return;
            if (spawns.Count > MostSpawns)
                e.Error("The level has " + spawns.Count + " TubeKit Spawns. A level has at most " + MostSpawns + ". Remove some.", spawns[MostSpawns]);
            var se = new SpawnExport(e);
            var byKind = new Dictionary<SpawnKind, List<KeyValuePair<TubeKitSpawn, LvlSpawn>>>();
            foreach (var spawn in spawns)
            {
                var kind = SpawnKinds.Of(spawn.kind);
                if (kind == null)
                {
                    var i = e.Error("The TubeKit Spawn on " + spawn.name + " has the kind \"" + spawn.kind + "\", which this TubeKit does not know. Choose a kind.", spawn);
                    var s0 = spawn;
                    i.FixLabel = "Make it an Item Spawn";
                    i.Fix = () => ExportFix.Change("Set the spawn's kind", s0, () => s0.kind = SpawnKinds.All[0].Word);
                    continue;
                }
                var t = spawn.transform;
                var s = new LvlSpawn
                {
                    Index = part.List.Count,
                    Kind = kind,
                    Pos = new[] { t.position.x, t.position.y, t.position.z },
                    Rot = Rot(t.rotation),
                    Starts = spawn.starts == SpawnStarts.Signal ? StartsOnSignal : StartsOnLoad,
                };
                if (s.WaitsForSignal)
                {
                    int node = e.NodeIndex(spawn.gameObject);
                    if (node < 0)
                    {
                        e.Error("The TubeKit Spawn on " + spawn.name + " waits for a signal, but its object is not exported, so no signal can name it.", spawn);
                        continue;
                    }
                    s.Node = node;
                }
                if (!kind.Export(se, spawn, s)) continue;
                part.List.Add(s);
                if (!byKind.TryGetValue(kind, out var mine)) byKind[kind] = mine = new List<KeyValuePair<TubeKitSpawn, LvlSpawn>>();
                mine.Add(new KeyValuePair<TubeKitSpawn, LvlSpawn>(spawn, s));
            }
            foreach (var kv in byKind) kv.Key.ExportAll(se, kv.Value);
        }

        /// <summary>the game's VendO, as an item the game places</summary>
        internal const string VendoItem = "extref://footlong.base/VendO";

        /// <summary>
        /// a VendO for each TubeKit VendO Place after the first: the first is the level's own VendO, which the level
        /// moves (LevelPass), and each further one is the game's VendO item placed there when the level loads. A
        /// course has no VendO, so it gets none
        /// </summary>
        static void ExportMoreVendos(LevelExport e, SpawnsPart part)
        {
            if (CourseFeature.IsCourseScene(e.Scene)) return;
            var places = e.Find<TubeKitVendoPlace>();
            var item = SpawnKinds.Of("item");
            if (item == null) return;
            for (int i = 1; i < places.Count; i++)
            {
                var t = places[i].transform;
                var s = new LvlSpawn
                {
                    Index = part.List.Count,
                    Kind = item,
                    Pos = new[] { t.position.x, t.position.y, t.position.z },
                    Rot = Rot(t.rotation),
                    Starts = StartsOnLoad,
                };
                s.Parts.Set(new ItemSpawn { Id = VendoItem });
                part.List.Add(s);
            }
        }

        static float[] Rot(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (m < 1e-6f) return new float[] { 0, 0, 0, 1 };
            return new[] { q.x / m, q.y / m, q.z / m, q.w / m };
        }

        internal override void Write(JsonOut.Obj o, LvlLevel l)
        {
            var list = Of(l);
            if (list.Count == 0) return;
            var arr = new JsonOut.Arr();
            foreach (var s in list)
            {
                var so = new JsonOut.Obj();
                so.Add("kind", JsonOut.Text(s.Kind.Word));
                so.Add("pos", JsonVec(s.Pos));
                if (!(s.Rot[0] == 0f && s.Rot[1] == 0f && s.Rot[2] == 0f && s.Rot[3] == 1f)) so.Add("rot", JsonVec(s.Rot));
                if (s.Starts != StartsOnLoad) so.Add("starts", JsonOut.Text(s.Starts));
                if (s.Node.HasValue) so.Add("node", JsonOut.Int(s.Node.Value));
                s.Kind.Write(so, s);
                arr.Add(so);
            }
            o.Add("spawns", arr);
        }

        internal static JsonOut.Node JsonVec(float[] a)
        {
            var arr = new JsonOut.Arr();
            foreach (var x in a) arr.Add(JsonOut.Num(x));
            return arr;
        }

        internal override string Since => "1.2.0";

        internal override string OlderTubeKit(LvlLevel l) => Of(l).Count > 0 ? "builds the level without its placed items and enemies" : null;
    }
}
