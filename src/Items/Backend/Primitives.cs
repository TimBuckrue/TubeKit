// Unity's built-in meshes, by shape or by an item package's primitive name, at the sizes the Unity editor gives them:
// a cube and a sphere 1 across, a cylinder and a capsule 1 across and 2 long along y, a quad 1 by 1. Shared for the
// session and never destroyed. No game type is named here.
//
// Unity's default resources hold two sets of shapes. GameObject.CreatePrimitive, and so the editor, uses Cube.fbx and
// Quad.fbx, and New-Sphere.fbx, New-Capsule.fbx, and New-Cylinder.fbx. Sphere.fbx, Capsule.fbx, and Cylinder.fbx are
// older shapes of other sizes (measured in the game: the old cylinder 2 x 2 x 2, the old capsule 2 x 4 x 2). So the
// editor's own mesh is asked for first by its name, then the one CreatePrimitive gives, and only then the old one. Each
// shape's source is one log line. A mesh whose size is still not the editor's is replaced by a copy scaled to it, with
// one more line: the safety net, as a scaled old shape has the editor's size but not its vertices, normals, and UVs.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class Primitives
    {
        static readonly Dictionary<PrimitiveType, Mesh> cache = new Dictionary<PrimitiveType, Mesh>();

        /// <summary>the package name of a primitive, or null for an unknown name</summary>
        internal static PrimitiveType? Parse(string name)
        {
            switch (name)
            {
                case "sphere": return PrimitiveType.Sphere;
                case "cube": return PrimitiveType.Cube;
                case "cylinder": return PrimitiveType.Cylinder;
                case "quad": return PrimitiveType.Quad;
                case "capsule": return PrimitiveType.Capsule;
                default: return null;
            }
        }

        /// <summary>the size of a primitive in the Unity editor, which a package's scale is made against</summary>
        internal static Vector3 EditorSize(PrimitiveType type)
        {
            switch (type)
            {
                case PrimitiveType.Cylinder:
                case PrimitiveType.Capsule: return new Vector3(1f, 2f, 1f);
                case PrimitiveType.Quad: return new Vector3(1f, 1f, 0f);
                default: return Vector3.one;
            }
        }

        /// <summary>the built-in resource of the editor's shape: New-Sphere.fbx and the like for the shapes Unity replaced</summary>
        internal static string EditorResource(PrimitiveType type) =>
            type == PrimitiveType.Cube || type == PrimitiveType.Quad ? type + ".fbx" : "New-" + type + ".fbx";

        internal static Mesh Mesh(PrimitiveType type)
        {
            if (cache.TryGetValue(type, out var m) && m != null) return m;
            m = null;
            string from = EditorResource(type);
            try { m = Resources.GetBuiltinResource<Mesh>(from); } catch (Exception) { }
            if (m == null)
            {
                from = "GameObject.CreatePrimitive";
                try
                {
                    var tmp = GameObject.CreatePrimitive(type);
                    m = tmp.GetComponent<MeshFilter>().sharedMesh;
                    UnityEngine.Object.DestroyImmediate(tmp);
                }
                catch (Exception) { m = null; }
            }
            if (m == null)
            {
                from = type + ".fbx";
                try { m = Resources.GetBuiltinResource<Mesh>(from); } catch (Exception) { }
            }
            if (m != null)
            {
                var size = m.bounds.size;
                KitLog.Detail($"items: the built-in {type} is {m.name} from {from}, {size.x:0.###} x {size.y:0.###} x {size.z:0.###}");
            }
            m = AtEditorSize(type, m);
            cache[type] = m;
            return m;
        }

        /// <summary>the factor on each axis that brings a mesh of this size to the editor's size, 1 where it is already</summary>
        internal static Vector3 Factor(Vector3 have, Vector3 want)
        {
            var f = Vector3.one;
            for (int i = 0; i < 3; i++)
                if (want[i] > 0f && have[i] > 1e-6f && Mathf.Abs(have[i] / want[i] - 1f) > 0.01f) f[i] = want[i] / have[i];
            return f;
        }

        /// <summary>the mesh, or a copy scaled about its middle to the editor's size when it is not that size</summary>
        static Mesh AtEditorSize(PrimitiveType type, Mesh src)
        {
            if (src == null) return null;
            var b = src.bounds;
            var f = Factor(b.size, EditorSize(type));
            if (f == Vector3.one) return src;
            if (!src.isReadable)
            {
                KitLog.Detail($"items: the built-in {type} is {b.size.x:0.###} x {b.size.y:0.###} x {b.size.z:0.###} and cannot be read, so it is used as it is");
                return src;
            }
            var mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = src.name + " (editor size)";
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = b.center + Vector3.Scale(v[i] - b.center, f);
            mesh.vertices = v;
            // a normal of a surface scaled by f turns by the inverse of f
            var n = mesh.normals;
            var inv = new Vector3(1f / f.x, 1f / f.y, 1f / f.z);
            for (int i = 0; i < n.Length; i++) n[i] = Vector3.Scale(n[i], inv).normalized;
            if (n.Length == v.Length) mesh.normals = n;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            KitLog.Detail($"items: the built-in {type} is {b.size.x:0.###} x {b.size.y:0.###} x {b.size.z:0.###}, so a copy at the editor's size is used");
            return mesh;
        }
    }
}
