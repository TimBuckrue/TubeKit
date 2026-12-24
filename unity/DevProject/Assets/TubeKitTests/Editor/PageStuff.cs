// The decals and the campfire of TubeKit 4 Weenies' pages level-decals.md and level-particles.md, added to the docs
// level for DocShots (PageLevel.cs states decal, particles, and particles-lights). tests\docs\make_docs_stuff.py draws
// the same pictures and places the same things for the game's pictures. Developer only.
using System;
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class PageStuff
    {
        // the places make_docs_stuff.py writes too
        internal static readonly Vector3 ArrowAt = new Vector3(0f, 0.2f, 4f), SignAt = new Vector3(-3f, 2f, 11.4f), CampfireAt = new Vector3(-5f, 0f, 7f);

        /// <summary>a 256 x 256 yellow arrow with a black edge, pointing up, on transparent</summary>
        internal static Color32 Arrow(int x, int y)
        {
            bool outer = InArrow(x, y, 0), inner = InArrow(x, y, 7);
            if (inner) return new Color32(255, 200, 40, 255);
            if (outer) return new Color32(20, 20, 20, 255);
            return new Color32(0, 0, 0, 0);
        }

        static bool InArrow(int x, int y, int inset)
        {
            // the shaft
            if (x >= 100 + inset && x <= 156 - inset && y >= 20 + inset && y <= 150) return true;
            // the head: a triangle from (40, 150) and (216, 150) to (128, 236)
            if (y < 150 + inset || y > 236 - inset * 2) return false;
            float half = (236f - y) * (88f / 86f) - inset * 1.4f;
            return Math.Abs(x - 128) <= half;
        }

        /// <summary>a 256 x 128 caution sign: yellow and black stripes in a black edge, on transparent</summary>
        internal static Color32 Sign(int x, int y)
        {
            if (x < 6 || x > 249 || y < 6 || y > 121) return new Color32(0, 0, 0, 0);
            if (x < 16 || x > 239 || y < 16 || y > 111) return new Color32(20, 20, 20, 255);
            return ((x + y) / 24) % 2 == 0 ? new Color32(255, 200, 40, 255) : new Color32(20, 20, 20, 255);
        }

        /// <summary>a 64 x 64 soft white dot, its alpha falling off to the edge</summary>
        internal static Color32 Dot(int x, int y)
        {
            float c = 31.5f, d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / 32f;
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Pow(Mathf.Max(0f, 1f - d), 1.5f) * 255f));
        }

        static Texture2D Picture(string folder, string name, int w, int h, Func<int, int, Color32> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
            tex.SetPixels32(px);
            tex.Apply();
            string asset = folder + "/" + name + ".png";
            File.WriteAllBytes(Path.Combine(Ctx.ProjectFolder, asset), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(asset) is TextureImporter ti)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
        }

        static Material DecalMaterial(string folder, string name, Texture2D tex)
        {
            var shader = Shader.Find("Shader Graphs/Decal");
            if (shader == null) throw new InvalidOperationException("URP's Shader Graphs/Decal is not in the project");
            var m = new Material(shader) { name = name };
            m.SetTexture("Base_Map", tex);
            AssetDatabase.CreateAsset(m, folder + "/" + name + ".mat");
            return m;
        }

        static DecalProjector Projector(Scene scene, string name, Vector3 at, Quaternion rot, Vector3 size, Material m)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, rot);
            var p = go.AddComponent<DecalProjector>();
            p.material = m;
            p.size = size;
            p.pivot = Vector3.zero;
            return p;
        }

        /// <summary>the page's two decals: an arrow on the floor toward the walls, a caution sign on the concrete wall</summary>
        internal static void Decals(Scene scene, string folder)
        {
            var arrow = DecalMaterial(folder, "Arrow Decal", Picture(folder, "Arrow", 256, 256, Arrow));
            var sign = DecalMaterial(folder, "Caution Decal", Picture(folder, "Caution", 256, 128, Sign));
            Projector(scene, "Arrow Decal", ArrowAt, Quaternion.Euler(90f, 0f, 0f), new Vector3(1.6f, 1.6f, 0.6f), arrow);
            Projector(scene, "Caution Decal", SignAt, Quaternion.identity, new Vector3(2f, 1f, 0.8f), sign);
        }

        /// <summary>the page's campfire by the pillar, its flames on Particles/Unlit, additive; with lightsOn its Lights module on</summary>
        internal static void Campfire(Scene scene, string folder, bool lightsOn)
        {
            var shader = Shader.Find(MaterialBridge.UrpParticlesUnlit);
            if (shader == null) throw new InvalidOperationException("URP's Particles/Unlit is not in the project");
            var m = new Material(shader) { name = "Campfire" };
            m.SetTexture("_BaseMap", Picture(folder, "Flame", 64, 64, Dot));
            m.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f, 1f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            AssetDatabase.CreateAsset(m, folder + "/Campfire.mat");
            var go = new GameObject("Campfire");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(CampfireAt, Quaternion.Euler(-90f, 0f, 0f));
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.2f;
            main.startSpeed = 1.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.maxParticles = 150;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 35f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            if (lightsOn)
            {
                var lights = ps.lights;
                lights.enabled = true;
            }
        }

        const string PreviewOn = "TubeKitTests.DocShots.DecalPreview";

        /// <summary>Unity's own decal preview for a shot of the Scene view: the Decal renderer feature, in memory only, never saved</summary>
        internal static void DecalPreview()
        {
            var data = SurfaceDecals.DefaultRenderer();
            if (data == null || SurfaceDecals.HasDecalFeature(data)) return;
            var f = ScriptableObject.CreateInstance<DecalRendererFeature>();
            f.name = "Decal";
            f.hideFlags = HideFlags.DontSave;
            data.rendererFeatures.Add(f);
            data.SetDirty();
            SessionState.SetBool(PreviewOn, true);
        }

        /// <summary>takes the preview's feature away again, when DecalPreview added it</summary>
        internal static void EndDecalPreview()
        {
            if (!SessionState.GetBool(PreviewOn, false)) return;
            SessionState.SetBool(PreviewOn, false);
            var data = SurfaceDecals.DefaultRenderer();
            if (data == null) return;
            data.rendererFeatures.RemoveAll(x => x is DecalRendererFeature && x.hideFlags == HideFlags.DontSave);
            data.SetDirty();
        }
    }
}
