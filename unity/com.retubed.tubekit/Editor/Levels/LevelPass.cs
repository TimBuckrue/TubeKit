// One level scene, walked once: the editor's checks and, when a package is being built, the level's part of it (its
// meshes and materials into items.json by the same rules as items, its nodes into levels.json). Validate runs it without
// a PackageBuild: the same checks, and nothing is added. docs\UNITY.md, "Levels", says what each component becomes.
//
// The level features (LevelFeatureList, LevelFeature.Editor.cs) take part in the walk: a GameObject a feature counts is
// a node, each node's GameObject goes to every feature after the node's own parts (ExportNode), a component a feature
// exports is not "left out", and after the walk each feature exports its part of the level (Export). A feature that
// throws is one error naming it, and the other features still run. Then every feature's costs are added up
// (LevelBudget).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    internal sealed partial class LevelPass
    {
        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");
        static readonly Regex HexGuid = new Regex("^[0-9A-Fa-f]{32}$");

        /// <summary>the point and spot lights the game draws at once: its lit shaders and Forward+ tiles hold 32, and RETUBED keeps that limit on PC</summary>
        internal const int VisibleLights = 32;
        /// <summary>
        /// the most point and spot lights a level should have: 32 less 8 for the game's own (a muzzle flash for each hand,
        /// lights on carried items, the VendO's), counted for the whole level as if all were in view at once
        /// </summary>
        internal const int MostLevelLights = 24;
        /// <summary>above this many triangles a level is slow to load and to draw</summary>
        internal const long ManyTriangles = 3000000;
        /// <summary>above this many bytes of meshes a level is slow to load</summary>
        internal const long ManyMeshBytes = 256L * 1024 * 1024;
        /// <summary>meshes.bin's offsets are whole numbers below this</summary>
        internal const long MostMeshBytes = int.MaxValue;
        /// <summary>farther from the scene's middle, positions lose precision and the player's hands shake</summary>
        internal const float FarFromMiddle = 5000f;
        /// <summary>the ray from 3 m above the start down to 20 m below it, as TubeKit's runtime looks for ground</summary>
        internal const float RayAbove = 3f, RayLength = 23f;

        internal readonly Scene Scene;
        internal TubeKitLevel Level;
        /// <summary>the level's ID for messages: its ID, else the scene's name</summary>
        internal string Id;
        internal LvlLevel Lvl;
        internal int Errors;
        /// <summary>the exported GameObjects, in the order of Lvl.Nodes</summary>
        internal readonly List<GameObject> NodeObjects = new List<GameObject>();

        readonly IssueList issues;
        readonly PackageBuild build;
        readonly ExportShared shared;
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<Light> lights = new List<Light>();
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        readonly SortedSet<string> ignored = new SortedSet<string>(StringComparer.Ordinal);
        readonly List<GameObject> lightmapped = new List<GameObject>();
        readonly List<Component> probes = new List<Component>();
        readonly Dictionary<Mesh, bool> counted = new Dictionary<Mesh, bool>();
        long triangles;
        bool shadowNote;
        Dictionary<GameObject, bool> content;

        internal LevelPass(Scene scene, IssueList issues, PackageBuild build, ExportShared shared)
        {
            Scene = scene;
            this.issues = issues;
            this.build = build;
            this.shared = shared ?? new ExportShared();
            Id = scene.IsValid() ? scene.name : "level";
        }

        Issue Error(string message, UnityEngine.Object context)
        {
            Errors++;
            return issues.Error(message, context, Id);
        }

        Issue Warn(string message, UnityEngine.Object context) => issues.Warning(message, context, Id);

        Issue Note(string message, UnityEngine.Object context) => issues.Info(message, context, Id);

        // for the level features (LevelExport)
        internal Issue ErrorOf(string message, UnityEngine.Object context) => Error(message, context);
        internal Issue WarnOf(string message, UnityEngine.Object context) => Warn(message, context);
        internal Issue NoteOf(string message, UnityEngine.Object context) => Note(message, context);
        internal PackageBuild Build => build;
        internal List<T> FindExported<T>() where T : Component => Find<T>();

        /// <summary>runs one feature's part inside a guard: a throw is one error that names the feature</summary>
        void Feature(LevelFeature f, string what, Action run)
        {
            try { run(); }
            catch (Exception e)
            {
                Error("The level feature " + f.Name + " stopped on an unexpected problem " + what + ": " + e.Message.TrimEnd('.') + ". See the Console for details.", Level);
                Debug.LogException(e);
            }
        }

        static bool Exported(GameObject go) => go != null && (go.activeInHierarchy || ExportedHidden(go)) && !go.CompareTag("EditorOnly") && !UnderEditorOnly(go.transform);

        /// <summary>an inactive GameObject that is exported hidden: every inactive object from it up is one a level feature exports hidden (ExportsHidden)</summary>
        static bool ExportedHidden(GameObject go)
        {
            for (var t = go.transform; t != null; t = t.parent)
            {
                if (t.gameObject.activeSelf) continue;
                bool hides = false;
                foreach (var f in LevelFeatureList.All)
                {
                    try { hides = f.ExportsHidden(t.gameObject); }
                    catch (Exception e) { Debug.LogException(e); }
                    if (hides) break;
                }
                if (!hides) return false;
            }
            return true;
        }

        static bool UnderEditorOnly(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
                if (p.CompareTag("EditorOnly")) return true;
            return false;
        }

        /// <summary>the components of a type on the scene's exported GameObjects</summary>
        List<T> Find<T>() where T : Component
        {
            var list = new List<T>();
            foreach (var r in Scene.GetRootGameObjects())
                foreach (var c in r.GetComponentsInChildren<T>(true))
                    if (c != null && Exported(c.gameObject)) list.Add(c);
            return list;
        }

        // ------------------------------------------------------------------------------------------ the pass
        internal void Run()
        {
            EditorCost.LevelPasses++;
            if (!Scene.IsValid() || !Scene.isLoaded)
            {
                Error("The level's scene is not loaded, so it cannot be checked.", null);
                return;
            }
            var all = new List<TubeKitLevel>();
            foreach (var r in Scene.GetRootGameObjects()) all.AddRange(r.GetComponentsInChildren<TubeKitLevel>(true));
            if (all.Count == 0)
            {
                var i = Error("The scene " + Scene.name + " has no TubeKit Level. Add one to an empty GameObject, or make the level with TubeKit > Create > Level.", null);
                var scene = Scene;
                i.FixLabel = "Add a TubeKit Level";
                i.Fix = () =>
                {
                    var go = new GameObject("Level");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    var l = go.AddComponent<TubeKitLevel>();
                    l.displayName = scene.name;
                    l.id = ExportText.MakeId(scene.name);
                    Undo.RegisterCreatedObjectUndo(go, "Add TubeKit Level");
                    EditorSceneManager.MarkSceneDirty(scene);
                    ExportCache.Bump();
                };
                return;
            }
            Level = all[0];
            if (all.Count > 1) Error("The scene has " + all.Count + " TubeKit Levels. A scene is one level. Remove all but one.", all[1]);
            if (!string.IsNullOrEmpty(Level.id)) Id = Level.id;
            if (!Exported(Level.gameObject))
                Warn("The TubeKit Level is on an inactive GameObject or one tagged EditorOnly. It still names the level, and nothing under it is exported.", Level);

            Lvl = new LvlLevel { Id = (Level.id ?? "").Trim(), Name = (Level.displayName ?? "").Trim() };
            Fields();
            Markers();
            Walk();
            Ground();
            Lights();
            Size();
            StaticLighting();
            Picture();
            foreach (var f in LevelFeatureList.All)
            {
                var feature = f;
                Feature(feature, "in the level", () => feature.Export(new LevelExport(this, feature)));
            }
            Budget();
            if (ignored.Count > 0)
                Note("Left out, as the game's levels do not take them from a mod: " + ExportText.List(new List<string>(ignored)) + ".", Level);
        }

        // ------------------------------------------------------------------------------------------ the fields
        void Fields()
        {
            var l = Level;
            string id = (l.id ?? "").Trim();
            if (id.Length == 0)
            {
                var i = Error("The level has no ID. Set one with letters, digits, and underscores, and keep it between releases.", l);
                i.FixLabel = "Make an ID from the name";
                i.Fix = () => ExportFix.Change("Set level ID", l, () =>
                    l.id = ExportText.MakeId(string.IsNullOrWhiteSpace(l.displayName) ? Scene.name : l.displayName));
            }
            else if (!IdChars.IsMatch(id))
            {
                var i = Error("The ID " + id + " may hold only letters, digits, and underscores. Change it.", l);
                i.FixLabel = "Fix the ID";
                i.Fix = () => ExportFix.Change("Fix level ID", l, () => l.id = ExportText.MakeId(l.id));
            }
            if (string.IsNullOrWhiteSpace(l.displayName))
            {
                var i = Error("The level has no name. Set the name the Hub's panel shows.", l);
                i.FixLabel = "Use the scene's name";
                i.Fix = () => ExportFix.Change("Set level name", l, () => l.displayName = Scene.name);
            }
            string cid = (l.contentId ?? "").Trim();
            if (cid.Length > 0)
            {
                if (!cid.StartsWith("extref://", StringComparison.Ordinal) || cid.Length <= 9 || cid.IndexOf(' ') >= 0)
                    Error("The content ID " + cid + " must be a full content ID that starts with extref://. Leave it empty for the default.", l);
                else Lvl.ContentId = cid;
            }
            string guid = (l.sceneGuid ?? "").Trim();
            if (guid.Length > 0)
            {
                if (!HexGuid.IsMatch(guid)) Error("The scene ID " + guid + " must be 32 hex digits. Leave it empty for one made from the content ID.", l);
                else if (string.Equals(guid, LevelReader.IndoorRangeGuid, StringComparison.OrdinalIgnoreCase))
                    Error("The scene ID is the Indoor Range's own. Leave it empty, or give the level its own.", l);
                else Lvl.SceneGuid = guid.ToLowerInvariant();
            }
            Lvl.Description = l.description ?? "";
            Lvl.GridDescription = l.gridDescription ?? "";
            if (!(l.drawDistance >= 0f)) Error("The draw distance must be 0 or more. 0 keeps the game's.", l);
            else Lvl.DrawDistance = l.drawDistance;
            Lvl.ReturnToHub = l.returnToHub;
            Lvl.Tail = Text(l.soundTail);
            Lvl.Reverb = Text(l.soundReverb);
            Lvl.Ambience = Text(l.soundAmbience);
            if (l.sky == LevelSky.Color) Lvl.Sky = Color01(l.skyColor);
            if (l.ambient == LevelAmbient.Color)
            {
                Lvl.Ambient = Color01(l.ambientColor);
                if (!(l.ambientIntensity >= 0f && l.ambientIntensity <= LevelReader.MaxAmbientIntensity))
                    Error("The ambient intensity must be from 0 to 8.", l);
                Lvl.AmbientIntensity = Mathf.Clamp(l.ambientIntensity, 0f, LevelReader.MaxAmbientIntensity);
            }
            if (l.fog != LevelFog.GameDefault)
            {
                Lvl.FogColor = Color01(l.fogColor);
                if (l.fog == LevelFog.Fog && !(l.fogDensity > 0f && l.fogDensity <= 1f))
                    Error("The fog's density must be above 0 and at most 1. Set Fog to None for no fog.", l);
                Lvl.FogDensity = l.fog == LevelFog.Fog ? Mathf.Clamp01(l.fogDensity) : 0f;
            }
            Lvl.Surface = Text(l.defaultSurface);
        }

        static string Text(string s)
        {
            s = (s ?? "").Trim();
            return s.Length > 0 ? s : null;
        }

        static float[] Color01(Color c) => new[] { Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f };

        // ------------------------------------------------------------------------------------------ the start and the VendO
        void Markers()
        {
            var starts = Find<TubeKitPlayerStart>();
            if (starts.Count == 0)
            {
                var i = Error("The level has no TubeKit Player Start. Add one where the player stands when the level loads.", Level);
                var scene = Scene;
                i.FixLabel = "Add a player start";
                i.Fix = () => AddMarker<TubeKitPlayerStart>(scene, "Player Start", Vector3.zero, Quaternion.identity);
            }
            else
            {
                if (starts.Count > 1) Error("The level has " + starts.Count + " TubeKit Player Starts. Keep one.", starts[1]);
                var t = starts[0].transform;
                var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                Lvl.SpawnPos = V3(t.position);
                Lvl.SpawnRot = Rot(Quaternion.LookRotation(fwd.normalized, Vector3.up));
                startT = t;
            }
            var places = Find<TubeKitVendoPlace>();
            // a course has no VendO (CourseFeature notes a VendO place in one)
            if (places.Count == 0 && CourseFeature.IsCourseScene(Scene)) { }
            else if (places.Count == 0)
            {
                var i = Warn("The level has no TubeKit VendO Place, so the VendO stands where the game puts it, which may be outside the level. Add one.", Level);
                var scene = Scene;
                var at = startT != null ? startT.position + startT.rotation * new Vector3(-2.5f, 0f, 2.5f) : new Vector3(-2.5f, 0f, 2.5f);
                var face = startT != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(startT.position - at, Vector3.up).normalized + new Vector3(0f, 0f, 1e-4f), Vector3.up) : Quaternion.identity;
                i.FixLabel = "Add a VendO place";
                i.Fix = () => AddMarker<TubeKitVendoPlace>(scene, "VendO Place", at, face);
            }
            else
            {
                // the first place is the level's own VendO, moved there. Each further place gets a VendO of its own: the
                // spawns feature places the game's VendO item on it (SpawnsFeature.Export)
                var t = places[0].transform;
                Lvl.VendoPos = V3(t.position);
                Lvl.VendoRot = Rot(t.rotation);
                foreach (var place in places)
                    if (Vector3.Angle(place.transform.up, Vector3.up) > 1f)
                        Warn("The TubeKit VendO Place is tilted. The VendO stands upright, so it is tilted too. Turn it about the vertical only.", place.transform);
            }
        }

        Transform startT;

        static void AddMarker<T>(Scene scene, string name, Vector3 at, Quaternion rot) where T : Component
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, rot);
            go.AddComponent<T>();
            Undo.RegisterCreatedObjectUndo(go, "Add " + name);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = go;
            ExportCache.Bump();
        }

        // ------------------------------------------------------------------------------------------ the nodes
        void Walk()
        {
            content = new Dictionary<GameObject, bool>();
            foreach (var r in Scene.GetRootGameObjects()) HasContent(r);
            foreach (var r in Scene.GetRootGameObjects()) Node(r, -1);
            if (Lvl.Nodes.Count == 0)
                Error("The level has nothing to draw or stand on. Add a floor with a collider, such as with TubeKit > Create > Level.", Level);
        }

        bool FeatureCounts(LevelFeature f, GameObject go)
        {
            try { return f.IsContent(go); }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        bool HasContent(GameObject go)
        {
            bool has = false;
            if (Exported(go))
            {
                has = go.GetComponent<MeshRenderer>() != null || go.GetComponent<SkinnedMeshRenderer>() != null || go.GetComponent<Collider>() != null
                      || go.GetComponent<Light>() != null || go.GetComponent<Terrain>() != null;
                foreach (var f in LevelFeatureList.All)
                    if (!has && FeatureCounts(f, go)) has = true;
                for (int k = 0; k < go.transform.childCount; k++)
                    has |= HasContent(go.transform.GetChild(k).gameObject);
            }
            content[go] = has;
            return has;
        }

        void Node(GameObject go, int parent)
        {
            if (!content.TryGetValue(go, out bool has) || !has) return;
            var t = go.transform;
            var n = new LvlNode
            {
                Name = go.name,
                Parent = parent >= 0 ? parent : (int?)null,
                Pos = V3(t.localPosition),
                Rot = Rot(t.localRotation),
                Scale = V3(t.localScale),
            };
            if (t.localScale.x == 0f || t.localScale.y == 0f || t.localScale.z == 0f)
                Error(Who(go) + " has a scale of 0 on an axis. Give every axis a scale other than 0.", t);
            int index = Lvl.Nodes.Count;
            Lvl.Nodes.Add(n);
            NodeObjects.Add(go);
            Mesh(go, n);
            Colliders(go, n);
            LightOf(go, n);
            foreach (var f in LevelFeatureList.All)
            {
                var feature = f;
                Feature(feature, "on " + go.name, () => feature.ExportNode(new LevelExport(this, feature), go, n, index));
            }
            Ignored(go);
            for (int k = 0; k < t.childCount; k++) Node(t.GetChild(k).gameObject, index);
        }

        static string Who(GameObject go) => go.name;

        /// <summary>the fix Use a Box Collider on a flat mesh's issue, when a box is safe there (MeshFaces.BoxFor)</summary>
        static void UseABox(Issue issue, GameObject go, MeshCollider mc)
        {
            var box = MeshFaces.BoxFor(mc.sharedMesh);
            if (issue == null || !box.HasValue) return;
            issue.FixLabel = "Use a Box Collider";
            issue.Fix = () =>
            {
                UnityEditor.Undo.SetCurrentGroupName("Use a Box Collider");
                var bc = UnityEditor.Undo.AddComponent<BoxCollider>(go);
                bc.center = box.Value.center;
                bc.size = box.Value.size;
                UnityEditor.Undo.DestroyObjectImmediate(mc);
                ExportCache.Bump();
            };
        }

        void Mesh(GameObject go, LvlNode n)
        {
            // a skinned mesh: LevelPassSkinned.cs
            var smr = go.GetComponent<SkinnedMeshRenderer>();
            if (smr != null) { Skinned(go, n, smr); return; }
            // a terrain: LevelPassTerrain.cs
            if (go.GetComponent<Terrain>() != null) TerrainNode(go, n);
            var mr = go.GetComponent<MeshRenderer>();
            var mf = go.GetComponent<MeshFilter>();
            if (mr == null) return;
            if (!mr.enabled) { Note(Who(go) + " has a disabled Mesh Renderer, so its mesh is left out.", mr); return; }
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) { Error(Who(go) + " has a Mesh Renderer but no mesh. Set the mesh on its Mesh Filter, or remove the Mesh Renderer.", mr); return; }
            string prim = ItemPass.PrimitiveOf(mesh);
            int need = prim != null ? 1 : mesh.subMeshCount;
            var mats = mr.sharedMaterials;
            bool ok = true;
            if (mats.Length != need)
            {
                Error(Who(go) + " has " + ExportText.Plural(mats.Length, "material", "materials") + " for " + ExportText.Plural(need, "submesh", "submeshes")
                      + ". Give its Mesh Renderer exactly " + need + ".", mr);
                ok = false;
            }
            for (int k = 0; k < mats.Length; k++)
            {
                if (mats[k] == null) { Error(Who(go) + " has an empty material slot (Element " + k + "). Set a material in it.", mr); ok = false; }
                else if (!Supported(mats[k])) ok = false;
            }
            if (!ok) return;
            renderers.Add(mr);
            // a level feature that takes baked lighting (lighting) handles a lightmapped renderer, and says what it needs
            if (mr.lightmapIndex >= 0 && mr.lightmapIndex < 65534 && !HandledByFeature(mr)) lightmapped.Add(go);
            if (!counted.ContainsKey(mesh))
            {
                counted[mesh] = true;
                for (int s = 0; s < mesh.subMeshCount; s++)
                    if (mesh.GetTopology(s) == MeshTopology.Triangles) triangles += mesh.GetIndexCount(s) / 3;
            }
            n.CastShadows = mr.shadowCastingMode != ShadowCastingMode.Off;
            if (build == null) return;
            if (prim != null) n.Primitive = prim;
            else
            {
                int id = build.AddMesh(mesh, go);
                if (id < 0) { Errors++; return; }
                n.Mesh = id;
                shared.MeshContext[id] = mesh;
            }
            foreach (var m in mats) n.Materials.Add(MaterialId(m));
            // item package format 9: vertex colors need a mesh that has them
            string noColors = MaterialBridge.VertexColorsWithout(build.Doc, n.Mesh, n.Materials);
            if (noColors != null)
                Warn(Who(go) + " has no vertex colors, so Vertex Colors on the material " + noColors + " has nothing to tint with. Use a mesh with vertex colors, or set Vertex Colors to 0.", mr);
        }

        bool Supported(Material m)
        {
            if (shared.Supported.TryGetValue(m, out bool ok))
            {
                if (!ok) Errors++;
                return ok;
            }
            ok = m.shader != null && MaterialBridge.IsSupported(m.shader);
            shared.Supported[m] = ok;
            if (!ok)
                Error("The material " + m.name + " uses the shader " + (m.shader != null ? m.shader.name : "(none)") + ", which TubeKit cannot export. Change it to URP Lit, Simple Lit, or Unlit, or to "
                      + MaterialBridge.PreviewShader + ".", m);
            return ok;
        }

        /// <summary>the package's ID of a material, exported once for every item and level of the package</summary>
        string MaterialId(Material m)
        {
            if (shared.MaterialIds.TryGetValue(m, out var id)) return id;
            string b = string.IsNullOrEmpty(m.name) ? "Material" : m.name;
            id = b;
            for (int k = 2; shared.MaterialById.ContainsKey(id); k++) id = b + " " + k;
            shared.MaterialIds[m] = id;
            shared.MaterialById[id] = m;
            var d = MaterialBridge.Export(m, id, build, m);
            if (d != null)
            {
                d.Id = id;
                if (!build.Doc.Materials.Contains(d) && build.Doc.Material(id) == null) build.Doc.Materials.Add(d);
            }
            return id;
        }

        void Colliders(GameObject go, LvlNode n)
        {
            bool any = false;
            foreach (var col in go.GetComponents<Collider>())
            {
                if (col == null) continue;
                string kind = ObjectNames.NicifyVariableName(col.GetType().Name);
                // a terrain's collider: its chunks' Mesh Colliders take its place (LevelPassTerrain.cs)
                if (col is TerrainCollider && go.GetComponent<Terrain>() != null) { if (col.enabled) colliders.Add(col); continue; }
                if (col is TerrainCollider || col is WheelCollider)
                {
                    Error(Who(go) + " has a " + kind + ", which a level cannot have. Use box, sphere, capsule, or mesh colliders.", col);
                    continue;
                }
                if (!(col is BoxCollider || col is SphereCollider || col is CapsuleCollider || col is MeshCollider))
                {
                    Error(Who(go) + " has a " + kind + ", which a level cannot have. Use box, sphere, capsule, or mesh colliders.", col);
                    continue;
                }
                if (!col.enabled) { Note(Who(go) + " has a disabled " + kind + ", so it is left out.", col); continue; }
                if (col.isTrigger)
                {
                    // a feature's own trigger collider (a zone, for one) is its to export
                    if (HandledByFeature(col)) continue;
                    Warn(Who(go) + " has a " + kind + " marked Is Trigger, so it is left out. A level's colliders are solid. Turn off Is Trigger, or remove it.", col);
                    continue;
                }
                var c = new LvlCollider();
                switch (col)
                {
                    case BoxCollider b:
                        var size = new Vector3(Mathf.Abs(b.size.x), Mathf.Abs(b.size.y), Mathf.Abs(b.size.z));
                        if (!(size.x > 0f && size.y > 0f && size.z > 0f)) { Error(Who(go) + " has a Box Collider with a size of 0 on an axis. Give it a size above 0 on every axis.", col); continue; }
                        c.Shape = "box"; c.Center = V3(b.center); c.Size = V3(size);
                        break;
                    case SphereCollider s:
                        if (!(Mathf.Abs(s.radius) > 0f)) { Error(Who(go) + " has a Sphere Collider with a radius of 0. Set its radius above 0.", col); continue; }
                        c.Shape = "sphere"; c.Center = V3(s.center); c.Radius = Mathf.Abs(s.radius);
                        break;
                    case CapsuleCollider k:
                        if (!(Mathf.Abs(k.radius) > 0f)) { Error(Who(go) + " has a Capsule Collider with a radius of 0. Set its radius above 0.", col); continue; }
                        c.Shape = "capsule"; c.Center = V3(k.center); c.Radius = Mathf.Abs(k.radius); c.Height = Mathf.Abs(k.height); c.Axis = Mathf.Clamp(k.direction, 0, 2);
                        break;
                    default:
                        var mc = (MeshCollider)col;
                        if (mc.sharedMesh == null) { Error(Who(go) + " has a Mesh Collider with no mesh. Set its mesh, or remove it.", col); continue; }
                        // what stops the game's bullets (MeshFaces.cs, measured by the suite levels-walls): a face stops shots
                        // on its front only, and faces both ways at the same place let one through now and then
                        if (!mc.convex)
                        {
                            int pairs = MeshFaces.DoubledPairs(mc.sharedMesh);
                            if (pairs > 0)
                                UseABox(Warn(Who(go) + "'s Mesh Collider has faces both ways at the same place (" + pairs + (pairs == 1 ? " pair" : " pairs") + "). The game's bullets go through such faces now and then. Give the wall a thickness: a Box Collider, or a mesh closed all round.", col), go, mc);
                            else if (MeshFaces.UprightFlat(mc.sharedMesh, go.transform))
                                UseABox(Note(Who(go) + "'s Mesh Collider is a flat wall of one face. It stops shots on its face only. If the player can get behind it, give it a thickness: a Box Collider, or a mesh closed all round.", col), go, mc);
                        }
                        c.Shape = mc.convex ? "convexMesh" : "mesh";
                        if (build != null)
                        {
                            int id = build.AddMesh(ColliderMesh(go, mc.sharedMesh), col);
                            if (id < 0) { Errors++; continue; }
                            c.Mesh = id;
                            shared.MeshContext[id] = mc.sharedMesh;
                        }
                        break;
                }
                n.Colliders.Add(c);
                colliders.Add(col);
                any = true;
            }
            if (!any) return;
            var ts = go.GetComponent<TubeKitSurface>();
            string own = ts != null ? (ts.surface ?? "").Trim() : "";
            if (ts != null && own.Length == 0)
                Warn(Who(go) + " has a TubeKit Surface with no surface ID, so the level's default surface is used. Set one, such as MildSteel_10mm.", ts);
            n.Surface = own.Length > 0 ? own : Lvl.Surface;
            if (n.Surface == null) noSurface.Add(go);
        }

        readonly List<GameObject> noSurface = new List<GameObject>();

        void LightOf(GameObject go, LvlNode n)
        {
            var l = go.GetComponent<Light>();
            if (l == null) return;
            if (!l.enabled) { Note("The light on " + Who(go) + " is off, so it is left out.", l); return; }
            if (l.type == LightType.Rectangle || l.type == LightType.Disc)
            {
                Error("The light on " + Who(go) + " is an area light, which only baked lighting has, and the game has none. Use a Point, Spot, or Directional light.", l);
                return;
            }
            // a Baked light whose light a level feature carries (lighting's lightmaps) is not a light of the level: it is in the bake
            if (l.lightmapBakeType == LightmapBakeType.Baked && HandledByFeature(l)) return;
            if (l.lightmapBakeType == LightmapBakeType.Baked)
            {
                var i = Error("The light on " + Who(go) + " is Baked, which the game does not load. Set its Mode to Realtime.", l);
                i.FixLabel = "Set to Realtime";
                i.Fix = () => ExportFix.Change("Set light to Realtime", l, () => l.lightmapBakeType = LightmapBakeType.Realtime);
                return;
            }
            if (l.lightmapBakeType == LightmapBakeType.Mixed && !HandledByFeature(l))
            {
                var i = Warn("The light on " + Who(go) + " is Mixed. The game uses only its real-time part. Set its Mode to Realtime to see in Unity what the game shows.", l);
                i.FixLabel = "Set to Realtime";
                i.Fix = () => ExportFix.Change("Set light to Realtime", l, () => l.lightmapBakeType = LightmapBakeType.Realtime);
            }
            if (l.shadows != LightShadows.None && !shadowNote)
            {
                shadowNote = true;
                Note("The light on " + Who(go) + " casts shadows. The game's shaders draw no shadows of a level's lights, so it shines without them.", l);
            }
            var color = l.color;
            if (GraphicsSettings.lightsUseColorTemperature && l.useColorTemperature) color *= Mathf.CorrelatedColorTemperatureToRGB(l.colorTemperature);
            var pl = new LvlLight
            {
                Color = new[] { Mathf.Max(0f, color.r), Mathf.Max(0f, color.g), Mathf.Max(0f, color.b), 1f },
                Intensity = Mathf.Max(0f, l.intensity),
            };
            switch (l.type)
            {
                case LightType.Directional:
                    pl.Type = "directional";
                    break;
                case LightType.Spot:
                    pl.Type = "spot";
                    if (!(l.spotAngle > 0f && l.spotAngle <= 179f)) { Error("The light on " + Who(go) + " needs a spot angle above 0 and at most 179.", l); return; }
                    pl.SpotAngle = l.spotAngle;
                    float inner = Mathf.Clamp(l.innerSpotAngle, 0f, l.spotAngle);
                    pl.InnerAngle = Mathf.Abs(inner - 0.6f * l.spotAngle) <= 0.01f ? (float?)null : inner;
                    break;
                default:
                    pl.Type = "point";
                    break;
            }
            if (pl.Type != "directional")
            {
                if (!(l.range > 0f)) { Error("The light on " + Who(go) + " has a range of 0. Set its range above 0.", l); return; }
                pl.Range = l.range;
            }
            n.Light = pl;
            lights.Add(l);
        }

        void Ignored(GameObject go)
        {
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) { ignored.Add("missing scripts"); continue; }
                if (HandledByFeature(c)) continue;
                // URP's own data of a Light or a Camera: URP adds it to every light it touches (a bake, the inspector), so it
                // is not a script of the maker's. It goes with the Light, or with the Camera's own note
                if (IsPipelineData(c)) continue;
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider || c is Light || c is TubeKitSurface
                    || c is TubeKitLevel || c is TubeKitPlayerStart || c is TubeKitVendoPlace || c is SkinnedMeshRenderer || c is Terrain || c is TubeKitTerrain) continue;
                if (c is LightProbeGroup || c is ReflectionProbe) { probes.Add(c); continue; }
                if (c is Rigidbody) ignored.Add("rigidbodies (a level does not move)");
                else if (c is Camera) ignored.Add("cameras");
                else if (c is AudioListener) ignored.Add("audio listeners (the player hears through the game's own)");
                else if (c is AudioSource) ignored.Add("audio sources");
                else if (c is Animator || c is Animation) ignored.Add("animators");
                else if (c is ParticleSystem || c is ParticleSystemRenderer) ignored.Add("particle systems");
                else if (c is Renderer) ignored.Add(ObjectNames.NicifyVariableName(c.GetType().Name) + "s");
                else if (c is MonoBehaviour) ignored.Add("scripts");
                else ignored.Add(ObjectNames.NicifyVariableName(c.GetType().Name) + "s");
            }
        }

        /// <summary>URP's data component of a Light or a Camera (UniversalAdditionalLightData, UniversalAdditionalCameraData), read by name: the package does not reference URP</summary>
        internal static bool IsPipelineData(Component c)
        {
            var t = c.GetType();
            return t.Namespace == "UnityEngine.Rendering.Universal" && (t.Name == "UniversalAdditionalLightData" || t.Name == "UniversalAdditionalCameraData");
        }

        bool HandledByFeature(Component c)
        {
            foreach (var f in LevelFeatureList.All)
            {
                try { if (f.Handles(c)) return true; }
                catch (Exception e) { Debug.LogException(e); }
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------ the floor under the start
        void Ground()
        {
            if (noSurface.Count > 0)
            {
                var l = Level;
                var i = Warn(ExportText.Plural(noSurface.Count, "collider object has", "collider objects have") + " no surface, such as " + noSurface[0].name
                             + ". Bullets hit them as the game's default. Set the level's Default Surface, or add a TubeKit Surface.", noSurface[0]);
                i.FixLabel = "Use Concrete_Solid as the default";
                i.Fix = () => ExportFix.Change("Set default surface", l, () => l.defaultSurface = "Concrete_Solid");
            }
            if (startT == null) return;
            var at = startT.position;
            var ray = new Ray(at + Vector3.up * RayAbove, Vector3.down);
            Physics.SyncTransforms();
            float best = float.MaxValue;
            foreach (var c in colliders)
            {
                if (c == null) continue;
                if (c.Raycast(ray, out var hit, RayLength) && hit.distance < best) best = hit.distance;
                else if (c.bounds.size != Vector3.zero && c.bounds.IntersectRay(ray, out float d) && d <= RayLength && d < best) best = d;
            }
            if (best == float.MaxValue)
            {
                var i = Error("Nothing below the TubeKit Player Start holds the player: no collider of the level is under it, from 3 m above it to 20 m below. Put a floor with a collider under it.", startT);
                var scene = Scene;
                i.FixLabel = "Add a floor under the start";
                i.Fix = () =>
                {
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floor.name = "Floor";
                    SceneManager.MoveGameObjectToScene(floor, scene);
                    floor.transform.position = at + Vector3.down * 0.5f;
                    floor.transform.localScale = new Vector3(10f, 1f, 10f);
                    var mat = LevelStarter.FloorMaterial(scene);
                    if (mat != null) floor.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    Undo.RegisterCreatedObjectUndo(floor, "Add floor");
                    EditorSceneManager.MarkSceneDirty(scene);
                    ExportCache.Bump();
                };
            }
            else if (best - RayAbove > 0.5f)
                Warn("The TubeKit Player Start is " + ExportText.Num(best - RayAbove) + " m above the floor. The player is put on the floor below it. Move it down to the floor.", startT);
        }

        // ------------------------------------------------------------------------------------------ lights
        void Lights()
        {
            var suns = lights.FindAll(l => l.type == LightType.Directional);
            if (suns.Count > 1)
                Error("The level has " + suns.Count + " directional lights. It has one sun. Keep one, and use point or spot lights for the rest.", suns[1]);
            if (suns.Count == 0 && Level.ambient == LevelAmbient.Color && Level.ambientIntensity < 0.3f)
                Warn("The level has no directional light and little ambient light, so it is dark in the game. Add a Directional Light, or raise the ambient light.", Level);
            var lamps = lights.FindAll(l => l.type != LightType.Directional);
            if (lamps.Count > MostLevelLights)
                Warn("The level has " + lamps.Count + " point and spot lights. The game draws at most " + VisibleLights
                     + " at once, and its own lights need room among them: muzzle flashes, lights on carried items, and the VendO. Above "
                     + MostLevelLights + ", those may go dark. Use fewer lights.", lamps[MostLevelLights]);
        }

        // ------------------------------------------------------------------------------------------ size
        void Size()
        {
            if (triangles > ManyTriangles)
                Warn("The level has " + triangles.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " triangles. Above "
                     + ManyTriangles.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " it loads slowly and may not hold the frame rate in a headset. Use simpler meshes.", Level);
            if (build != null)
            {
                long bytes = build.MeshesBin.LongLength;
                if (bytes > MostMeshBytes)
                    Error("The package's meshes take " + (bytes >> 20) + " MB, and an item package holds at most 2 GB of them. Use simpler meshes.", Level);
                else if (bytes > ManyMeshBytes)
                    Warn("The package's meshes take " + (bytes >> 20) + " MB, so the level loads slowly. Use simpler meshes.", Level);
            }
            foreach (var c in colliders)
            {
                if (c == null) continue;
                var b = c.bounds;
                if (Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x), Mathf.Abs(b.min.z), Mathf.Abs(b.max.z), Mathf.Abs(b.min.y), Mathf.Abs(b.max.y)) <= FarFromMiddle) continue;
                Warn(Who(c.gameObject) + " reaches more than 5 km from the scene's middle. There, positions lose precision and held items shake. Keep the level within 5 km.", c.gameObject);
                break;
            }
        }

        // ------------------------------------------------------------------------------------------ the budget
        /// <summary>
        /// every feature's costs added to the level's own (its triangles, and its meshes when building). A total above its
        /// limit is one warning, only when a feature adds to it: the level's own sizes have their own warnings (Size)
        /// </summary>
        void Budget()
        {
            var features = new LevelBudget();
            foreach (var f in LevelFeatureList.All)
            {
                var feature = f;
                Feature(feature, "adding up its costs", () => feature.Budget(Lvl, features));
            }
            var all = new LevelBudget();
            all.Add(LevelBudget.Kind.Triangles, triangles, "meshes");
            if (build != null) all.Add(LevelBudget.Kind.Memory, build.MeshesBin.LongLength, "meshes");
            foreach (var f in LevelFeatureList.All)
            {
                var feature = f;
                Feature(feature, "adding up its costs", () => feature.Budget(Lvl, all));
            }
            foreach (var k in new[] { LevelBudget.Kind.Memory, LevelBudget.Kind.Triangles, LevelBudget.Kind.LoadTime })
            {
                string line = features.Total(k) > 0 ? all.Over(k) : null;
                if (line != null) Warn(line + " The level may load slowly or not hold the frame rate in a headset.", Level);
            }
        }

        // ------------------------------------------------------------------------------------------ lighting baked in Unity
        void StaticLighting()
        {
            if (lightmapped.Count > 0)
                Warn(ExportText.Plural(lightmapped.Count, "object uses", "objects use") + " baked lightmaps, such as " + lightmapped[0].name
                     + ". The game does not load them: it lights the level in real time with its lights and its ambient light. Turn off Baked Global Illumination to see in Unity what the game shows.", lightmapped[0]);
            if (probes.Count > 0)
                Note("Light probe groups and reflection probes are left out: the game lights the level with its ambient light and reflects nothing of it.", probes[0]);
        }

        // ------------------------------------------------------------------------------------------ the picture
        void Picture()
        {
            var l = Level;
            if (l.picture == null)
            {
                var i = Warn("The level has no picture, so the Hub's panel shows it without one. Frame the level in the Scene view and take one.", l);
                i.FixLabel = "Take Picture";
                i.Fix = () => LevelStarter.TakePicture(l);
                return;
            }
            string path = AssetDatabase.GetAssetPath(l.picture);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
            {
                Error("The picture " + l.picture.name + " must be a PNG or JPG file.", l.picture);
                return;
            }
            if (build == null || Lvl.Id.Length == 0 || !IdChars.IsMatch(Lvl.Id)) return;
            byte[] bytes;
            try { bytes = File.ReadAllBytes(Path.GetFullPath(path)); }
            catch (Exception e) { Error("The picture " + l.picture.name + " could not be read: " + e.Message, l.picture); return; }
            string rel = "levels/" + Lvl.Id + (ext == ".png" ? ".png" : ".jpg");
            build.AddFile(rel, bytes);
            Lvl.Picture = rel;
        }

        // ------------------------------------------------------------------------------------------ helpers
        static float[] V3(Vector3 v) => new[] { v.x, v.y, v.z };

        static float[] Rot(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (m < 1e-6f) return new float[] { 0, 0, 0, 1 };
            return new[] { q.x / m, q.y / m, q.z / m, q.w / m };
        }

        /// <summary>the object behind a levels.json path inside this level, such as nodes[3].colliders[0], or the TubeKit Level</summary>
        internal UnityEngine.Object Resolve(string path)
        {
            if (!string.IsNullOrEmpty(path) && path.StartsWith("nodes[", StringComparison.Ordinal))
            {
                int end = path.IndexOf(']');
                if (end > 6 && int.TryParse(path.Substring(6, end - 6), out int k) && k >= 0 && k < NodeObjects.Count) return NodeObjects[k];
            }
            return Level;
        }
    }
}
