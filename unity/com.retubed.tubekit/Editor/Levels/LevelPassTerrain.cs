// A Unity Terrain in a level: exported as plain mesh nodes under the terrain's own node (TerrainMesher makes the
// chunks), one ground material for the whole terrain, and Mesh Colliders with a game surface per terrain layer. The
// game draws them as any mesh: no format change. TubeKit Terrain (Runtime\TubeKitTerrain.cs) holds the few settings
// Unity's Terrain has no field for. A terrain without it exports with its defaults: Mesh Detail Full, a ground material
// made from the first terrain layer, the level's surface (or the terrain's TubeKit Surface) for every layer, and its
// trees. The fix buttons that need a setting add the component.
//
// Chunk nodes are children of the terrain's node. Unity draws a terrain at its position, never turned or scaled, so
// each chunk node takes the inverse of the turn and scale its parents give it. TerrainChunkNodes lists the chunk
// nodes with their terrain, for the lightmaps: a chunk's UV1 is the terrain's own lightmap UV (0 to 1 over the whole
// terrain), so the terrain's lightmap index and scale and offset apply to every chunk as they are.
using System;
using System.Collections.Generic;
using System.Globalization;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class LevelPass
    {
        /// <summary>the most terrain triangles a level may have, drawn and collided alike</summary>
        internal const long MostTerrainTriangles = 1500000;
        /// <summary>the most terrains a level may have</summary>
        internal const int MostTerrains = 16;
        /// <summary>neighbor terrains further apart than this along their edge get a warning (TubeKit joins them anyway)</summary>
        internal const float TerrainGap = 0.05f;

        /// <summary>the chunk nodes of the level's terrains: the node's index and its terrain (for the lightmaps)</summary>
        internal readonly List<KeyValuePair<int, Terrain>> TerrainChunkNodes = new List<KeyValuePair<int, Terrain>>();

        Dictionary<Terrain, TerrainMesher.Source> terrains;
        List<TerrainMesher.Source> terrainList;
        readonly Dictionary<TerrainLayer, Material> layerMaterials = new Dictionary<TerrainLayer, Material>();
        Material plainGround;

        static int StepOf(TubeKitTerrain tk)
        {
            if (tk == null) return 1;
            int s = (int)tk.meshDetail;
            return s == 2 || s == 4 ? s : 1;
        }

        static string DetailName(int step) => step == 4 ? "Quarter" : step == 2 ? "Half" : "Full";

        static string Count(long n) => n.ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>sets a terrain's Mesh Detail, adding TubeKit Terrain when it has none, with undo</summary>
        internal static void SetDetail(Terrain t, TerrainMeshDetail detail)
        {
            if (t == null) return;
            var tk = t.GetComponent<TubeKitTerrain>();
            if (tk == null) tk = Undo.AddComponent<TubeKitTerrain>(t.gameObject);
            ExportFix.Change("Set Mesh Detail", tk, () => tk.meshDetail = detail);
        }

        /// <summary>every exported terrain, read once, joined to its neighbors, with the level's terrain checks</summary>
        void PrepareTerrains()
        {
            if (terrains != null) return;
            terrains = new Dictionary<Terrain, TerrainMesher.Source>();
            terrainList = new List<TerrainMesher.Source>();
            var found = Find<Terrain>();
            foreach (var t in found)
            {
                if (!t.enabled) continue;
                if (t.terrainData == null) continue;
                if (terrainList.Count == MostTerrains)
                {
                    Error("The level has " + found.Count + " terrains. A level has at most " + MostTerrains + ". Join some into one, or make the rest meshes.", t);
                    break;
                }
                var tk = t.GetComponent<TubeKitTerrain>();
                var s = TerrainMesher.Read(t, StepOf(tk));
                s.DefaultSurface = TerrainSurface(t.gameObject);
                var layers = t.terrainData.terrainLayers ?? new TerrainLayer[0];
                s.LayerSurface = new string[layers.Length];
                for (int k = 0; k < layers.Length; k++)
                {
                    string own = tk != null && tk.surfaces != null && k < tk.surfaces.Length ? (tk.surfaces[k] ?? "").Trim() : "";
                    s.LayerSurface[k] = own.Length > 0 ? own : null;
                }
                if (tk != null && tk.tintFromLayers && s.Layers > 0) s.LayerTint = LayerTints(t, layers);
                terrains[t] = s;
                terrainList.Add(s);
            }
            foreach (var seam in TerrainMesher.Join(terrainList))
            {
                if (!seam.SameGrid)
                    Warn(seam.A.Name + " and " + seam.B.Name + " meet, but their height samples do not line up along the edge, so a gap can show between them. Give both the same size, Heightmap Resolution, and Mesh Detail.", seam.B.Terrain);
                else if (seam.Apart > TerrainGap)
                    Warn(seam.A.Name + " and " + seam.B.Name + " do not meet along their shared edge: their heights there are up to " + ExportText.Num(seam.Apart)
                         + " m apart. The game joins them halfway, so the edge looks different from Unity. Smooth the edge with the terrain tools.", seam.B.Terrain);
            }
            TreeCaps();
            long total = 0;
            TerrainMesher.Source biggest = null;
            long most = -1;
            foreach (var s in terrainList)
            {
                long tris = TerrainMesher.Triangles(s);
                total += tris;
                if (tris > most) { most = tris; biggest = s; }
            }
            if (total > MostTerrainTriangles && biggest != null)
            {
                var t = biggest.Terrain;
                string share = terrainList.Count > 1 ? ", and the level's terrains have " + Count(total) : "";
                var i = Error(biggest.Name + " has " + Count(most) + " triangles at Mesh Detail " + DetailName(biggest.Step) + share
                              + ". A level's terrains have at most " + Count(MostTerrainTriangles) + ". Set Mesh Detail to Half or Quarter, or make the terrain smaller.", t);
                if (biggest.Step < 4)
                {
                    var next = biggest.Step == 1 ? TerrainMeshDetail.Half : TerrainMeshDetail.Quarter;
                    i.FixLabel = "Set Mesh Detail to " + next;
                    i.Fix = () => SetDetail(t, next);
                }
            }
        }

        /// <summary>the terrain's own surface (its TubeKit Surface), else the level's</summary>
        string TerrainSurface(GameObject go)
        {
            var ts = go.GetComponent<TubeKitSurface>();
            string own = ts != null ? (ts.surface ?? "").Trim() : "";
            return own.Length > 0 ? own : Lvl.Surface;
        }

        /// <summary>the terrain on go, as chunk nodes under n. Runs in the walk, after n was added</summary>
        void TerrainNode(GameObject go, LvlNode n)
        {
            var t = go.GetComponent<Terrain>();
            if (!t.enabled) { Note(Who(go) + " has a disabled Terrain, so it is left out.", t); return; }
            if (t.terrainData == null)
            {
                Error(Who(go) + " has a Terrain with no Terrain Data. Set its Terrain Data, or remove the Terrain.", t);
                return;
            }
            PrepareTerrains();
            if (!terrains.TryGetValue(t, out var s)) return;
            var tk = go.GetComponent<TubeKitTerrain>();
            var d = t.terrainData;

            // what Unity's terrain has that the game's does not
            bool painted = s.Layers > 1 && Painted(s);
            if (painted && s.LayerTint == null)
            {
                var i = Note(Who(go) + ": only the ground material is drawn. Painted layers set the surfaces, and with Tint From Layers their colors.", t);
                i.FixLabel = "Turn on Tint From Layers";
                i.Fix = () =>
                {
                    var own = t.GetComponent<TubeKitTerrain>();
                    if (own == null) own = Undo.AddComponent<TubeKitTerrain>(go);
                    ExportFix.Change("Turn on Tint From Layers", own, () => own.tintFromLayers = true);
                };
            }
            else if (!painted && tk != null && tk.tintFromLayers)
                Note(Who(go) + " has Tint From Layers on, but no layer but the first is painted, so the ground is not tinted.", tk);
            else if (painted && s.LayerTint != null) LighterLayers(go, t, s);
            if (d.detailPrototypes != null && d.detailPrototypes.Length > 0)
                Note(Who(go) + ": grass and details are left out. The game has no grass shader.", t);

            // the colliders: the Terrain Collider says the terrain is solid
            var tc = go.GetComponent<TerrainCollider>();
            bool solid = tc != null && tc.enabled && tc.terrainData != null;
            if (!solid)
            {
                var i = Note(Who(go) + " has no Terrain Collider, so the player and bullets pass through it. Add a Terrain Collider to make it solid.", t);
                if (tc == null)
                {
                    i.FixLabel = "Add a Terrain Collider";
                    i.Fix = () =>
                    {
                        var c = Undo.AddComponent<TerrainCollider>(go);
                        c.terrainData = t.terrainData;
                        ExportCache.Bump();
                    };
                }
            }

            // the place: Unity draws a terrain unturned and unscaled at its position
            var local = go.transform.worldToLocalMatrix * Matrix4x4.Translate(t.GetPosition());
            float[] cpos = { 0, 0, 0 }, crot = { 0, 0, 0, 1 }, cscale = { 1, 1, 1 };
            if (!Near(local, Matrix4x4.identity))
            {
                var p = (Vector3)local.GetColumn(3);
                var r = local.rotation;
                var sc = local.lossyScale;
                if (!local.ValidTRS() || !Near(Matrix4x4.TRS(p, r, sc), local))
                {
                    Error(Who(go) + " is under parents that turn and scale it unevenly at once, and a terrain is always drawn unturned and unscaled. Reset the rotation or the scale of its parents.", t);
                    return;
                }
                cpos = V3(p);
                crot = Rot(r);
                cscale = V3(sc);
            }

            var groundMat = GroundMaterial(go, t, tk);
            if (groundMat == null) return;
            bool matOk = Supported(groundMat);
            triangles += TerrainMesher.Triangles(s);
            // a layer with no surface of its own takes the terrain's: none at all is the warning every collider gets
            if (solid && s.DefaultSurface == null && (s.LayerSurface.Length == 0 || Array.IndexOf(s.LayerSurface, null) >= 0)) noSurface.Add(go);
            TreesOf(go, t, tk, n, cpos, crot, cscale, solid);
            if (build == null || !matOk) return;

            string matId = s.LayerTint != null ? TintedMaterialId(groundMat) : MaterialId(groundMat);
            int parent = Lvl.Nodes.IndexOf(n);
            bool shadows = t.shadowCastingMode != ShadowCastingMode.Off;
            foreach (var c in TerrainMesher.Chunks(s, terrainList))
            {
                string name = go.name + " Chunk " + c.Cx + " " + c.Cz;
                var mesh = TerrainMesher.ToMesh(c, name, null, true);
                Made(mesh);
                var cn = new LvlNode { Name = name, Parent = parent, Pos = cpos, Rot = crot, Scale = cscale, CastShadows = shadows };
                int index = Lvl.Nodes.Count;
                Lvl.Nodes.Add(cn);
                NodeObjects.Add(go);
                TerrainChunkNodes.Add(new KeyValuePair<int, Terrain>(index, t));
                int id = build.AddMesh(mesh, go);
                if (id < 0) { Errors++; return; }
                shared.MeshContext[id] = go;
                cn.Mesh = id;
                cn.Materials.Add(matId);
                if (!solid) continue;
                if (c.BySurface.Count == 1)
                {
                    cn.Colliders.Add(new LvlCollider { Shape = "mesh", Mesh = id });
                    cn.Surface = c.BySurface[0].Key;
                    continue;
                }
                foreach (var g in c.BySurface)
                {
                    string gname = name + " " + (g.Key ?? "Default Surface");
                    var gm = TerrainMesher.ToMesh(c, gname, g.Value, false);
                    Made(gm);
                    int gid = build.AddMesh(gm, go);
                    if (gid < 0) { Errors++; return; }
                    shared.MeshContext[gid] = go;
                    var gn = new LvlNode { Name = gname, Parent = index, Surface = g.Key };
                    gn.Colliders.Add(new LvlCollider { Shape = "mesh", Mesh = gid });
                    Lvl.Nodes.Add(gn);
                    NodeObjects.Add(go);
                }
            }
        }

        readonly Dictionary<Material, string> tintedIds = new Dictionary<Material, string>();
        readonly Dictionary<TerrainLayer, Color> layerColors = new Dictionary<TerrainLayer, Color>();

        /// <summary>
        /// Tint From Layers' ratios: each layer's average color (its color map times its tint, in linear light) over the
        /// first layer's. The first layer is white. A layer whose color cannot be read is white too, with a warning
        /// </summary>
        Color[] LayerTints(Terrain t, TerrainLayer[] layers)
        {
            var c = new Color[layers.Length];
            var first = layers.Length > 0 && layers[0] != null ? LayerColor(t, layers[0]) : Color.white;
            for (int k = 0; k < layers.Length; k++)
            {
                var l = layers[k] != null ? LayerColor(t, layers[k]) : first;
                c[k] = k == 0 ? Color.white : new Color(l.r / Mathf.Max(first.r, 1e-3f), l.g / Mathf.Max(first.g, 1e-3f), l.b / Mathf.Max(first.b, 1e-3f), 1f);
            }
            return c;
        }

        /// <summary>a terrain layer's average color in linear light, its tint included</summary>
        internal Color LayerColor(Terrain t, TerrainLayer l)
        {
            if (layerColors.TryGetValue(l, out var have)) return have;
            var tint = l.diffuseRemapMax;
            var c = new Color(Mathf.Clamp01(tint.x), Mathf.Clamp01(tint.y), Mathf.Clamp01(tint.z), 1f).linear;
            if (l.diffuseTexture != null)
            {
                var px = TextureConvert.Copy(l.diffuseTexture, true, out string why);
                if (px == null || px.Data == null || px.Data.Length == 0)
                    Warn("The color of the terrain layer " + l.name + " of " + t.name + " could not be read for Tint From Layers (" + (why ?? "no pixels") + "), so it tints nothing.", t);
                else
                {
                    double r = 0, g = 0, b = 0;
                    foreach (var p in px.Data)
                    {
                        r += Mathf.GammaToLinearSpace(p.r / 255f);
                        g += Mathf.GammaToLinearSpace(p.g / 255f);
                        b += Mathf.GammaToLinearSpace(p.b / 255f);
                    }
                    int n = px.Data.Length;
                    c = new Color(c.r * (float)(r / n), c.g * (float)(g / n), c.b * (float)(b / n), 1f);
                }
            }
            layerColors[l] = c;
            return c;
        }

        /// <summary>the ground material once more, for a tinted terrain: the same maps and numbers, with Vertex Colors 1 (format 9)</summary>
        string TintedMaterialId(Material m)
        {
            if (tintedIds.TryGetValue(m, out var have)) return have;
            string b = (string.IsNullOrEmpty(m.name) ? "Ground" : m.name) + " Tinted";
            string id = b;
            for (int k = 2; shared.MaterialById.ContainsKey(id) || build.Doc.Material(id) != null; k++) id = b + " " + k;
            shared.MaterialById[id] = m;
            var d = MaterialBridge.Export(m, id, build, m);
            if (d != null)
            {
                d.Id = id;
                d.VertexColors = 1f;
                build.Doc.Materials.Add(d);
            }
            tintedIds[m] = id;
            return id;
        }

        /// <summary>a painted layer lighter than the first in a color by more than this ratio gets the warning</summary>
        internal const float LighterBy = 1.05f;

        /// <summary>
        /// Tint From Layers can only darken (a vertex color is at most 1): a painted layer lighter than the first in red,
        /// green, or blue adds nothing in that color. One warning for each such layer, with a fix that makes it the first
        /// </summary>
        void LighterLayers(GameObject go, Terrain t, TerrainMesher.Source s)
        {
            var layers = t.terrainData.terrainLayers;
            for (int k = 1; k < s.LayerTint.Length && k < layers.Length; k++)
            {
                if (layers[k] == null || layers[0] == null || !PaintedLayer(s, k)) continue;
                var r = s.LayerTint[k];
                var names = new List<string>();
                if (r.r > LighterBy) names.Add("red");
                if (r.g > LighterBy) names.Add("green");
                if (r.b > LighterBy) names.Add("blue");
                if (names.Count == 0) continue;
                var i = Warn("The terrain layer " + layers[k].name + " of " + Who(go) + " is lighter than the first layer, " + layers[0].name + ", in " + ExportText.List(names)
                             + ". Tint From Layers can only darken the ground, so " + layers[k].name + " adds nothing in " + (names.Count == 1 ? "that color" : "those colors")
                             + ". Make the lightest layer the first, or give " + layers[k].name + " a darker color.", t);
                int index = k;
                i.FixLabel = "Make " + layers[k].name + " the first layer";
                i.Fix = () => MakeFirstLayer(t, index);
            }
        }

        /// <summary>a layer is painted somewhere (a weight above 0.01)</summary>
        static bool PaintedLayer(TerrainMesher.Source s, int l)
        {
            if (s.Alpha == null || l >= s.Layers) return false;
            for (int z = 0; z < s.AlphaH; z++)
                for (int x = 0; x < s.AlphaW; x++)
                    if (s.Alpha[z, x, l] > 0.01f) return true;
            return false;
        }

        /// <summary>
        /// puts terrain layer k first, with undo: the layer list, the painted weights (so nothing painted moves), and
        /// TubeKit Terrain's surfaces swap places with the first's
        /// </summary>
        internal static void MakeFirstLayer(Terrain t, int k)
        {
            var d = t.terrainData;
            var layers = d.terrainLayers;
            if (k <= 0 || k >= layers.Length) return;
            var tk = t.GetComponent<TubeKitTerrain>();
            Undo.RegisterCompleteObjectUndo(tk != null ? new UnityEngine.Object[] { d, tk } : new UnityEngine.Object[] { d }, "Make terrain layer first");
            int w = d.alphamapWidth, h = d.alphamapHeight;
            var a = d.GetAlphamaps(0, 0, w, h);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    float v = a[z, x, 0];
                    a[z, x, 0] = a[z, x, k];
                    a[z, x, k] = v;
                }
            var l0 = layers[0];
            layers[0] = layers[k];
            layers[k] = l0;
            d.terrainLayers = layers;
            d.SetAlphamaps(0, 0, a);
            if (tk != null && tk.surfaces != null && tk.surfaces.Length > k)
            {
                var s0 = tk.surfaces[0];
                tk.surfaces[0] = tk.surfaces[k];
                tk.surfaces[k] = s0;
                EditorUtility.SetDirty(tk);
            }
            EditorUtility.SetDirty(d);
            ExportCache.Bump();
        }

        static bool Painted(TerrainMesher.Source s)
        {
            if (s.Alpha == null) return false;
            for (int z = 0; z < s.AlphaH; z++)
                for (int x = 0; x < s.AlphaW; x++)
                    for (int l = 1; l < s.Layers; l++)
                        if (s.Alpha[z, x, l] > 0.01f) return true;
            return false;
        }

        static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int k = 0; k < 16; k++)
                if (Mathf.Abs(a[k] - b[k]) > 1e-4f * Mathf.Max(1f, Mathf.Abs(b[k]))) return false;
            return true;
        }

        /// <summary>
        /// the terrain's one material: its TubeKit Terrain's Ground Material, else one made from the first terrain
        /// layer, else plain gray with a warning
        /// </summary>
        Material GroundMaterial(GameObject go, Terrain t, TubeKitTerrain tk)
        {
            if (tk != null && tk.groundMaterial != null) return tk.groundMaterial;
            var layers = t.terrainData.terrainLayers;
            if (layers != null)
                foreach (var l in layers)
                    if (l != null) return LayerMaterial(l);
            Warn(Who(go) + " has no terrain layer and no Ground Material, so the game draws it plain gray. Paint a terrain layer, or set a Ground Material on its TubeKit Terrain.", t);
            if (plainGround == null)
            {
                plainGround = NewLit("Terrain Ground");
                if (plainGround != null) plainGround.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.5f));
            }
            return plainGround;
        }

        static Material NewLit(string name)
        {
            var shader = Shader.Find(MaterialBridge.UrpLit);
            if (shader == null) return null;
            var m = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
            Made(m);
            return m;
        }

        /// <summary>a URP Lit material made from a terrain layer, once per layer: its maps, its colors, and its tile size as tiling (UV0 is in meters)</summary>
        internal Material LayerMaterial(TerrainLayer l)
        {
            if (layerMaterials.TryGetValue(l, out var have) && have != null) return have;
            var m = MakeLayerMaterial(l);
            layerMaterials[l] = m;
            return m;
        }

        internal static Material MakeLayerMaterial(TerrainLayer l)
        {
            var m = NewLit(string.IsNullOrEmpty(l.name) ? "Terrain Layer" : l.name);
            if (m == null) return null;
            m.SetTexture("_BaseMap", l.diffuseTexture);
            var tint = l.diffuseRemapMax;
            m.SetColor("_BaseColor", new Color(Mathf.Clamp01(tint.x), Mathf.Clamp01(tint.y), Mathf.Clamp01(tint.z), 1f));
            var size = l.tileSize;
            var scale = new Vector2(size.x > 0f ? 1f / size.x : 1f, size.y > 0f ? 1f / size.y : 1f);
            m.SetTextureScale("_BaseMap", scale);
            m.SetTextureOffset("_BaseMap", new Vector2(l.tileOffset.x * scale.x, l.tileOffset.y * scale.y));
            if (l.normalMapTexture != null)
            {
                m.SetTexture("_BumpMap", l.normalMapTexture);
                m.SetFloat("_BumpScale", l.normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (l.maskMapTexture != null)
            {
                // a terrain layer's mask map: metal in red, occlusion in green, smoothness in alpha, as URP Lit reads them
                m.SetTexture("_MetallicGlossMap", l.maskMapTexture);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", l.maskMapTexture);
                m.EnableKeyword("_OCCLUSIONMAP");
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_OcclusionStrength", 1f);
            }
            else
            {
                m.SetFloat("_Metallic", Mathf.Clamp01(l.metallic));
                m.SetFloat("_Smoothness", Mathf.Clamp01(l.smoothness));
            }
            return m;
        }
    }
}
