// The VendO picture of an item, drawn in the editor the way TubeKit draws it in the game (src\Vendo\Backend\VendoIcons.cs):
// the item alone in a preview scene, lit by the same studio (a key and a fill directional light, a soft ambient, a gray
// reflection), an orthographic camera at the 3:1 shown aspect into 1024 x 512 drawn at twice the size and averaged
// down, framed by VendoMath (first fit, outline, refit), and put on the VendO's ground by VendoMath.Compose.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using VendoMath = TubeKit.Backend.VendoMath;

namespace TubeKit.Unity.Editor
{
    internal enum PictureView
    {
        /// <summary>From the item's left (-X), level. The default for an attachment. Yaw 90, pitch 0.</summary>
        Side = 0,
        /// <summary>From the front left and a little above. The default for a prop. Yaw 145, pitch 12.</summary>
        ThreeQuarter = 1,
        /// <summary>The yaw and pitch given.</summary>
        Free = 2,
    }

    internal static class PictureCamera
    {
        // the game side's values (VendoIcons and DrawnIconOptions)
        const int Supersample = 2;
        const float KeyIntensity = 1.15f, FillIntensity = 0.45f;
        static readonly Color KeyColor = new Color(1f, 0.97f, 0.92f), FillColor = new Color(0.85f, 0.9f, 1f);
        static readonly Vector3 KeyFrom = new Vector3(-0.35f, 0.85f, -0.4f);
        const float Fill = 0.83f, FillWidth = 0.92f;
        const bool StudioReflection = true;

        internal static PictureView DefaultView(TubeKitItem item)
        {
            return item != null && item.kind == ItemKind.Attachment ? PictureView.Side : PictureView.ThreeQuarter;
        }

        internal static void Angles(PictureView view, float freeYaw, float freePitch, out float yaw, out float pitch)
        {
            switch (view)
            {
                case PictureView.Side: yaw = 90f; pitch = 0f; break;
                case PictureView.Free: yaw = freeYaw; pitch = freePitch; break;
                default: yaw = 145f; pitch = 12f; break;
            }
        }

        /// <summary>
        /// PNG bytes of 1024 x 512 in the VendO's form, or null with why. The item is drawn from a copy in a preview scene
        /// of its own, so no open scene changes. Toggles show their starting state. The item's own lights are off, as on
        /// the game's picture model.
        /// </summary>
        internal static byte[] Capture(GameObject itemRoot, PictureView view, float yaw, float pitch, out string why)
        {
            var rgba = CapturePixels(itemRoot, view, yaw, pitch, out why);
            if (rgba == null) return null;
            var tex = new Texture2D(VendoMath.IconW, VendoMath.IconH, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(ToColors(rgba));
                tex.Apply(false);
                return tex.EncodeToPNG();
            }
            finally { Object.DestroyImmediate(tex); }
        }

        /// <summary>The composed picture as RGBA bytes, rows from the bottom up, or null with why.</summary>
        internal static byte[] CapturePixels(GameObject itemRoot, PictureView view, float yawFree, float pitchFree, out string why)
        {
            why = null;
            if (itemRoot == null) { why = "No item is chosen."; return null; }
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { why = "Unity runs without graphics, so it cannot draw."; return null; }
            if (GraphicsSettings.defaultRenderPipeline == null) { why = "The project has no render pipeline. Run TubeKit > Set Up Project."; return null; }

            Scene scene = default;
            RenderTexture rt = null;
            Cubemap studio = null;
            bool overridden = false;
            try
            {
                scene = EditorSceneManager.NewPreviewScene();
                var holder = new GameObject("TubeKit picture") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(holder, scene);
                var model = Object.Instantiate(itemRoot, holder.transform, false);
                model.hideFlags = HideFlags.HideAndDontSave;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                model.SetActive(true);
                if (!Prepare(model, out var bounds)) { why = "The item draws nothing. Give it a mesh."; return null; }

                var camGo = new GameObject("TubeKit picture camera") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var keyDir = KeyFrom.normalized;
                var fillDir = new Vector3(-keyDir.x, Mathf.Max(0.15f, keyDir.y * 0.35f), -keyDir.z).normalized;
                studio = StudioCube(keyDir, StudioReflection);
                var probeGo = new GameObject("TubeKit picture reflection") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(probeGo, scene);
                probeGo.transform.position = bounds.center;
                var probe = probeGo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = studio;
                probe.size = Vector3.one * Mathf.Max(4f, bounds.extents.magnitude * 4f);
                probe.importance = 1000;
                probe.blendDistance = 0f;
                probe.intensity = StudioReflection ? 1f : 0.35f;
                var key = StudioLight(scene, "TubeKit picture key light", keyDir, KeyColor, KeyIntensity);
                var fill = StudioLight(scene, "TubeKit picture fill light", fillDir, FillColor, FillIntensity);

                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                Angles(view, yawFree, pitchFree, out float yaw, out float pitch);
                var rot = Quaternion.Euler(pitch, yaw, 0f);
                float radius = Mathf.Max(0.01f, bounds.extents.magnitude);
                camGo.transform.rotation = rot;
                camGo.transform.position = bounds.center - rot * Vector3.forward * (radius + 1f);
                float hx = 0f, hy = 0f;
                for (int i = 0; i < 8; i++)
                {
                    var c = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var lp = camGo.transform.InverseTransformPoint(c);
                    hx = Mathf.Max(hx, Mathf.Abs(lp.x));
                    hy = Mathf.Max(hy, Mathf.Abs(lp.y));
                }
                rt = new RenderTexture(VendoMath.IconW * Supersample, VendoMath.IconH * Supersample, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "TubeKit picture",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                rt.Create();
                cam.enabled = false;
                cam.cameraType = CameraType.Game;
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.orthographic = true;
                cam.orthographicSize = VendoMath.FirstFit(hx, hy, VendoMath.ShownAspect);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 2f * radius + 2f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.cullingMask = ~0;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.targetTexture = rt;
                cam.aspect = VendoMath.ShownAspect;
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.antialiasing = AntialiasingMode.None;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;

                Unsupported.SetOverrideLightingSettings(scene);
                overridden = true;
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(new Color(0.36f, 0.36f, 0.37f));
                sh.AddDirectionalLight(Vector3.up, new Color(0.22f, 0.22f, 0.23f), 1f);
                RenderSettings.ambientMode = AmbientMode.Custom;
                RenderSettings.ambientProbe = sh;
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.sun = key;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = studio;
                RenderSettings.reflectionIntensity = StudioReflection ? 1f : 0.35f;
                RenderSettings.fog = false;

                key.enabled = true;
                fill.enabled = true;
                var first = Shoot(cam, rt);
                if (VendoMath.Outline(first, VendoMath.IconW, VendoMath.IconH, out int x0, out int y0, out int bw, out int bh))
                {
                    VendoMath.Refit(x0, y0, bw, bh, VendoMath.IconW, VendoMath.IconH, cam.orthographicSize, cam.aspect, Fill, FillWidth,
                                    out float right, out float up, out float size);
                    camGo.transform.position += camGo.transform.right * right + camGo.transform.up * up;
                    cam.orthographicSize = size;
                }
                var raw = Shoot(cam, rt);
                cam.targetTexture = null;
                return VendoMath.Compose(raw, VendoMath.IconW, VendoMath.IconH, out _);
            }
            catch (Exception e)
            {
                why = "The picture could not be drawn: " + e.Message;
                return null;
            }
            finally
            {
                if (overridden) Unsupported.RestoreOverrideLightingSettings();
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (studio != null) Object.DestroyImmediate(studio);
                if (scene.IsValid())
                {
                    foreach (var go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        /// <summary>
        /// The copy as the game's picture model: parts left out of the export hidden, toggles at their starting state,
        /// its own lights and colliders off, every renderer on the studio's ambient. The bounds of what it draws.
        /// </summary>
        static bool Prepare(GameObject model, out Bounds bounds)
        {
            var toggles = new Dictionary<string, bool>();
            foreach (var t in model.GetComponents<TubeKitToggle>())
                if (t != null && !toggles.ContainsKey(t.toggleName ?? "")) toggles[t.toggleName ?? ""] = t.startsOn;
            foreach (var tr in model.GetComponentsInChildren<Transform>(true))
            {
                if (tr.gameObject == model) continue;
                if (tr.CompareTag("EditorOnly")) { tr.gameObject.SetActive(false); continue; }
                var sw = tr.GetComponent<TubeKitShowWhen>();
                if (sw != null && !(toggles.TryGetValue(sw.toggleName ?? "", out bool on) && on)) tr.gameObject.SetActive(false);
            }
            foreach (var l in model.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var a in model.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;

            bounds = new Bounds();
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                r.renderingLayerMask |= 1u;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        static Light StudioLight(Scene scene, string name, Vector3 from, Color color, float intensity)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.rotation = Quaternion.LookRotation(-from, Mathf.Abs(from.y) > 0.99f ? Vector3.forward : Vector3.up);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.renderingLayerMask = -1;
            l.enabled = false;
            return l;
        }

        /// <summary>The camera once into its texture, averaged down to 1024 x 512.</summary>
        static byte[] Shoot(Camera cam, RenderTexture rt)
        {
            FinalRender.Draw(cam, rt);          // with finished shaders, not the stand-ins of a first draw
            return VendoMath.Resample(Read(rt), rt.width, rt.height, VendoMath.IconW, VendoMath.IconH);
        }

        static byte[] Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            Texture2D t = null;
            try
            {
                RenderTexture.active = rt;
                t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                t.Apply(false);
                return ToBytes(t.GetPixels32());
            }
            finally
            {
                RenderTexture.active = prev;
                if (t != null) Object.DestroyImmediate(t);
            }
        }

        internal static byte[] ToBytes(Color32[] px)
        {
            var b = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { b[i * 4] = px[i].r; b[i * 4 + 1] = px[i].g; b[i * 4 + 2] = px[i].b; b[i * 4 + 3] = px[i].a; }
            return b;
        }

        internal static Color32[] ToColors(byte[] b)
        {
            var px = new Color32[b.Length / 4];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(b[i * 4], b[i * 4 + 1], b[i * 4 + 2], b[i * 4 + 3]);
            return px;
        }

        /// <summary>The studio's reflection, as the game side makes it: gray from 0.25 below to 0.85 above, a soft highlight toward the key.</summary>
        static Cubemap StudioCube(Vector3 key, bool highlight)
        {
            const int N = 32;
            var cube = new Cubemap(N, TextureFormat.RGBA32, false) { name = "TubeKit picture studio", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[N * N];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                        Vector3 dir;
                        switch (f)
                        {
                            case 0: dir = new Vector3(1f, -v, -u); break;
                            case 1: dir = new Vector3(-1f, -v, u); break;
                            case 2: dir = new Vector3(u, 1f, v); break;
                            case 3: dir = new Vector3(u, -1f, -v); break;
                            case 4: dir = new Vector3(u, -v, 1f); break;
                            default: dir = new Vector3(-u, -v, -1f); break;
                        }
                        dir.Normalize();
                        float g = 0.25f + 0.6f * Mathf.Clamp01(0.5f + 0.5f * dir.y) + (highlight ? 0.35f * Mathf.Pow(Mathf.Clamp01(Vector3.Dot(dir, key)), 8f) : 0f);
                        px[y * N + x] = new Color(g, g, g * 0.98f, 1f);
                    }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(false, false);
            return cube;
        }
    }
}
