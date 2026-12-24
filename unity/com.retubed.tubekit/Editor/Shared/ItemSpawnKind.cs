// COPY of src\Levels\Features\Spawns\ItemSpawnKind.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The spawn kind "item" (SpawnKind.cs): a game item, such as a target, a gun, or a crate, or an item of the same package,
// placed once when the level loads (or when a signal starts it). It is a normal item from then on: the player takes it,
// vault scenes save it, and Clear Everything removes it until the level is loaded again. The game's part is
// ItemSpawnKind.Game.cs, TubeKit for Unity's is Editor\Levels\Features\ItemSpawnKind.Editor.cs, Python's is
// python\tubekit_py\levelfeatures\spawnkinds\item.py.
//
// Its field: "id", a game item's full content ID ("extref://footlong.base/Target_PopSteelPlate20cm"), or the ID of an
// item in items.json beside the level ("Crate"). An item of the package that items.json does not have (or left out) is
// a warning, and the spawn is left out. Whether the game has a content ID is known only in the game: there an unknown
// one is skipped with one log line.
using System;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal sealed partial class ItemSpawnKind : SpawnKind
    {
        internal override string Word => "item";
        internal override string Label => "Item";
        internal override int Order => 100;

        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");

        internal const string IdRule = "must be a full content ID that starts with extref://, or the ID of an item in items.json.";

        internal override bool Read(LevelRead r, JValue v, string path, LvlSpawn s)
        {
            string id = LevelReader.ReqText(v, "id", path + ".id");
            if (id.StartsWith("extref://", StringComparison.Ordinal))
            {
                if (!SpawnsFeature.IsContentId(id)) throw new LevelReader.Mistake(path + ".id", IdRule);
                s.Parts.Set(new ItemSpawn { Id = id });
                return true;
            }
            if (!IdChars.IsMatch(id)) throw new LevelReader.Mistake(path + ".id", IdRule);
            PkgItem own = null;
            if (r.Items != null)
                foreach (var it in r.Items.Items)
                    if (it.Id == id) { own = it; break; }
            if (own == null)
            {
                r.Warn(path + ".id", "items.json has no item " + id + ", so the spawn is left out.");
                return false;
            }
            s.Parts.Set(new ItemSpawn { Id = id, Own = true, ContentId = own.ContentId });
            return true;
        }

        internal override string Digest(LvlSpawn s)
        {
            var i = s.Parts.Get<ItemSpawn>();
            return i == null ? "-" : (i.Own ? "own " : "game ") + i.Id + (i.ContentId != null ? " " + i.ContentId : "");
        }
    }

    /// <summary>what the kind "item" read of a spawn</summary>
    internal sealed class ItemSpawn
    {
        /// <summary>a game item's full content ID, or the ID of an item of the package (Own)</summary>
        internal string Id;
        /// <summary>true: Id names an item of items.json beside the level</summary>
        internal bool Own;
        /// <summary>an own item's content ID when items.json gives one, else null (the mod's own then)</summary>
        internal string ContentId;
    }
}
