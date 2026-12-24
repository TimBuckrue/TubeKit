// Game parts by reference (item package format 8, a node's gamePart): a node of a mod's item draws a part of a game item.
// The package holds only the reference, and the game supplies the part.
//
//  resolve   when the item's spec is made (Packages.Make), the game item is found and its prefab loaded, and the part is
//            the object at its path below the prefab's root ("" the whole item). A part that cannot be drawn is left out
//            with one line in the mod's log, and the item is built without it
//  draw      when the item is built (ItemBuilder, TemplateCopy), the part's objects are copied under the node: the same
//            tree of transforms, each in the pose the prefab has it below the part, the part itself at the node's place,
//            each MeshFilter and MeshRenderer with the game's own mesh and material objects, shared, not copied. No script
//            of the game. With colliders, the part's box, sphere, capsule, and mesh colliders too, on live items. A
//            skinned renderer is left out with one warning (the bones it needs belong to the game item's rig)
//  lifetime  a game prefab's meshes and materials die with its last handle (the skins probe's finding 8): the handle of
//            each game item a part comes from is taken once and kept for the session, so every copy of the part, the mod
//            item's own prefab copy too, keeps drawing whatever the game spawns or unloads
// A skin the player chose for the game item does not show on its part.
//
// Game side (v200599): ItemDef.Prefab (InternalReference<GameObject>.GetHandle), ObjectHandle<GameObject> (Object).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong.Content;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    /// <summary>a resolved game part: the object of the game item's prefab to copy, and whether its colliders come</summary>
    internal sealed class GamePartRef
    {
        internal Transform Part;
        internal bool Colliders;
        internal string What;
    }

    internal static class GameParts
    {
        /// <summary>the game items whose prefab handle is held for the session, by content ID</summary>
        static readonly Dictionary<string, ObjectHandle<GameObject>> held = new Dictionary<string, ObjectHandle<GameObject>>(StringComparer.Ordinal);
        /// <summary>for the tests: parts drawn, and handles held</summary>
        internal static int Drawn;
        internal static int Held => held.Count;

        /// <summary>the part for a node, or null with one line in the mod's log</summary>
        internal static GamePartRef Resolve(TubeMod mod, PkgItem it, PkgNode n)
        {
            var g = n.GamePart;
            string why;
            try
            {
                var part = Find(g, out why);
                if (part != null) return new GamePartRef { Part = part, Colliders = g.Colliders, What = it.Id + "/" + n.Name };
            }
            catch (Exception e) { why = g.Item + " could not be loaded (" + e.GetType().Name + ": " + e.Message + ")"; }
            mod.Log.WarningOnce("tk-gamepart:" + it.Id + ":" + n.Name + ":" + why, $"Item {it.Id}: the game part of node {n.Name} is left out: {why}.");
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Transform Find(PkgGamePart g, out string why)
        {
            why = null;
            var def = VendoBackend.FindGameItem(g.Item);
            if (def == null || TemplateDefs.Of(def) != null || VendoBackend.ByDef.ContainsKey(def))
            {
                why = "the game has no item " + g.Item + ". Name a game item's ID, such as G17Gen3";
                return null;
            }
            string key = def.RefId.RefId;
            if (!held.TryGetValue(key, out var h) || h == null || h.Object == null)
            {
                h = def.Prefab.GetHandle();
                if (h == null || h.Object == null) { why = g.Item + " has no prefab to take the part from"; return null; }
                held[key] = h;
            }
            var root = h.Object.transform;
            var part = string.IsNullOrEmpty(g.Part) ? root : root.Find(g.Part);
            if (part == null)
            {
                var paths = new List<string>();
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (paths.Count < 40) paths.Add(PathOf(r.transform, root));
                why = g.Item + " has no object " + g.Part + ". Its objects that draw: " + (paths.Count == 0 ? "none" : string.Join(", ", paths.ToArray()));
                return null;
            }
            if (part.GetComponentsInChildren<MeshRenderer>(true).Length == 0)
            {
                why = "the part " + (g.Part.Length > 0 ? g.Part : "(the whole item)") + " of " + g.Item + " draws nothing";
                return null;
            }
            return part;
        }

        internal static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        /// <summary>the part's drawing objects copied under the node's object. live: its colliders may come too</summary>
        internal static void Put(GameObject node, GamePartRef p, bool live, ModLog log)
        {
            if (p == null || p.Part == null)
            {
                if (p != null) log.WarningOnce("tk-gamepart-gone:" + p.What, $"Item {p.What}: its game part is gone, so it is left out.");
                return;
            }
            Copy(p.Part, node.transform, true, p, live, log);
            Drawn++;
        }

        static void Copy(Transform src, Transform parent, bool top, GamePartRef p, bool live, ModLog log)
        {
            var go = new GameObject(src.name);
            go.layer = parent.gameObject.layer;
            var t = go.transform;
            t.SetParent(parent, false);
            if (!top)
            {
                t.localPosition = src.localPosition;
                t.localRotation = src.localRotation;
                t.localScale = src.localScale;
                go.SetActive(src.gameObject.activeSelf);
            }
            var mf = src.GetComponent<MeshFilter>();
            var mr = src.GetComponent<MeshRenderer>();
            if (mf != null && mr != null && mf.sharedMesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = mr.shadowCastingMode;
                r.enabled = mr.enabled;
            }
            if (src.GetComponent<SkinnedMeshRenderer>() != null)
                log.WarningOnce("tk-gamepart-skinned:" + p.What + ":" + src.name, $"Item {p.What}: the game part's object {src.name} has a skinned mesh, which a game part leaves out.");
            if (p.Colliders && live)
                foreach (var c in src.GetComponents<Collider>()) CopyCollider(c, go);
            for (int i = 0; i < src.childCount; i++) Copy(src.GetChild(i), t, false, p, live, log);
        }

        static void CopyCollider(Collider c, GameObject go)
        {
            if (c.isTrigger) return;
            switch (c)
            {
                case BoxCollider b: { var n = go.AddComponent<BoxCollider>(); n.center = b.center; n.size = b.size; break; }
                case SphereCollider s: { var n = go.AddComponent<SphereCollider>(); n.center = s.center; n.radius = s.radius; break; }
                case CapsuleCollider k: { var n = go.AddComponent<CapsuleCollider>(); n.center = k.center; n.radius = k.radius; n.height = k.height; n.direction = k.direction; break; }
                case MeshCollider m: { var n = go.AddComponent<MeshCollider>(); n.convex = true; n.sharedMesh = m.sharedMesh; break; }
            }
        }
    }
}
