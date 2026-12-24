// Owner: the Import helper. The round trip: import a package, export the prefabs
// again, and list what differs. For the tests.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class ImportRoundTrip
    {
        internal const float Tolerance = 1e-4f;

        /// <summary>
        /// Imports the package into assetFolder, exports the imported prefabs with ItemExporter.Build, and returns the
        /// differences: the documents (PkgCompare.Diff), then every texture and mesh whose bytes differ. Items the import
        /// skipped are left out of both. The package's definitions go to the export as the import read them. Both
        /// documents are put in the exporter's order first (TemplateModel.Canonical), so a package another writer made,
        /// such as a test vector, compares by content. Empty: the same package.
        /// </summary>
        internal static List<string> Diff(string packageFolder, string assetFolder)
        {
            var diff = new List<string>();
            var imp = PackageImporter.Import(packageFolder, assetFolder, new ImportOptions());
            foreach (var i in imp.Issues) if (i.Level == IssueLevel.Error) diff.Add("import: " + i);
            if (!imp.Ok) return diff;

            string full = Path.GetFullPath(packageFolder).TrimEnd('\\', '/');
            var orig = ImportRun.ReadPackage(full, new IssueList());
            if (orig == null) { diff.Add("import: the package could not be read again."); return diff; }

            // the original, as far as it was imported
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var skinIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in imp.Prefabs)
            {
                var ti = p != null ? p.GetComponent<TubeKitItem>() : null;
                if (ti != null) ids.Add(ti.id);
                var ts = p != null ? p.GetComponent<TubeKitSkin>() : null;
                if (ts != null) skinIds.Add(ts.id);
            }
            orig.Items.RemoveAll(it => !ids.Contains(it.Id));
            orig.Skipped.Clear();
            orig.Skins.RemoveAll(s => !skinIds.Contains(s.Id));
            orig.SkippedSkins.Clear();
            Prune(orig);

            ExportResult ex;
            try { ex = ItemExporter.Build(imp.Prefabs, new ExportOptions { Source = orig.Source, Definitions = imp.Definitions, MountTypes = imp.MountTypes }); }
            catch (Exception e) { diff.Add("export: " + e.GetType().Name + ": " + e.Message); return diff; }
            foreach (var i in ex.Issues) if (i.Level == IssueLevel.Error) diff.Add("export: " + i);
            if (ex.Checked == null || ex.Build == null)
            {
                diff.Add("export: there is no package to compare.");
                return diff;
            }
            if (ex.Checked.Error != null) diff.Add("export: " + ex.Checked.Error);

            orig.Producer = ex.Checked.Producer;        // who wrote it is not content
            // the bytes first, by each side's own offsets, then the documents with their tables in one order: a package
            // made by another writer may order and number its meshes, materials, and sounds otherwise
            var bytes = new List<string>();
            Bytes(full, orig, ex, bytes);
            TemplateModel.Canonical(orig);
            TemplateModel.Canonical(ex.Checked);
            diff.AddRange(PkgCompare.Diff(orig, ex.Checked, Tolerance));
            diff.AddRange(bytes);
            return diff;
        }

        /// <summary>Drops the materials, meshes, and sounds no remaining item uses.</summary>
        static void Prune(PkgDoc d)
        {
            var mats = new HashSet<string>(StringComparer.Ordinal);
            var meshes = new HashSet<int>();
            var sounds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var it in d.Items)
            {
                foreach (var n in it.Nodes)
                {
                    if (n.Mesh.HasValue) meshes.Add(n.Mesh.Value);
                    if (n.Mesh.HasValue || n.Primitive != null) foreach (var m in n.Materials) mats.Add(m);
                    foreach (var c in n.Colliders) if (c.Mesh.HasValue) meshes.Add(c.Mesh.Value);
                }
                foreach (var kv in it.Sounds) sounds.Add(kv.Value);
                foreach (var t in it.Toggles)
                {
                    if (t.SoundOn != null) sounds.Add(t.SoundOn);
                    if (t.SoundOff != null) sounds.Add(t.SoundOff);
                }
            }
            d.Materials.RemoveAll(m => !mats.Contains(m.Id));
            d.Meshes.RemoveAll(m => !meshes.Contains(m.Id));
            d.Sounds.RemoveAll(s => !sounds.Contains(s.Id));
        }

        /// <summary>The bytes of every texture and mesh, matched through the items' nodes, so names and IDs may differ.</summary>
        static void Bytes(string full, PkgDoc orig, ExportResult ex, List<string> diff)
        {
            var e = ex.Checked;
            byte[] origBin = ImportFiles.Read(full, PackageReader.MeshFile, out _);
            byte[] exBin = ex.Build.MeshesBin;
            var files = ex.Build.Files;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            // format 8: a skin's maps, matched by skin and material
            foreach (var os in orig.Skins)
            {
                var es = e.Skins.Find(x => x.Id == os.Id);
                if (es == null) continue;
                foreach (var om in os.Materials)
                {
                    var em = es.Materials.Find(x => x.Material == om.Material);
                    if (em == null) continue;
                    var op = new[] { om.Base, om.Normal, om.Packed };
                    var ep = new[] { em.Base, em.Normal, em.Packed };
                    for (int k = 0; k < op.Length; k++)
                    {
                        if (op[k] == null || ep[k] == null || !seen.Add("tex:" + op[k] + "|" + ep[k])) continue;
                        var a = ImportFiles.Read(full, op[k], out _);
                        files.TryGetValue(ep[k], out var b);
                        if (!ImportRun.Same(a, b))
                            diff.Add("map " + op[k] + " (skin " + os.Id + "): the exported " + ep[k] + " has other bytes ("
                                     + (a?.Length ?? 0) + " and " + (b?.Length ?? 0) + " bytes).");
                    }
                }
            }
            foreach (var oi in orig.Items)
            {
                var ei = e.Items.Find(x => x.Id == oi.Id);
                if (ei == null) continue;
                // format 7: a glove's maps
                var og = ImportRun.GloveMaps(oi);
                var eg = ImportRun.GloveMaps(ei);
                for (int k = 0; k < Math.Min(og.Count, eg.Count); k++)
                {
                    if (!seen.Add("tex:" + og[k] + "|" + eg[k])) continue;
                    var a = ImportFiles.Read(full, og[k], out _);
                    files.TryGetValue(eg[k], out var b);
                    if (!ImportRun.Same(a, b))
                        diff.Add("map " + og[k] + " (glove " + oi.Id + "): the exported " + eg[k] + " has other bytes ("
                                 + (a?.Length ?? 0) + " and " + (b?.Length ?? 0) + " bytes).");
                }
                foreach (var on in oi.Nodes)
                {
                    var en = ei.Nodes.Find(x => x.Name == on.Name);
                    if (en == null) continue;
                    // format 6: a sight's or a scope's reticle
                    var or = ImportRun.Reticles(on);
                    var er = ImportRun.Reticles(en);
                    for (int k = 0; k < Math.Min(or.Count, er.Count); k++)
                    {
                        if (!seen.Add("tex:" + or[k] + "|" + er[k])) continue;
                        var a = ImportFiles.Read(full, or[k], out _);
                        files.TryGetValue(er[k], out var b);
                        if (!ImportRun.Same(a, b))
                            diff.Add("reticle " + or[k] + " (node " + on.Name + "): the exported " + er[k] + " has other bytes ("
                                     + (a?.Length ?? 0) + " and " + (b?.Length ?? 0) + " bytes).");
                    }
                    if (on.Mesh.HasValue && en.Mesh.HasValue)
                        Mesh(orig.Mesh(on.Mesh.Value), origBin, e.Mesh(en.Mesh.Value), exBin, seen, diff);
                    for (int k = 0; k < Math.Min(on.Colliders.Count, en.Colliders.Count); k++)
                        if (on.Colliders[k].Mesh.HasValue && en.Colliders[k].Mesh.HasValue)
                            Mesh(orig.Mesh(on.Colliders[k].Mesh.Value), origBin, e.Mesh(en.Colliders[k].Mesh.Value), exBin, seen, diff);
                    for (int k = 0; k < Math.Min(on.Materials.Count, en.Materials.Count); k++)
                    {
                        var om = orig.Material(on.Materials[k]);
                        var em = e.Material(en.Materials[k]);
                        if (om == null || em == null) continue;
                        var os = ImportRun.Slots(om);
                        var es = ImportRun.Slots(em);
                        for (int s = 0; s < os.Length; s++)
                        {
                            if (os[s] == null || es[s] == null || !seen.Add("tex:" + os[s] + "|" + es[s])) continue;
                            var a = ImportFiles.Read(full, os[s], out _);
                            files.TryGetValue(es[s], out var b);
                            if (!ImportRun.Same(a, b))
                                diff.Add("texture " + os[s] + " (material " + om.Id + "): the exported " + es[s] + " has other bytes ("
                                         + (a?.Length ?? 0) + " and " + (b?.Length ?? 0) + " bytes).");
                        }
                    }
                }
            }
        }

        static void Mesh(PkgMesh om, byte[] origBin, PkgMesh em, byte[] exBin, HashSet<string> seen, List<string> diff)
        {
            if (om == null || em == null || !seen.Add("mesh:" + om.Id + "|" + em.Id)) return;
            var a = Slice(origBin, om);
            var b = Slice(exBin, em);
            if (!ImportRun.Same(a, b))
                diff.Add("mesh " + om.Id + " (" + om.Name + "): the exported mesh " + em.Id + " has other bytes ("
                         + (a?.Length ?? 0) + " and " + (b?.Length ?? 0) + " bytes, flags " + om.Flags + " and " + em.Flags + ").");
        }

        /// <summary>The bytes the mesh's layout needs, without the padding after them.</summary>
        static byte[] Slice(byte[] bin, PkgMesh m)
        {
            long need = PackageReader.MeshBytes(m.V, m.I, m.Flags);
            if (bin == null || m.Off < 0 || m.Off + need > bin.Length) return null;
            var r = new byte[need];
            Buffer.BlockCopy(bin, (int)m.Off, r, 0, (int)need);
            return r;
        }
    }
}
