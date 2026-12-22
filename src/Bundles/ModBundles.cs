using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// A mod's own asset and shader bundles, and the game's own shaders. Reach it as <c>mod.Bundles</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A bundle must be built with Unity 6000.3.3f1 for StandaloneWindows64 with Vulkan in its graphics APIs. Shaders
    /// are written for URP 17.3 with no LightMode tag: in a project without a render pipeline asset, a pass with a
    /// LightMode tag is stripped to nothing. Use <c>multi_compile</c> for keywords the mod sets from code, because
    /// <c>shader_feature</c> variants no material uses are stripped. The modding guide's "Shaders and asset bundles" has
    /// the full recipe. A bundle made for H3VR (Unity 5.6) does not load in this game: its content is ported through the
    /// converter instead.
    /// </para>
    /// <para>
    /// <c>Shader.Find</c> does not find the game's own shaders, because they live in its content files.
    /// <see cref="GameShader"/> finds them where the game keeps them, and <see cref="ShaderOf"/> takes one from a loaded
    /// object.
    /// </para>
    /// <para>Every call here is for the main thread.</para>
    /// </remarks>
    /// <example>
    /// <code>
    /// var shaders = mod.Bundles.Load("mymod_shaders.bundle", "Hidden/MyMod/Glow");
    /// if (shaders.Status.IsAvailable)
    ///     glow = new Material(shaders.Shader("Hidden/MyMod/Glow"));
    /// else
    ///     mod.Log.Warning("Glow is off: " + shaders.Status.Reason);
    /// </code>
    /// </example>
    public sealed class ModBundles
    {
        readonly TubeMod mod;

        internal ModBundles(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>
        /// Loads a bundle once per session and keeps it loaded. A second call with the same file returns the same bundle,
        /// and its required shaders are those of the first call. When the file is missing or will not load, the bundle's
        /// status is unavailable with the reason, one line goes to the mod's log, and every lookup on it returns null.
        /// </summary>
        /// <remarks>
        /// The reason names the file and what to change: a file that is missing, built with another Unity version, built
        /// for another platform than StandaloneWindows64, a required shader that is missing or cannot run on this PC, or a
        /// graphics API other than Vulkan or Direct3D 11. When only a required shader is the problem, the bundle stays
        /// loaded and its other shaders and assets can still be used.
        /// </remarks>
        /// <param name="file">A file name beside the DLL, such as "mymod_shaders.bundle", or a full path.</param>
        /// <param name="requiredShaders">Shader names the mod cannot do without. A missing or unsupported one makes the bundle unavailable, with its name in the reason.</param>
        /// <returns>The bundle. Never null.</returns>
        public ModBundle Load(string file, params string[] requiredShaders)
        {
            try { return BundleLoader.Load(mod, file, requiredShaders); }
            catch (Exception e)
            {
                mod.Log.Exception("loading the bundle " + file, e);
                return new ModBundle(file ?? "", new Feature("bundle " + file, FeatureState.Unavailable, $"{file} did not load ({e.GetType().Name}: {e.Message.TrimEnd('.')})."));
            }
        }

        /// <summary>
        /// One of the game's own shaders, such as "Shader Graphs/Footlong Standard": from <c>Shader.Find</c>, then from any
        /// loaded object, then from the places TubeKit knows the game keeps it. Null when it is not loaded in this scene. A
        /// shader that needs one of the game's content bundles is held by <see cref="HoldGameShader"/> instead.
        /// </summary>
        /// <param name="name">The shader's name.</param>
        /// <returns>The shader, or null when it is not loaded in this scene.</returns>
        public Shader GameShader(string name)
        {
            if (!TubeGame.IsMainThread) return null;
            return Safe.Run(mod.Log, "looking for the game's shader " + name, () => GameShaders.Find(name, out _), null);
        }

        /// <summary>
        /// One of the game's shaders that only a content bundle of the game has, such as "Skybox/Cubemap" outside a scene
        /// that uses it. The bundle is loaded through the game's content system and held until
        /// <see cref="GameShaderHold.Release"/>, or until the player leaves the scene. A shader that is already loaded is
        /// returned at once, with nothing held.
        /// </summary>
        /// <param name="name">The shader's name.</param>
        /// <returns>The hold. Never null. Its <see cref="GameShaderHold.Shader"/> is null when the shader was not found.</returns>
        public GameShaderHold HoldGameShader(string name)
        {
            if (!TubeGame.IsMainThread)
            {
                var off = new GameShaderHold(name ?? "");
                off.Set(null, "not found: HoldGameShader was called off the main thread", null);
                return off;
            }
            var h = Safe.Run(mod.Log, "holding the game's shader " + name, () => GameShaders.Hold(name), null);
            if (h != null) return h;
            var failed = new GameShaderHold(name ?? "");
            failed.Set(null, "not found: the lookup failed", null);
            return failed;
        }

        /// <summary>
        /// The shader a loaded game object draws with, for a material of the mod's own that should match it. This is how
        /// the game's own lit shader is had when <c>Shader.Find</c> returns null.
        /// </summary>
        /// <param name="source">Any object with a renderer.</param>
        /// <returns>The shader of its first renderer's first material, or null.</returns>
        public Shader ShaderOf(GameObject source)
        {
            if (source == null || !TubeGame.IsMainThread) return null;
            return Safe.Run(mod.Log, "reading the shader of " + source.name, () =>
            {
                foreach (var r in source.GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null) return r.sharedMaterial.shader;
                return null;
            }, null);
        }
    }

    /// <summary>A bundle the mod loaded with <see cref="ModBundles.Load"/>.</summary>
    public sealed class ModBundle
    {
        static readonly string[] none = new string[0];
        Dictionary<string, Shader> shaders = new Dictionary<string, Shader>();
        string[] unsupported = none;

        internal ModBundle(string path, Feature status)
        {
            Path = path;
            Status = status;
        }

        internal string BuiltWith;

        internal void SetShaders(Dictionary<string, Shader> all, List<string> cannotRun)
        {
            shaders = all ?? new Dictionary<string, Shader>();
            unsupported = cannotRun != null ? cannotRun.ToArray() : none;
        }

        /// <summary>The bundle file's full path.</summary>
        public string Path { get; }

        /// <summary>Available when loaded with every required shader supported on this PC. Otherwise the reason.</summary>
        public Feature Status { get; }

        /// <summary>Unity's bundle, or null when it did not load. It stays loaded for the session.</summary>
        public AssetBundle Bundle { get; internal set; }

        /// <summary>The shaders in the bundle this PC cannot run (<c>Shader.isSupported</c> false).</summary>
        public IReadOnlyList<string> UnsupportedShaders => unsupported;

        /// <summary>A shader of the bundle by its name, such as "Hidden/MyMod/Glow", or null when absent or not supported here.</summary>
        /// <param name="name">The shader's name.</param>
        /// <returns>The shader, or null.</returns>
        public Shader Shader(string name)
        {
            if (Bundle == null || name == null) return null;
            return shaders.TryGetValue(name, out var s) && s != null && s.isSupported ? s : null;
        }

        /// <summary>An asset of the bundle by its name or path, or null. Main thread only.</summary>
        /// <typeparam name="T">The asset's type.</typeparam>
        /// <param name="name">The asset's name or its path in the bundle.</param>
        /// <returns>The asset, or null when the bundle has none of that name and type.</returns>
        public T Asset<T>(string name) where T : UnityEngine.Object
        {
            if (Bundle == null || string.IsNullOrEmpty(name) || !TubeGame.IsMainThread) return null;
            try { return Bundle.LoadAsset<T>(name); }
            catch (Exception) { return null; }
        }

        /// <summary>One line for the log: loaded or not, from where, and which shaders cannot run here.</summary>
        public override string ToString()
        {
            string name;
            try { name = System.IO.Path.GetFileName(Path); } catch (Exception) { name = Path; }
            if (Bundle == null)
                return Status.State == FeatureState.Unavailable ? Status.Reason : $"{name}: {Status.State}";
            string folder;
            try { folder = System.IO.Path.GetDirectoryName(Path); } catch (Exception) { folder = ""; }
            string s = $"{name} loaded from {folder}, built with Unity {BuiltWith ?? "unknown"}, {shaders.Count} {(shaders.Count == 1 ? "shader" : "shaders")}";
            if (unsupported.Length > 0) s += $", {Backend.BundleReasons.Join(unsupported, "and")} cannot run on this PC";
            if (Status.State == FeatureState.Unavailable) s += ". " + Status.Reason;
            return s + (s.EndsWith(".") ? "" : ".");
        }
    }

    /// <summary>A game shader held with its content bundle. See <see cref="ModBundles.HoldGameShader"/>.</summary>
    public sealed class GameShaderHold
    {
        object data;
        bool released;

        internal GameShaderHold(string name) { Name = name; }

        internal void Set(Shader shader, string source, object heldData)
        {
            Shader = shader;
            Source = source ?? "";
            data = heldData;
        }

        /// <summary>The shader's name.</summary>
        public string Name { get; }

        /// <summary>The shader, or null when it was not found. After <see cref="Release"/> it may be gone.</summary>
        public Shader Shader { get; private set; }

        /// <summary>Where it was found, for a log line, or "not found" with the reason.</summary>
        public string Source { get; private set; } = "";

        /// <summary>Lets the game unload the bundle again. Safe to call twice. Main thread only.</summary>
        public void Release()
        {
            if (released) return;
            released = true;
            var d = data;
            data = null;
            GameShaders.Release(this, d);
        }
    }
}
