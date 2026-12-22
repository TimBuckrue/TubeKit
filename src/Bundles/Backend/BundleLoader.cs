// Loading a mod's own bundle once per session, with one clear reason when it cannot be used. From the original mod's
// F45Shading.Load, made general: any file, any required shaders. Before Unity loads the file, its header says which
// Unity built it and for which platform (BundleHeader), so the reason names them. Unity's own error lines during the
// load are read too, for the cases the header cannot tell (a bundle with the same contents already loaded).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal static class BundleLoader
    {
        static readonly Dictionary<string, ModBundle> loaded = new Dictionary<string, ModBundle>(StringComparer.OrdinalIgnoreCase);

        internal static string GameUnity
        {
            get { try { return Application.unityVersion; } catch (Exception) { return "6000.3.3f1"; } }
        }

        internal static ModBundle Load(TubeMod mod, string file, string[] required)
        {
            string path;
            try { path = Path.GetFullPath(Path.IsPathRooted(file ?? "") ? file : mod.Paths.InPlugin(file ?? "")); }
            catch (Exception) { path = file ?? ""; }
            string name = SafeName(path, file);
            lock (loaded)
                if (loaded.TryGetValue(path, out var same)) return same;
            var status = new Feature("bundle " + name, FeatureState.Waiting, "loading");
            var b = new ModBundle(path, status);
            lock (loaded) loaded[path] = b;

            string why;
            if (!TubeFeatures.Bundles.IsAvailable)
                why = $"{name} was not loaded because TubeKit's Bundles module is unavailable ({TubeFeatures.Bundles.Reason.TrimEnd('.')}).";
            else if (!Host.IsMainThread)
                why = $"{name} was not loaded because ModBundles.Load was called off the main thread. This is a fault in the mod.";
            else
            {
                try { why = Evaluate(mod, b, name, required ?? new string[0]); }
                catch (Exception e)
                {
                    mod.Log.Debug(e.ToString());
                    why = $"{name} did not load ({e.GetType().Name}: {e.Message.TrimEnd('.')}).";
                }
            }
            if (why == null)
            {
                status.SetAvailable();
                mod.Log.Info(b.ToString());
            }
            else
            {
                status.SetUnavailable(why);
                mod.Log.Warning(why);
            }
            return b;
        }

        static string SafeName(string path, string file)
        {
            try { var n = Path.GetFileName(path); if (!string.IsNullOrEmpty(n)) return n; } catch (Exception) { }
            return string.IsNullOrEmpty(file) ? "(no file named)" : file;
        }

        /// <summary>null when the bundle can be used, else the reason. Fills b's bundle and shaders as far as it got</summary>
        static string Evaluate(TubeMod mod, ModBundle b, string name, string[] required)
        {
            string path = b.Path, game = GameUnity;
            if (!File.Exists(path))
                return BundleReasons.Missing(name, Path.GetDirectoryName(path) ?? mod.Paths.PluginFolder);

            var h = BundleHeader.Read(path);
            b.BuiltWith = h.UnityRevision;
            mod.Log.Debug($"{name}: {h.Signature} format {h.FormatVersion}, Unity {h.UnityRevision ?? "unknown"}, build target {(h.Platform >= 0 ? BundleHeader.PlatformName(h.Platform) : "unknown")}{(h.Note != null ? " (" + h.Note + ")" : "")}");
            if (!h.IsBundle) return BundleReasons.NotABundle(name);
            if (!h.IsUnityFS) return BundleReasons.WrongUnity(name, h.UnityRevision ?? "an old version", game);
            // a first game's bundle (Unity 5.6) is never loaded: its scripts and shaders are of another pipeline
            if (h.UnityRevision != null && (h.UnityRevision.StartsWith("5.") || h.UnityRevision.StartsWith("4.") || h.UnityRevision.StartsWith("3.")))
                return BundleReasons.WrongUnity(name, h.UnityRevision, game);
            if (h.Platform >= 0 && h.Platform != BundleHeader.StandaloneWindows64)
                return BundleReasons.WrongPlatform(name, BundleHeader.PlatformName(h.Platform), game);

            var unityLines = new List<string>();
            Application.LogCallback catcher = (text, stack, type) =>
            {
                if (type == LogType.Log) return;
                lock (unityLines) unityLines.Add(text);
            };
            AssetBundle ab;
            Application.logMessageReceivedThreaded += catcher;
            try { ab = AssetBundle.LoadFromFile(path); }
            finally { Application.logMessageReceivedThreaded -= catcher; }
            if (ab == null)
            {
                List<string> said;
                lock (unityLines) said = new List<string>(unityLines);
                foreach (var l in said) mod.Log.Debug($"{name}: Unity said: {l}");
                return BundleReasons.FromUnityLog(name, said, h.UnityRevision, game) ?? BundleReasons.DidNotLoad(name, h.UnityRevision, game);
            }
            b.Bundle = ab;
            if (h.UnityRevision != null && h.UnityRevision != game)
                mod.Log.Debug($"{name} was built with Unity {h.UnityRevision}. The game runs {game}. Build it with {game} if anything in it looks wrong.");

            var shaders = new Dictionary<string, Shader>(StringComparer.Ordinal);
            var unsupported = new List<string>();
            if (!ab.isStreamedSceneAssetBundle)
                foreach (var s in ab.LoadAllAssets<Shader>())
                {
                    if (s == null || shaders.ContainsKey(s.name)) continue;
                    shaders[s.name] = s;
                    if (!s.isSupported) unsupported.Add(s.name);
                }
            b.SetShaders(shaders, unsupported);

            if (shaders.Count > 0)
            {
                var api = SystemInfo.graphicsDeviceType;
                if (api != GraphicsDeviceType.Vulkan && api != GraphicsDeviceType.Direct3D11)
                    return BundleReasons.WrongGraphicsApi(name, api.ToString());
            }
            var missing = new List<string>();
            var badRequired = new List<string>();
            foreach (var r in required)
            {
                if (string.IsNullOrEmpty(r)) continue;
                if (!shaders.TryGetValue(r, out var s)) missing.Add(r);
                else if (!s.isSupported) badRequired.Add(r);
            }
            return BundleReasons.Shaders(name, missing, badRequired);
        }
    }
}
