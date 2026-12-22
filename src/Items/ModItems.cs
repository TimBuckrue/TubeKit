using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// Items built at run time with the game's own components, so hands, rails, physics, and bullets treat them as the
    /// game's items. Reach it as <c>mod.Items</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Build(ItemSpec, Vector3, Quaternion, ItemMode)"/> makes the item from an <see cref="ItemSpec"/> in the active scene. A live item goes with the
    /// scene. The item is not one of the game's saved items: vault saves skip it, and a gun saved with it mounted loads
    /// without it, with or without the mod.
    /// </para>
    /// <para>
    /// Assets the mod makes for its items (textures, meshes, materials, clips) go in <see cref="Track{T}"/>, which
    /// destroys them when the scene goes. Game prefabs to copy from come from <see cref="Template"/>.
    /// </para>
    /// <para>
    /// When the game build is not as TubeKit knows it, <see cref="TubeFeatures.Items"/> is unavailable with the reason,
    /// <see cref="Build(ItemSpec, Vector3, Quaternion, ItemMode)"/> returns null with one line, and packages say why in their status. Nothing is half built.
    /// </para>
    /// <para>Every call here is for the main thread.</para>
    /// </remarks>
    public sealed class ModItems
    {
        readonly TubeMod mod;
        readonly List<BuiltItem> live = new List<BuiltItem>();
        readonly Dictionary<string, GameItemTemplate> templates = new Dictionary<string, GameItemTemplate>();

        internal ModItems(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>
        /// Builds an item in the active scene, switched on, at the given place. A copied grab point whose game item is
        /// still loading is added as soon as it loads, so build after waiting for <see cref="Template"/> of each
        /// <see cref="GrabPointSpec.CopyFrom"/> when the hold must be there from the first frame. A grab point whose game
        /// item cannot be loaded is left out with a warning: the hand then holds the item where it takes it. Returns null,
        /// with one error line, when the item cannot be built: a mistake in the spec, the mod turned off, or the Items
        /// module unavailable on this game build.
        /// </summary>
        /// <param name="spec">The item.</param>
        /// <param name="position">Where.</param>
        /// <param name="rotation">How turned.</param>
        /// <param name="mode">Live, or an inert copy.</param>
        /// <returns>The item, or null when it cannot be built.</returns>
        public BuiltItem Build(ItemSpec spec, Vector3 position, Quaternion rotation, ItemMode mode = ItemMode.Live)
        {
            string name = spec?.Name ?? "an item";
            if (!TubeFeatures.Items.IsAvailable)
            {
                if (ItemsModule.Once(mod.Guid + ":build-off:" + name)) mod.Log.Error($"{name} cannot be built, because {ItemsModule.Reason()}.");
                return null;
            }
            if (mod.Status.State == FeatureState.Off) { mod.Log.WarningOnce("tk-build-modoff:" + name, $"{name} is not built, because {mod.Name} is off."); return null; }
            if (!TubeGame.IsMainThread) { mod.Log.Error($"{name} cannot be built off the main thread. Build it from Update or a coroutine."); return null; }
            BuiltItem b = null;
            try { b = ItemBuilder.Build(mod, spec, position, rotation, mode); }
            catch (ItemBuilder.SpecException e) { mod.Log.Error($"{name} cannot be built: {e.Message}."); return null; }
            catch (System.Exception e) { mod.Log.Exception("building " + name, e); return null; }
            if (b != null && mode == ItemMode.Live) live.Add(b);
            return b;
        }

        /// <summary>
        /// Builds an item of a package at the given place, switched on: a prop or an attachment from its
        /// <see cref="PackageItem.Spec"/>, and a round, a magazine, or a gun made from its game template, as the VendO spawns
        /// them. A magazine or a gun loads its template at once, so build it from a coroutine when a short pause matters.
        /// Returns null with one line in the mod's log when it cannot be built: the reason names the item, the template,
        /// and what is wrong.
        /// </summary>
        /// <param name="item">The package's item, from <see cref="ItemPackage.Items"/>.</param>
        /// <param name="position">Where.</param>
        /// <param name="rotation">How turned.</param>
        /// <returns>The live item, or null.</returns>
        public BuiltItem Build(PackageItem item, Vector3 position, Quaternion rotation)
        {
            if (item == null) { mod.Log.Error("Build was given no package item."); return null; }
            if (item.TemplateId == null)
            {
                var spec = item.Spec();
                return spec == null ? null : Build(spec, position, rotation);
            }
            string name = item.Id;
            if (!TubeGame.IsMainThread) { mod.Log.Error($"{name} cannot be built off the main thread. Build it from Update or a coroutine."); return null; }
            var b = Safe.Run(mod.Log, "building " + name, () => TemplateBuild.Build(mod, item, position, rotation), null);
            if (b != null) live.Add(b);
            return b;
        }

        /// <summary>
        /// Makes an inert copy of any object (the mod's own item, or one the mod built another way): its renderers only, no
        /// physics, no colliders, no behaviour, so nothing in it runs. It is placed where the source is. For VendO pictures
        /// and tools. The copy goes with the active scene.
        /// </summary>
        /// <param name="source">The object to copy.</param>
        /// <returns>The copy, or null.</returns>
        public GameObject MakeInert(GameObject source)
        {
            if (source == null) return null;
            if (!TubeGame.IsMainThread) { mod.Log.Error("MakeInert was called off the main thread."); return null; }
            return Safe.Run(mod.Log, "making an inert copy of " + source.name, () => ItemBuilder.MakeInert(source), null);
        }

        /// <summary>
        /// Loads a game item's prefab to copy from, such as "Laser_Nstar". One load per item and scene, shared by every
        /// caller, released when the scene goes.
        /// </summary>
        /// <param name="itemId">The game item's ID, its name, or its full content ID.</param>
        /// <returns>The template. Never null. Its status says when it is loaded.</returns>
        public GameItemTemplate Template(string itemId)
        {
            string key = (itemId ?? "") + "|" + SceneAssets.ActiveScene.handle;
            if (templates.TryGetValue(key, out var t) && t.Entry != null && !t.Entry.Released) return t;
            var e = Safe.Run(mod.Log, "loading the game item " + itemId, () => SceneAssets.Template(itemId), null);
            if (e == null)
            {
                e = new TemplateEntry(itemId ?? "");
                e.Status.SetUnavailable("the game item " + itemId + " could not be loaded");
            }
            t = new GameItemTemplate(itemId ?? "", e.Status) { Entry = e };
            templates[key] = t;
            if (templates.Count > 256) templates.Clear();
            return t;
        }

        /// <summary>
        /// A material on the game's own standard shader, so the item is lit as the game's items. The textures are in the
        /// game's layout: a normal map with y in RGB and x in alpha, and a packed map with occlusion in red, roughness in
        /// green, and metal in blue. Null maps get neutral ones.
        /// </summary>
        /// <param name="name">The material's name.</param>
        /// <param name="baseMap">The color map, or null for white.</param>
        /// <param name="normalMap">The normal map, or null for flat.</param>
        /// <param name="packedMap">The occlusion, roughness, and metal map, or null.</param>
        /// <param name="color">The tint. Default white.</param>
        /// <returns>The material, tracked for the scene, or null when the game's shader is not loaded (see <see cref="ModBundles.GameShader"/>).</returns>
        public Material GameMaterial(string name, Texture2D baseMap = null, Texture2D normalMap = null, Texture2D packedMap = null, Color? color = null)
            => GameMaterial(new MaterialDescription { Name = name ?? "Material", BaseMap = baseMap, NormalMap = normalMap, PackedMap = packedMap, Color = color ?? Color.white });

        /// <summary>
        /// A material on the game's own standard shader from a description, the same conversion TubeKit's converter uses
        /// for the first game's materials. A glow (<see cref="MaterialDescription.Blend"/>) uses the game's particle shader
        /// instead. Null when the game's shader is not loaded in this scene.
        /// </summary>
        /// <param name="description">The textures and values.</param>
        /// <returns>The material, tracked for the scene, or null.</returns>
        public Material GameMaterial(MaterialDescription description)
        {
            if (description == null) return null;
            if (!TubeGame.IsMainThread) { mod.Log.Error("GameMaterial was called off the main thread."); return null; }
            var m = Safe.Run(mod.Log, "making the material " + description.Name, () => GameMaterials.Make(mod, description), null);
            if (m == null) mod.Log.WarningOnce("tk-noshader", $"The game's shader {MaterialRules.StandardShader} is not loaded in this scene, so materials cannot be made yet.");
            return m;
        }

        /// <summary>
        /// Reads an item package: a folder with <c>items.json</c> and the files it names, as a converter writes it. The
        /// file is read and checked at once: one line in the mod's log says how many items were read and skipped, and one
        /// more line names each skipped item and why. The other files are read on a worker thread, and made into Unity
        /// objects when an item's <see cref="PackageItem.Spec"/> is first asked for.
        /// </summary>
        /// <param name="folder">The package's folder: beside the DLL (a plain name) or a full path, such as the mod's cache.</param>
        /// <returns>The package. Never null. Its status says whether it was read.</returns>
        public ItemPackage LoadPackage(string folder)
        {
            var p = Safe.Run(mod.Log, "reading the item package " + folder, () => Packages.Load(mod, folder), null);
            return p ?? new ItemPackage(folder ?? "", new Feature("item package " + folder, FeatureState.Unavailable, "it could not be read"));
        }

        /// <summary>
        /// Declares a mount type of the mod's own, a copy of a game mount type's fit: the mod's attachments that name it as
        /// <c>own:&lt;id&gt;</c> in <see cref="AttachmentSpec.Mounts"/> fit the mod's mounts of it (<see cref="ItemMount"/>,
        /// and a gun's rails of its own), and nothing else. The game's mounts and attachments never fit it, and another
        /// mod's mount type of the same ID is another type. Declare it before building the items that name it, for example
        /// in <c>Awake</c>. A package declares one in its <c>definitions</c> instead. Declaring the same ID again returns the
        /// same type.
        /// </summary>
        /// <param name="id">Letters, digits, and underscores. Keep it between releases.</param>
        /// <param name="name">Its name in the game's lists. Null means the ID.</param>
        /// <param name="template">The game mount type whose fit it copies, such as "1913Rail" (the default) or a full content ID.</param>
        /// <returns>The mount type's content ID, or null with one error line when the ID is not valid.</returns>
        public string AddMountType(string id, string name = null, string template = "1913Rail")
        {
            if (string.IsNullOrEmpty(id) || !System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9_]+$"))
            {
                mod.Log.Error($"The mount type {id} cannot be declared: its ID must be letters, digits, and underscores.");
                return null;
            }
            if (string.IsNullOrEmpty(template)) template = "1913Rail";
            var d = TemplateOwn.Add(mod, null, new PkgDefinition { Kind = "mountType", Id = id, Name = string.IsNullOrEmpty(name) ? id : name, Template = template });
            if (TubeGame.IsMainThread) Safe.Run(mod.Log, "declaring the mount type " + id, () => TemplateOwn.MakeNow(d));
            return d.ContentId;
        }

        /// <summary>
        /// Keeps an asset (a texture, a mesh, a material, a clip) until the active scene goes, then destroys it.
        /// </summary>
        /// <typeparam name="T">The asset's type.</typeparam>
        /// <param name="asset">The asset.</param>
        /// <returns>The same asset.</returns>
        public T Track<T>(T asset) where T : Object => SceneAssets.Track(asset);

        /// <summary>The live items the mod built that still exist.</summary>
        public IReadOnlyList<BuiltItem> Live
        {
            get
            {
                live.RemoveAll(b => b == null || b.Root == null);
                return live.ToArray();
            }
        }

        internal static void Forget(ItemState state)
        {
            var b = state?.Built;
            if (b != null) state.Mod?.Items.live.Remove(b);
        }

        /// <summary>
        /// One of Unity's built-in meshes (sphere, cube, cylinder, quad, capsule, plane), shared and never destroyed. Item
        /// packages name them in a node's <c>primitive</c>.
        /// </summary>
        /// <param name="type">The shape.</param>
        /// <returns>The mesh, or null when Unity has none of that shape.</returns>
        public Mesh PrimitiveMesh(PrimitiveType type) => Safe.Run(mod.Log, "finding the built-in mesh " + type, () => Primitives.Mesh(type), null);

        /// <summary>Makes a clip from a WAV file's bytes (8, 16, 24, or 32 bit, or float). Null with one warning when it cannot be read.</summary>
        /// <param name="wav">The file's bytes.</param>
        /// <param name="name">The clip's name.</param>
        /// <returns>The clip, or null.</returns>
        public AudioClip LoadWav(byte[] wav, string name)
        {
            string why = null;
            var clip = Safe.Run(mod.Log, "reading the sound " + name, () => ItemAudio.Clip(wav, name, out why), null);
            if (clip == null) mod.Log.Warning($"The sound {name} could not be read: {why ?? "see the line before"}.");
            return clip;
        }

        /// <summary>Plays a clip once at a point in the world, outside the game's mixer.</summary>
        /// <param name="clip">The clip.</param>
        /// <param name="position">Where.</param>
        /// <param name="options">Volume, pitch, distance. Null means the defaults.</param>
        public void PlayAt(AudioClip clip, Vector3 position, SoundOptions options = null)
        {
            if (clip == null) return;
            Safe.Run(mod.Log, "playing the sound " + clip.name, () => ItemAudio.PlayAt(clip, position, options));
        }
    }
}
