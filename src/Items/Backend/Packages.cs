// Item packages at run time: LoadPackage reads and checks items.json at once (PackageReader, Unity-free), starts reading
// the binary files on a worker, and makes the VendO definitions. PackageItem.Spec makes the Unity objects on the main
// thread, once per item and scene, through the Import module (meshes, textures), GameMaterial, and LoadWav.
// No game type is named here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Backend
{
    internal sealed class PackageState
    {
        internal TubeMod Mod;
        internal string Folder;
        internal PkgDoc Doc;
        internal ItemPackage Package;
        internal Task<Dictionary<string, byte[]>> Files;
        internal readonly Dictionary<int, SceneCache> Scenes = new Dictionary<int, SceneCache>();

        internal sealed class SceneCache
        {
            internal readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            internal readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
            internal readonly Dictionary<int, Mesh> Readable = new Dictionary<int, Mesh>();
            internal readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            internal readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            internal readonly Dictionary<string, ItemSpec> Specs = new Dictionary<string, ItemSpec>(StringComparer.Ordinal);
        }

        /// <summary>meshes and materials kept for the session (a round's prefab outlives every scene)</summary>
        internal readonly SceneCache Session = new SceneCache();
        /// <summary>a round node's mesh with the node's transform baked in, by item and node, kept with the package</summary>
        internal readonly Dictionary<string, Mesh> Baked = new Dictionary<string, Mesh>(StringComparer.Ordinal);
    }

    internal static class Packages
    {
        static readonly List<PackageState> all = new List<PackageState>();

        internal static void ForgetScene(Scene scene)
        {
            lock (all)
                foreach (var p in all) p.Scenes.Remove(scene.handle);
        }

        internal static string FullPath(string folder, string rel) => Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>the content ID of a mod's package item by its ID, from any package the mod loaded, or null (sound replacements' own:&lt;id&gt;)</summary>
        internal static string OwnItemContentId(TubeMod mod, string id)
        {
            if (mod == null || string.IsNullOrEmpty(id)) return null;
            lock (all)
                foreach (var p in all)
                {
                    if (p.Mod != mod || p.Package == null) continue;
                    var it = p.Package.Item(id);
                    if (it != null && it.ContentId != null) return it.ContentId;
                }
            return null;
        }

        // ------------------------------------------------------------------------------------------ loading
        internal static ItemPackage Load(TubeMod mod, string folder)
        {
            string asked = folder ?? "";
            string full;
            try { full = Path.GetFullPath(Path.IsPathRooted(asked) ? asked : mod.Paths.InPlugin(asked)); }
            catch (Exception e) { return Unavailable(mod, asked, $"the package folder {asked} is not a valid path ({e.Message})"); }
            var status = new Feature("item package " + Path.GetFileName(full.TrimEnd('\\', '/')), FeatureState.Waiting, "reading");
            var pkg = new ItemPackage(full, status);
            var st = new PackageState { Mod = mod, Folder = full, Package = pkg };
            pkg.State = st;
            string json = Path.Combine(full, "items.json");
            if (!Directory.Exists(full)) return Fail(mod, pkg, $"the folder {full} does not exist");
            if (!File.Exists(json)) return Fail(mod, pkg, $"{full} has no items.json");
            string text;
            try { text = File.ReadAllText(json); }
            catch (Exception e) { return Fail(mod, pkg, $"items.json could not be read ({e.Message})"); }
            var doc = PackageReader.Read(text, rel =>
            {
                try
                {
                    var f = new FileInfo(FullPath(full, rel));
                    return f.Exists ? f.Length : -1;
                }
                catch (Exception) { return -1; }
            });
            st.Doc = doc;
            pkg.FormatVersion = doc.Version;
            if (doc.Error != null) return Fail(mod, pkg, doc.Error);
            foreach (var kv in doc.Skipped) pkg.SkippedMap[kv.Key] = kv.Value;
            foreach (var it in doc.Items)
            {
                var kind = KindOf(it.Kind);
                var pi = new PackageItem(it.Id, kind, it.Name) { ContentId = it.ContentId ?? mod.ContentId("Item", it.Id) };
                pi.TemplateId = it.Round?.Template ?? it.Magazine?.Template ?? it.Firearm?.Template ?? it.Gloves?.Template ?? it.Melee?.Template ?? it.MuzzleDevice?.Template;
                pi.Package = st;
                pi.Data = it;
                pkg.ItemList.Add(pi);
            }
            if (!TubeFeatures.Items.IsAvailable)
            {
                status.SetUnavailable(ItemsModule.Reason());
                mod.Log.Warning($"Item package {full}: its items cannot be built, because {ItemsModule.Reason()}.");
            }
            else status.SetAvailable();
            // the binary files, on a worker
            var names = new List<string>();
            if (doc.Meshes.Count > 0) names.Add(PackageReader.MeshFile);
            foreach (var m in doc.Materials) foreach (var f in new[] { m.Base, m.Normal, m.Packed, m.EmissionMap }) if (f != null && !names.Contains(f)) names.Add(f);
            foreach (var s in doc.Sounds) if (!names.Contains(s.File)) names.Add(s.File);
            foreach (var it in doc.Items)
                foreach (var n in it.Nodes)
                    foreach (var f in new[] { n.Reflex?.Reticle, n.Scope?.Reticle }) if (f != null && !names.Contains(f)) names.Add(f);
            foreach (var it in doc.Items)
                if (it.Gloves != null)
                    foreach (var f in new[] { it.Gloves.Base, it.Gloves.Normal, it.Gloves.Packed }) if (f != null && !names.Contains(f)) names.Add(f);
            foreach (var s in doc.Skins)
                foreach (var m in s.Materials)
                    foreach (var f in new[] { m.Base, m.Normal, m.Packed }) if (f != null && !names.Contains(f)) names.Add(f);
            foreach (var kv in doc.SkippedSkins) pkg.SkippedSkinMap[kv.Key] = kv.Value;
            foreach (var s in doc.Skins)
            {
                var ms = new List<string>();
                foreach (var m in s.Materials) ms.Add(m.Material);
                pkg.SkinList.Add(new PackageSkin(s.Id, s.Name, s.Items, ms));
            }
            st.Files = Task.Run(() =>
            {
                var d = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                foreach (var n in names)
                {
                    var p = FullPath(full, n);
                    if (File.Exists(p)) d[n] = File.ReadAllBytes(p);
                }
                return d;
            });
            // calibers and fits of the package's own, then its template items: made and registered at the next pass
            if (TubeFeatures.Items.IsAvailable)
            {
                foreach (var d in doc.Definitions) TemplateOwn.Add(mod, st, d);
                foreach (var pi in pkg.ItemList)
                    if (pi.TemplateId != null) TemplateDefs.Add(mod, pi);
            }
            foreach (var pi in pkg.ItemList)
                if (pi.Data.Vendo != null) pi.Vendo = VendoDefinition(mod, st, pi);
            // skins on the game's items: put on when the game's content is up (SkinRegistry)
            for (int i = 0; i < doc.Skins.Count; i++) SkinRegistry.Add(mod, st, doc.Skins[i], pkg.SkinList[i]);
            lock (all) all.Add(st);
            // one line, then one per skip and warning
            string from = doc.Producer.Length > 0 ? ", written by " + doc.Producer : "";
            string skins = doc.Skins.Count + doc.SkippedSkins.Count > 0 ? $", {doc.Skins.Count} skin(s) read, {doc.SkippedSkins.Count} skipped" : "";
            mod.Log.Info($"Item package {Path.GetFileName(full)}: {pkg.ItemList.Count} item(s) read, {doc.Skipped.Count} skipped{skins} (format {doc.Version}{from}).");
            if (doc.Version > PackageReader.ReaderVersion)
                mod.Log.Info($"Item package {Path.GetFileName(full)} is item package format {doc.Version}. This TubeKit reads format {PackageReader.ReaderVersion}, so it skips kinds it does not know and ignores fields it does not know.");
            foreach (var kv in doc.Skipped) mod.Log.Warning($"Item package {Path.GetFileName(full)}: item {kv.Key} skipped: {kv.Value}");
            foreach (var kv in doc.SkippedSkins) mod.Log.Warning($"Item package {Path.GetFileName(full)}: skin {kv.Key} skipped: {kv.Value}");
            foreach (var w in doc.Warnings) mod.Log.Warning($"Item package {Path.GetFileName(full)}: {w}");
            if (doc.Source.Length > 0) mod.Log.Verbose($"Item package {Path.GetFileName(full)}: converted from {doc.Source}");
            return pkg;
        }

        internal static ItemKind KindOf(string kind)
        {
            switch (kind)
            {
                case "attachment": return ItemKind.Attachment;
                case "round": return ItemKind.Round;
                case "magazine": return ItemKind.Magazine;
                case "firearm_from_template": return ItemKind.FirearmFromTemplate;
                case "gloves": return ItemKind.Gloves;
                case "melee": return ItemKind.Melee;
                case "muzzleDevice": return ItemKind.MuzzleDevice;
                default: return ItemKind.Prop;
            }
        }

        static ItemPackage Unavailable(TubeMod mod, string folder, string why)
        {
            var pkg = new ItemPackage(folder, new Feature("item package " + folder, FeatureState.Unavailable, why));
            mod.Log.Error($"Item package {folder} could not be read: {why}.");
            return pkg;
        }

        static ItemPackage Fail(TubeMod mod, ItemPackage pkg, string why)
        {
            why = why.TrimEnd('.');
            pkg.Status.SetUnavailable(why);
            mod.Log.Error($"Item package {pkg.Folder} could not be read: {why}.");
            return pkg;
        }

        // ------------------------------------------------------------------------------------------ specs
        /// <summary>the item's spec for the active scene, made once; null with one warning (and the reason in Why)</summary>
        internal static ItemSpec Spec(PackageItem pi)
        {
            var st = pi.Package;
            var mod = st.Mod;
            string what = $"Item {pi.Id} of package {Path.GetFileName(st.Folder)}";
            if (!TubeFeatures.Items.IsAvailable) return NoSpec(pi, what, ItemsModule.Reason());
            if (!st.Package.Status.IsAvailable) return NoSpec(pi, what, "the package was not read: " + st.Package.Status.Reason);
            if (!TubeGame.IsMainThread) return NoSpec(pi, what, "Spec was called off the main thread");
            var scene = SceneManager.GetActiveScene();
            if (!st.Scenes.TryGetValue(scene.handle, out var cache)) st.Scenes[scene.handle] = cache = new PackageState.SceneCache();
            if (cache.Specs.TryGetValue(pi.Id, out var have)) return have;
            Dictionary<string, byte[]> files;
            try { files = st.Files.Result; }
            catch (Exception e) { return NoSpec(pi, what, "its files could not be read (" + (e.InnerException ?? e).Message + ")"); }
            try
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                var spec = Make(mod, st, cache, pi.Data, files);
                // once per item and scene: its meshes, materials, and textures. The VendO pictures drawn ahead of time pay it
                KitLog.Detail($"items: the spec of {pi.Id} made for scene {scene.name} in {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:F1} ms");
                cache.Specs[pi.Id] = spec;
                pi.Why = null;
                return spec;
            }
            catch (SpecFailure f) { return NoSpec(pi, what, f.Message); }
        }

        static ItemSpec NoSpec(PackageItem pi, string what, string why)
        {
            pi.Why = why;
            pi.Package.Mod.Log.WarningOnce("tk-spec:" + pi.Package.Folder + ":" + pi.Id + ":" + why, $"{what} cannot be built: {why}.");
            return null;
        }

        sealed class SpecFailure : Exception { internal SpecFailure(string m) : base(m) { } }

        static ItemSpec Make(TubeMod mod, PackageState st, PackageState.SceneCache cache, PkgItem it, Dictionary<string, byte[]> files)
        {
            var doc = st.Doc;
            var spec = new ItemSpec
            {
                Name = it.Name,
                MassKg = it.Mass,
                RecoilMassKg = it.RecoilMass,
                Drag = it.Drag,
                AngularDrag = it.AngularDrag,
                UseGravity = it.Gravity,
                Kinematic = it.Kinematic,
                Grab = null,
                HandShapes = it.HandShapes.Count > 0 ? it.HandShapes : null,
            };
            foreach (var n in it.Nodes)
            {
                var node = new ItemNode
                {
                    Name = n.Name,
                    Parent = n.Parent,
                    Position = V3(n.Pos),
                    Rotation = Q(n.Rot),
                    Scale = V3(n.Scale),
                    CastShadows = n.CastShadows,
                    Role = n.Role,
                    ShowWhen = n.ShowWhen,
                };
                if (n.Mesh.HasValue || n.Primitive != null)
                {
                    // a sight's lens is read back to give it its node's scale (AttachmentParts.Lens)
                    bool lens = n.Reflex != null || n.Scope != null || it.Nodes.Exists(x => x.Scope != null && x.Scope.Objective == n.Name);
                    node.Mesh = n.Mesh.HasValue ? MeshOf(mod, st, cache, doc.Mesh(n.Mesh.Value), files, lens)
                                                : Primitives.Mesh(Primitives.Parse(n.Primitive) ?? PrimitiveType.Cube);
                    if (node.Mesh == null) throw new SpecFailure("Unity has no built-in " + n.Primitive);
                    var mats = new Material[n.Materials.Count];
                    for (int k = 0; k < mats.Length; k++) mats[k] = MaterialOf(mod, st, cache, doc.Material(n.Materials[k]), files);
                    node.Materials = mats;
                }
                else if (n.GamePart != null) node.GamePart = GameParts.Resolve(mod, it, n);
                if (n.Light != null)
                {
                    var l = n.Light;
                    node.Light = new ItemLight
                    {
                        Type = l.Type == "point" ? LightType.Point : LightType.Spot,
                        Color = new Color(l.Color[0], l.Color[1], l.Color[2], 1f),
                        Intensity = l.Intensity,
                        Range = l.Range,
                        SpotAngle = l.SpotAngle,
                        InnerSpotAngle = l.InnerAngle,
                        Shadows = l.Shadows,
                    };
                }
                Parts(mod, st, cache, n, node, files);
                foreach (var c in n.Colliders)
                {
                    var ic = new ItemCollider
                    {
                        Center = V3(c.Center),
                        Surface = c.Surface,
                        Radius = c.Radius,
                        Height = c.Height,
                        Axis = c.Axis,
                    };
                    switch (c.Shape)
                    {
                        case "sphere": ic.Shape = ColliderShape.Sphere; break;
                        case "capsule": ic.Shape = ColliderShape.Capsule; break;
                        case "convexMesh": ic.Shape = ColliderShape.ConvexMesh; ic.Mesh = MeshOf(mod, st, cache, doc.Mesh(c.Mesh.Value), files, true); break;
                        default: ic.Shape = ColliderShape.Box; ic.Size = V3(c.Size); break;
                    }
                    node.Colliders.Add(ic);
                }
                spec.Nodes.Add(node);
            }
            if (it.Grab != null)
            {
                spec.Grab = new GrabSpec
                {
                    DistanceGrab = it.Grab.Distance,
                    DistanceGrabWhileKinematic = it.Grab.DistanceWhileKinematic,
                    TwoHanded = it.Grab.TwoHanded,
                    GrabVolume = it.Grab.Volume,
                    PullToPalm = it.Grab.PullToPalm,
                };
                foreach (var g in it.Grab.Points)
                    spec.Grab.GrabPoints.Add(new GrabPointSpec
                    {
                        Name = g.Name,
                        Node = g.Node,
                        Position = V3(g.Pos),
                        Rotation = Q(g.Rot),
                        CopyFrom = g.CopyFrom,
                        CopyGrabPoint = g.CopyPoint,
                        Shape = g.Shape == "edge" ? GrabShape.Edge : GrabShape.Point,
                        EdgeLength = g.EdgeLength,
                        Slide = g.Slide,
                        Hands = g.Hands == "left" ? HandSide.Left : g.Hands == "right" ? HandSide.Right : HandSide.Both,
                        DistanceMultiplier = g.DistanceMultiplier,
                        NearOnly = g.NearOnly,
                        CopiesAround = g.CopiesAround,
                        CopiesAxis = V3(g.CopiesAxis),
                    });
            }
            if (it.Attachment != null)
            {
                var a = it.Attachment;
                spec.Attachment = new AttachmentSpec
                {
                    Kind = a.Kind == "laserlight" ? AttachmentKind.LaserLight : a.Kind == "optic" ? AttachmentKind.Optic : a.Kind == "grip" ? AttachmentKind.Grip
                         : a.Kind == "muzzle" ? AttachmentKind.Muzzle : AttachmentKind.Other,
                    Mounts = new List<string>(a.Mounts),
                    RailFootprint = a.RailFootprint != null ? new Vector2(a.RailFootprint[0], a.RailFootprint[1]) : (Vector2?)null,
                    AllowDirectGrab = a.AllowDirectGrab,
                    RailSoundsFrom = a.RailSoundsFrom,
                };
            }
            foreach (var kv in it.Sounds)
                spec.Sounds[kv.Key] = ClipOf(mod, st, cache, doc.Sound(kv.Value), files);
            foreach (var t in it.Toggles)
                spec.Toggles.Add(new ItemToggle
                {
                    Name = t.Name,
                    Button = t.Button == "primary" ? ItemButton.Primary : t.Button == "trigger" ? ItemButton.Trigger : ItemButton.Secondary,
                    On = t.On,
                    WhileAttached = t.WhileAttached,
                    MaxPressSeconds = t.MaxPress,
                    SoundOn = t.SoundOn != null ? ClipOf(mod, st, cache, doc.Sound(t.SoundOn), files) : null,
                    SoundOff = t.SoundOff != null ? ClipOf(mod, st, cache, doc.Sound(t.SoundOff), files) : null,
                });
            return spec;
        }

        /// <summary>format 6: the node's laser, sight, scope, or mount as the code's types</summary>
        static void Parts(TubeMod mod, PackageState st, PackageState.SceneCache cache, PkgNode n, ItemNode node, Dictionary<string, byte[]> files)
        {
            if (n.Laser != null)
                node.Laser = new ItemLaser
                {
                    CopyFrom = n.Laser.CopyFrom,
                    Color = n.Laser.Color != null ? new Color(n.Laser.Color[0], n.Laser.Color[1], n.Laser.Color[2], n.Laser.Color[3]) : (Color?)null,
                    Range = n.Laser.Range,
                    On = n.Laser.On,
                };
            if (n.Reflex != null)
            {
                var r = n.Reflex;
                node.ReflexSight = new ItemReflexSight
                {
                    CopyFrom = r.CopyFrom,
                    Holographic = r.Holographic,
                    Distance = r.Distance,
                    Reticle = TextureOf(mod, st, cache, r.Reticle, files),
                    ReticleSize = r.ReticleSize,
                    Colors = r.Colors?.Select(c => new Color(c[0], c[1], c[2], c[3])).ToList(),
                    Brightness = r.Brightness != null ? new List<float>(r.Brightness) : null,
                };
            }
            if (n.Scope != null)
            {
                var s = n.Scope;
                node.Scope = new ItemScope
                {
                    CopyFrom = s.CopyFrom,
                    Objective = s.Objective,
                    MinZoom = s.Zoom?[0],
                    MaxZoom = s.Zoom?[1],
                    FieldOfView = s.FieldOfView,
                    Ring = s.Ring,
                    RingTurn = s.RingTurn,
                    Reticle = TextureOf(mod, st, cache, s.Reticle, files),
                    ReticleSize = s.ReticleSize,
                };
            }
            if (n.Mount != null) node.Mount = new ItemMount { Type = n.Mount.Type, Length = n.Mount.Length };
        }

        static Vector3 V3(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        static Quaternion Q(float[] a) => a != null && a.Length >= 4 ? new Quaternion(a[0], a[1], a[2], a[3]) : Quaternion.identity;

        static Mesh MeshOf(TubeMod mod, PackageState st, PackageState.SceneCache cache, PkgMesh m, Dictionary<string, byte[]> files, bool readable)
        {
            var dict = readable ? cache.Readable : cache.Meshes;
            if (dict.TryGetValue(m.Id, out var have) && have != null) return have;
            if (!files.TryGetValue(PackageReader.MeshFile, out var bin)) throw new SpecFailure(PackageReader.MeshFile + " is missing");
            if (m.Off + m.Len > bin.Length) throw new SpecFailure($"mesh {m.Id} reaches past the end of {PackageReader.MeshFile}");
            var blob = new byte[m.Len];
            Buffer.BlockCopy(bin, (int)m.Off, blob, 0, (int)m.Len);
            var layout = new MeshLayout { Name = m.Name, Vertices = m.V, Indices = m.I, Flags = m.Flags, Bounds = m.Bounds };
            foreach (var s in m.Sub) layout.Submeshes.Add(new[] { s[0], s[1] });
            var mesh = mod.Import.Mesh(blob, layout, readable);
            if (mesh == null) throw new SpecFailure($"mesh {m.Id} ({m.Name}) could not be read");
            SceneAssets.Track(mesh);
            dict[m.Id] = mesh;
            return mesh;
        }

        static Texture2D TextureOf(TubeMod mod, PackageState st, PackageState.SceneCache cache, string file, Dictionary<string, byte[]> files)
        {
            if (file == null) return null;
            if (cache.Textures.TryGetValue(file, out var have) && have != null) return have;
            if (!files.TryGetValue(file, out var bytes)) throw new SpecFailure("the texture " + file + " is missing");
            var tex = mod.Import.Texture(bytes, Path.GetFileNameWithoutExtension(file));
            if (tex == null) throw new SpecFailure("the texture " + file + " could not be read");
            SceneAssets.Track(tex);
            cache.Textures[file] = tex;
            return tex;
        }

        static Material MaterialOf(TubeMod mod, PackageState st, PackageState.SceneCache cache, PkgMaterial m, Dictionary<string, byte[]> files)
        {
            if (cache.Materials.TryGetValue(m.Id, out var have) && have != null) return have;
            var d = new MaterialDescription
            {
                Name = m.Id,
                BaseMap = TextureOf(mod, st, cache, m.Base, files),
                NormalMap = TextureOf(mod, st, cache, m.Normal, files),
                PackedMap = TextureOf(mod, st, cache, m.Packed, files),
                EmissionMap = TextureOf(mod, st, cache, m.EmissionMap, files),
                Color = new Color(m.Color[0], m.Color[1], m.Color[2], m.Color[3]),
                NormalScale = m.NormalScale,
                Roughness = m.Roughness,
                Metal = m.Metal,
                Emission = new Color(m.Emission[0], m.Emission[1], m.Emission[2], 1f),
                Cutout = m.Cutout,
                TwoSided = m.TwoSided,
                Blend = GameMaterials.BlendOf(m),
                VertexColors = m.VertexColors,
                DecalOrder = m.Decal,
                Particle = m.Particle,
                Tiling = new Vector2(m.Tiling[0], m.Tiling[1]),
                Offset = new Vector2(m.Offset[0], m.Offset[1]),
            };
            var mat = GameMaterials.Make(mod, d);
            if (mat == null) throw new SpecFailure("the game's standard shader is not loaded in this scene");
            cache.Materials[m.Id] = mat;
            return mat;
        }

        static AudioClip ClipOf(TubeMod mod, PackageState st, PackageState.SceneCache cache, PkgSound s, Dictionary<string, byte[]> files)
        {
            if (cache.Clips.TryGetValue(s.Id, out var have) && have != null) return have;
            if (!files.TryGetValue(s.File, out var bytes)) throw new SpecFailure("the sound " + s.File + " is missing");
            var clip = ItemAudio.Clip(bytes, s.Id, out var why);
            if (clip == null) throw new SpecFailure("the sound " + s.File + " could not be read: " + why);
            SceneAssets.Track(clip);
            cache.Clips[s.Id] = clip;
            return clip;
        }

        // ------------------------------------------------------------------------------------------ session parts
        internal sealed class SessionPart
        {
            internal string Name;
            internal Mesh Mesh;
            internal Material Material;
            internal bool Shadows;
        }

        /// <summary>
        /// the named nodes' meshes and first materials, made once and kept for the session (not tracked by a scene), for
        /// a round's prefab. A round's parts are drawn at the round's origin, so each node's transform (its parents'
        /// included) is baked into a copy of its mesh, made once per package. Null with the reason while the files are
        /// being read or the game's shader is not loaded. fatal: the reason will not go away (a mesh that cannot be read)
        /// </summary>
        internal static List<SessionPart> SessionParts(PackageItem pi, IList<string> names, out string why, out bool fatal)
        {
            why = null;
            fatal = false;
            var st = pi.Package;
            if (st == null || st.Doc == null) { why = "the package was not read"; fatal = true; return null; }
            if (!TubeGame.IsMainThread) { why = "it was asked off the main thread"; return null; }
            if (st.Files == null || !st.Files.IsCompleted) { why = "its files are still being read"; return null; }
            Dictionary<string, byte[]> files;
            try { files = st.Files.Result; }
            catch (Exception e) { why = "its files could not be read (" + (e.InnerException ?? e).Message + ")"; fatal = true; return null; }
            var outp = new List<SessionPart>();
            using (SceneAssets.Untracked())
            {
                try
                {
                    foreach (var name in names)
                    {
                        var n = pi.Data.Nodes.Find(x => x.Name == name);
                        if (n == null) continue;
                        var m = NodeMatrix(pi.Data, n);
                        bool identity = m == Matrix4x4.identity;
                        Mesh mesh;
                        string key = pi.Id + "/" + n.Name;
                        if (!identity && st.Baked.TryGetValue(key, out var baked) && baked != null) mesh = baked;
                        else
                        {
                            Mesh src = n.Mesh.HasValue ? MeshOf(st.Mod, st, st.Session, st.Doc.Mesh(n.Mesh.Value), files, !identity)
                                                       : Primitives.Mesh(Primitives.Parse(n.Primitive) ?? PrimitiveType.Cube);
                            if (src == null) continue;
                            if (identity) mesh = src;
                            else
                            {
                                if (!src.isReadable)
                                {
                                    fatal = true;
                                    throw new SpecFailure("the mesh of node " + n.Name + " cannot be read, so its place on the round cannot be baked into it. Give the node no transform of its own");
                                }
                                mesh = Bake(src, m, key);
                                st.Baked[key] = mesh;
                            }
                        }
                        mesh.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                        var mat = n.Materials.Count > 0 ? MaterialOf(st.Mod, st, st.Session, st.Doc.Material(n.Materials[0]), files) : null;
                        if (mat != null) mat.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                        outp.Add(new SessionPart { Name = n.Name, Mesh = mesh, Material = mat, Shadows = n.CastShadows });
                    }
                }
                catch (SpecFailure f) { why = f.Message; return null; }
            }
            return outp;
        }

        /// <summary>
        /// the package's textures by path, made once and kept for the session (not tracked by a scene), for a glove's worn
        /// prefab. A null path gives a null texture. linear[i]: the file's header says it is a linear map (a normal or
        /// packed map). Null with the reason while the files are being read (wait: up to that many milliseconds for them).
        /// fatal: the reason will not go away (a file that is missing or cannot be read)
        /// </summary>
        internal static Texture2D[] SessionTextures(PackageItem pi, IList<string> paths, int wait, out bool[] linear, out string why, out bool fatal)
        {
            why = null;
            fatal = false;
            linear = new bool[paths.Count];
            var st = pi.Package;
            if (st == null || st.Doc == null) { why = "the package was not read"; fatal = true; return null; }
            if (!TubeGame.IsMainThread) { why = "it was asked off the main thread"; return null; }
            if (st.Files == null) { why = "its files are not being read"; fatal = true; return null; }
            if (!st.Files.IsCompleted && wait > 0) { try { st.Files.Wait(wait); } catch (Exception) { } }
            if (!st.Files.IsCompleted) { why = "its files are still being read"; return null; }
            Dictionary<string, byte[]> files;
            try { files = st.Files.Result; }
            catch (Exception e) { why = "its files could not be read (" + (e.InnerException ?? e).Message + ")"; fatal = true; return null; }
            var outp = new Texture2D[paths.Count];
            using (SceneAssets.Untracked())
            {
                try
                {
                    for (int i = 0; i < paths.Count; i++)
                    {
                        if (paths[i] == null) continue;
                        if (files.TryGetValue(paths[i], out var bytes) && bytes != null && bytes.Length >= 8) linear[i] = (bytes[6] & 1) != 0;
                        var tex = TextureOf(st.Mod, st, st.Session, paths[i], files);
                        tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                        outp[i] = tex;
                    }
                }
                catch (SpecFailure f) { why = f.Message; fatal = true; return null; }
            }
            return outp;
        }

        /// <summary>
        /// a new texture of the package's file, the caller's to keep and destroy (a skin's maps, SkinApply), or null with
        /// the reason. linear: the file's header says it is a linear map. fatal: the reason will not go away. Main thread
        /// </summary>
        internal static Texture2D LooseTexture(PackageState st, string path, int wait, out bool linear, out string why, out bool fatal)
        {
            why = null;
            fatal = false;
            linear = false;
            if (st == null || st.Doc == null || st.Files == null) { why = "the package was not read"; fatal = true; return null; }
            if (!st.Files.IsCompleted && wait > 0) { try { st.Files.Wait(wait); } catch (Exception) { } }
            if (!st.Files.IsCompleted) { why = "its files are still being read"; return null; }
            Dictionary<string, byte[]> files;
            try { files = st.Files.Result; }
            catch (Exception e) { why = "its files could not be read (" + (e.InnerException ?? e).Message + ")"; fatal = true; return null; }
            if (!files.TryGetValue(path, out var bytes) || bytes == null) { why = "the texture " + path + " is missing"; fatal = true; return null; }
            if (bytes.Length >= 8) linear = (bytes[6] & 1) != 0;
            var tex = st.Mod.Import.Texture(bytes, Path.GetFileNameWithoutExtension(path));
            if (tex == null) { why = "the texture " + path + " could not be read"; fatal = true; return null; }
            return tex;
        }

        /// <summary>the node's transform in the item's frame: its own and its parents'</summary>
        static Matrix4x4 NodeMatrix(PkgItem it, PkgNode n)
        {
            var m = Matrix4x4.identity;
            for (int depth = 0; n != null && depth < 256; depth++)
            {
                m = Matrix4x4.TRS(V3(n.Pos), ItemBuilder.Norm(Q(n.Rot)), V3(n.Scale)) * m;
                n = n.Parent != null ? it.Nodes.Find(x => x.Name == n.Parent) : null;
            }
            return m;
        }

        /// <summary>a copy of the mesh with the transform baked in: positions, normals, and tangents</summary>
        static Mesh Bake(Mesh src, Matrix4x4 m, string name)
        {
            var mesh = new Mesh { name = src.name + " (" + name + ")", indexFormat = src.indexFormat };
            var v = src.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            mesh.vertices = v;
            var normalM = m.inverse.transpose;
            var nr = src.normals;
            if (nr != null && nr.Length == v.Length)
            {
                for (int i = 0; i < nr.Length; i++) nr[i] = normalM.MultiplyVector(nr[i]).normalized;
                mesh.normals = nr;
            }
            var tg = src.tangents;
            if (tg != null && tg.Length == v.Length)
            {
                float flip = m.determinant < 0f ? -1f : 1f;
                for (int i = 0; i < tg.Length; i++)
                {
                    var d = m.MultiplyVector(new Vector3(tg[i].x, tg[i].y, tg[i].z)).normalized;
                    tg[i] = new Vector4(d.x, d.y, d.z, tg[i].w * flip);
                }
                mesh.tangents = tg;
            }
            var uv = new List<Vector2>();
            for (int ch = 0; ch < 4; ch++)
            {
                uv.Clear();
                src.GetUVs(ch, uv);
                if (uv.Count == v.Length) mesh.SetUVs(ch, uv);
            }
            var col = src.colors32;
            if (col != null && col.Length == v.Length) mesh.colors32 = col;
            mesh.subMeshCount = src.subMeshCount;
            bool mirrored = m.determinant < 0f;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                if (mirrored) for (int i = 0; i + 2 < tri.Length; i += 3) { var x = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = x; }
                mesh.SetTriangles(tri, s);
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        // ------------------------------------------------------------------------------------------ the VendO part
        /// <summary>the game's VendO folder of gloves, a glove's folder when the package names none</summary>
        internal const string GloveFolder = "Wearables/Gloves";

        static VendoItemDefinition VendoDefinition(TubeMod mod, PackageState st, PackageItem pi)
        {
            var it = pi.Data;
            var v = it.Vendo;
            var refs = new List<VendoFolderRef>();
            foreach (var f in v.Folders)
            {
                var r = VendoFolderRef.Parse(f);
                if (r != null) refs.Add(r);
            }
            // a glove: the game's Gloves folder, else Tools and Toys
            if (refs.Count == 0 && pi.Kind == ItemKind.Gloves) refs.Add(VendoFolderRef.FirstOf(VendoFolderRef.Game(GloveFolder), VendoFolderRef.Game("ToolsAndToys")));
            bool template = pi.TemplateId != null;
            VendoIcon icon;
            if (v.Icon != null && !v.IconMissing) icon = VendoIcon.FromFile(FullPath(st.Folder, v.Icon));
            else if (template)
                icon = VendoIcon.Drawn(r => TemplateBuild.Picture(TemplateDefs.Of(pi), r),
                    new DrawnIconOptions { View = pi.Kind == ItemKind.FirearmFromTemplate ? IconView.Side : IconView.ThreeQuarter });
            else
            {
                var opts = new DrawnIconOptions { View = it.Kind == "attachment" ? IconView.Side : IconView.ThreeQuarter };
                icon = VendoIcon.Drawn(r => IconModel(mod, pi, r), opts);
            }
            VendoItemType type;
            switch (v.Type)
            {
                case "firearm": type = VendoItemType.Firearm; break;
                case "magazine": type = VendoItemType.Magazine; break;
                case "round": type = VendoItemType.Round; break;
                case "attachment": type = VendoItemType.Attachment; break;
                case "explosive": type = VendoItemType.Explosive; break;
                case "melee": type = VendoItemType.Melee; break;
                case "tool": type = VendoItemType.Tool; break;
                default: type = VendoItemType.Misc; break;
            }
            var pkg = st.Package;
            return new VendoItemDefinition
            {
                Id = it.Id,
                Name = v.Name,
                Description = v.Description,
                Type = type,
                MassKg = it.Mass,
                Bounds = ItemBounds(st.Doc, it),
                Folders = refs.Count == 0 ? new List<VendoFolderRef>() : new List<VendoFolderRef> { refs.Count == 1 ? refs[0] : VendoFolderRef.FirstOf(refs.ToArray()) },
                Icon = icon,
                Spawn = template ? (Func<VendoSpawnRequest, IEnumerator>)(r => TemplateBuild.VendoSpawn(TemplateDefs.Of(pi), r)) : r => SpawnRoutine(mod, pi, r),
                AvailableWhen = template ? (Func<bool>)(() => TubeFeatures.Items.IsAvailable && pkg.Status.IsAvailable && TemplateBuild.Available(TemplateDefs.Of(pi)))
                                         : () => TubeFeatures.Items.IsAvailable && pkg.Status.IsAvailable,
                ContentId = pi.ContentId,
                RelatedItems = new List<string>(v.Related),
                Template = template ? pi : null,
                Built = template ? null : pi,
                Hub = HubOf(it.Hub),
            };
        }

        /// <summary>format 5: the hub block as the code's options, or null</summary>
        static HubOptions HubOf(PkgHub h)
        {
            if (h == null) return null;
            return new HubOptions
            {
                Price = h.Meat.HasValue || h.Mustard.HasValue || h.Metal.HasValue ? new ResourcePrice { Meat = h.Meat, Mustard = h.Mustard, Metal = h.Metal } : null,
                UnlockLevel = h.UnlockLevel,
                Chip = h.ChipLevels.Count > 0 ? new ChipOptions { Levels = new List<string>(h.ChipLevels), Chance = h.ChipChance } : null,
            };
        }

        static IEnumerator IconModel(TubeMod mod, PackageItem pi, IconModelRequest r)
        {
            var spec = pi.Spec();
            if (spec == null) { r.Fail(pi.Why ?? "the item could not be made"); yield break; }
            var b = mod.Items.Build(spec, new Vector3(0f, -6000f, 0f), Quaternion.identity, ItemMode.Inert);
            if (b == null) r.Fail("the item could not be built");
            else r.Done(b.Root);
        }

        /// <summary>the VendO's spawn: the spec, the game items its grab points and rail clicks copy, then the build</summary>
        internal static IEnumerator SpawnRoutine(TubeMod mod, PackageItem pi, VendoSpawnRequest r)
        {
            var spec = pi.Spec();
            if (spec == null) { r.Fail(pi.Why ?? "the item could not be made"); yield break; }
            var waits = new List<TemplateEntry>();
            foreach (var g in spec.Grab?.GrabPoints ?? new List<GrabPointSpec>())
                if (!string.IsNullOrEmpty(g.CopyFrom)) waits.Add(SceneAssets.Template(g.CopyFrom));
            if (!string.IsNullOrEmpty(spec.Attachment?.RailSoundsFrom)) waits.Add(SceneAssets.Template(spec.Attachment.RailSoundsFrom));
            foreach (var d in AttachmentParts.Donors(spec)) waits.Add(SceneAssets.Template(d));
            if (r.MustFinishNow)
                foreach (var e in waits) Safe.Run(mod.Log, "loading the game item " + e.Asked, () => SceneAssets.WaitNow(e));
            else
            {
                float t0 = Time.realtimeSinceStartup;
                while (waits.Exists(e => !e.Done) && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            }
            var b = mod.Items.Build(spec, r.Position, r.Rotation);
            if (b == null) r.Fail("the item could not be built");
            else r.Done(b.Root);
        }

        /// <summary>the item's size in its own space, from the mesh bounds and colliders of its nodes</summary>
        static Bounds? ItemBounds(PkgDoc doc, PkgItem it)
        {
            var world = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
            Matrix4x4 M(PkgNode n, int depth)
            {
                if (world.TryGetValue(n.Name, out var w)) return w;
                var local = Matrix4x4.TRS(V3(n.Pos), Q(n.Rot), V3(n.Scale));
                PkgNode p = n.Parent != null && depth < 256 ? it.Nodes.Find(x => x.Name == n.Parent) : null;
                w = p != null ? M(p, depth + 1) * local : local;
                world[n.Name] = w;
                return w;
            }
            bool any = false;
            var bb = new Bounds();
            void Add(Matrix4x4 m, Vector3 center, Vector3 size)
            {
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(center + Vector3.Scale(size * 0.5f, new Vector3((i & 1) != 0 ? 1 : -1, (i & 2) != 0 ? 1 : -1, (i & 4) != 0 ? 1 : -1)));
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p);
                }
            }
            foreach (var n in it.Nodes)
            {
                if (n.Role == "mountTrigger") continue;
                var m = M(n, 0);
                if (n.Mesh.HasValue)
                {
                    var mesh = doc.Mesh(n.Mesh.Value);
                    if (mesh?.Bounds != null)
                    {
                        var b = mesh.Bounds;
                        Add(m, new Vector3((b[0] + b[3]) / 2, (b[1] + b[4]) / 2, (b[2] + b[5]) / 2), new Vector3(b[3] - b[0], b[4] - b[1], b[5] - b[2]));
                    }
                }
                if (n.Primitive != null && n.ShowWhen == null)
                    Add(m, Vector3.zero, n.Primitive == "quad" ? new Vector3(1f, 1f, 0f) : n.Primitive == "cylinder" || n.Primitive == "capsule" ? new Vector3(1f, 2f, 1f) : Vector3.one);
                foreach (var c in n.Colliders)
                {
                    var s = c.Shape == "box" && c.Size != null ? V3(c.Size) : Vector3.one * Mathf.Max(c.Radius * 2f, c.Height);
                    Add(m, V3(c.Center), s);
                }
            }
            return any ? bb : (Bounds?)null;
        }
    }
}
