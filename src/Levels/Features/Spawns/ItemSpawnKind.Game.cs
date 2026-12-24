// The game's part of the spawn kind "item" (ItemSpawnKind.cs reads it): the item is spawned through the game's own
// spawning, as the VendO spawns it, while the view is black, after the navigation. From then on it is a normal item of
// the scene: it goes with the scene when the player leaves, and Clear Everything removes it until the level is loaded
// again. A vault scene restore removes every item first. Whether the vault scene brings it back is the Saves backend's
// answer (SaveForms.KeptInVaultScenes): a game item yes, a mod item only while TubeKit's vault part is on. A spawn whose
// item is not kept is placed again after the restore, once, as enemies are.
//
// An item of the package is spawned by its content ID: its own from items.json, else the mod's. The game knows such an
// item when the VendO lists it, or when it is a round, magazine, or gun made from a game item. An ID the game does not
// have is one warning for the level, and the rest are placed.
using System.Collections;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class ItemSpawnKind
    {
        /// <summary>the longest one item may take to spawn, in seconds</summary>
        internal const float ItemSeconds = 10f;

        internal override IEnumerator Place(SpawnRun run, SpawnState st)
        {
            var s = st.Spawn;
            var item = s.Parts.Get<ItemSpawn>();
            if (item == null) yield break;
            string cid = ContentIdOf(run, item);
            var def = SpawnsGame.Item(cid);
            if (def == null)
            {
                run.Missing(cid, item.Own ? OwnMissing(run, item, cid) : $"the game has no item {cid}, so it is not placed.");
                yield break;
            }
            bool done = false;
            GameObject go = null;
            string error = null;
            SpawnsGame.SpawnItem(def, run.Position(s), run.Rotation(s), (g, e) => { go = g; error = e; done = true; });
            float until = Time.realtimeSinceStartup + ItemSeconds;
            while (!done && Time.realtimeSinceStartup < until && !run.Left) yield return null;
            if (!done)
            {
                if (!run.Left) run.Log.Warning($"{s.Path}: the item {cid} did not spawn in {ItemSeconds:0} s.");
                yield break;
            }
            if (go == null)
            {
                run.Log.Warning($"{s.Path}: the item {cid} did not spawn" + (error != null ? $" ({error})." : "."));
                yield break;
            }
            st.Objects.Add(go);
            st.KeptInVault = SpawnsGame.KeptInVaultScenes(go);
        }

        /// <summary>
        /// the vault scene patches (EnemiesGame.Patch, made once) and an update that places again, after a vault scene
        /// restore, each started spawn whose item vault scenes do not keep and whose objects the restore destroyed
        /// </summary>
        internal override void Begin(SpawnRun run, System.Collections.Generic.List<SpawnState> mine)
        {
            string why = EnemiesGame.Patch();
            if (why != null) run.Log.WarningOnce("vault-patch-items", "items of this mod that vault scenes do not keep are not placed again after a vault scene restore (" + why + ").");
            int seen = EnemiesGame.Restores;
            run.C.OnUpdate(() =>
            {
                if (run.Left || EnemiesGame.Restores == seen || Time.frameCount < EnemiesGame.RestoreFrame + 2) return;
                seen = EnemiesGame.Restores;
                int again = 0;
                foreach (var st in mine)
                {
                    if (!st.Started || st.KeptInVault || st.Objects.Count == 0) continue;
                    st.Objects.RemoveAll(o => o == null);
                    if (st.Objects.Count > 0) continue;
                    again++;
                    run.C.Start(Place(run, st), "placing " + st.Spawn.Path + " again after a vault scene restore");
                }
                if (again > 0) run.Log.Verbose($"a vault scene was restored: {again} items that vault scenes do not keep placed again");
            });
        }

        /// <summary>why the game does not know an item of the package, by what items.json says of it</summary>
        static string OwnMissing(SpawnRun run, ItemSpawn item, string cid)
        {
            PkgItem it = null;
            if (run.C.Items != null) foreach (var x in run.C.Items.Items) if (x.Id == item.Id) { it = x; break; }
            bool template = it != null && (it.Round != null || it.Magazine != null || it.Firearm != null);
            if (it != null && it.Vendo == null && !template)
                return $"the item {item.Id} of this mod is not placed: its VendO part is off, so the game does not know it ({cid}).";
            return $"the item {item.Id} of this mod is not placed: the game does not know it ({cid}). A mod with its own code lists its package's items with mod.Vendo.AddPackage, and only then the game knows them.";
        }

        /// <summary>the full content ID the game knows the spawn's item by</summary>
        internal static string ContentIdOf(SpawnRun run, ItemSpawn item) =>
            !item.Own ? item.Id : item.ContentId ?? run.C.Mod.ContentId("Item", item.Id);
    }
}
