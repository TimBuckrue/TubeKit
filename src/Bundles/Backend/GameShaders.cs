// Finding the game's own shaders at run time. They live in the game's content files, so Shader.Find does not find them
// (the modding guide lists which names it finds). In order:
//   1. Shader.Find, then every shader in memory by name (Resources.FindObjectsOfTypeAll), which finds any shader a loaded
//      object uses,
//   2. the known places, one line of the table below per shader: a container name in each content module's persistent
//      bundle (no hold needed), or a small content bundle loaded through the content system's own LoadBundle and
//      reference count (HoldGameShader only), released by GameShaderHold.Release or when the scene goes.
// From the original mod's GameShaders. The table's values are content facts of game build v200596. A content update that moves
// them makes the lookup return null and the hold say "not found".
//
// Game side (Footlong.Content.ContentLoadManager, all private): static ModulesByName (ModuleData.PersistentBundle),
// static BundlesByName (BundleLoadData.LoadedBundle), static LoadBundle(BundleLoadData),
// IncrementBundleRefCount(BundleLoadData), DecrementBundleRefCount(BundleLoadData). Probed once at start.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class GameShaders
    {
        internal enum Place { PersistentBundle, ContentBundle }

        internal sealed class Known
        {
            internal readonly string Shader, Key;
            internal readonly Place Where;
            internal Known(string shader, Place where, string key) { Shader = shader; Where = where; Key = key; }
        }

        /// <summary>one line per shader. Key: the asset's container name in a persistent bundle, or a content bundle's name</summary>
        internal static readonly Known[] Table =
        {
            new Known("Shader Graphs/Footlong Standard", Place.PersistentBundle, "98d29ba2a50cca248bc92115c95c6f97"),
            new Known("Skybox/Cubemap", Place.ContentBundle, "footlong.base_dedup_5ff319d1"),
        };

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static FieldInfo modulesF, bundlesF;
        static MethodInfo loadM, incM, decM;
        /// <summary>null when the content system's bundle tables are as TubeKit knows them, else why not</summary>
        internal static string Problem = "not probed yet";

        static readonly List<GameShaderHold> holds = new List<GameShaderHold>();
        static bool hooked;

        /// <summary>at start: finds every member the known places need</summary>
        internal static void Probe()
        {
            try
            {
                ProbeMembers();
                Problem = modulesF == null ? "ContentLoadManager.ModulesByName is missing"
                    : bundlesF == null ? "ContentLoadManager.BundlesByName is missing"
                    : loadM == null ? "ContentLoadManager.LoadBundle is missing"
                    : incM == null ? "ContentLoadManager.IncrementBundleRefCount is missing"
                    : decM == null ? "ContentLoadManager.DecrementBundleRefCount is missing"
                    : null;
            }
            catch (Exception e) { Problem = "the game's content system is not as TubeKit knows it (" + e.GetType().Name + ": " + e.Message + ")"; }
            if (!hooked)
            {
                hooked = true;
                Lifecycle.SceneLeaving += _ => ReleaseAll();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ProbeMembers()
        {
            var cl = typeof(Footlong.Content.ContentLoadManager);
            modulesF = cl.GetField("ModulesByName", Any);
            bundlesF = cl.GetField("BundlesByName", Any);
            loadM = cl.GetMethod("LoadBundle", Any, null, new[] { NestedType(cl, "BundleLoadData") }, null);
            incM = cl.GetMethod("IncrementBundleRefCount", Any);
            decM = cl.GetMethod("DecrementBundleRefCount", Any);
        }

        static Type NestedType(Type t, string name) => t.GetNestedType(name, Any) ?? typeof(object);

        /// <summary>Shader.Find, then every shader in memory. source says which found it</summary>
        internal static Shader InMemory(string name, out string source)
        {
            source = null;
            if (string.IsNullOrEmpty(name)) return null;
            var s = Shader.Find(name);
            if (s != null) { source = "Shader.Find"; return s; }
            foreach (var x in Resources.FindObjectsOfTypeAll<Shader>())
                if (x != null && x.name == name) { source = "loaded objects"; return x; }
            return null;
        }

        /// <summary>a shader of the table found in a content module's persistent bundle, or null</summary>
        internal static Shader FromPersistent(string name, out string source)
        {
            source = null;
            if (Problem != null || modulesF == null) return null;
            foreach (var k in Table)
            {
                if (k.Where != Place.PersistentBundle || k.Shader != name) continue;
                if (!(modulesF.GetValue(null) is IDictionary modules)) return null;
                foreach (DictionaryEntry kv in modules)
                {
                    var bundle = kv.Value?.GetType().GetField("PersistentBundle", Any)?.GetValue(kv.Value) as AssetBundle;
                    if (bundle == null) continue;
                    var s = bundle.LoadAsset<Shader>(k.Key);
                    if (s != null && s.name == name) { source = "the persistent bundle of " + kv.Key; return s; }
                }
            }
            return null;
        }

        internal static Shader Find(string name, out string source)
        {
            var s = InMemory(name, out source);
            if (s != null) return s;
            return FromPersistent(name, out source);
        }

        /// <summary>a hold: in memory, in a persistent bundle, or a content bundle loaded and counted until Release</summary>
        internal static GameShaderHold Hold(string name)
        {
            var h = new GameShaderHold(name ?? "");
            var s = Find(name, out var source);
            if (s != null)
            {
                h.Set(s, source, null);
                return h;
            }
            if (Problem != null)
            {
                h.Set(null, "not found: " + Problem, null);
                return h;
            }
            foreach (var k in Table)
            {
                if (k.Where != Place.ContentBundle || k.Shader != name) continue;
                if (!(bundlesF.GetValue(null) is IDictionary bundles) || !bundles.Contains(k.Key)) continue;
                var data = bundles[k.Key];
                loadM.Invoke(null, new[] { data });
                incM.Invoke(null, new[] { data });
                var ab = data.GetType().GetField("LoadedBundle", Any)?.GetValue(data) as AssetBundle;
                Shader found = null;
                if (ab != null)
                {
                    foreach (var m in ab.LoadAllAssets<Material>())
                        if (m != null && m.shader != null && m.shader.name == name) { found = m.shader; break; }
                    if (found == null)
                        foreach (var x in ab.LoadAllAssets<Shader>())
                            if (x != null && x.name == name) { found = x; break; }
                }
                if (found == null)
                {
                    try { decM.Invoke(null, new[] { data }); } catch (Exception) { }
                    continue;
                }
                h.Set(found, "the content bundle " + k.Key, data);
                lock (holds) holds.Add(h);
                return h;
            }
            h.Set(null, "not found", null);
            return h;
        }

        internal static void Release(GameShaderHold h, object data)
        {
            lock (holds) holds.Remove(h);
            if (data == null || decM == null) return;
            try { decM.Invoke(null, new[] { data }); }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                KitLog.Warning("releasing the game's content bundle of " + h.Name + " failed: " + inner.Message);
            }
        }

        /// <summary>the scene goes: every hold still open is released</summary>
        internal static void ReleaseAll()
        {
            GameShaderHold[] all;
            lock (holds) all = holds.ToArray();
            foreach (var h in all) h.Release();
        }
    }
}
