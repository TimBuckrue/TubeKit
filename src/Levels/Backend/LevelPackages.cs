// Levels from an item package's levels.json (LevelReader), as TubeKit for Unity exports a level made in the editor.
// Each level becomes a LevelDefinition whose Build routine is TubeKit's own, and goes through ModLevels.Add: the same
// listing, loading, leaving, and failure rules as a level built in code (LevelBuilder, LevelTeardown).
//
// The build, one step per yield while the view is black:
//   1. the package's files, read on a worker since LoadPackage
//   2. every node: a GameObject under the level's root on the layer the player walks on, its mesh and materials (the
//      game's standard shader, GameMaterials), its colliders with its surface (LevelGame.SetSurface), its light. Every
//      mesh, texture, and material made is tracked by the build (LevelBuildContext.Track), so it is destroyed when
//      LevelTeardown says, and kept out of SceneAssets, which would destroy it at the scene's unload
//   3. the sun, the ambient light (with the base scene's light probes, so items and hands match the level), the sky
//      (the head camera's background), and the fog (a fog volume the game's FogManager keeps)
//   4. the player's start (LevelBuildContext.SetSpawn, which fails the build without ground), the VendO, and the box
//      outside which bullets vanish, widened to the level's colliders
// OnLeaving puts back what outlasts the scene: the head camera's background and the bullets' box.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal static class LevelPackages
    {
        /// <summary>the game's Environment layer: the player stands on it and bullets hit it</summary>
        internal const int EnvironmentLayer = 3;
        /// <summary>meters around the level's colliders that bullets still fly in</summary>
        internal const float BulletMargin = 50f;

        internal static LevelPackage Unavailable(TubeMod mod, ItemPackage pkg, string why)
        {
            string folder = pkg != null ? pkg.Folder : "";
            var lp = new LevelPackage(folder, new Feature("level file " + LevelReader.FileName, FeatureState.Unavailable, why));
            mod.Log.Error($"The levels of {(folder.Length > 0 ? folder : "the package")} could not be read: {why.TrimEnd('.')}.");
            return lp;
        }

        internal static LevelPackage Add(TubeMod mod, ModLevels levels, ItemPackage pkg)
        {
            if (pkg == null) return Unavailable(mod, null, "no item package was given");
            var st = pkg.State;
            if (st == null || st.Doc == null || !pkg.Status.IsAvailable)
                return Unavailable(mod, pkg, "the item package was not read" + (pkg.Status.Reason != null ? " (" + pkg.Status.Reason.TrimEnd('.') + ")" : ""));
            string file = Path.Combine(pkg.Folder, LevelReader.FileName);
            if (!File.Exists(file)) return Unavailable(mod, pkg, $"{pkg.Folder} has no {LevelReader.FileName}");
            string text;
            try { text = File.ReadAllText(file); }
            catch (Exception e) { return Unavailable(mod, pkg, $"{LevelReader.FileName} could not be read ({e.Message.TrimEnd('.')})"); }
            var doc = LevelReader.Read(text, st.Doc, rel =>
            {
                try
                {
                    var f = new FileInfo(Packages.FullPath(pkg.Folder, rel));
                    return f.Exists ? f.Length : -1;
                }
                catch (Exception) { return -1; }
            });
            if (doc.Error != null) return Unavailable(mod, pkg, doc.Error);
            var lp = new LevelPackage(pkg.Folder, new Feature("level file " + LevelReader.FileName, FeatureState.Available, ""))
            {
                FormatVersion = doc.Version,
            };
            string name = Path.GetFileName(pkg.Folder.TrimEnd('\\', '/'));
            foreach (var kv in doc.Skipped)
            {
                lp.SkippedMap[kv.Key] = kv.Value;
                mod.Log.Warning($"Level {kv.Key} of package {name} was left out: {kv.Value}");
            }
            foreach (var w in doc.Warnings) mod.Log.Warning($"Level file of package {name}: {w}");
            foreach (var l in doc.Levels)
            {
                var run = new Run { Mod = mod, Package = st, Level = l };
                var def = new LevelDefinition
                {
                    Id = l.Id,
                    Name = l.Name,
                    Description = l.Description,
                    GridDescription = l.GridDescription,
                    ThumbnailFile = l.Picture != null && !l.PictureMissing ? Packages.FullPath(pkg.Folder, l.Picture) : null,
                    DrawDistance = l.DrawDistance,
                    ReturnToHubButton = l.ReturnToHub,
                    Sound = l.Tail != null || l.Reverb != null || l.Ambience != null
                        ? new LevelSound { Tail = l.Tail, Reverb = l.Reverb, Ambience = l.Ambience }
                        : null,
                    ContentId = l.ContentId,
                    SceneGuid = l.SceneGuid,
                    Build = ctx => run.Build(ctx),
                    OnLeaving = h => run.Leave(),
                };
                lp.LevelList.Add(levels.Add(def));
            }
            string from = doc.Producer.Length > 0 ? ", written by " + doc.Producer : "";
            mod.Log.Info($"Level file of package {name}: {doc.Levels.Count} level(s) read, {doc.Skipped.Count} left out (format {doc.Version}{from}).");
            if (doc.Version > LevelReader.ReaderVersion)
                mod.Log.Info($"Level file of package {name} is level file format {doc.Version}. This TubeKit reads format {LevelReader.ReaderVersion}, so it ignores fields it does not know.");
            return lp;
        }

        static Vector3 V3(float[] a) => new Vector3(a[0], a[1], a[2]);
        static Quaternion Q(float[] a) => ItemBuilder.Norm(new Quaternion(a[0], a[1], a[2], a[3]));
        static Color C(float[] a) => new Color(a[0], a[1], a[2], a.Length > 3 ? a[3] : 1f);

        /// <summary>one level of a package: its build routine and what it puts back when the player leaves</summary>
        internal sealed class Run
        {
            internal TubeMod Mod;
            internal PackageState Package;
            internal LvlLevel Level;

            // what OnLeaving puts back: the camera and the bullets' box outlast the scene
            Camera head;
            bool cameraSet;
            CameraClearFlags clearWas;
            Color backgroundWas;
            UnityEngine.Object bulletHolder;
            Bounds? bulletsWas;

            ModLog Log => Mod.Log;
            string Label => Level.Name;

            internal IEnumerator Build(LevelBuildContext ctx)
            {
                cameraSet = false;
                bulletHolder = null;
                bulletsWas = null;
                var l = Level;

                // 0. the start and the VendO, in the build's first step, before anything yields: the moment a level built
                // in code sets its spawn point, while the base scene's objects have not run Start. A package level that
                // did this after waiting a few frames for its files left the player at the Indoor Range's own start
                // (0, 0, 2) every time, and its VendO came loose from its plug ("Unplugged" in the log). The coded
                // levels set their spawn here and keep it. LevelBuilder places the player again on the ground when the
                // build ends, as for every level.
                ctx.SetSpawn(V3(l.SpawnPos), Q(l.SpawnRot));
                if (l.VendoPos != null)
                {
                    string why = null;
                    try { why = LevelGame.MoveVendo(ctx.Scene, V3(l.VendoPos), Q(l.VendoRot)); }
                    catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
                    if (why != null) Log.Warning($"{Label}: the VendO stays where the base scene has it: {why}.");
                }

                // 1. the files
                var files = Package.Files;
                while (files != null && !files.IsCompleted) yield return null;
                Dictionary<string, byte[]> bytes;
                try { bytes = files != null ? files.Result : new Dictionary<string, byte[]>(); }
                catch (Exception e)
                {
                    ctx.Fail("reading the package's files", (e.InnerException ?? e).Message);
                    yield break;
                }
                if (GameMaterials.Standard(Mod) == null)
                {
                    ctx.Fail("making materials", "the game's standard shader is not loaded in this scene");
                    yield break;
                }

                // 2. the nodes
                var made = new List<GameObject>(l.Nodes.Count);
                var assets = new Assets(Mod, Package, ctx, bytes);
                int colliders = 0, lights = 0;
                Light sun = null;
                var unknownSurfaces = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < l.Nodes.Count; i++)
                {
                    var n = l.Nodes[i];
                    var go = new GameObject(n.Name) { layer = EnvironmentLayer };
                    go.transform.SetParent(n.Parent.HasValue ? made[n.Parent.Value].transform : ctx.Root, false);
                    go.transform.localPosition = V3(n.Pos);
                    go.transform.localRotation = Q(n.Rot);
                    go.transform.localScale = V3(n.Scale);
                    made.Add(go);
                    string what = $"{Label}: node {i} ({n.Name})";
                    if (n.Mesh.HasValue || n.Primitive != null)
                    {
                        var mesh = n.Mesh.HasValue ? assets.Mesh(n.Mesh.Value, false) : Primitives.Mesh(Primitives.Parse(n.Primitive) ?? PrimitiveType.Cube);
                        var mats = new Material[n.Materials.Count];
                        for (int k = 0; k < mats.Length; k++) mats[k] = assets.Material(n.Materials[k]);
                        if (assets.Failed != null) { ctx.Fail("making " + what, assets.Failed); yield break; }
                        ItemBuilder.AddRenderer(go, mesh, mats, n.CastShadows, what, Log);
                    }
                    foreach (var c in n.Colliders)
                    {
                        if (AddCollider(go, c, assets) != null) colliders++;
                        if (assets.Failed != null) { ctx.Fail("making " + what, assets.Failed); yield break; }
                    }
                    if (n.Colliders.Count > 0 && n.Surface != null && !LevelGame.SetSurface(go, n.Surface))
                        unknownSurfaces.Add(n.Surface);
                    if (n.Light != null)
                    {
                        var light = AddLight(go, n.Light);
                        if (light.type == LightType.Directional) sun = light;
                        else lights++;
                    }
                    if (ctx.TimeUp) yield return null;
                }
                foreach (var s in unknownSurfaces)
                    Log.WarningOnce("tubekit-level-surface:" + s, $"{Label}: the game has no surface {s}, so colliders of it hit as the game's default.");
                yield return null;

                // 3. light, sky, and fog
                Lighting(ctx, sun);
                yield return null;

                // 4. the bullets
                Bullets(ctx);
                Log.Verbose($"{Label}: {made.Count} nodes, {colliders} colliders, {lights} lights{(sun != null ? " and a sun" : "")}, {assets.Count} assets made");
            }

            static Collider AddCollider(GameObject go, LvlCollider c, Assets assets)
            {
                switch (c.Shape)
                {
                    case "sphere":
                        var s = go.AddComponent<SphereCollider>(); s.center = V3(c.Center); s.radius = c.Radius; return s;
                    case "capsule":
                        var k = go.AddComponent<CapsuleCollider>(); k.center = V3(c.Center); k.radius = c.Radius; k.height = c.Height; k.direction = c.Axis; return k;
                    case "convexMesh":
                    case "mesh":
                        var mesh = assets.Mesh(c.Mesh.Value, true);
                        if (mesh == null) return null;
                        var m = go.AddComponent<MeshCollider>();
                        m.convex = c.Shape == "convexMesh";
                        m.sharedMesh = mesh;
                        return m;
                    default:
                        var b = go.AddComponent<BoxCollider>(); b.center = V3(c.Center); b.size = V3(c.Size); return b;
                }
            }

            static Light AddLight(GameObject go, LvlLight l)
            {
                var light = go.AddComponent<Light>();
                light.type = l.Type == "directional" ? LightType.Directional : l.Type == "spot" ? LightType.Spot : LightType.Point;
                light.color = new Color(l.Color[0], l.Color[1], l.Color[2], 1f);
                light.intensity = l.Intensity;
                if (light.type != LightType.Directional) light.range = l.Range;
                if (light.type == LightType.Spot)
                {
                    light.spotAngle = l.SpotAngle;
                    light.innerSpotAngle = l.InnerAngle ?? l.SpotAngle * 0.6f;
                }
                // the game's shaders have no shadow pass: a light casts none
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
                return light;
            }

            /// <summary>the level's sun, ambient light, sky, and fog. The base scene's lighting was saved before the build (LevelBuilder)</summary>
            void Lighting(LevelBuildContext ctx, Light sun)
            {
                var l = Level;
                if (sun != null) RenderSettings.sun = sun;
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                if (l.Ambient != null)
                {
                    var c = C(l.Ambient);
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = c * l.AmbientIntensity;
                    RenderSettings.ambientIntensity = 1f;
                    var sh = new SphericalHarmonicsL2();
                    // color × intensity, then to linear, as the editor's Flat ambient light (LevelRules.AmbientLinear)
                    var lin = LevelRules.AmbientLinear(l.Ambient, l.AmbientIntensity);
                    sh.AddAmbientLight(linear ? new Color(lin[0], lin[1], lin[2], 1f) : c * l.AmbientIntensity);
                    RenderSettings.ambientProbe = sh;
                    // items, hands, and the VendO are lit by the base scene's light probes: they take the level's light
                    try
                    {
                        var probes = LightmapSettings.lightProbes;
                        if (probes != null && probes.count > 0)
                        {
                            var all = new SphericalHarmonicsL2[probes.count];
                            for (int i = 0; i < all.Length; i++) all[i] = sh;
                            probes.bakedProbes = all;
                        }
                    }
                    catch (Exception e) { Log.Warning($"{Label}: the light probes could not take the level's ambient light: {e.Message}"); }
                }
                if (l.Sky != null)
                {
                    head = ctx.HeadCamera;
                    if (head == null) Log.Warning($"{Label}: there is no head camera, so the sky stays the base scene's.");
                    else
                    {
                        clearWas = head.clearFlags;
                        backgroundWas = head.backgroundColor;
                        cameraSet = true;
                        head.clearFlags = CameraClearFlags.SolidColor;
                        head.backgroundColor = C(l.Sky);
                        RenderSettings.skybox = null;
                    }
                }
                if (l.FogColor != null)
                {
                    var c = C(l.FogColor);
                    RenderSettings.fog = l.FogDensity > 0f;
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                    RenderSettings.fogColor = c;
                    RenderSettings.fogDensity = l.FogDensity;
                    try { LevelGame.AddFog(ctx.Root, c, l.FogDensity); }
                    catch (Exception e) { Log.Warning($"{Label}: the game's fog could not be set, so the fog may not show ({e.GetType().Name}: {e.Message})."); }
                }
            }

            /// <summary>bullets vanish outside the base scene's box: it grows to hold the level's colliders</summary>
            void Bullets(LevelBuildContext ctx)
            {
                try
                {
                    Physics.SyncTransforms();
                    bool any = false;
                    var b = new Bounds();
                    foreach (var c in ctx.Root.GetComponentsInChildren<Collider>())
                    {
                        if (c == null || !c.enabled) continue;
                        if (!any) { b = c.bounds; any = true; }
                        else b.Encapsulate(c.bounds);
                    }
                    if (!any) return;
                    var was = LevelGame.ProjectileBounds(ctx.Scene, out var holder);
                    if (holder == null || !was.HasValue)
                    {
                        Log.Verbose($"{Label}: the base scene has no box for bullets, so none was widened");
                        return;
                    }
                    b.Expand(BulletMargin * 2f);
                    var wide = was.Value;
                    wide.Encapsulate(b);
                    if (wide == was.Value) return;
                    bulletHolder = holder;
                    bulletsWas = was;
                    LevelGame.SetProjectileBounds(holder, wide);
                    Log.Verbose($"{Label}: bullets fly in {wide.size} around {wide.center} (the base scene's box was {was.Value.size})");
                }
                catch (Exception e) { Log.Warning($"{Label}: the box where bullets fly could not be widened, so shots far out may vanish ({e.GetType().Name}: {e.Message})."); }
            }

            /// <summary>OnLeaving: the head camera's background and the bullets' box outlast the scene</summary>
            internal void Leave()
            {
                if (cameraSet)
                {
                    cameraSet = false;
                    try
                    {
                        if (head != null)
                        {
                            head.clearFlags = clearWas;
                            head.backgroundColor = backgroundWas;
                        }
                    }
                    catch (Exception e) { Log.Warning($"{Label}: the head camera's sky could not be put back: {e.Message}"); }
                }
                if (bulletsWas.HasValue)
                {
                    var was = bulletsWas.Value;
                    bulletsWas = null;
                    try { LevelGame.SetProjectileBounds(bulletHolder, was); }
                    catch (Exception e) { Log.Warning($"{Label}: the box where bullets fly could not be put back: {e.Message}"); }
                    bulletHolder = null;
                }
            }
        }

        /// <summary>
        /// the meshes, textures, and materials of one build, each made once and tracked by the build, never by
        /// SceneAssets. Failed holds the first reason one could not be made
        /// </summary>
        sealed class Assets
        {
            readonly TubeMod mod;
            readonly PackageState st;
            readonly LevelBuildContext ctx;
            readonly Dictionary<string, byte[]> files;
            readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>(), readable = new Dictionary<int, Mesh>();
            readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            internal string Failed;
            internal int Count;

            internal Assets(TubeMod mod, PackageState st, LevelBuildContext ctx, Dictionary<string, byte[]> files)
            {
                this.mod = mod;
                this.st = st;
                this.ctx = ctx;
                this.files = files;
            }

            T Keep<T>(T asset) where T : UnityEngine.Object
            {
                if (asset == null) return null;
                Count++;
                return ctx.Track(asset);
            }

            internal Mesh Mesh(int id, bool forCollider)
            {
                var dict = forCollider ? readable : meshes;
                if (dict.TryGetValue(id, out var have)) return have;
                var m = st.Doc.Mesh(id);
                if (!files.TryGetValue(PackageReader.MeshFile, out var bin)) { Failed = Failed ?? PackageReader.MeshFile + " is missing"; return null; }
                if (m.Off + m.Len > bin.Length) { Failed = Failed ?? $"mesh {m.Id} reaches past the end of {PackageReader.MeshFile}"; return null; }
                var blob = new byte[m.Len];
                Buffer.BlockCopy(bin, (int)m.Off, blob, 0, (int)m.Len);
                var layout = new MeshLayout { Name = m.Name, Vertices = m.V, Indices = m.I, Flags = m.Flags, Bounds = m.Bounds };
                foreach (var s in m.Sub) layout.Submeshes.Add(new[] { s[0], s[1] });
                // a mesh collider reads the mesh's data, so its copy stays readable
                var mesh = Keep(mod.Import.Mesh(blob, layout, forCollider));
                if (mesh == null) Failed = Failed ?? $"mesh {m.Id} ({m.Name}) could not be read";
                dict[id] = mesh;
                return mesh;
            }

            Texture2D Texture(string file)
            {
                if (file == null) return null;
                if (textures.TryGetValue(file, out var have)) return have;
                Texture2D tex = null;
                if (!files.TryGetValue(file, out var b)) Failed = Failed ?? "the texture " + file + " is missing";
                else
                {
                    tex = Keep(mod.Import.Texture(b, Path.GetFileNameWithoutExtension(file)));
                    if (tex == null) Failed = Failed ?? "the texture " + file + " could not be read";
                }
                textures[file] = tex;
                return tex;
            }

            internal Material Material(string id)
            {
                if (materials.TryGetValue(id, out var have)) return have;
                var m = st.Doc.Material(id);
                var d = new MaterialDescription
                {
                    Name = m.Id,
                    BaseMap = Texture(m.Base),
                    NormalMap = Texture(m.Normal),
                    PackedMap = Texture(m.Packed),
                    EmissionMap = Texture(m.EmissionMap),
                    Color = C(m.Color),
                    NormalScale = m.NormalScale,
                    Roughness = m.Roughness,
                    Metal = m.Metal,
                    Emission = new Color(m.Emission[0], m.Emission[1], m.Emission[2], 1f),
                    Cutout = m.Cutout,
                    TwoSided = m.TwoSided,
                    Blend = m.Blend == "additive" ? MaterialBlend.Additive : m.Blend == "transparent" ? MaterialBlend.Transparent : MaterialBlend.Opaque,
                    Tiling = new Vector2(m.Tiling[0], m.Tiling[1]),
                    Offset = new Vector2(m.Offset[0], m.Offset[1]),
                };
                Material mat;
                // kept out of SceneAssets: the level's teardown destroys it, after the next scene has loaded
                using (SceneAssets.Untracked()) mat = Keep(GameMaterials.Make(mod, d));
                if (mat == null) Failed = Failed ?? "the material " + id + " could not be made: the game's standard shader is not loaded";
                materials[id] = mat;
                return mat;
            }
        }
    }
}
