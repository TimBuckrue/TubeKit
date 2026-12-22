// The package in memory: items.json written and read back, mesh blobs, texture files, WAV files, and PackageBuild.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class ModelTests
    {
        // ------------------------------------------------------------------------------------------ items.json
        /// <summary>A document with every field of the format set to a value that is not its default.</summary>
        internal static PkgDoc FullDoc()
        {
            var d = new PkgDoc { Version = 1, MinReader = 1, Producer = "TubeKit tests", Source = "every field set" };
            d.Materials.Add(new PkgMaterial
            {
                Id = "Full", Base = "tex/base.f45t", Normal = "tex/normal.f45t", Packed = "tex/packed.f45t", EmissionMap = "tex/glow.f45t",
                Color = new[] { 0.5f, 0.25f, 1f, 0.5f }, NormalScale = 0.7f, Roughness = 0.3f, Metal = 0.9f,
                Emission = new[] { 2f, 1f, 0.5f, 1f }, Cutout = 0.4f, TwoSided = true, Blend = "additive",
                Tiling = new[] { 2f, 3f }, Offset = new[] { 0.1f, 0.2f },
            });
            d.Materials.Add(new PkgMaterial { Id = "Plain", Blend = "transparent", Color = new[] { 0.1f, 0.2f, 0.3f, 1f } });
            var m0 = new PkgMesh { Id = 0, Name = "Small", Off = 0, Len = 128, V = 3, I = 3, Flags = 1 | 2 | 4 | 8 | 32, Bounds = new[] { -1f, -2f, -3f, 1f, 2f, 3f } };
            m0.Sub.Add(new[] { 0, 3 });
            var m1 = new PkgMesh { Id = 5, Name = "Large", Off = 128, Len = 1680016, V = 70000, I = 6, Flags = 16 | 1 | 4 | 64, Bounds = new[] { 0f, 0f, 0f, 0.5f, 0.25f, 0.125f } };
            m1.Sub.Add(new[] { 0, 3 });
            m1.Sub.Add(new[] { 3, 3 });
            m1.Len = PackageReader.MeshBytes(m1.V, m1.I, m1.Flags) + 4;
            d.Meshes.Add(m0);
            d.Meshes.Add(m1);
            d.Sounds.Add(new PkgSound { Id = "click", File = "sfx/click.wav" });
            d.Sounds.Add(new PkgSound { Id = "thud", File = "sfx/thud.wav" });

            var a = new PkgItem
            {
                Index = 0, Id = "Everything", ContentId = "extref://tubekit.test.old/Item/Everything", Kind = "prop", Name = "Every Field",
                Mass = 2.5f, HasMass = true, Drag = 0.3f, AngularDrag = 0.4f, RecoilMass = 1.5f, Gravity = false, Kinematic = true,
            };
            var body = new PkgNode
            {
                Name = "Body", Pos = new[] { 0.1f, 0.2f, 0.3f }, Rot = new[] { 0f, 0.6f, 0f, 0.8f }, Scale = new[] { 1f, 2f, 3f },
                Mesh = 5, CastShadows = true, Role = "muzzle",
            };
            body.Materials.Add("Full");
            body.Materials.Add("Plain");
            body.Colliders.Add(new PkgCollider { Shape = "box", Center = new[] { 0.01f, 0.02f, 0.03f }, Size = new[] { 0.1f, 0.2f, 0.3f }, Surface = "MildSteel_10mm" });
            body.Colliders.Add(new PkgCollider { Shape = "sphere", Center = new[] { 0f, 0.1f, 0f }, Radius = 0.05f });
            body.Colliders.Add(new PkgCollider { Shape = "capsule", Radius = 0.02f, Height = 0.2f, Axis = 2, Surface = "WoodSpruce_48mm" });
            body.Colliders.Add(new PkgCollider { Shape = "convexMesh", Mesh = 0 });
            var lamp = new PkgNode
            {
                Name = "Lamp", Parent = "Body", Pos = new[] { 0f, 0f, 0.05f }, Primitive = "sphere", ShowWhen = "Light",
                Light = new PkgLight { Type = "spot", Color = new[] { 2f, 1f, 0.5f, 1f }, Intensity = 3f, Range = 20f, SpotAngle = 50f, InnerAngle = 20f, Shadows = true },
            };
            lamp.Materials.Add("Plain");
            a.Nodes.Add(body);
            a.Nodes.Add(lamp);
            a.Toggles.Add(new PkgToggle { Name = "Light", Button = "trigger", On = true, WhileAttached = false, MaxPress = 0.3f, SoundOn = "click", SoundOff = "thud" });
            a.Grab = new PkgGrab { Distance = false, DistanceWhileKinematic = true, TwoHanded = true, Volume = false, PullToPalm = false };
            a.Grab.Points.Add(new PkgGrabPoint
            {
                Name = "Handle", Node = "Body", CopyFrom = "Laser_Nstar", CopyPoint = "_MainGrip", Pos = new[] { 0f, 0.03f, -0.03f },
                Rot = new[] { 0.6f, 0f, 0f, 0.8f }, Shape = "edge", EdgeLength = 0.05f, Slide = true, NearOnly = true, Hands = "left",
                DistanceMultiplier = 2f, CopiesAround = 4, CopiesAxis = new[] { 0f, 0f, 1f },
            });
            a.Sounds["attach"] = "click";
            a.Sounds["detach"] = "click";
            a.Sounds["impact"] = "thud";
            a.Vendo = new PkgVendo { Name = "Shown Name", Type = "tool", Description = "Every field.", Icon = "icons/Everything.png" };
            a.Vendo.Folders.Add("path:Tools and Toys/Tests");
            a.Vendo.Folders.Add("game:ToolsAndToys");
            a.Vendo.Related.Add("Laser_Nstar");
            a.Vendo.Related.Add("extref://tubekit.test.old/Item/Other");

            var b = new PkgItem { Index = 1, Id = "Clip", Kind = "attachment", Name = "Clip On", Mass = 0.05f, HasMass = true, Grab = null, Vendo = null };
            var hull = new PkgNode { Name = "Hull", Mesh = 0 };
            hull.Materials.Add("Plain");
            var point = new PkgNode { Name = "RailPoint", Role = "attachPoint" };
            var sensor = new PkgNode { Name = "Sensor", Role = "mountTrigger", Pos = new[] { 0f, 0.002f, 0f } };
            sensor.Colliders.Add(new PkgCollider { Shape = "box", Size = new[] { 0.02f, 0.008f, 0.07f } });
            b.Nodes.Add(hull);
            b.Nodes.Add(point);
            b.Nodes.Add(sensor);
            b.Attachment = new PkgAttachment { Kind = "optic", RailFootprint = new[] { -0.03f, 0.04f }, AllowDirectGrab = false, RailSoundsFrom = "Laser_Nstar" };
            b.Attachment.Mounts.Add(PackageReader.Picatinny);
            b.Attachment.Mounts.Add("own:SmallRail");
            d.Items.Add(a);
            d.Items.Add(b);
            return d;
        }

        [TkTest]
        static void WriterRoundTrip()
        {
            var doc = FullDoc();
            string json = PackageWriter.ToJson(doc);
            T.Need(!string.IsNullOrEmpty(json), "PackageWriter.ToJson wrote something");
            var back = PackageReader.Read(json, null);
            T.Need(back.Error == null, "the reader read it: " + back.Error);
            T.Empty(back.Skipped.Select(s => s.Key + ": " + s.Value), "skipped items");
            T.Empty(back.Warnings, "reader warnings");
            T.Empty(DocDiff.Compare(doc, back, 1e-6f), "differences after writing and reading");
            T.True(back.Items.Count == 2 && back.Items[1].Grab == null, "a null grab stays null (no hand can take the item)");
            T.True(back.Items.Count == 2 && back.Items[1].Vendo == null, "a null vendo stays null");
        }

        [TkTest]
        static void WriterIsStable()
        {
            var doc = FullDoc();
            string a = PackageWriter.ToJson(doc), b = PackageWriter.ToJson(PackageReader.Read(a, null));
            T.Equal(a, b, "items.json written again from what was read");
            T.False(a.Contains("1,5") || a.Contains("0,3"), "numbers are written with invariant culture");
        }

        // ------------------------------------------------------------------------------------------ meshes
        static byte[] Pack(Mesh mesh, out PkgMesh layout)
        {
            layout = new PkgMesh();
            var bytes = MeshBlob.Pack(mesh, layout, out string why);
            T.Need(bytes != null, "MeshBlob.Pack of " + mesh.name + ": " + why);
            layout.Off = 0;
            layout.Len = bytes.Length;
            return bytes;
        }

        static int IndexTotal(Mesh m)
        {
            int n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += (int)m.GetIndexCount(s);
            return n;
        }

        [TkTest]
        static void MeshPackUnpackPack()
        {
            foreach (var mesh in Art.Shared.Meshes())
            {
                var a = Pack(mesh, out var la);
                T.True(a.Length >= PackageReader.MeshBytes(la.V, la.I, la.Flags), mesh.name + ": the blob holds what its layout needs");
                T.True(ImportFiles.CheckMesh(a, 0, a.Length, la.V, la.I, la.Flags, la.Sub.ToArray(), out _, out string why), mesh.name + ": the game's mesh check passes: " + why);
                var m2 = MeshBlob.Unpack(a, la, out string why2);
                if (!T.True(m2 != null, mesh.name + ": Unpack: " + why2)) continue;
                try
                {
                    T.Equal(mesh.vertexCount, m2.vertexCount, mesh.name + ": vertices after Unpack");
                    T.Equal(mesh.subMeshCount, m2.subMeshCount, mesh.name + ": submeshes after Unpack");
                    T.True(mesh.vertices.SequenceEqual(m2.vertices), mesh.name + ": positions are exact after Unpack");
                    T.True(mesh.GetTriangles(0).SequenceEqual(m2.GetTriangles(0)), mesh.name + ": indices are exact after Unpack");
                    var b = MeshBlob.Pack(m2, new PkgMesh(), out string why3);
                    T.True(b != null, mesh.name + ": Pack of the unpacked mesh: " + why3);
                    T.True(Files.SameBytes(a, b), mesh.name + ": Pack, Unpack, Pack gives the same bytes");
                }
                finally { UnityEngine.Object.DestroyImmediate(m2); }
            }
        }

        [TkTest]
        static void MeshLayout()
        {
            foreach (var mesh in Art.Shared.Meshes())
            {
                Pack(mesh, out var l);
                T.Equal(mesh.vertexCount, l.V, mesh.name + ": v");
                T.Equal(IndexTotal(mesh), l.I, mesh.name + ": i");
                T.Equal(mesh.subMeshCount, l.Sub.Count, mesh.name + ": sub count");
                for (int s = 0; s < Math.Min(mesh.subMeshCount, l.Sub.Count); s++)
                {
                    var d = mesh.GetSubMesh(s);
                    T.Equal(d.indexStart + "," + d.indexCount, l.Sub[s][0] + "," + l.Sub[s][1], mesh.name + ": sub[" + s + "]");
                }
                var bb = mesh.bounds;
                T.Near(new[] { bb.min.x, bb.min.y, bb.min.z, bb.max.x, bb.max.y, bb.max.z }, l.Bounds, 1e-4f, mesh.name + ": bounds");
                T.Equal(mesh.name, l.Name, mesh.name + ": name");
            }
        }

        [TkTest]
        static void MeshFlags()
        {
            var art = Art.Shared;
            void Has(Mesh m, int flag, bool want, string what)
            {
                Pack(m, out var l);
                T.Equal(want, (l.Flags & flag) != 0, m.name + ": flag " + flag + " (" + what + ")");
            }
            Has(art.CanteenBody, ImportFiles.F_NORMALS, true, "normals");
            Has(art.CanteenBody, ImportFiles.F_UV0, true, "uv0");
            Has(art.CanteenBody, ImportFiles.F_TANGENTS, true, "a mesh with tangents keeps them");
            Has(art.CanteenBody, ImportFiles.F_UV1, false, "no uv1");
            Has(art.CanteenBody, ImportFiles.F_COLOR, false, "no colors");
            Has(art.CanteenBody, ImportFiles.F_IDX32, false, "16-bit indices for a small mesh");
            Has(art.CanteenCap, ImportFiles.F_TANGENTS, false, "a mesh without tangents has no tangent section");
            Has(art.Crate, ImportFiles.F_COLOR, true, "vertex colors");
            Has(art.Crate, ImportFiles.F_UV1, true, "the second UV set");
            Has(art.Big, ImportFiles.F_IDX32, true, "more than 65,536 vertices need 32-bit indices");
            T.True(art.Big.vertexCount > 65536, "the big mesh has more than 65,536 vertices (" + art.Big.vertexCount + ")");
            Pack(art.CanteenBody, out var l2);
            T.Equal(0, l2.Flags & ImportFiles.F_SKIN, "flag 128 is never written");
        }

        [TkTest]
        static void MeshUnpackDamaged()
        {
            var a = Pack(Art.Shared.CanteenCap, out var l);
            var cut = Files.Slice(a, 0, a.Length / 2);
            var m = MeshBlob.Unpack(cut, l, out string why);
            T.True(m == null, "Unpack of bytes cut short gives null");
            T.True(!string.IsNullOrEmpty(why), "and says why");
            if (m) UnityEngine.Object.DestroyImmediate(m);
        }

        // ------------------------------------------------------------------------------------------ textures
        static readonly F45T.Kind[] Kinds = { F45T.Kind.Color, F45T.Kind.ColorAlpha, F45T.Kind.Normal, F45T.Kind.Packed, F45T.Kind.Emission };
        static readonly int[][] Sizes = { new[] { 64, 64 }, new[] { 100, 60 }, new[] { 128, 32 } };

        [TkTest]
        static void TextureFilesForEachKind()
        {
            foreach (var kind in Kinds)
                foreach (var s in Sizes)
                {
                    int w = s[0], h = s[1];
                    string what = kind + " " + w + " x " + h;
                    var px = kind == F45T.Kind.Normal ? Art.NormalFromHeight(w, h, Art.CanvasHeight, 4f) : Art.CanvasColorPixels(w, h);
                    var bytes = F45T.FromPixels(px, w, h, kind, out string why);
                    if (!T.True(bytes != null, what + ": FromPixels: " + why)) continue;
                    if (!T.True(ImportFiles.ReadTexture(bytes, out var hd, out string why2), what + ": the game's reader takes it: " + why2)) continue;
                    T.Equal(w + " x " + h, hd.Width + " x " + hd.Height, what + ": size in the header");
                    T.Equal(ImportFiles.FullMips(w, h), hd.Mips, what + ": all mips");
                    bool linear = kind == F45T.Kind.Normal || kind == F45T.Kind.Packed;
                    T.Equal(linear, hd.Linear, what + ": linear flag");
                    if (kind == F45T.Kind.ColorAlpha || kind == F45T.Kind.Normal)
                        T.True(hd.Format == 4 || hd.Format == 12 || hd.Format == 25, what + ": a format with alpha (RGBA32, DXT5, or BC7), got " + ImportFiles.FormatName(hd.Format));
                    else
                        T.True(hd.Format != 1 && hd.Format != 26 && hd.Format != 27, what + ": a format with color, got " + ImportFiles.FormatName(hd.Format));
                    var tex = F45T.ToTexture(bytes, "t", out string why3);
                    if (!T.True(tex != null, what + ": ToTexture: " + why3)) continue;
                    try
                    {
                        T.Equal(w + " x " + h, tex.width + " x " + tex.height, what + ": texture size");
                        T.Equal(hd.Format, (int)tex.format, what + ": texture format");
                        T.Equal(hd.Mips, tex.mipmapCount, what + ": texture mips");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(tex); }
                }
        }

        [TkTest]
        static void TexturePixelsSurvive()
        {
            const int w = 32, h = 32;
            var bytes = F45T.FromPixels(Art.Fill(w, h, new Color32(200, 100, 50, 255)), w, h, F45T.Kind.Color, out string why);
            T.Need(bytes != null, "FromPixels: " + why);
            var tex = T.Need(F45T.ToTexture(bytes, "t", out string why2), "ToTexture: " + why2);
            try
            {
                var px = Pixels.Read(tex, false, out int rw, out int rh);
                var c = Pixels.Mean(px, rw, rh, 16, 16, 4);
                T.Near(200, c.x, 8, "red");
                T.Near(100, c.y, 8, "green");
                T.Near(50, c.z, 8, "blue");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [TkTest]
        static void TextureFileImportsAsTexture()
        {
            var bytes = F45T.FromPixels(Art.CanvasColorPixels(100, 60), 100, 60, F45T.Kind.ColorAlpha, out string why);
            T.Need(bytes != null, "FromPixels: " + why);
            string path = Ctx.AssetDir + "/canvas.f45t";
            File.WriteAllBytes(Files.Full(path), bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            T.Need(tex != null, "a .f45t file in the project imports as a Texture2D");
            T.Equal("100 x 60", tex.width + " x " + tex.height, "its size");
            T.Equal(ImportFiles.FullMips(100, 60), tex.mipmapCount, "its mips");
            T.Equal(bytes.Length, File.ReadAllBytes(Files.Full(path)).Length, "the file itself is left as it was");
        }

        // ------------------------------------------------------------------------------------------ sounds
        [TkTest]
        static void WavFromMemoryClip()
        {
            var clip = Art.SineClip("sine", 2205, 2, 22050);
            try
            {
                var wav = WavFile.FromClip(clip, out string why);
                T.Need(wav != null, "FromClip: " + why);
                var d = WavReader.Decode(wav, out string why2);
                T.Need(d != null, "the game's WAV reader takes it: " + why2);
                T.Equal(2, d.Channels, "channels");
                T.Equal(22050, d.Rate, "rate");
                T.Equal(2205, d.Frames, "frames");
                var src = new float[2205 * 2];
                clip.GetData(src, 0);
                float worst = 0;
                for (int i = 0; i < src.Length; i++) worst = Math.Max(worst, Math.Abs(src[i] - d.Samples[i]));
                T.Near(0f, worst, 1f / 8000f, "largest sample difference");
            }
            finally { UnityEngine.Object.DestroyImmediate(clip); }
        }

        [TkTest]
        static void WavFromImportedClip()
        {
            var clip = Art.Shared.Thud;
            var wav = WavFile.FromClip(clip, out string why);
            T.Need(wav != null, "FromClip of an imported clip: " + why);
            var d = WavReader.Decode(wav, out string why2);
            T.Need(d != null, "the game's WAV reader takes it: " + why2);
            T.Equal(clip.samples, d.Frames, "frames");
            T.Equal(clip.frequency, d.Rate, "rate");
            T.Equal(clip.channels, d.Channels, "channels");
        }

        // ------------------------------------------------------------------------------------------ PackageBuild
        [TkTest]
        static void BuildDedupesMeshes()
        {
            var b = new PackageBuild(new IssueList());
            var art = Art.Shared;
            int a1 = b.AddMesh(art.CanteenBody, art.CanteenBody);
            int a2 = b.AddMesh(art.CanteenBody, art.CanteenBody);
            int c = b.AddMesh(art.CanteenCap, art.CanteenCap);
            T.True(a1 >= 0 && c >= 0, "both meshes were added");
            T.Equal(a1, a2, "the same mesh twice gives the same ID");
            T.True(a1 != c, "another mesh gets another ID");
            T.Equal(2, b.Doc.Meshes.Count, "meshes in the document");
            var bin = b.MeshesBin;
            foreach (var m in b.Doc.Meshes)
            {
                T.Equal(0L, m.Off % 16, "mesh " + m.Id + " starts at a multiple of 16");
                T.True(m.Off + m.Len <= bin.Length, "mesh " + m.Id + " is inside meshes.bin");
            }
        }

        [TkTest]
        static void BuildDedupesTextures()
        {
            var b = new PackageBuild(new IssueList());
            var one = F45T.FromPixels(Art.Fill(16, 16, new Color32(10, 20, 30, 255)), 16, 16, F45T.Kind.Color, out _);
            var two = F45T.FromPixels(Art.Fill(16, 16, new Color32(90, 20, 30, 255)), 16, 16, F45T.Kind.Color, out _);
            T.Need(one != null && two != null, "two texture files were made");
            string p1 = b.AddTextureFile("canvas", one);
            string p2 = b.AddTextureFile("other name", one);
            string p3 = b.AddTextureFile("canvas", two);
            T.Equal(p1, p2, "the same bytes twice give the same path");
            T.True(p3 != p1, "other bytes with the same name get another path");
            T.True(p1 != null && p1.StartsWith("tex/") && p1.EndsWith(".f45t"), "the path is tex/<name>.f45t: " + p1);
            T.True(PackageReader.SafePath(p3 ?? ""), "a made name is a safe path: " + p3);
            T.Equal(2, b.Files.Keys.Count(k => k.EndsWith(".f45t")), "texture files held");
            T.True(Files.SameBytes(one, b.Files[p1]), "the file holds the bytes given");
        }

        [TkTest]
        static void BuildDedupesSounds()
        {
            var b = new PackageBuild(new IssueList());
            var art = Art.Shared;
            string s1 = b.AddSound(art.Click, art.Click), s2 = b.AddSound(art.Click, art.Click), s3 = b.AddSound(art.Thud, art.Thud);
            T.True(s1 != null && s3 != null, "the sounds were added");
            T.Equal(s1, s2, "the same clip twice gives the same ID");
            T.Equal(2, b.Doc.Sounds.Count, "sounds in the document");
            var snd = b.Doc.Sound(s1);
            T.Need(snd != null && snd.File != null && b.Files.ContainsKey(snd.File), "the sound's file is held");
            T.True(WavReader.Decode(b.Files[snd.File], out _) != null, "the sound's file is a WAV file the game reads");
        }

        [TkTest]
        static void BuildIcons()
        {
            var issues = new IssueList();
            var b = new PackageBuild(issues);
            string p = b.AddIcon("Canteen", Art.Shared.Icon, Art.Shared.Icon);
            T.Equal("icons/Canteen.png", p, "the icon's path");
            T.Need(p != null && b.Files.ContainsKey(p), "the icon is held");
            Pixels.DecodePng(b.Files[p], out int w, out int h);
            T.Equal("1024 x 512", w + " x " + h, "the icon file is a 1024 x 512 PNG");
            var small = Art.Shared.MetalUniform;
            string q = b.AddIcon("Small", small, small);
            T.True(q == null, "a picture that is not 1024 x 512 is refused");
            Issues.Expect(issues, IssueLevel.Error, "the refused picture", "1024", "512", "size");
        }

        /// <summary>A small, good package built by hand on a PackageBuild.</summary>
        internal static PackageBuild GoodBuild()
        {
            var art = Art.Shared;
            var b = new PackageBuild(new IssueList());
            b.Doc.Producer = ItemExporter.Producer;
            b.Doc.Source = "TubeKit tests";
            int mesh = b.AddMesh(art.CanteenCap, art.CanteenCap);
            string tex = b.AddTextureFile("canvas", F45T.FromPixels(Art.CanvasColorPixels(64, 64), 64, 64, F45T.Kind.ColorAlpha, out _));
            string snd = b.AddSound(art.Click, art.Click);
            b.Doc.Materials.Add(new PkgMaterial { Id = "Canvas", Base = tex });
            var it = new PkgItem { Id = "Cap", Kind = "prop", Name = "Cap", Grab = new PkgGrab(), Vendo = new PkgVendo { Name = "Cap", Type = "misc" } };
            var n = new PkgNode { Name = "Body", Mesh = mesh };
            n.Materials.Add("Canvas");
            n.Colliders.Add(new PkgCollider { Shape = "sphere", Radius = 0.02f });
            it.Nodes.Add(n);
            it.Sounds["impact"] = snd;
            b.Doc.Items.Add(it);
            return b;
        }

        [TkTest]
        static void BuildCheckPassesGoodPackage()
        {
            var b = GoodBuild();
            var doc = b.Check(out string json);
            T.Need(doc != null, "Check returned what the reader made");
            T.Equal(null, doc.Error, "the package's error");
            T.Empty(doc.Skipped.Select(s => s.Key + ": " + s.Value), "skipped items");
            T.Equal(1, doc.Items.Count, "items read");
            T.True(!string.IsNullOrEmpty(json) && json.Contains("tubekit.items"), "Check gives the JSON it checked");
        }

        [TkTest]
        static void BuildCheckFindsMistakes()
        {
            var b = GoodBuild();
            b.Doc.Items[0].Nodes[0].Materials.Clear();       // a mesh with no materials: the item is skipped
            var doc = b.Check(out _);
            T.Need(doc != null, "Check returned what the reader made");
            T.True(doc.Skipped.Any(s => s.Key == "Cap" && s.Value.Contains("materials")), "the reader skips the item and says materials: " + string.Join(" | ", doc.Skipped.Select(s => s.Key + ": " + s.Value)));
        }

        [TkTest]
        static void BuildWritesFolder()
        {
            var b = GoodBuild();
            string folder = Path.Combine(Ctx.DiskDir, "pkg");
            Directory.CreateDirectory(folder);
            // an earlier package: WriteTo replaces only a folder that holds an items.json (or nothing)
            File.WriteAllText(Path.Combine(folder, "items.json"), "{\"format\":\"tubekit.items\",\"version\":1,\"items\":[]}");
            File.WriteAllText(Path.Combine(folder, "stale.txt"), "left from an earlier build");
            Directory.CreateDirectory(Path.Combine(folder, "old"));
            b.WriteTo(folder);
            Issues.NoErrors(b.Issues, "WriteTo over an earlier package");
            T.False(File.Exists(Path.Combine(folder, "stale.txt")), "a file of the old folder is gone");
            T.False(Directory.Exists(Path.Combine(folder, "old")), "a folder of the old folder is gone");
            T.Need(File.Exists(Path.Combine(folder, "items.json")), "items.json was written");
            T.True(Files.SameBytes(b.MeshesBin, File.ReadAllBytes(Path.Combine(folder, "meshes.bin"))), "meshes.bin holds MeshesBin");
            foreach (var kv in b.Files)
            {
                string p = Path.Combine(folder, kv.Key.Replace('/', Path.DirectorySeparatorChar));
                T.True(File.Exists(p) && Files.SameBytes(kv.Value, File.ReadAllBytes(p)), "the file " + kv.Key + " was written as held");
            }
            var doc = Exp.ReadFolder(folder);
            T.Equal(null, doc.Error, "the written package reads with its files");
            T.Equal(1, doc.Items.Count, "items read from the folder");
            T.False(Directory.GetDirectories(Path.GetDirectoryName(folder)).Any(d => d != folder && Path.GetFileName(d).Contains("pkg")), "no temporary folder is left beside it");
        }

        [TkTest]
        static void BuildRefusesForeignFolder()
        {
            var b = GoodBuild();
            string folder = Path.Combine(Ctx.DiskDir, "notapackage");
            Directory.CreateDirectory(folder);
            string mine = Path.Combine(folder, "my notes.txt");
            File.WriteAllText(mine, "an author's own file");
            b.WriteTo(folder);
            Issues.Expect(b.Issues, IssueLevel.Error, "WriteTo into a folder with files and no items.json", "items.json", "folder");
            T.True(File.Exists(mine) && File.ReadAllText(mine) == "an author's own file", "the folder's file is left untouched");
            T.False(File.Exists(Path.Combine(folder, "items.json")), "no items.json was written there");
            T.Equal(1, Directory.GetFileSystemEntries(folder).Length, "the folder holds only what it held");
        }
    }
}
