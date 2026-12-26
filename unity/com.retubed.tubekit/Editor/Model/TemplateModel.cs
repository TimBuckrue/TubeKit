// The package-wide rules of the kinds made from a template, on a PkgDoc. Unity-free:
// tests\unity\ compiles it on plain .NET with the shared reader, HandShapeModel.cs, and the hand sheet's reader
// (Model\HandSheet.cs), and checks it against the reader on the vectors.
//
// - The version a package needs: 10 with a melee weapon or a muzzle device, else 9 with format 9's material or magazine fields, else 8 with a skin or a game part (and minReader 8 with a game part), else 7 with a glove, else 6 with a laser, a sight, a scope, a mount, or a mountType definition, else 5 with a
//   Hub part, 4 with top steps, own rails, or a well entry, 3 with a hand shape, else 2 with a round, a magazine, a gun,
//   or a definition. minReader 6 with a mountType definition, else 2 with a definition. A package of plain props and
//   attachments keeps 1 and 1, so its text is the same as before.
// - The definitions nothing in the package could use, in the reader's own sentences.
// - The references a round, a magazine, or a gun makes to a caliber or a fit: template, own:<id>, or a game ID.
// - A canonical order of the package's tables, for comparing a package with the export of its import.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal enum RefForm { Template, Own, Game, Bad }

    internal static class TemplateModel
    {
        internal const string FirearmKind = "firearm_from_template";
        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");
        static readonly Regex GameIdChars = new Regex("^[A-Za-z0-9_.-]+$");

        internal static bool IsTemplateKind(string kind) => Array.IndexOf(PackageReader.TemplateKinds, kind) >= 0;

        /// <summary>Sets Version and MinReader to the least the package's content needs.</summary>
        internal static void SetVersion(PkgDoc doc)
        {
            bool v2 = doc.Definitions.Count > 0;
            bool v3 = false, v4 = false, v5 = false;
            bool mountTypes = doc.Definitions.Exists(d => d.Kind == "mountType");
            bool v6 = mountTypes, v7 = false, v8 = doc.Skins.Count > 0, parts = false, v10 = false;
            foreach (var it in doc.Items)
            {
                if (it.Kind == PackageReader.GlovesKind) v7 = true;
                if (it.Kind == PackageReader.MeleeKind || it.Kind == PackageReader.MuzzleDeviceKind) v10 = true;
                if (IsTemplateKind(it.Kind)) v2 = true;
                if (it.HandShapes.Count > 0) v3 = true;
                if (NeedsFormatFour(it)) v4 = true;
                if (it.Hub != null) v5 = true;
                if (NeedsFormatSix(it)) v6 = true;
                if (it.Nodes.Exists(n => n.GamePart != null)) parts = true;
                if (NeedsMuzzle(it)) v8 = true;
                if (NeedsHands(it)) v8 = true;
                if (NeedsMotion(it)) v8 = true;
            }
            if (parts) v8 = true;
            bool v9 = NeedsFormatNine(doc);
            doc.Version = v10 ? PackageReader.MeleeVersion : v9 ? PackageReader.MaterialsVersion : v8 ? PackageReader.SkinsVersion : v7 ? PackageReader.GlovesVersion : v6 ? PackageReader.PartsVersion : v5 ? PackageReader.HubVersion : v4 ? PackageReader.StepsAndRailsVersion : v3 ? PackageReader.HandsVersion : v2 ? 2 : 1;
            doc.MinReader = parts ? PackageReader.GamePartsVersion : mountTypes ? PackageReader.PartsVersion : doc.Definitions.Count > 0 ? 2 : 1;
        }

        /// <summary>Format 9's material fields: a lit transparent material, vertex colors, a decal's draw order, or a particle material.</summary>
        internal static bool NeedsFormatNine(PkgMaterial m) => m.Lit || m.VertexColors != 0f || m.Decal.HasValue || m.Particle != null;

        internal static bool NeedsFormatNine(PkgDoc doc) => doc.Materials.Exists(NeedsFormatNine) || doc.Items.Exists(NeedsTopOrLean);

        /// <summary>
        /// Format 9's magazine fields: a stack's lean, or a top round used on a fit that is not the package's own. A top
        /// round an older package set on the template's fit was ignored there (TopAnyFit is off), and stays so.
        /// </summary>
        internal static bool NeedsTopOrLean(PkgItem it)
        {
            var s = it.Magazine?.Stack;
            if (s == null) return false;
            if (s.Lean.HasValue) return true;
            string fit = it.Magazine.Fit ?? "template";
            return s.TopAnyFit && (s.TopPos != null || s.TopRot != null) && !fit.StartsWith("own:", StringComparison.Ordinal);
        }

        /// <summary>Raises the version to 9 when a material added after SetVersion (a level's) needs it.</summary>
        internal static void RaiseForMaterials(PkgDoc doc)
        {
            if (doc.Version < PackageReader.MaterialsVersion && NeedsFormatNine(doc)) doc.Version = PackageReader.MaterialsVersion;
        }

        /// <summary>Format 8's muzzle fields: a gun's muzzleMounts or muzzleThreadLength, or a node's mountCover.</summary>
        internal static bool NeedsMuzzle(PkgItem it) =>
            (it.Firearm != null && (it.Firearm.MuzzleMounts != null || it.Firearm.MuzzleThreadLength.HasValue)) || it.Nodes.Exists(n => n.MountCover != null);

        /// <summary>Format 8's hands: a gun that says which hand works one of its controls.</summary>
        internal static bool NeedsHands(PkgItem it) => it.Firearm != null && it.Firearm.Hands != null && it.Firearm.Hands.Count > 0;

        /// <summary>Format 8's own motions: a gun with a part that moves by its own values.</summary>
        internal static bool NeedsMotion(PkgItem it) => it.Firearm != null && it.Firearm.Parts.Exists(p => p.Motion != null);

        /// <summary>Format 6's fields: a laser, a sight, a scope, or a mount on a node.</summary>
        internal static bool NeedsFormatSix(PkgItem it) =>
            it.Nodes.Exists(n => n.Laser != null || n.Reflex != null || n.Scope != null || n.Mount != null);

        /// <summary>Format 4's fields: a magazine's top steps, a gun's rails of its own, or a gun's well entry point.</summary>
        internal static bool NeedsFormatFour(PkgItem it) =>
            (it.Magazine != null && it.Magazine.Stack != null && it.Magazine.Stack.TopSteps != null)
            || (it.Firearm != null && (it.Firearm.Rails.Count > 0 || it.Firearm.Points.ContainsKey(PackageReader.WellEntryPoint)));

        /// <summary>
        /// The definitions nothing in the package could use: the definition's index and the reader's sentence for it,
        /// without the path. The reader's warning is "definitions[index]: " and the sentence.
        /// </summary>
        internal static List<KeyValuePair<int, string>> UnusedDefinitions(PkgDoc doc)
        {
            var list = new List<KeyValuePair<int, string>>();
            for (int n = 0; n < doc.Definitions.Count; n++)
            {
                var d = doc.Definitions[n];
                string own = "own:" + d.Id;
                if (d.Kind == "caliber")
                {
                    if (!doc.Items.Exists(i => i.Round != null && i.Round.Caliber == own))
                        list.Add(new KeyValuePair<int, string>(n, "no round of the package has the caliber " + d.Id + ", so nothing in the game could use it."));
                    if (!doc.Items.Exists(i => i.Firearm != null && i.Firearm.Calibers != null && i.Firearm.Calibers.Contains(own)))
                        list.Add(new KeyValuePair<int, string>(n, "no firearm_from_template of the package lists the caliber " + d.Id + " in firearm.calibers, so nothing in the game could use it."));
                }
                else if (d.Kind == "mountType")
                {
                    if (!doc.Items.Exists(i => (i.Attachment != null && i.Attachment.Mounts.Contains(own))
                                               || i.Nodes.Exists(x => x.Mount != null && x.Mount.Type == own)
                                               || (i.Firearm != null && i.Firearm.Rails.Exists(r => r.Type == own))))
                        list.Add(new KeyValuePair<int, string>(n, "no attachment, mount, or rail of the package has the mount type " + d.Id + ", so nothing in the game could use it."));
                }
                else if (!doc.Items.Exists(i => i.Magazine != null && i.Magazine.Fit == own)
                         || !doc.Items.Exists(i => i.Firearm != null && i.Firearm.Fits != null && i.Firearm.Fits.Contains(own)))
                    list.Add(new KeyValuePair<int, string>(n, "the magazine fit " + d.Id + " needs a magazine of that fit and a firearm_from_template that lists it in firearm.fits, or nothing in the game could use it."));
            }
            return list;
        }

        /// <summary>The reader's warning for an unused definition, as UnusedDefinitions gives it.</summary>
        internal static string ReaderWarning(KeyValuePair<int, string> unused) => "definitions[" + unused.Key + "]: " + unused.Value;

        /// <summary>
        /// What a reference to a caliber or a fit is, as the reader reads an entry of magazine.calibers, firearm.calibers,
        /// or firearm.fits: template, own:&lt;id&gt; (ownId set), a game ID (short or a full content ID), or none of them.
        /// </summary>
        internal static RefForm Classify(string s, out string ownId)
        {
            ownId = null;
            if (string.IsNullOrEmpty(s)) return RefForm.Bad;
            if (s == "template") return RefForm.Template;
            if (s.StartsWith("own:", StringComparison.Ordinal))
            {
                ownId = s.Substring(4);
                return IdChars.IsMatch(ownId) ? RefForm.Own : RefForm.Bad;
            }
            if (s.StartsWith("extref://", StringComparison.Ordinal))
                return s.Length > 9 && s.IndexOf(' ') < 0 ? RefForm.Game : RefForm.Bad;
            return GameIdChars.IsMatch(s) ? RefForm.Game : RefForm.Bad;
        }

        /// <summary>A definition ID the reader takes: letters, digits, and underscores.</summary>
        internal static bool IsId(string s) => !string.IsNullOrEmpty(s) && IdChars.IsMatch(s);

        /// <summary>
        /// Orders an item's nodes as a walk of its prefab gives them: a node, then its children in their listed order, then
        /// the next node of the same parent. Nodes refer to each other by name, so the order carries no meaning of its own.
        /// </summary>
        static void WalkOrder(PkgItem it)
        {
            var names = new HashSet<string>();
            foreach (var n in it.Nodes) names.Add(n.Name);
            var roots = new List<PkgNode>();
            var children = new Dictionary<string, List<PkgNode>>();
            foreach (var n in it.Nodes)
            {
                if (string.IsNullOrEmpty(n.Parent) || !names.Contains(n.Parent) || n.Parent == n.Name) { roots.Add(n); continue; }
                if (!children.TryGetValue(n.Parent, out var list)) children[n.Parent] = list = new List<PkgNode>();
                list.Add(n);
            }
            var ordered = new List<PkgNode>();
            var open = new Stack<PkgNode>();
            for (int i = roots.Count - 1; i >= 0; i--) open.Push(roots[i]);
            while (open.Count > 0)
            {
                var n = open.Pop();
                ordered.Add(n);
                if (!children.TryGetValue(n.Name, out var kids)) continue;
                for (int i = kids.Count - 1; i >= 0; i--) open.Push(kids[i]);
            }
            if (ordered.Count != it.Nodes.Count) return;   // a loop of parents: the reader refuses it, so leave it be
            it.Nodes.Clear();
            it.Nodes.AddRange(ordered);
        }

        // ------------------------------------------------------------------------------------------ comparing
        /// <summary>
        /// Puts a package's tables in the order the exporter writes them, so a package and the export of its import can
        /// be compared field by field: each item's nodes parent first with its children right after it, as a walk of the
        /// prefab gives them, then materials, meshes, and sounds in the order the items first use them, meshes
        /// numbered from 0 in that order with every reference renumbered, each mesh's offset 0 and length the bytes its
        /// layout needs (the bytes are compared on their own). Tables nothing uses are dropped. A mesh that carries no
        /// tangents and is drawn with a normal map gets flag 64 (tangents computed by the game), as the exporter adds it.
        /// Hand shapes as they are written, in HandShapeModel's order.
        /// </summary>
        internal static void Canonical(PkgDoc d)
        {
            var matOrder = new List<string>();
            var meshOrder = new List<int>();
            var soundOrder = new List<string>();
            var normalMapped = new HashSet<int>();
            // format 6: mount types after the calibers and fits, as the exporter writes them from the profile's two lists
            var defs = new List<PkgDefinition>(d.Definitions.FindAll(x => x.Kind != "mountType"));
            defs.AddRange(d.Definitions.FindAll(x => x.Kind == "mountType"));
            d.Definitions.Clear();
            d.Definitions.AddRange(defs);
            foreach (var it in d.Items) WalkOrder(it);
            foreach (var it in d.Items) HandShapeModel.Canonical(it);
            foreach (var it in d.Items)
            {
                foreach (var n in it.Nodes)
                {
                    if (n.Mesh.HasValue && !meshOrder.Contains(n.Mesh.Value)) meshOrder.Add(n.Mesh.Value);
                    if (n.Mesh.HasValue || n.Primitive != null)
                        foreach (var m in n.Materials)
                        {
                            if (!matOrder.Contains(m)) matOrder.Add(m);
                            var mat = d.Material(m);
                            if (n.Mesh.HasValue && mat != null && !string.IsNullOrEmpty(mat.Normal)) normalMapped.Add(n.Mesh.Value);
                        }
                    foreach (var c in n.Colliders)
                        if (c.Mesh.HasValue && !meshOrder.Contains(c.Mesh.Value)) meshOrder.Add(c.Mesh.Value);
                }
                foreach (var t in it.Toggles)
                {
                    if (t.SoundOn != null && !soundOrder.Contains(t.SoundOn)) soundOrder.Add(t.SoundOn);
                    if (t.SoundOff != null && !soundOrder.Contains(t.SoundOff)) soundOrder.Add(t.SoundOff);
                }
                foreach (var key in PackageReader.SoundEvents)
                    if (it.Sounds.TryGetValue(key, out var s) && s != null && !soundOrder.Contains(s)) soundOrder.Add(s);
            }

            var mats = new List<PkgMaterial>();
            foreach (var id in matOrder) { var m = d.Material(id); if (m != null) mats.Add(m); }
            d.Materials.Clear();
            d.Materials.AddRange(mats);

            var sounds = new List<PkgSound>();
            foreach (var id in soundOrder) { var s = d.Sound(id); if (s != null) sounds.Add(s); }
            d.Sounds.Clear();
            d.Sounds.AddRange(sounds);

            var meshes = new List<PkgMesh>();
            var newId = new Dictionary<int, int>();
            foreach (var id in meshOrder)
            {
                var m = d.Mesh(id);
                if (m == null) continue;
                newId[id] = meshes.Count;
                meshes.Add(m);
            }
            foreach (var it in d.Items)
                foreach (var n in it.Nodes)
                {
                    if (n.Mesh.HasValue && newId.TryGetValue(n.Mesh.Value, out int a)) n.Mesh = a;
                    foreach (var c in n.Colliders)
                        if (c.Mesh.HasValue && newId.TryGetValue(c.Mesh.Value, out int b)) c.Mesh = b;
                }
            const int Normals = 1, Tangents = 2, Uv0 = 4, ComputeTangents = 64;
            foreach (var kv in newId)
            {
                var m = meshes[kv.Value];
                if (normalMapped.Contains(kv.Key) && (m.Flags & Tangents) == 0 && (m.Flags & Normals) != 0 && (m.Flags & Uv0) != 0)
                    m.Flags |= ComputeTangents;
                m.Id = kv.Value;
                m.Off = 0;
                m.Len = PackageReader.MeshBytes(m.V, m.I, m.Flags);
            }
            d.Meshes.Clear();
            d.Meshes.AddRange(meshes);
        }
    }
}
