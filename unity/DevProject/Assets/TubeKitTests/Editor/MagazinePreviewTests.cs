// Preview Magazine on TubeKit Firearm (MagazinePreview.cs): the magazine's root seats where the game seats it (the Well
// point's place and turn, as the in-game suite templates-well measures on TestWellPistol, else the template's well moved
// by the action point), the Well Entry gives the faint magazine at the path's start, the magazine is chosen as the
// guide says, its top round follows Top Position, the check line measures only the two models' own meshes, and the switch
// and the choice are saved in no prefab and change no export. On the sample sheets (tests\sheets\vectors): made-up
// numbers, nothing of the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class MagazinePreviewTests
    {
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        /// <summary>Runs body with the sample sheets, the switch as given, and no open profile, and puts them back.</summary>
        static void WithSamples(bool on, Action body)
        {
            string was = TemplateSheets.FolderOverride;
            bool wasOn = MagazinePreview.On;
            var wasProfile = Ui.OpenProfile;
            TemplateSheets.FolderOverride = Repo("tests", "sheets", "vectors");
            MagazinePreview.On = on;
            MagazinePreview.ForgetAll();
            try { body(); }
            finally
            {
                TemplateSheets.FolderOverride = was;
                MagazinePreview.On = wasOn;
                Ui.OpenProfile = wasProfile;
                MagazinePreview.ForgetAll();
            }
        }

        /// <summary>A pistol on the sample sheet's pistol, with a frame and a slide.</summary>
        static GameObject Pistol(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("F_" + id, Color.gray), new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mats.Plain("S_" + id, Color.gray), new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            return root;
        }

        /// <summary>A magazine on the sample sheet's magazine, its body raised by up meters.</summary>
        static GameObject Magazine(string id, float up = 0f)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitMagazine>().template = "SampleMagazine";
            Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("B_" + id, Color.gray), new Vector3(0f, -0.031f + up, 0.001f), null, new Vector3(0.024f, 0.124f, 0.034f));
            return root;
        }

        static GameObject Point(GameObject gun, string name, PointRole role, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(gun.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<TubeKitPoint>().role = role;
            return go;
        }

        /// <summary>The gun and the magazines saved as prefabs in a profile that is the open one.</summary>
        static TubeKitFirearm InProfile(string folder, GameObject gun, params GameObject[] mags)
        {
            var g = Items.SavePrefab(gun, folder);
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.items.Add(g);
            foreach (var m in mags) profile.items.Add(Items.SavePrefab(m, folder));
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            Ui.OpenProfile = profile;
            MagazinePreview.ForgetAll();
            return g.GetComponent<TubeKitFirearm>();
        }

        static void Near(Matrix4x4 m, Vector3 pos, Quaternion rot, string what)
        {
            var at = m.MultiplyPoint3x4(Vector3.zero);
            T.True((at - pos).magnitude < 1e-6f, what + ": the place " + at.ToString("F6") + ", want " + pos.ToString("F6"));
            T.True(Quaternion.Angle(m.rotation, rot) < 0.01f, what + ": the turn is off by " + Quaternion.Angle(m.rotation, rot) + " degrees");
        }

        // ------------------------------------------------------------------------------------------ the seat
        [TkTest]
        static void SeatIsTheWellPointAsTheGameSeatsIt()
        {
            WithSamples(true, () =>
            {
                // TestWellPistol of tests\templates\mod\items\well: the in-game suite templates-well checks that a locked
                // magazine's root sits on this Well node (1 mm, 1 degree). The preview must put it there, to the number
                var pos = new Vector3(0f, -0.0302f, 0.0386f);
                var rot = new Quaternion(0.190809f, 0f, 0f, 0.981627f);
                var gun = Pistol("SeatWell");
                Point(gun, "Well", PointRole.Well, pos, rot);
                var sheet = TemplateSheets.Get("SamplePistol", "firearm");
                T.True(MagazinePreview.Seat(gun.GetComponent<TubeKitFirearm>(), sheet, out var seat, out var entry), "a Well point seats the magazine");
                Near(seat, pos, rot, "the seat on the Well point");
                T.False(entry.HasValue, "no Well Entry, no faint magazine at the path's start");
                // the gun turned and moved in the scene: the seat stays in the gun's frame
                gun.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(10f, 40f, 0f));
                MagazinePreview.Seat(gun.GetComponent<TubeKitFirearm>(), sheet, out seat, out _);
                Near(seat, pos, rot, "the seat of the moved gun");
                gun.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                // a Well Entry 32 mm below: the faint magazine at its place, turned as the well
                var entryPos = pos + rot * new Vector3(0f, -0.032f, 0f);
                Point(gun, "Well Entry", PointRole.WellEntry, entryPos, Quaternion.identity);
                MagazinePreview.Seat(gun.GetComponent<TubeKitFirearm>(), sheet, out seat, out entry);
                T.Need(entry.HasValue, "a Well Entry gives the faint magazine");
                Near(entry.Value, entryPos, rot, "the magazine at the path's start, turned as the well");
            });
        }

        [TkTest]
        static void SeatOnTheTemplatesWellMovesWithTheAction()
        {
            WithSamples(true, () =>
            {
                var sheet = TemplateSheets.Get("SamplePistol", "firearm");
                var well = sheet.Point("well");
                T.Need(well != null, "the sample pistol's sheet has its well");
                var gun = Pistol("SeatTemplate");
                var g = gun.GetComponent<TubeKitFirearm>();
                // the template's well: the sheet holds the game's MagazineWell transform, and the game seats the root on it
                T.True(MagazinePreview.Seat(g, sheet, out var seat, out var entry), "the template's well seats the magazine");
                Near(seat, SheetMath.V(well.Pos), SheetMath.Q(well.Rot), "the seat on the template's well");
                T.False(entry.HasValue, "no faint magazine without a Well point");
                // an Action point 12 mm forward and 3 mm up moves the well by as much, its turn kept
                var action = sheet.Point("action");
                var move = new Vector3(0f, 0.003f, 0.012f);
                Point(gun, "Action", PointRole.Action, SheetMath.V(action.Pos) + move, Quaternion.identity);
                MagazinePreview.Seat(g, sheet, out seat, out _);
                Near(seat, SheetMath.V(well.Pos) + move, SheetMath.Q(well.Rot), "the seat moved with the action");
                // no sheet and no Well point: nothing to seat on
                T.False(MagazinePreview.Seat(g, null, out _, out _), "no sheet, no Well point: no seat");
            });
        }

        // ------------------------------------------------------------------------------------------ the magazine
        [TkTest]
        static void ChoosesTheMagazineAsTheGuideSays()
        {
            WithSamples(true, () =>
            {
                string folder = Ctx.Assets("MagPreviewChoice");
                var own = Magazine("ChoiceOwnFit");
                own.GetComponent<TubeKitMagazine>().fit = "own:OtherFit";
                var gun = InProfile(folder, Pistol("ChoicePistol"), Magazine("ChoiceA"), own);
                var plan = MagazinePreview.Plan(gun);
                T.Need(plan.Why == null, "the plan draws: " + plan.Why);
                T.Equal(1, plan.Choices.Count, "one magazine of the gun's fit: " + string.Join(", ", plan.Choices.Select(c => c.Label)));
                T.Equal("ChoiceA", plan.Chosen.Label, "it is drawn with no choice to make");
                T.Equal("Magazine drawn as ChoiceA, from its prefab.", plan.LookLine, "its line");

                // a second magazine of the fit: a choice, the first by default, kept per user
                var gun2 = InProfile(Ctx.Assets("MagPreviewChoice2"), Pistol("ChoicePistol2"), Magazine("ChoiceB"), Magazine("ChoiceC"));
                var p2 = MagazinePreview.Plan(gun2);
                T.Equal(2, p2.Choices.Count, "two magazines of the fit");
                T.Equal("ChoiceB", p2.Chosen.Label, "the first by default");
                MagazinePreview.Choose(gun2, "ChoiceC");
                T.Equal("ChoiceC", MagazinePreview.Plan(gun2).Chosen.Label, "the one chosen");
                MagazinePreview.Choose(gun2, "");

                // no magazine of the mod: a game magazine of the fit, when the content list knows one
                var own3 = Magazine("ChoiceOwnFit3");
                own3.GetComponent<TubeKitMagazine>().fit = "own:OtherFit";
                var gun3 = InProfile(Ctx.Assets("MagPreviewChoice3"), Pistol("ChoicePistol3"), own3);
                var p3 = MagazinePreview.Plan(gun3);
                if (p3.Why != null) T.Equal(MagazinePreview.NoMagazine, p3.Why, "no magazine known at all");
                else T.True(p3.Chosen.GameId != null && p3.Chosen.Magazine == null, "a game magazine of the fit");
            });
        }

        [TkTest]
        static void TopRoundFollowsTopPosition()
        {
            WithSamples(true, () =>
            {
                var mag = Magazine("TopFollows");
                var m = mag.GetComponent<TubeKitMagazine>();
                m.ownStack = true;
                m.stack.topPosition = new OptionalVector3(new Vector3(0f, 0.05f, 0f));
                var gun = InProfile(Ctx.Assets("MagPreviewTop"), Pistol("TopPistol"), mag);
                var plan = MagazinePreview.Plan(gun);
                T.Need(plan.Why == null && plan.Rounds != null && plan.Rounds.Places != null, "the plan places rounds: " + (plan.Why ?? plan.Rounds?.Why));
                T.Near(new[] { 0f, 0.05f, 0f }, plan.Rounds.Places.RoundPos[0], 1e-6f, "the top round at Top Position, in the magazine's frame");
            });
        }

        // ------------------------------------------------------------------------------------------ the check line
        [TkTest]
        static void CheckLineMeasuresOnlyTheModels()
        {
            WithSamples(true, () =>
            {
                var gun = InProfile(Ctx.Assets("MagPreviewLow"), Pistol("LowPistol"), Magazine("LowMag"));
                var plan = MagazinePreview.Plan(gun);
                var above = MagazinePreview.Above(gun, plan);
                T.Need(above.HasValue, "both models have meshes");
                T.True(above.Value < 0f, "the starter-sized magazine stays under the gun's top: " + above.Value);
                T.True(MagazinePreview.AboveLine(above) == null, "no line");

                var high = InProfile(Ctx.Assets("MagPreviewHigh"), Pistol("HighPistol"), Magazine("HighMag", 0.06f));
                var hp = MagazinePreview.Plan(high);
                var ha = MagazinePreview.Above(high, hp);
                T.Need(ha.HasValue && ha.Value > 0.001f, "a magazine raised 60 mm reaches above the gun: " + ha);
                string line = MagazinePreview.AboveLine(ha);
                T.True(line != null && line.StartsWith("The magazine's top is ") && line.EndsWith(" mm above the gun's top."), "the line: " + line);
                T.True(MagazinePreview.AboveLine(-0.0005f) == null && MagazinePreview.AboveLine(0.0009f) == null, "a millimeter or less says nothing");

                // a gun with no mesh of its own: silent
                var bare = Items.Root("BarePistol");
                bare.AddComponent<TubeKitFirearm>().template = "SamplePistol";
                var bg = InProfile(Ctx.Assets("MagPreviewBare"), bare, Magazine("BareMag", 0.06f));
                T.False(MagazinePreview.Above(bg, MagazinePreview.Plan(bg)).HasValue, "no gun mesh, no check");
            });
        }

        // ------------------------------------------------------------------------------------------ nothing saved or exported
        [TkTest]
        static void SwitchAndChoiceAreNotSavedOrExported()
        {
            WithSamples(false, () =>
            {
                string folder = Ctx.Assets("MagPreviewSaved");
                var gun = InProfile(folder, Pistol("SavedPistol"), Magazine("SavedMagA"), Magazine("SavedMagB"));
                string path = AssetDatabase.GetAssetPath(gun.gameObject);
                var off = File.ReadAllBytes(Files.Full(path));
                string dirOff = Path.Combine(Ctx.DiskDir, "magpreview_off");
                var r1 = ItemExporter.Export(new[] { gun.gameObject }, dirOff, new ExportOptions { Source = "TubeKit tests" });
                T.Need(r1 != null && r1.Ok, "the export with the preview off: " + Issues.Text(r1?.Issues));

                MagazinePreview.On = true;
                MagazinePreview.Choose(gun, "SavedMagB");
                T.Equal("SavedMagB", MagazinePreview.Plan(gun).Chosen.Label, "the choice is kept");
                PrefabUtility.SavePrefabAsset(gun.gameObject);
                T.True(off.SequenceEqual(File.ReadAllBytes(Files.Full(path))), "the gun's prefab saved with the preview on is the same file, byte for byte");
                string dirOn = Path.Combine(Ctx.DiskDir, "magpreview_on");
                var r2 = ItemExporter.Export(new[] { gun.gameObject }, dirOn, new ExportOptions { Source = "TubeKit tests" });
                T.Need(r2 != null && r2.Ok, "the export with the preview on: " + Issues.Text(r2?.Issues));
                var a = Directory.GetFiles(dirOff, "*", SearchOption.AllDirectories).Select(f => f.Substring(dirOff.Length)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var b = Directory.GetFiles(dirOn, "*", SearchOption.AllDirectories).Select(f => f.Substring(dirOn.Length)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                T.Equal(string.Join(",", a), string.Join(",", b), "the same files are exported");
                foreach (var f in a.Intersect(b))
                    T.True(File.ReadAllBytes(dirOff + f).SequenceEqual(File.ReadAllBytes(dirOn + f)), f + " is the same, byte for byte");
                MagazinePreview.Choose(gun, "");
            });
        }
    }
}
