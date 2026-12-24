// Palmed Magazine (Editor\Hands\PalmPreview.cs), on the made-up hand sheet in tests\hands\vectors, whose slide grip
// carries made-up palming points: the second magazine's place by the game's rule (its component at the first one's
// component times the secondary point times the inverse of the reference point) with numbers worked out apart, the
// popup only on a magazine's palm grip, the meshes Yours draws, the line when Template's has no item sheet, and the
// line on a palm grip whose hand sheet is older than Palmed Magazine.
using System;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class PalmPreviewTests
    {
        static string Vectors => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "hands", "vectors"));

        static HandItemGrabPoint SlideGrip()
        {
            var r = HandSheetReader.ReadItemFile(Path.Combine(Vectors, "SamplePistol" + HandItemSheet.Suffix));
            T.Need(r.Value != null, "the sample item reads: " + r.Error);
            var g = HandContext.Find(r.Value, "Slide/_SlideGrip", false);
            T.Need(g != null && g.Palm != null, "the sample's slide grip has palming points");
            return g;
        }

        static Matrix4x4 M(HandItemPlace p) => Matrix4x4.TRS(SheetMath.V(p.Pos), SheetMath.Q(p.Rot), Vector3.one);

        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-5f) return false;
            return true;
        }

        [TkTest]
        static void SecondMagazineSitsByTheGamesRule()
        {
            var palm = SlideGrip().Palm;
            foreach (bool left in new[] { false, true })
            {
                var second = PalmPreview.SecondRoot(palm, left);
                var f = M(palm.Frame);
                var r = M(left ? palm.ReferenceLeft : palm.ReferenceRight);
                var s = M(left ? palm.SecondaryLeft : palm.SecondaryRight);
                // the second magazine's reference point lands on the first one's secondary point
                T.True(Near(second * f * r, f * s), (left ? "left" : "right") + ": the second one's reference point is on the first one's secondary point");
            }
            // the same numbers worked out apart (tests\hands\test_handsheet.py's made-up points)
            var at = PalmPreview.SecondRoot(palm, false).GetColumn(3);
            T.True((new Vector3(at.x, at.y, at.z) - new Vector3(0.008959f, 0.035379f, -0.011734f)).magnitude < 2e-6f, "right: the second root at (0.008959, 0.035379, -0.011734), got " + at.ToString("F6"));
            at = PalmPreview.SecondRoot(palm, true).GetColumn(3);
            T.True((new Vector3(at.x, at.y, at.z) - new Vector3(-0.01086f, 0.035379f, -0.01f)).magnitude < 2e-6f, "left: the second root at (-0.01086, 0.035379, -0.01), got " + at.ToString("F6"));
            T.True(PalmPreview.SecondRoot(null, false) == Matrix4x4.identity, "no palming: where it is");
        }

        [TkTest]
        static void PopupOnlyOnAMagazinesPalmGrip()
        {
            string hands = HandSheets.FolderOverride, items = ItemSheets.FolderOverride;
            var show = PalmPreview.Show;
            string empty = Path.Combine(Path.GetTempPath(), "tk_palm_no_items_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(empty);
            try
            {
                HandSheets.FolderOverride = Vectors;
                ItemSheets.FolderOverride = empty;
                var mag = Items.Root("PalmMag");
                mag.AddComponent<TubeKitMagazine>().template = "SamplePistol";
                var body = Items.Prim(mag, PrimitiveType.Cube, "Body", Mats.Plain("PalmMagBody", Color.gray), new Vector3(0f, -0.04f, 0f), null, new Vector3(0.02f, 0.08f, 0.03f));
                var off = Items.Prim(mag, PrimitiveType.Cube, "Off", Mats.Plain("PalmMagOff", Color.gray));
                off.GetComponent<MeshRenderer>().enabled = false;
                var palmHands = Items.Child(mag, "Hands Palm").AddComponent<TubeKitHandShapes>();
                palmHands.grabPoint = "_SlideGrip";
                var mainHands = Items.Child(mag, "Hands Main").AddComponent<TubeKitHandShapes>();
                mainHands.grabPoint = "_MainGrip";
                var ctx = HandContext.Of(palmHands);
                T.Need(ctx.Ready, "the tool is ready on the magazine: " + ctx.Missing);
                T.True(PalmPreview.Applies(ctx), "the popup on the palm grip");
                T.False(PalmPreview.Applies(HandContext.Of(mainHands)), "no popup on a grip with no palming");
                var drawn = PalmPreview.Renderers(mag.GetComponent<TubeKitItem>());
                T.True(drawn.Count == 1 && drawn[0].gameObject == body, "Yours draws the magazine's meshes that are switched on");

                PalmPreview.Show = PalmShow.Yours;
                T.True(PalmPreview.Why(ctx) == null, "Yours has no line");
                PalmPreview.Show = PalmShow.Template;
                T.Equal("Template's needs the item sheet of SamplePistol. Make Sheets reads it.", PalmPreview.Why(ctx), "Template's with no item sheet");

                // the same grip on a gun: no popup, a gun has no palming
                var gun = Items.Root("PalmGun");
                gun.AddComponent<TubeKitFirearm>().template = "SamplePistol";
                var gunHands = Items.Child(gun, "Hands Slide").AddComponent<TubeKitHandShapes>();
                gunHands.grabPoint = "_SlideGrip";
                T.False(PalmPreview.Applies(HandContext.Of(gunHands)), "no popup on a gun");
            }
            finally
            {
                HandSheets.FolderOverride = hands;
                ItemSheets.FolderOverride = items;
                PalmPreview.Show = show;
                try { Directory.Delete(empty, true); } catch (Exception) { }
            }
        }

        [TkTest]
        static void OlderSheetSaysReadHandsAgain()
        {
            var mag = Items.Root("PalmOldMag");
            var kind = mag.AddComponent<TubeKitMagazine>();
            HandContext Make(string name, string tubekit, bool palm) => new HandContext
            {
                Kind = kind,
                Grip = new HandGrip(),
                SheetPoint = new HandItemGrabPoint { Name = name, Path = name, Palm = palm ? new HandItemPalm() : null },
                ItemSheet = new HandItemSheet { TubeKit = tubekit },
            };
            T.True(PalmPreview.SheetTooOld(Make("_MagPalm_Grab", "1.1.1", false)), "a palm grip read by 1.1.1 gets the line");
            T.True(PalmPreview.SheetTooOld(Make("_MagPalm_Grab", null, false)), "and one that names no TubeKit");
            T.False(PalmPreview.SheetTooOld(Make("_MagPalm_Grab", "1.2.0", false)), "not one read by 1.2.0");
            T.False(PalmPreview.SheetTooOld(Make("_MainGrab", "1.1.1", false)), "not a grip that is no palm grip");
            T.False(PalmPreview.SheetTooOld(Make("_MagPalm_Grab", "1.1.1", true)), "not a grip with palming points");
            T.Equal("The hand sheet is older than Palmed Magazine. Read Hands again.", PalmPreview.OldSheet, "the line's words");
        }
    }
}
