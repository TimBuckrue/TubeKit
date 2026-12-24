// A level's terrain trees: each tree instance becomes a node of its prototype prefab as Unity's terrain draws it, the
// first level of its LOD Group (or the Mesh Renderer on its root) and the colliders on its root when the terrain has a
// Terrain Collider. Every tree of a prototype names the same package meshes and materials, so 2,000 trees of one
// prototype are one mesh and one material in the package and in the game (the game makes each package mesh once, and
// gives every Mesh Collider of it the same Mesh). No wind, no billboards, no other levels of detail.
//
// Each prototype is read once (TreeTemplate), with its checks: a tree shader the game does not have, a prefab with
// nothing Unity's terrain would draw. The level's caps: 2,000 trees and 1,500,000 tree triangles.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class LevelPass
    {
        /// <summary>the most trees a level may have, and the count above which it warns</summary>
        internal const int MostTrees = 2000, ManyTrees = 500;
        /// <summary>the most triangles a level's trees may have together</summary>
        internal const long MostTreeTriangles = 1500000;

        sealed class TreePart
        {
            internal string Name;
            internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
            internal int? Mesh;
            internal string Primitive;
            internal readonly List<string> Materials = new List<string>();
            internal bool CastShadows;
            internal readonly List<LvlCollider> Colliders = new List<LvlCollider>();
            internal string Surface;
        }

        sealed class TreeTemplate
        {
            internal GameObject Prefab;
            internal bool Ok;
            internal long Triangles;
            /// <summary>the prefab root's own turn and scale (its position is left out, as Unity's terrain does)</summary>
            internal float[] RootRot, RootScale;
            internal bool RootIsPlain;
            /// <summary>Parts[0] is the root's own (its renderer and colliders), the rest its first level's renderers below it</summary>
            internal readonly List<TreePart> Parts = new List<TreePart>();
        }

        readonly Dictionary<(GameObject, bool), TreeTemplate> treeTemplates = new Dictionary<(GameObject, bool), TreeTemplate>();
        readonly HashSet<Material> treeShaderSaid = new HashSet<Material>();
        bool treeLodNote;

        static bool TreesOn(Terrain t, TubeKitTerrain tk) => (tk == null || tk.trees) && t.drawTreesAndFoliage;

        static bool Solid(Terrain t)
        {
            var tc = t.GetComponent<TerrainCollider>();
            return tc != null && tc.enabled && tc.terrainData != null;
        }

        /// <summary>the level's tree caps, over every terrain whose trees are exported (PrepareTerrains)</summary>
        void TreeCaps()
        {
            long count = 0, tris = 0, most = -1;
            Terrain busiest = null;
            foreach (var s in terrainList)
            {
                var t = s.Terrain;
                if (!TreesOn(t, t.GetComponent<TubeKitTerrain>())) continue;
                var d = t.terrainData;
                var protos = d.treePrototypes;
                long here = 0;
                foreach (var inst in d.treeInstances)
                {
                    if (inst.prototypeIndex < 0 || inst.prototypeIndex >= protos.Length) continue;
                    var tt = TemplateFor(protos[inst.prototypeIndex].prefab, Solid(t), t, inst.prototypeIndex);
                    if (tt == null || !tt.Ok) continue;
                    here++;
                    tris += tt.Triangles;
                }
                count += here;
                if (here > most) { most = here; busiest = t; }
            }
            if (count > MostTrees)
            {
                var i = Error("The level has " + Count(count) + " trees. A level has at most " + Count(MostTrees) + ". Remove some, or turn off Trees on a terrain's TubeKit Terrain.", busiest);
                var b = busiest;
                i.FixLabel = "Turn off Trees on " + b.name;
                i.Fix = () =>
                {
                    var tk = b.GetComponent<TubeKitTerrain>();
                    if (tk == null) tk = Undo.AddComponent<TubeKitTerrain>(b.gameObject);
                    ExportFix.Change("Turn off Trees", tk, () => tk.trees = false);
                };
            }
            else if (count > ManyTrees)
                Warn("The level has " + Count(count) + " trees. Above " + Count(ManyTrees) + " it loads more slowly and may not hold the frame rate in a headset. Use fewer trees.", busiest);
            if (tris > MostTreeTriangles)
                Error("The level's trees have " + Count(tris) + " triangles. A level's trees have at most " + Count(MostTreeTriangles) + ". Use simpler tree models, or fewer trees.", busiest);
        }

        /// <summary>a prototype read once: its parts, its triangles, and its checks. Null without a prefab</summary>
        TreeTemplate TemplateFor(GameObject prefab, bool collide, Terrain t, int index)
        {
            if (prefab == null)
            {
                if (treeTemplates.ContainsKey((null, collide))) return null;
                treeTemplates[(null, collide)] = null;
                Warn("Tree " + index + " of " + t.name + " has no prefab, so its trees are left out. Set its prefab in the terrain's tree list.", t);
                return null;
            }
            if (treeTemplates.TryGetValue((prefab, collide), out var have)) return have;
            var tt = new TreeTemplate { Prefab = prefab };
            treeTemplates[(prefab, collide)] = tt;
            var root = prefab.transform;
            tt.RootRot = Rot(root.localRotation);
            tt.RootScale = V3(root.localScale);
            tt.RootIsPlain = Quaternion.Angle(root.localRotation, Quaternion.identity) < 1e-3f && (root.localScale - Vector3.one).sqrMagnitude < 1e-10f;

            // what Unity's terrain draws of a tree: its LOD Group's first level, else the Mesh Renderer on its root
            var drawn = new List<MeshRenderer>();
            var lod = prefab.GetComponent<LODGroup>();
            if (lod != null && lod.lodCount > 0)
            {
                var lods = lod.GetLODs();
                foreach (var r in lods[0].renderers)
                    if (r is MeshRenderer mr && mr.enabled) drawn.Add(mr);
                if (lods.Length > 1 && !treeLodNote)
                {
                    treeLodNote = true;
                    Note("The tree " + prefab.name + " is drawn at its first level of detail at every distance. Its other levels and billboards are left out.", prefab);
                }
            }
            else
            {
                var mr = prefab.GetComponent<MeshRenderer>();
                if (mr != null && mr.enabled) drawn.Add(mr);
            }
            if (drawn.Count == 0)
            {
                Warn("The tree " + prefab.name + " has no Mesh Renderer on its root and no LOD Group, so its trees are left out. Unity's terrain draws only those.", prefab);
                return tt;
            }

            bool ok = true;
            var rootPart = new TreePart { Name = prefab.name };
            tt.Parts.Add(rootPart);
            foreach (var mr in drawn)
            {
                var part = mr.transform == root ? rootPart : new TreePart { Name = mr.name };
                if (part != rootPart)
                {
                    var m = root.worldToLocalMatrix * mr.transform.localToWorldMatrix;
                    var p = (Vector3)m.GetColumn(3);
                    var q = m.rotation;
                    var sc = m.lossyScale;
                    if (!m.ValidTRS() || !Near(Matrix4x4.TRS(p, q, sc), m))
                    {
                        Error("The tree " + prefab.name + " has " + mr.name + " under parents that turn and scale it unevenly at once, which a level cannot place. Reset the rotation or the scale of its parents.", mr);
                        ok = false;
                        continue;
                    }
                    part.Pos = V3(p);
                    part.Rot = Rot(q);
                    part.Scale = V3(sc);
                    tt.Parts.Add(part);
                }
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null) { Error("The tree " + prefab.name + " has a Mesh Renderer with no mesh on " + mr.name + ". Set its mesh.", mr); ok = false; continue; }
                var mats = mr.sharedMaterials;
                bool matsOk = true;
                foreach (var mat in mats)
                    if (mat != null && IsTreeShader(mat.shader))
                    {
                        matsOk = false;
                        if (treeShaderSaid.Add(mat))
                        {
                            Errors++;
                            issues.Error("The material " + mat.name + " of the tree " + prefab.name + " uses the shader " + mat.shader.name + ", which the game does not have. Change it to URP Lit with Alpha Clipping.", mat, Id);
                        }
                    }
                string prim = ItemPass.PrimitiveOf(mesh);
                if (!matsOk || !MaterialsFit(mr.gameObject, mr, mats, prim != null ? 1 : mesh.subMeshCount)) { ok = false; continue; }
                for (int s = 0; s < mesh.subMeshCount; s++)
                    if (mesh.GetTopology(s) == MeshTopology.Triangles) tt.Triangles += mesh.GetIndexCount(s) / 3;
                part.CastShadows = mr.shadowCastingMode != ShadowCastingMode.Off;
                if (build == null) continue;
                if (prim != null) part.Primitive = prim;
                else
                {
                    int id = build.AddMesh(mesh, mr);
                    if (id < 0) { Errors++; ok = false; continue; }
                    shared.MeshContext[id] = mesh;
                    part.Mesh = id;
                }
                foreach (var mat in mats) part.Materials.Add(MaterialId(mat));
            }
            if (collide)
            {
                // the colliders on the root, as Unity's terrain makes a tree solid
                var tmp = new LvlNode();
                Colliders(prefab, tmp);
                rootPart.Colliders.AddRange(tmp.Colliders);
                rootPart.Surface = tmp.Surface;
            }
            tt.Ok = ok;
            return tt;
        }

        static bool IsTreeShader(Shader s)
        {
            if (s == null) return false;
            string n = s.name;
            return n.IndexOf("SpeedTree", StringComparison.OrdinalIgnoreCase) >= 0 || n.StartsWith("Nature/", StringComparison.Ordinal)
                   || n.IndexOf("Tree Creator", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>the terrain's trees as nodes under a node of their own, placed in the terrain's space</summary>
        void TreesOf(GameObject go, Terrain t, TubeKitTerrain tk, LvlNode terrainNode, float[] cpos, float[] crot, float[] cscale, bool solid)
        {
            var d = t.terrainData;
            var instances = d.treeInstances;
            if (instances.Length == 0) return;
            if (!TreesOn(t, tk))
            {
                Note(Who(go) + ": its " + ExportText.Plural(instances.Length, "tree is", "trees are") + " left out, as " + (t.drawTreesAndFoliage ? "Trees is off on its TubeKit Terrain." : "Draw Trees is off on its Terrain."), t);
                return;
            }
            var protos = d.treePrototypes;
            var size = d.size;
            int container = -1;
            foreach (var inst in instances)
            {
                if (inst.prototypeIndex < 0 || inst.prototypeIndex >= protos.Length) continue;
                var tt = TemplateFor(protos[inst.prototypeIndex].prefab, solid, t, inst.prototypeIndex);
                if (tt == null || !tt.Ok) continue;
                triangles += tt.Triangles;
                if (build == null) continue;
                if (container < 0)
                {
                    container = Lvl.Nodes.Count;
                    Lvl.Nodes.Add(new LvlNode { Name = go.name + " Trees", Parent = Lvl.Nodes.IndexOf(terrainNode), Pos = cpos, Rot = crot, Scale = cscale });
                    NodeObjects.Add(go);
                }
                var at = Vector3.Scale(inst.position, size);
                int tree = Lvl.Nodes.Count;
                var tn = new LvlNode
                {
                    Name = tt.Prefab.name,
                    Parent = container,
                    Pos = V3(at),
                    Rot = Rot(Quaternion.Euler(0f, inst.rotation * Mathf.Rad2Deg, 0f)),
                    Scale = new[] { inst.widthScale, inst.heightScale, inst.widthScale },
                };
                Lvl.Nodes.Add(tn);
                NodeObjects.Add(go);
                int holder = tree;
                LvlNode rootNode = tn;
                if (!tt.RootIsPlain)
                {
                    holder = Lvl.Nodes.Count;
                    rootNode = new LvlNode { Name = tt.Prefab.name + " Root", Parent = tree, Rot = tt.RootRot, Scale = tt.RootScale };
                    Lvl.Nodes.Add(rootNode);
                    NodeObjects.Add(go);
                }
                Fill(rootNode, tt.Parts[0]);
                for (int k = 1; k < tt.Parts.Count; k++)
                {
                    var p = tt.Parts[k];
                    var pn = new LvlNode { Name = p.Name, Parent = holder, Pos = p.Pos, Rot = p.Rot, Scale = p.Scale };
                    Fill(pn, p);
                    Lvl.Nodes.Add(pn);
                    NodeObjects.Add(go);
                }
            }
        }

        static void Fill(LvlNode n, TreePart p)
        {
            n.Mesh = p.Mesh;
            n.Primitive = p.Primitive;
            n.Materials.AddRange(p.Materials);
            n.CastShadows = p.CastShadows;
            n.Colliders.AddRange(p.Colliders);
            if (p.Colliders.Count > 0) n.Surface = p.Surface;
        }
    }
}
