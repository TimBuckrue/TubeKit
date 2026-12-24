// item-grab-points.md's place against the docs' own model (tests\docs\shotmod\art\Mug.obj): imported by Unity and
// wrapped by the Prop starter as item-prop-from-model.md does, its Handle lies on the mug's -x side, the side the page's
// turn is for, and step 6's Position lies on the handle's outer side. The page's text holds the same numbers as the
// DocShots fixture (DocShots.MugGripPosition), so a change to the model, the starter, or the page that moves the grip off
// the handle fails here.
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class DocsMugTests
    {
        static string Repo(params string[] parts) =>
            Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", Path.Combine(parts)));

        [TkTest]
        static void GripOfTheGrabPointsPageIsOnTheHandle()
        {
            string src = Repo("tests", "docs", "shotmod", "art", "Mug.obj");
            T.Need(File.Exists(src), "the docs' mug model is at " + src);
            string obj = Ctx.AssetDir + "/Mug.obj";
            File.Copy(src, Files.Full(obj), true);
            AssetDatabase.ImportAsset(obj, ImportAssetOptions.ForceSynchronousImport);
            var model = T.Need(AssetDatabase.LoadAssetAtPath<GameObject>(obj), "the model imports");
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(model);
            placed.name = "Mug";
            GameObject mug;
            try
            {
                mug = Starters.Make(StarterKind.Prop, Ctx.AssetDir + "/DocsMug.prefab", "DocsMug", "Mug", placed, false, out string why);
                T.Need(mug != null, "the Prop starter wraps the model: " + why);
            }
            finally { if (placed != null) Object.DestroyImmediate(placed); }
            string problem = DocShots.MugGripProblem(mug, DocShots.MugGripPosition);
            T.True(problem == null, "step 6's Position " + DocShots.MugGripPosition.ToString("F3") + " lies on the outer side of the handle, on the mug's -x side"
                                    + (problem == null ? "" : ": " + problem));
            string page = File.ReadAllText(Repo("docs", "weenies", "item-grab-points.md"));
            T.True(page.Contains("**Position** to " + DocShots.MugGripPositionPage), "item-grab-points.md step 6 gives the Position " + DocShots.MugGripPositionPage);
            // the turn is no number on the page: Turn as the Game's sets it, and the fixture's turn is what the game's mug gives
            T.False(page.Contains("**Rotation** to"), "item-grab-points.md sets no Rotation by hand");
            T.True(page.Contains("**Turn as the Game's**"), "item-grab-points.md turns the grip with Turn as the Game's");
            T.True(page.Contains("`LootItem_CoffeeMug`"), "item-grab-points.md copies the coffee mug's hold, which the turn is for");
        }
    }
}
