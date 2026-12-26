using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// A mod as TubeKit knows it: its identity, log, folders, and config, and every TubeKit module, ready to use. Every mod
    /// starts with <see cref="Register"/> in its plugin's <c>Awake</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// [BepInPlugin("yourname.mymod", "My Mod", "1.0.0")]
    /// [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    /// public class MyMod : BaseUnityPlugin
    /// {
    ///     void Awake()
    ///     {
    ///         var mod = TubeMod.Register(this);
    ///         mod.Log.Info("My Mod is on.");
    ///     }
    /// }
    /// </code>
    /// </example>
    public sealed class TubeMod
    {
        static readonly List<TubeMod> all = new List<TubeMod>();
        static readonly Regex moduleChars = new Regex("[^a-z0-9._-]");
        Harmony harmony;

        TubeMod(BaseUnityPlugin plugin, ModOptions options)
        {
            Plugin = plugin;
            var meta = MetadataHelper.GetMetadata(plugin);
            Guid = meta?.GUID ?? plugin.GetType().FullName;
            Name = meta?.Name ?? plugin.GetType().Name;
            Version = meta?.Version ?? new Version(0, 0, 0);
            Log = new ModLog(LogSourceOf(plugin, Name)) { VerboseEnabled = options.Verbose };
            Config = plugin.Config;
            string location = plugin.Info?.Location ?? plugin.GetType().Assembly.Location;
            string folderName = string.IsNullOrEmpty(options.FolderName) ? Path.GetFileNameWithoutExtension(location) : options.FolderName;
            Paths = new ModPaths(Path.GetDirectoryName(location) ?? ".", Config.ConfigFilePath, folderName);
            ContentModule = MakeModule(options.ContentModule ?? Guid);
            Status = new Feature(Name, FeatureState.Available);
            Settings = new ModSettings(this);
            WristMenu = new ModWristMenu(this);
            Vendo = new ModVendo(this);
            Levels = new ModLevels(this);
            Campaigns = new ModCampaigns(this);
            Items = new ModItems(this);
            Bundles = new ModBundles(this);
            Tasks = new ModTasks(this);
            Import = new ModImport(this);
            SelfTest = new ModSelfTest(this);
            Sounds = new ModSounds(this);
        }

        /// <summary>the plugin's own log source (BaseUnityPlugin.Logger is protected), else a new one of its name</summary>
        static BepInEx.Logging.ManualLogSource LogSourceOf(BaseUnityPlugin plugin, string name)
        {
            try
            {
                var p = typeof(BaseUnityPlugin).GetProperty("Logger", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (p?.GetValue(plugin) is BepInEx.Logging.ManualLogSource s) return s;
            }
            catch (Exception) { }
            return BepInEx.Logging.Logger.CreateLogSource(name);
        }

        static string MakeModule(string from)
        {
            var m = moduleChars.Replace(from.Trim().ToLowerInvariant(), "");
            if (m.Length == 0) m = "mod";
            return m.Contains(".") ? m : m + ".mod";
        }

        /// <summary>
        /// Registers the plugin with TubeKit and returns its <see cref="TubeMod"/>. Call it first in the plugin's
        /// <c>Awake</c>. A second call returns the same object and ignores the options.
        /// </summary>
        /// <param name="plugin">The mod's plugin, <c>this</c>.</param>
        /// <param name="options">Choices made once. Null means the defaults.</param>
        /// <returns>The mod's context. Never null.</returns>
        public static TubeMod Register(BaseUnityPlugin plugin, ModOptions options = null)
        {
            if (plugin == null) throw new ArgumentNullException(nameof(plugin));
            lock (all)
            {
                foreach (var m in all)
                    if (m.Plugin == plugin) return m;
            }
            Kit.Start();
            var mod = new TubeMod(plugin, options ?? new ModOptions());
            lock (all) all.Add(mod);
            KitLog.Info($"{mod.Name} {mod.Version} registered (content module {mod.ContentModule})");
            // a sounds.json beside the DLL, or in its items folder, needs no code (docs\SOUNDS.md)
            Safe.Run(mod.Log, "reading the mod's sounds.json", mod.Sounds.AutoLoad);
            return mod;
        }

        /// <summary>
        /// TubeKit's own context, for the pages TubeKit adds itself (the Skins page): its config is TubeKit's, and it is
        /// not in <see cref="All"/>. Made once
        /// </summary>
        internal static TubeMod Own(BaseUnityPlugin plugin)
        {
            lock (all) return own ?? (own = new TubeMod(plugin, new ModOptions()));
        }

        static TubeMod own;

        /// <summary>The <see cref="TubeMod"/> of a plugin, or null when it has not registered.</summary>
        /// <param name="plugin">The plugin.</param>
        /// <returns>The mod, or null.</returns>
        public static TubeMod For(BaseUnityPlugin plugin)
        {
            lock (all)
            {
                foreach (var m in all)
                    if (m.Plugin == plugin) return m;
            }
            return null;
        }

        /// <summary>Every registered mod, in the order they registered.</summary>
        public static IReadOnlyList<TubeMod> All
        {
            get { lock (all) return all.ToArray(); }
        }

        /// <summary>The mod's plugin.</summary>
        public BaseUnityPlugin Plugin { get; }

        /// <summary>The plugin's GUID, from <c>[BepInPlugin]</c>.</summary>
        public string Guid { get; }

        /// <summary>The plugin's name, from <c>[BepInPlugin]</c>.</summary>
        public string Name { get; }

        /// <summary>The plugin's version, from <c>[BepInPlugin]</c>.</summary>
        public Version Version { get; }

        /// <summary>The mod's log, its own BepInEx log source.</summary>
        public ModLog Log { get; }

        /// <summary>The mod's BepInEx config. Settings pages show its entries, and so does the Mods page.</summary>
        public ConfigFile Config { get; }

        /// <summary>The mod's folders.</summary>
        public ModPaths Paths { get; }

        /// <summary>The content module name in the IDs of what the mod adds (<see cref="ModOptions.ContentModule"/>).</summary>
        public string ContentModule { get; }

        /// <summary>
        /// The mod as a whole: <see cref="FeatureState.Available"/>, or <see cref="FeatureState.Off"/> after
        /// <see cref="Disable"/>.
        /// </summary>
        public Feature Status { get; }

        /// <summary>Settings pages and rows on the wrist menu's RETUBED tab, and in the game's ConfiguR app for a page that asks.</summary>
        public ModSettings Settings { get; }

        /// <summary>Buttons on the wrist menu's RETUBED tab, beside the mod's settings pages there.</summary>
        public ModWristMenu WristMenu { get; }

        /// <summary>Items, folders, and icons in the VendO.</summary>
        public ModVendo Vendo { get; }

        /// <summary>Sandbox levels in the Hub's panel.</summary>
        public ModLevels Levels { get; }

        /// <summary>Custom Facility campaigns on the Hub's Facility panel, after the game's own.</summary>
        public ModCampaigns Campaigns { get; }

        /// <summary>Items built at run time with the game's own components.</summary>
        public ModItems Items { get; }

        /// <summary>Asset bundles, shader bundles, and the game's own shaders.</summary>
        public ModBundles Bundles { get; }

        /// <summary>Background work with progress, caches, and RETUBED's Python.</summary>
        public ModTasks Tasks { get; }

        /// <summary>Content converted from the first game, H3VR.</summary>
        public ModImport Import { get; }

        /// <summary>The desktop self-test.</summary>
        public ModSelfTest SelfTest { get; }

        /// <summary>The game's sounds replaced by the mod's own sound files, everywhere or only on some items.</summary>
        public ModSounds Sounds { get; }

        /// <summary>
        /// The full content ID for something of the mod: <c>extref://&lt;ContentModule&gt;/&lt;kind&gt;/&lt;id&gt;</c>.
        /// </summary>
        /// <param name="kind">The kind, such as "Item", "Scene", or "ItemSpawnerFolder".</param>
        /// <param name="id">The mod's own ID, such as "ThingFlinger".</param>
        /// <returns>The content ID, such as <c>extref://yourname.mymod/Item/ThingFlinger</c>.</returns>
        public string ContentId(string kind, string id) => "extref://" + ContentModule + "/" + kind + "/" + id;

        /// <summary>
        /// Turns the whole mod off for this session, with one warning line. TubeKit then applies none of its registrations,
        /// and takes out what it can (pages, Vendo items, levels). Patches the mod made itself stay.
        /// </summary>
        /// <param name="reason">One sentence for the player that says why and what to do.</param>
        public void Disable(string reason)
        {
            if (Status.State == FeatureState.Off) return;
            Status.Set(FeatureState.Off, reason);
            Log.Warning($"{Name} is off for now. {reason}");
        }

        /// <summary>
        /// Runs the action now when the game's content system is up, and again after every time it initializes. Register
        /// game content here when you add it yourself. TubeKit's own modules already do this for what you register.
        /// </summary>
        /// <param name="action">The work. An exception is logged in the mod's log.</param>
        public void WhenContentReady(Action action) => Lifecycle.WhenContentReady(this, Name + ": a content-ready handler", action);

        /// <summary>
        /// Starts a coroutine on TubeKit's host. An exception in it ends it with one line in the mod's log. Returns null
        /// before TubeKit's host exists. The routine then starts at the next frame.
        /// </summary>
        /// <param name="routine">The coroutine.</param>
        /// <param name="what">What it does, for the log line on failure.</param>
        /// <returns>The coroutine, or null before TubeKit's host exists.</returns>
        public Coroutine Run(IEnumerator routine, string what = "a coroutine") => Host.Run(Safe.Wrap(Log, Name + ": " + what, routine));

        /// <summary>Runs the action and logs an exception in the mod's log instead of letting it through.</summary>
        /// <param name="what">What the action does, for the log line.</param>
        /// <param name="action">The work.</param>
        /// <returns>False when it threw.</returns>
        public bool Guard(string what, Action action) => Safe.Run(Log, what, action);

        /// <summary>The mod's Harmony instance, with the plugin GUID as its ID.</summary>
        public Harmony Harmony => harmony ?? (harmony = new Harmony(Guid));

        /// <summary>
        /// Applies patches of the mod's own as one feature. When <paramref name="apply"/> throws, every patch it made is
        /// taken out again, the feature is <see cref="FeatureState.Unavailable"/> with the reason, and the mod goes on.
        /// Use it for patches on game methods, so a game update turns one feature off instead of crashing the game.
        /// </summary>
        /// <param name="feature">The feature's name, such as "No eye relief".</param>
        /// <param name="apply">Patches with the Harmony instance it is given.</param>
        /// <returns>The feature, available when every patch went in.</returns>
        /// <remarks>
        /// The patches go in under a Harmony instance of their own, with the ID <c>&lt;GUID&gt;/&lt;feature&gt;</c>, such as
        /// <c>yourname.mymod/No eye relief</c>. A failure takes out only that feature's patches. Find a method the compiler made (a
        /// local function, a lambda, an iterator's body) by its shape, not by its generated name, which changes between builds.
        /// </remarks>
        public Feature TryPatch(string feature, Action<Harmony> apply)
        {
            var f = new Feature(feature, FeatureState.Waiting);
            var h = new Harmony(Guid + "/" + feature);
            try
            {
                apply(h);
                f.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                f.SetUnavailable("this game build is not as the mod knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                Log.Warning($"{feature} is off: {f.Reason}");
                Log.Debug(inner.ToString());
            }
            return f;
        }

        /// <summary>
        /// Applies the patches of one <c>[HarmonyPatch]</c> class as one feature, as <see cref="TryPatch"/> does.
        /// </summary>
        /// <param name="feature">The feature's name.</param>
        /// <param name="patchClass">A class with <c>[HarmonyPatch]</c> attributes.</param>
        /// <returns>The feature, available when every patch went in.</returns>
        public Feature TryPatchAll(string feature, Type patchClass) => TryPatch(feature, h => h.PatchAll(patchClass));

        /// <summary>The mod's name and version.</summary>
        public override string ToString() => Name + " " + Version;
    }
}
