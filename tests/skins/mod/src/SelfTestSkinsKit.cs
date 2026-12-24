// What the skin suites share: TubeKit's skin registry read by reflection (it is internal), the materials an item draws
// with, a place in front of the player, pictures, and a texture read through a render target. This file is left out of a
// release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using Footlong;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitSkinsTest
{
    internal static class Sk
    {
        internal const string G17 = "G17Gen3", G22 = "G22Gen3", M24A1 = "M24A1", M24A2 = "M24A2", M1911 = "Modern1911", MicroT2 = "Reflex_MicroT2";
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const string Grid = "GridReplace", Paint = "PaintOverlay", Receiver = "ReceiverPaint", Frame = "FrameTint";
        // the names, colors, and parts of tests\skins\make_package.py
        internal static readonly Color32 PaintTop = new Color32(230, 30, 200, 255), PaintBottom = new Color32(30, 210, 220, 255);
        internal static readonly Color Tint = new Color(1f, 0.1f, 0.8f), FrameTint = new Color(0.3f, 0.9f, 0.3f);
        internal const string GridTexture = "grid";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        // ---------------------------------------------------------------------------------------------- TubeKit's registry
        static Type T(string name) => typeof(TubeMod).Assembly.GetType("TubeKit.Backend." + name);

        internal static object Get(object o, string name)
        {
            if (o == null) return null;
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(name, Any);
                if (p != null) return p.GetValue(o);
            }
            return null;
        }

        internal static object Static(string type, string name)
        {
            var t = T(type);
            if (t == null) return null;
            var f = t.GetField(name, Any);
            if (f != null) return f.GetValue(null);
            var p = t.GetProperty(name, Any);
            return p?.GetValue(null);
        }

        static object Call(string type, string name, params object[] args)
        {
            var m = T(type)?.GetMethod(name, Any);
            return m?.Invoke(null, args);
        }

        /// <summary>TubeKit's record of a game item that has skins, or null</summary>
        internal static object Item(string id) => Call("SkinRegistry", "Item", id);

        internal static string ChosenId(object si) => Get(Get(Get(si, "Chosen"), "Data"), "Id") as string;

        internal static List<string> SkinIds(object si) => (Get(si, "Skins") as IEnumerable)?.Cast<object>().Select(s => Get(Get(s, "Data"), "Id") as string).ToList() ?? new List<string>();

        internal static ConfigEntry<string> Choice(object si) => Get(si, "Choice") as ConfigEntry<string>;

        internal static string ItemName(object si) => Get(si, "Name") as string;

        /// <summary>the item's stored choice set as the page sets it, through TubeKit's own Store: null for Default</summary>
        internal static void Store(object si, string skinId)
        {
            object entry = null;
            if (skinId != null)
                foreach (var s in (IEnumerable)Get(si, "Skins"))
                    if (Get(Get(s, "Data"), "Id") as string == skinId) entry = s;
            Call("SkinRegistry", "Store", si, entry);
        }

        /// <summary>every item's stored choice emptied: each item draws with its first skin</summary>
        internal static void ResetChoices()
        {
            if (!(Static("SkinRegistry", "ByDef") is IDictionary map)) return;
            foreach (var si in map.Values)
            {
                var c = Choice(si);
                if (c != null) c.Value = "";
                Call("SkinApply", "Rechoose", si);
            }
        }

        internal static SettingsPage Page => Static("SkinPage", "Page") as SettingsPage;

        internal static int Counter(string name) => Static("SkinApply", name) is int n ? n : -1;

        internal static Material OriginalOf(Material copy) => Call("SkinApply", "OriginalForTests", copy) as Material;

        internal static int ByDefCount => Static("SkinRegistry", "ByDef") is IDictionary d ? d.Count : -1;

        // ---------------------------------------------------------------------------------------------- materials
        /// <summary>the item's own renderers, as TubeKit finds them: none under a child item</summary>
        internal static List<Renderer> Renderers(GameObject go)
        {
            var list = new List<Renderer>();
            void Walk(Transform t, bool root)
            {
                if (!root && t.GetComponent<SerializableObjectRoot>() != null) return;
                foreach (var r in t.GetComponents<Renderer>()) if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
                for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), false);
            }
            if (go != null) Walk(go.transform, true);
            return list;
        }

        internal static List<Material> Mats(GameObject go) => Renderers(go).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToList();

        internal static Texture BaseMap(Material m) => m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;

        internal static string Describe(IEnumerable<Material> ms) =>
            string.Join("; ", ms.Distinct().Select(m => $"{m.name} #{m.GetInstanceID()} base {(BaseMap(m) != null ? BaseMap(m).name : "none")}"));

        /// <summary>the materials of the item whose game name (before " (skin)") is this</summary>
        internal static List<Material> Named(GameObject go, string gameName) =>
            Mats(go).Where(m => m.name == gameName || m.name.StartsWith(gameName + " (", StringComparison.Ordinal)).Distinct().ToList();

        internal static bool Near(Color a, Color b, float tol = 0.02f) => Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol;

        internal static bool Near(Color32 a, Color32 b, int tol) => System.Math.Abs(a.r - b.r) <= tol && System.Math.Abs(a.g - b.g) <= tol && System.Math.Abs(a.b - b.b) <= tol;

        /// <summary>a texture's pixels drawn at w x h through a render target: sRGB for a color map, as TubeKit reads them</summary>
        internal static Color32[] Pixels(Texture t, int w, int h, bool srgb)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                return tex.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(tex);
            }
        }

        // ---------------------------------------------------------------------------------------------- where and how
        /// <summary>1.2 m above the floor in front of the player, and the player's forward and right on the floor</summary>
        internal static void Where(out Vector3 at, out Vector3 fwd, out Vector3 right)
        {
            var player = Singleton<Player>.I;
            var head = player != null ? player.Head : null;
            var hp = head != null ? head.position : Vector3.up * 1.6f;
            fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            right = Vector3.Cross(Vector3.up, fwd).normalized;
            at = hp + fwd * 0.7f - Vector3.up * 0.4f;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(hp + Vector3.up * 2f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && (player == null || !h.collider.transform.IsChildOf(player.transform)) && h.distance < best)
                {
                    best = h.distance;
                    at = h.point + Vector3.up * 1.2f + fwd * 0.7f;
                }
        }

        /// <summary>held still where it is put: no physics moves it while it is looked at</summary>
        internal static void Hold(GameObject g, Vector3 at, Quaternion rot)
        {
            if (g == null) return;
            foreach (var rb in g.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            g.transform.SetPositionAndRotation(at, rot);
            Physics.SyncTransforms();
        }

        /// <summary>a spawn held still at a place, its left side toward the camera</summary>
        internal static IEnumerator SpawnAt(SelfTestRun run, string id, Vector3 at, Vector3 right, Action<GameObject> done)
        {
            GameObject g = null;
            yield return run.Spawn(id, at, x => g = x);
            Hold(g, at, Quaternion.LookRotation(right, Vector3.up));
            done(g);
        }

        /// <summary>a picture of things seen from the front, framed around them</summary>
        internal static IEnumerator Picture(SelfTestRun run, string name, Vector3 at, Vector3 fwd, float distance = 0.55f)
        {
            yield return run.WaitGame(0.3f);
            yield return run.Picture(name, at - fwd * distance + Vector3.up * 0.05f, at, 40f);
        }

        internal static void Drop(params GameObject[] gs)
        {
            foreach (var g in gs) if (g != null) UnityEngine.Object.Destroy(g);
        }
    }
}
