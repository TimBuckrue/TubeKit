// The item sheet's files (docs\ITEM_SHEET.md): <ID>.item.json, one game item's objects, renderers, and materials, and
// itemsheet.json, the run's list of items and problems, written last. The meshes are .itemmesh files in the hand sheet's
// mesh format (HandMeshFile), and the base maps .item.png files (HandTextures). Written by ItemSheets in the game.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TubeKit.Backend
{
    internal sealed class ItemSheetObjectData
    {
        internal string Name, Path, Parent;
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
        internal bool Active = true, Item;
    }

    internal sealed class ItemSheetRendererData
    {
        internal string Path, File, Mesh;
        internal bool Skinned, Enabled = true;
        internal int Vertices, Triangles, Submeshes;
        /// <summary>per submesh, a material's name, or null</summary>
        internal readonly List<string> Materials = new List<string>();
    }

    internal sealed class ItemSheetMaterialData
    {
        internal string Name, Shader, Texture, BaseMap;
        internal int[] Size;
        internal float[] Color;
    }

    /// <summary>one game item's &lt;ID&gt;.item.json</summary>
    internal sealed class ItemSheetFile
    {
        internal const string FormatName = "tubekit.item";
        internal const int Version = 1;
        internal const string Suffix = ".item.json", MeshSuffix = ".itemmesh", PictureSuffix = ".item.png";

        readonly string tubekit, retubed, game, unity;
        internal string Id, ContentId, Name;
        internal readonly List<ItemSheetObjectData> Objects = new List<ItemSheetObjectData>();
        internal readonly List<ItemSheetRendererData> Renderers = new List<ItemSheetRendererData>();
        internal readonly List<ItemSheetMaterialData> Materials = new List<ItemSheetMaterialData>();
        internal readonly List<string> Problems = new List<string>();

        internal ItemSheetFile(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        internal void Problem(string what, string why) => Problems.Add((what ?? "") + ": " + (why ?? "it could not be read"));

        internal ItemSheetMaterialData Material(string name)
        {
            foreach (var m in Materials) if (m.Name == name) return m;
            return null;
        }

        internal string ToJson()
        {
            var w = new JsonOut();
            w.Open('{');
            w.Key("format").Str(FormatName);
            w.Key("version").Int(Version);
            w.Key("id").Str(Id);
            w.Key("contentId").Str(ContentId);
            w.Key("name").Str(Name ?? "");
            w.Key("tubekit").Str(tubekit);
            w.Key("retubed").Str(retubed);
            w.Key("game").Str(game);
            w.Key("unity").Str(unity);
            w.Key("written").Str(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            w.Key("objects").Open('[');
            foreach (var o in Objects)
            {
                w.Item().Inline('{');
                w.Key("name").Str(o.Name);
                w.Key("path").Str(o.Path);
                w.Key("parent").Str(o.Parent);
                w.Key("pos").Vec(o.Pos);
                w.Key("rot").Vec(o.Rot);
                w.Key("scale").Vec(o.Scale);
                w.Key("active").Bool(o.Active);
                w.Key("item").Bool(o.Item);
                w.Close('}');
            }
            w.Close(']');
            w.Key("renderers").Open('[');
            foreach (var r in Renderers)
            {
                w.Item().Inline('{');
                w.Key("path").Str(r.Path);
                w.Key("file").Str(r.File);
                w.Key("mesh").Str(r.Mesh);
                w.Key("skinned").Bool(r.Skinned);
                w.Key("enabled").Bool(r.Enabled);
                w.Key("vertices").Int(r.Vertices);
                w.Key("triangles").Int(r.Triangles);
                w.Key("submeshes").Int(r.Submeshes);
                w.Key("materials").Inline('[');
                foreach (var m in r.Materials) { if (m == null) w.Null(); else w.Str(m); }
                w.Close(']');
                w.Close('}');
            }
            w.Close(']');
            w.Key("materials").Open('[');
            foreach (var m in Materials)
            {
                w.Item().Inline('{');
                w.Key("name").Str(m.Name);
                w.Key("shader").Str(m.Shader);
                w.Key("texture").Str(m.Texture);
                w.Key("size");
                if (m.Size == null) w.Null();
                else w.Inline('[').Int(m.Size[0]).Int(m.Size[1]).Close(']');
                w.Key("baseMap").Str(m.BaseMap);
                w.Key("color").Vec(m.Color);
                w.Close('}');
            }
            w.Close(']');
            w.Key("problems").Strs(Problems);
            w.Close('}');
            return w.Text();
        }

        internal bool Write(string path) => TemplateSheetFile.WriteText(path, ToJson());
    }

    /// <summary>itemsheet.json: the items a run wrote and its problems, written last</summary>
    internal sealed class ItemSheetRunFile
    {
        internal const string FormatName = "tubekit.itemsheet";
        internal const int Version = 1;
        internal const string FileName = "itemsheet.json";

        readonly string tubekit, retubed, game, unity;
        internal readonly List<string> Asked = new List<string>();
        readonly List<string[]> items = new List<string[]>();
        internal readonly List<string> Problems = new List<string>();

        internal ItemSheetRunFile(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        internal int Count => items.Count;

        internal void Item(string id, string contentId, string name, string file) => items.Add(new[] { id ?? "", contentId, name ?? "", file ?? "" });

        /// <summary>one line: "what: why"</summary>
        internal void Problem(string what, string why) => Problems.Add((what ?? "") + ": " + (why ?? "it could not be read"));

        internal string ToJson()
        {
            var w = new JsonOut();
            w.Open('{');
            w.Key("format").Str(FormatName);
            w.Key("version").Int(Version);
            w.Key("tubekit").Str(tubekit);
            w.Key("retubed").Str(retubed);
            w.Key("game").Str(game);
            w.Key("unity").Str(unity);
            w.Key("written").Str(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            w.Key("asked").Strs(Asked);
            w.Key("items").Open('[');
            foreach (var it in items)
            {
                w.Item().Inline('{');
                w.Key("id").Str(it[0]);
                w.Key("contentId").Str(it[1]);
                w.Key("name").Str(it[2]);
                w.Key("file").Str(it[3]);
                w.Close('}');
            }
            w.Close(']');
            w.Key("problems").Strs(Problems);
            w.Key("complete").Bool(true);
            w.Close('}');
            return w.Text();
        }

        internal bool Write(string path) => TemplateSheetFile.WriteText(path, ToJson());
    }
}
