// The placeholder tiles in the Hub's sandbox panel while mods prepare their levels (the original mod's building tile, made
// general). One copy of each shown tile per panel, last in the grid, checked every 0.5 seconds for panels the game
// builds later. Remove takes every copy out at once, so levels added in the same frame take the tile's place.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    internal static class PreparingTiles
    {
        static readonly List<PreparingTile> shown = new List<PreparingTile>();
        static bool running, warned;
        static string unavailable;
        static Sprite black;

        /// <summary>called from the Levels boot: null when tiles work, else why not</summary>
        internal static void Boot(string why)
        {
            unavailable = why;
        }

        internal static void Show(PreparingTile tile)
        {
            if (!TubeGame.IsMainThread)
            {
                Host.Post(() => Show(tile));
                return;
            }
            string why = unavailable ?? LevelSystem.Unavailable;
            if (why != null)
            {
                tile.Mod.Log.WarningOnce("tubekit-tile-off", "The placeholder tile in the Hub's sandbox panel cannot be shown: " + why + ".");
                return;
            }
            if (!tile.IsShown) return;
            lock (shown) if (!shown.Contains(tile)) shown.Add(tile);
            Pass();
            if (!running)
            {
                running = true;
                Host.Run(Keep());
            }
        }

        internal static void Remove(PreparingTile tile)
        {
            if (tile == null) return;
            if (!TubeGame.IsMainThread)
            {
                Host.Post(() => Remove(tile));
                return;
            }
            lock (shown) shown.Remove(tile);
            int up = tile.State.Remove();
            int n = 0;
            foreach (var go in tile.Copies.Values)
            {
                if (go == null) continue;
                try
                {
                    go.SetActive(false);
                    Object.Destroy(go);
                    n++;
                }
                catch (Exception) { }
            }
            tile.Copies.Clear();
            if (up > 0 || n > 0) tile.Mod.Log.Verbose($"the placeholder tile left the Hub's sandbox panel ({n})");
        }

        /// <summary>the tiles stay last in the grid when levels are added beside them</summary>
        internal static void KeepLast()
        {
            PreparingTile[] list;
            lock (shown) list = shown.ToArray();
            if (list.Length == 0) return;
            try { LevelGame.KeepLast(list); } catch (Exception) { }
        }

        static IEnumerator Keep()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                bool any;
                lock (shown) any = shown.Count > 0;
                if (!any) break;
                Pass();
            }
            running = false;
        }

        static void Pass()
        {
            PreparingTile[] list;
            lock (shown) list = shown.ToArray();
            if (list.Length == 0) return;
            try { LevelGame.TilePass(list); }
            catch (Exception e)
            {
                if (warned) return;
                warned = true;
                KitLog.Warning("the placeholder tile in the Hub's sandbox panel failed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }

        internal static Sprite BlackSprite()
        {
            if (black != null) return black;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "TubeKit preparing tile" };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            black = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            black.name = "TubeKit preparing tile";
            black.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return black;
        }
    }
}
