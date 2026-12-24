// Terrain in a level: chunks of 64 x 64 quads at the Mesh Detail, heights from the heightmap, shared edge vertices
// between chunks and between neighbor terrains, holes, UV0 and UV1, the ground material, a collider per surface, the
// budget with its fix, and the checks. Terrains are made in code (LevelFixtures.MakeTerrain). Run them alone with
// -tkOnly Terrain.
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TubeKit.Unity.DevTests.LevelFixtures;

namespace TubeKit.Unity.DevTests
{
    internal static class TerrainTests
    {
        /// <summary>a starter level with its floor and walls taken away, so the terrain is the ground</summary>
        static Scene Level(string name, out TubeKitLevel level)
        {
            var scene = Starter(Ctx.AssetDir + "/" + name + ".unity", name, out level);
            foreach (var n in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
            {
                var g = In(scene, n);
                if (g != null) Object.DestroyImmediate(g);
            }
            level.defaultSurface = "Concrete_Solid";
            return scene;
        }

        static float Flat(float x, float z) => 1f;

        static float Hills(float x, float z) => 1.5f + Mathf.Sin(x * 0.2f) * Mathf.Cos(z * 0.15f);

        static string Assets => Ctx.AssetDir + "/Terrain";

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        static Exported ExportOk(Scene scene)
        {
            var e = Export(scene, Ctx.Disk("pkg"));
            Issues.NoErrors(e.Result.Issues, "the export");
            T.Need(e.Level != null, "the level was written and read back: " + Issues.Text(e.Result.Issues));
            return e;
        }

        static List<LvlNode> Chunks(Exported e, string terrain) => e.Nodes(n => n.Name.StartsWith(terrain + " Chunk ") && n.Mesh.HasValue);

        static LvlNode Chunk(Exported e, string terrain, int cx, int cz)
        {
            var n = e.Node(terrain + " Chunk " + cx + " " + cz);
            T.Need(n != null, "the chunk " + cx + " " + cz + " of " + terrain);
            return n;
        }

        static void StartOn(Scene scene, float x, float z, System.Func<float, float, float> h)
        {
            var start = In(scene, "Player Start");
            start.transform.position = new Vector3(x, h(x, z), z);
        }

        /// <summary>a terrain with no TubeKit Terrain exports with the defaults: Full detail, a material from its first layer, the level's surface</summary>
        [TkTest]
        static void ExportsWithoutTheComponent()
        {
            var scene = Level("Plain", out var level);
            var grass = Layer(Assets, "Grass", Color.green, new Color(0.2f, 0.6f, 0.2f), 2f);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-32f, 0f, -32f), new Vector3(64f, 10f, 64f), 129, Hills, grass);
            StartOn(scene, 0f, 0f, Hills);
            T.True(t.GetComponent<TubeKitTerrain>() == null, "no TubeKit Terrain on it");
            var issues = Check(level);
            Issues.NoErrors(issues, "a plain terrain");
            T.Empty(issues.Where(i => i.Message.Contains("cannot have")).Select(i => i.Message), "nothing says a level cannot have a terrain");
            T.True(Issues.Find(issues, IssueLevel.Error, "Nothing below") == null, "the start on the terrain has ground under it");
            var e = ExportOk(scene);
            var root = e.Node("Ground");
            T.Need(root != null, "the terrain's own node");
            T.Near(new[] { -32f, 0f, -32f }, root.Pos, 1e-5f, "it stands at the terrain's corner");
            var chunks = Chunks(e, "Ground");
            T.Equal(4, chunks.Count, "128 quads a side at Full: 2 x 2 chunks");
            int rootIndex = e.Level.Nodes.IndexOf(root);
            T.True(chunks.All(c => c.Parent == rootIndex), "every chunk is under the terrain's node");
            T.True(chunks.All(c => c.Materials.Count == 1 && c.Materials[0] == chunks[0].Materials[0]), "one material for all chunks");
            var mat = e.Items.Material(chunks[0].Materials[0]);
            T.Need(mat != null, "the ground material is in the package");
            T.True(mat.Base != null, "it has the first layer's texture as its base map");
            T.Near(new[] { 0.5f, 0.5f }, mat.Tiling, 1e-5f, "a 2 m tile is tiling 0.5, as UV0 is in meters");
            T.True(chunks.All(c => c.Colliders.Count == 1 && c.Colliders[0].Shape == "mesh" && c.Colliders[0].Mesh == c.Mesh), "each chunk collides with its own mesh");
            T.True(chunks.All(c => c.Surface == null || c.Surface == "Concrete_Solid"), "with the level's surface");
        }

        /// <summary>Full, Half, and Quarter: the chunks, their vertices, and their triangles</summary>
        [TkTest]
        static void ChunksAre64Quads()
        {
            var scene = Level("Detail", out var level);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-50f, 0f, -50f), new Vector3(100f, 10f, 100f), 257, Hills);
            StartOn(scene, 0f, 0f, Hills);
            foreach (var (detail, chunks, quads) in new[] { (TerrainMeshDetail.Full, 16, 64), (TerrainMeshDetail.Half, 4, 64), (TerrainMeshDetail.Quarter, 1, 64) })
            {
                LevelPass.SetDetail(t, detail);
                var e = ExportOk(scene);
                var list = Chunks(e, "Ground");
                T.Equal(chunks, list.Count, detail + ": chunks");
                var m = e.Mesh(list[0].Mesh);
                T.Equal((quads + 1) * (quads + 1), m.vertexCount, detail + ": vertices of a chunk");
                T.Equal(quads * quads * 6, m.triangles.Length, detail + ": 8,192 triangles a chunk");
            }
        }

        /// <summary>each vertex is a height sample: its height is the heightmap's, its place the sample's</summary>
        [TkTest]
        static void HeightsMatchTheHeightmap()
        {
            var scene = Level("Heights", out var level);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-32f, -1f, -32f), new Vector3(64f, 8f, 64f), 129, Hills);
            StartOn(scene, 0f, 0f, Hills);
            var e = ExportOk(scene);
            var d = t.terrainData;
            float worst = 0f;
            foreach (var c in Chunks(e, "Ground"))
            {
                var m = e.Mesh(c.Mesh);
                foreach (var v in m.vertices)
                {
                    int i = Mathf.RoundToInt(v.x / d.size.x * 128f), j = Mathf.RoundToInt(v.z / d.size.z * 128f);
                    worst = Mathf.Max(worst, Mathf.Abs(v.y - d.GetHeight(i, j)));
                    worst = Mathf.Max(worst, Mathf.Abs(v.x - i * 0.5f) + Mathf.Abs(v.z - j * 0.5f));
                }
            }
            T.True(worst < 1e-4f, "every vertex sits on its height sample, worst " + worst.ToString("F6") + " m");
            // and Unity's own height in the world agrees at a sample
            var w = new Vector3(4f, 0f, 6f);
            T.Near(t.SampleHeight(w) + t.GetPosition().y, Hills(4f, 6f), 0.01f, "the terrain is the function made into it");
        }

        /// <summary>neighbor chunks share their edge vertices bit for bit, normals too, and so do neighbor terrains in the world</summary>
        [TkTest]
        static void ChunksShareEdges()
        {
            var scene = Level("Edges", out var level);
            var size = new Vector3(64f, 10f, 64f);
            MakeTerrain(scene, Assets, "West", new Vector3(-64f, 0f, -32f), size, 129, Hills);
            MakeTerrain(scene, Assets, "East", new Vector3(0f, 0f, -32f), size, 129, Hills);
            StartOn(scene, 2f, 0f, Hills);
            Issues.NoErrors(Check(level), "two neighbors");
            var e = ExportOk(scene);
            var a = e.Mesh(Chunk(e, "West", 0, 0).Mesh);
            var b = e.Mesh(Chunk(e, "West", 1, 0).Mesh);
            int bad = 0;
            for (int z = 0; z <= 64; z++)
            {
                int ka = z * 65 + 64, kb = z * 65;
                if (a.vertices[ka] != b.vertices[kb] || a.normals[ka] != b.normals[kb]) bad++;
            }
            T.Equal(0, bad, "the 65 vertices of the seam between chunk 0 0 and 1 0 are the same, normals too");
            var w = e.Mesh(Chunk(e, "West", 1, 0).Mesh);
            var east = e.Mesh(Chunk(e, "East", 0, 0).Mesh);
            float gap = 0f, turn = 0f;
            for (int z = 0; z <= 64; z++)
            {
                var pw = w.vertices[z * 65 + 64] + new Vector3(-64f, 0f, -32f);
                var pe = east.vertices[z * 65] + new Vector3(0f, 0f, -32f);
                gap = Mathf.Max(gap, (pw - pe).magnitude);
                turn = Mathf.Max(turn, Vector3.Angle(w.normals[z * 65 + 64], east.normals[z * 65]));
            }
            T.True(gap < 1e-4f, "West's east edge meets East's west edge in the world, apart at most " + gap.ToString("F6") + " m");
            T.True(turn < 0.5f, "with the same normals, apart at most " + turn.ToString("F3") + " degrees");
        }

        /// <summary>neighbors whose edges do not meet: a warning with the gap, and the game joins them halfway</summary>
        [TkTest]
        static void NeighborsAreJoinedHalfway()
        {
            var scene = Level("Join", out var level);
            var size = new Vector3(64f, 10f, 64f);
            MakeTerrain(scene, Assets, "West", new Vector3(-64f, 0f, -32f), size, 129, Flat);
            MakeTerrain(scene, Assets, "East", new Vector3(0f, 0f, -32f), size, 129, (x, z) => 1.4f);
            StartOn(scene, -10f, 0f, Flat);
            var warn = Issues.Expect(Check(level), IssueLevel.Warning, "the gap", "do not meet along their shared edge");
            T.True(warn != null && warn.Message.Contains("0.4"), "it says how far apart: " + (warn != null ? warn.Message : ""));
            var e = ExportOk(scene);
            var w = e.Mesh(Chunk(e, "West", 1, 0).Mesh);
            var east = e.Mesh(Chunk(e, "East", 0, 0).Mesh);
            T.Near(1.2f, w.vertices[64].y, 1e-3f, "West's edge is raised halfway");
            T.Near(1.2f, east.vertices[0].y, 1e-3f, "East's edge is lowered halfway");
            T.Near(1f, w.vertices[63].y, 1e-3f, "the rest of West is as made");
        }

        /// <summary>a hole is a gap in the drawn mesh and in the collider</summary>
        [TkTest]
        static void HolesAreGaps()
        {
            var scene = Level("Holes", out var level);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-16f, 0f, -16f), new Vector3(32f, 10f, 32f), 65, Flat);
            Hole(t, 2f, 4f, 2f, 4f);
            StartOn(scene, -8f, -8f, Flat);
            var e = ExportOk(scene);
            var c = Chunk(e, "Ground", 0, 0);
            var m = e.Mesh(c.Mesh);
            // 64 x 64 quads of 0.5 m, a 2 x 2 m hole: 16 quads, 32 triangles
            T.Equal((64 * 64 - 16) * 6, m.triangles.Length, "the hole's 16 quads are gone from the drawn mesh");
            T.Equal(c.Mesh, c.Colliders[0].Mesh, "the collider is the same mesh, the hole in it too");
            var tris = m.triangles;
            var v = m.vertices;
            bool inHole = false;
            for (int k = 0; k < tris.Length; k += 3)
            {
                var mid = (v[tris[k]] + v[tris[k + 1]] + v[tris[k + 2]]) / 3f + new Vector3(-16f, 0f, -16f);
                if (mid.x > 2f && mid.x < 4f && mid.z > 2f && mid.z < 4f) inHole = true;
            }
            T.False(inHole, "no triangle in the hole");
            LevelPass.SetDetail(t, TerrainMeshDetail.Half);
            e = ExportOk(scene);
            m = e.Mesh(Chunk(e, "Ground", 0, 0).Mesh);
            T.Equal((32 * 32 - 4) * 6, m.triangles.Length, "at Half, the hole is 4 coarser quads");
        }

        /// <summary>UV0 is meters from the terrain's corner, UV1 0 to 1 over the whole terrain (its lightmap UV), tangents along x</summary>
        [TkTest]
        static void UvsAndTangents()
        {
            var scene = Level("Uvs", out var level);
            MakeTerrain(scene, Assets, "Ground", new Vector3(-64f, 0f, -64f), new Vector3(128f, 10f, 128f), 129, Hills);
            StartOn(scene, 0f, 0f, Hills);
            var e = ExportOk(scene);
            var m = e.Mesh(Chunk(e, "Ground", 1, 1).Mesh);
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            m.GetUVs(0, uv0);
            m.GetUVs(1, uv1);
            var v = m.vertices;
            T.Need(uv0.Count == v.Length && uv1.Count == v.Length, "both UV channels");
            float worst0 = 0f, worst1 = 0f;
            for (int k = 0; k < v.Length; k++)
            {
                worst0 = Mathf.Max(worst0, (uv0[k] - new Vector2(v[k].x, v[k].z)).magnitude);
                worst1 = Mathf.Max(worst1, (uv1[k] - new Vector2(v[k].x / 128f, v[k].z / 128f)).magnitude);
            }
            T.True(worst0 < 1e-4f, "UV0 is the vertex's meters from the corner, worst " + worst0);
            T.True(worst1 < 1e-5f, "UV1 is its place on the whole terrain, 0 to 1, worst " + worst1);
            T.Near(new[] { 0.5f, 0.5f }, new[] { uv1[0].x, uv1[0].y }, 1e-6f, "chunk 1 1 starts in the terrain's middle");
            var n = m.normals;
            var t = m.tangents;
            T.True(Enumerable.Range(0, v.Length).All(k => Mathf.Abs(Vector3.Dot(n[k], new Vector3(t[k].x, t[k].y, t[k].z))) < 0.03f && t[k].x > 0.5f && t[k].w == -1f),
                   "each tangent runs along x, across its normal, with w -1 (the bitangent along z)");
        }

        /// <summary>the Ground Material wins over the first layer, and a made material comes from the first layer's maps</summary>
        [TkTest]
        static void GroundMaterial()
        {
            var scene = Level("Material", out var level);
            var rock = Layer(Assets, "Rock", Color.gray, Color.white, 4f);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-32f, 0f, -32f), new Vector3(64f, 10f, 64f), 65, Flat, rock);
            StartOn(scene, 0f, 0f, Flat);
            var e = ExportOk(scene);
            var made = e.Items.Material(Chunk(e, "Ground", 0, 0).Materials[0]);
            T.Equal("Rock", made.Id, "made from the layer, named after it");
            T.Near(new[] { 0.25f, 0.25f }, made.Tiling, 1e-5f, "its tile size of 4 m is tiling 0.25");
            var own = Mats.Save(Mats.Plain("Meadow", new Color(0.3f, 0.6f, 0.2f)), Assets);
            var tk = t.gameObject.AddComponent<TubeKitTerrain>();
            tk.groundMaterial = own;
            e = ExportOk(scene);
            T.Equal("Meadow", Chunk(e, "Ground", 0, 0).Materials[0], "the Ground Material is used");

            tk.groundMaterial = null;
            t.terrainData.terrainLayers = new TerrainLayer[0];
            var warn = Issues.Expect(Check(level), IssueLevel.Warning, "no layer, no material", "plain gray");
            Issues.ContextIs(warn, t.gameObject, "the warning");
        }

        /// <summary>a collider per surface: quads of the layer painted most there, and one collider when every layer hits the same</summary>
        [TkTest]
        static void SurfacesPerLayer()
        {
            var scene = Level("Surfaces", out var level);
            var grass = Layer(Assets, "Grass", Color.green, Color.green, 2f);
            var rock = Layer(Assets, "Rock", Color.gray, Color.gray, 2f);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-16f, 0f, -16f), new Vector3(32f, 10f, 32f), 65, Flat, grass, rock);
            Paint(t, 1, 0f, 16f, -16f, 16f);
            StartOn(scene, -8f, 0f, Flat);
            Issues.Expect(Check(level), IssueLevel.Info, "the painted layers note", "only the ground material is drawn");
            var tk = t.gameObject.AddComponent<TubeKitTerrain>();
            tk.surfaces = new[] { "Dirt_Solid", "MildSteel_10mm" };
            var e = ExportOk(scene);
            var c = Chunk(e, "Ground", 0, 0);
            T.Equal(0, c.Colliders.Count, "with two surfaces the drawn chunk has no collider of its own");
            int ci = e.Level.Nodes.IndexOf(c);
            var parts = e.Nodes(n => n.Parent == ci);
            T.Equal(2, parts.Count, "two collider nodes under the chunk: " + string.Join(", ", parts.Select(p => p.Name)));
            var dirt = parts.FirstOrDefault(p => p.Surface == "Dirt_Solid");
            var steel = parts.FirstOrDefault(p => p.Surface == "MildSteel_10mm");
            T.Need(dirt != null && steel != null, "one of each surface");
            var dm = e.Mesh(dirt.Colliders[0].Mesh);
            var sm = e.Mesh(steel.Colliders[0].Mesh);
            T.Equal(32 * 64 * 6, dm.triangles.Length, "the west half is Dirt_Solid");
            T.Equal(32 * 64 * 6, sm.triangles.Length, "the east half is MildSteel_10mm");
            T.True(sm.triangles.All(k => sm.vertices[k].x >= 15.99f), "the steel quads are all east of the middle");

            tk.surfaces = new[] { "Dirt_Solid", "Dirt_Solid" };
            e = ExportOk(scene);
            c = Chunk(e, "Ground", 0, 0);
            T.True(c.Colliders.Count == 1 && c.Surface == "Dirt_Solid", "one surface: one collider on the chunk itself");
        }

        /// <summary>above 1,500,000 triangles: an error naming the terrain and its count, whose fix adds TubeKit Terrain with Half</summary>
        [TkTest]
        static void OverBudgetHasAFix()
        {
            var scene = Level("Budget", out var level);
            var t = MakeTerrain(scene, Assets, "Big Ground", new Vector3(-256f, 0f, -256f), new Vector3(512f, 10f, 512f), 1025, Flat);
            StartOn(scene, 0f, 0f, Flat);
            var err = Issues.Expect(Check(level), IssueLevel.Error, "over budget", "Big Ground has 2,097,152 triangles at Mesh Detail Full");
            T.True(err != null && err.Message.Contains("Set Mesh Detail to Half or Quarter, or make the terrain smaller."), "it says what to do: " + (err != null ? err.Message : ""));
            Issues.ContextIs(err, t.gameObject, "the error");
            T.Need(err != null && err.Fix != null && err.FixLabel == "Set Mesh Detail to Half", "a fix: " + (err != null ? err.FixLabel : ""));
            err.Fix();
            var tk = t.GetComponent<TubeKitTerrain>();
            T.True(tk != null && tk.meshDetail == TerrainMeshDetail.Half, "the fix added TubeKit Terrain with Half");
            Issues.NoErrors(Check(level), "at Half, 524,288 triangles");
        }

        /// <summary>the checks: no Terrain Collider (a note with a fix), grass, more than 16 terrains, a disabled terrain</summary>
        [TkTest]
        static void ChecksSayWhatHappens()
        {
            var scene = Level("TerrainChecks", out var level);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-16f, 0f, -16f), new Vector3(32f, 10f, 32f), 33, Flat);
            StartOn(scene, 0f, 0f, Flat);
            Object.DestroyImmediate(t.GetComponent<TerrainCollider>());
            var issues = Check(level);
            var note = Issues.Expect(issues, IssueLevel.Info, "no collider", "has no Terrain Collider");
            Issues.Expect(issues, IssueLevel.Error, "no ground under the start", "Nothing below");
            T.Need(note != null && note.Fix != null && note.FixLabel == "Add a Terrain Collider", "a fix adds one");
            note.Fix();
            T.NotNull(t.GetComponent<TerrainCollider>(), "the fix added a Terrain Collider");
            Issues.NoErrors(Check(level), "with its collider");

            var grassTex = CheckerTexture(Assets, "Blade", Color.green, Color.green);
            t.terrainData.detailPrototypes = new[] { new DetailPrototype { prototypeTexture = grassTex, renderMode = DetailRenderMode.GrassBillboard } };
            Issues.Expect(Check(level), IssueLevel.Info, "grass", "grass and details are left out");

            for (int k = 0; k < 16; k++)
                MakeTerrain(scene, Assets, "Tile " + k, new Vector3(100f + 40f * k, 0f, 100f), new Vector3(32f, 10f, 32f), 33, Flat);
            Issues.Expect(Check(level), IssueLevel.Error, "17 terrains", "has 17 terrains");
        }

        /// <summary>under a turned and scaled parent the terrain still lies flat at its position, as Unity draws it</summary>
        [TkTest]
        static void TurnedParentStaysFlat()
        {
            var scene = Level("Turned", out var level);
            var parent = Add(scene, "World", new Vector3(5f, 0f, 0f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 2f);
            var t = MakeTerrain(scene, Assets, "Ground", new Vector3(-16f, 0f, -16f), new Vector3(32f, 10f, 32f), 33, Flat);
            t.transform.SetParent(parent.transform, false);
            t.transform.localPosition = new Vector3(-8f, 0f, -8f);
            T.True(Quaternion.Angle(t.transform.rotation, Quaternion.identity) > 29f && t.transform.lossyScale.x > 1.9f, "the terrain's GameObject is turned and scaled in the world");
            StartOn(scene, t.GetPosition().x + 16f, t.GetPosition().z + 16f, Flat);
            var e = ExportOk(scene);
            var c = Chunk(e, "Ground", 0, 0);
            // the chunk's world matrix: the terrain node's (its GameObject's) times the chunk's own
            var chunkLocal = Matrix4x4.TRS(new Vector3(c.Pos[0], c.Pos[1], c.Pos[2]), new Quaternion(c.Rot[0], c.Rot[1], c.Rot[2], c.Rot[3]), new Vector3(c.Scale[0], c.Scale[1], c.Scale[2]));
            var world = t.transform.localToWorldMatrix * chunkLocal;
            var corner = world.MultiplyPoint3x4(Vector3.zero);
            var far = world.MultiplyPoint3x4(new Vector3(32f, 0f, 32f));
            T.True((corner - t.GetPosition()).magnitude < 1e-3f, "the chunk's corner is the terrain's position: " + corner.ToString("F3"));
            T.True((far - (t.GetPosition() + new Vector3(32f, 0f, 32f))).magnitude < 1e-3f, "unturned and unscaled: " + far.ToString("F3"));
        }

        /// <summary>a Mesh Detail of Half next to Full: a warning that their edges do not line up</summary>
        [TkTest]
        static void NeighborsOfDifferentDetail()
        {
            var scene = Level("Mixed", out var level);
            var size = new Vector3(64f, 10f, 64f);
            MakeTerrain(scene, Assets, "West", new Vector3(-64f, 0f, -32f), size, 129, Flat);
            var east = MakeTerrain(scene, Assets, "East", new Vector3(0f, 0f, -32f), size, 129, Flat);
            StartOn(scene, -10f, 0f, Flat);
            LevelPass.SetDetail(east, TerrainMeshDetail.Half);
            Issues.Expect(Check(level), IssueLevel.Warning, "mixed detail", "do not line up along the edge");
        }
    }
}
