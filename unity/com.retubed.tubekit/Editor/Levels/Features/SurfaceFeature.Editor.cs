// TubeKit for Unity's part of the level feature "surface" (the reading part is Editor\Shared\SurfaceFeature.cs): decals.
//
// A URP Decal Projector becomes a mesh node of the level. Its mesh is clipped from the level's own meshes inside the
// projector's box (SurfaceDecals.Clip): the triangles that face the projector within 80 degrees, cut to the box, lifted
// off the surface by 2 to 10 mm (1 mm per 10 m from the player start), with UVs from the projector's size, pivot, UV
// scale, and UV offset. Its material is lit transparent with a decal draw order (item package format 9), made from the
// projector's Shader Graphs/Decal material: Base Map, the projector's Opacity, and Priority as the draw order. The game
// then builds it as any mesh, blended by the decal's alpha alone, so where its picture is clear the surface shows as it
// was. A decal has no normal map in the game: the Normal Map is left out with a note. It is matte (roughness 1) unless
// its decal Shader Graph has a Smoothness float (roughness 1 minus it), and not metal unless it has a Metallic float.
//
// The checks: a projector with no material or one TubeKit cannot read (error), one that touches nothing (warning, left
// out), one that moves or lies on a part that moves (warning, left out of it: a decal does not move), more than
// SurfaceFeature.MaxDecals projectors or a decal above SurfaceFeature.MaxDecalTriangles triangles (error), and notes for
// what is left out: Angle Fade, Rendering Layers, a material that affects only normals, a Priority above 30. A mesh with
// a TubeKit/Item Preview material of a Decal Order that floats more than 5 cm off every surface gets a warning. Unity's
// own preview of a projector needs the Decal renderer feature: a note with a button that selects the renderer says so.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using TubeKit.Unity;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TubeKit.Backend
{
    internal sealed partial class SurfaceFeature
    {
        /// <summary>the state of one level's export: the projectors counted, the receivers found once, the materials made</summary>
        sealed class DecalState
        {
            internal int Projectors;
            internal List<SurfaceDecals.Receiver> Receivers;
            internal Vector3? Start;
        }

        /// <summary>the decal materials of one package build: (material, opacity, order) to the package's material ID</summary>
        static readonly ConditionalWeakTable<PackageBuild, Dictionary<string, string>> madeMaterials = new ConditionalWeakTable<PackageBuild, Dictionary<string, string>>();

        internal override bool IsContent(GameObject go)
        {
            var p = go.GetComponent<DecalProjector>();
            return p != null && p.enabled;
        }

        internal override bool Handles(Component c) => c is DecalProjector;

        internal override string Since => "1.2.0";

        internal override string OlderTubeKit(LvlLevel l)
        {
            foreach (var n in l.Nodes) if (n.Parts.Get<DecalPart>() != null) return "draws its decals as unlit glows";
            return null;
        }

        static DecalState State(LevelExport e)
        {
            var s = e.Lvl.Parts.Get<DecalState>();
            if (s == null) e.Lvl.Parts.Set(s = new DecalState());
            return s;
        }

        internal override void ExportNode(LevelExport e, GameObject go, LvlNode n, int index)
        {
            var p = go.GetComponent<DecalProjector>();
            if (p == null || !p.enabled) return;
            var st = State(e);
            st.Projectors++;
            if (st.Projectors > MaxDecals)
            {
                if (st.Projectors == MaxDecals + 1)
                    e.Error("The level has more than " + MaxDecals + " Decal Projectors. Remove some, or make them into one larger decal.", p);
                return;
            }
            var look = SurfaceDecals.Look(p, out string why);
            if (look == null)
            {
                e.Error(why, p.material != null ? (UnityEngine.Object)p.material : p);
                return;
            }
            foreach (var note in look.Notes) e.Note(note, p);
            if (p.startAngleFade < 180f || p.endAngleFade < 180f)
                e.Note("The Decal Projector " + go.name + " has an Angle Fade, which is left out. The decal covers the surfaces that face it within 80 degrees.", p);
            uint layers = p.renderingLayerMask;
            if (layers != 1u && layers != uint.MaxValue)
                e.Note("The Decal Projector " + go.name + " has Rendering Layers, which are left out. The decal lies on every mesh in its box.", p);
            var mover = SurfaceDecals.Mover(p.transform);
            if (mover != null)
            {
                e.Warning("The Decal Projector " + go.name + " moves with " + mover.name + ", and a decal does not move. It is left out. Put it outside the moving part.", p);
                return;
            }
            if (st.Receivers == null) st.Receivers = SurfaceDecals.Receivers(e.Find<MeshRenderer>());
            if (st.Start == null) st.Start = SurfaceDecals.StartOf(e.Find<TubeKitPlayerStart>(), e.Level);
            var geo = SurfaceDecals.Clip(p, st.Receivers, st.Start.Value, MaxDecalTriangles);
            foreach (var m in geo.Moving)
                e.Warning("The Decal Projector " + go.name + " reaches " + m.name + ", which moves, and a decal does not move with it. The decal is left off " + m.name + ".", p);
            int tris = geo.Triangles.Count / 3;
            if (tris == 0)
            {
                e.Warning("The Decal Projector " + go.name + " touches no surface of the level that faces it, so it is left out. Move it onto a surface, or make its box deeper.", p);
                return;
            }
            if (tris > MaxDecalTriangles)
            {
                e.Error("The Decal Projector " + go.name + " makes a decal of more than " + MaxDecalTriangles.ToString("N0", CultureInfo.InvariantCulture)
                        + " triangles. Make its box smaller, or put it on a simpler mesh.", p);
                return;
            }
            n.Parts.Set(new DecalPart { Triangles = tris });
            n.CastShadows = false;
            if (!e.Building) return;
            var mesh = geo.ToMesh(go.name + " decal", false);
            try
            {
                int id = e.Build.AddMesh(mesh, p);
                if (id < 0) return;
                string mat = MaterialOf(e.Build, p, look);
                if (mat == null) return;
                n.Mesh = id;
                n.Materials.Add(mat);
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        /// <summary>the package's ID of a decal material, made once per build for each material, opacity, and order</summary>
        static string MaterialOf(PackageBuild build, DecalProjector p, SurfaceDecals.DecalLook look)
        {
            var made = madeMaterials.GetOrCreateValue(build);
            string key = look.Material.GetInstanceID() + " " + look.Opacity.ToString("R", CultureInfo.InvariantCulture) + " " + look.Order;
            if (made.TryGetValue(key, out var have)) return have;
            var d = new PkgMaterial
            {
                Blend = "transparent",
                Lit = true,
                Decal = look.Order,
                Color = new[] { look.Color.r, look.Color.g, look.Color.b, look.Color.a * look.Opacity },
                Roughness = look.Roughness,
                Metal = look.Metal,
            };
            string label = "the decal material " + look.Material.name;
            if (look.BaseMap != null) d.Base = MaterialBridge.ExportMap(look.BaseMap, F45T.Kind.ColorAlpha, build, look.Material, label);
            // "decal:" cannot start the name of a material asset (a colon is not allowed in a file name), so no other ID is the same
            string b = "decal:" + look.Material.name, id = b;
            for (int k = 2; build.Doc.Material(id) != null; k++) id = b + " " + k;
            d.Id = id;
            build.Doc.Materials.Add(d);
            made[key] = id;
            return id;
        }

        internal override void Export(LevelExport e)
        {
            var projectors = e.Find<DecalProjector>();
            foreach (var p in projectors)
                if (p != null && !p.enabled) e.Note("The Decal Projector " + p.name + " is disabled, so it is left out.", p);
            if (projectors.Exists(p => p != null && p.enabled)) RendererFeatureNote(e);
            FloatingDecals(e);
        }

        /// <summary>Unity's Scene view draws a Decal Projector only with the Decal renderer feature: a note when the URP renderer has none</summary>
        static void RendererFeatureNote(LevelExport e)
        {
            var data = SurfaceDecals.DefaultRenderer();
            if (data == null || SurfaceDecals.HasDecalFeature(data)) return;
            var i = e.Note("Unity draws Decal Projectors only with the Decal renderer feature, which the URP Renderer " + data.name
                           + " does not have. The game draws the decals either way. Select the renderer, then press Add Renderer Feature and Decal.", data);
            i.FixLabel = "Select the URP Renderer";
            i.Fix = () => { Selection.activeObject = data; EditorGUIUtility.PingObject(data); };
        }

        /// <summary>a mesh drawn as a decal (TubeKit/Item Preview with a Decal Order) that has no surface within 5 cm</summary>
        static void FloatingDecals(LevelExport e)
        {
            var all = e.Find<MeshRenderer>();
            foreach (var r in all)
            {
                if (r == null || !r.enabled || !SurfaceDecals.IsDecalMaterial(r.sharedMaterials)) continue;
                var near = r.bounds;
                near.Expand(2f * SurfaceDecals.FloatDistance);
                bool any = false;
                foreach (var o in all)
                    if (o != null && o != r && o.enabled && !SurfaceDecals.IsDecalMaterial(o.sharedMaterials) && o.bounds.Intersects(near)) { any = true; break; }
                if (!any)
                    e.Warning(r.name + " is drawn as a decal, but no surface of the level lies within 5 cm of it. Move it onto a surface.", r);
            }
        }
    }
}

namespace TubeKit.Unity.Editor
{
    /// <summary>A URP Decal Projector made into a mesh: its look, the level's meshes it may lie on, and the clipping.</summary>
    internal static class SurfaceDecals
    {
        /// <summary>the largest angle between a surface and the projector's direction that the decal still covers</summary>
        internal const float MaxAngle = 80f;
        /// <summary>a decal mesh farther than this from every surface is said to float</summary>
        internal const float FloatDistance = 0.05f;
        /// <summary>the lift off the surface, 1 mm per 10 m from the player start, is within these</summary>
        internal const float MinLift = 0.002f, MaxLift = 0.01f;

        internal sealed class DecalLook
        {
            internal Material Material;
            internal Texture BaseMap, NormalMap;
            internal Color Color = Color.white;
            internal float Opacity = 1f, NormalBlend = 1f;
            /// <summary>matte unless the material's Smoothness says otherwise, and not metal unless its Metallic does</summary>
            internal float Roughness = 1f, Metal;
            internal int Order;
            internal readonly List<string> Notes = new List<string>();
        }

        static readonly string[] BaseNames = { "Base_Map", "_BaseMap", "_BaseColorMap", "_MainTex" };
        static readonly string[] NormalNames = { "Normal_Map", "_NormalMap", "_BumpMap" };
        static readonly string[] ColorNames = { "_BaseColor", "Base_Color", "_Color" };
        static readonly string[] SmoothnessNames = { "Smoothness", "_Smoothness" };
        static readonly string[] MetalNames = { "Metallic", "_Metallic" };

        static string First(Material m, string[] names)
        {
            foreach (var n in names) if (m.HasProperty(n)) return n;
            return null;
        }

        /// <summary>what the game draws of a projector's material, or null with the error</summary>
        internal static DecalLook Look(DecalProjector p, out string why)
        {
            why = null;
            var m = p.material;
            if (m == null || m.shader == null)
            {
                why = "The Decal Projector " + p.name + " has no material. Give it a material on Shader Graphs/Decal.";
                return null;
            }
            string baseName = First(m, BaseNames);
            if (baseName == null || !m.shader.name.StartsWith("Shader Graphs/", StringComparison.Ordinal))
            {
                why = "The Decal Projector " + p.name + " uses the material " + m.name + " on the shader " + m.shader.name
                      + ", which TubeKit cannot read. Use a material on Shader Graphs/Decal.";
                return null;
            }
            var look = new DecalLook { Material = m, BaseMap = m.GetTexture(baseName), Opacity = Mathf.Clamp01(p.fadeFactor) };
            string normal = First(m, NormalNames);
            if (normal != null) look.NormalMap = m.GetTexture(normal);
            if (m.HasProperty("Normal_Blend")) look.NormalBlend = Mathf.Clamp01(m.GetFloat("Normal_Blend"));
            string color = First(m, ColorNames);
            if (color != null) look.Color = m.GetColor(color);
            string smooth = First(m, SmoothnessNames), metal = First(m, MetalNames);
            if (smooth != null) look.Roughness = 1f - Mathf.Clamp01(m.GetFloat(smooth));
            if (metal != null) look.Metal = Mathf.Clamp01(m.GetFloat(metal));
            int order = m.HasProperty("_DrawOrder") ? Mathf.RoundToInt(m.GetFloat("_DrawOrder")) : 0;
            look.Order = Mathf.Clamp(order, 0, TubeKit.Backend.PackageReader.MaxDecalOrder);
            if (order != look.Order)
                look.Notes.Add("The decal material " + m.name + " has the Priority " + order + ", drawn as " + look.Order + ". A decal's draw order goes from 0 to " + TubeKit.Backend.PackageReader.MaxDecalOrder + ".");
            // a decal blends by its alpha alone, so its clear part leaves the surface as it was: that way has no normal map
            if (look.NormalMap != null)
                look.Notes.Add("The decal material " + m.name + " has a Normal Map, which is left out. The game draws a decal with its picture and color only.");
            if (m.HasProperty("_AffectAlbedo") && m.GetFloat("_AffectAlbedo") < 0.5f)
                look.Notes.Add("The decal material " + m.name + " affects only normals, which the game cannot draw. The decal is drawn with its color too.");
            return look;
        }

        /// <summary>a GameObject of the projector's parents (or itself) that moves: an Animator or an Animation on it, or what the motion feature says moves (MotionFeature.Moves). Null when none moves</summary>
        internal static GameObject Mover(Transform t)
        {
            for (var x = t; x != null; x = x.parent)
                if (x.GetComponent<Animator>() != null || x.GetComponent<Animation>() != null) return x.gameObject;
            return t != null && TubeKit.Backend.MotionFeature.Moves(t.gameObject) ? t.gameObject : null;
        }

        /// <summary>where the player starts: the first TubeKit Player Start, else the TubeKit Level</summary>
        internal static Vector3 StartOf(List<TubeKitPlayerStart> starts, TubeKitLevel level)
        {
            foreach (var s in starts) if (s != null) return s.transform.position;
            return level != null ? level.transform.position : Vector3.zero;
        }

        /// <summary>the lift for a decal at a distance from the player start</summary>
        internal static float LiftAt(float distance) => Mathf.Clamp(distance * 0.0001f, MinLift, MaxLift);

        internal sealed class Receiver
        {
            internal MeshRenderer Renderer;
            internal Mesh Mesh;
            internal Transform Transform;
            internal GameObject Moves;
        }

        /// <summary>the level's meshes a decal may lie on: drawn, opaque or cut out, not drawn as a decal themselves</summary>
        internal static List<Receiver> Receivers(List<MeshRenderer> renderers)
        {
            var list = new List<Receiver>();
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || IsDecalMaterial(r.sharedMaterials)) continue;
                list.Add(new Receiver { Renderer = r, Mesh = mf.sharedMesh, Transform = r.transform, Moves = Mover(r.transform) });
            }
            return list;
        }

        /// <summary>true for a submesh's material a decal does not lie on: see-through, or a decal of its own</summary>
        static bool SeeThrough(Material m) => m == null || m.renderQueue > 2450;

        /// <summary>true when a renderer draws a decal: a TubeKit/Item Preview material with a Decal Order of 0 or more and a see-through blend</summary>
        internal static bool IsDecalMaterial(Material[] mats)
        {
            if (mats == null) return false;
            foreach (var m in mats)
                if (m != null && m.shader != null && m.shader.name == MaterialBridge.PreviewShader && m.HasProperty("_DecalOrder")
                    && m.GetFloat("_DecalOrder") >= 0f && m.GetFloat("_Blend") > 0.5f) return true;
            return false;
        }

        internal sealed class Geometry
        {
            internal readonly List<Vector3> Vertices = new List<Vector3>();
            internal readonly List<Vector3> Normals = new List<Vector3>();
            internal readonly List<Vector2> Uvs = new List<Vector2>();
            internal readonly List<int> Triangles = new List<int>();
            internal readonly List<GameObject> Moving = new List<GameObject>();

            internal Mesh ToMesh(string name, bool tangents)
            {
                var m = new Mesh { name = name };
                if (Vertices.Count > 65535) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(Vertices);
                m.SetNormals(Normals);
                m.SetUVs(0, Uvs);
                m.SetTriangles(Triangles, 0);
                m.RecalculateBounds();
                if (tangents) m.RecalculateTangents();
                return m;
            }
        }

        struct Corner
        {
            internal Vector3 P;     // in the projector's box space
            internal Vector3 B;     // barycentric weights in the receiver's triangle
        }

        /// <summary>
        /// The decal's mesh in the projector's own local space (the node's space): every receiver triangle that faces the
        /// projector within MaxAngle, cut to its box, lifted off the surface. Stops a little past maxTriangles.
        /// </summary>
        internal static Geometry Clip(DecalProjector p, List<Receiver> receivers, Vector3 start, int maxTriangles)
        {
            var g = new Geometry();
            var t = p.transform;
            Matrix4x4 boxToWorld = p.scaleMode == DecalScaleMode.InheritFromHierarchy ? t.localToWorldMatrix : Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            Matrix4x4 worldToBox = boxToWorld.inverse;
            Matrix4x4 worldToNode = t.worldToLocalMatrix;
            Matrix4x4 normalToNode = t.localToWorldMatrix.transpose;
            bool flipNode = t.localToWorldMatrix.determinant < 0f;
            Vector3 size = p.size, pivot = p.pivot;
            Vector3 lo = pivot - size * 0.5f, hi = pivot + size * 0.5f;
            Vector2 uvScale = p.uvScale, uvBias = p.uvBias;
            Vector3 toward = -boxToWorld.MultiplyVector(Vector3.forward).normalized;
            float minDot = Mathf.Cos(MaxAngle * Mathf.Deg2Rad);
            var box = WorldBounds(boxToWorld, lo, hi);
            // the lift grows with the decal's distance from the player start: depth precision falls off with distance
            float lifted = LiftAt(Vector3.Distance(start, box.center));
            var poly = new List<Corner>(12);
            var next = new List<Corner>(12);
            foreach (var r in receivers)
            {
                if (!r.Renderer.bounds.Intersects(box)) continue;
                var mesh = r.Mesh;
                var verts = mesh.vertices;
                var normals = mesh.normals;
                bool smooth = normals != null && normals.Length == verts.Length;
                Matrix4x4 L = r.Transform.localToWorldMatrix;
                Matrix4x4 NL = L.inverse.transpose;
                bool flip = L.determinant < 0f;
                var world = new Vector3[verts.Length];
                for (int k = 0; k < verts.Length; k++) world[k] = L.MultiplyPoint3x4(verts[k]);
                var mats = r.Renderer.sharedMaterials;
                bool reached = false;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                    if (s < mats.Length && SeeThrough(mats[s])) continue;
                    var idx = mesh.GetTriangles(s);
                    for (int k = 0; k + 2 < idx.Length; k += 3)
                    {
                        Vector3 a = world[idx[k]], b = world[idx[k + 1]], c = world[idx[k + 2]];
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        if (flip) n = -n;
                        float len = n.magnitude;
                        if (len < 1e-12f) continue;
                        n /= len;
                        if (Vector3.Dot(n, toward) < minDot) continue;
                        poly.Clear();
                        poly.Add(new Corner { P = worldToBox.MultiplyPoint3x4(a), B = new Vector3(1, 0, 0) });
                        poly.Add(new Corner { P = worldToBox.MultiplyPoint3x4(b), B = new Vector3(0, 1, 0) });
                        poly.Add(new Corner { P = worldToBox.MultiplyPoint3x4(c), B = new Vector3(0, 0, 1) });
                        for (int axis = 0; axis < 3 && poly.Count >= 3; axis++)
                        {
                            ClipPlane(poly, next, axis, lo[axis], true);
                            Swap(ref poly, ref next);
                            if (poly.Count < 3) break;
                            ClipPlane(poly, next, axis, hi[axis], false);
                            Swap(ref poly, ref next);
                        }
                        if (poly.Count < 3) continue;
                        if (r.Moves != null)
                        {
                            reached = true;
                            break;
                        }
                        int first = g.Vertices.Count;
                        foreach (var q in poly)
                        {
                            Vector3 w = boxToWorld.MultiplyPoint3x4(q.P) + n * lifted;
                            g.Vertices.Add(worldToNode.MultiplyPoint3x4(w));
                            Vector3 wn = n;
                            if (smooth)
                            {
                                Vector3 sn = q.B.x * NL.MultiplyVector(normals[idx[k]]) + q.B.y * NL.MultiplyVector(normals[idx[k + 1]]) + q.B.z * NL.MultiplyVector(normals[idx[k + 2]]);
                                if (sn.sqrMagnitude > 1e-12f) wn = sn.normalized;
                            }
                            g.Normals.Add(normalToNode.MultiplyVector(wn).normalized);
                            g.Uvs.Add(new Vector2(((q.P.x - pivot.x) / size.x + 0.5f) * uvScale.x + uvBias.x,
                                                  ((q.P.y - pivot.y) / size.y + 0.5f) * uvScale.y + uvBias.y));
                        }
                        for (int v = 1; v + 1 < poly.Count; v++)
                        {
                            g.Triangles.Add(first);
                            if (flipNode) { g.Triangles.Add(first + v + 1); g.Triangles.Add(first + v); }
                            else { g.Triangles.Add(first + v); g.Triangles.Add(first + v + 1); }
                        }
                        if (g.Triangles.Count / 3 > maxTriangles) return g;
                    }
                    if (reached) break;
                }
                if (reached && !g.Moving.Contains(r.Moves)) g.Moving.Add(r.Moves);
            }
            return g;
        }

        static void Swap(ref List<Corner> a, ref List<Corner> b)
        {
            var x = a;
            a = b;
            b = x;
        }

        /// <summary>one Sutherland-Hodgman step: keeps the part of the polygon at or above (low) or at or below (high) the value on the axis</summary>
        static void ClipPlane(List<Corner> src, List<Corner> dst, int axis, float value, bool low)
        {
            dst.Clear();
            int count = src.Count;
            for (int i = 0; i < count; i++)
            {
                var cur = src[i];
                var nxt = src[(i + 1) % count];
                float dc = low ? cur.P[axis] - value : value - cur.P[axis];
                float dn = low ? nxt.P[axis] - value : value - nxt.P[axis];
                if (dc >= 0f) dst.Add(cur);
                if ((dc >= 0f) != (dn >= 0f))
                {
                    float f = dc / (dc - dn);
                    dst.Add(new Corner { P = Vector3.Lerp(cur.P, nxt.P, f), B = Vector3.Lerp(cur.B, nxt.B, f) });
                }
            }
        }

        static Bounds WorldBounds(Matrix4x4 m, Vector3 lo, Vector3 hi)
        {
            var b = new Bounds(m.MultiplyPoint3x4(lo), Vector3.zero);
            for (int k = 1; k < 8; k++)
                b.Encapsulate(m.MultiplyPoint3x4(new Vector3((k & 1) != 0 ? hi.x : lo.x, (k & 2) != 0 ? hi.y : lo.y, (k & 4) != 0 ? hi.z : lo.z)));
            return b;
        }

        /// <summary>the URP renderer the project draws with, or null</summary>
        internal static ScriptableRendererData DefaultRenderer()
        {
            var urp = (GraphicsSettings.currentRenderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (urp == null) return null;
            var so = new SerializedObject(urp);
            var list = so.FindProperty("m_RendererDataList");
            var index = so.FindProperty("m_DefaultRendererIndex");
            if (list == null || !list.isArray || list.arraySize == 0) return null;
            int k = index != null ? Mathf.Clamp(index.intValue, 0, list.arraySize - 1) : 0;
            return list.GetArrayElementAtIndex(k).objectReferenceValue as ScriptableRendererData;
        }

        internal static bool HasDecalFeature(ScriptableRendererData data)
        {
            foreach (var f in data.rendererFeatures) if (f is DecalRendererFeature) return true;
            return false;
        }
    }
}
