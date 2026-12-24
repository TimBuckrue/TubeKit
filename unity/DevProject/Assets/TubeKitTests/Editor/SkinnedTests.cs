// Skinned meshes in a level: each Skinned Mesh Renderer is baked at its scene pose into a plain mesh node. The tests
// fabricate the probe's two-bone strip, bend it, export the level, unpack the exported mesh from meshes.bin, and compare
// its vertices with the positions worked out by hand (LevelFixtures.ByHand), with the renderer scaled, mirrored, under a
// turned parent, and with its bones beside it. Then normals and tangents, blend shapes, submeshes and materials,
// bounds, a Mesh Collider beside it, and the checks. Run them alone with -tkOnly Skinned.
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TubeKit.Unity.DevTests.LevelFixtures;

namespace TubeKit.Unity.DevTests
{
    internal static class SkinnedTests
    {
        static Scene Level(string name, out TubeKitLevel level) => Starter(Ctx.AssetDir + "/" + name + ".unity", name, out level);

        static Material Orange() => Mats.Plain("Orange", new Color(1f, 0.42f, 0.05f));

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        /// <summary>exports, checks that it went through, and returns the strip's node and its unpacked mesh</summary>
        static Mesh ExportStrip(Scene scene, string nodeName, out LvlNode node, out Exported e)
        {
            e = Export(scene, Ctx.Disk("pkg"));
            Issues.NoErrors(e.Result.Issues, "the export");
            T.Need(e.Level != null, "the level was written and read back: " + Issues.Text(e.Result.Issues));
            node = e.Node(nodeName);
            T.Need(node != null, "the level has the node " + nodeName);
            T.Need(node.Mesh.HasValue, "the node has a mesh (not a primitive, not nothing)");
            var mesh = e.Mesh(node.Mesh);
            T.Need(mesh != null, "its mesh unpacks from meshes.bin");
            return mesh;
        }

        static void SamePositions(Vector3[] want, Mesh got, float tol, string what)
        {
            var v = got.vertices;
            T.Need(v.Length == want.Length, what + ": as many vertices as the strip (" + want.Length + "), got " + v.Length);
            float worst = 0f;
            int at = 0;
            for (int i = 0; i < v.Length; i++)
            {
                float d = (v[i] - want[i]).magnitude;
                if (d > worst) { worst = d; at = i; }
            }
            T.True(worst <= tol, what + ": every vertex where the hand-made skinning puts it, worst " + worst.ToString("F5") + " m at vertex " + at
                                 + " (" + v[at].ToString("F4") + ", by hand " + want[at].ToString("F4") + ")");
        }

        static void SameTransform(LvlNode n, Transform t, string what)
        {
            T.Near(Exp.V(t.localPosition), n.Pos, 1e-5f, what + ": the node's position is the renderer's own");
            Exp.NearRot(Exp.Q(t.localRotation), n.Rot, 1e-5f, what + ": the node's rotation is the renderer's own");
            T.Near(Exp.V(t.localScale), n.Scale, 1e-5f, what + ": the node's scale is the renderer's own");
        }

        /// <summary>the probe's strip, scaled 2 and turned, bent 70 degrees up at its middle: the baked mesh is the pose, in the renderer's own space</summary>
        [TkTest]
        static void BentStripBakesAtItsPose()
        {
            var scene = Level("Bent", out var level);
            var go = Add(scene, "Strip", new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 2f);
            var smr = Strip(go, null, new[] { Orange() });
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, 70f);
            var want = ByHand(smr);
            // the probe's number, bent 70 degrees: the last vertex at about (0.596, 0.497) in the renderer's space
            T.Near(0.596f, want[want.Length - 1].x, 0.002f, "the hand-made skinning agrees with the probe's BakeMesh (x)");
            T.Near(0.497f, want[want.Length - 1].y, 0.002f, "the hand-made skinning agrees with the probe's BakeMesh (y)");
            var mesh = ExportStrip(scene, "Strip", out var node, out var e);
            SamePositions(want, mesh, 1e-4f, "scale 2, turned 30 degrees");
            SameTransform(node, go.transform, "scale 2");
            T.Equal(0, e.Nodes(n => n.Name == "bone0" || n.Name == "bone1").Count, "the bones, which hold nothing, are not nodes");
            T.Equal(1, node.Materials.Count, "one material");
            // the bones are under the renderer: the bent tip stands up, not along the strip
            T.True(mesh.vertices.Max(p => p.y) > 0.45f, "the bent half reaches up (highest vertex " + mesh.vertices.Max(p => p.y).ToString("F3") + ")");
            // by hand: the lower corner of the tip, (1, -0.08) turned 70 degrees about bone1 at (0.5, 0), is at
            // x 0.5 + 0.5 cos 70 + 0.08 sin 70 = 0.746, the farthest any vertex reaches (straight it was 1)
            T.Near(0.5f + 0.5f * Mathf.Cos(70f * Mathf.Deg2Rad) + StripHalfWidth * Mathf.Sin(70f * Mathf.Deg2Rad), mesh.vertices.Max(p => p.x), 1e-3f, "and no longer out to x 1: the farthest vertex is the tip's lower corner");
        }

        /// <summary>a mirrored and unevenly scaled renderer under a turned, scaled parent: still the pose, in its own space</summary>
        [TkTest]
        static void NegativeAndUnevenScale()
        {
            var scene = Level("Mirrored", out var level);
            var parent = Add(scene, "Parent", new Vector3(-2f, 1f, 4f), Quaternion.Euler(10f, -40f, 5f), Vector3.one * 0.5f);
            var go = new GameObject("Strip");
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = new Vector3(0.3f, 0.2f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            go.transform.localScale = new Vector3(-1f, 1.5f, 1f);
            var smr = Strip(go, null, new[] { Orange() });
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, 50f);
            var want = ByHand(smr);
            var mesh = ExportStrip(scene, "Strip", out var node, out _);
            SamePositions(want, mesh, 1e-4f, "scale (-1, 1.5, 1) under a parent of scale 0.5");
            SameTransform(node, go.transform, "mirrored");
            var n = mesh.normals;
            var t = mesh.tangents;
            T.True(n.All(x => Mathf.Abs(x.magnitude - 1f) < 0.02f), "mirrored: every normal is unit length");
            T.True(t.All(x => Mathf.Abs(new Vector3(x.x, x.y, x.z).magnitude - 1f) < 0.02f), "mirrored: every tangent is unit length");
            T.Note("mirrored: the tangents' sign after the bake is " + t[0].w + ", the strip's own " + smr.sharedMesh.tangents[0].w);
        }

        /// <summary>the bones beside the renderer, as an imported model has them (Body and Armature), the root bone in the armature</summary>
        [TkTest]
        static void BonesBesideTheRenderer()
        {
            var scene = Level("Rig", out var level);
            var model = Add(scene, "Model", new Vector3(0f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
            var armature = new GameObject("Armature");
            armature.transform.SetParent(model.transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(model.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            var smr = Strip(body, armature.transform, new[] { Orange() });
            T.True(smr.rootBone.parent == armature.transform, "the root bone is in the armature, not under the renderer");
            // the armature moves after the bind: the skin follows its bones, not the renderer
            armature.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, -60f);
            var want = ByHand(smr);
            var mesh = ExportStrip(scene, "Body", out var node, out _);
            SamePositions(want, mesh, 1e-4f, "bones beside the renderer");
            SameTransform(node, body.transform, "the renderer's node");
            T.Near(0.25f - StripHalfWidth, want[0].y, 1e-4f, "by hand, the strip's first vertex rose 0.25 with the armature");
        }

        /// <summary>bent about y, so the normals turn: they and the tangents follow the bones, unit length</summary>
        [TkTest]
        static void NormalsAndTangentsFollowThePose()
        {
            var scene = Level("Normals", out var level);
            var go = Add(scene, "Strip", new Vector3(0f, 1.5f, 3f), null, Vector3.one * 2f);
            var smr = Strip(go, null, new[] { Orange() });
            Bone1(smr).localRotation = Quaternion.Euler(0f, 60f, 0f);
            var want = ByHand(smr, normals: true);
            var mesh = ExportStrip(scene, "Strip", out _, out _);
            var n = mesh.normals;
            T.Need(n != null && n.Length == want.Length, "the mesh has a normal for each vertex");
            float worst = 0f;
            for (int i = 0; i < n.Length; i++) worst = Mathf.Max(worst, Vector3.Angle(n[i], want[i]));
            // normals are stored in 8 bits a component: about 1 degree
            T.True(worst < 2.5f, "each normal points where the hand-made skinning turns it, worst " + worst.ToString("F2") + " degrees");
            int tip = n.Length - 1;
            T.True(Vector3.Angle(n[tip], Quaternion.Euler(0f, 60f, 0f) * Vector3.back) < 2.5f, "the tip's normal is turned 60 degrees with its bone: " + n[tip].ToString("F3"));
            var t = mesh.tangents;
            T.Need(t != null && t.Length == n.Length, "the mesh has a tangent for each vertex");
            float tipTangent = Vector3.Angle(new Vector3(t[tip].x, t[tip].y, t[tip].z), Quaternion.Euler(0f, 60f, 0f) * Vector3.right);
            T.True(tipTangent < 3f || Mathf.Abs(tipTangent - 180f) < 3f, "the tip's tangent runs along the turned strip, " + tipTangent.ToString("F1") + " degrees off");
            int worstAt = 0;
            float worstOff = -1f;
            for (int i = 0; i < t.Length; i++)
            {
                float off = Mathf.Max(Mathf.Abs(new Vector3(t[i].x, t[i].y, t[i].z).magnitude - 1f), Mathf.Abs(Mathf.Abs(t[i].w) - 1f));
                if (off > worstOff) { worstOff = off; worstAt = i; }
            }
            var wt = t[worstAt];
            T.True(worstOff < 0.02f, "every tangent is unit length with its sign: the worst, vertex " + worstAt + ", is " + wt.ToString("F3")
                                     + ", length " + new Vector3(wt.x, wt.y, wt.z).magnitude.ToString("F3") + ", w " + wt.w.ToString("F2"));
            T.True(t.All(x => x.w == t[0].w), "every tangent keeps the strip's sign (w " + t[0].w + ")");
        }

        /// <summary>a blend shape at 50: baked half way, and the note says the blend shapes are as set</summary>
        [TkTest]
        static void BlendShapesAtTheirWeights()
        {
            var scene = Level("Blend", out var level);
            var go = Add(scene, "Strip", new Vector3(0f, 1.5f, 3f));
            var smr = Strip(go, null, new[] { Orange() }, blendShape: true);
            smr.SetBlendShapeWeight(0, 50f);
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, 30f);
            var want = ByHand(smr);
            T.Near(StripHalfWidth * -1f + 0.05f, want[0].y, 1e-5f, "by hand, the first vertex is lifted 0.05");
            var note = Issues.Expect(Check(level), IssueLevel.Info, "the skinned note", "drawn in the pose");
            T.True(note != null && note.Message.Contains("blend shapes"), "the note names the blend shapes: " + (note != null ? note.Message : ""));
            var mesh = ExportStrip(scene, "Strip", out _, out _);
            SamePositions(want, mesh, 1e-4f, "blend shape at 50");
        }

        /// <summary>two submeshes with two materials export as such. One material for two submeshes is an error that says so</summary>
        [TkTest]
        static void SubmeshesAndMaterials()
        {
            var scene = Level("Submeshes", out var level);
            var go = Add(scene, "Strip", new Vector3(0f, 1.5f, 3f));
            var blue = Mats.Plain("Blue", new Color(0.1f, 0.3f, 0.9f));
            var smr = Strip(go, null, new[] { Orange(), blue }, twoSubmeshes: true);
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, 45f);
            var mesh = ExportStrip(scene, "Strip", out var node, out var e);
            T.Equal(2, node.Materials.Count, "two materials on the node");
            T.Equal(2, e.Items.Mesh(node.Mesh.Value).Sub.Count, "two submeshes in the package's mesh");
            T.Equal(2, mesh.subMeshCount, "two submeshes unpacked");
            T.True(node.Materials[0] != node.Materials[1], "each submesh its own material: " + string.Join(", ", node.Materials));

            smr.sharedMaterials = new[] { Orange() };
            var err = Issues.Expect(Check(level), IssueLevel.Error, "one material for two submeshes", "1 material for 2 submeshes");
            Issues.ContextIs(err, go, "the error");
            T.True(err != null && err.Message.Contains("Skinned Mesh Renderer"), "it names the Skinned Mesh Renderer: " + (err != null ? err.Message : ""));
        }

        /// <summary>the package mesh's bounds are the pose's, not the strip lying straight</summary>
        [TkTest]
        static void BoundsAreThePose()
        {
            var scene = Level("Bounds", out var level);
            var go = Add(scene, "Strip", new Vector3(0f, 1.5f, 3f));
            var smr = Strip(go, null, new[] { Orange() });
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, 90f);
            var want = ByHand(smr);
            ExportStrip(scene, "Strip", out var node, out var e);
            var b = e.Items.Mesh(node.Mesh.Value).Bounds;
            T.Need(b != null && b.Length == 6, "the mesh has bounds");
            var min = new Vector3(want.Min(p => p.x), want.Min(p => p.y), want.Min(p => p.z));
            var max = new Vector3(want.Max(p => p.x), want.Max(p => p.y), want.Max(p => p.z));
            T.Near(new[] { min.x, min.y, min.z, max.x, max.y, max.z }, b, 1e-3f, "the bounds hold the bent pose (up to y " + max.y.ToString("F3") + ") and no more");
        }

        /// <summary>a Mesh Collider of the skinned mesh beside it takes the pose. One elsewhere keeps the mesh as modeled</summary>
        [TkTest]
        static void ColliderBesideItTakesThePose()
        {
            var scene = Level("Collider", out var level);
            var go = Add(scene, "Strip", new Vector3(0f, 1.5f, 3f));
            var smr = Strip(go, null, new[] { Orange() });
            Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, 70f);
            go.AddComponent<MeshCollider>().sharedMesh = smr.sharedMesh;
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.1f, 0.1f, 0.1f);
            var other = Add(scene, "Rest Pose Collider", new Vector3(3f, 1.5f, 3f));
            other.AddComponent<MeshCollider>().sharedMesh = smr.sharedMesh;
            var mesh = ExportStrip(scene, "Strip", out var node, out var e);
            var mc = node.Colliders.FirstOrDefault(c => c.Shape == "mesh");
            T.Need(mc != null, "the strip's node has its mesh collider: " + string.Join(", ", node.Colliders.Select(c => c.Shape)));
            T.Equal(node.Mesh, mc.Mesh, "the mesh collider uses the baked pose, the same mesh as drawn");
            T.True(node.Colliders.Any(c => c.Shape == "box"), "the box collider is there too");
            var rest = e.Node("Rest Pose Collider");
            T.Need(rest != null && rest.Colliders.Count == 1, "the other collider's node");
            T.True(rest.Colliders[0].Mesh != node.Mesh, "a Mesh Collider elsewhere keeps the mesh as modeled");
            var restMesh = e.Mesh(rest.Colliders[0].Mesh);
            T.True(restMesh != null && restMesh.vertices.Max(p => p.x) > 0.99f, "and it lies straight");
        }

        /// <summary>
        /// The checks: the note in place of the old error, nothing "a level cannot have", a disabled renderer left out
        /// with a note, no mesh an error, a missing bone an error, each on the renderer
        /// </summary>
        [TkTest]
        static void ChecksSayWhatHappens()
        {
            var scene = Level("Checks", out var level);
            var go = Add(scene, "Statue", new Vector3(0f, 1.5f, 3f));
            var smr = Strip(go, null, new[] { Orange() });
            var issues = Check(level);
            Issues.NoErrors(issues, "a skinned mesh");
            T.Empty(issues.Where(i => i.Message.Contains("cannot have")).Select(i => i.Message), "no message says a level cannot have it");
            var note = Issues.Expect(issues, IssueLevel.Info, "the note", "Statue is a skinned mesh");
            Issues.ContextIs(note, go, "the note");
            T.True(note != null && note.Message.Contains("It does not move."), "the note says it does not move: " + (note != null ? note.Message : ""));
            T.False(note != null && note.Message.Contains("blend shapes"), "no word of blend shapes when it has none set");

            smr.enabled = false;
            Issues.Expect(Check(level), IssueLevel.Info, "a disabled renderer", "disabled Skinned Mesh Renderer");
            smr.enabled = true;

            var bones = smr.bones;
            smr.bones = new[] { bones[0], null };
            var missing = Issues.Expect(Check(level), IssueLevel.Error, "a missing bone", "missing 1 bone");
            Issues.ContextIs(missing, go, "the missing bone");
            smr.bones = bones;

            var keep = smr.sharedMesh;
            smr.sharedMesh = null;
            var none = Issues.Expect(Check(level), IssueLevel.Error, "no mesh", "Skinned Mesh Renderer but no mesh");
            Issues.ContextIs(none, go, "no mesh");
            smr.sharedMesh = keep;
            Issues.NoErrors(Check(level), "put back");
        }

        /// <summary>BakesPose is the one place that decides: every Skinned Mesh Renderer is baked today</summary>
        [TkTest]
        static void EverySkinnedMeshIsBakedToday()
        {
            var scene = Level("Decision", out var level);
            var go = Add(scene, "Strip", new Vector3(0f, 1.5f, 3f));
            var smr = Strip(go, null, new[] { Orange() });
            T.True(LevelPass.BakesPose(smr), "BakesPose says bake");
        }
    }
}
