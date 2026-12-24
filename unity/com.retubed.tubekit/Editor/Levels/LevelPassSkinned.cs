// A Skinned Mesh Renderer in a level: drawn in the pose it has in the scene. The export bakes it with BakeMesh (bones
// where they stand, blend shapes at their weights, the renderer's own scale taken out, so the baked mesh sits under the
// renderer's own transform as a Mesh Filter would) into a plain mesh node with its materials. A Mesh Collider beside it
// that uses the same mesh takes the same pose. Nothing about it moves in the game. docs\weenies\level-terrain.md has
// the maker's side, docs\UNITY.md the row.
//
// BakesPose is the one place that decides whether a skinned mesh is baked. Today every one is. Full skinning, for a
// skinned mesh the motion feature animates, is built later on top of this: it changes BakesPose and nothing else here.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class LevelPass
    {
        /// <summary>the poses baked in this pass, by the renderer's GameObject (for the Mesh Collider beside it)</summary>
        readonly Dictionary<GameObject, SkinnedPose> poses = new Dictionary<GameObject, SkinnedPose>();

        sealed class SkinnedPose
        {
            internal Mesh Source;
            internal Mesh Baked;
        }

        /// <summary>
        /// The one decision: true when the Skinned Mesh Renderer is drawn in its scene pose as a plain mesh. Every one
        /// is today. A skinned mesh the motion feature animates will return false here and be exported skinned.
        /// </summary>
        internal static bool BakesPose(SkinnedMeshRenderer smr) => true;

        void Skinned(GameObject go, LvlNode n, SkinnedMeshRenderer smr)
        {
            if (!smr.enabled) { Note(Who(go) + " has a disabled Skinned Mesh Renderer, so its mesh is left out.", smr); return; }
            var src = smr.sharedMesh;
            if (src == null) { Error(Who(go) + " has a Skinned Mesh Renderer but no mesh. Set its mesh, or remove the Skinned Mesh Renderer.", smr); return; }
            if (!BakesPose(smr)) return;

            // the bones the mesh is bound to must all be there, or the pose is wrong
            var bones = smr.bones;
            int need = src.bindposeCount;
            if (need > 0)
            {
                int missing = 0;
                if (bones == null || bones.Length != need) missing = need - (bones == null ? 0 : System.Math.Min(bones.Length, need));
                if (bones != null)
                    for (int k = 0; k < bones.Length && k < need; k++)
                        if (bones[k] == null) missing++;
                if (missing > 0)
                {
                    Error(Who(go) + "'s Skinned Mesh Renderer is missing " + ExportText.Plural(missing, "bone", "bones")
                          + ", so its pose cannot be baked. Assign its bones again, or put its model back in the scene.", smr);
                    return;
                }
            }

            bool blend = false;
            for (int k = 0; k < src.blendShapeCount; k++)
                if (smr.GetBlendShapeWeight(k) != 0f) { blend = true; break; }
            Note(Who(go) + " is a skinned mesh. It is drawn in the pose it has in the scene"
                 + (blend ? ", with its blend shapes as they are set" : "") + ". It does not move.", smr);

            var mats = smr.sharedMaterials;
            if (!MaterialsFit(go, smr, mats, src.subMeshCount)) return;
            for (int s = 0; s < src.subMeshCount; s++)
                if (src.GetTopology(s) == MeshTopology.Triangles) triangles += src.GetIndexCount(s) / 3;
            n.CastShadows = smr.shadowCastingMode != ShadowCastingMode.Off;
            if (build == null) return;

            var baked = BakePose(smr);
            if (baked == null)
            {
                Error(Who(go) + "'s skinned mesh could not be baked in its pose. See the Console for details.", smr);
                return;
            }
            poses[go] = new SkinnedPose { Source = src, Baked = baked };
            int id = build.AddMesh(baked, smr);
            if (id < 0) { Errors++; return; }
            n.Mesh = id;
            shared.MeshContext[id] = go;
            foreach (var m in mats) n.Materials.Add(MaterialId(m));
        }

        /// <summary>a renderer's materials: one for each submesh, none empty, each one TubeKit can export</summary>
        bool MaterialsFit(GameObject go, Renderer r, Material[] mats, int submeshes)
        {
            bool ok = true;
            if (mats.Length != submeshes)
            {
                Error(Who(go) + " has " + ExportText.Plural(mats.Length, "material", "materials") + " for " + ExportText.Plural(submeshes, "submesh", "submeshes")
                      + ". Give its " + ObjectNames.NicifyVariableName(r.GetType().Name) + " exactly " + submeshes + ".", r);
                ok = false;
            }
            for (int k = 0; k < mats.Length; k++)
            {
                if (mats[k] == null) { Error(Who(go) + " has an empty material slot (Element " + k + "). Set a material in it.", r); ok = false; }
                else if (!Supported(mats[k])) ok = false;
            }
            return ok;
        }

        /// <summary>
        /// The renderer's mesh in its scene pose, in the renderer's own space (its scale taken out, so the mesh sits
        /// under its transform as a Mesh Filter's would), with normals, tangents, and bounds for that pose. A new mesh,
        /// destroyed after the export. Null when Unity cannot bake it.
        /// </summary>
        internal static Mesh BakePose(SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            var m = new Mesh { name = (src != null ? src.name : "Skinned") + " (pose)", hideFlags = HideFlags.HideAndDontSave };
            try
            {
                if (src != null) m.indexFormat = src.indexFormat;
                smr.BakeMesh(m, true);
                if (m.vertexCount == 0) { Object.DestroyImmediate(m); return null; }
                Unit(m);
                m.RecalculateBounds();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                Object.DestroyImmediate(m);
                return null;
            }
            Made(m);
            return m;
        }

        /// <summary>
        /// BakeMesh with the scale taken out leaves the normals and tangents scaled with it (a tangent of a strip at scale 2
        /// came out longer than 1, and the mesh format's 8 bits clip it). They are directions: made unit length here, each
        /// tangent keeping its sign in w
        /// </summary>
        static void Unit(Mesh m)
        {
            var n = m.normals;
            if (n != null && n.Length == m.vertexCount)
            {
                for (int k = 0; k < n.Length; k++) n[k] = n[k].sqrMagnitude > 1e-12f ? n[k].normalized : Vector3.up;
                m.normals = n;
            }
            var t = m.tangents;
            if (t != null && t.Length == m.vertexCount)
            {
                for (int k = 0; k < t.Length; k++)
                {
                    var d = new Vector3(t[k].x, t[k].y, t[k].z);
                    d = d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.right;
                    t[k] = new Vector4(d.x, d.y, d.z, t[k].w >= 0f ? 1f : -1f);
                }
                m.tangents = t;
            }
        }

        /// <summary>the mesh a Mesh Collider exports:the baked pose when it uses the skinned mesh of its own GameObject</summary>
        Mesh ColliderMesh(GameObject go, Mesh mesh)
        {
            return mesh != null && poses.TryGetValue(go, out var p) && p.Source == mesh ? p.Baked : mesh;
        }

        /// <summary>a mesh made for this export, destroyed once the editor has finished the export</summary>
        static void Made(Object o)
        {
            if (o == null) return;
            EditorApplication.delayCall += () => { if (o != null) Object.DestroyImmediate(o); };
        }
    }
}
