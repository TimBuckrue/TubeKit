// Kind gloves (item package format 7): TubeKit Gloves on the item's root. The template is a game glove, the maps are the
// author's own textures written as the package's .f45t files (a color map, a normal map, a packed map), and a value left
// off is the template's. The other half of ItemPass, as ItemPassTemplates is for the other kinds made from a template.
using System;
using System.Globalization;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>The words of the note on a glove with no node that draws.</summary>
        internal const string TemplatePickupNote = "The pickup object is the template's. Add a child with a mesh to give it a look of your own.";

        void DoGloves()
        {
            var g = gloves;
            var pg = new PkgGloves { Template = TemplateId(g.template, "glove", "Gloves_Tactical_1") };
            if (pg.Template.Length > 0) GloveTemplateCheck(pg.Template, g);

            // the maps: the base map is required, the others are the template's when left empty
            if (g.baseMap == null)
            {
                Error("The glove has no Base Map. Set the color map it draws on both hands.", g);
                pg.Base = "";
            }
            else
            {
                if (!TextureConvert.IsSrgb(g.baseMap) && !IsF45TAsset(g.baseMap))
                    Warn("The Base Map " + g.baseMap.name + " is imported with sRGB off, so its colors come out pale. Turn on sRGB (Color Texture) in its import settings.", g.baseMap);
                pg.Base = MapFile(g.baseMap, F45T.Kind.Color) ?? PlaceholderMap(g.baseMap);
            }
            if (g.normalMap != null)
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(g.normalMap)) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    var i = Warn("The Normal Map " + g.normalMap.name + " is not imported as a normal map, so the hands are lit wrongly. Set its Texture Type to Normal map.", g.normalMap);
                    i.FixLabel = "Import as a normal map";
                    i.Fix = () => SetImport(ti, t => t.textureType = TextureImporterType.NormalMap);
                }
                pg.Normal = MapFile(g.normalMap, F45T.Kind.Normal) ?? PlaceholderMap(g.normalMap);
            }
            if (g.packedMap != null)
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(g.packedMap)) is TextureImporter pi && pi.sRGBTexture)
                {
                    var i = Warn("The Packed Map " + g.packedMap.name + " holds linear data but is imported as sRGB. Turn off sRGB (Color Texture) in its import settings.", g.packedMap);
                    i.FixLabel = "Turn off sRGB";
                    i.Fix = () => SetImport(pi, t => t.sRGBTexture = false);
                }
                pg.Packed = MapFile(g.packedMap, F45T.Kind.Packed) ?? PlaceholderMap(g.packedMap);
            }
            if (g.tint.set)
            {
                var c = g.tint.value;
                if (!(c.r >= 0f && c.r <= 1f && c.g >= 0f && c.g <= 1f && c.b >= 0f && c.b <= 1f && c.a >= 0f && c.a <= 1f))
                    Error("The Tint must be a color from 0 to 1 in each channel, with no HDR intensity. Turn it off for the template's.", g);
                pg.Color = new[] { Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a) };
            }
            if (g.normalStrength.set)
            {
                if (!Finite(g.normalStrength.value)) Error("The Normal Strength must be a number. Turn it off for the template's.", g);
                else pg.NormalScale = g.normalStrength.value;
                if (g.normalMap == null)
                    Note("The Normal Strength works on the template's normal map, as the glove has no Normal Map of its own.", g);
            }

            // the pickup object: the template's unless a node draws
            bool draws = false;
            foreach (var n in Nodes) if (Draws(n)) { draws = true; break; }
            if (!draws) Note(TemplatePickupNote, g);
            Pkg.Gloves = pg;
        }

        /// <summary>The map's file in the package, added to the build once. Null without a build or on an error.</summary>
        string MapFile(Texture2D tex, F45T.Kind kind)
        {
            if (build == null) return null;
            int before = build.Issues.CountOf(IssueLevel.Error);
            string path = MaterialBridge.ExportMap(tex, kind, build, gloves, "the glove");
            if (path == null || build.Issues.CountOf(IssueLevel.Error) > before) Errors++;
            return path;
        }

        /// <summary>A path the reader takes, while the editor only checks (no build) or a map failed to convert.</summary>
        static string PlaceholderMap(Texture2D tex) => "tex/" + ExportText.MakeId(tex.name.Length > 0 ? tex.name : "map") + ".f45t";

        static void SetImport(TextureImporter importer, Action<TextureImporter> change)
        {
            if (importer == null) return;
            change(importer);
            importer.SaveAndReimport();
            ExportCache.Bump();
        }

        /// <summary>
        /// The template against the game's content list, when it lists gloves: a game item of another kind, or a glove that
        /// cannot be a template (its reason), is an error. One the list does not have is a warning. No list, or one older
        /// than gloves: not checked here, and TubeKit checks it in the game.
        /// </summary>
        void GloveTemplateCheck(string id, TubeKitGloves g)
        {
            var listed = Ui.Try(() => ContentList.ItemsOfKind(ContentList.Gloves), null);
            if (listed == null || listed.Count == 0) return;
            string kind = Ui.Try(() => ContentList.ItemField(id, "kind"), null);
            bool known = Ui.Try(() => ContentList.Label(ContentList.Items, id), null) != null || kind != null;
            if (kind == ContentList.Gloves)
            {
                if (Ui.Try(() => ContentList.IsTemplate(id), null) == false)
                {
                    string why = (Ui.Try(() => ContentList.ItemField(id, "templateWhy"), null) ?? "").Trim().TrimEnd('.');
                    Error("The template " + id + " cannot be a glove's template" + (why.Length > 0 ? ": " + why : "") + ". Choose another game glove.", g);
                }
                return;
            }
            if (kind != null || known)
                Error("The template " + id + " is not a glove item. Choose a game glove, such as Gloves_Tactical_1.", g);
            else
                Warn("The template " + id + " is not in the game's content list. Choose a game glove, or refresh the list in the TubeKit window.", g);
        }
    }
}
