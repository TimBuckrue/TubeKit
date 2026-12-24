// Game parts by reference (item package format 8, a node's gamePart): TubeKit Game Part on a node. The package holds the
// game item's ID, the part's path, and whether its colliders come. The game supplies the part when it runs. With the
// item's sheet in the project (docs\ITEM_SHEET.md) the part is checked against it: a part the item does not have, one the
// game cannot find by its path, and one that draws nothing. Without a sheet it is checked in the game, and a warning
// offers to read the item.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class ItemPass
    {
        /// <summary>The node's game part into its package node. True when the node has one (it then draws no mesh of its own).</summary>
        bool DoGamePart(Node node)
        {
            var go = node.Go;
            var gp = go.GetComponent<TubeKitGamePart>();
            if (gp == null) return false;
            if (node.IsRoot)
            {
                Error("TubeKit Game Part works on a child of the item, not on its root. Move it to a child.", gp);
                return true;
            }
            if (go.GetComponent<MeshRenderer>() != null || go.GetComponent<SkinnedMeshRenderer>() != null)
            {
                Error(Who(go) + " draws a mesh of its own and has a TubeKit Game Part. A node draws one of them. Move the game part to a child of its own, or remove the Mesh Renderer.", gp);
                return true;
            }
            string item = (gp.item ?? "").Trim();
            string part = (gp.part ?? "").Trim().Trim('/');
            if (item.Length == 0)
            {
                Error(Who(go) + " has a TubeKit Game Part with no item. Choose a game item, such as G17Gen3.", gp);
                return true;
            }
            if (item.IndexOf(' ') >= 0)
            {
                Error("The game part's item " + item + " on " + Who(go) + " is not a game item's ID. Choose one such as G17Gen3.", gp);
                return true;
            }
            if (part.Contains("//"))
            {
                Error("The game part's part " + part + " on " + Who(go) + " is not a path. Choose a part from the list.", gp);
                return true;
            }
            GamePartSheetCheck(go, gp, item, part);
            if (gp.colliders && template)
                Warn("A " + KindLabel + " takes its colliders from its nodes or its template, so the colliders of the game part on " + Who(go) + " are left out. Turn Colliders off.", gp);
            node.Pkg.GamePart = new PkgGamePart { Item = item, Part = part, Colliders = gp.colliders };
            if (node.Pkg.Materials.Count > 0) node.Pkg.Materials.Clear();
            return true;
        }

        void GamePartSheetCheck(GameObject go, TubeKitGamePart gp, string item, string part)
        {
            var listed = ContentIdField.Ids(IdKind.GameItem);
            if (listed != null && listed.Count > 0)
            {
                string shortId = ItemSheets.IdOf(item);
                bool found = false;
                foreach (var l in listed) if (l == shortId || l == item) { found = true; break; }
                if (!found) Warn(item + " is not in the game's content list. Choose a game item, or refresh the list in the TubeKit window.", gp);
            }
            var r = Ui.Try(() => ItemSheets.Read(item), null);
            if (r == null || r.Value == null)
            {
                string id = ItemSheets.IdOf(item);
                var w = Warn(r == null ? ItemSheets.ReadLine(id) + " Until then the part is not checked."
                                       : "The item sheet of " + item + " does not read: " + r.Error + " Read the item again.", gp);
                w.FixLabel = ItemRead.Label;
                w.Fix = () => ItemRead.Start(new List<string> { id });
                return;
            }
            var sheet = r.Value;
            if (part.IndexOf('#') >= 0)
            {
                Error("The part " + part + " of " + item + " is a second object of one name, which the game cannot find by its path. Choose another part.", gp);
                return;
            }
            var paths = sheet.PartPaths();
            if (sheet.Object(part) == null)
            {
                Error(item + " has no part " + part + ". Its parts that draw: " + PartList(paths) + ".", gp);
                return;
            }
            if (!paths.Contains(part))
                Error("The part " + (part.Length == 0 ? "(the whole item)" : part) + " of " + item + " draws nothing. Choose a part that draws: " + PartList(paths) + ".", gp);
        }

        static string PartList(List<string> paths)
        {
            var shown = new List<string>();
            foreach (var p in paths)
            {
                if (p.Length == 0) continue;
                if (shown.Count == 30) { shown.Add("and more"); break; }
                shown.Add(p);
            }
            return shown.Count == 0 ? "none" : string.Join(", ", shown.ToArray());
        }
    }
}
