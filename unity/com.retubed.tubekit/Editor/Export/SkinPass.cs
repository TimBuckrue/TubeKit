// A skin on the game's items (item package format 8): TubeKit Skin on the root of a prefab of its own, exported into the
// package's top-level skins list. The checks follow the run time's rules (src\Items\Backend\Skins), with the item sheet
// of each item (docs\ITEM_SHEET.md) where the project has one: a material the item does not have, one on another shader,
// one without a base map that only takes a tint, a Replace map of another size than the game's, and a Base Map that is
// mostly the game's own texture, which a mod may not ship. A row that changes nothing is not exported.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed class SkinPass
    {
        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");

        /// <summary>The side of the grid the game's-pixels check samples on both textures.</summary>
        internal const int Grid = 64;
        /// <summary>A sample is the game's when every channel is within this of the item sheet's picture.</summary>
        internal const int Tolerance = 10;

        internal readonly GameObject Root;
        internal readonly TubeKitSkin Skin;
        internal PkgSkin Pkg;
        internal int Errors;
        readonly IssueList issues;
        readonly PackageBuild build;

        /// <summary>True when a row changes nothing: no map, no tint, no strength. It is not exported.</summary>
        internal static bool Empty(TubeKitSkinMaterial r) =>
            r == null || (r.baseMap == null && r.normalMap == null && r.packedMap == null && !r.tint.set && !r.normalStrength.set);

        internal SkinPass(GameObject root, IssueList issues, PackageBuild build)
        {
            Root = root;
            Skin = root != null ? root.GetComponent<TubeKitSkin>() : null;
            this.issues = issues;
            this.build = build;
        }

        /// <summary>The skin's ID for the issues' lines, or the prefab's name.</summary>
        internal string Id => Skin != null && !string.IsNullOrWhiteSpace(Skin.id) ? Skin.id.Trim() : Root != null ? Root.name : "skin";

        Issue Error(string message, UnityEngine.Object context)
        {
            Errors++;
            return issues.Error(message, context, Id);
        }

        Issue Warn(string message, UnityEngine.Object context) => issues.Warning(message, context, Id);

        internal void Run()
        {
            var s = Skin;
            if (s == null) return;
            if (Root.GetComponent<TubeKitItem>() != null)
                Error("A skin is not an item. Remove TubeKit Item from " + Root.name + ", or put the skin on a prefab of its own.", s);
            var p = new PkgSkin { Id = (s.id ?? "").Trim(), Name = (s.skinName ?? "").Trim() };
            if (p.Id.Length == 0) Error("The skin has no ID. Give it one of letters, digits, and underscores.", s);
            else if (!IdChars.IsMatch(p.Id)) Error("The skin's ID " + p.Id + " may hold only letters, digits, and underscores.", s);
            if (p.Name.Length == 0) Error("The skin has no Name. Give it the name players see on the Skins page.", s);

            var sheets = new List<KeyValuePair<string, ItemSheet>>();
            for (int k = 0; k < (s.items ?? new List<string>()).Count; k++)
            {
                string id = (s.items[k] ?? "").Trim();
                if (id.Length == 0) { Error("Line " + (k + 1) + " of Items is empty. Choose a game item or remove the line.", s); continue; }
                if (id.IndexOf(' ') >= 0) { Error("The item " + id + " is not a game item's ID. Choose one such as G17Gen3.", s); continue; }
                if (p.Items.Contains(id)) { Error("The item " + id + " is listed twice. Remove one line.", s); continue; }
                p.Items.Add(id);
                ItemCheck(id, s);
                var r = Ui.Try(() => ItemSheets.Read(id), null);
                if (r == null)
                {
                    var w = Warn(ItemSheets.ReadLine(ItemSheets.IdOf(id)) + " Until then the skin's materials are not checked.", s);
                    w.FixLabel = ItemRead.Label;
                    w.Fix = () => ItemRead.Start(new List<string> { ItemSheets.IdOf(id) });
                }
                else if (r.Value == null)
                {
                    var w = Warn("The item sheet of " + id + " does not read: " + r.Error + " Read the item again.", s);
                    w.FixLabel = ItemRead.Label;
                    w.Fix = () => ItemRead.Start(new List<string> { ItemSheets.IdOf(id) });
                }
                else sheets.Add(new KeyValuePair<string, ItemSheet>(id, r.Value));
            }
            if (p.Items.Count == 0 && (s.items == null || s.items.Count == 0))
                Error("The skin names no game item. Add the game items it is for, such as G17Gen3.", s);

            var names = new HashSet<string>(StringComparer.Ordinal);
            var rows = s.materials ?? new List<TubeKitSkinMaterial>();
            for (int k = 0; k < rows.Count; k++)
            {
                var row = rows[k];
                if (row == null || Empty(row)) continue;
                string name = (row.material ?? "").Trim();
                if (name.Length == 0) { Error("Line " + (k + 1) + " of Materials names no material. Choose one of the item's materials, or remove the line.", s); continue; }
                if (!names.Add(name)) { Error("The material " + name + " is in the list twice. Keep one line.", s); continue; }
                var m = Material(row, name, s, sheets);
                if (m != null) p.Materials.Add(m);
            }
            if (p.Materials.Count == 0 && Errors == 0)
                Error("The skin changes nothing. Read the item, then give one of its materials a Base Map or a Tint.", s);
            Pkg = p;
        }

        /// <summary>The item against the game's content list, when there is one: a game item it does not have is a warning.</summary>
        void ItemCheck(string id, TubeKitSkin s)
        {
            var listed = ContentIdField.Ids(IdKind.GameItem);
            if (listed == null || listed.Count == 0) return;
            string shortId = ItemSheets.IdOf(id);
            foreach (var l in listed) if (l == shortId || l == id) return;
            Warn(id + " is not in the game's content list. Choose a game item, or refresh the list in the TubeKit window.", s);
        }

        PkgSkinMaterial Material(TubeKitSkinMaterial row, string name, TubeKitSkin s, List<KeyValuePair<string, ItemSheet>> sheets)
        {
            var m = new PkgSkinMaterial { Material = name, Mode = row.mode == SkinMode.Replace ? PackageReader.Replace : PackageReader.Overlay };
            bool maps = row.baseMap != null || row.normalMap != null || row.packedMap != null;
            // against each item's sheet: the material is there, on the standard shader, with a base map when maps are given
            foreach (var kv in sheets)
            {
                var sheet = kv.Value;
                var own = sheet.OwnMaterials();
                var sm = own.Contains(name) ? sheet.Material(name) : null;
                if (sm == null)
                {
                    Error(kv.Key + " has no material " + name + ". Its materials: " + (own.Count == 0 ? "none" : string.Join(", ", own.ToArray())) + ".", s);
                    continue;
                }
                if (!sm.Standard)
                {
                    Error("The material " + name + " of " + kv.Key + " is on the shader " + (sm.Shader ?? "(none)") + ", not the game's standard shader, so a skin cannot change it. Remove the line.", s);
                    continue;
                }
                if (sm.Texture == null && maps)
                {
                    var e = Error("The material " + name + " of " + kv.Key + " has no base map, so a skin can only tint it. Keep only the Tint and the Normal Strength.", s);
                    e.FixLabel = "Keep only the Tint";
                    e.Fix = () => ExportFix.Change("Keep only the Tint", s, () => { row.baseMap = null; row.normalMap = null; row.packedMap = null; });
                    continue;
                }
                if (row.baseMap != null && sm.Size != null && row.mode == SkinMode.Replace && (row.baseMap.width != sm.Size[0] || row.baseMap.height != sm.Size[1]))
                    Warn("The Base Map of " + name + " is " + row.baseMap.width + " x " + row.baseMap.height + ", and the game's is " + sm.Size[0] + " x " + sm.Size[1]
                         + ". It draws, but not as sharp as the game's. Make it " + sm.Size[0] + " x " + sm.Size[1] + ".", row.baseMap);
                if (row.baseMap != null) GamePixels(row, name, sm, s);
            }

            if (row.baseMap != null)
            {
                if (!TextureConvert.IsSrgb(row.baseMap) && !IsF45T(row.baseMap))
                    Warn("The Base Map " + row.baseMap.name + " is imported with sRGB off, so its colors come out pale. Turn on sRGB (Color Texture) in its import settings.", row.baseMap);
                // an overlay is laid over the game's by its alpha, so its alpha is kept
                m.Base = MapFile(row.baseMap, row.mode == SkinMode.Replace ? F45T.Kind.Color : F45T.Kind.ColorAlpha, s) ?? Placeholder(row.baseMap);
            }
            if (row.normalMap != null)
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(row.normalMap)) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    var i = Warn("The Normal Map " + row.normalMap.name + " is not imported as a normal map, so the item is lit wrongly. Set its Texture Type to Normal map.", row.normalMap);
                    i.FixLabel = "Import as a normal map";
                    i.Fix = () => SetImport(ti, t => t.textureType = TextureImporterType.NormalMap);
                }
                m.Normal = MapFile(row.normalMap, F45T.Kind.Normal, s) ?? Placeholder(row.normalMap);
            }
            if (row.packedMap != null)
            {
                if (row.mode != SkinMode.Replace)
                {
                    var i = Warn("The Packed Map of " + name + " is used only in Replace mode, so it is left out. Set Mode to Replace, or remove it.", s);
                    i.FixLabel = "Remove the Packed Map";
                    i.Fix = () => ExportFix.Change("Remove the Packed Map", s, () => row.packedMap = null);
                }
                else
                {
                    if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(row.packedMap)) is TextureImporter pi && pi.sRGBTexture)
                    {
                        var i = Warn("The Packed Map " + row.packedMap.name + " holds linear data but is imported as sRGB. Turn off sRGB (Color Texture) in its import settings.", row.packedMap);
                        i.FixLabel = "Turn off sRGB";
                        i.Fix = () => SetImport(pi, t => t.sRGBTexture = false);
                    }
                    m.Packed = MapFile(row.packedMap, F45T.Kind.Packed, s) ?? Placeholder(row.packedMap);
                }
            }
            if (row.tint.set)
            {
                var c = row.tint.value;
                if (!(c.r >= 0f && c.r <= 1f && c.g >= 0f && c.g <= 1f && c.b >= 0f && c.b <= 1f && c.a >= 0f && c.a <= 1f))
                    Error("The Tint of " + name + " must be a color from 0 to 1 in each channel, with no HDR intensity. Turn it off for the game's.", s);
                m.Color = new[] { Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a) };
            }
            if (row.normalStrength.set)
            {
                if (float.IsNaN(row.normalStrength.value) || float.IsInfinity(row.normalStrength.value))
                    Error("The Normal Strength of " + name + " must be a number. Turn it off for the game's.", s);
                else m.NormalScale = row.normalStrength.value;
            }
            return m;
        }

        // ------------------------------------------------------------------------------------------ the game's pixels
        /// <summary>
        /// The share of a Base Map that is the game's own texture, sampled on a Grid by Grid grid at the same UVs of both
        /// pictures, each channel within Tolerance. In Overlay mode only the solid samples (alpha 128 or more) count, and
        /// counted says how many there were. -1 when a picture is missing.
        /// </summary>
        internal static float SameShare(Color32[] mine, int mw, int mh, Color32[] game, int gw, int gh, bool overlay, out int counted)
        {
            counted = 0;
            if (mine == null || game == null || mw <= 0 || mh <= 0 || gw <= 0 || gh <= 0) return -1f;
            int same = 0;
            for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                {
                    float u = (x + 0.5f) / Grid, v = (y + 0.5f) / Grid;
                    var a = mine[Mathf.Min(mh - 1, (int)(v * mh)) * mw + Mathf.Min(mw - 1, (int)(u * mw))];
                    if (overlay && a.a < 128) continue;
                    var b = game[Mathf.Min(gh - 1, (int)(v * gh)) * gw + Mathf.Min(gw - 1, (int)(u * gw))];
                    counted++;
                    if (Math.Abs(a.r - b.r) <= Tolerance && Math.Abs(a.g - b.g) <= Tolerance && Math.Abs(a.b - b.b) <= Tolerance) same++;
                }
            return counted == 0 ? 0f : (float)same / counted;
        }

        /// <summary>
        /// True when a Base Map is mostly the game's own texture: half or more of what counts is the game's, and in Overlay
        /// mode at least a quarter of the map is solid.
        /// </summary>
        internal static bool MostlyGame(float share, int counted, bool overlay) =>
            share >= 0.5f && (!overlay || counted >= Grid * Grid / 4);

        void GamePixels(TubeKitSkinMaterial row, string name, ItemSheetMaterial sm, TubeKitSkin s)
        {
            var game = ItemSheets.Picture(sm);
            if (game == null) return;
            var mine = Pixels(row.baseMap);
            if (mine == null) return;
            bool overlay = row.mode != SkinMode.Replace;
            float share = SameShare(mine.Data, mine.Width, mine.Height, game.GetPixels32(), game.width, game.height, overlay, out int counted);
            if (!MostlyGame(share, counted, overlay)) return;
            Error(overlay
                ? "The Base Map of " + name + " is mostly the game's own texture where it is solid. A mod may not ship the game's art. Save only your own paint on a clear layer."
                : "The Base Map of " + name + " is mostly the game's own texture. A mod may not ship the game's art. Set Mode to Overlay, and save only your own paint on a clear layer.",
                row.baseMap);
        }

        /// <summary>A texture's pixels as it holds them: its own when it is readable, else through the graphics card. Null when neither works.</summary>
        static TextureConvert.Pixels Pixels(Texture2D t)
        {
            if (t == null) return null;
            try
            {
                if (t.isReadable) return new TextureConvert.Pixels { Data = t.GetPixels32(), Width = t.width, Height = t.height };
            }
            catch (Exception) { }
            return TextureConvert.Copy(t, true, out _);
        }

        // ------------------------------------------------------------------------------------------ the maps
        string MapFile(Texture2D tex, F45T.Kind kind, TubeKitSkin s)
        {
            if (build == null) return null;
            int before = build.Issues.CountOf(IssueLevel.Error);
            string path = MaterialBridge.ExportMap(tex, kind, build, s, "the skin " + Id);
            if (path == null || build.Issues.CountOf(IssueLevel.Error) > before) Errors++;
            return path;
        }

        static string Placeholder(Texture2D tex) => "tex/" + ExportText.MakeId(tex.name.Length > 0 ? tex.name : "map") + ".f45t";

        static bool IsF45T(Texture tex)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            return !string.IsNullOrEmpty(path) && path.EndsWith(".f45t", StringComparison.OrdinalIgnoreCase);
        }

        static void SetImport(TextureImporter importer, Action<TextureImporter> change)
        {
            if (importer == null) return;
            change(importer);
            importer.SaveAndReimport();
            ExportCache.Bump();
        }
    }
}
