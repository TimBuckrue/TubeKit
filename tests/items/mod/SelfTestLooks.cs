// The self-test suite "items-looks" of TubeKit's Items module: the materials of item package format 9 as the game draws
// them. The package looks\ (written by tests\items\make_vectors.py) has one kinematic item of quads facing the camera:
// lit transparent glass over a green glow backdrop, a quad tinted red to blue by its vertex colors and the same quad with
// vertex colors off, an orange glow, a lit decal of draw order 3, and two particle materials. In the Indoor Range the suite
// pictures the item with a point light of its own off and on, and measures the pixels of each quad:
//   - the glass gets brighter with the light, and the green backdrop shows through it;
//   - the glow keeps its color with the light on or off;
//   - the tinted quad is red on its left and blue on its right, the untinted one is neither;
//   - each material has the shader, keywords, and queue of its kind;
//   - nothing is left after a scene change.
// Every number measured is in the log. The game's classes are named here only to find the player's head.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitItemsTest
{
    public partial class ItemsTestMod
    {
        const int ShotW = 800, ShotH = 600;

        partial void AddLooksSuite() => Mod.SelfTest.Suite("items-looks", LooksSuite, new SelfTestOptions { TimeLimitSeconds = 600f });

        IEnumerator LooksSuite(SelfTestRun run)
        {
            run.Stage("the looks package", 30f);
            var ids = LooksPackage.Items.Select(i => i.Id).ToArray();
            run.Check("the package was read: format 9, one item, nothing skipped",
                      LooksPackage.Status.IsAvailable && LooksPackage.FormatVersion == 9 && ids.SequenceEqual(new[] { "TestLooks" }) && LooksPackage.Skipped.Count == 0,
                      $"{LooksPackage.Status}; format {LooksPackage.FormatVersion}; items {string.Join(", ", ids)}; skipped {LooksPackage.Skipped.Count}");
            var looks = LooksPackage.Item("TestLooks");
            if (looks == null) yield break;

            run.Stage("loading the Indoor Range", 360f);
            var indoor = ContentLoadManager.GetAssetsOfType<SceneDef>().FirstOrDefault(d => d != null && d.Guid == IndoorRangeGuid);
            run.Check("the game's Indoor Range found", indoor != null);
            if (indoor == null) yield break;
            yield return run.LoadLevel(indoor.RefId.RefId, 300f);
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            Vector3 fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            Vector3 eye = (head != null ? head.position : Vector3.up * 1.6f) + fwd * 0.2f;
            // in the desktop test the head may stand low: the item at chest height, clear of the floor
            eye.y = Mathf.Max(eye.y, 1.3f);
            Vector3 at = eye + fwd * 1.0f;

            run.Stage("the item", 60f);
            var spec = looks.Spec();
            run.Check("the item's spec, made from its files", spec != null && spec.Nodes.Count == 10, spec == null ? "null (see the log)" : spec.Nodes.Count + " nodes");
            if (spec == null) yield break;
            // the item's -z faces the camera: its +z points away along the view
            var item = Mod.Items.Build(spec, at, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.5f);
            run.Check("built", item != null && item.Root != null, item == null ? "null" : item.Root.name);
            if (item == null) yield break;

            Material MatOf(string node)
            {
                var t = item.Node(node);
                var r = t != null ? t.GetComponent<MeshRenderer>() : null;
                return r != null ? r.sharedMaterial : null;
            }
            string Describe(Material m) => m == null ? "no material" : $"{m.shader?.name}; queue {m.renderQueue}; keywords {string.Join(" ", m.shaderKeywords.OrderBy(k => k, StringComparer.Ordinal))}";
            bool Has(Material m, params string[] kw) => m != null && kw.All(m.IsKeywordEnabled);
            var glass = MatOf("Glass");
            var glow = MatOf("Glow");
            var tinted = MatOf("Tinted");
            var untinted = MatOf("Untinted");
            var sticker = MatOf("Sticker");
            var chip = MatOf("Chip");
            var spark = MatOf("Spark");
            run.Check("the glass is lit transparent on the game's standard shader: its premultiplied see-through keywords, queue 3000, no depth write",
                      glass != null && glass.shader.name == "Shader Graphs/Footlong Standard" && glass.renderQueue == 3000 &&
                      Has(glass, "_ALPHAPREMULTIPLY_ON", "_SURFACE_TYPE_TRANSPARENT", "_NORMALMAP") && glass.GetFloat("_ZWrite") == 0f && glass.GetFloat("_SrcBlend") == 1f,
                      Describe(glass));
            run.Check("the glow is on the game's particle shader, queue 3000", glow != null && glow.shader.name.StartsWith("Universal Render Pipeline/Particles/Unlit", StringComparison.Ordinal) && glow.renderQueue == 3000,
                      Describe(glow));
            // the game's mesh is not readable (its data is on the GPU only): its vertex layout says whether it has colors
            var tintedMesh = item.Node("Tinted").GetComponent<MeshFilter>().sharedMesh;
            bool hasColors = tintedMesh != null && tintedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color);
            run.Check("the tinted quad's material takes the vertex colors whole, the untinted one not at all, and its mesh has a color per vertex",
                      tinted != null && untinted != null && tinted.GetFloat("_VertexColorStrength") == 1f && untinted.GetFloat("_VertexColorStrength") == 0f && hasColors,
                      $"tinted {tinted?.GetFloat("_VertexColorStrength")}, untinted {untinted?.GetFloat("_VertexColorStrength")}, color attribute {hasColors}, {tintedMesh?.vertexCount} vertices, readable {tintedMesh?.isReadable}");
            run.Check("the decal draws in queue 2460 + its order 3, blended by its alpha alone (no premultiply), so a clear texel adds nothing",
                      sticker != null && sticker.renderQueue == 2463 && Has(sticker, "_BASEALPHAMODE_ALPHAROUGH", "_SURFACE_TYPE_TRANSPARENT") && !sticker.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON")
                      && sticker.GetFloat("_SrcBlend") == 5f, Describe(sticker));
            var orm = sticker != null && sticker.HasProperty("_OccRoughMetal") ? sticker.GetVector("_OccRoughMetal") : Vector4.zero;
            run.Check("the decal's roughness and metal are its own (0.9 and 0), as the decal set reads no packed map",
                      Mathf.Abs(orm.x - 1f) < 0.01f && Mathf.Abs(orm.y - 0.9f) < 0.01f && orm.z < 0.01f, "_OccRoughMetal " + orm);
            run.Check("the particle materials: opaque and cut out in queue 2450; additive with emission, flip-book blending, and camera fading in queue 3000",
                      chip != null && spark != null && chip.renderQueue == 2450 && Has(chip, "_ALPHATEST_ON") && !chip.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && chip.GetFloat("_ZWrite") == 1f &&
                      spark.renderQueue == 3000 && Has(spark, "_SURFACE_TYPE_TRANSPARENT", "_EMISSION", "_FLIPBOOKBLENDING_ON", "_FADING_ON") && spark.GetFloat("_DstBlend") == 1f,
                      "chip: " + Describe(chip) + " | spark: " + Describe(spark));

            run.Stage("pictures with the light off and on", 120f);
            var lightGo = new GameObject("TubeKit looks test light");
            lightGo.transform.position = at - fwd * 0.35f + Vector3.up * 0.1f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.white;
            // the gray reference read 94 of 255 with this light off and clipped at 255 with it at 2: at 0.3 it reads about 135 to
            // 165, every color stays below clipping, and the glass still brightens by far more than 12
            light.intensity = 0.3f;
            light.range = 2f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            yield return run.WaitGame(0.2f);
            yield return run.Picture("light_off", eye, at, 40f);
            Color32[] off = null;
            Camera cam = null;
            yield return Shoot(eye, at, (px, c) => { off = px; cam = c; });
            light.enabled = true;
            yield return run.WaitGame(0.2f);
            yield return run.Picture("light_on", eye, at, 40f);
            Color32[] on = null;
            Camera camOn = null;
            yield return Shoot(eye, at, (px, c) => { on = px; camOn = c; });
            run.Check("two pictures read", off != null && on != null);
            // every quad must be in the view before a pixel of it means anything
            var planes = cam != null ? GeometryUtility.CalculateFrustumPlanes(cam) : null;
            var quads = new[] { "Backdrop", "Glass", "Tinted", "Untinted", "TintedFull", "Glow" };
            var outside = quads.Where(q => { var r = item.Node(q)?.GetComponent<MeshRenderer>(); return planes == null || r == null || !r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds); }).ToList();
            bool inView = outside.Count == 0;
            run.Check("each measured quad is drawn and in the picture's view", inView,
                      inView ? "all " + quads.Length + " in view" : "not in view or not drawn: " + string.Join(", ", outside) + $"; the item at {item.Root.transform.position}, the camera at {eye}");
            if (off != null && on != null && inView)
            {
                var t = item.Root.transform;
                Vector3 W(float x, float y, float z = 0f) => t.TransformPoint(new Vector3(x, y, z));
                // the pixels around a point of the item, in each picture
                Color Mean(Color32[] px, Vector3 world) => Area(px, cam, world, 6);
                var glassOff = Mean(off, W(-0.3f, 0f)); var glassOn = Mean(on, W(-0.3f, 0f));
                var backOff = Mean(off, W(-0.3f, 0.13f, 0.05f)); var backOn = Mean(on, W(-0.3f, 0.13f, 0.05f));
                var glowOff = Mean(off, W(0.3f, 0f)); var glowOn = Mean(on, W(0.3f, 0f));
                // item +x is the camera's right: the tint is red where x is below 0 (the left) and blue above (the right)
                var tintL = Mean(on, W(-0.05f, 0f)); var tintR = Mean(on, W(0.05f, 0f));
                var plainL = Mean(on, W(-0.05f, -0.22f)); var plainR = Mean(on, W(0.05f, -0.22f));
                var fullL = Mean(on, W(-0.05f, 0.22f)); var fullR = Mean(on, W(0.05f, 0.22f));
                run.Log($"tinted with tangents and second UVs: left {C(fullL)}, right {C(fullR)}");
                run.Log($"glass off {C(glassOff)}, on {C(glassOn)}; backdrop alone off {C(backOff)}, on {C(backOn)}");
                run.Log($"glow off {C(glowOff)}, on {C(glowOn)}");
                run.Log($"tinted left {C(tintL)}, right {C(tintR)}; untinted left {C(plainL)}, right {C(plainR)}");
                float L(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                run.Check("lit transparent responds to light: the glass is brighter with the light on",
                          L(glassOn) - L(glassOff) > 12f, $"brightness {L(glassOff):F1} off, {L(glassOn):F1} on, of 255");
                run.Check("lit transparent lets the view through: the green backdrop shows in the glass, which adds its own white",
                          glassOff.g > glassOff.r + 10f && glassOff.g > glassOff.b + 10f && glassOn.r > backOn.r + 10f,
                          $"glass {C(glassOff)} off, {C(glassOn)} on; backdrop alone {C(backOn)}");
                run.Check("the glow does not respond to light: the same color with the light off and on",
                          Mathf.Abs(glowOn.r - glowOff.r) <= 4f && Mathf.Abs(glowOn.g - glowOff.g) <= 4f && Mathf.Abs(glowOn.b - glowOff.b) <= 4f,
                          $"off {C(glowOff)}, on {C(glowOn)}");
                run.Check("the glow has its color: orange, (255, 188, 0) in sRGB within 40",
                          Mathf.Abs(glowOn.r - 255f) <= 40f && Mathf.Abs(glowOn.g - 188f) <= 40f && glowOn.b <= 40f, C(glowOn));
                // the gray quad is the white reference: a scene that clips it makes every color check meaningless
                float Peak(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                var plainOff = Mean(off, W(0f, -0.22f));
                run.Check("the scene is not overexposed: the gray reference quad reads below 240 with the light off and on, and above 40",
                          Peak(plainL) < 240f && Peak(plainR) < 240f && Peak(plainOff) < 240f && L(plainL) > 40f,
                          $"on {C(plainL)} and {C(plainR)}, off {C(plainOff)}");
                bool RedBlue(Color l, Color r) => l.r > 2f * l.b + 10f && l.r > 2f * l.g + 10f && r.b > 2f * r.r + 10f && r.b > 2f * r.g + 5f;
                run.Check("vertex colors tint the quad of normals, UVs, and colors only: red on the left, blue on the right", RedBlue(tintL, tintR),
                          $"left {C(tintL)}, right {C(tintR)}");
                run.Check("vertex colors tint the quad with tangents and second UVs too: red on the left, blue on the right", RedBlue(fullL, fullR),
                          $"left {C(fullL)}, right {C(fullR)}");
                run.Check("with vertex colors off the same mesh is untinted: its two sides alike and gray",
                          Mathf.Abs(plainL.r - plainR.r) < 12f && Mathf.Abs(plainL.b - plainR.b) < 12f && Mathf.Abs(plainL.r - plainL.b) < 20f,
                          $"left {C(plainL)}, right {C(plainR)}");
            }
            if (cam != null) Destroy(cam.gameObject);
            if (camOn != null) Destroy(camOn.gameObject);
            Destroy(lightGo);

            run.Stage("leaving the level", 180f);
            var root = item.Root;
            yield return run.ReturnToHub(120f);
            yield return null;
            run.Check("after the scene change: the item and the test light are gone", root == null && lightGo == null && Mod.Items.Live.Count == 0,
                      $"item {(root == null ? "gone" : "left")}, light {(lightGo == null ? "gone" : "left")}, {Mod.Items.Live.Count} live");
        }

        static string C(Color c) => $"({c.r:F0}, {c.g:F0}, {c.b:F0})";

        /// <summary>
        /// renders the view from eye toward at into an sRGB picture of ShotW x ShotH with the head camera's layers, and gives
        /// its pixels and the camera (kept for the projection; the caller destroys it)
        /// </summary>
        static IEnumerator Shoot(Vector3 eye, Vector3 at, Action<Color32[], Camera> done)
        {
            var go = new GameObject("TubeKit looks test camera");
            var cam = go.AddComponent<Camera>();
            var main = Camera.main;
            cam.cullingMask = main != null ? main.cullingMask : ~0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            cam.fieldOfView = 40f;
            cam.aspect = ShotW / (float)ShotH;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            var rt = new RenderTexture(ShotW, ShotH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "TubeKit looks test" };
            rt.Create();
            cam.targetTexture = rt;
            go.transform.position = eye;
            go.transform.LookAt(at, Vector3.up);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            var prev = RenderTexture.active;
            var tex = new Texture2D(ShotW, ShotH, TextureFormat.RGBA32, false);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, ShotW, ShotH), 0, 0, false);
            tex.Apply(false);
            RenderTexture.active = prev;
            var px = tex.GetPixels32();
            cam.targetTexture = null;
            cam.enabled = false;
            rt.Release();
            Destroy(rt);
            Destroy(tex);
            done(px, cam);
        }

        /// <summary>the mean color, 0 to 255, of the square of 2r + 1 pixels around a world point's place in the picture</summary>
        static Color Area(Color32[] px, Camera cam, Vector3 world, int r)
        {
            // the camera kept its aspect: the viewport point is the place in the picture, row 0 at the bottom as ReadPixels gives it
            var vp = cam.WorldToViewportPoint(world);
            int cx = Mathf.RoundToInt(vp.x * ShotW), cy = Mathf.RoundToInt(vp.y * ShotH);
            double sr = 0, sg = 0, sb = 0;
            int n = 0;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= ShotW || y >= ShotH) continue;
                    var c = px[y * ShotW + x];
                    sr += c.r; sg += c.g; sb += c.b; n++;
                }
            return n == 0 ? new Color(-1, -1, -1) : new Color((float)(sr / n), (float)(sg / n), (float)(sb / n));
        }
    }
}
