// What the tests share: item prefabs built the way an author sets them up, URP materials, reading a texture's pixels,
// finding issues, exporting one item, and calls into parts of the package that may not exist yet (by reflection).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    /// <summary>Item hierarchies, built with the components an author adds by hand.</summary>
    internal static class Items
    {
        internal static GameObject Root(string id, ItemKind kind = ItemKind.Prop, string displayName = null)
        {
            var go = new GameObject(id);
            var item = go.AddComponent<TubeKitItem>();
            item.id = id;
            item.displayName = displayName ?? id;
            item.kind = kind;
            return go;
        }

        internal static GameObject Child(GameObject parent, string name, Vector3 pos = default, Quaternion? rot = null, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            return go;
        }

        internal static MeshRenderer Draw(GameObject go, Mesh mesh, params Material[] mats)
        {
            // explicit == null: ?? does not see a destroyed or missing Unity object
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return mr;
        }

        /// <summary>One of Unity's own shapes as a child, without the collider CreatePrimitive adds.</summary>
        internal static GameObject Prim(GameObject parent, PrimitiveType type, string name, Material mat, Vector3 pos = default, Quaternion? rot = null, Vector3? scale = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col) UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>The mesh CreatePrimitive uses for a type (the dependable way to get it).</summary>
        internal static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            try { return go.GetComponent<MeshFilter>().sharedMesh; }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        internal static T Add<T>(GameObject go) where T : Component => go.AddComponent<T>();

        internal static TubeKitGrabPoint Grab(GameObject parent, string name, string copyFrom, Vector3 pos = default, Quaternion? rot = null)
        {
            var go = Child(parent, name, pos, rot);
            var g = go.AddComponent<TubeKitGrabPoint>();
            g.copyFrom = copyFrom;
            return g;
        }

        internal static BoxCollider Box(GameObject go, Vector3 center, Vector3 size)
        {
            var b = go.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
            return b;
        }

        /// <summary>A small, valid prop: a cube with a box collider.</summary>
        internal static GameObject SimpleProp(string id)
        {
            var root = Root(id);
            var body = Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("Plain_" + id, new Color(0.5f, 0.5f, 0.5f)), new Vector3(0f, 0.05f, 0f), null, Vector3.one * 0.1f);
            Box(body, Vector3.zero, Vector3.one);
            return root;
        }

        /// <summary>A small, valid rail attachment: body, attach point, mount sensor, and a grab point.</summary>
        internal static GameObject SimpleAttachment(string id)
        {
            var root = Root(id, ItemKind.Attachment);
            var body = Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("Plain_" + id, new Color(0.2f, 0.2f, 0.2f)), new Vector3(0f, 0.012f, 0f), null, new Vector3(0.025f, 0.024f, 0.06f));
            Box(body, Vector3.zero, Vector3.one);
            Child(root, "RailPoint").AddComponent<TubeKitAttachPoint>();
            var sensor = Child(root, "Sensor", new Vector3(0f, 0.002f, 0f));
            sensor.AddComponent<TubeKitMountSensor>();
            Box(sensor, Vector3.zero, new Vector3(0.02f, 0.008f, 0.05f));
            Grab(body, "Grip", "Laser_Nstar").copyPoint = "_MainGrip";
            return root;
        }

        /// <summary>Saves a scene hierarchy as a prefab asset and returns the asset.</summary>
        internal static GameObject SavePrefab(GameObject root, string folder)
        {
            Files.EnsureAssetFolder(folder);
            // a prefab keeps only references to assets: save the materials and meshes made in memory beside it
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                    if (mats[k] != null && !AssetDatabase.Contains(mats[k]))
                    {
                        Files.EnsureAssetFolder(folder + "/Materials");
                        AssetDatabase.CreateAsset(mats[k], AssetDatabase.GenerateUniqueAssetPath(folder + "/Materials/" + Files.Safe(mats[k].name) + ".mat"));
                    }
            }
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && !AssetDatabase.Contains(mf.sharedMesh))
                    AssetDatabase.CreateAsset(mf.sharedMesh, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Files.Safe(mf.sharedMesh.name) + ".asset"));
            string path = folder + "/" + root.name + ".prefab";
            var asset = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
            if (!ok || asset == null) throw new InvalidOperationException("The prefab " + path + " could not be saved.");
            return asset;
        }

        /// <summary>Every GameObject under root, root excluded, in hierarchy order.</summary>
        internal static List<GameObject> Below(GameObject root)
        {
            var list = new List<GameObject>();
            void Walk(Transform t)
            {
                foreach (Transform c in t) { list.Add(c.gameObject); Walk(c); }
            }
            Walk(root.transform);
            return list;
        }

        internal static GameObject Find(GameObject root, string name)
        {
            foreach (var g in Below(root)) if (g.name == name) return g;
            return null;
        }
    }

    /// <summary>URP materials as an author makes them in the inspector.</summary>
    internal static class Mats
    {
        internal const string Lit = "Universal Render Pipeline/Lit";
        internal const string SimpleLit = "Universal Render Pipeline/Simple Lit";
        internal const string Unlit = "Universal Render Pipeline/Unlit";

        internal static Shader Need(string name)
        {
            var s = Shader.Find(name);
            if (s == null) throw new InvalidOperationException("The shader " + name + " is not in the project.");
            return s;
        }

        internal static Material Plain(string name, Color color, float smoothness = 0.5f, float metal = 0f)
        {
            var m = new Material(Need(Lit)) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        /// <summary>URP Lit with every map an author would set.</summary>
        internal static Material LitAllMaps(string name, ArtSet art, Color color)
        {
            var m = new Material(Need(Lit)) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", art.CanvasColor);
            m.SetTexture("_BumpMap", art.CanvasNormal);
            m.SetFloat("_BumpScale", 0.8f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", art.SteelMetal);
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", art.SteelOcclusion);
            m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_OCCLUSIONMAP");
            m.SetTexture("_EmissionMap", art.Emission);
            m.SetColor("_EmissionColor", Color.white);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        internal static void Cutout(Material m, float cutoff)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
        }

        internal static void TwoSided(Material m)
        {
            m.SetFloat("_Cull", (float)CullMode.Off);
        }

        /// <summary>URP's surface type Transparent, with its blend mode: 0 alpha, 1 premultiply, 2 additive, 3 multiply.</summary>
        internal static void Transparent(Material m, int blend)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", blend);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            if (blend == 2)
            {
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
            }
            else
            {
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }
        }

        internal static Material Save(Material m, string folder)
        {
            Files.EnsureAssetFolder(folder);
            string path = folder + "/" + m.name + ".mat";
            var have = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (have)
            {
                have.shader = m.shader;
                have.CopyPropertiesFromMaterial(m);
                have.shaderKeywords = m.shaderKeywords;
                have.renderQueue = m.renderQueue;
                have.globalIlluminationFlags = m.globalIlluminationFlags;
                EditorUtility.SetDirty(have);
                return have;
            }
            AssetDatabase.CreateAsset(m, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
    }

    /// <summary>Reading what a texture holds, whatever its format: drawn into a render texture and read back.</summary>
    internal static class Pixels
    {
        internal static Color32[] Read(Texture tex, bool linear, out int w, out int h)
        {
            w = tex.width; h = tex.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                read.Apply(false);
                return read.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(read);
            }
        }

        /// <summary>The mean of a square of pixels around (cx, cy), from 0 to 255 per channel.</summary>
        internal static Vector4 Mean(Color32[] px, int w, int h, int cx, int cy, int radius)
        {
            var sum = Vector4.zero;
            int n = 0;
            for (int y = Math.Max(0, cy - radius); y <= Math.Min(h - 1, cy + radius); y++)
                for (int x = Math.Max(0, cx - radius); x <= Math.Min(w - 1, cx + radius); x++)
                {
                    var c = px[y * w + x];
                    sum += new Vector4(c.r, c.g, c.b, c.a);
                    n++;
                }
            return n == 0 ? sum : sum / n;
        }

        internal static void SavePng(Color32[] px, int w, int h, string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, Art.Png(px, w, h));
        }

        /// <summary>A PNG's size and pixels, or null when it is not one.</summary>
        internal static Color32[] DecodePng(byte[] png, out int w, out int h)
        {
            w = h = 0;
            if (png == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!t.LoadImage(png)) return null;
                w = t.width; h = t.height;
                return t.GetPixels32();
            }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }
    }

    /// <summary>Finding issues by level and a key phrase, so wording can change without breaking a test.</summary>
    internal static class Issues
    {
        internal static string Text(IEnumerable<Issue> list) => list == null ? "(none)" : string.Join(" | ", list.Select(i => i.ToString()));

        internal static bool Matches(Issue i, string[] phrases)
        {
            if (phrases == null || phrases.Length == 0) return true;
            string m = i.Message ?? "";
            return phrases.Any(p => m.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        internal static Issue Find(IEnumerable<Issue> list, IssueLevel level, params string[] phrases)
        {
            if (list == null) return null;
            return list.FirstOrDefault(i => i.Level == level && Matches(i, phrases));
        }

        /// <summary>Asserts an issue of the level holding one of the phrases, and returns it (or null).</summary>
        internal static Issue Expect(IEnumerable<Issue> list, IssueLevel level, string what, params string[] phrases)
        {
            var i = Find(list, level, phrases);
            T.True(i != null, what + ": expected a " + level + " that mentions " + string.Join(" or ", phrases) + ", got: " + Text(list));
            return i;
        }

        /// <summary>A warning or an error: for rules where the design does not say which.</summary>
        internal static Issue ExpectWarningOrError(IEnumerable<Issue> list, string what, params string[] phrases)
        {
            var i = Find(list, IssueLevel.Error, phrases) ?? Find(list, IssueLevel.Warning, phrases);
            T.True(i != null, what + ": expected a warning or an error that mentions " + string.Join(" or ", phrases) + ", got: " + Text(list));
            return i;
        }

        internal static void NoErrors(IEnumerable<Issue> list, string what)
        {
            var errors = list == null ? new List<Issue>() : list.Where(i => i.Level == IssueLevel.Error).ToList();
            T.True(errors.Count == 0, what + ": expected no errors, got: " + Text(errors));
        }

        /// <summary>True when the issue's context is go or one of its components.</summary>
        internal static bool IsAbout(Issue i, GameObject go)
        {
            if (i == null || i.Context == null || go == null) return false;
            if (i.Context == go) return true;
            return i.Context is Component c && c && c.gameObject == go;
        }

        internal static void ContextIs(Issue i, GameObject go, string what)
        {
            if (i == null) return;
            T.True(IsAbout(i, go), what + ": the issue's object should be " + go.name + ", got " + (i.Context ? i.Context.name + " (" + i.Context.GetType().Name + ")" : "null"));
        }
    }

    /// <summary>Exporting test items and reading what the game's reader made of them.</summary>
    internal static class Exp
    {
        internal static ExportResult Build(params GameObject[] roots) => Build(new ExportOptions { Source = "TubeKit tests" }, roots);

        internal static ExportResult Build(ExportOptions options, params GameObject[] roots)
        {
            var r = ItemExporter.Build(roots, options);
            T.Need(r != null, "ItemExporter.Build returned a result");
            return r;
        }

        /// <summary>Builds one good item and returns what the reader made of it. Stops the test when it did not build.</summary>
        internal static PkgItem One(GameObject root, out ExportResult result)
        {
            result = Build(root);
            Issues.NoErrors(result.Issues, "export of " + root.name);
            T.Need(result.Checked != null, "the build ran the game's checks (ExportResult.Checked): issues " + Issues.Text(result.Issues));
            T.Need(result.Checked.Error == null, "the reader read the package: " + result.Checked.Error);
            T.Empty(result.Checked.Skipped.Select(s => s.Key + ": " + s.Value), "items the reader skipped");
            string id = root.GetComponent<TubeKitItem>().id;
            var it = result.Checked.Items.FirstOrDefault(i => i.Id == id);
            T.Need(it != null, "the package has the item " + id);
            return it;
        }

        internal static PkgItem One(GameObject root) => One(root, out _);

        internal static PkgNode Node(PkgItem it, string name)
        {
            var n = it.Nodes.FirstOrDefault(x => x.Name == name);
            T.Need(n != null, "the item " + it.Id + " has a node named " + name + " (nodes: " + string.Join(", ", it.Nodes.Select(x => x.Name)) + ")");
            return n;
        }

        internal static bool HasNode(PkgItem it, string name) => it.Nodes.Any(x => x.Name == name);

        internal static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };

        internal static float[] Q(Quaternion q) => new[] { q.x, q.y, q.z, q.w };

        /// <summary>A rotation within tol, either sign of the quaternion.</summary>
        internal static bool NearRot(float[] expected, float[] actual, float tol, string what)
        {
            bool ok = expected != null && actual != null && expected.Length == 4 && actual.Length == 4;
            if (ok)
            {
                float dot = 0;
                for (int i = 0; i < 4; i++) dot += expected[i] * actual[i];
                ok = Math.Abs(Math.Abs(dot) - 1f) <= tol;
            }
            return T.True(ok, what + ": expected " + string.Join(", ", expected ?? new float[0]) + ", got " + string.Join(", ", actual ?? new float[0]));
        }

        /// <summary>A package folder read as the game reads it.</summary>
        internal static PkgDoc ReadFolder(string folder)
        {
            string json = File.ReadAllText(Path.Combine(folder, "items.json"));
            return PackageReader.Read(json, Files.SizeIn(folder));
        }
    }

    /// <summary>Calls into the package's parts that other helpers are adding, found by name so this assembly compiles before they exist.</summary>
    internal static class Seam
    {
        static Assembly Editor => typeof(Issue).Assembly;

        internal static Type Type(string name)
        {
            try
            {
                return Editor.GetTypes().FirstOrDefault(t => t.Name == name);
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.FirstOrDefault(t => t != null && t.Name == name);
            }
        }

        internal static IEnumerable<Type> Types()
        {
            try { return Editor.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
        }

        internal static MethodInfo Method(Type t, string name, params Type[] args)
        {
            if (t == null) return null;
            const BindingFlags f = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            return args == null ? t.GetMethod(name, f) : t.GetMethod(name, f, null, args, null);
        }

        /// <summary>A static method of any type of the editor assembly, by its name and parameter types.</summary>
        internal static MethodInfo AnyMethod(string name, params Type[] args)
        {
            foreach (var t in Types())
            {
                var m = Method(t, name, args);
                if (m != null) return m;
            }
            return null;
        }

        /// <summary>Calls a static method. An exception it throws comes out as itself, not wrapped.</summary>
        internal static object Call(MethodInfo m, params object[] args)
        {
            try { return m.Invoke(null, args); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        internal static MethodInfo ProjectSetupRunBatch() => Method(Type("ProjectSetup"), "RunBatch", Type0);

        static readonly Type[] Type0 = new Type[0];

        /// <summary>PictureCamera.Capture(GameObject, PictureView, float, float, out string), found by its name and first parameter.</summary>
        internal static MethodInfo PictureCapture()
        {
            var t = Type("PictureCamera");
            if (t == null) return null;
            return t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(m => m.Name == "Capture" && m.GetParameters().Length == 5 && m.GetParameters()[0].ParameterType == typeof(GameObject));
        }

        /// <summary>Takes a picture of an item: the PNG's bytes, or null with why.</summary>
        internal static byte[] TakePicture(GameObject root, string viewName, float yaw, float pitch, out string why)
        {
            var m = PictureCapture();
            if (m == null) { why = "PictureCamera.Capture does not exist yet"; return null; }
            var viewType = m.GetParameters()[1].ParameterType;
            object view = null;
            if (viewType.IsEnum)
            {
                var names = Enum.GetNames(viewType);
                string pick = names.FirstOrDefault(n => n.Equals(viewName, StringComparison.OrdinalIgnoreCase))
                              ?? names.FirstOrDefault(n => n.IndexOf(viewName, StringComparison.OrdinalIgnoreCase) >= 0)
                              ?? names.FirstOrDefault();
                view = pick == null ? Activator.CreateInstance(viewType) : Enum.Parse(viewType, pick);
            }
            else view = viewType.IsValueType ? Activator.CreateInstance(viewType) : null;
            var args = new object[] { root, view, yaw, pitch, null };
            var png = Call(m, args) as byte[];
            why = args[4] as string;
            return png;
        }
    }
}
