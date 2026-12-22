// Mount types of a mod's own and mounts on items (ItemFeatures.MountTypes). A mount type of a mod's own is a copy of a
// game mount type with the mod's content ID (TemplateOwn, kind "mountType"): the game fits an attachment to a mount by
// the mount type object itself, so the mod's attachments fit the mod's mounts and nothing else, and two mods never share
// one (a content ID holds the mod's content module). A mount on an item is an AttachmentMount of one rail, built as a
// game gun's rail (FirearmTemplates.AddRails does the same on a gun's copy).
//
// Game side (v200599): MountTypeDef (_displayName, _isBespoke), AttachmentMount (virtualRigidbody, triggerColliders,
// dynamic, private mounts), AttachmentMount.Mount (Point, private _mountType, _shape, _railLength), AttachmentShape.Rail,
// LocalPoint, ExternalReference<MountTypeDef>.Create.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ItemMounts
    {
        /// <summary>a game item with rails, whose rail triggers' layer a mount on an item takes when no loaded item showed it</summary>
        internal const string LayerDonor = "M4A1";

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            foreach (var n in new[] { "_displayName", "_isBespoke" })
                if (typeof(MountTypeDef).GetField(n, ItemsGame.Any) == null) return "MountTypeDef." + n;
            foreach (var n in new[] { "_mountType", "_shape", "_railLength" })
                if (typeof(AttachmentMount.Mount).GetField(n, ItemsGame.Any) == null) return "AttachmentMount.Mount." + n;
            if (typeof(AttachmentMount).GetField("mounts", ItemsGame.Any) == null) return "AttachmentMount.mounts";
            foreach (var n in new[] { "virtualRigidbody", "triggerColliders", "dynamic" })
                if (typeof(AttachmentMount).GetField(n) == null) return "AttachmentMount." + n;
            return null;
        }

        // ------------------------------------------------------------------------------------------ own mount types
        /// <summary>
        /// The content ID a mount type name stands for: a full content ID as it is, and own:&lt;id&gt; the mod's mount type
        /// of that ID, made and in the game's content when the content is up. Null with the reason when the mod has no
        /// such mount type or it is unavailable.
        /// </summary>
        internal static string Resolve(TubeMod mod, string name, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(name)) { why = "no mount type was named"; return null; }
            if (!name.StartsWith("own:", StringComparison.Ordinal)) return name;
            string id = name.Substring(4);
            if (!ItemFeatures.MountTypes.IsAvailable) { why = ItemFeatures.MountTypes.Reason; return null; }
            var d = TemplateOwn.MountType(mod, id);
            if (d == null)
            {
                why = $"{mod.Name} has no mount type {id}. Declare it with mod.Items.AddMountType or as a mountType in the package's definitions";
                return null;
            }
            TemplateOwn.MakeNow(d);
            if (d.Why != null) { why = $"its mount type {id} is unavailable: {d.Why}"; return null; }
            if (d.Asset == null) { why = $"its mount type {id} is not made yet: the game's content is not up"; return null; }
            return d.ContentId;
        }

        // ------------------------------------------------------------------------------------------ mounts on items
        /// <summary>
        /// each node's mount, built before the item wakes (AttachmentMount.Awake adds it to the body's mounts): a child of
        /// the node at its origin, +z along the rail and +y out of it, the item's body as its body, and a box trigger over
        /// the rail on the layer of the game's rail triggers. A mount whose type cannot be resolved is left out with a warning
        /// </summary>
        internal static void Add(TubeMod mod, ItemSpec spec, GameObject root, Dictionary<ItemNode, GameObject> made)
        {
            foreach (var kv in made)
            {
                var m = kv.Key.Mount;
                if (m == null) continue;
                string head = $"{spec.Name}: the mount on node {kv.Key.Name}";
                if (!ItemFeatures.MountTypes.IsAvailable)
                {
                    mod.Log.WarningOnce("tk-mount-off:" + spec.Name, $"{head} is left out, because {ItemFeatures.MountTypes.Reason}.");
                    continue;
                }
                string type = Resolve(mod, m.Type, out var why);
                if (type != null && SceneAssets.Lookup<MountTypeDef>(type) == null) { why = "the game has no mount type " + type; type = null; }
                if (type == null)
                {
                    mod.Log.WarningOnce("tk-itemmount:" + spec.Name + ":" + kv.Key.Name, $"{head} is left out: {why}.");
                    continue;
                }
                var node = kv.Value;
                Safe.Run(mod.Log, head, () => Build(root, node, kv.Key.Name, type, m.Length));
                mod.Log.Verbose($"{spec.Name}: a mount of {type} on {kv.Key.Name}, {m.Length * 1000f:F0} mm");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Build(GameObject root, GameObject node, string name, string type, float length)
        {
            var go = new GameObject("_Mount " + name) { layer = RailLayer() };
            go.transform.SetParent(node.transform, false);
            var s = node.transform.lossyScale;
            go.transform.localScale = new Vector3(Inv(s.x), Inv(s.y), Inv(s.z));
            var mount = new AttachmentMount.Mount { Point = new LocalPoint(Vector3.zero, Quaternion.identity) };
            ContentTables.SetField(mount, "_mountType", ExternalReference<MountTypeDef>.Create(type));
            ContentTables.SetField(mount, "_shape", AttachmentShape.Rail);
            ContentTables.SetField(mount, "_railLength", length);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, FirearmTemplates.RailTriggerUp, 0f);
            box.size = new Vector3(FirearmTemplates.RailTriggerWidth, FirearmTemplates.RailTriggerHeight, length + FirearmTemplates.RailTriggerWidth);
            var mt = go.AddComponent<AttachmentMount>();
            mt.virtualRigidbody = root.GetComponent<VirtualRigidbody>();
            ContentTables.SetField(mt, "mounts", new[] { mount });
            mt.triggerColliders = new Collider[] { box };
            mt.dynamic = false;
        }

        static float Inv(float v) => Mathf.Abs(v) < 1e-6f ? 1f : 1f / v;

        /// <summary>the layer of the game's rail triggers: read from a loaded game item with a mount, else from the M4A1, else the attachments' trigger layer</summary>
        static int RailLayer()
        {
            if (ItemsGame.RailTriggerLayerRead) return ItemsGame.RailTriggerLayer;
            var e = SceneAssets.Template(LayerDonor);
            if (!e.Done) SceneAssets.WaitNow(e);
            if (ItemsGame.RailTriggerLayerRead) return ItemsGame.RailTriggerLayer;
            KitLog.Detail("items: no game mount was read, so mounts on items use the attachments' trigger layer " + ItemsGame.MountTriggerLayer);
            return ItemsGame.MountTriggerLayer;
        }

        /// <summary>from SceneAssets when a game item loads: the trigger layer of its first mount</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ReadRailLayer(GameObject prefab)
        {
            if (ItemsGame.RailTriggerLayerRead || prefab == null) return;
            foreach (var am in prefab.GetComponentsInChildren<AttachmentMount>(true))
                foreach (var c in am.triggerColliders ?? new Collider[0])
                    if (c != null && c.isTrigger)
                    {
                        ItemsGame.RailTriggerLayer = c.gameObject.layer;
                        ItemsGame.RailTriggerLayerRead = true;
                        KitLog.Detail("items: the game's mount triggers are on layer " + c.gameObject.layer + " (from " + prefab.name + ")");
                        return;
                    }
        }
    }
}
